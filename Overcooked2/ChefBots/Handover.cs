using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Online: a guest's chef lent to a bot on the host's machine and back, in the middle of a level. Normally the
    /// guest's machine moves its own chef and the host follows; while lent, the chef is to the guest what every
    /// other player's chef is: it follows the host.
    ///
    /// The messages ride the game's own connection, marked with <see cref="Prefix"/> and taken out before the game
    /// reads them (as SlotPicker's are), so they arrive in order with the game's own:
    ///   ask    guest → host   the guest's chefs whose players are away, on a change and every second meanwhile
    ///   state  host → guests  every chef a bot plays for someone, on a change and in answer to each ask
    /// Chefs are the game's entity numbers, with commas. A machine says it has this in its lobby member data
    /// <c>chefbots</c>; nothing is sent to one that hasn't.
    /// </summary>
    internal static class Handover
    {
        /// <summary>A chef of this machine that the host has.</summary>
        private sealed class Lent
        {
            internal uint Id;
            internal PlayerControls Chef;
            internal ClientChefSynchroniser Sync;
            internal float ReturnedAt = -1f;   // back, but waiting for the host's exact position
        }

        private const string MemberKey = "chefbots";
        private const string Version = "1";
        private const byte AskKind = 1, StateKind = 2;
        private static readonly byte[] Prefix = { 0x00, 0xFF, (byte)'C', (byte)'H', (byte)'B' };

        private static readonly FieldInfo LobbyF = AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_lobbyId");
        private static readonly FieldInfo TransportF = AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_transportCoordinator");
        private static readonly FieldInfo InControlF = AccessTools.Field(typeof(ClientInputTransmitter), "m_bInControl");
        private static readonly FieldInfo ForceSendF = AccessTools.Field(typeof(ClientInputTransmitter), "m_bForceSend");
        private static readonly FieldInfo LocalF = AccessTools.Field(typeof(ClientChefSynchroniser), "m_bLocallyControlled");
        private static readonly FieldInfo SchemeF = AccessTools.Field(typeof(ClientChefSynchroniser), "m_ControlScheme");
        private static readonly FieldInfo LerperF = AccessTools.Field(typeof(ClientWorldObjectSynchroniser), "m_Lerper");
        private static readonly FieldInfo PausedF = AccessTools.Field(typeof(ClientWorldObjectSynchroniser), "m_bPaused");
        private static readonly MethodInfo ReceiverSetup = AccessTools.Method(typeof(ServerInputReceiver), "Setup");
        private static readonly MethodInfo SetNearby = AccessTools.Method(typeof(PlayerControls), "SetInteractionObjects");

        private static readonly Dictionary<ulong, List<uint>> s_asks = new Dictionary<ulong, List<uint>>();   // host: by guest
        private static bool s_changed;
        private static List<uint> s_state = new List<uint>();   // guest: the host's last word
        private static readonly List<Lent> s_lent = new List<Lent>();
        private static string s_asked = "";
        private static float s_askedAt, s_nextTick;

        internal static void SceneChanged()   // the next level's chefs have other numbers
        {
            s_asks.Clear();
            s_state.Clear();
            s_lent.Clear();
            s_asked = "";
            s_changed = true;
        }

        internal static void Tick()
        {
            CSteamID lobby;
            SteamOnlineMultiplayerSessionCoordinator session;
            if (Time.unscaledTime >= s_nextTick)
            {
                s_nextTick = Time.unscaledTime + 0.5f;
                if (TryLobby(out session, out lobby) && SteamMatchmaking.GetLobbyMemberData(lobby, SteamUser.GetSteamID(), MemberKey) != Version)
                    SteamMatchmaking.SetLobbyMemberData(lobby, MemberKey, Version);
            }
            if (Team.Hosting())
            {
                if (!s_changed) return;
                s_changed = false;
                if (!TryLobby(out session, out lobby)) return;
                string state = State();
                for (int i = 0; i < SteamMatchmaking.GetNumLobbyMembers(lobby); i++) Send(SteamMatchmaking.GetLobbyMemberByIndex(lobby, i), StateKind, state);
                return;
            }
            GuestTick();
        }

        // --- host -----------------------------------------------------------------------------------------

        internal static bool Asked { get { return s_asks.Count > 0; } }

        internal static void Changed() { s_changed = true; }

        /// <summary>The chefs guests asked bots for; a guest can only lend a chef of a player on its own machine.</summary>
        internal static void Want(Dictionary<PlayerControls, ulong> wanted)
        {
            foreach (KeyValuePair<ulong, List<uint>> ask in s_asks)
            {
                User guest = UserOf(ask.Key);
                if (guest == null) continue;
                foreach (uint id in ask.Value)
                {
                    PlayerControls chef = Owns(guest.Machine, id) ? Chef(id) : null;
                    if (chef != null) wanted[chef] = ask.Key;
                }
            }
        }

        private static bool Owns(User.MachineID machine, uint chef)
        {
            FastList<User> users = ServerUserSystem.m_Users;
            for (int i = 0; chef != 0 && i < users.Count; i++)
                if (users._items[i].Machine == machine && (users._items[i].EntityID == chef || users._items[i].Entity2ID == chef)) return true;
            return false;
        }

        private static User UserOf(ulong steam)
        {
            FastList<User> users = ServerUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++)
            {
                var id = users._items[i].SessionId as SteamOnlineMultiplayerSessionUserId;
                if (id != null && id.m_steamId.m_SteamID == steam) return users._items[i];
            }
            return null;
        }

        /// <summary>The guest's machine moves its chef again: its input counts, and it gets the chef's exact position.</summary>
        internal static void Return(PlayerControls chef, ulong guest)
        {
            chef.PlayerIDProvider.OverridePlayerId(PlayerInputLookup.Player.Count);
            chef.SetDirectlyUnderPlayerControl(true);
            ReceiverSetup.Invoke(chef.GetComponent<ServerInputReceiver>(), null);
            Changed();
            User user = UserOf(guest);
            if (user == null) return;   // it left the game
            Tick();   // the news goes first, then the position
            ServerWorldObjectSynchroniser sync = chef.GetComponent<ServerWorldObjectSynchroniser>();
            if (sync != null) sync.ResumeClient(user.SessionId);
        }

        private static string State()
        {
            var chefs = new List<PlayerControls>();
            Takeover.Played(chefs);
            return Join(chefs.ConvertAll<uint>(Id));
        }

        // --- guest ----------------------------------------------------------------------------------------

        internal static bool HostHasMod()
        {
            SteamOnlineMultiplayerSessionCoordinator session;
            CSteamID lobby;
            return TryLobby(out session, out lobby) && Has(lobby, SteamMatchmaking.GetLobbyOwner(lobby));
        }

        private static void GuestTick()
        {
            var ask = new List<uint>();
            for (int i = 0; i < PlayerIDProvider.s_AllProviders.Count; i++)
            {
                PlayerIDProvider p = PlayerIDProvider.s_AllProviders._items[i];
                if (!p.IsLocallyControlled()) continue;
                uint id = Id(p);
                if (id == 0) continue;
                if (Takeover.IsAway(p.GetID())) ask.Add(id);
                PlayerControls chef = p.GetComponent<PlayerControls>();
                if (chef != null && s_state.Contains(id) && !s_lent.Exists(delegate(Lent l) { return l.Id == id; })) Lend(chef, id);
            }
            string text = Join(ask);
            if (text != s_asked || ((ask.Count > 0 || s_lent.Count > 0) && Time.unscaledTime - s_askedAt >= 1f))
            {
                SteamOnlineMultiplayerSessionCoordinator session;
                CSteamID lobby;
                if (TryLobby(out session, out lobby)) Send(SteamMatchmaking.GetLobbyOwner(lobby), AskKind, text);
                s_asked = text;
                s_askedAt = Time.unscaledTime;
            }
            for (int i = s_lent.Count - 1; i >= 0; i--)
            {
                Lent l = s_lent[i];
                if (l.Chef == null) s_lent.RemoveAt(i);
                else if (l.ReturnedAt >= 0f)
                {
                    bool ready = l.Sync.IsReadyToResume();
                    if (!ready && Time.unscaledTime - l.ReturnedAt < 3f) continue;
                    if (ready) l.Sync.Resume();
                    else PausedF.SetValue(l.Sync, false);
                    s_lent.RemoveAt(i);
                }
                else if (s_state.Contains(l.Id)) Follow(l);
                else TakeBack(l);
            }
        }

        /// <summary>From here on the chef moves as the host says.</summary>
        private static void Lend(PlayerControls chef, uint id)
        {
            var l = new Lent { Id = id, Chef = chef, Sync = chef.GetComponent<ClientChefSynchroniser>() };
            if (l.Sync == null || !(bool)LocalF.GetValue(l.Sync)) return;   // not set up yet: the level is still loading here
            InControlF.SetValue(chef.GetComponent<ClientInputTransmitter>(), false);
            LocalF.SetValue(l.Sync, false);
            BasicLerp lerp = chef.GetComponent<BasicLerp>();
            if (lerp == null) lerp = chef.gameObject.AddComponent<BasicLerp>();
            lerp.StartSynchronising(l.Sync.GetSynchronisedComponent());
            LerperF.SetValue(l.Sync, lerp);
            SetNearby.Invoke(chef, new object[] { new PlayerControls.InteractionObjects() });   // no counter stays lit
            Follow(l);
            s_lent.Add(l);
            Plugin.Log.LogInfo("Máy chủ phòng chơi thay ở đầu bếp " + id + ".");
        }

        private static void Follow(Lent l)   // every frame: a respawn can set these again
        {
            l.Chef.GetComponent<PlayerControlsImpl_Default>().SetPlayerControlSchemeData(null);
            l.Chef.GetComponent<Rigidbody>().isKinematic = true;
            l.Chef.ThrowIndicator.Hide();   // a cannon ride shows it
        }

        /// <summary>Guest: a chef of this machine that a bot on the host's plays now.</summary>
        internal static bool IsLent(GameObject chef)
        {
            return s_lent.Exists(delegate(Lent l) { return l.Chef != null && l.Chef.gameObject == chef && l.ReturnedAt < 0f; });
        }

        private static void TakeBack(Lent l)
        {
            l.Sync.Pause();
            l.ReturnedAt = Time.unscaledTime;
            LocalF.SetValue(l.Sync, true);
            LerperF.SetValue(l.Sync, null);
            l.Chef.GetComponent<Rigidbody>().isKinematic = false;
            ClientInputTransmitter input = l.Chef.GetComponent<ClientInputTransmitter>();
            input.Setup();
            ForceSendF.SetValue(input, true);
            l.Chef.ControlScheme.ClearEvents();   // the press that took the chef back does nothing else
            SchemeF.SetValue(l.Sync, l.Chef.ControlScheme);
            Plugin.Log.LogInfo("Chơi lại đầu bếp " + l.Id + ".");
        }

        /// <summary>Guest: every chef the host says a bot plays for someone (for the tags).</summary>
        internal static void Taken(List<PlayerControls> chefs)
        {
            foreach (uint id in s_state)
            {
                PlayerControls chef = Chef(id);
                if (chef != null) chefs.Add(chef);
            }
        }

        // --- the game's connection ------------------------------------------------------------------------

        private static PlayerControls Chef(uint id)
        {
            EntitySerialisationEntry e = EntitySerialisationRegistry.GetEntry(id);
            return e != null && e.m_GameObject != null ? e.m_GameObject.GetComponent<PlayerControls>() : null;
        }

        private static uint Id(Component chef)
        {
            EntitySerialisationEntry e = EntitySerialisationRegistry.GetEntry(chef.gameObject);
            return e != null ? e.m_Header.m_uEntityID : 0u;
        }

        private static string Join(List<uint> ids)
        {
            return string.Join(",", ids.ConvertAll<string>(delegate(uint id) { return id.ToString(CultureInfo.InvariantCulture); }).ToArray());
        }

        private static List<uint> Split(string text)
        {
            var ids = new List<uint>();
            uint id;
            foreach (string part in text.Split(',')) if (uint.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out id)) ids.Add(id);
            return ids;
        }

        private static bool TryLobby(out SteamOnlineMultiplayerSessionCoordinator session, out CSteamID lobby)
        {
            session = null;
            lobby = default(CSteamID);
            if (!Team.Online() || !SteamPlayerManager.Initialized) return false;
            var platform = GameUtils.RequestManagerInterface<IOnlinePlatformManager>();
            session = platform != null ? platform.OnlineMultiplayerSessionCoordinator() as SteamOnlineMultiplayerSessionCoordinator : null;
            if (session == null || session.Members() == null) return false;
            lobby = (CSteamID)LobbyF.GetValue(session);
            return lobby.IsValid() && lobby.IsLobby();
        }

        private static bool Has(CSteamID lobby, CSteamID member)
        {
            return SteamMatchmaking.GetLobbyMemberData(lobby, member, MemberKey) == Version;
        }

        private static void Send(CSteamID to, byte kind, string text)
        {
            SteamOnlineMultiplayerSessionCoordinator session;
            CSteamID lobby;
            if (!TryLobby(out session, out lobby) || to == SteamUser.GetSteamID() || !Has(lobby, to)) return;
            var transport = TransportF.GetValue(session) as SteamOnlineMultiplayerSessionTransportCoordinator;
            if (transport == null) return;
            byte[] body = Encoding.UTF8.GetBytes(text);
            var packet = new byte[Prefix.Length + 1 + body.Length];
            Prefix.CopyTo(packet, 0);
            packet[Prefix.Length] = kind;
            body.CopyTo(packet, Prefix.Length + 1);
            transport.SendData(to, packet, packet.Length, true);
        }

        /// <summary>True when the packet was ours and must not reach the game.</summary>
        internal static bool Received(CSteamID sender, byte[] data, int size)
        {
            if (data == null || size <= Prefix.Length || size > data.Length) return false;
            for (int i = 0; i < Prefix.Length; i++) if (data[i] != Prefix[i]) return false;
            try
            {
                SteamOnlineMultiplayerSessionCoordinator session;
                CSteamID lobby;
                if (!TryLobby(out session, out lobby)) return true;
                List<uint> chefs = Split(Encoding.UTF8.GetString(data, Prefix.Length + 1, size - Prefix.Length - 1));
                if (data[Prefix.Length] == AskKind && Team.Hosting())
                {
                    if (chefs.Count > 0) s_asks[sender.m_SteamID] = chefs;
                    else s_asks.Remove(sender.m_SteamID);
                    Send(sender, StateKind, State());
                }
                else if (data[Prefix.Length] == StateKind && !Team.Hosting() && sender == SteamMatchmaking.GetLobbyOwner(lobby)) s_state = chefs;
            }
            catch (Exception error) { Plugin.Fail("Handover", error); }
            return true;
        }
    }

    [HarmonyPatch(typeof(SteamOnlineMultiplayerSessionTransportCoordinator), "OnDataEvent")]
    internal static class HandoverDataPatch
    {
        private static bool Prefix(CSteamID fromSteamId, byte[] data, int dataSizeInBytes)
        {
            return !Handover.Received(fromSteamId, data, dataSizeInBytes);
        }
    }

    /// <summary>Guest: the puff and sound of a dash, and of a bump, come from the host for other machines' chefs only; this
    /// machine's own show them on the player's press. A lent chef has no such press, so for these it is another machine's.</summary>
    [HarmonyPatch(typeof(ClientPlayerControlsImpl_Default), "ApplyServerEvent")]
    internal static class LentDashPatch
    {
        private static void Prefix(ClientPlayerControlsImpl_Default __instance, Serialisable serialisable, out PlayerInputLookup.Player __state)
        {
            __state = PlayerInputLookup.Player.Count;
            var input = serialisable as InputEventMessage;
            if (input == null || (input.inputEventType != InputEventMessage.InputEventType.Dash && input.inputEventType != InputEventMessage.InputEventType.DashCollision)
                || !Handover.IsLent(__instance.gameObject)) return;
            PlayerIDProvider player = __instance.GetComponent<PlayerIDProvider>();
            __state = player.GetID();
            player.OverridePlayerId(PlayerInputLookup.Player.Count);
        }

        [HarmonyFinalizer]
        private static void Finalizer(ClientPlayerControlsImpl_Default __instance, PlayerInputLookup.Player __state)
        {
            if (__state != PlayerInputLookup.Player.Count) __instance.GetComponent<PlayerIDProvider>().OverridePlayerId(__state);
        }
    }

    /// <summary>Guest: the trail of puffs behind a chef that runs or dashes. The game draws it while the chef's body has a speed,
    /// but a chef the host moves is only put from place to place here, so it never had one: its speed is measured instead.</summary>
    [HarmonyPatch(typeof(PlayerAnimationDecisions), "UpdateVariables")]
    internal static class TrailPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return code.MethodReplacer(AccessTools.Method(typeof(RigidbodyMotion), "GetVelocity"), AccessTools.Method(typeof(TrailPatch), "Velocity"));
        }

        private static Vector3 Velocity(RigidbodyMotion motion)
        {
            Vector3 velocity = motion.GetVelocity();
            if (velocity != Vector3.zero || Team.Hosting()) return velocity;
            PlayerControls chef = motion.GetComponent<PlayerControls>();
            return chef.enabled ? motion.transform.forward * chef.GetMovementSpeed() : velocity;   // off in a teleporter or flying from a cannon: no trail on the host either
        }
    }

    /// <summary>Host: input a guest sent before it heard its chef was taken would turn the bot's chef.</summary>
    [HarmonyPatch(typeof(ServerInputReceiver), "InputServerMessageReceived")]
    internal static class LentInputPatch
    {
        private static bool Prefix(ServerInputReceiver __instance)
        {
            return !Takeover.Holds(__instance.gameObject);
        }
    }
}
