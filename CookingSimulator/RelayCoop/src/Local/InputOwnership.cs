using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using CS.GUI.TV;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RelayCoop
{
    // Every copy of the game sees every keyboard, mouse and controller on the PC. This decides, in each
    // copy, which devices are its player's and swallows the input of all others before the game sees it
    // (InputSystem.onEvent runs before device state is written, and a handled event is dropped). The game
    // switches keyboard/controller prompts on actions, which then only ever come from our own devices.
    //
    //   Player 1: keyboard, mouse, and every controller no guest has taken.
    //   Guest n : only the controller it took.
    //
    // Taking a controller: a guest waiting for one asks for LB + RB pressed together. All copies see that
    // same physical press at (nearly) the same moment, so the guest writes "<player> <UTC ticks>" to
    // claims.txt and every other copy matches it to the controller on which *it* saw LB + RB at that time.
    // Device ids differ between processes, and two identical controllers look the same, but the moment of
    // the press is shared.
    //
    // Rumble: the game always rumbles XInput controller #1; in co-op it goes to this window's controller.
    //
    // The kitchen's TV is aimed at with the mouse position, controller or not: alone, the locked mouse always sits in the
    // middle of the window. Player 1 has the only mouse, so the TV takes the middle of the window itself.
    internal static class InputOwnership
    {
        private const double MatchWindowSeconds = 0.4;
        private const double ResolveGiveUpSeconds = 5.0;

        private sealed class PadState
        {
            public bool Left, Right;
            public readonly List<long> ChordTicks = new List<long>();
        }

        private sealed class Claim
        {
            public int Player;
            public long Ticks;
            public string Key = "";          // the same in every process (XInput slot, serial) when the pad has one
            public int DeviceId = -1;        // in this process; -1 until matched
            public float FirstSeen;
            public bool GaveUp;
        }

        private static readonly Dictionary<int, PadState> pads = new Dictionary<int, PadState>();
        private static readonly List<Claim> claims = new List<Claim>();
        private static readonly Dictionary<int, int> owner = new Dictionary<int, int>();   // deviceId -> player
        private static string claimsText;
        private static float nextPoll;
        private static bool backgroundApplied;
        private static long claimingSinceTicks;

        /// <summary>Guests: the controller they took (null until then).</summary>
        public static Gamepad MyPad { get; private set; }

        /// <summary>Guests: true while this guest is the one asking for LB + RB.</summary>
        public static bool AwaitingClaim { get; private set; }

        /// <summary>Guests: a lower-numbered guest is still choosing, so this one waits.</summary>
        public static bool WaitingForOtherGuest { get; private set; }

        public static void Install(Harmony harmony)
        {
            InputSystem.onEvent += OnEvent;
            harmony.Patch(AccessTools.Method(typeof(ForceFeedback), "SetXInputVibration"),
                prefix: new HarmonyMethod(typeof(InputOwnership), nameof(VibrationPrefix)));
            harmony.Patch(AccessTools.Method(typeof(TVUI), "CastMouseOnPlane"),
                prefix: new HarmonyMethod(typeof(InputOwnership), nameof(TvAimPrefix)));
        }

        public static bool IsMine(InputDevice device)
        {
            if (!LocalCoop.Active || device == null) return true;
            return OwnerOf(device) == LocalCoop.Player;
        }

        private static int OwnerOf(InputDevice device)
        {
            if (device is Gamepad)
                return owner.TryGetValue(device.deviceId, out int p) ? p : 1;
            // Keyboard, mouse, pen, touch and anything else: Player 1.
            return 1;
        }

        private static void OnEvent(InputEventPtr ev, InputDevice device)
        {
            if (device == null || !LocalCoop.Active) return;
            if (device is Gamepad pad && (ev.IsA<StateEvent>() || ev.IsA<DeltaStateEvent>())) WatchChord(ev, pad);
            if (!IsMine(device)) ev.handled = true;
        }

        private static void WatchChord(InputEventPtr ev, Gamepad pad)
        {
            if (!pads.TryGetValue(pad.deviceId, out PadState st)) pads[pad.deviceId] = st = new PadState();
            bool was = st.Left && st.Right;
            if (pad.leftShoulder.ReadValueFromEvent(ev, out float l)) st.Left = l >= 0.5f;
            if (pad.rightShoulder.ReadValueFromEvent(ev, out float r)) st.Right = r >= 0.5f;
            if (was || !(st.Left && st.Right)) return;

            long now = DateTime.UtcNow.Ticks;
            st.ChordTicks.Add(now);
            if (st.ChordTicks.Count > 8) st.ChordTicks.RemoveAt(0);

            if (LocalCoop.IsGuest && AwaitingClaim && MyPad == null && !owner.ContainsKey(pad.deviceId) && now >= claimingSinceTicks
                // Another player's claim this window has not matched yet may be this very pad.
                && !claims.Exists(c => c.DeviceId < 0 && (c.Key.Length > 0 ? c.Key == KeyOf(pad) : !c.GaveUp)))
            {
                string key = KeyOf(pad);
                MyPad = pad;
                owner[pad.deviceId] = LocalCoop.Player;
                claims.Add(new Claim { Player = LocalCoop.Player, Ticks = now, Key = key, DeviceId = pad.deviceId });
                LocalCoop.AppendLine("claims.txt", LocalCoop.Player + " " + now.ToString(CultureInfo.InvariantCulture) + (key.Length > 0 ? " " + key : ""));
                AwaitingClaim = false;
                pad.MakeCurrent();
                Log.Info($"Local co-op: Player {LocalCoop.Player} took controller {Describe(pad)}.");
            }
        }

        public static void Update()
        {
            if (!LocalCoop.Active) { backgroundApplied = false; return; }

            if (!backgroundApplied)
            {
                // Guests never have focus, and Player 1 may lose it for a moment when a window opens.
                Application.runInBackground = true;
                if (InputSystem.settings.backgroundBehavior != InputSettings.BackgroundBehavior.IgnoreFocus)
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                backgroundApplied = true;
                LogDevices();
            }

            if (Time.realtimeSinceStartup < nextPoll) return;
            nextPoll = Time.realtimeSinceStartup + 0.25f;

            string text = LocalCoop.Read("claims.txt") ?? string.Empty;
            if (text != claimsText)
            {
                claimsText = text;
                ReloadClaims(text);
            }
            ResolveClaims();
            DropRemovedDevices();
            UpdateClaimTurn();
        }

        private static void ReloadClaims(string text)
        {
            var fresh = new List<Claim>();
            foreach (string[] f in LocalCoop.Lines(text))
            {
                if (f.Length < 2 || !int.TryParse(f[0], out int player) || !long.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks)) continue;
                Claim known = claims.Find(c => c.Player == player && c.Ticks == ticks);
                fresh.Add(known ?? new Claim { Player = player, Ticks = ticks, Key = f.Length > 2 ? f[2] : "", FirstSeen = Time.realtimeSinceStartup });
            }
            claims.Clear();
            claims.AddRange(fresh);

            // Rebuild ownership from what is still claimed (Player 1 prunes guests that left).
            owner.Clear();
            foreach (Claim c in claims)
                if (c.DeviceId >= 0) owner[c.DeviceId] = c.Player;

            if (LocalCoop.IsGuest && MyPad != null && !(owner.TryGetValue(MyPad.deviceId, out int me) && me == LocalCoop.Player))
            {
                Log.Info("Local co-op: this player's controller claim is gone; asking again.");
                MyPad = null;
            }
        }

        private static void ResolveClaims()
        {
            foreach (Claim c in claims)
            {
                if (c.DeviceId >= 0 || c.GaveUp) continue;
                // By key first: works in a window that was not open (or was stalled) when the player pressed LB + RB.
                if (c.Key.Length > 0)
                {
                    foreach (InputDevice d in InputSystem.devices)
                        if (d is Gamepad && !owner.ContainsKey(d.deviceId) && KeyOf(d) == c.Key) { Assign(c, d.deviceId); break; }
                    continue;   // never given up: the pad may still be connecting in this window
                }
                int best = -1;
                double bestGap = MatchWindowSeconds;
                foreach (var kv in pads)
                {
                    if (owner.ContainsKey(kv.Key)) continue;
                    foreach (long t in kv.Value.ChordTicks)
                    {
                        double gap = Math.Abs(t - c.Ticks) / (double)TimeSpan.TicksPerSecond;
                        if (gap <= bestGap) { bestGap = gap; best = kv.Key; }
                    }
                }
                if (best >= 0) Assign(c, best);
                else if (Time.realtimeSinceStartup - c.FirstSeen > ResolveGiveUpSeconds)
                {
                    c.GaveUp = true;
                    Log.Warn($"Local co-op: could not tell which controller Player {c.Player} took (this window never saw its LB + RB).");
                }
            }
        }

        private static void Assign(Claim c, int deviceId)
        {
            c.DeviceId = deviceId;
            owner[deviceId] = c.Player;
            Log.Info($"Local co-op: controller {Describe(InputSystem.GetDeviceById(deviceId))} belongs to Player {c.Player}.");
        }

        private static readonly Regex UserIndex = new Regex("\"userIndex\"\\s*:\\s*(\\d+)");

        /// <summary>An id every process agrees on: the XInput slot, else the serial number; "" when neither.</summary>
        internal static string KeyOf(InputDevice d)
        {
            var m = UserIndex.Match(d.description.capabilities ?? "");
            if (d.description.interfaceName == "XInput" && m.Success) return "xinput" + m.Groups[1].Value;
            string serial = d.description.serial;
            return string.IsNullOrEmpty(serial) ? "" : "serial" + Regex.Replace(serial, "\\s", "_");
        }

        private static void DropRemovedDevices()
        {
            if (MyPad != null && !MyPad.added)
            {
                Log.Info("Local co-op: this player's controller was disconnected; asking for one again.");
                owner.Remove(MyPad.deviceId);
                MyPad = null;
            }
        }

        private static void UpdateClaimTurn()
        {
            if (!LocalCoop.IsGuest || MyPad != null) { AwaitingClaim = false; WaitingForOtherGuest = false; return; }

            // Guests choose in order: Player 2 first, then 3, then 4, so one press is never taken by two of them.
            bool earlierGuestChoosing = false;
            foreach (int p in WindowLayout.LivePlayers)
            {
                if (p < 2 || p >= LocalCoop.Player) continue;
                if (!claims.Exists(c => c.Player == p)) { earlierGuestChoosing = true; break; }
            }
            WaitingForOtherGuest = earlierGuestChoosing;
            bool awaiting = !earlierGuestChoosing;
            if (awaiting && !AwaitingClaim) claimingSinceTicks = DateTime.UtcNow.Ticks;
            AwaitingClaim = awaiting;
        }

        // The game rumbles XInput controller #1 whoever plays; send it to this window's controller instead.
        private static bool VibrationPrefix(float heavy, float light)
        {
            if (!LocalCoop.Active) return true;
            Gamepad pad = LocalCoop.IsGuest ? MyPad : Gamepad.current;
            if (pad != null && pad.added && IsMine(pad))
            {
                try { pad.SetMotorSpeeds(heavy, light); } catch { }
            }
            return false;
        }

        // TVUI.CastMouseOnPlane with the middle of the window for the mouse (it aims 20 px below it).
        private static bool TvAimPrefix(Plane ___aimingPlane, ref Vector3 __result)
        {
            if (!LocalCoop.Active || (!LocalCoop.IsGuest && Cursor.lockState != CursorLockMode.Locked)) return true;
            Ray ray = FpsCamera.Me.normalCamera.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f - 20f));
            ___aimingPlane.Raycast(ray, out float enter);
            __result = ray.GetPoint(enter);
            return false;
        }

        private static void LogDevices()
        {
            foreach (InputDevice d in InputSystem.devices)
                Log.Info($"Local co-op: device #{d.deviceId}: {Describe(d)} key '{KeyOf(d)}' background={d.canRunInBackground}");
        }

        public static string Describe(InputDevice d)
        {
            if (d == null) return "(none)";
            string product = string.IsNullOrEmpty(d.description.product) ? d.layout : d.description.product;
            return $"{product} [{d.description.interfaceName}]";
        }
    }
}
