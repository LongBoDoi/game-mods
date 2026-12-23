using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Events.Anniversary2026;
using Events.Easter;
using HarmonyLib;
using OccasionalEvents;
using ProductsTransformation;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Seasonal objects check for two copies (start both with -relaycoop-check-seasonal). Once a client is in, the
    // host uses candles, a jack-o'-lantern, waving cats, fireworks, Easter eggs and the cauldron through the game's own
    // code (making the Halloween items when the kitchen has none) and tells the client what it should now see.
    // The client also checks it doesn't add its own event content. Logs "SelfTest PASS/FAIL/SKIP: ...".
    public class CheckSeasonal : Module
    {
        private const Msg Expect = (Msg)198;
        private enum K : byte { Candle = 1, Cover, Cat, Egg, Basket, Fireworks, InPumpkin, Ejected, Cauldron, ClientChecks, Done }

        private static readonly AccessTools.FieldRef<FireworksLauncher, bool> Cooldown = AccessTools.FieldRefAccess<FireworksLauncher, bool>("isOnCooldown");

        private bool enabled;
        private static bool started;
        private static float readyAt = -1f;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-seasonal") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.PlayerReady += _ => { if (readyAt < 0f) readyAt = Time.unscaledTime + 8f; };
            Session.WorldExited += () => { readyAt = -1f; started = false; };
            Log.Info("CheckSeasonal: armed");
        }

        public override void Update()
        {
            if (!enabled || started || readyAt < 0f || !Session.IsHost || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Run());
        }

        private static void Send(K k, int id, string name, System.Action<Writer> extra = null)
        {
            var w = Wire.Begin(Expect).Byte((byte)k).Int(id);
            extra?.Invoke(w);
            Session.SendAll(w.Str(name));
        }

        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");
        private static void Result(bool ok, string what) { if (ok) Log.Info($"SelfTest PASS: {what}"); else Log.Warn($"SelfTest FAIL: {what}"); }

        private static T Any<T>() where T : Component =>
            Object.FindObjectsByType<T>(FindObjectsSortMode.None).FirstOrDefault(x => x.gameObject.activeInHierarchy);

        // The Halloween items are ordinary dummy assets: a kitchen without them gets one in front of the player.
        private static T Make<T>(int assetId, List<IMovable> made) where T : DummyMovable
        {
            var me = Player.Me;
            var pos = me.transform.position + me.transform.forward * 1.2f + Vector3.up * 1.2f + Vector3.right * 0.3f * made.Count;
            DummyMovable d = null;
            try { d = Game.KitchenServices.ObjectsFactory.CreateDummy(assetId, pos, Quaternion.identity); }
            catch (System.Exception e) { Log.Warn($"CheckSeasonal: making asset {assetId} threw {e.Message}"); }
            if (d is T t) { made.Add(t); Log.Info($"CheckSeasonal: made {t.name} ({t.GlobalId})"); return t; }
            if (d != null) Object.Destroy(d.gameObject);
            return null;
        }

        private static IEnumerator WaitCover(PumpkinLantern p)
        {
            for (float t = 0f; p != null && p.IsCoverAnimating && t < 5f; t += Time.unscaledDeltaTime) yield return null;
        }

        private static IEnumerator Run()
        {
            Log.Info("CheckSeasonal: host starts");
            var am = Singleton<ActionsManager>.Me;
            var made = new List<IMovable>();
            Send(K.ClientChecks, 0, "");
            yield return new WaitForSecondsRealtime(4f);

            // 1) candle light
            var candle = Any<Candle>() ?? Make<Candle>(122, made);
            yield return new WaitForSecondsRealtime(3f);
            if (candle == null) Skip("candle light", "no candle here and none could be made");
            else
            {
                for (int i = 0; i < 2; i++)
                {
                    bool on = !candle.IsLightOn;
                    if (on) candle.LightOn(); else candle.LightOff();
                    Send(K.Candle, candle.GlobalId, $"candle light {(on ? "on" : "off")}", w => w.Bool(on));
                    yield return new WaitForSecondsRealtime(2.5f);
                }
                if (!candle.IsLightOn) candle.LightOn();
            }

            // 2) jack-o'-lantern lid, then a quick close-open-close while the other game's lid may still be moving
            var pumpkin = Any<PumpkinLantern>() ?? Make<PumpkinLantern>(121, made);
            yield return new WaitForSecondsRealtime(3f);
            if (pumpkin == null) Skip("pumpkin lid", "no jack-o'-lantern here and none could be made");
            else
            {
                yield return WaitCover(pumpkin);
                if (pumpkin.CurrentCoverState == PumpkinLantern.CoverState.Opened) { pumpkin.CloseCover(); yield return WaitCover(pumpkin); yield return new WaitForSecondsRealtime(2f); }
                pumpkin.OpenCover();
                Send(K.Cover, pumpkin.GlobalId, "pumpkin lid opened", w => w.Bool(true));
                yield return new WaitForSecondsRealtime(4f);
                yield return WaitCover(pumpkin);
                pumpkin.CloseCover(); yield return WaitCover(pumpkin);
                pumpkin.OpenCover(); yield return WaitCover(pumpkin);
                pumpkin.CloseCover();
                Send(K.Cover, pumpkin.GlobalId, "pumpkin lid closed after a quick close-open-close", w => w.Bool(false));
                yield return new WaitForSecondsRealtime(6f);
            }

            // 3) the lit candle into the pumpkin and out into the hand (the game's own insert and eject)
            if (candle == null || pumpkin == null) Skip("candle in and out of the pumpkin", "needs both");
            else if (pumpkin.AttachedCandle != null) Skip("candle in and out of the pumpkin", "this pumpkin already has a candle");
            else
            {
                pumpkin.AttachCandle(candle);
                for (float t = 0f; pumpkin.AttachedCandle != candle && t < 8f; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                yield return new WaitForSecondsRealtime(1.5f);
                if (pumpkin.AttachedCandle != candle) Result(false, "candle went into the pumpkin here");
                else
                {
                    Send(K.InPumpkin, candle.GlobalId, "lit candle sits in the pumpkin", w => w.Int(pumpkin.GlobalId));
                    yield return new WaitForSecondsRealtime(4f);
                    if (Player.Me.HandSpawnPoint.spawn != null) Skip("candle ejected into the hand", "the host's hand isn't empty");
                    else
                    {
                        pumpkin.DetachCandleToPlayerHand();
                        for (float t = 0f; Player.Me.HandSpawnPoint.spawn as Candle != candle && t < 8f; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                        if (Player.Me.HandSpawnPoint.spawn as Candle != candle) Result(false, "candle ejected into the host's hand");
                        else
                        {
                            yield return new WaitForSecondsRealtime(1f);
                            Send(K.Ejected, candle.GlobalId, "ejected candle has its colliders and body back");
                            yield return new WaitForSecondsRealtime(3f);
                            am.Throw(candle, true);
                            yield return new WaitForSecondsRealtime(3f);
                        }
                    }
                }
            }

            // 4) waving cat
            var cat = Any<WavingCat>();
            if (cat == null) Skip("waving cat", "no waving cat in this kitchen");
            else
            {
                var toggle = AccessTools.Method(typeof(WavingCat), "ToggleWaving");
                for (int i = 0; i < 2; i++)
                {
                    toggle.Invoke(cat, null);
                    bool on = SeasonAcc.CatWaving(cat);
                    Send(K.Cat, cat.GlobalId, $"waving cat {(on ? "waves" : "stops")}", w => w.Bool(on));
                    yield return new WaitForSecondsRealtime(2.5f);
                }
            }

            // 5) fireworks button
            var fw = Any<FireworksLauncher>();
            if (fw == null) Skip("fireworks", "no fireworks launcher (anniversary event content) in this kitchen");
            else if (Cooldown(fw)) Skip("fireworks", "the launcher is cooling down here");
            else
            {
                SeasonAcc.Press(fw);
                Send(K.Fireworks, SceneKeys.Id(fw), "fireworks launched");
                yield return new WaitForSecondsRealtime(2f);
            }

            // 6) Easter: pick an egg up (it becomes a physics item), then put it into the basket the click way
            var egg = Object.FindObjectsByType<EasterEggMovable>(FindObjectsSortMode.None).FirstOrDefault(e => !SeasonAcc.EggPicked(e) && e.OwnerSpawnPoint == null);
            var basket = Any<EasterBasketContainer>();
            if (egg == null) Skip("Easter egg picked", "no unpicked Easter egg in this kitchen (event not injected in this save)");
            else if (Player.Me.HandSpawnPoint.spawn != null) Skip("Easter egg picked", "the host's hand isn't empty");
            else
            {
                am.Pick(egg);
                yield return new WaitForSecondsRealtime(2f);
                Send(K.Egg, egg.GlobalId, "picked Easter egg has physics");
                yield return new WaitForSecondsRealtime(2.5f);
                var eggs = basket != null ? SeasonAcc.Eggs(basket) : null;
                if (basket == null || eggs == null) { Skip("Easter basket", "no basket in this kitchen"); am.Throw(egg, true); }
                else if (eggs.Contains(egg.DummyId) || eggs.Count >= basket.MaxEggsCount) { Skip("Easter basket", "this egg's place is already filled"); am.Throw(egg, true); }
                else
                {
                    int id = egg.GlobalId, d = egg.DummyId;
                    basket.PickEasterEgg(egg, moveEgg: true);
                    yield return new WaitForSecondsRealtime(4f);
                    if (!eggs.Contains(d)) Result(false, $"egg {d} went into the basket here");
                    else Send(K.Basket, basket.GlobalId, $"basket shows egg {d}", w => w.Byte((byte)d).Int(id));
                    yield return new WaitForSecondsRealtime(3f);
                }
            }

            // 7) the cauldron: the client's must not throw out results of its own
            // Only a kitchen's own cauldron: it saves as a unique scene object, so one made here at runtime is never shared.
            var cauldron = Any<MagicalObjectsTransformationController>();
            if (cauldron == null) Skip("cauldron is the host's", "no cauldron in this kitchen (Halloween event content)");
            else { Send(K.Cauldron, cauldron.GlobalId, "client cauldron spawns nothing"); yield return new WaitForSecondsRealtime(3f); }

            // 8) an event decoration installing holds the snapshot until it is done (the host's own check)
            var sdm = DecorationManager.Me != null ? DecorationManager.Me.SpecialDecorationsManager : null;
            int cur = sdm != null ? sdm.CurrentID : 0;
            if (sdm == null || sdm.SpecialDecorations == null || !sdm.SpecialDecorations.Any(x => x != null && x.ID == cur))
                Skip("decoration install holds the snapshot", "no special decoration installed here to reinstall");
            else
            {
                sdm.Install(cur);
                bool held = Seasonal.Decorating;
                float t = 0f;
                for (; Seasonal.Decorating && t < 20f; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                Result(held && t < 14f, $"decoration install holds the snapshot: held {held}, released after {t:0.0} s");
                yield return new WaitForSecondsRealtime(2f);
            }

            foreach (var m in made) if (m != null && m.gameObject != null) am.Remove(m);
            yield return new WaitForSecondsRealtime(2f);
            Send(K.Done, 0, "");
            Log.Info("SelfTest DONE seasonal");
        }

        // ------------------------------------------------------------------ the other copy

        private static void OnExpect(Reader r)
        {
            var kind = (K)r.Byte();
            int a = r.Int();
            int origin = r.Origin;
            switch (kind)
            {
                case K.Candle: { bool on = r.Bool(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var c = Movables.Find(a) as Candle;
                    return (c != null && c.IsLightOn == on, $"{name}: here {(c == null ? "missing" : c.IsLightOn ? "on" : "off")}");
                })); break; }
                case K.Cover: { bool open = r.Bool(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var p = Movables.Find(a) as PumpkinLantern;
                    var want = open ? PumpkinLantern.CoverState.Opened : PumpkinLantern.CoverState.Closed;
                    return (p != null && p.CurrentCoverState == want, $"{name}: here {(p == null ? "missing" : p.CurrentCoverState.ToString())}");
                }, open ? 3.5f : 5.5f)); break; }
                case K.InPumpkin: { int pid = r.Int(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var c = Movables.Find(a) as Candle;
                    var p = c != null && c.OwnerSpawnPoint != null ? c.OwnerSpawnPoint.GetComponentInParent<PumpkinLantern>() : null;
                    return (p != null && p.GlobalId == pid && c.IsLightOn && c.PhysicsComponentsDisabled,
                        $"{name}: here {(c == null ? "missing" : p == null ? "not in a pumpkin" : $"in {p.GlobalId}, lit {c.IsLightOn}, physics off {c.PhysicsComponentsDisabled}")}");
                }, 2.5f)); break; }
                case K.Ejected: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var c = Movables.Find(a) as Candle;
                    return (c != null && !c.PhysicsComponentsDisabled && Movables.HolderOf(c) == origin,
                        $"{name}: here {(c == null ? "missing" : $"physics off {c.PhysicsComponentsDisabled}, holder P{Movables.HolderOf(c) + 1}")}");
                })); break; }
                case K.Cat: { bool on = r.Bool(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var c = Movables.Find(a) as WavingCat;
                    return (c != null && SeasonAcc.CatWaving(c) == on, $"{name}: here {(c == null ? "missing" : SeasonAcc.CatWaving(c) ? "waving" : "still")}");
                })); break; }
                case K.Fireworks: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var f = SceneKeys.Find<FireworksLauncher>(a);
                    return (f != null && Cooldown(f), $"{name}: here {(f == null ? "no launcher" : Cooldown(f) ? "launched" : "not launched")}");
                }, 0.75f)); break; }
                case K.Egg: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var e = Movables.Find(a) as EasterEggMovable;
                    return (e != null && SeasonAcc.EggPicked(e), $"{name}: here {(e == null ? "missing" : SeasonAcc.EggPicked(e) ? "picked" : "never picked")}");
                })); break; }
                case K.Basket: { int d = r.Byte(); int egg = r.Int(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var b = Movables.Find(a) as EasterBasketContainer;
                    var eggs = b != null ? SeasonAcc.Eggs(b) : null;
                    var dummies = b != null ? SeasonAcc.DummyEggs(b) : null;
                    bool shown = dummies != null && d < dummies.Length && dummies[d] != null && dummies[d].activeSelf;
                    bool gone = Movables.Find(egg) == null;
                    return (eggs != null && eggs.Contains(d) && shown && gone,
                        $"{name}: here {(b == null ? "no basket" : $"counted {eggs?.Contains(d)}, shown {shown}, egg gone {gone}, {eggs?.Count}/{b.MaxEggsCount}")}");
                }, 2.5f)); break; }
                case K.Cauldron: { string name = r.Str(); Plugin.Instance.StartCoroutine(CheckCauldron(a, name)); break; }
                case K.ClientChecks: r.Str(); Plugin.Instance.StartCoroutine(CheckOwnEvent()); break;
                case K.Done: r.Str(); Plugin.Instance.StartCoroutine(Finish()); break;
            }
        }

        private static IEnumerator CheckCauldron(int id, string name)
        {
            yield return new WaitForSecondsRealtime(1.5f);
            var c = Movables.Find(id) as MagicalObjectsTransformationController;
            if (c == null || c.MagicalObjectsSpawner == null) { Result(false, $"{name}: the host's cauldron is missing here"); yield break; }
            var sp = c.MagicalObjectsSpawner;
            if (sp.IsSpawning) { Skip(name, "the cauldron here is busy"); yield break; }
            // An id no item has: even if the block failed, nothing real comes out.
            var ids = new ObjectsIDCollection();
            ids.AddID(ProductsTransformation.ObjectType.Product, -12345);
            sp.SpawnElements(ids);
            Result(!ReferenceEquals(sp.CurrentObjectsIDCollection, ids), $"{name}: SpawnElements {(ReferenceEquals(sp.CurrentObjectsIDCollection, ids) ? "ran" : "was blocked")} here");
        }

        // What this PC's own clock would add to the host's kitchen: Easter eggs or basket, or another special decoration.
        private static IEnumerator CheckOwnEvent()
        {
            var oem = Singleton<OccasionalEventManager>.Me;
            var gm = Singleton<GameManager>.Me;
            if (oem == null || gm == null) { Skip("client adds no event content of its own", "no event manager here"); yield break; }
            bool window = oem.TryGetCurrentEventInfo(gm.KitchenID, gm.GameState, System.DateTime.Now, out var info);
            // Outside a window, or with the event already in the host's list, the game itself adds nothing: no proof either way.
            var loaded = AccessTools.FieldRefAccess<OccasionalEventManager, List<int>>("loadedEventIds")(oem);
            if (!window || loaded == null || loaded.Contains(info.Id))
            { Skip("client adds no event content of its own", window ? $"event {info.Id} is already in the host's kitchen" : "no event window on this PC now"); yield break; }
            int Count() => Object.FindObjectsByType<EasterEggMovable>(FindObjectsSortMode.None).Length + Object.FindObjectsByType<EasterBasketContainer>(FindObjectsSortMode.None).Length;
            int DecoId() => DecorationManager.Me?.SpecialDecorationsManager?.CurrentID ?? 0;
            int before = Count(), decoBefore = DecoId();
            AccessTools.Method(typeof(OccasionalEventManager), "InjectCurrentEvent").Invoke(oem, null);
            yield return new WaitForSecondsRealtime(4f);
            int after = Count(), decoAfter = DecoId();
            Result(after == before && decoAfter == decoBefore,
                $"client adds no event content of its own ({(window ? $"this PC is in event {info?.Id}'s window" : "no event window on this PC now, so this proves little")}): event objects {before} -> {after}, special decoration {decoBefore} -> {decoAfter}");
        }

        private static IEnumerator Finish()
        {
            yield return new WaitForSecondsRealtime(7f);   // the last checks above wait up to 5.5 s
            Log.Info("SelfTest DONE seasonal");
        }

        private static IEnumerator Check(System.Func<(bool ok, string what)> check, float wait = 1.5f)
        {
            yield return new WaitForSecondsRealtime(wait);
            (bool ok, string what) res = (false, "check threw");
            try { res = check(); } catch (System.Exception e) { res = (false, $"check threw {e.Message}"); }
            Result(res.ok, res.what);
        }
    }
}
