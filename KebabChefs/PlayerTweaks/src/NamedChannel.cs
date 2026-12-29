using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

namespace PlayerTweaks;

/// <summary>
/// The co-op wire shared by the plate cabinets and the cat schedule: Netcode's own
/// <c>CustomMessagingManager</c> named messages, the one channel a mod may use without adding
/// RPCs to the game's NetworkBehaviours.
///
/// Receiving is one Harmony prefix on <c>InvokeNamedMessage</c> rather than a registered
/// handler: the handler table wants an IL2CPP delegate built around a by-value
/// <c>FastBufferReader</c>, and a prefix gets the same arguments without that conversion. The
/// prefix routes by the name's hash to whichever feature registered it, and hands every other
/// message back to the game.
/// </summary>
internal static class NamedChannel
{
    private static readonly HashSet<string> Logged = new();
    private static readonly Dictionary<ulong, Action<ulong, string>> Handlers = new();

    private static bool _patched, _tried;
    private static int _received;

    /// <summary>
    /// Routes <paramref name="name"/> to <paramref name="handler"/>, patching the game on the
    /// first call. False when the patch could not be installed, so co-op sync is off.
    /// </summary>
    internal static bool Register(string name, Action<ulong, string> handler, BepInEx.Logging.ManualLogSource log)
    {
        if (!_tried)
        {
            _tried = true;
            try
            {
                var target = HarmonyLib.AccessTools.Method(
                    typeof(CustomMessagingManager), nameof(CustomMessagingManager.InvokeNamedMessage));

                if (target == null)
                {
                    log.LogWarning("NamedChannel: InvokeNamedMessage not found; co-op sync off.");
                }
                else
                {
                    new HarmonyLib.Harmony(Plugin.Guid + ".namedchannel").Patch(
                        target,
                        prefix: new HarmonyLib.HarmonyMethod(
                            HarmonyLib.AccessTools.Method(typeof(NamedChannel), nameof(OnNamedMessage))));
                    _patched = true;
                    log.LogInfo("NamedChannel: patched InvokeNamedMessage; co-op sync on.");
                }
            }
            catch (Exception e)
            {
                log.LogWarning($"NamedChannel: install failed, co-op sync off: {e.GetType().Name}: {e.Message}");
            }
        }

        if (!_patched) return false;

        // Netcode hashes the name with either width depending on its config, so both route here.
        try { Handlers[XXHash.Hash32(name)] = handler; } catch { }
        try { Handlers[XXHash.Hash64(name)] = handler; } catch { }
        return true;
    }

    // ------------------------------------------------------------------ session

    /// <summary>True when this machine must defer to a host rather than decide for itself.</summary>
    internal static bool FollowsHost
    {
        get
        {
            try
            {
                var nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening && !nm.IsServer;
            }
            catch { return false; }
        }
    }

    internal static bool SafeIsListening(NetworkManager nm)
    {
        try { return nm.IsListening; }
        catch { return false; }
    }

