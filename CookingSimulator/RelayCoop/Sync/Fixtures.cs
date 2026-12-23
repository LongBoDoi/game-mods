using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Configuration;
using Cosmetics.Plates;
using Cosmetics.Rules;
using DarkTonic.MasterAudio;
using DG.Tweening;
using HarmonyLib;
using Stands;
using UnityEngine;

namespace RelayCoop
{
    internal static class FixMsg
    {
        public const Msg Darts = (Msg)90;     // any -> all: the dart board's game, stage, points, throws
        public const Msg Radio = (Msg)91;     // any -> all: radio on, mode, local station
        public const Msg Mixer = (Msg)92;     // any -> all (host -> joiner too): stand mixer running
        public const Msg Cutter = (Msg)93;    // any -> all (host -> joiner too): automatic cutter mode
        public const Msg Stack = (Msg)94;     // any -> all: free-plate count change; host -> joiner: absolute counts
        public const Msg Plate = (Msg)95;     // any -> all: a plate stack's cosmetic choice
        public const Msg Blender = (Msg)96;   // the blender's owner -> all: hand blender on/off
        public const Msg Sound = (Msg)97;     // the holder -> all, unreliable: a one-shot sound at a held tool
    }

    // Kitchen fixtures and small machines the game runs only where they were used: dart board, radio, stand
    // mixer, automatic cutter, plate stacks (free returns, cosmetic style), hand blender, sounds and pour streams
    // of tools another player holds, drawer triggers, and the shop box's respawn.
    public class Fixtures : Module
    {
        private static class F
        {
            public static readonly AccessTools.FieldRef<DartsShield, int> DartPoints = AccessTools.FieldRefAccess<DartsShield, int>("points");
            public static readonly Action<DartsShield> DartMode = AccessTools.MethodDelegate<Action<DartsShield>>(AccessTools.Method(typeof(DartsShield), "RefreshSelectedMode"));
            public static readonly Action<DartsShield> DartText = AccessTools.MethodDelegate<Action<DartsShield>>(AccessTools.Method(typeof(DartsShield), "RefreshText"));
            public static readonly MethodInfo RadioSetMode = AccessTools.PropertySetter(typeof(Radio), nameof(global::Radio.ActualMode));
            public static readonly Action<Radio> RadioNextMode = AccessTools.MethodDelegate<Action<Radio>>(AccessTools.Method(typeof(Radio), "NextMode"));
            public static readonly Action<RadioLocalStationsMenager, int> RadioPlay = AccessTools.MethodDelegate<Action<RadioLocalStationsMenager, int>>(AccessTools.Method(typeof(RadioLocalStationsMenager), "PlayLocalStationNumber"));
            public static readonly AccessTools.FieldRef<AutomaticCutter, int> CutMode = AccessTools.FieldRefAccess<AutomaticCutter, int>("currentCutMode");
            public static readonly AccessTools.FieldRef<AutomaticCutter, AutomaticCutterSlicer.CutMode[]> CutModes = AccessTools.FieldRefAccess<AutomaticCutter, AutomaticCutterSlicer.CutMode[]>("cutModes");
            public static readonly AccessTools.FieldRef<AutomaticCutter, List<MeshRenderer>> CutDiodes = AccessTools.FieldRefAccess<AutomaticCutter, List<MeshRenderer>>("modeDiodes");
            public static readonly AccessTools.FieldRef<AutomaticCutter, Material> DiodeOn = AccessTools.FieldRefAccess<AutomaticCutter, Material>("diodeOnMaterial");
            public static readonly AccessTools.FieldRef<AutomaticCutter, Material> DiodeOff = AccessTools.FieldRefAccess<AutomaticCutter, Material>("diodeOffMaterial");
            public static readonly AccessTools.FieldRef<AutomaticCutter, AutomaticCutterProductsCollector> CutParts = AccessTools.FieldRefAccess<AutomaticCutter, AutomaticCutterProductsCollector>("productsCollector");
            public static readonly AccessTools.FieldRef<CustomizablePlateStack, Dictionary<int, int>> Returned = AccessTools.FieldRefAccess<CustomizablePlateStack, Dictionary<int, int>>("returnedCounts");
            public static readonly AccessTools.FieldRef<CustomizablePlateStack, bool> PlateRegistered = AccessTools.FieldRefAccess<CustomizablePlateStack, bool>("isRegistered");
            public static readonly Action<CustomizablePlateStack, CosmeticChoice> PlateShow = AccessTools.MethodDelegate<Action<CustomizablePlateStack, CosmeticChoice>>(AccessTools.Method(typeof(CustomizablePlateStack), "Show"));
            public static readonly AccessTools.FieldRef<InfiniteProduct, StandsConfiguration.VirtualProductSphereDataCell.VirtualSphereTypes> SphereType =
                AccessTools.FieldRefAccess<InfiniteProduct, StandsConfiguration.VirtualProductSphereDataCell.VirtualSphereTypes>("virtualSphereType");
            public static readonly MethodInfo DrawerEnter = AccessTools.Method(typeof(DrawerItemCollector), "OnTriggerEnter");
        }

