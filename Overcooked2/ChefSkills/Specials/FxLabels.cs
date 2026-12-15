using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// Every word the mod shows over something in the kitchen: the labels of rings (x2, ECHO,
    /// CHOPPING +36%, SWAP?...), the floating words (SAVED!, NOT READY...) and the aiming hint.
    ///
    /// The words over one thing make one stack: over a station and what stands on it (a board
    /// and its item, a cooker and its pot, a sink), or over a chef and what it holds, whichever
    /// skill or special they come from. Labels stand one above the other at the bottom, the
    /// oldest lowest, each in its own colour; floating words pop up above them and fly up as they
    /// fade, never over one another.
    ///
    /// The stack sits above the game's own icons over the same things (ingredient icons, progress
    /// bars, cooking dials, emote bubbles) and the over-head skill bar. On screen the words are
    /// drawn over the kitchen's icons, the game's HUD (orders, timer, score) and the skill bar,
    /// and under what is there to be read or chosen: the skill info cards, the skill screen, an
    /// open emote wheel, and (hidden then) the pause menu, dialogs, round results, tutorial
    /// popups, cutscenes and screen wipes.
    ///
    /// Each word sits on a dark rounded plate edged in its colour (readable over any floor), with
    /// the special's icon in a disc in front when it comes from one. An active going off gets a
    /// badge: its icon big in a disc springing up over the plate with its name. Words pop in with
    /// a little overshoot; their objects are kept and reused.
    ///
    /// With ChefCam's views (see <see cref="ChefCamViews"/>), each view draws the words over what it
    /// sees on a canvas of its own UI camera, each word animating on its own there; the screen-wide
    /// layer (which ChefCam would copy onto every monitor) is off meanwhile.
    /// </summary>
    internal static class FxLabels
    {
        /// <summary>Word sizes, in metres of letter height at the thing they are over.</summary>
        internal const float FloatSize = 0.37f;
        internal const float LabelSize = 0.28f;
        // The skills' station labels (CHOPPING +36%): longer, so smaller, to keep a stack of them low.
        internal const float SkillLabelSize = 0.19f;
        /// <summary>The name under an active's badge (its icon disc is drawn over it, bigger).</summary>
        internal const float BadgeSize = 0.32f;

        private const float FloatSeconds = 1.5f;
        private const float FloatFade = 0.45f;
        // How far a floating word flies up over its life, in metres.
        private const float FloatRise = 0.9f;
        private const float HeldFade = 0.25f;
        private const int MaxFloating = 5;
        private const float BadgeSeconds = 2.1f;
        private const float BadgeRise = 0.45f;
        // Room left between the game's icons (or the thing's top) and the first word, in metres.
        private const float Gap = 0.12f;
        private const int FontSize = 48;
        // Over the skill bar (4000), under the skill screen (5000); the info cards go just above.
        private const int BaseOrder = 4500;
        // The highest a station's top (over its pivot) and the game's icons (over that top) can be,
        // in metres: anything beyond is an effect or a hidden icon, not something to stand over.
        private const float MaxTop = 2.5f;
        private const float MaxIcons = 2.2f;
        // A word's plate (font units): its height, the room either side of the word, a badge's disc.
        private const float PlateHeight = FontSize * 1.3f;
        private const float PlatePad = FontSize * 0.4f;
        private const float MedalSize = FontSize * 2.5f;
        private static readonly Color PlateColour = new Color(0.05f, 0.06f, 0.1f, 0.9f);
        private const int MaxPooled = 24;

        internal sealed class Line
        {
            public string Key;
            public string Text;
            public Color Colour;
            public float Start, End, Metres;
            public bool Held;
            /// <summary>A held label's own hold: the longest one asked for (its fade-out fits in it).</summary>
            internal float Hold;
            /// <summary>The special's picture in front of the word (or, on a badge, big over it); null for none.</summary>
            public Sprite Icon;
            /// <summary>An active going off: its icon big in a disc, the name on the plate under it.</summary>
            public bool Badge;
            /// <summary>How each layer draws it (see <see cref="s_surfaces"/>, same order).</summary>
            internal readonly List<Drawn> On = new List<Drawn>();
        }

        /// <summary>A word as one layer draws it: the screen-wide one, or a ChefCam view's.</summary>
        internal sealed class Drawn
        {
            internal Visual V;
            internal float Y;
            internal bool Placed;
            // 1 = shown, 0 = given way to something drawn over the words (an emote wheel).
            internal float Shown = 1f;
        }

        /// <summary>Where words are drawn: the screen-wide layer, or one ChefCam view's own canvas.</summary>
        private sealed class Surface
        {
            public Canvas Canvas;
            public RectTransform Layer;
            // A view's cameras; null for the screen-wide layer (an overlay over the kitchen camera).
            public Camera World, Ui;
            public readonly List<Visual> Pool = new List<Visual>();
            // Where the things drawn over the words are this frame (in the layer's units).
            public readonly List<Rect> Covers = new List<Rect>();
        }

        /// <summary>What draws a word (kept and reused).</summary>
        internal sealed class Visual
        {
            public RectTransform Rect, Medal;
            public CanvasGroup Group;
            public Image Plate, Edge, Glow, Shadow, Disc, Shine, Picture, Ring;
            public Text Label;
            // What it was laid out for, and the sizes that came out (font units; Rows: its height in font sizes).
            public string Text;
            public Color Colour;
            public Sprite Icon;
            public bool Badge, Laid;
            public float TextWidth, Width, Rows;
        }

        private sealed class Stack
        {
            public Transform Root;
            public bool HasRoot, IsChef;
            public Vector3 Point;
            public Vector3 Anchor;
            public readonly List<Line> Lines = new List<Line>();
            public Renderer[] Renderers;
            public float RenderersAt = float.MinValue;
            // The middle of the station, in its own space (its pivot can be off to one side).
            public Vector3 LocalCentre;
            // How far the game's icons over it reach above the anchor this frame, in metres (negative infinity: none; can be below it).
            public float IconMetres;
        }

        private sealed class Cover
        {
            public GameObject Root;
            public Graphic[] Graphics;
        }

        private static readonly List<Stack> s_stacks = new List<Stack>();
        private static readonly List<Line> s_held = new List<Line>();
        private static readonly List<Line> s_floating = new List<Line>();
        // The screen-wide layer first (once made), then one per ChefCam view.
        private static readonly List<Surface> s_surfaces = new List<Surface>();
        private static readonly Vector3[] s_corners = new Vector3[4];
        private static GameObject s_canvasObject;
        private static Canvas s_canvas;
        private static RectTransform s_layer;
        private static int s_order = BaseOrder;
        private static Canvas s_iconCanvas;
        private static Canvas s_hudCanvas;
        private static HoverIconUIController[] s_icons = new HoverIconUIController[0];
        private static readonly Dictionary<HoverIconUIController, Graphic[]> s_graphics = new Dictionary<HoverIconUIController, Graphic[]>();
        private static readonly Dictionary<HoverIconUIController, CanvasGroup[]> s_groups = new Dictionary<HoverIconUIController, CanvasGroup[]>();
        private static float s_reportedAt = float.MinValue;
        private static float s_iconsAt = float.MinValue;
        private static float s_wheelsAt = float.MinValue;
        // Things drawn over the words.
        private static readonly List<Cover> s_covers = new List<Cover>();
        private static bool s_hide, s_late;
        private static int s_updatedFrame = -1;

        private static readonly FieldInfo WheelSelector =
            HarmonyLib.AccessTools.Field(typeof(ClientEmoteWheel), "m_emoteSelector");
        private static readonly FieldInfo SelectorObject =
            HarmonyLib.AccessTools.Field(typeof(EmoteSelector), "m_gameObject");

        /// <summary>The words' place among the screen layers (the info cards go just over it).</summary>
        internal static int SortingOrder
        {
            get { return s_order; }
        }

        // --- adding words ---------------------------------------------------------------------------

        /// <summary>A word that pops up over <paramref name="target"/> (or at <paramref name="at"/>), flies up and fades.</summary>
        internal static void Float(GameObject target, Vector3 at, string text, Color colour)
        {
            Float(target, at, text, colour, null);
        }

        /// <summary>The same with a special's <paramref name="icon"/> in front of the word.</summary>
        internal static void Float(GameObject target, Vector3 at, string text, Color colour, Sprite icon)
        {
            Add(target, at, text, colour, icon, false);
        }

        /// <summary>
        /// An active going off: its <paramref name="icon"/> big in a disc of its colour springing
        /// up over <paramref name="target"/> (or at <paramref name="at"/>), its name under it, rising and fading.
        /// </summary>
        internal static void Badge(GameObject target, Vector3 at, string text, Color colour, Sprite icon)
        {
            Add(target, at, text, colour, icon, true);
        }

        private static void Add(GameObject target, Vector3 at, string text, Color colour, Sprite icon, bool badge)
        {
            if (string.IsNullOrEmpty(text)) return;
            Stack stack = StackFor(target, at);
            if (stack == null) return;
            string shown = Lang.Pick(text);
            float now = Time.unscaledTime;
            // The same word again while it is still fresh: it pops again rather than showing twice.
            int floating = 0, oldest = -1;
            for (int i = 0; i < stack.Lines.Count; i++)
            {
                Line old = stack.Lines[i];
                if (old.Held) continue;
                if (old.Text == shown && now - old.Start < 0.5f)
                {
                    old.Start = now;
                    old.End = now + (badge ? BadgeSeconds : FloatSeconds);
                    old.Colour = colour;
                    old.Icon = icon;
                    old.Badge = badge;
                    return;
                }
                floating++;
                if (oldest < 0 || old.Start < stack.Lines[oldest].Start) oldest = i;
            }
            if (floating >= MaxFloating && oldest >= 0)
            {
                Destroy(stack.Lines[oldest]);
                stack.Lines.RemoveAt(oldest);
            }
            stack.Lines.Add(new Line
            {
                Text = shown, Colour = colour, Icon = icon, Badge = badge, Start = now,
                End = now + (badge ? BadgeSeconds : FloatSeconds), Metres = badge ? BadgeSize : FloatSize
            });
        }

        /// <summary>
        /// A label that stays over <paramref name="target"/> (or at <paramref name="at"/>) for
        /// <paramref name="seconds"/>, stacked with the other labels there; holding the same key
        /// again keeps it (and updates its word).
        /// </summary>
        internal static Line Hold(GameObject target, Vector3 at, string key, string text, Color colour, float seconds, float metres)
        {
            return Hold(target, at, key, text, colour, seconds, metres, null);
        }

        /// <summary>The same with a special's <paramref name="icon"/> in front of the label.</summary>
        internal static Line Hold(GameObject target, Vector3 at, string key, string text, Color colour, float seconds, float metres, Sprite icon)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Stack stack = StackFor(target, at);
            if (stack == null) return null;
            float now = Time.unscaledTime;
            string shown = Lang.Pick(text);
            for (int i = 0; i < stack.Lines.Count; i++)
            {
                Line old = stack.Lines[i];
                if (!old.Held || old.Key != key) continue;
                old.End = Mathf.Max(old.End, now + seconds);
                old.Hold = Mathf.Max(old.Hold, seconds);
                old.Colour = colour;
                old.Text = shown;
                old.Icon = icon;
                return old;
            }
            var line = new Line
            {
                Key = key, Text = shown, Colour = colour, Icon = icon, Start = now, End = now + seconds, Metres = metres, Held = true,
                Hold = seconds
            };
            stack.Lines.Add(line);
            return line;
        }

        /// <summary>
        /// The stack for a thing: a chef (with what it holds), or the station something stands on
        /// (the highest one, so a pot on a cooker shares the cooker's). Without a thing, the stack
        /// nearest the spot, or a new one there.
        /// </summary>
        private static Stack StackFor(GameObject target, Vector3 at)
        {
            if (!SpecialRuntime.InLevel) return null;
            if (target != null)
            {
                bool chef;
                Transform root = RootOf(target.transform, out chef);
                for (int i = 0; i < s_stacks.Count; i++)
                    if (s_stacks[i].HasRoot && s_stacks[i].Root == root) return s_stacks[i];
                var stack = new Stack { Root = root, HasRoot = true, IsChef = chef };
                stack.Anchor = AnchorOf(stack);
                s_stacks.Add(stack);
                return stack;
            }
            Stack best = null;
            float bestDistance = 0.8f;
            for (int i = 0; i < s_stacks.Count; i++)
            {
                Vector3 anchor = s_stacks[i].Anchor;
                if (Mathf.Abs(anchor.y - at.y) > 2.5f) continue;
                float distance = new Vector2(anchor.x - at.x, anchor.z - at.z).magnitude;
                if (distance < bestDistance)
                {
                    best = s_stacks[i];
                    bestDistance = distance;
                }
            }
            if (best != null) return best;
            best = new Stack { Point = at, Anchor = at };
            s_stacks.Add(best);
            return best;
        }

        private static Transform RootOf(Transform target, out bool chef)
        {
            Transform station = null;
            for (Transform t = target; t != null; t = t.parent)
            {
                if (t.GetComponent<PlayerControls>() != null)
                {
                    chef = true;
                    return t;
                }
                if (t.GetComponent<AttachStation>() != null || t.GetComponent<WashingStation>() != null) station = t;
            }
            chef = false;
            return station != null ? station : target;
        }

        /// <summary>Where a stack's words start in the world: over the thing's top.</summary>
        private static Vector3 AnchorOf(Stack stack)
        {
            if (!stack.HasRoot) return stack.Point;
            if (stack.Root == null) return stack.Anchor;
            Vector3 at = stack.Root.position;
            if (stack.IsChef) return at + Vector3.up * 2.1f;
            float now = Time.unscaledTime;
            if (stack.Renderers == null || now - stack.RenderersAt > 0.5f)
            {
                stack.Renderers = stack.Root.GetComponentsInChildren<Renderer>();
                stack.RenderersAt = now;
                stack.LocalCentre = stack.Root.InverseTransformPoint(CentreOf(stack.Root, stack.Renderers));
            }
            // The words stand over the middle of the station.
            Vector3 centre = stack.Root.TransformPoint(stack.LocalCentre);
            at.x = centre.x;
            at.z = centre.z;
            float top = at.y + 0.8f;
            bool any = false;
            for (int i = 0; i < stack.Renderers.Length; i++)
            {
                Renderer r = stack.Renderers[i];
                if (r == null || !r.enabled || r.GetType().Name == "ParticleSystemRenderer") continue;
                // Effect meshes reaching far up (flames, glows, light shafts) aren't the station's top.
                float rTop = r.bounds.max.y;
                if (rTop > at.y + MaxTop) continue;
                top = any ? Mathf.Max(top, rTop) : rTop;
                any = true;
            }
            return new Vector3(at.x, top + 0.15f, at.z);
        }

        /// <summary>
        /// The middle of a station seen from above: its own solid body (the counter, the sink),
        /// else the middle of what is drawn of it, else its pivot.
        /// </summary>
        private static Vector3 CentreOf(Transform root, Renderer[] renderers)
        {
            bool any = false;
            Bounds bounds = new Bounds();
            Collider[] colliders = root.GetComponents<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider c = colliders[i];
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (any) bounds.Encapsulate(c.bounds);
                else bounds = c.bounds;
                any = true;
            }
            if (!any && renderers != null)
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null || !r.enabled || r.GetType().Name == "ParticleSystemRenderer") continue;
                    if (any) bounds.Encapsulate(r.bounds);
                    else bounds = r.bounds;
                    any = true;
                }
            return any ? bounds.center : root.position;
        }

        // --- drawing --------------------------------------------------------------------------------

        /// <summary>Every frame (from SpecialFx.Update): ends the words whose time is up.</summary>
        internal static void Update(bool hide)
        {
            float now = Time.unscaledTime;
            for (int s = s_stacks.Count - 1; s >= 0; s--)
            {
                Stack stack = s_stacks[s];
                for (int i = stack.Lines.Count - 1; i >= 0; i--)
                    if (now >= stack.Lines[i].End)
                    {
                        Destroy(stack.Lines[i]);
                        stack.Lines.RemoveAt(i);
                    }
                if (stack.Lines.Count == 0) s_stacks.RemoveAt(s);
            }
            s_hide = hide;
            s_updatedFrame = Time.frameCount;
            if (!s_late)
            {
                // The cameras (the game's, ChefCam's) move in LateUpdate, after this: the words are placed
                // right before the canvases are drawn, so they never trail a gliding camera by a frame.
                Canvas.willRenderCanvases += Late;
                s_late = true;
            }
        }

        private static void Late()
        {
            try
            {
                // ChefCam took a view away: its canvas without the camera would cover the whole screen.
                for (int i = 1; i < s_surfaces.Count; i++)
                    if (s_surfaces[i].Canvas != null && s_surfaces[i].Ui == null) s_surfaces[i].Canvas.enabled = false;
                if (s_updatedFrame == Time.frameCount) DrawAll();
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("FxLabels", error);
            }
        }

        private static void DrawAll()
        {
            if (s_stacks.Count == 0 || !Layer()) return;
            bool split = SyncViews();
            // The screen-wide layer lines up with one view only (and ChefCam copies it onto every
            // monitor): off while the views draw their own.
            if (s_canvas.enabled == split) s_canvas.enabled = !split;
            Camera camera = SpecialFx.GameCamera();
            bool show = !s_hide && camera != null;
            int first = split ? 1 : 0, last = split ? s_surfaces.Count : 1;
            for (int i = first; i < last; i++)
                if (s_surfaces[i].Layer.gameObject.activeSelf != show) s_surfaces[i].Layer.gameObject.SetActive(show);
            if (!show) return;
            float now = Time.unscaledTime;
            Refresh(now);
            float step = Mathf.Clamp01(Time.unscaledDeltaTime * 14f);
            float give = Time.unscaledDeltaTime * 8f;
            for (int s = 0; s < s_stacks.Count; s++)
            {
                Stack stack = s_stacks[s];
                stack.Anchor = AnchorOf(stack);
                stack.IconMetres = IconMetres(stack, camera);
            }
            for (int i = first; i < last; i++)
            {
                Surface into = s_surfaces[i];
                float scale;
                if (into.Ui == null)
                    scale = Mathf.Max(0.01f, s_canvas.scaleFactor);
                else
                {
                    scale = ChefCamViews.Scale(into.Ui);
                    if (!Mathf.Approximately(into.Canvas.scaleFactor, scale)) into.Canvas.scaleFactor = scale;
                }
                if (into.Canvas.sortingOrder != s_order) into.Canvas.sortingOrder = s_order;
                PlaceCovers(into);
                Camera world = into.World != null ? into.World : camera;
                for (int s = 0; s < s_stacks.Count; s++)
                    Draw(s_stacks[s], i, into, world, now, scale, step, give);
            }
        }

        /// <summary>
        /// How far the game's icons over a stack's thing reach above its anchor, in metres (negative infinity: none),
        /// measured through the kitchen camera, whose view the game's own icon layer lines up with.
        /// shortcut: the other ChefCam views reuse view 1's measure (their icons are ChefCam's copies, with
        /// nothing to read them by), wrong only when a view sees it from far off; measure per view if that shows.
        /// </summary>
        private static float IconMetres(Stack stack, Camera camera)
        {
            if (!stack.HasRoot || stack.Root == null) return float.NegativeInfinity;
            Vector3 screen = camera.WorldToScreenPoint(stack.Anchor);
            if (screen.z <= 0f) return float.NegativeInfinity;
            float perMetre = PerMetre(camera, stack.Anchor, screen);
            float top = IconsTop(stack.Root, screen, perMetre);
            return top < 0f ? float.NegativeInfinity : (top - screen.y) / perMetre;
        }

        /// <summary>Pixels for a metre over there (the words keep their size in the kitchen as the camera moves).</summary>
        private static float PerMetre(Camera camera, Vector3 anchor, Vector3 screen)
        {
            return Mathf.Max(1f, ((Vector2)camera.WorldToScreenPoint(anchor + camera.transform.up) - (Vector2)screen).magnitude);
        }

        private static void Draw(Stack stack, int surface, Surface into, Camera camera, float now, float scale, float step, float give)
        {
            Vector3 screen = camera.WorldToScreenPoint(stack.Anchor);
            // A view draws only the stacks over what it shows (its canvas is cut off at its edge anyway).
            bool visible = screen.z > 0f && (into.Ui == null || camera.pixelRect.Contains(screen));
            for (int i = 0; i < stack.Lines.Count; i++)
            {
                List<Drawn> on = stack.Lines[i].On;
                Visual v = surface < on.Count ? on[surface].V : null;
                if (v != null && v.Rect != null && v.Rect.gameObject.activeSelf != visible) v.Rect.gameObject.SetActive(visible);
            }
            if (!visible) return;
            float perMetre = PerMetre(camera, stack.Anchor, screen);
            float bottom = screen.y;
            if (!float.IsNegativeInfinity(stack.IconMetres)) bottom = Mathf.Max(bottom, screen.y + (stack.IconMetres + Gap) * perMetre);
            float bar;
            if (stack.IsChef && stack.Root != null && SpecialHud.OverheadTop(stack.Root.gameObject, camera, out bar))
                bottom = Mathf.Max(bottom, bar + Gap * perMetre);
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(into.Layer, new Vector2(screen.x, bottom), into.Ui, out local))
                return;

            float y = DrawHeld(stack, surface, into, now, local, perMetre, scale, step, give);
            DrawFloating(stack, surface, into, now, local.x, y, perMetre, scale, step, give);
        }

        /// <summary>The labels, one above the other (the oldest lowest); returns the top.</summary>
        private static float DrawHeld(Stack stack, int surface, Surface into, float now, Vector2 local, float perMetre, float scale, float step, float give)
        {
            s_held.Clear();
            for (int i = 0; i < stack.Lines.Count; i++)
                if (stack.Lines[i].Held) s_held.Add(stack.Lines[i]);
            s_held.Sort(StartOrder.Instance);

            float y = local.y;
            for (int i = 0; i < s_held.Count; i++)
            {
                Line line = s_held[i];
                float height = Mathf.Clamp(line.Metres * perMetre, 16f, 72f) / scale;
                Drawn d = Ensure(line, surface, into);
                // A new label rises into its place; the ones over a label that went slide down.
                if (!d.Placed)
                {
                    d.Y = y - height * 0.4f;
                    d.Placed = true;
                }
                d.Y = Mathf.Lerp(d.Y, y, step);
                float age = now - line.Start;
                float pop = Mathf.LerpUnclamped(0.7f, 1f, Back(age / 0.2f));
                // Fully shown while it keeps being held: a label renewed every frame with a short hold
                // (aiming's 0.12 s) fades only over most of that hold once it stops being renewed,
                // never sitting half faded because the hold is shorter than HeldFade.
                float fade = Mathf.Min(HeldFade, Mathf.Max(0.02f, line.Hold * 0.6f));
                float alpha = Mathf.Clamp01((line.End - now) / fade) * Mathf.Clamp01(age / 0.12f);
                Place(line, d, into, local.x, height, pop, alpha, give, age);
                y += height * (d.V.Rows + 0.14f);
            }
            return y;
        }

        /// <summary>
        /// The floating words over the labels: each flies up over its life, the newest lowest, and
        /// one that would run into the word above pushes it up.
        /// </summary>
        private static void DrawFloating(Stack stack, int surface, Surface into, float now, float x, float bottom, float perMetre, float scale,
            float step, float give)
        {
            s_floating.Clear();
            for (int i = 0; i < stack.Lines.Count; i++)
                if (!stack.Lines[i].Held) s_floating.Add(stack.Lines[i]);
            if (s_floating.Count == 0) return;
            s_floating.Sort(StartOrder.Instance);
            float above = bottom;
            for (int i = s_floating.Count - 1; i >= 0; i--)
            {
                Line line = s_floating[i];
                float life = Mathf.Max(0.01f, line.End - line.Start);
                float t = Mathf.Clamp01((now - line.Start) / life);
                float height = Mathf.Clamp(line.Metres * perMetre, 16f, 72f) / scale;
                float rise = (line.Badge ? BadgeRise : FloatRise) * perMetre / scale * (1f - (1f - t) * (1f - t));
                float target = Mathf.Max(bottom + rise, above);
                Drawn d = Ensure(line, surface, into);
                if (!d.Placed)
                {
                    d.Y = target;
                    d.Placed = true;
                }
                // Follows its place closely (it is always moving up), easing when pushed.
                d.Y = Mathf.Max(target, Mathf.Lerp(d.Y, target, step));
                if (d.Y > target + height * 3f) d.Y = target;
                above = d.Y + height * (d.V.Rows + 0.12f);

                float age = now - line.Start;
                // Springs in with a little overshoot (a badge from smaller, so it bounces more).
                float pop = line.Badge ? Mathf.LerpUnclamped(0.4f, 1f, Back(age / 0.25f)) : Mathf.LerpUnclamped(0.55f, 1f, Back(age / 0.22f));
                float alpha = Mathf.Min(Mathf.Clamp01(age / 0.08f), Mathf.Clamp01((line.End - now) / FloatFade));
                Place(line, d, into, x, height, pop, alpha, give, age);
            }
        }

        /// <summary>Puts a word at its place and size, fading it out where something covers the words.</summary>
        private static void Place(Line line, Drawn d, Surface into, float x, float height, float pop, float alpha, float give, float age)
        {
            Visual v = d.V;
            v.Rect.anchoredPosition = new Vector2(x, d.Y);
            float size = height / FontSize * pop;
            v.Rect.localScale = new Vector3(size, size, 1f);
            if (into.Covers.Count > 0)
            {
                float width = v.Width * size;
                var area = new Rect(x - width * 0.5f, d.Y, width, height * v.Rows * pop);
                bool covered = false;
                for (int c = 0; c < into.Covers.Count && !covered; c++)
                    covered = into.Covers[c].Overlaps(area);
                d.Shown = Mathf.MoveTowards(d.Shown, covered ? 0f : 1f, give);
            }
            else d.Shown = Mathf.MoveTowards(d.Shown, 1f, give);
            // One fade for the whole word (its pictures keep their colours, so nothing is rebuilt).
            v.Group.alpha = Mathf.Clamp01(line.Colour.a * alpha * d.Shown);
            if (line.Badge && line.Icon != null)
            {
                // The disc springs up just after the plate, then bobs; its glow flares and settles.
                float m = age < 0.06f ? 0f
                    : age < 0.4f ? Mathf.LerpUnclamped(0.2f, 1f, Back((age - 0.06f) / 0.34f))
                    : 1f + 0.03f * Mathf.Sin((age - 0.4f) * 7f);
                v.Medal.localScale = new Vector3(m, m, 1f);
                v.Glow.canvasRenderer.SetAlpha(Mathf.Lerp(0.9f, 0.35f, Mathf.Clamp01(age / 0.6f)));
            }
        }

        /// <summary>Ease-out with a little overshoot: 0 at 0, about 1.1 near the end, 1 from 1 on.</summary>
        private static float Back(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + 2.70158f * t * t * t + 1.70158f * t * t;
        }

        /// <summary>Gives a word its objects on this layer (if it has none yet) laid out for what it shows now.</summary>
        private static Drawn Ensure(Line line, int surface, Surface into)
        {
            while (line.On.Count <= surface) line.On.Add(new Drawn());
            Drawn d = line.On[surface];
            if (d.V == null || d.V.Rect == null)
            {
                d.V = Take(into);
                d.Placed = false;
            }
            Layout(line, d.V);
            return d;
        }

        /// <summary>
        /// Lays a word out (only when its word, colour or icon changed): the plate round the word,
        /// the icon disc in front of it or, on a badge, big over it.
        /// </summary>
        private static void Layout(Line line, Visual v)
        {
            Color rgb = line.Colour;
            rgb.a = 1f;
            if (v.Laid && v.Text == line.Text && v.Icon == line.Icon && v.Badge == line.Badge && v.Colour == rgb) return;
            if (!v.Laid || v.Text != line.Text)
            {
                v.Label.text = line.Text;
                v.TextWidth = v.Label.preferredWidth;
            }
            v.Laid = true;
            v.Text = line.Text;
            v.Icon = line.Icon;
            v.Badge = line.Badge;
            v.Colour = rgb;

            bool medal = line.Icon != null && line.Badge;
            bool chip = line.Icon != null && !line.Badge;
            float chipSize = PlateHeight * 0.9f;
            float room = chip ? chipSize + PlatePad * 0.25f : 0f;
            v.Width = v.TextWidth + PlatePad * 2f + room;
            var plate = new Vector2(v.Width, PlateHeight);
            v.Plate.rectTransform.sizeDelta = plate;
            v.Plate.rectTransform.anchoredPosition = new Vector2(0f, PlateHeight * 0.5f);
            Color back = Color.Lerp(PlateColour, rgb, 0.08f);
            back.a = PlateColour.a;
            v.Plate.color = back;
            v.Edge.rectTransform.sizeDelta = plate;
            v.Edge.rectTransform.anchoredPosition = new Vector2(0f, PlateHeight * 0.5f);
            v.Edge.color = rgb;
            // A dark colour (deep purple, red) on its own tinted plate is hard to read: the word is
            // drawn in a bright tint of it, and the plate's edge and the icon keep the full colour.
            v.Label.color = Color.Lerp(rgb, Color.white, 0.55f);
            v.Label.rectTransform.sizeDelta = new Vector2(v.TextWidth + 8f, PlateHeight);
            v.Label.rectTransform.anchoredPosition = new Vector2(room * 0.5f, PlateHeight * 0.5f);

            v.Medal.gameObject.SetActive(medal || chip);
            v.Medal.localScale = Vector3.one;
            if (medal || chip)
            {
                float d = medal ? MedalSize : chipSize;
                v.Medal.anchoredPosition = medal
                    ? new Vector2(0f, PlateHeight + d * 0.42f)
                    : new Vector2(-v.Width * 0.5f + PlatePad * 0.5f + chipSize * 0.5f, PlateHeight * 0.5f);
                v.Glow.enabled = medal;
                v.Shadow.enabled = medal;
                SizeOf(v.Glow, d * 1.9f, Vector2.zero);
                v.Glow.color = rgb;
                SizeOf(v.Shadow, d + 10f, new Vector2(0f, -4f));
                SizeOf(v.Disc, d, Vector2.zero);
                v.Disc.color = rgb;
                SizeOf(v.Shine, d * 0.9f, new Vector2(-d * 0.12f, d * 0.14f));
                SizeOf(v.Picture, d * 0.86f, Vector2.zero);
                v.Picture.sprite = line.Icon;
                SizeOf(v.Ring, d + (medal ? 10f : 4f), Vector2.zero);
            }
            v.Rows = (medal ? PlateHeight + MedalSize * 0.92f : PlateHeight) / FontSize;
        }

        private static void SizeOf(Image image, float size, Vector2 at)
        {
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.rectTransform.anchoredPosition = at;
        }

        private sealed class StartOrder : IComparer<Line>
        {
            internal static readonly StartOrder Instance = new StartOrder();

            public int Compare(Line a, Line b)
            {
                return a.Start.CompareTo(b.Start);
            }
        }

        /// <summary>The top (screen pixels) of the game's icons over this thing or anything on it; -1 if none.</summary>
        private static float IconsTop(Transform root, Vector3 anchor, float perMetre)
        {
            if (s_iconCanvas == null) return -1f;
            Camera iconCamera = CameraOf(s_iconCanvas);
            float top = -1f;
            // Only icons that are really over it: near it across, and not far above it.
            float across = MaxIcons * perMetre, highest = anchor.y + MaxIcons * perMetre;
            for (int i = 0; i < s_icons.Length; i++)
            {
                HoverIconUIController icon = s_icons[i];
                if (icon == null || !icon.isActiveAndEnabled) continue;
                Transform follows = icon.GetFollowTransform();
                if (follows == null || (follows != root && !follows.IsChildOf(root))) continue;
                Graphic[] graphics;
                if (!s_graphics.TryGetValue(icon, out graphics)) continue;
                CanvasGroup[] groups;
                s_groups.TryGetValue(icon, out groups);
                for (int g = 0; g < graphics.Length; g++)
                {
                    Graphic graphic = graphics[g];
                    if (!Visible(graphic, groups)) continue;
                    graphic.rectTransform.GetWorldCorners(s_corners);
                    float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 point = iconCamera == null ? s_corners[c] : iconCamera.WorldToScreenPoint(s_corners[c]);
                        minX = Mathf.Min(minX, point.x);
                        maxX = Mathf.Max(maxX, point.x);
                        minY = Mathf.Min(minY, point.y);
                        maxY = Mathf.Max(maxY, point.y);
                    }
                    // Parked out of the way, or not over this thing at all.
                    if (Mathf.Abs((minX + maxX) * 0.5f - anchor.x) > across || minY > highest) continue;
                    top = Mathf.Max(top, Mathf.Min(maxY, highest));
                }
            }
            if (top > anchor.y + 1.6f * perMetre && Time.unscaledTime - s_reportedAt > 10f)
            {
                s_reportedAt = Time.unscaledTime;
                Plugin.Log.LogInfo("FxLabels: icons over " + root.name + " reach " +
                    ((top - anchor.y) / perMetre).ToString("0.0") + " m above it");
            }
            return top;
        }

        /// <summary>
        /// Is this icon part really showing? The game hides some (tutorial hints, warnings) by
        /// fading their group or their renderer, or shrinking them, not by switching them off.
        /// </summary>
        private static bool Visible(Graphic graphic, CanvasGroup[] groups)
        {
            if (graphic == null || !graphic.enabled || !graphic.gameObject.activeInHierarchy || graphic.color.a < 0.02f) return false;
            if (graphic.canvasRenderer != null && (graphic.canvasRenderer.cull || graphic.canvasRenderer.GetAlpha() < 0.02f)) return false;
            Vector3 scale = graphic.rectTransform.lossyScale;
            if (Mathf.Abs(scale.x) < 1e-5f || Mathf.Abs(scale.y) < 1e-5f) return false;
            if (groups != null)
                for (int i = 0; i < groups.Length; i++)
                {
                    CanvasGroup group = groups[i];
                    if (group != null && group.gameObject.activeInHierarchy && group.alpha < 0.02f && graphic.transform.IsChildOf(group.transform))
                        return false;
                }
            return true;
        }

        private static Camera CameraOf(Canvas canvas)
        {
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            if (root == null || root.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return root.worldCamera;
        }

        /// <summary>
        /// Every quarter second: the game's icons over the kitchen, its open-able emote wheels, and
        /// the words' place among the screen layers (over the game's HUD and icons when those are
        /// screen layers too, so the orders, timer and score never cover a word).
        /// </summary>
        private static void Refresh(float now)
        {
            if (now - s_iconsAt < 0.25f) return;
            s_iconsAt = now;
            s_graphics.Clear();
            s_groups.Clear();
            try
            {
                if (s_iconCanvas == null)
                {
                    GameObject named = GameUtils.GetNamedCanvas("HoverIconCanvas");
                    s_iconCanvas = named != null ? named.GetComponent<Canvas>() : null;
                }
                if (s_hudCanvas == null)
                {
                    GameObject named = GameUtils.GetNamedCanvas("ScalingHUDCanvas");
                    s_hudCanvas = named != null ? named.GetComponent<Canvas>() : null;
                }
            }
            catch (System.Exception)
            {
            }
            s_icons = s_iconCanvas != null
                ? s_iconCanvas.GetComponentsInChildren<HoverIconUIController>(false)
                : new HoverIconUIController[0];
            for (int i = 0; i < s_icons.Length; i++)
            {
                s_graphics[s_icons[i]] = s_icons[i].GetComponentsInChildren<Graphic>(false);
                CanvasGroup[] inside = s_icons[i].GetComponentsInChildren<CanvasGroup>(false);
                CanvasGroup[] over = s_icons[i].GetComponentsInParent<CanvasGroup>(false);
                var groups = new CanvasGroup[inside.Length + over.Length];
                inside.CopyTo(groups, 0);
                over.CopyTo(groups, inside.Length);
                s_groups[s_icons[i]] = groups;
            }

            int order = BaseOrder;
            order = Mathf.Max(order, OverlayOrder(s_iconCanvas) + 1);
            order = Mathf.Max(order, OverlayOrder(s_hudCanvas) + 1);
            s_order = Mathf.Min(order, 32000);

            // The game's emote wheels: one opens around a chef, and goes over the words there.
            // (Each chef's wheel is made once, so looking for new ones now and then is enough.)
            if (WheelSelector != null && SelectorObject != null && now - s_wheelsAt >= 2f)
            {
                s_wheelsAt = now;
                s_covers.Clear();
                ClientEmoteWheel[] wheels = Object.FindObjectsOfType<ClientEmoteWheel>();
                for (int i = 0; i < wheels.Length; i++)
                {
                    try
                    {
                        object selector = WheelSelector.GetValue(wheels[i]);
                        GameObject root = selector != null ? SelectorObject.GetValue(selector) as GameObject : null;
                        if (root != null) s_covers.Add(new Cover { Root = root });
                    }
                    catch (System.Exception)
                    {
                    }
                }
            }
        }

        private static int OverlayOrder(Canvas canvas)
        {
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            return root != null && root.renderMode == RenderMode.ScreenSpaceOverlay ? root.sortingOrder : int.MinValue + 1;
        }

        /// <summary>Where the open covers are this frame, in a words' layer.</summary>
        private static void PlaceCovers(Surface into)
        {
            into.Covers.Clear();
            // The game's own wheel is drawn over the whole main screen (or through the game camera),
            // so the view that camera is also counts it.
            Camera game = into.Ui != null && into.Ui.targetDisplay == 0 && into.World != null && into.World == SpecialFx.GameCamera() ? into.World : null;
            for (int i = 0; i < s_covers.Count; i++)
            {
                Cover cover = s_covers[i];
                if (cover.Root == null || !cover.Root.activeInHierarchy) continue;
                if (cover.Graphics == null) cover.Graphics = cover.Root.GetComponentsInChildren<Graphic>(true);
                bool any = false;
                float minX = 0f, minY = 0f, maxX = 0f, maxY = 0f;
                for (int g = 0; g < cover.Graphics.Length; g++)
                {
                    Graphic graphic = cover.Graphics[g];
                    if (graphic == null || !graphic.enabled || !graphic.gameObject.activeInHierarchy || graphic.color.a < 0.02f) continue;
                    Camera camera = CameraOf(graphic.canvas);
                    // shortcut: a view covers only with what its own camera draws and, in the game camera's
                    // view, the game's wheel, so other views' copies of a wheel don't push words aside; map them if missed.
                    if (into.Ui != null && camera != into.Ui && !(game != null && (camera == null || camera == game))) continue;
                    graphic.rectTransform.GetWorldCorners(s_corners);
                    for (int c = 0; c < 4; c++)
                    {
                        Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, s_corners[c]);
                        Vector2 local;
                        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(into.Layer, screen, into.Ui, out local)) continue;
                        if (!any)
                        {
                            minX = maxX = local.x;
                            minY = maxY = local.y;
                            any = true;
                        }
                        else
                        {
                            minX = Mathf.Min(minX, local.x);
                            maxX = Mathf.Max(maxX, local.x);
                            minY = Mathf.Min(minY, local.y);
                            maxY = Mathf.Max(maxY, local.y);
                        }
                    }
                }
                if (any) into.Covers.Add(Rect.MinMaxRect(minX - 8f, minY - 8f, maxX + 8f, maxY + 8f));
            }
        }

        /// <summary>Our own screen layer for the words (see the class summary for what is over and under it).</summary>
        private static bool Layer()
        {
            if (s_layer != null && s_canvas != null) return true;
            if (s_canvasObject == null)
            {
                s_canvasObject = new GameObject("ChefSkills_Words", typeof(RectTransform));
                Object.DontDestroyOnLoad(s_canvasObject);
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0) s_canvasObject.layer = uiLayer;
                Canvas canvas = s_canvasObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = s_order;
                CanvasScaler scaler = s_canvasObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }
            s_canvas = s_canvasObject.GetComponent<Canvas>();
            var go = new GameObject("Words", typeof(RectTransform));
            go.layer = s_canvasObject.layer;
            s_layer = (RectTransform)go.transform;
            s_layer.SetParent(s_canvasObject.transform, false);
            s_layer.anchorMin = Vector2.zero;
            s_layer.anchorMax = Vector2.one;
            s_layer.offsetMin = s_layer.offsetMax = Vector2.zero;
            var main = new Surface { Canvas = s_canvas, Layer = s_layer };
            if (s_surfaces.Count == 0) s_surfaces.Add(main);
            else s_surfaces[0] = main;
            return s_canvas != null;
        }

        /// <summary>
        /// Follows ChefCam's views: true while each has its own UI camera (and so its own layer here).
        /// ChefCam makes them again when players or settings change; so are the layers here.
        /// </summary>
        private static bool SyncViews()
        {
            List<ChefCamViews.View> views = ChefCamViews.Current();
            bool same = views.Count == s_surfaces.Count - 1;
            for (int i = 0; same && i < views.Count; i++)
            {
                Surface had = s_surfaces[i + 1];
                same = had.Canvas != null && had.Layer != null && had.World == views[i].World && had.Ui == views[i].Ui;
            }
            if (!same)
            {
                DropViews();
                for (int i = 0; i < views.Count; i++) s_surfaces.Add(MakeView(views[i], i));
            }
            return views.Count > 0;
        }

        private static Surface MakeView(ChefCamViews.View view, int index)
        {
            Canvas canvas = ChefCamViews.MakeCanvas("ChefSkills_Words view " + (index + 1), view, s_canvasObject.layer, s_order);
            var go = new GameObject("Words", typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var layer = (RectTransform)go.transform;
            layer.SetParent(canvas.transform, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            return new Surface { Canvas = canvas, Layer = layer, World = view.World, Ui = view.Ui };
        }

        /// <summary>Removes the views' layers (their words' objects with them); the words start again on the next ones.</summary>
        private static void DropViews()
        {
            for (int i = 1; i < s_surfaces.Count; i++)
                if (s_surfaces[i].Canvas != null) Object.Destroy(s_surfaces[i].Canvas.gameObject);
            if (s_surfaces.Count > 1) s_surfaces.RemoveRange(1, s_surfaces.Count - 1);
            for (int s = 0; s < s_stacks.Count; s++)
                for (int i = 0; i < s_stacks[s].Lines.Count; i++)
                {
                    List<Drawn> on = s_stacks[s].Lines[i].On;
                    if (on.Count > 1) on.RemoveRange(1, on.Count - 1);
                }
        }

        /// <summary>A word's objects on a layer: one put by, or new ones (the newest drawn over the others).</summary>
        private static Visual Take(Surface into)
        {
            List<Visual> pool = into.Pool;
            while (pool.Count > 0)
            {
                Visual pooled = pool[pool.Count - 1];
                pool.RemoveAt(pool.Count - 1);
                if (pooled.Rect == null) continue;
                pooled.Rect.gameObject.SetActive(true);
                pooled.Rect.SetAsLastSibling();
                pooled.Laid = false;
                return pooled;
            }
            var v = new Visual();
            v.Rect = Child(into.Layer, "Word");
            v.Rect.pivot = new Vector2(0.5f, 0f);
            v.Rect.sizeDelta = Vector2.zero;
            v.Group = v.Rect.gameObject.AddComponent<CanvasGroup>();
            v.Group.blocksRaycasts = false;
            v.Group.interactable = false;
            v.Plate = Picture(v.Rect, "Plate", SpecialFx.RoundBox, true);
            v.Edge = Picture(v.Rect, "Edge", SpecialFx.RoundFrame, true);
            v.Medal = Child(v.Rect, "Medal");
            v.Glow = Picture(v.Medal, "Glow", SpecialFx.Glow, false);
            v.Shadow = Picture(v.Medal, "Shadow", SpecialFx.Disc, false);
            v.Shadow.color = new Color(0.04f, 0.05f, 0.09f, 0.5f);
            v.Disc = Picture(v.Medal, "Disc", SpecialFx.Disc, false);
            v.Shine = Picture(v.Medal, "Shine", SpecialFx.Glow, false);
            v.Shine.color = new Color(1f, 1f, 1f, 0.22f);
            v.Picture = Picture(v.Medal, "Picture", null, false);
            v.Picture.preserveAspect = true;
            v.Ring = Picture(v.Medal, "Ring", SpecialFx.Ring, false);
            v.Ring.color = new Color(1f, 1f, 1f, 0.95f);

            RectTransform rect = Child(v.Rect, "Label");
            Text text = rect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = SpecialFx.Font;
            text.fontSize = FontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.06f, 0.1f, 0.9f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            v.Label = text;
            return v;
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            return rect;
        }

        private static Image Picture(Transform parent, string name, Sprite sprite, bool sliced)
        {
            Image image = Child(parent, name).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            if (sliced) image.type = Image.Type.Sliced;
            return image;
        }

        private static void Destroy(Line line)
        {
            for (int i = 0; i < line.On.Count; i++)
            {
                Visual v = line.On[i].V;
                if (v == null || v.Rect == null) continue;
                Surface from = i < s_surfaces.Count ? s_surfaces[i] : null;
                if (from != null && from.Layer != null && v.Rect.parent == from.Layer && from.Pool.Count < MaxPooled)
                {
                    v.Rect.gameObject.SetActive(false);
                    from.Pool.Add(v);
                }
                else Object.Destroy(v.Rect.gameObject);
            }
            line.On.Clear();
        }

        /// <summary>Removes every word (the level ended).</summary>
        internal static void Clear()
        {
            for (int s = 0; s < s_stacks.Count; s++)
                for (int i = 0; i < s_stacks[s].Lines.Count; i++) Destroy(s_stacks[s].Lines[i]);
            s_stacks.Clear();
            // Their objects go with the layers.
            DropViews();
            s_surfaces.Clear();
            s_graphics.Clear();
            s_groups.Clear();
            s_icons = new HoverIconUIController[0];
            s_iconCanvas = null;
            s_hudCanvas = null;
            s_covers.Clear();
            s_wheelsAt = float.MinValue;
            if (s_layer != null) Object.Destroy(s_layer.gameObject);
            s_layer = null;
            if (s_canvas != null) s_canvas.enabled = true;
            s_canvas = null;
            if (s_late) Canvas.willRenderCanvases -= Late;
            s_late = false;
        }
    }
}