    /// <summary>Whether anyone else is connected, so the host can stay quiet in a solo game.</summary>
    internal static bool Others()
    {
        try
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return false;

            // The interop stub for IReadOnlyList exposes only the indexer, so the count has to
            // come from the List it is really backed by.
            var ids = nm.ConnectedClientsIds;
            var list = ids?.TryCast<Il2CppSystem.Collections.Generic.List<ulong>>();

            return list == null || list.Count > 1;
        }
        catch { return true; }   // if the count cannot be read, talking costs less than silence
    }

    internal static ulong ServerId()
    {
        try { return NetworkManager.ServerClientId; }
        catch { return 0UL; }
    }

    // ------------------------------------------------------------------- send

    internal static void Send(string name, string payload, bool toAll, ulong clientId)
    {
        if (!_patched || string.IsNullOrEmpty(payload)) return;

        var messaging = Messaging();
        if (messaging == null) return;

        if (toAll) { TrySend(messaging, name, payload, true, 0UL, "to everyone"); return; }

        if (TrySend(messaging, name, payload, false, clientId, "to the host")) return;

        // Some Netcode versions treat the single-target send as the server's to make. On a
        // client the broadcast form costs the same one packet - the host is the only thing on
        // the other end of it - and it is the difference between a request arriving and a
        // button quietly doing nothing.
        if (TrySend(messaging, name, payload, true, 0UL, "to the host as a broadcast"))
            LogOnce($"{name}: direct sends are refused here; using the broadcast form.");
    }

    private static bool TrySend(CustomMessagingManager messaging, string name, string payload, bool toAll,
                                ulong clientId, string what)
    {
        // Payloads go one byte per character; the UTF-8 count is an upper bound on that.
        int size = System.Text.Encoding.UTF8.GetByteCount(payload) + 8;
        var writer = new FastBufferWriter(size, Allocator.Temp, size);

        try
        {
            writer.WriteValueSafe(payload, true);

            if (toAll)
                messaging.SendNamedMessageToAll(name, writer, NetworkDelivery.Reliable);
            else
                messaging.SendNamedMessage(name, clientId, writer, NetworkDelivery.Reliable);

            return true;
        }
        catch (Exception e)
        {
            LogOnce($"{name}: send {what} failed: {e.GetType().Name}: {e.Message}");
            return false;
        }
        finally { writer.Dispose(); }
    }

    private static CustomMessagingManager Messaging()
    {
        try
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return null;

            return nm.CustomMessagingManager;
        }
        catch { return null; }
    }

    // ---------------------------------------------------------------- receive

    /// <summary>Catches our own named messages before Netcode looks for a handler it will not find.</summary>
    private static bool OnNamedMessage(ulong hash, ulong sender, FastBufferReader reader)
    {
        try
        {
            if (!Handlers.TryGetValue(hash, out var handler)) return true;

            string payload = null;
            try { reader.ReadValueSafe(out payload, true); }
            catch (Exception e)
            {
                LogOnce($"NamedChannel: unreadable message: {e.GetType().Name}: {e.Message}");
                return false;
            }

            _received++;
            if (!string.IsNullOrEmpty(payload)) handler(sender, payload);
        }
        catch (Exception e)
        {
            LogOnce($"NamedChannel: receive failed: {e.GetType().Name}: {e.Message}");
        }

        return false;
    }

    /// <summary>
    /// Hands a message to Netcode's own dispatcher locally and checks it comes back out of the
    /// patch intact.
    ///
    /// The doubtful part of this whole design is a Harmony prefix taking a by-value IL2CPP
    /// struct - if that marshalling is wrong co-op sync fails silently and only in co-op,
    /// where it is hardest to see. This asks the question in a solo game instead, and writes
    /// the answer to the log either way.
    /// </summary>
    internal static void SelfTest(string name, string payload)
    {
        try
        {
            var messaging = NetworkManager.Singleton?.CustomMessagingManager;
            if (messaging == null) return;

            ulong hash = 0UL;
            try { hash = XXHash.Hash32(name); } catch { }
            if (hash == 0UL) hash = XXHash.Hash64(name);

            int size = System.Text.Encoding.UTF8.GetByteCount(payload) + 8;
            var writer = new FastBufferWriter(size, Allocator.Temp, size);
            int before = _received;

            try
            {
                writer.WriteValueSafe(payload, true);

                var reader = new FastBufferReader(writer, Allocator.Temp, -1, 0);
                try { messaging.InvokeNamedMessage(hash, 0UL, reader, 0); }
                finally { reader.Dispose(); }
            }
            finally { writer.Dispose(); }

            Plugin.Logger.LogInfo(_received != before
                ? "NamedChannel: self-test passed - co-op sync should work."
                : "NamedChannel: self-test FAILED - messages are not reaching the patch.");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"NamedChannel: self-test threw: {e.GetType().Name}: {e.Message}");
        }
    }

    internal static void LogOnce(string message)
    {
        if (Logged.Add(message)) Plugin.Logger.LogInfo(message);
    }
}