        internal static bool Live => Session.Active && Session.WorldReady && !Session.ApplyingRemote && !Movables.Applying;
        private static int Local => Session.LocalSlot;

        // Plate stacks: the counts everyone has agreed on so far; the local change on top of them is sent as a delta.
        private static readonly List<Stack> stacks = new List<Stack>();
        private static readonly Dictionary<Stack, int> knownPutoff = new Dictionary<Stack, int>();
        private static readonly Dictionary<CustomizablePlateStack, Dictionary<int, int>> knownReturned = new Dictionary<CustomizablePlateStack, Dictionary<int, int>>();
        private static readonly List<KeyValuePair<int, float>> joiners = new List<KeyValuePair<int, float>>();
        private static readonly HashSet<InfiniteProduct> visualPours = new HashSet<InfiniteProduct>();
        private static readonly List<KeyValuePair<DrawerItemCollector, Collider>> heldInDrawer = new List<KeyValuePair<DrawerItemCollector, Collider>>();
        private static float stackPoll, stackScan, soundWindow;
        private static int soundCount, radioOnFrame = -1;

        internal static int SoundsHeard;      // self-check
        internal static string LastSound = "";

        public override void Init()
        {
            Session.On(FixMsg.Darts, OnDarts);
            Session.On(FixMsg.Radio, OnRadio);
            Session.On(FixMsg.Mixer, OnMixer);
            Session.On(FixMsg.Cutter, OnCutter);
            Session.On(FixMsg.Stack, OnStack);
            Session.On(FixMsg.Plate, OnPlate);
            Session.On(FixMsg.Blender, OnBlender);
            Session.On(FixMsg.Sound, OnSound);
            Session.WorldEntered += Clear;
            Session.WorldExited += Clear;
            // A frame or two later: the joiner's Movables sync places the jugs a running mixer needs.
            Session.PlayerReady += p => joiners.Add(new KeyValuePair<int, float>(p.Slot, Time.unscaledTime + 2f));
        }

        private static void Clear()
        {
            stacks.Clear(); knownPutoff.Clear(); knownReturned.Clear(); joiners.Clear(); visualPours.Clear(); heldInDrawer.Clear();
            stackScan = stackPoll = 0f;
        }

        public override void Update()
        {
            if (!Session.Active || !Session.WorldReady) return;
            float dt = Time.unscaledDeltaTime;
            if ((stackScan -= dt) <= 0f) { stackScan = 5f; ScanStacks(); }
            if ((stackPoll -= dt) <= 0f) { stackPoll = 0.25f; PollStacks(); }
            if (joiners.Count > 0) SendJoiners();
            if (visualPours.Count > 0) EndVisualPours();
            if (heldInDrawer.Count > 0) RecountDrawers();
        }

        // ------------------------------------------------------------------ keys

        private static long Key(Component c) => Appliances.KeyOf(c);

        internal static T ByKey<T>(long key, IEnumerable<T> among = null) where T : Component
        {
            foreach (var c in among ?? UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c != null && Key(c) == key) return c;
            Log.Debug($"Fixtures: no {typeof(T).Name} with key {key:X}");
            return null;
        }

        private static void Apply(string where, Action a)
        {
            try { a(); } catch (Exception e) { Guard.Report("Fixtures." + where, e); }
        }

        // ------------------------------------------------------------------ dart board

        private static bool KitchenDarts(DartsShield d) => d.game == DartsShield.GameType.G_501 || d.game == DartsShield.GameType.G_0_PLUS;   // not the PGA minigame

        private static Writer DartsMsg(DartsShield d) =>
            Wire.Begin(FixMsg.Darts).Long(Key(d)).Byte((byte)d.game).Byte((byte)d.stage).Int(F.DartPoints(d)).Int(d.throws);

