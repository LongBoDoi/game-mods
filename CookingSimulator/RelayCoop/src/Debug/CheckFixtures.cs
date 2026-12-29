using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cosmetics.Plates;
using Cosmetics.Rules;
using DarkTonic.MasterAudio;
using HarmonyLib;
using Stands;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Two copies started with -relaycoop-check-fixtures. Once a client is in, the host works the kitchen fixtures
    // through the game's own calls and tells the client what it should now see; then the client does a few
    // (client -> host path) and the host checks. Each copy logs "SelfTest PASS/FAIL/SKIP: ..." and "SelfTest DONE fixtures".
    public class CheckFixtures : Module
    {
        private const Msg Expect = (Msg)193;
        private enum K : byte { State = 1, DrawerJam = 2, Sound = 3, HostDone = 4, ClientDone = 5 }
        private enum S : byte { Darts = 1, Radio, Mixer, Cutter, Stack, Plate, Blender, Drawer }

        private const float CheckAfter = 2f;
        private static bool enabled, started, clientDone;
        private static float startAt = -1f;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-fixtures") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.PlayerReady += _ => { if (startAt < 0f) startAt = Time.unscaledTime + 10f; };
            Session.WorldExited += () => { startAt = -1f; started = clientDone = false; };
            Log.Info("SelfTest: fixtures check armed");
        }

        public override void Update()
        {
            if (!enabled || started || !Session.IsHost || startAt < 0f || !Session.WorldReady || Time.unscaledTime < startAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(HostRun());
        }

        private static void Pass(string what) => Log.Info($"SelfTest PASS: {what}");
        private static void Fail(string what) => Log.Warn($"SelfTest FAIL: {what}");
        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");
        private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        private static long Key(Component c) => Appliances.KeyOf(c);
        private static T Get<T>(object o, string field) => Traverse.Create(o).Field(field).GetValue<T>();

        // What a fixture shows here, in words both copies compare.
        private static string StateOf(S s, long key)
        {
            switch (s)
            {
                case S.Darts:
                {
                    var d = Fixtures.ByKey<DartsShield>(key);
                    return d == null ? "missing" : $"{d.game}/{d.stage}/{d.Points}/{d.throws}";
                }
                case S.Radio:
                {
                    var r = Fixtures.ByKey<Radio>(key);
                    if (r == null) return "missing";
                    if (!r.TurnedOn) return "off";
                    var ls = r.GetComponent<RadioLocalStationsMenager>();
                    return $"on/{r.ActualMode}" + (r.ActualMode == Radio.Mode.NormalStations ? "/" + ls.CurrentStationID : "");
                }
                case S.Mixer:
                {
                    var m = Fixtures.ByKey<MixerStand>(key);
                    if (m == null) return "missing";
                    var jug = m.GetComponentsInChildren<MixerSpawnPoint>(true).Select(p => p.spawn as MixContainer).FirstOrDefault(j => j != null);
                    return $"running {m.IsRunning}" + (jug != null && m.IsRunning ? $", jug owner P{Movables.OwnerOf(jug.GlobalId) + 1}" : "");
                }
                case S.Cutter:
                {
                    var c = Fixtures.ByKey<AutomaticCutter>(key);
                    return c == null ? "missing" : "mode " + Get<int>(c, "currentCutMode");
                }
                case S.Stack:
                {
                    var st = Fixtures.ByKey<Stack>(key);
                    if (st == null) return "missing";
                    string res = "free " + st.countOfPutoff;
                    if (st is CustomizablePlateStack cs)
                        res += " returned " + string.Join(",", Get<Dictionary<int, int>>(cs, "returnedCounts").Where(kv => kv.Value != 0).OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}x{kv.Value}"));
                    return res;
                }
                case S.Plate:
                {
                    var p = Fixtures.ByKey<CustomizablePlateStack>(key);
                    return p == null ? "missing" : $"plate {p.CurrentChoice.ContainerId} theme '{p.CurrentChoice.ThemeId}' makes {p.idToCreate}";
                }
                case S.Blender:
                {
                    var b = Movables.Find((int)key) as Blender;
                    return b == null ? "missing" : b.active ? "on" : "off";
                }
                case S.Drawer:
                {
                    var d = Fixtures.ByKey<Drawer>(key);
                    return d == null ? "missing" : d.IsDrawerOpen ? "open" : "closed";
                }
            }
            return "?";
        }

        // Let the action settle here, tell the other copy what it should see, give it time to check before the next step.
        private static IEnumerator Step(S s, long key, string what)
        {
            yield return Wait(1.5f);
            string state = StateOf(s, key);
            Log.Info($"SelfTest: {what}: here {state}");
            Session.SendAll(Wire.Begin(Expect).Byte((byte)K.State).Byte((byte)s).Long(key).Str(state).Str(what));
            yield return Wait(CheckAfter + 1.5f);
        }

        private static void OnExpect(Reader r)
        {
            var k = (K)r.Byte();
            switch (k)
            {
                case K.State:
                {
                    var s = (S)r.Byte(); long key = r.Long(); string want = r.Str(), what = r.Str();
                    Plugin.Instance.StartCoroutine(CheckState(s, key, want, what, r.Origin));
                    break;
                }
                case K.DrawerJam: { long key = r.Long(); Plugin.Instance.StartCoroutine(Jam(key)); break; }
                case K.Sound:
                {
                    string name = r.Str(); int before = Fixtures.SoundsHeard;
                    Plugin.Instance.StartCoroutine(CheckSound(name, before, r.Origin));
                    break;
                }
                case K.HostDone: if (Session.IsClient) Plugin.Instance.StartCoroutine(ClientRun()); break;
                case K.ClientDone: clientDone = true; break;
            }
        }

        private static IEnumerator CheckState(S s, long key, string want, string what, int origin)
        {
            yield return Wait(CheckAfter);
            string here;
            try { here = StateOf(s, key); } catch (System.Exception e) { here = "check threw " + e.Message; }
            string line = $"{what} (P{origin + 1}): there {want} | here {here}";
            if (here == want) Pass(line); else Fail(line);
        }

        private static IEnumerator CheckSound(string name, int before, int origin)
        {
            yield return Wait(1.5f);
            string line = $"sound '{name}' at P{origin + 1}'s held item heard here: {Fixtures.SoundsHeard - before} sound(s), last '{Fixtures.LastSound}'";
            if (Fixtures.SoundsHeard > before) Pass(line); else Fail(line);
        }

        // Something in front of the drawer in this copy only (another player's pot): the other player's close must still close it here.
        private static IEnumerator Jam(long key)
        {
            var d = Fixtures.ByKey<Drawer>(key);
            var fake = Object.FindFirstObjectByType<MovablePhysics>();
            var list = d != null ? Get<List<MovablePhysics>>(d, "invalidItems") : null;
            if (list == null || fake == null) { Log.Warn("SelfTest: can't jam the drawer here"); yield break; }
            list.Add(fake);
            Log.Info($"SelfTest: put {fake.name} in the way of {SceneKeys.Path(d)} here");
            yield return Wait(12f);
            list.Remove(fake);
        }

        private static IEnumerator HostRun()
        {
            Log.Info("SelfTest: fixtures check starts (host)");
            yield return Guarded(Darts());
            yield return Guarded(RadioRun());
            yield return Guarded(Cutter("P1"));
            yield return Guarded(Mixer());
            yield return Guarded(HandBlender());
            yield return Guarded(Stacks("P1"));
            yield return Guarded(PlateChoice());
            yield return Guarded(Sound());
            yield return Guarded(DrawerRun());
            Skip("pour stream of a bottle another player tilts", "needs a bottle tilted in the other player's hand, which code can't drive");
            Skip("another player's held item passing an open drawer", "needs the other player to carry an item through the drawer's trigger");
            Session.SendAll(Wire.Begin(Expect).Byte((byte)K.HostDone));
            for (float t = 0f; t < 120f && !clientDone; t += 1f) yield return Wait(1f);
            yield return Wait(CheckAfter + 2f);
            Log.Info("SelfTest DONE fixtures");
        }

        private static IEnumerator ClientRun()
        {
            Log.Info("SelfTest: fixtures check starts (client)");
            yield return Wait(2f);
            yield return Guarded(Cutter("P" + (Session.LocalSlot + 1)));
            yield return Guarded(Stacks("P" + (Session.LocalSlot + 1)));
            yield return Guarded(BoxSpawn());
            Session.SendAll(Wire.Begin(Expect).Byte((byte)K.ClientDone));
            yield return Wait(CheckAfter + 2f);
            Log.Info("SelfTest DONE fixtures");
        }

        // One broken step must not stop the rest.
        private static IEnumerator Guarded(IEnumerator e)
        {
            while (true)
            {
                object cur;
                try { if (!e.MoveNext()) yield break; cur = e.Current; }
                catch (System.Exception ex) { Fail($"check step threw {ex}"); yield break; }
                yield return cur;
            }
        }

        private static IEnumerator Darts()
        {
            var d = Object.FindFirstObjectByType<DartsShield>();
            if (d == null) { Skip("dart board", "no dart board in this kitchen"); yield break; }
            if (d.game != DartsShield.GameType.G_501 && d.game != DartsShield.GameType.G_0_PLUS) { Skip("dart board", "it is in the PGA minigame mode"); yield break; }
            long key = Key(d);
            d.ChangeGame();
            yield return Step(S.Darts, key, "dart board mode changed");
            d.StartGame();
            yield return Step(S.Darts, key, "dart board game started");
            if (d.PlayerOnPlace)
            {
                var knife = new GameObject("RelayCoop check knife");
                d.Hit(20, Vector3.zero, knife);
                Object.Destroy(knife);
                yield return Step(S.Darts, key, "dart board scored a 20");
            }
            else Skip("dart board hit", "the player stands at the board, which doesn't count throws");
            d.ChangeGame();
            yield return Step(S.Darts, key, "dart board back to not started");
        }

        private static IEnumerator RadioRun()
        {
            var radio = Object.FindFirstObjectByType<Radio>();
            if (radio == null) { Skip("radio", "no radio in this kitchen"); yield break; }
            long key = Key(radio);
            bool wasOn = radio.TurnedOn;
            if (wasOn) { radio.TryTurnOff(); yield return Step(S.Radio, key, "radio turned off"); }
            radio.TryTurnOn();
            yield return Step(S.Radio, key, "radio turned on");
            if (radio.ActualMode == Radio.Mode.NormalStations)
            {
                radio.ChangeStation(true);
                yield return Step(S.Radio, key, "radio next station");
            }
            else Skip("radio station", $"the radio plays {radio.ActualMode}, which is each player's own");
            if (!wasOn) { radio.TryTurnOff(); yield return Step(S.Radio, key, "radio turned off"); }
        }

        private static IEnumerator Cutter(string who)
        {
            var c = Object.FindFirstObjectByType<AutomaticCutter>();
            if (c == null) { Skip($"automatic cutter mode ({who})", "no automatic cutter in this kitchen"); yield break; }
            AccessTools.Method(typeof(AutomaticCutter), "ChangeCutMode").Invoke(c, null);
            yield return Step(S.Cutter, Key(c), $"automatic cutter mode changed by {who}");
        }

        private static IEnumerator Mixer()
        {
            var m = Object.FindObjectsByType<MixerStand>(FindObjectsSortMode.None).FirstOrDefault(x => x.OnSwitchOn != null && !x.IsRunning);
            if (m == null) { Skip("stand mixer", "no stand mixer with its jug on it here"); yield break; }
            long key = Key(m);
            m.StartBlend();
            yield return Step(S.Mixer, key, "stand mixer switched on (presser owns the jug)");
            m.StopBlend();
            yield return Step(S.Mixer, key, "stand mixer switched off");
        }

        private static IEnumerator HandBlender()
        {
            var b = Object.FindObjectsByType<Blender>(FindObjectsSortMode.None)
                .FirstOrDefault(x => !x.active && Movables.OwnerOf(x.GlobalId) == Session.LocalSlot && Movables.HolderOf(x) < 0);
            if (b == null) { Skip("hand blender", "no hand blender of ours here"); yield break; }
            b.StartBlend();
            yield return Step(S.Blender, b.GlobalId, "hand blender on");
            b.StopBlend();
            yield return Step(S.Blender, b.GlobalId, "hand blender off");
        }

        // What a returned plate does (the Drop callback's countOfPutoff++ / OnPlateReturned), then a free take.
        private static IEnumerator Stacks(string who)
        {
            var all = Object.FindObjectsByType<Stack>(FindObjectsSortMode.None).Where(s => s.gameObject.activeInHierarchy).ToList();
            var plain = all.FirstOrDefault(s => !(s is CustomizablePlateStack));
            if (plain == null) Skip($"plate stack free returns ({who})", "no plain stack here");
            else
            {
                long key = Key(plain);
                plain.countOfPutoff++;
                yield return Step(S.Stack, key, $"plate returned to a stack by {who}");
                plain.countOfPutoff--;
                yield return Step(S.Stack, key, $"free plate taken from a stack by {who}");
            }
            var custom = all.OfType<CustomizablePlateStack>().FirstOrDefault();
            if (custom == null) { Skip($"cosmetic stack returns ({who})", "no customizable plate stack here"); yield break; }
            var counts = Get<Dictionary<int, int>>(custom, "returnedCounts");
            int id = custom.idToCreate;
            counts.TryGetValue(id, out int n);
            counts[id] = n + 1;
            yield return Step(S.Stack, Key(custom), $"plate returned to a cosmetic stack by {who}");
            counts.TryGetValue(id, out n);
            counts[id] = n - 1;
            yield return Step(S.Stack, Key(custom), $"free plate taken from a cosmetic stack by {who}");
        }

        private static IEnumerator PlateChoice()
        {
            var cos = Game.KitchenServices?.Cosmetics;
            CustomizablePlateStack stack = null;
            CosmeticChoice pick = default;
            foreach (var s in Object.FindObjectsByType<CustomizablePlateStack>(FindObjectsSortMode.None))
            {
                if (cos == null || !Get<bool>(s, "isRegistered")) continue;
                foreach (var set in cos.Availability.GetFittingSets(s.SizeRank))
                foreach (var plate in cos.Availability.GetFittingPlates(set, s.SizeRank))
                {
                    var c = CosmeticChoice.BasePlate(plate.ContainerId);
                    if (stack == null && c != s.CurrentChoice && cos.Availability.IsUsable(c, s.SizeRank)) { stack = s; pick = c; }
                }
            }
            if (stack == null) { Skip("plate stack style", "no customizable stack with another plain plate to pick"); yield break; }
            var was = stack.CurrentChoice;
            long key = Key(stack);
            stack.ApplyChoice(pick);
            yield return Step(S.Plate, key, "plate stack style changed");
            stack.ApplyChoice(was);
            yield return Step(S.Plate, key, "plate stack style changed back");
        }

        // A one-shot sound at the item in our hand plays in the other game too.
        private static IEnumerator Sound()
        {
            var me = Player.Me;
            var actions = Singleton<ActionsManager>.Me;
            var item = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).OfType<IMovable>()
                .Where(m => (m is ProductPart || m is Container) && m.OwnerSpawnPoint != null && !(m.OwnerSpawnPoint is PlayerHandSpawnPoint)
                            && Movables.HolderOf(m) < 0 && !m.IsMoving && m.gameObject.activeInHierarchy)
                .OrderBy(m => Vector3.Distance(m.gameObject.transform.position, me.transform.position)).FirstOrDefault();
            if (item == null || actions == null) { Skip("sound at a held item", "nothing loose to pick up"); yield break; }
            var from = item.OwnerSpawnPoint;
            actions.Pick(item);
            yield return Wait(2.5f);
            if (me.HandSpawnPoint.spawn != item) { Skip("sound at a held item", "the pick didn't land in the hand"); yield break; }
            // The expectation goes first: the client counts sounds heard from when it arrives.
            Session.SendAll(Wire.Begin(Expect).Byte((byte)K.Sound).Str("PlateOnTable"));
            yield return Wait(0.5f);
            MasterAudio.PlaySound3DAtTransformAndForget("PlateOnTable", item.gameObject.transform);
            yield return Wait(3f);
            actions.Drop(from);
            yield return Wait(2.5f);
            if (me.HandSpawnPoint.spawn == item) { actions.Throw(item, addForce: false); yield return Wait(2f); }
        }

        private static IEnumerator DrawerRun()
        {
            var d = Object.FindObjectsByType<Drawer>(FindObjectsSortMode.None)
                .FirstOrDefault(x => x.gameObject.activeInHierarchy && !x.IsDrawerOpen && Get<bool>(x, "canHoldMovableItems") && !Get<bool>(x, "_checkDoors"));
            if (d == null) { Skip("drawer close with something in its way", "no closed item drawer without doors here"); yield break; }
            long key = Key(d);
            d.Open(false);
            yield return Step(S.Drawer, key, "drawer opened");
            Session.SendAll(Wire.Begin(Expect).Byte((byte)K.DrawerJam).Long(key));
            yield return Wait(1.5f);
            d.Close();
            yield return Wait(1f);
            yield return Step(S.Drawer, key, "drawer closed though something is in its way there");
        }

        // A client's spawner never makes a shop box of its own: the host's new box comes over the network.
        private static IEnumerator BoxSpawn()
        {
            var sp = TemporalSingleton<BoxOfStuffSpawner>.Me;
            if (sp == null || sp.boxesPrefabs.Count == 0) { Skip("shop box respawn", "no box spawner here"); yield break; }
            int before = Object.FindObjectsByType<BoxOfStuff>(FindObjectsSortMode.None).Length;
            AccessTools.Method(typeof(BoxOfStuffSpawner), "SpawnBox").Invoke(sp, null);
            yield return Wait(1.5f);
            int after = Object.FindObjectsByType<BoxOfStuff>(FindObjectsSortMode.None).Length;
            string line = $"client's box spawner makes no box of its own: {before} box(es) before, {after} after";
            if (after == before) Pass(line); else Fail(line);
        }
    }
}
