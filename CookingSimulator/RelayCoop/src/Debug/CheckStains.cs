using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    // Check for stain sync with two copies (start both with -relaycoop-check-stains). The host stains and then
    // cleans a counter or floor and stains an item, the client stains another surface, then the host waves the
    // Fairy Touch wand; each time the other copy reads its own stain mask and logs PASS or FAIL.
    public class CheckStains : Module
    {
        private const Msg Expect = (Msg)191;
        private enum Kind : byte { Base = 1, Drawn = 2, Cleared = 3, Wiped = 4, YourTurn = 5, ClientDone = 6, Done = 7 }

        private static bool enabled, started, clientDone;
        private static float readyAt = -1f;
        private static readonly Dictionary<(byte, int, byte), long> baseSum = new Dictionary<(byte, int, byte), long>();
        private static readonly Dictionary<(byte, int, byte), long> drawnSum = new Dictionary<(byte, int, byte), long>();

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-stains") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.PlayerReady += _ => { if (readyAt < 0f) readyAt = Time.unscaledTime + 10f; };
            Session.WorldExited += () => { readyAt = -1f; started = false; clientDone = false; baseSum.Clear(); drawnSum.Clear(); };
            Log.Info("CheckStains: armed");
        }

        public override void Update()
        {
            if (!enabled || started || !Session.IsHost || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(RunHost());
        }

        private static void Pass(string what) => Log.Info("SelfTest PASS: " + what);
        private static void Fail(string what) => Log.Warn("SelfTest FAIL: " + what);
        private static void SkipCheck(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");

        private static void Send(Kind k, PaintData pd = null, string what = "")
        {
            byte tk = 0, sub = 0; int key = 0;
            if (pd != null) Stains.Key(pd, out tk, out key, out sub);
            Session.SendAll(Wire.Begin(Expect).Byte((byte)k).Byte(tk).Int(key).Byte(sub).Str(what));
        }

        // ------------------------------------------------------------------ actor side

        private static IEnumerator RunHost()
        {
            Log.Info("CheckStains: host starting");
            var draw = DrawBrush();
            var clear = ClearBrush();
            if (draw == null || clear == null)
            {
                SkipCheck("stains", $"no brush assets loaded (draw {draw != null}, clear {clear != null})");
                Send(Kind.Done);
                Log.Info("SelfTest DONE stains");
                yield break;
            }
            Log.Info($"CheckStains: brushes {draw.name} / {clear.name}");

            // 1) a counter or the floor: stain it, then clean it the way the mop and sponge do
            var used = new HashSet<PaintData>();
            if (Pick(false, used, out var pd, out var hit, out var origin))
            {
                used.Add(pd);
                string what = $"stain on {SceneKeys.Path(pd)}";
                yield return Stain(pd, hit, origin, draw, what);
                for (int i = 0; i < 12; i++)
                {
                    PaintManager.Me.Paint(new PaintInfoData(hit, clear, origin, Vector3.down, null));
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                yield return new WaitForSecondsRealtime(0.5f);
                Log.Info($"CheckStains: cleaned, own mask {StainSum(pd)}");
                Send(Kind.Cleared, pd, "cleaning of " + what);
                yield return new WaitForSecondsRealtime(3f);
            }
            else SkipCheck("stain and clean on a kitchen surface", "no paintable surface with a collider found");

            // 2) an item (plate, pan, food)
            if (Pick(true, used, out var item, out var ihit, out var iorigin))
                yield return Stain(item, ihit, iorigin, draw, $"stain on item {item.Movable.gameObject.name} {item.Movable.GlobalId}");
            else SkipCheck("stain on an item", "no shared item with a paintable surface in this kitchen");

            // 3) the client stains something, checked here
            clientDone = false;
            Send(Kind.YourTurn);
            float until = Time.unscaledTime + 40f;
            while (!clientDone && Time.unscaledTime < until) yield return new WaitForSecondsRealtime(0.5f);
            if (!clientDone) Fail("client's stain turn finished (no answer in 40 s)");
            yield return new WaitForSecondsRealtime(3f);

            // 4) the Fairy Touch wand, as its special action does
            var wand = Object.FindObjectsByType<MagicWand>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (wand == null) SkipCheck("magic wand clears stains everywhere", "no Fairy Touch wand in this kitchen (perk not unlocked)");
            else if (pd == null) SkipCheck("magic wand clears stains everywhere", "no stained surface to check");
            else
            {
                yield return Stain(pd, hit, origin, draw, $"stain on {SceneKeys.Path(pd)} before the wand");
                AccessTools.Method(typeof(MagicWand), "ClearKitchen").Invoke(wand, null);
                yield return new WaitForSecondsRealtime(0.5f);
                Log.Info($"CheckStains: wand used, own mask reset {!(pd.Renderer.sharedMaterial.GetTexture("_StainMaskMap") is RenderTexture)}");
                Send(Kind.Wiped, pd, $"magic wand cleared {SceneKeys.Path(pd)}");
                yield return new WaitForSecondsRealtime(4f);
            }

            SkipCheck("melting food leaves one stain, not two", "needs food melting on a surface; it only keeps a stroke from being relayed");
            Send(Kind.Done);
            Log.Info("SelfTest DONE stains");
        }

        private static IEnumerator RunClient()
        {
            Log.Info("CheckStains: client's turn");
            var draw = DrawBrush();
            var used = new HashSet<PaintData>();
            if (draw == null) SkipCheck("client's stain reaches the host", "no draw brush asset loaded");
            else if (Pick(false, used, out var pd, out var hit, out var origin))
                yield return Stain(pd, hit, origin, draw, $"client's stain on {SceneKeys.Path(pd)}");
            else SkipCheck("client's stain reaches the host", "no paintable surface with a collider found");
            Send(Kind.ClientDone);
        }

        // Tell the other copy the mask before, stain the spot as a spill's stroke does, then ask it to compare.
        private static IEnumerator Stain(PaintData pd, RaycastHit hit, Vector3 origin, BrushData brush, string what)
        {
            Send(Kind.Base, pd, what);
            yield return new WaitForSecondsRealtime(1f);
            PaintManager.Me.Paint(new PaintInfoData(hit, brush, origin, Vector3.down, null));
            yield return new WaitForSecondsRealtime(0.5f);
            Log.Info($"CheckStains: {what}, own mask {StainSum(pd)}");
            Send(Kind.Drawn, pd, what);
            yield return new WaitForSecondsRealtime(3f);
        }

        // The nearest surface (scene or a shared item) a ray from above hits.
        private static bool Pick(bool onItem, HashSet<PaintData> avoid, out PaintData pick, out RaycastHit hit, out Vector3 origin)
        {
            pick = null; hit = default; origin = default;
            var me = Player.Me != null ? Player.Me.transform.position : Vector3.zero;
            foreach (var pd in Object.FindObjectsByType<PaintData>(FindObjectsSortMode.None).OrderBy(x => (x.transform.position - me).sqrMagnitude))
            {
                if (avoid.Contains(pd) || pd.ClonedObjectParent != null || !pd.isActiveAndEnabled || !pd.IsPaintingEnabled) continue;
                if (pd.Collider == null || !pd.Collider.enabled || pd.Renderer == null || (pd.Movable != null) != onItem) continue;
                if (onItem && (pd.Movable.gameObject == null || Movables.Find(pd.Movable.GlobalId) == null || Movables.Describe(pd.Movable.GlobalId).Contains("local-only True"))) continue;
                if (!pd.Renderer.sharedMaterials.Any(m => m != null && m.HasProperty("_StainMaskMap"))) continue;
                if (!Stains.Key(pd, out _, out _, out _)) continue;
                var b = pd.Collider.bounds;
                origin = b.center + Vector3.up * (b.extents.y + 0.3f);
                if (!pd.Collider.Raycast(new Ray(origin, Vector3.down), out hit, b.size.y + 1f)) continue;
                pick = pd;
                return true;
            }
            return false;
        }

        private static BrushData DrawBrush() =>
            Resources.FindObjectsOfTypeAll<BrushData>()
                .Where(b => b != null && b.Type == BrushType.Draw && !b.name.EndsWith("(Clone)") && b.MaskTexture != null && b.MaskNormal != null && b.BrushColor.maxColorComponent > 0.2f)
                .OrderByDescending(b => b.MaskBrushSize).FirstOrDefault();

        private static BrushData ClearBrush() =>
            AccessTools.Field(typeof(PaintManager), "_clearBrush")?.GetValue(PaintManager.Me) as BrushData
            ?? Resources.FindObjectsOfTypeAll<BrushData>().FirstOrDefault(b => b != null && b.Type == BrushType.Clear && !b.name.EndsWith("(Clone)"));

        // Sum of every channel of every stain mask on this surface (0 when it never got one).
        private static long StainSum(PaintData pd)
        {
            long sum = 0;
            foreach (var m in pd.Renderer.materials)
            {
                if (m == null || !m.HasProperty("_StainMaskMap") || !(m.GetTexture("_StainMaskMap") is RenderTexture rt)) continue;
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = prev;
                foreach (var c in tex.GetPixels32()) sum += c.r + c.g + c.b + c.a;
                Object.Destroy(tex);
            }
            return sum;
        }

        // ------------------------------------------------------------------ checking side

        private static void OnExpect(Reader r)
        {
            var k = (Kind)r.Byte();
            var key = (r.Byte(), r.Int(), r.Byte());
            string what = r.Str();
            switch (k)
            {
                case Kind.YourTurn: Plugin.Instance.StartCoroutine(RunClient()); return;
                case Kind.ClientDone: clientDone = true; return;
                case Kind.Done: Log.Info("SelfTest DONE stains"); return;
            }
            var pd = Stains.Resolve(key.Item1, key.Item2, key.Item3);
            if (k == Kind.Base) { baseSum[key] = pd != null ? StainSum(pd) : 0; return; }
            Plugin.Instance.StartCoroutine(Check(k, key, what));
        }

        private static IEnumerator Check(Kind k, (byte, int, byte) key, string what)
        {
            yield return new WaitForSecondsRealtime(2f);
            var pd = Stains.Resolve(key.Item1, key.Item2, key.Item3);
            if (pd == null) { Fail($"{what}: that surface isn't in this copy"); yield break; }
            if (k == Kind.Wiped)
            {
                var tex = pd.Renderer.sharedMaterial.GetTexture("_StainMaskMap");
                if (!(tex is RenderTexture)) Pass(what); else Fail($"{what}: the stain mask is still there");
                yield break;
            }
            long now = StainSum(pd);
            if (k == Kind.Drawn)
            {
                long before = baseSum.TryGetValue(key, out var b) ? b : 0;
                drawnSum[key] = now;
                if (now > before) Pass($"{what} shows here (mask {before} -> {now})");
                else Fail($"{what} doesn't show here (mask {before} -> {now})");
            }
            else
            {
                long stained = drawnSum.TryGetValue(key, out var d) ? d : -1;
                if (stained > 0 && now < stained) Pass($"{what} shows here (mask {stained} -> {now})");
                else Fail($"{what} doesn't show here (mask {stained} -> {now})");
            }
        }
    }
}
