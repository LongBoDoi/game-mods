using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    internal static class StainMsg
    {
        public const Msg Strokes = (Msg)64;   // painter -> all: paint strokes (stains and cleaning) since the last tick
        public const Msg Wipe = (Msg)65;      // wand user -> all: the Fairy Touch wand cleared the kitchen
    }

    // Stains and cleaning. Every stain and every sponge/mop wipe is one PaintManager stroke, painted only where
    // its cause ran (the mopper, the thrower, the pourer). The painter sends each stroke as a point on the
    // surface in that surface's own space; the others aim at the same spot on their copy and paint it with the
    // game's own Paint. Late joiners get the stain masks in the snapshot's save.
    // Sources that run on every machine (melting, a microwaved egg exploding, a resting bottle or leak pouring)
    // are relayed only by the owner of the item they come from.
    public sealed class Stains : Module
    {
        private sealed class Stroke
        {
            public byte Repeat = 1;   // same spot painted again before it went out (a resting sponge, a stream)
            public bool Sent;
            public byte Kind, Sub;
            public int Key;
            public Vector3 Point, Normal;
            public string Brush;
            public Color32 BrushColor, Color;
            public bool HasColor;
        }

        private const int MaxPerTick = 64, MaxQueued = 1024;
        private const float MinStep2 = 0.003f * 0.003f;
        private const int MaxRepeat = 32;

        private static readonly List<Stroke> queue = new List<Stroke>();
        private static readonly Dictionary<(int, int, string), (Vector3 p, Stroke s)> last = new Dictionary<(int, int, string), (Vector3, Stroke)>();
        private static readonly HashSet<Brush> foreignBrushes = new HashSet<Brush>();
        private static readonly Dictionary<string, BrushData> brushes = new Dictionary<string, BrushData>();
        private static float brushScan;
        internal static bool Skip;      // inside a stain source that runs on every machine anyway
        internal static bool Foreign;   // stain particles being made for an item another player owns

        public override void Init()
        {
            Session.On(StainMsg.Strokes, OnStrokes);
            Session.On(StainMsg.Wipe, OnWipe);
            Session.NetTick += Flush;
            Session.WorldEntered += Reset;
            Session.WorldExited += Reset;
        }

        private static void Reset() { queue.Clear(); last.Clear(); brushes.Clear(); foreignBrushes.Clear(); brushScan = 0f; Skip = Foreign = false; }

        // An item another player owns: its at-rest pours and leaks run here too, but only the owner relays them.
        internal static bool OwnedElsewhere(Component c) => c != null && Movables.OwnedElsewhere(c.GetComponentInParent<IMovable>());

        internal static void OnBrushBorn(Brush b)
        {
            if (!Foreign) return;
            if (foreignBrushes.Count > 256) foreignBrushes.RemoveWhere(x => x == null);
            foreignBrushes.Add(b);
        }

        internal static bool IsForeign(Brush b) => foreignBrushes.Contains(b) || OwnedElsewhere(b);

        // ------------------------------------------------------------------ keys

        // Scene surfaces by their place in the scene; surfaces on items by the item's id and which of its PaintData.
        internal static bool Key(PaintData pd, out byte kind, out int key, out byte sub)
        {
            kind = 0; key = 0; sub = 0;
            if (pd.Movable is Component mc && mc != null)
            {
                int i = Array.IndexOf(Own(mc, pd.Movable), pd);
                if (i < 0 || i > 255) return false;
                kind = 1; key = pd.Movable.GlobalId; sub = (byte)i;
            }
            else key = SceneKeys.Id(pd);
            return key != 0;
        }

        internal static PaintData Resolve(byte kind, int key, byte sub)
        {
            if (kind == 0) return SceneKeys.Find<PaintData>(key);
            var m = Movables.Find(key) as Component;
            if (m == null) return null;
            var all = Own(m, (IMovable)m);
            return sub < all.Length ? all[sub] : null;
        }

        // Only the item's own surfaces: food parented onto a plate differs between copies and would shift the index.
        private static PaintData[] Own(Component root, IMovable m) => root.GetComponentsInChildren<PaintData>(true).Where(x => x.Movable == m).ToArray();

        private static string BrushName(BrushData b) => b.name.Replace("(Clone)", "").Trim();

        // Brush assets by name; the strokes of a recoloured copy (a spilled liquid's colour) carry its colour.
        private static BrushData FindBrush(string name)
        {
            if (brushes.TryGetValue(name, out var b) && b != null) return b;
            if (Time.unscaledTime < brushScan) return null;
            brushScan = Time.unscaledTime + 2f;
            brushes.Clear();
            foreach (var x in Resources.FindObjectsOfTypeAll<BrushData>())
                if (x != null && !x.name.EndsWith("(Clone)") && !brushes.ContainsKey(x.name)) brushes[x.name] = x;
            return brushes.TryGetValue(name, out b) ? b : null;
        }

        // ------------------------------------------------------------------ local strokes

        internal static void OnLocalPaint(PaintInfoData info, PaintData data, bool shouldFailure)
        {
            if (!Session.WorldReady || Session.ApplyingRemote || Skip || shouldFailure || data == null || info?.BrushData == null) return;
            var hit = info.RaycastHit;
            if (hit.collider == null) return;
            var pd = data.ClonedObjectParent ?? data;   // a hit on the 1 s paint clone of a moving mesh
            if (!Key(pd, out byte kind, out int key, out byte sub)) return;
            string brush = BrushName(info.BrushData);
            if (brush.Length == 0) return;

            // The mop and a resting sponge paint every frame, and each stroke darkens or cleans a bit more:
            // the same spot again before the tick goes out is sent as a repeat count.
            var lk = (key, kind << 8 | sub, brush);
            if (last.TryGetValue(lk, out var l) && !l.s.Sent && l.s.Repeat < MaxRepeat && (l.p - hit.point).sqrMagnitude < MinStep2) { l.s.Repeat++; return; }
            if (queue.Count >= MaxQueued) return;

            var t = pd.transform;
            var stroke = new Stroke
            {
                Kind = kind, Key = key, Sub = sub,
                Point = t.InverseTransformPoint(hit.point),
                Normal = t.InverseTransformDirection(hit.normal),
                Brush = brush,
                BrushColor = info.BrushData.BrushColor,
                HasColor = info.Color.HasValue,
                Color = info.Color ?? Color.white,
            };
            queue.Add(stroke);
            if (last.Count > 4096) last.Clear();
            last[lk] = (hit.point, stroke);
        }

        private static void Flush()
        {
            if (queue.Count == 0) return;
            int n = Math.Min(queue.Count, MaxPerTick);
            var names = new List<string>();
            for (int i = 0; i < n; i++) if (!names.Contains(queue[i].Brush)) names.Add(queue[i].Brush);
            var w = Wire.Begin(StainMsg.Strokes).Byte((byte)names.Count);
            foreach (var s in names) w.Str(s);
            w.Byte((byte)n);
            for (int i = 0; i < n; i++)
            {
                var s = queue[i];
                w.Byte(s.Kind).Int(s.Key).Byte(s.Sub).Vec3(s.Point).Vec3(s.Normal).Byte((byte)names.IndexOf(s.Brush));
                Col(w, s.BrushColor).Bool(s.HasColor);
                if (s.HasColor) Col(w, s.Color);
                w.Byte(s.Repeat);
                s.Sent = true;
            }
            queue.RemoveRange(0, n);
            Session.SendAll(w);
        }

        private static Writer Col(Writer w, Color32 c) => w.Byte(c.r).Byte(c.g).Byte(c.b).Byte(c.a);
        private static Color32 Col(Reader r) => new Color32(r.Byte(), r.Byte(), r.Byte(), r.Byte());

        // ------------------------------------------------------------------ remote strokes

        private static bool Sane(Vector3 v, float max) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && v.sqrMagnitude <= max * max;

        private static void OnStrokes(Reader r)
        {
            int nn = r.Byte();
            var names = new BrushData[nn];
            for (int i = 0; i < nn; i++) names[i] = FindBrush(r.Str());
            int n = r.Byte();
            int applied = 0;
            for (int i = 0; i < n; i++)
            {
                byte kind = r.Byte(); int key = r.Int(); byte sub = r.Byte();
                var p = r.Vec3(); var nrm = r.Vec3();
                int bi = r.Byte();
                var bc = Col(r);
                bool hasColor = r.Bool();
                Color32 c = hasColor ? Col(r) : new Color32(255, 255, 255, 255);
                int repeat = r.Byte();
                // A client's strokes end up in the host's save: drop anything that isn't a plausible stroke.
                if (kind > 1 || bi >= nn || names[bi] == null || repeat < 1 || repeat > MaxRepeat || !Sane(p, 1000f) || !Sane(nrm, 1000f) || nrm.sqrMagnitude < 1e-8f) continue;
                if (Apply(Resolve(kind, key, sub), p, nrm, names[bi], bc, hasColor ? (Color?)(Color)c : null, repeat)) applied++;
            }
            if (applied < n) Log.Debug($"Stains: {n - applied} of {n} strokes from {Session.NameOf(r.Origin)} found no surface");
        }

        private static bool Apply(PaintData pd, Vector3 localPoint, Vector3 localNormal, BrushData brush, Color32 brushColor, Color? color, int repeat)
        {
            if (pd == null || !pd.IsPaintingEnabled) return false;
            var t = pd.transform;
            var nrm = t.TransformDirection(localNormal).normalized;
            var ray = new Ray(t.TransformPoint(localPoint) + nrm * 0.05f, -nrm);
            RaycastHit hit = default;
            // Aim at this surface's own collider, whatever stands in front of it; while the paint clone of a
            // moving mesh lives, the original collider may be off.
            bool ok = Cast(pd.ClonedObject != null ? pd.ClonedObject.Collider : null, ray, ref hit) || Cast(pd.Collider, ray, ref hit);
            if (!ok && Physics.Raycast(ray, out var any, 0.1f, PaintManager.Me.PaintLayers))
            {
                var hp = any.collider.GetComponent<PaintData>();
                if (hp != null && (hp == pd || hp.ClonedObjectParent == pd)) { hit = any; ok = true; }
            }
            if (!ok) return false;
            var keep = brush.BrushColor;
            brush.BrushColor = brushColor;   // Paint is synchronous: the asset is back before anyone else reads it
            try { for (int i = 0; i < repeat; i++) PaintManager.Me.Paint(new PaintInfoData(hit, brush, ray.origin, ray.direction, color)); }
            finally { brush.BrushColor = keep; }
            return true;
        }

        private static bool Cast(MeshCollider c, Ray ray, ref RaycastHit hit)
        {
            if (c == null || !c.enabled || !c.Raycast(ray, out var h, 0.1f)) return false;
            hit = h;
            return true;
        }

        // ------------------------------------------------------------------ the wand

        internal static void OnLocalWipe()
        {
            if (!Session.WorldReady || Session.ApplyingRemote) return;
            // Strokes not sent yet were wiped here too.
            queue.Clear(); last.Clear();
            Session.SendAll(Wire.Begin(StainMsg.Wipe));
        }

        // Each game's shard list holds only the shards it made; shard items it destroys go out as Destroy.
        private static void OnWipe(Reader r)
        {
            queue.Clear(); last.Clear();
            PaintManager.Me.ResetAllMaterials();
            // Shards are shared items now: the wiper's Destroy reaches everyone, so ours must not echo it.
            foreach (var s in UnityEngine.Object.FindObjectsByType<FracturedDummyMovable>(FindObjectsSortMode.None)) Movables.KeepRemovalLocal(s);
            Game.KitchenServices.FracturedObjects.DestroyAllFracturedObject();
            Log.Info($"Stains: {Session.NameOf(r.Origin)} cleared the kitchen with the wand");
        }
    }

    // Every stroke of every Paint overload (and PaintGlaze) passes here, after the game's own checks.
    [HarmonyPatch(typeof(PaintManager), "PaintSetTexture")]
    internal static class StainPaintPatch
    {
        static void Prefix(PaintInfoData paintInfoData, PaintData data, bool shouldFailure)
        {
            if (!Session.Active) return;
            try { Stains.OnLocalPaint(paintInfoData, data, shouldFailure); } catch (Exception e) { Guard.Report("Stains.Paint", e); }
        }
    }

    // Melting runs on every machine, so each paints its own melt stain.
    [HarmonyPatch(typeof(ProductPartMeltingComponent), "MeltOnSurface")]
    internal static class StainMeltPatch
    {
        static void Prefix() { if (Session.Active) Stains.Skip = true; }
        static Exception Finalizer(Exception __exception) { Stains.Skip = false; return __exception; }
    }

    // A microwaved egg explodes in every copy; its splash particles are the owner's to relay.
    [HarmonyPatch(typeof(Egg), "Explode")]
    internal static class StainEggPatch
    {
        static void Prefix(Egg __instance) { if (Session.Active) try { Stains.Foreign = Stains.OwnedElsewhere(__instance); } catch (Exception e) { Guard.Report("Stains.Egg", e); } }
        static Exception Finalizer(Exception __exception) { Stains.Foreign = false; return __exception; }
    }

    // A resting container leaks in every copy.
    [HarmonyPatch(typeof(WaterSurfaceLeakController), "DrawFluidStains")]
    internal static class StainLeakPatch
    {
        static void Prefix(WaterSurfaceLeakController __instance) { if (Session.Active) try { Stains.Foreign = Stains.OwnedElsewhere(__instance); } catch (Exception e) { Guard.Report("Stains.Leak", e); } }
        static Exception Finalizer(Exception __exception) { Stains.Foreign = false; return __exception; }
    }

    // PaintManager.CreateStainParticles instantiates the particles (and their Brush) synchronously.
    [HarmonyPatch(typeof(Brush), "Awake")]
    internal static class StainBrushBornPatch
    {
        static void Postfix(Brush __instance) { if (Session.Active) Stains.OnBrushBorn(__instance); }
    }

    // Particle stains: skipped for foreign splashes and for streams parented to an item another player owns.
    [HarmonyPatch(typeof(Brush), "OnParticleCollision")]
    internal static class StainBrushPatch
    {
        static void Prefix(Brush __instance) { if (Session.Active) try { Stains.Skip = Stains.IsForeign(__instance); } catch (Exception e) { Guard.Report("Stains.Brush", e); } }
        static Exception Finalizer(Exception __exception) { Stains.Skip = false; return __exception; }
    }

    [HarmonyPatch(typeof(MagicWand), "ClearKitchen")]
    internal static class StainWandPatch
    {
        static void Postfix()
        {
            if (!Session.Active) return;
            try { Stains.OnLocalWipe(); } catch (Exception e) { Guard.Report("Stains.Wipe", e); }
        }
    }
}