        private static void SendDarts(DartsShield d)
        {
            if (KitchenDarts(d)) Session.SendAll(DartsMsg(d));
        }

        [HarmonyPatch]
        private static class DartsPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(DartsShield), nameof(DartsShield.ChangeGame));
                yield return AccessTools.Method(typeof(DartsShield), nameof(DartsShield.StartGame));
                yield return AccessTools.Method(typeof(DartsShield), nameof(DartsShield.Hit));
            }
            static void Postfix(DartsShield __instance)
            {
                try { if (Live) SendDarts(__instance); }
                catch (Exception e) { Guard.Report("Fixtures.Darts", e); }
            }
        }

        // Applied the way DartShieldSave.AfterLoad does; Hit itself is not replayed (it moves the knife and slows time).
        private static void OnDarts(Reader r)
        {
            long key = r.Long();
            var game = (DartsShield.GameType)r.Byte();
            var stage = (DartsShield.GameStage)r.Byte();
            int points = r.Int(), throws = r.Int();
            if (game != DartsShield.GameType.G_501 && game != DartsShield.GameType.G_0_PLUS) return;
            if (points < -1000 || points > 100000 || throws < 0 || throws > 1000) return;
            Apply("Darts", () =>
            {
                var d = ByKey<DartsShield>(key);
                if (d == null) return;
                if (stage == DartsShield.GameStage.NotStarted)
                {
                    if (d.stage == stage && d.game == game) return;
                    // ChangeGame flips the game, ends a running one and clears the display.
                    d.game = game == DartsShield.GameType.G_501 ? DartsShield.GameType.G_0_PLUS : DartsShield.GameType.G_501;
                    d.ChangeGame();
                    return;
                }
                if (stage != DartsShield.GameStage.Started && stage != DartsShield.GameStage.Ended) return;
                if (d.stage != DartsShield.GameStage.Started && d.stage != DartsShield.GameStage.Ended) d.StartGame();   // stops the scrolling text, lights the diode
                d.game = game; F.DartPoints(d) = points; d.throws = throws;
                F.DartMode(d);
                if (stage == DartsShield.GameStage.Started) { d.stage = stage; F.DartText(d); return; }
                // Win and Loose write the result themselves; RefreshText shows nothing once the game is over.
                d.stage = stage;
                d.mainText.DOKill(); d.throwsText.DOKill();   // StartGame's RefreshText tween would overwrite the result
                d.mainText.text = game != DartsShield.GameType.G_501 ? "END" : points == 0 ? "WIN!" : "LOOSE";
                d.throwsText.text = throws.ToString();
            });
        }

        // ------------------------------------------------------------------ radio

        // Own music and internet streams come from each player's own files and settings: those modes are shared,
        // what plays in them is not. Only the built-in stations are the same everywhere.
        private static void SendRadio(Radio radio, bool on)
        {
            var ls = radio.GetComponent<RadioLocalStationsMenager>();
            Session.SendAll(Wire.Begin(FixMsg.Radio).Long(Key(radio)).Bool(on).Byte((byte)radio.ActualMode).Int(ls != null ? ls.CurrentStationID : 0));
        }

        [HarmonyPatch]
        private static class RadioSwitchPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Radio), nameof(global::Radio.TryTurnOn));
                yield return AccessTools.Method(typeof(Radio), nameof(global::Radio.TryTurnOff));
            }
            // TurnedOn flips at the end of the frame: send what the click meant.
            static void Postfix(Radio __instance, MethodBase __originalMethod, bool __result)
            {
                try { if (Live && __result) SendRadio(__instance, __originalMethod.Name == nameof(global::Radio.TryTurnOn)); }
                catch (Exception e) { Guard.Report("Fixtures.Radio", e); }
            }
        }

        [HarmonyPatch]
        private static class RadioTunePatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Radio), "NextMode");
                yield return AccessTools.Method(typeof(Radio), nameof(global::Radio.ChangeStation));
            }
            static void Postfix(Radio __instance, MethodBase __originalMethod)
            {
                try
                {
                    if (!Live) return;
                    if (__originalMethod.Name == "NextMode" || __instance.ActualMode == global::Radio.Mode.NormalStations) SendRadio(__instance, __instance.TurnedOn);
                }
                catch (Exception e) { Guard.Report("Fixtures.Radio", e); }
            }
        }

        private static void OnRadio(Reader r)
        {
            long key = r.Long();
            bool on = r.Bool();
            var mode = (Radio.Mode)r.Byte();
            int station = r.Int();
            if (mode < Radio.Mode.InternetStations || mode > Radio.Mode.NormalStations) return;
            Apply("Radio", () =>
            {
                var radio = ByKey<Radio>(key);
                if (radio == null) return;
                if (!on) { radio.TryTurnOff(); return; }
                var ls = radio.GetComponent<RadioLocalStationsMenager>();
                bool pick = mode == Radio.Mode.NormalStations && ls != null && station >= 0 && station < ls.Stations.Count;
                if (!radio.TurnedOn)
                {
                    // As RadioSave.AfterLoad: set mode and station while off, then turn on (once: the switch-on waits a frame).
                    F.RadioSetMode.Invoke(radio, new object[] { mode });
                    if (pick) ls.SetCurrentStation(station);
                    if (radioOnFrame != Time.frameCount) { radioOnFrame = Time.frameCount; radio.TryTurnOn(); }
                    return;
                }
                // Already playing: setting the fields changes nothing you hear, the game's own steps do.
                for (int i = 0; i < 3 && radio.ActualMode != mode; i++) F.RadioNextMode(radio);
                if (pick && ls.CurrentStationID != station) F.RadioPlay(ls, station);
            });
        }

        // ------------------------------------------------------------------ stand mixer

        private static MixContainer JugOf(MixerStand s) =>
            s.GetComponentsInChildren<MixerSpawnPoint>(true).Select(p => p.spawn as MixContainer).FirstOrDefault(j => j != null);

        [HarmonyPatch]
        private static class MixerPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(MixerStand), nameof(MixerStand.StartBlend));
                yield return AccessTools.Method(typeof(MixerStand), nameof(MixerStand.StopBlend));
            }
            static void Prefix(MixerStand __instance, out bool __state) => __state = __instance.IsRunning;
            static void Postfix(MixerStand __instance, bool __state)
            {
                try
                {
                    if (!Live || __instance.IsRunning == __state) return;
                    // Only the jug owner's blades turn pieces into liquid (MixerBladesPatch): the presser takes the jug.
                    if (__instance.IsRunning) { var jug = JugOf(__instance); if (jug != null) Movables.LocalClaim(jug, false); }
                    Session.SendAll(Wire.Begin(FixMsg.Mixer).Long(Key(__instance)).Bool(__instance.IsRunning));
                }
                catch (Exception e) { Guard.Report("Fixtures.Mixer", e); }
            }
        }

        private static void OnMixer(Reader r)
        {
            long key = r.Long();
            bool running = r.Bool();
            Apply("Mixer", () =>
            {
                var s = ByKey<MixerStand>(key);
                if (s == null || s.IsRunning == running) return;
                if (running) s.StartBlend(); else s.StopBlend();
            });
        }

        // Blades on every copy spin (and push), but only the copy whose owner runs the mixer cuts: its destroys and
        // its jug state reach everyone else. Covers the stand mixer's jug and the hand blender.
        [HarmonyPatch(typeof(MixerBlades), "Update")]
        private static class MixerBladesPatch
        {
            static bool Prefix(MixerBlades __instance, List<ProductPart> ___toCut)
            {
                if (!Session.Active || !Session.WorldReady) return true;
                try
                {
                    var go = __instance.mixerObject;
                    IMovable m = go == null ? null : (IMovable)go.GetComponent<MixContainer>() ?? go.GetComponent<global::Blender>();
                    if (m == null || Movables.OwnerOf(m.GlobalId) == Local) return true;
                    ___toCut.Clear();
                    return false;
                }
                catch (Exception e) { Guard.Report("Fixtures.MixerBlades", e); return true; }
            }
        }

        // ------------------------------------------------------------------ hand blender

        [HarmonyPatch]
        private static class BlenderPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(global::Blender), nameof(global::Blender.StartBlend));
                yield return AccessTools.Method(typeof(global::Blender), nameof(global::Blender.StopBlend));
            }
            static void Postfix(global::Blender __instance)
            {
                try
                {
                    if (!Live || (Movables.OwnerOf(__instance.GlobalId) != Local && Movables.HolderOf(__instance) != Local)) return;
                    Session.SendAll(Wire.Begin(FixMsg.Blender).Int(__instance.GlobalId).Bool(__instance.active));
                }
                catch (Exception e) { Guard.Report("Fixtures.Blender", e); }
            }
        }

        private static void OnBlender(Reader r)
        {
            int id = r.Int();
            bool on = r.Bool();
            Apply("Blender", () =>
            {
                if (!(Movables.Find(id) is global::Blender b) || b.active == on) return;
                if (on) b.StartBlend(); else b.StopBlend();
            });
        }

        // ------------------------------------------------------------------ automatic cutter

        private static Writer CutterMsg(AutomaticCutter c) => Wire.Begin(FixMsg.Cutter).Long(Key(c)).Int(F.CutMode(c));

        [HarmonyPatch(typeof(AutomaticCutter), "ChangeCutMode")]
        private static class CutterModePatch
        {
            static void Postfix(AutomaticCutter __instance)
            {
                try { if (Live) Session.SendAll(CutterMsg(__instance)); }
                catch (Exception e) { Guard.Report("Fixtures.CutterMode", e); }
            }
        }

        // The button runs the cut only in the presser's game: it takes the pieces first, so the owners' games
        // don't keep streaming the uncut originals.
        [HarmonyPatch(typeof(AutomaticCutter), "CutProducts")]
        private static class CutterCutPatch
        {
            static void Prefix(AutomaticCutter __instance)
            {
                if (!Live) return;
                try { foreach (var p in F.CutParts(__instance).ProductParts) if (p != null) Movables.LocalClaim(p, false); }
                catch (Exception e) { Guard.Report("Fixtures.CutterCut", e); }
            }
        }

        private static void OnCutter(Reader r)
        {
            long key = r.Long();
            int mode = r.Int();
            Apply("Cutter", () =>
            {
                var c = ByKey<AutomaticCutter>(key);
                var modes = c != null ? F.CutModes(c) : null;
                var diodes = c != null ? F.CutDiodes(c) : null;
                // ChangeCutMode wraps before the last mode (CutProducts reads mode + 1).
                if (modes == null || diodes == null || mode < 0 || mode >= modes.Length - 1 || mode >= diodes.Count || F.CutMode(c) == mode) return;
                foreach (var d in diodes) if (d != null) d.material = F.DiodeOff(c);
                F.CutMode(c) = mode;
                if (diodes[mode] != null) diodes[mode].material = F.DiodeOn(c);
            });
        }

        // ------------------------------------------------------------------ plate stacks: free returns

        private static void ScanStacks()
        {
            stacks.Clear();
            stacks.AddRange(UnityEngine.Object.FindObjectsByType<Stack>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            foreach (var s in stacks)
            {
                if (!knownPutoff.ContainsKey(s)) knownPutoff[s] = s.countOfPutoff;
                if (s is CustomizablePlateStack c && !knownReturned.ContainsKey(c)) knownReturned[c] = new Dictionary<int, int>(F.Returned(c));
            }
        }

        // The stack's free-plate counters change in deferred Drop callbacks: polled, sent as deltas so two players
        // returning or taking at once both count.
        private static void PollStacks()
        {
            foreach (var s in stacks)
            {
                if (s == null) continue;
                if (knownPutoff.TryGetValue(s, out int k) && s.countOfPutoff != k)
                {
                    SendStack(s, -1, s.countOfPutoff - k);
                    knownPutoff[s] = s.countOfPutoff;
                }
                if (!(s is CustomizablePlateStack c) || !knownReturned.TryGetValue(c, out var known)) continue;
                foreach (var kv in F.Returned(c))
                {
                    known.TryGetValue(kv.Key, out int was);
                    if (kv.Value == was) continue;
                    SendStack(s, kv.Key, kv.Value - was);
                    known[kv.Key] = kv.Value;
                }
            }
        }

        private static void SendStack(Stack s, int containerId, int delta) =>
            Session.SendAll(Wire.Begin(FixMsg.Stack).Bool(false).Long(Key(s)).Int(containerId).Int(delta));

        private static void OnStack(Reader r)
        {
            bool absolute = r.Bool();
            long key = r.Long();
            int cid = r.Int(), value = r.Int();
            // The host keeps these in its save: a delta is one or a few plates, a count is never negative.
            if (absolute ? value < 0 || value > 10000 : Math.Abs(value) > 16) return;
            if (absolute && r.Origin != 0) return;
            Apply("Stack", () =>
            {
                var s = stacks.Count > 0 ? ByKey(key, stacks) : null;
                if (s == null) { ScanStacks(); s = ByKey(key, stacks); }   // a stack that came after the last scan
                if (s == null) return;
                if (cid == -1)
                {
                    int now = absolute ? value : Math.Max(0, s.countOfPutoff + value);
                    knownPutoff.TryGetValue(s, out int k);
                    knownPutoff[s] = absolute ? now : k + (now - s.countOfPutoff);   // our own unsent change stays on top
                    s.countOfPutoff = now;
                    return;
                }
                // Only plates the catalog knows are ever returned: a client can't fill the host's table with junk ids.
                if (!(s is CustomizablePlateStack c) || !Game.KitchenServices.Cosmetics.Catalog.TryGetPlate(cid, out _, out _)) return;
                var counts = F.Returned(c);
                if (!knownReturned.TryGetValue(c, out var known)) knownReturned[c] = known = new Dictionary<int, int>(counts);
                counts.TryGetValue(cid, out int cur);
                known.TryGetValue(cid, out int kn);
                int next = absolute ? value : Math.Max(0, cur + value);
                known[cid] = absolute ? next : kn + (next - cur);
                counts[cid] = next;
            });
        }

        // ------------------------------------------------------------------ plate stacks: cosmetic choice

        [HarmonyPatch(typeof(CustomizablePlateStack), nameof(CustomizablePlateStack.ApplyChoice))]
        private static class PlateChoicePatch
        {
            static void Postfix(CustomizablePlateStack __instance, CosmeticChoice choice)
            {
                try { if (Live) Session.SendAll(Wire.Begin(FixMsg.Plate).Str(__instance.StackId).Int(choice.ContainerId).Str(choice.ThemeId)); }
                catch (Exception e) { Guard.Report("Fixtures.PlateChoice", e); }
            }
        }

        private static void OnPlate(Reader r)
        {
            string stackId = r.Str();
            int containerId = r.Int();
            string theme = r.Str();
            Apply("Plate", () =>
            {
                var s = UnityEngine.Object.FindObjectsByType<CustomizablePlateStack>(FindObjectsSortMode.None).FirstOrDefault(x => x.StackId == stackId);
                if (s == null || !F.PlateRegistered(s)) return;
                var choice = new CosmeticChoice(containerId, theme);
                var cos = Game.KitchenServices.Cosmetics;
                // A plate that doesn't exist or doesn't fit the stack would break it (and the host's save).
                if (!cos.Catalog.TryGetPlate(containerId, out var plate, out _) || !plate.IsFitting(s.SizeRank)) return;
                // The host keeps the kitchen's choices in its save; a client only shows them, so its own profile's
                // choices stay its own. A theme this player doesn't own shows the plain material.
                if (Session.IsHost) s.ApplyChoice(choice);
                else F.PlateShow(s, choice);
            });
        }

        // ------------------------------------------------------------------ joiners

        // Not in any save: the dart board's mode (saved only while a game runs) and an ended game; cutter modes, running mixers, the stacks' free plates (StackSave finds stacks by an id
        // they share, the cosmetic stacks' returns aren't saved at all).
        private static void SendJoiners()
        {
            for (int i = joiners.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < joiners[i].Value) continue;
                int slot = joiners[i].Key;
                joiners.RemoveAt(i);
                if (!Session.IsHost || Session.Get(slot) == null) continue;
                Guard.Run("Fixtures.SendFull", () =>
                {
                    int n = 0;
                    foreach (var d in UnityEngine.Object.FindObjectsByType<DartsShield>(FindObjectsSortMode.None))
                        if (KitchenDarts(d) && d.stage != DartsShield.GameStage.Idle) { Session.SendTo(slot, DartsMsg(d)); n++; }
                    foreach (var c in UnityEngine.Object.FindObjectsByType<AutomaticCutter>(FindObjectsSortMode.None))
                        if (F.CutMode(c) != 0) { Session.SendTo(slot, CutterMsg(c)); n++; }
                    foreach (var m in UnityEngine.Object.FindObjectsByType<MixerStand>(FindObjectsSortMode.None))
                        if (m.IsRunning) { Session.SendTo(slot, Wire.Begin(FixMsg.Mixer).Long(Key(m)).Bool(true)); n++; }
                    ScanStacks();
                    foreach (var s in stacks)
                    {
                        Session.SendTo(slot, Wire.Begin(FixMsg.Stack).Bool(true).Long(Key(s)).Int(-1).Int(s.countOfPutoff)); n++;
                        if (s is CustomizablePlateStack c)
                            foreach (var kv in F.Returned(c)) { Session.SendTo(slot, Wire.Begin(FixMsg.Stack).Bool(true).Long(Key(s)).Int(kv.Key).Int(kv.Value)); n++; }
                    }
                    Log.Info($"Fixtures: sent {Session.Get(slot)} {n} fixture states");
                });
            }
        }

        // ------------------------------------------------------------------ shop box: the host's fire decides

        // A burnt or binned shop box respawns as a random box at a random place in each game that saw it go:
        // only the host's spawner makes the new one, which reaches everyone as a new object.
        [HarmonyPatch(typeof(BoxOfStuffSpawner), "SpawnBox")]
        private static class BoxSpawnPatch
        {
            static bool Prefix() => !(Session.IsClient && Session.WorldReady);
        }

        // Fire is the host's: a client's own heat simulation must not burn the box down (and respawn it) first.
        [HarmonyPatch(typeof(BurnPart), nameof(BurnPart.CreateFractured))]
        private static class BoxBurnPatch
        {
            static bool Prefix(BurnPart __instance)
            {
                if (!(Session.IsClient && Session.WorldReady)) return true;
                try { return __instance.GetComponentInParent<BoxOfStuff>() == null; }
                catch (Exception e) { Guard.Report("Fixtures.BoxBurn", e); return true; }
            }
        }

        // ------------------------------------------------------------------ sounds at held tools

        // One-shot sounds at a tool the local player holds or works with (knife cuts, seasoning, pipette...) play
        // only in this game; the results reach the others silently. The receive side plays them at a point, which
        // isn't patched, so nothing echoes. Looping sounds that follow a transform are left alone.
        [HarmonyPatch]
        private static class SoundPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(MasterAudio), nameof(MasterAudio.PlaySound3DAtTransform));
                yield return AccessTools.Method(typeof(MasterAudio), nameof(MasterAudio.PlaySound3DAtTransformAndForget));
            }
            static void Prefix(string sType, Transform sourceTrans, float volumePercentage, string variationName)
            {
                if (!Live || sourceTrans == null || string.IsNullOrEmpty(sType)) return;
                try
                {
                    var m = sourceTrans.GetComponentInParent<IMovable>();
                    if (m == null || !UsedHere(m)) return;
                    float now = Time.unscaledTime;
                    if (now - soundWindow > 1f) { soundWindow = now; soundCount = 0; }
                    if (++soundCount > 10) return;
                    Session.SendAll(Wire.Begin(FixMsg.Sound).Str(sType).Vec3(sourceTrans.position).Float(volumePercentage).Str(variationName), reliable: false);
                }
                catch (Exception e) { Guard.Report("Fixtures.Sound", e); }
            }
        }

        private static bool UsedHere(IMovable m)
        {
            if (Movables.HolderOf(m) == Local || (Player.Me != null && ReferenceEquals(Player.Me.ActiveMovable, m))) return true;
            var csc = WIUtils.Singleton<ContextStrategyController>.Me;
            var cur = csc != null && csc.CurrentContextRelation != null ? csc.CurrentContext : null;
            if (cur == null || Movables.OwnerOf(m.GlobalId) != Local) return false;
            return Related(cur.SrcData, m) || Related(cur.DestData, m);
        }

        private static bool Related(Component d, IMovable m)
        {
            if (d == null) return false;
            Transform a = d.transform, b = m.gameObject.transform;
            return a.IsChildOf(b) || b.IsChildOf(a);
        }

        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        private static void OnSound(Reader r)
        {
            string type = r.Str();
            var pos = r.Vec3();
            float volume = r.Float();
            string variation = r.Str();
            if (!Session.WorldReady || !Finite(volume) || !Finite(pos.x + pos.y + pos.z)) return;
            Apply("Sound", () =>
            {
                MasterAudio.PlaySound3DAtVector3AndForget(type, pos, Mathf.Clamp01(volume), null, 0f, variation == "" ? null : variation);
                SoundsHeard++; LastSound = type;
            });
        }

        // ------------------------------------------------------------------ pour streams of tools others hold

        // Another player's bottle pours only in their game (Movables.MayPour). Here its stream is shown visual-only:
        // no spheres, so nothing is added or drained twice. The 'Seasoning' sound comes from the pourer (SoundPatch).
        [HarmonyPatch(typeof(InfiniteProduct), nameof(InfiniteProduct.StartAdd))]
        private static class PourVisualPatch
        {
            static void Postfix(InfiniteProduct __instance)
            {
                if (!Session.Active || !Session.WorldReady || __instance.AddingStart) return;
                try
                {
                    if (!Movables.IsRemoteHeld(__instance) || !__instance.ShouldCreateParticle || !__instance.StartAddingByAngleEnabled || !(__instance.stats.quantity > 0f)) return;
                    var tr = __instance.virtualProductTransporter;
                    if (tr == null) return;
                    if (__instance.VFXController == null) __instance.VFXController = WIUtils.Singleton<QualityManager>.Me.GetVFX(__instance.VFXParticleType);
                    __instance.AddingStart = true;   // the game's Update ends it (EndAdd) when the bottle tilts back
                    visualPours.Add(__instance);
                    tr.SwitchModeToVisualOnly();
                    tr.SetParticle(__instance.VFXController, __instance.partSpawnPoint, __instance.stats.quantity, __instance.quantityPerSphere * __instance.quantityPerSphereMult,
                        Constants.Me.fluidInfos.StartingFluidsTemperature, F.SphereType(__instance));
                }
                catch (Exception e) { Guard.Report("Fixtures.PourVisual", e); }
            }
        }

        [HarmonyPatch(typeof(InfiniteProduct), nameof(InfiniteProduct.EndAdd))]
        private static class PourVisualEndPatch
        {
            static void Postfix(InfiniteProduct __instance)
            {
                if (visualPours.Count == 0 || !visualPours.Remove(__instance)) return;
                try { __instance.virtualProductTransporter?.SwitchModeToVisualDefault(); }
                catch (Exception e) { Guard.Report("Fixtures.PourVisualEnd", e); }
            }
        }

        // Put down or handed to us mid-pour: stop the show; a real pour starts by itself if it is still tilted.
        private static void EndVisualPours()
        {
            foreach (var ip in visualPours.ToList())
            {
                if (ip == null) { visualPours.Remove(ip); continue; }
                if (!Movables.IsRemoteHeld(ip)) Guard.Run("Fixtures.EndVisualPour", ip.EndAdd);
            }
        }

        // ------------------------------------------------------------------ drawers and items others hold

        // The game keeps the item in hand out of drawer triggers with its InMove layer; another player's held item
        // here isn't on it, so it would block or get parented into drawers it passes. It counts once it is let go.
        [HarmonyPatch(typeof(DrawerItemCollector), "OnTriggerEnter")]
        private static class DrawerEnterPatch
        {
            static bool Prefix(DrawerItemCollector __instance, Collider other)
            {
                if (!Session.Active || !Session.WorldReady || other == null) return true;
                try
                {
                    if (!RemoteCarried(other.transform)) return true;
                    heldInDrawer.Add(new KeyValuePair<DrawerItemCollector, Collider>(__instance, other));
                    return false;
                }
                catch (Exception e) { Guard.Report("Fixtures.DrawerEnter", e); return true; }
            }
        }

        [HarmonyPatch(typeof(DrawerItemCollector), "OnTriggerExit")]
        private static class DrawerExitPatch
        {
            static void Prefix(DrawerItemCollector __instance, Collider other)
            {
                if (heldInDrawer.Count > 0) heldInDrawer.RemoveAll(kv => kv.Key == __instance && kv.Value == other);
            }
        }

        private static bool RemoteCarried(Transform t) { int h = Carrier(t); return h >= 0 && h != Local; }

        // The slot holding this collider's item (or anything it sits in), -1 if nobody.
        private static int Carrier(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                var m = t.GetComponent<IMovable>();
                int h = m != null ? Movables.HolderOf(m) : -1;
                if (h >= 0) return h;
            }
            return -1;
        }

        // Unity won't fire the enter again for a pair already touching: replay it when the item is let go inside.
        private static void RecountDrawers()
        {
            for (int i = heldInDrawer.Count - 1; i >= 0; i--)
            {
                var kv = heldInDrawer[i];
                if (kv.Key == null || kv.Value == null || !kv.Value.enabled || !kv.Value.gameObject.activeInHierarchy) { heldInDrawer.RemoveAt(i); continue; }
                int h = Carrier(kv.Value.transform);
                if (h >= 0 && h != Local) continue;
                heldInDrawer.RemoveAt(i);
                if (h == Local) continue;   // in our hand it is on the game's InMove layer: the game counts it once we let go
                try { F.DrawerEnter.Invoke(kv.Key, new object[] { kv.Value }); }
                catch (Exception e) { Guard.Report("Fixtures.DrawerRecount", e); }
            }
        }
    }
}
