#pragma warning disable CS0618, CS0612 // ProductPartStats.productID, FluidInfos.MixtureID
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Checks of the item-level sync (MovablesItems, the state sigs), for two copies started with -relaycoop-check-items.
    // The host does real things through the game's own code, or asks the client to; whichever copy did it tells the
    // other what it should now see. Logs "SelfTest PASS/FAIL/SKIP: ..." per check and "SelfTest DONE items" at the end.
    public class CheckItems : Module
    {
        private const Msg Check = (Msg)190;
        private enum Kind : byte
        {
            Thermal = 1, Flavour = 2, Fluid = 3, Blender = 4, Busy = 5, Skewer = 6, PackLeft = 7, Tongs = 8,
            DoTaste = 20, DoTakePiece = 21, DoBusy = 22, DoUnbusy = 23, Done = 30,
        }

        private bool enabled;
        private static bool started;
        private static float readyAt = -1f;
        private static ContextObjects fakeMode;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-items") >= 0;
            if (!enabled) return;
            Session.On(Check, OnCheck);
            Session.PlayerReady += _ => { if (readyAt < 0f) readyAt = Time.unscaledTime + 8f; };
            Session.WorldExited += () => { readyAt = -1f; started = false; EndFakeMode(); };
            Log.Info("SelfTest: item checks armed");
        }

        public override void Update()
        {
            if (!enabled || started || !Session.IsHost || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Run());
        }

        private static void Pass(bool ok, string what) { if (ok) Log.Info($"SelfTest PASS: {what}"); else Log.Warn($"SelfTest FAIL: {what}"); }
        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");

        private static void Send(Kind k, int id, string name, System.Action<Writer> extra = null)
        {
            var w = Wire.Begin(Check).Byte((byte)k).Int(id);
            extra?.Invoke(w);
            Session.SendAll(w.Str(name));
        }

        private static IEnumerable<T> Tracked<T>() where T : MonoBehaviour =>
            Object.FindObjectsByType<T>(FindObjectsSortMode.None)
                .Where(x => x is IMovable m && x.gameObject.activeInHierarchy && Movables.Find(m.GlobalId) != null && Movables.HolderOf(m) < 0 && !m.IsMoving && !Movables.IsLocalOnly(m))
                .OrderBy(x => Vector3.Distance(x.transform.position, Player.Me.transform.position));

        private static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        // ------------------------------------------------------------------ host

        private static IEnumerator Run()
        {
            Log.Info("SelfTest: item checks start");
            yield return Guarded(Thermal());
            yield return Guarded(Fluids());
            yield return Guarded(BlenderOnOff());
            yield return Guarded(BusyBothWays());
            yield return Guarded(Pack());
            yield return Guarded(Skewering());
            yield return Guarded(Tongs());
            Skip("pipette drops on a skewered piece", "needs the pipette's skewer mode, driven by input");
            Skip("melting butter destroyed by its owner only", "no melting ingredient is set up by code here");
            yield return Wait(3f);
            Send(Kind.Done, 0, "");
            Log.Info("SelfTest DONE items");
        }

        // A check's coroutine that throws must not end the rest.
        private static IEnumerator Guarded(IEnumerator e)
        {
            while (true)
            {
                object cur;
                try { if (!e.MoveNext()) yield break; cur = e.Current; }
                catch (System.Exception ex) { Log.Warn($"SelfTest FAIL: item check threw {ex.GetType().Name}: {ex.Message}"); yield break; }
                yield return cur;
            }
        }

        // 1) food cooked past ideal (crossed 120, now 110): the others see overcooked, not perfect
        private static IEnumerator Thermal()
        {
            var part = Tracked<ProductPart>().FirstOrDefault(p => p.stats?.thermalGoodness?.Areas != null && p.stats.thermalGoodness.Areas.Count > 0 && p.OwnerSkewer == null);
            if (part == null) { Skip("overcooked doneness", "no loose ingredient here"); yield break; }
            Movables.LocalClaim(part, false);
            yield return Wait(1.5f);
            var a = part.stats.thermalGoodness.Areas[0];
            var gt = GoodnessTypes.Array[0];
            a.SetPointValue(gt, 110f); a.SetPointThresholdMet(gt);
            a.VisualValue = 110f; a.VisualThresholdMet = true;
            yield return Wait(2.5f);
            Send(Kind.Thermal, part.GlobalId, part.name, w => w.Float(a.GetPointValue(gt)).Float(a.VisualValue));
            yield return Wait(2f);
        }

        // 2) seasoning alone (no amount change) reaches the others; 3) tasting a pot the host holds (forced content)
        private static IEnumerator Fluids()
        {
            var c = Tracked<Container>().FirstOrDefault(x => x.water != null && !(x is Pipette) && !(x is MixContainer) && !x.IsAnyFluid && x.OwnerSpawnPoint != null && x.FluidsMaxVolume > 50f);
            if (c == null) { Skip("pot seasoning and tasting", "no empty pot or bowl here"); yield break; }
            var pm = TemporalSingleton<ProductsManager>.Me;
            int mixId = Constants.Me.fluidInfos.MixtureID;
            int key = pm?.Products?.Select(g => g.id).FirstOrDefault(id => id != mixId && pm.GetProductTemplate(id) != null) ?? 0;
            if (pm == null || key == 0) { Skip("pot seasoning and tasting", "no products here"); yield break; }
            Movables.LocalClaim(c, false);
            yield return Wait(1f);
            var mix = pm.GetProductGroup(mixId).stats.CloneToPartStats(mixId, ProductType.Liquid, 50f);
            if (mix.takenFlavours == null) mix.takenFlavours = new Dictionary<int, float>();
            mix.takenFlavours[key] = 20f;
            float qty = Mathf.Min(50f, c.FluidsMaxVolume * 0.3f);
            c.AddFluidToContainer(mix, qty, 20f);
            yield return Wait(2.5f);
            var inPot = c.virtualProductPartStats.FirstOrDefault(v => v.productID == mixId);
            if (inPot == null) { Skip("pot seasoning and tasting", $"{c.name} took no liquid"); yield break; }
            inPot.takenFlavours[key] = (inPot.takenFlavours.TryGetValue(key, out var f) ? f : 0f) * 1.5f + 5f;
            yield return Wait(2.5f);
            Send(Kind.Flavour, c.GlobalId, c.name, w => w.Int(key).Float(inPot.takenFlavours[key]).Float(c.FluidsQuantity));
            yield return Wait(2.5f);

            var from = c.OwnerSpawnPoint;
            var actions = Singleton<ActionsManager>.Me;
            if (!actions.Pick(c)) { Skip("tasting a pot another player holds", $"couldn't pick {c.name} up"); yield break; }
            yield return Wait(2.5f);
            Send(Kind.DoTaste, c.GlobalId, c.name);
            yield return Wait(5f);   // the client tastes, then tells us what it has (Fluid)
            yield return PutDown(c, from);
        }

        // 4) a hand blender switched on in hand runs on the others' screens too, and only its holder blends
        private static IEnumerator BlenderOnOff()
        {
            var b = Tracked<Blender>().FirstOrDefault();
            if (b == null) { Skip("hand blender on/off", "no hand blender here"); yield break; }
            var from = b.OwnerSpawnPoint;
            if (!Singleton<ActionsManager>.Me.Pick(b)) { Skip("hand blender on/off", "couldn't pick it up"); yield break; }
            yield return Wait(2.5f);
            b.StartBlend();
            yield return Wait(2.5f);
            Send(Kind.Blender, b.GlobalId, b.name + " on", w => w.Bool(true));
            yield return Wait(2f);
            b.StopBlend();
            yield return Wait(2.5f);
            Send(Kind.Blender, b.GlobalId, b.name + " off", w => w.Bool(false));
            yield return Wait(2f);
            yield return PutDown(b, from);
        }

        // 5) a mode on a target marks it busy for the others (host's mode, then the client's through the host)
        private static IEnumerator BusyBothWays()
        {
            var targets = Tracked<Container>().Where(x => !(x is Pipette)).Take(2).ToList();
            if (targets.Count < 2) { Skip("mode target locked for the others", "fewer than two pots or plates here"); yield break; }
            var mine = targets[0];
            Movables.LocalClaim(mine, false);
            yield return Wait(1f);
            if (!StartFakeMode()) { Skip("mode target locked for the others", "no mode controller"); yield break; }
            Movables.OnModeEntered(mine);
            yield return Wait(1.5f);
            Send(Kind.Busy, mine.GlobalId, mine.name + " in P1's mode", w => w.Int(Session.LocalSlot));
            yield return Wait(2.5f);
            EndFakeMode();
            yield return Wait(1.5f);
            Send(Kind.Busy, mine.GlobalId, mine.name + " after P1's mode", w => w.Int(-1));
            yield return Wait(2.5f);

            var theirs = targets[1];
            Send(Kind.DoBusy, theirs.GlobalId, theirs.name);
            yield return Wait(3f);
            Pass(Movables.BusyOf(theirs.GlobalId) >= 1 && Movables.BusyElsewhere(theirs, false),
                $"{theirs.name} in the client's mode is locked here: busy by {Movables.BusyOf(theirs.GlobalId) + 1} (0 = nobody)");
            Send(Kind.DoUnbusy, theirs.GlobalId, theirs.name);
            yield return Wait(3f);
            Pass(Movables.BusyOf(theirs.GlobalId) < 0, $"{theirs.name} free here after the client's mode: busy by {Movables.BusyOf(theirs.GlobalId) + 1} (0 = nobody)");
        }

        // 6) the client takes one piece from a pack the host owns: the host's pack has one less
        private static IEnumerator Pack()
        {
            var p = Tracked<InfiniteSpawnProduct>().FirstOrDefault(x => x.stats != null && x.stats.quantity > 2f * Mathf.Max(1f, x.spawnQuantity));
            if (p == null) { Skip("one piece taken from a pack", "no pack with pieces here"); yield break; }
            Movables.LocalClaim(p, false);
            yield return Wait(2f);
            Send(Kind.DoTakePiece, p.GlobalId, p.name);
            yield return Wait(5f);   // the client takes it and tells us its amount (PackLeft)
        }

        // 7) a piece goes onto a skewer and comes off again, the game's own animated way
        private static IEnumerator Skewering()
        {
            var sk = Tracked<Skewer>().FirstOrDefault(s => s.AttachedProducts.Count == 0);
            var part = sk == null ? null : Tracked<ProductPart>().FirstOrDefault(p => p.OwnerSkewer == null && p.Sliceable != null && !p.BlockSpearOnSkewer && p.myRenderer != null);
            if (sk == null || part == null) { Skip("skewering", sk == null ? "no skewer here" : "no ingredient to skewer"); yield break; }
            var spot = part.OwnerSpawnPoint;
            Movables.LocalClaim(sk, false);
            Movables.LocalClaim(part, false);
            yield return Wait(1f);
            sk.AttachProductPart(part);
            yield return Wait(4f);
            if (part.OwnerSkewer != sk) { Skip("skewering", $"the game didn't put {part.name} on {sk.name}"); yield break; }
            Send(Kind.Skewer, part.GlobalId, part.name + " on " + sk.name, w => w.Int(sk.GlobalId).Bool(true).Vec3(part.transform.localPosition));
            yield return Wait(2.5f);
            if (spot == null || spot.spawn != null) spot = FreeSpots().FirstOrDefault();
            if (spot == null) { Skip("taking a piece off a skewer", "no free spot"); yield break; }
            sk.DetachProductPart(part, spot);
            yield return Wait(4f);
            Send(Kind.Skewer, part.GlobalId, part.name + " off " + sk.name, w => w.Int(sk.GlobalId).Bool(false).Vec3(Vector3.zero));
            yield return Wait(2.5f);
        }

        // 8) tongs pick a piece up: the others' copy neither grabs it nor locks their hand
        private static IEnumerator Tongs()
        {
            var fork = Tracked<Fork>().FirstOrDefault();
            if (fork == null) { Skip("tongs pick-up", "no tongs here"); yield break; }
            var actions = Singleton<ActionsManager>.Me;
            var from = fork.OwnerSpawnPoint;
            if (!actions.Pick(fork)) { Skip("tongs pick-up", "couldn't pick the tongs up"); yield break; }
            yield return Wait(2.5f);
            var part = Tracked<ProductPart>().FirstOrDefault(p => p.OwnerSkewer == null);
            if (part != null) actions.Pick(part);
            yield return Wait(3f);
            if (part == null || fork.partAttached != part) Skip("tongs pick-up", "the tongs didn't take a piece here");
            else
            {
                Send(Kind.Tongs, fork.GlobalId, fork.name, w => w.Int(part.GlobalId));
                yield return Wait(2.5f);
                fork.ReleaseProduct();
                yield return Wait(2f);
            }
            yield return PutDown(fork, from);
        }

        private static List<SpawnPoint> FreeSpots() =>
            Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None)
                .Where(s => s.spawn == null && s.GetType() == typeof(SpawnPoint) && s.gameObject.activeInHierarchy && s.GetComponentInParent<IMovable>() == null)
                .OrderBy(s => Vector3.Distance(s.transform.position, Player.Me.transform.position)).Take(10).ToList();

        private static IEnumerator PutDown(IMovable m, SpawnPoint from)
        {
            var spots = FreeSpots();
            if (from != null && from.spawn == null) spots.Insert(0, from);
            foreach (var s in spots)
            {
                if (!ReferenceEquals(Player.Me.HandSpawnPoint.spawn, m)) yield break;
                Singleton<ActionsManager>.Me.Drop(s);
                yield return Wait(2f);
            }
            if (ReferenceEquals(Player.Me.HandSpawnPoint.spawn, m)) Singleton<ActionsManager>.Me.Throw(m, addForce: false);
        }

        // What a mode sets while it runs (as SelfTest does): only the controller's relation, nothing input-driven.
        private static bool StartFakeMode()
        {
            var csc = Singleton<ContextStrategyController>.Me;
            if (csc == null || csc.CurrentContextRelation != null) return false;
            fakeMode = ScriptableObject.CreateInstance<ContextObjects>();
            HarmonyLib.Traverse.Create(csc).Property("CurrentContextRelation").SetValue(fakeMode);
            return true;
        }

        private static void EndFakeMode()
        {
            if (fakeMode == null) return;
            var csc = Singleton<ContextStrategyController>.Me;
            if (csc != null && csc.CurrentContextRelation == fakeMode) HarmonyLib.Traverse.Create(csc).Property("CurrentContextRelation").SetValue(null);
            Object.Destroy(fakeMode);
            fakeMode = null;
        }

        // ------------------------------------------------------------------ both

        private static void OnCheck(Reader r)
        {
            var kind = (Kind)r.Byte();
            int id = r.Int();
            int origin = r.Origin;
            switch (kind)
            {
                case Kind.Thermal: { float point = r.Float(), vis = r.Float(); string name = r.Str(); Later(() =>
                {
                    var p = Movables.Find(id) as ProductPart;
                    var a = p?.stats?.thermalGoodness?.Areas?.FirstOrDefault();
                    float hp = a != null ? a.GetPointValue(GoodnessTypes.Array[0]) : -1f, hv = a != null ? a.VisualValue : -1f;
                    Pass(Mathf.Abs(hp - point) < 0.6f && Mathf.Abs(hv - vis) < 0.6f, $"{name} overcooked here too: points {hp:0.0} (P{origin + 1}: {point:0.0}), look {hv:0.0} (P{origin + 1}: {vis:0.0})");
                }); break; }
                case Kind.Flavour: { int key = r.Int(); float val = r.Float(), qty = r.Float(); string name = r.Str(); Later(() =>
                {
                    var c = Movables.Find(id) as Container;
                    var mix = c?.virtualProductPartStats.FirstOrDefault(v => v.productID == Constants.Me.fluidInfos.MixtureID);
                    float here = mix != null && mix.takenFlavours.TryGetValue(key, out var f) ? f : -1f;
                    Pass(Mathf.Abs(here - val) < 0.02f * val + 0.01f && c != null && Mathf.Abs(c.FluidsQuantity - qty) < 0.5f,
                        $"{name} seasoned without more liquid: flavour {key} here {here:0.00} (P{origin + 1}: {val:0.00}), {(c != null ? c.FluidsQuantity : -1f):0.0} ml (P{origin + 1}: {qty:0.0})");
                    // While P1 owns it, only P1's copy spills (it isn't held now, so this game must not leak it)
                    if (c != null) Pass(!Movables.MayLeak(c), $"{name} owned by P{Movables.OwnerOf(id) + 1} doesn't spill in this game");
                }); break; }
                case Kind.Fluid: { float before = r.Float(), qty = r.Float(); string name = r.Str(); Later(() =>
                {
                    var c = Movables.Find(id) as Container;
                    float here = c != null ? c.FluidsQuantity : -1f;
                    // The taste must have changed the amount there, or matching here proves nothing.
                    Pass(Mathf.Abs(before - qty) > 0.001f && Mathf.Abs(here - qty) < 0.01f, $"{name} tasted by P{origin + 1} while P{Session.LocalSlot + 1} holds it: {here:0.000} ml here, {before:0.000} -> {qty:0.000} there");
                }); break; }
                case Kind.Blender: { bool on = r.Bool(); string name = r.Str(); Later(() =>
                {
                    var b = Movables.Find(id) as Blender;
                    Pass(b != null && b.active == on, $"{name} here too: {(b == null ? "missing" : b.active ? "on" : "off")}");
                    if (b != null && on) Pass(!Movables.MayBlend(b.gameObject), $"{name} blends only in its holder's game");
                }); break; }
                case Kind.Busy: { int slot = r.Int(); string name = r.Str(); Later(() =>
                {
                    var m = Movables.Find(id);
                    int busy = Movables.BusyOf(id);
                    bool locked = m != null && Movables.BusyElsewhere(m, false);
                    Pass(m != null && busy == slot && locked == (slot >= 0), $"{name}: busy by {(busy < 0 ? "nobody" : "P" + (busy + 1))} here, picks {(locked ? "refused" : "allowed")}");
                }); break; }
                case Kind.Skewer: { int sk = r.Int(); bool on = r.Bool(); var lp = r.Vec3(); string name = r.Str(); Later(() =>
                {
                    var p = Movables.Find(id) as ProductPart;
                    var s = Movables.Find(sk) as Skewer;
                    bool here = p != null && s != null && p.OwnerSkewer == s && p.transform.parent == s.transform && s.AttachedProducts.Contains(p);
                    float off = here ? Vector3.Distance(p.transform.localPosition, lp) : 0f;
                    Pass(p != null && s != null && here == on && off < 0.02f, $"{name}: {(here ? $"on it here, {off * 100f:0.0} cm off" : "not on it here")}");
                }, 2f); break; }
                case Kind.PackLeft: { float qty = r.Float(); string name = r.Str(); Later(() =>
                {
                    var p = Movables.Find(id) as InfiniteProduct;
                    float here = p?.stats != null ? p.stats.quantity : -1f;
                    Pass(Mathf.Abs(here - qty) < 0.01f, $"{name} after P{origin + 1} took a piece: {here:0.00} here, {qty:0.00} there");
                }); break; }
                case Kind.Tongs: { int part = r.Int(); string name = r.Str(); Later(() =>
                {
                    var f = Movables.Find(id) as Fork;
                    Pass(f != null && f.partAttached == null, $"{name} used by P{origin + 1}: our copy grabbed {(f == null ? "(missing)" : f.partAttached == null ? "nothing" : f.partAttached.name)}");
                }); break; }
                case Kind.DoTaste: { string name = r.Str(); Plugin.Instance.StartCoroutine(Guarded(Taste(id, name))); break; }
                case Kind.DoTakePiece: { string name = r.Str(); Plugin.Instance.StartCoroutine(Guarded(TakePiece(id, name))); break; }
                case Kind.DoBusy:
                case Kind.DoUnbusy: { string name = r.Str();
                    if (kind == Kind.DoUnbusy) { EndFakeMode(); break; }
                    var m = Movables.Find(id);
                    if (m != null && StartFakeMode()) Movables.OnModeEntered(m as Component);
                    else Log.Warn($"SelfTest FAIL: {name} for a mode: {(m == null ? "missing here" : "already in a mode")}");
                    break; }
                case Kind.Done: r.Str(); Plugin.Instance.StartCoroutine(Finish()); break;
            }
        }

        private static IEnumerator Finish() { yield return Wait(4f); Log.Info("SelfTest DONE items"); }

        private static IEnumerator Taste(int id, string name)
        {
            var c = Movables.Find(id) as Container;
            if (c == null || !c.IsAnyFluid) { Log.Warn($"SelfTest FAIL: {name} to taste: {(c == null ? "missing" : "empty")} here"); yield break; }
            Pass(!Movables.MayLeak(c), $"{name} held by P{Movables.HolderOf(c) + 1} doesn't spill in this game");
            float before = c.FluidsQuantity;
            c.TasteContent();
            yield return Wait(1.5f);
            Log.Info($"SelfTest: tasted {name}: {before:0.00} -> {c.FluidsQuantity:0.00} ml");
            Send(Kind.Fluid, id, name, w => w.Float(before).Float(c.FluidsQuantity));
        }

        private static IEnumerator TakePiece(int id, string name)
        {
            var p = Movables.Find(id) as InfiniteSpawnProduct;
            if (p == null) { Log.Warn($"SelfTest FAIL: pack {name} missing here"); yield break; }
            float before = p.stats.quantity;
            var piece = p.SpawnSingleProduct();
            yield return Wait(2f);
            Log.Info($"SelfTest: took {(piece != null ? piece.name : "nothing")} from {name}: {before:0.00} -> {p.stats.quantity:0.00}");
            Send(Kind.PackLeft, id, name, w => w.Float(p.stats.quantity));
        }

        private static void Later(System.Action check, float wait = 1.5f) => Plugin.Instance.StartCoroutine(After(check, wait));

        private static IEnumerator After(System.Action check, float wait)
        {
            yield return Wait(wait);
            try { check(); } catch (System.Exception e) { Log.Warn($"SelfTest FAIL: item check threw {e.Message}"); }
        }
    }
}
