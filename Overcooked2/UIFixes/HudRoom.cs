using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using GameModes.Horde;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes
{
    /// <summary>
    /// The orders, the coins and the clock lie over the kitchen, and in many kitchens crates and counters stand under them. The HUD stays
    /// where the game draws it. The kitchen's camera moves instead, mostly by less than a tile, until every station is in the part of
    /// the picture that the HUD leaves free; only where a kitchen is too big for that part does the camera also go further away.
    /// </summary>
    internal sealed class HudRoom : MonoBehaviour
    {
        private sealed class Station { internal Transform At; internal Collider Box; internal Vector3 Was; internal Room.Thing Thing; }

        /// <summary>A part of the HUD: room that is its own whatever shows there, and its pictures but one, or none of them. Its edges (left,
        /// bottom, right, top) are parts of the window, counted outwards.</summary>
        private sealed class Sign { internal RectTransform At; internal Func<Rect> Own; internal Graphic But; internal bool Fixed; internal Vector4 Now, All = Nowhere; }

        private static readonly Vector4 Nowhere = Vector4.one * -9f;

        private readonly List<Station> stations = new List<Station>();
        private readonly HashSet<Transform> known = new HashSet<Transform>();
        private readonly List<Sign> hud = new List<Sign>();
        private ClientFlowControllerBase flow;
        private Room last, next, room;     // seen at the last look, being worked out, in use
        private float scan, search, look, asked, begun;   // begun: when people started to play

        // from whoever moves this camera: its lens, where that is in the middle of all its places (x, y and d are 0 there), and how far it goes
        internal Camera Lens;
        internal int View;   // which of Chef Cam's views this is, from 1; 0 is the game's own camera
        internal Vector3 Eye;
        internal float X, Y, Near, Far;
        internal Vector3 Others, Gone, Speed;   // for those who move it: what other mods add, and how far it has moved and how fast

        internal static HudRoom Of(Component camera)
        {
            HudRoom own = camera.GetComponent<HudRoom>();
            return own != null ? own : camera.gameObject.AddComponent<HudRoom>();
        }

        /// <summary>The camera wants to be there, seen from the middle of its places. How far is it to the nearest place where the HUD hides nothing?</summary>
        internal Vector3 Shift(Vector3 place)
        {
            if (!Plugin.ClearHud.Value) return Vector3.zero;   // nobody asks, so nothing is worked out either
            asked = Time.realtimeSinceStartup;
            if (room == null) return Vector3.zero;
            Transform eye = Lens.transform;
            Vector3 right = eye.right, up = eye.up, ahead = eye.forward;
            float x = Vector3.Dot(place, right), y = Vector3.Dot(place, up), d = -Vector3.Dot(place, ahead);
            float x2 = Mathf.Clamp(x, room.X0, room.X1), y2 = Mathf.Clamp(y, room.Y0, room.Y1), d2 = Mathf.Max(d, room.D);
            for (int i = 0; i < PlayerIDProvider.s_AllProviders.Count; i++)   // wherever the chefs walk, none leaves the picture because of this
            {
                Vector3 chef = PlayerIDProvider.s_AllProviders._items[i].transform.position - Eye;
                float cx = Vector3.Dot(chef, right), cy = Vector3.Dot(chef, up), high = room.Tan * (Vector3.Dot(chef, ahead) + d), wide = high * room.Aspect;
                if (Mathf.Abs(cx - x) > wide || Mathf.Abs(cy - y) > high) continue;
                x2 = x2 > x ? Mathf.Clamp(cx + wide - 0.6f, x, x2) : Mathf.Clamp(cx - wide + 0.6f, x2, x);
                y2 = y2 > y ? Mathf.Clamp(cy + high - 0.6f, y, y2) : Mathf.Clamp(cy - high + 0.6f, y2, y);
            }
            return right * (x2 - x) + up * (y2 - y) - ahead * (d2 - d);
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (next != null && next.Done) { room = next; next = null; }
            // Y: the camera of Last Frontier's world goes all about with the chefs, and what the HUD hides comes out as they walk
            if (next != null || now < look || now > asked + 0.5f || Y > 2f || !Lens.isActiveAndEnabled) return;
            look = now + 0.25f;
            if (begun == 0f && flow != null && flow.InRound) begun = now;
            if (now >= scan) { Scan(); scan = now + (begun == 0f ? 0.5f : Mathf.Clamp(now - begun, 0.5f, 30f)); }
            if (begun == 0f && hud.All(s => s.Own != null)) return;   // coins and clock come some seconds after the orders: one move does for all
            if (now >= search) { Search(); search = now + Mathf.Max(2f, begun == 0f ? 0f : now - begun); }   // ever more seldom: in the largest custom levels it takes longer than a frame
            Look();
        }

        private void Scan()
        {
            if (flow == null) flow = FindObjectOfType<ClientFlowControllerBase>();
            GameObject canvas = GameUtils.GetNamedCanvas("ScalingHUDCanvas");
            if (canvas == null) return;
            foreach (MonoBehaviour part in canvas.GetComponentsInChildren<MonoBehaviour>())
            {
                if (hud.Any(s => s.At == part.transform) || !(part is RecipeFlowGUI || part is ScoreUIController || part is DisplayTimeUIController
                    || part is SurvivalModeLevelTimerUIController || part is HealthUIController || part is MoneyUIController || part is WaveUIController)) continue;
                var at = (RectTransform)part.transform;
                var sign = new Sign { At = at };
                hud.Add(sign);
                Traverse of = Traverse.Create(part);
                if (part is RecipeFlowGUI)   // the usual room of its orders: a row of five, by the level's recipes
                {
                    List<Vector2> orders = GameUtils.GetLevelConfig().GetAllRecipes().Where(r => r != null && r.m_orderGuiDescription != null).Select(r => Order(r.m_orderGuiDescription)).ToList();
                    if (orders.Count == 0) orders.Add(new Vector2(161f, 192f));
                    float left = of.Field("m_distanceFromEndOfScreen").GetValue<float>(), high = orders.Max(o => o.y);
                    float wide = Mathf.Min(5, of.Field("m_maxOrdersAllowed").GetValue<int>()) * (orders.Average(o => o.x) + of.Field("m_distanceBetweenOrders").GetValue<float>());
                    sign.Own = () => new Rect(at.rect.xMin + left, at.rect.yMax - high, wide, high);
                }
                if (part is ScoreUIController)
                {
                    sign.But = of.Field("m_flameImage").GetValue<Graphic>();
                    Rect fire = SmallFlame.On(sign.But.transform);
                    hud.Add(new Sign { At = at, Own = () => fire, Fixed = true });
                }
            }
            foreach (string name in new[] { "ChefSkills_SkillBar", "ChefSkills_SkillBar view " + View })   // Chef Skills' buttons, unless they hang over the chefs' heads
            {
                GameObject skills = GameObject.Find(name);
                if (skills == null) continue;
                foreach (RectTransform icon in skills.GetComponentsInChildren<RectTransform>())
                {
                    RectTransform at = icon;
                    if ((at.name.StartsWith("Active") || at.name.StartsWith("Small")) && ((RectTransform)at.parent).anchorMin.y == 0f && hud.All(s => s.At != at))
                        hud.Add(new Sign { At = at, Own = () => at.rect, Fixed = true });
                }
            }
        }

        private void Search()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                foreach (MonoBehaviour thing in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if ((thing is AttachStation || thing is Interactable || thing is Teleportal) && known.Add(thing.transform)
                        && thing.GetComponent<CarryableItem>() == null && thing.GetComponent<StoryKevinCosmeticDecisions>() == null && thing.GetComponentInParent<PlayerControls>() == null)   // Kevin the dog can be petted, but he is no station
                        stations.Add(new Station { At = thing.transform, Box = thing.GetComponent<Collider>(), Was = thing.transform.position });
        }

        /// <summary>How large the game draws an order: 48 for each picture of food in it, room for two at least, and a rim for each part; the signs of how to cook it add a row.</summary>
        internal static Vector2 Order(RecipeWidgetUIController.RecipeTileData[] parts)
        {
            int pictures = 0;
            bool cooked = false;
            foreach (RecipeWidgetUIController.RecipeTileData part in parts.Where(p => p.m_children.Count == 0))
            {
                List<Sprite> signs = part.m_tileDefinition.m_modifierPictures;
                pictures += Mathf.Max(part.m_tileDefinition.m_mainPictures.Count, signs == null ? 0 : signs.Count);
                cooked |= signs != null && signs.Count > 0;
            }
            return new Vector2(48f * Mathf.Max(2, pictures) + 16f * parts.Length, cooked ? 192f : 144f);
        }

        /// <summary>Does the HUD hide a station from where the camera may be now? Then a thread works out a better place.</summary>
        private void Look()
        {
            Transform eye = Lens.transform;
            var now = new Room { Eye = Eye, Right = eye.right, Up = eye.up, Ahead = eye.forward, Tan = Mathf.Tan(Lens.fieldOfView * Mathf.Deg2Rad / 2f), Aspect = Lens.aspect, Window = Lens.rect,
                X = X, Y = Y, Near = Near, Far = Far };
            bool still = last != null && now.SameView(last), same = room != null && now.SameView(room);
            last = now;
            if (!still) return;   // the lens moves by itself just now, as in the shot that opens a level
            foreach (Sign sign in hud.ToArray())
            {
                if (sign.At == null) { hud.Remove(sign); continue; }
                if (sign.At.gameObject.activeInHierarchy) Measure(sign);
                now.Hud.Add(Part(sign.All));
            }
            foreach (Station s in stations)
            {
                if (s.At == null || !s.At.gameObject.activeInHierarchy) continue;
                Vector3 at = s.At.position;
                if ((at - s.Was).sqrMagnitude > 0.0004f) { s.Was = at; s.Thing = null; continue; }   // on the move: it counts where it stops
                if (s.Thing == null || !same)
                {
                    Vector3[] corners = Corners(s.Box, at);
                    s.Thing = corners.Any(LevelBounds.ActiveBoundsContain) ? now.See(corners) : new Room.Thing();   // out of the level's bounds nobody can use it or see it: in a tunnel, under water
                }
                if (s.Thing.Shown) now.Things.Add(s.Thing);
            }
            if (same && room.Suits(now)) return;
            if (same) now.Things = now.Things.Union(room.Things).ToList();   // stations that go come back: the camera doesn't sway with them
            next = now;
            ThreadPool.QueueUserWorkItem(delegate { now.Solve(); });
        }

        /// <summary>A station with what stands on it: from the floor to 0.4 m over its top.</summary>
        private static Vector3[] Corners(Collider box, Vector3 at)
        {
            Bounds all = box != null ? box.bounds : new Bounds(at, Vector3.one * 1.2f);
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = new Vector3((i & 1) == 0 ? all.min.x : all.max.x, at.y + ((i & 2) == 0 ? 0f : 0.9f), (i & 4) == 0 ? all.min.z : all.max.z);
            return corners;
        }

        /// <summary>An edge counts where it rests: coins that pulse and orders that slide in take no more room than they do afterwards.</summary>
        private static void Measure(Sign sign)
        {
            Vector4 now = Nowhere;
            Canvas canvas = sign.At.GetComponentInParent<Canvas>().rootCanvas;
            Camera by = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;   // that of a view, for what lies in that view only
            if (sign.Own != null) Grow(ref now, by, sign.At, sign.Own());
            if (!sign.Fixed)
                foreach (Graphic picture in sign.At.GetComponentsInChildren<Graphic>())
                    if (picture != sign.But && picture.enabled && picture.color.a > 0f) Grow(ref now, by, picture.rectTransform, picture.rectTransform.rect);
            for (int i = 0; i < 4; i++)
                if (now[i] == sign.Now[i] && now[i] > sign.All[i]) sign.All[i] = now[i];
            sign.Now = now;
        }

        private static void Grow(ref Vector4 edges, Camera by, Transform at, Rect rect)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = at.TransformPoint((i & 1) == 0 ? rect.xMin : rect.xMax, (i & 2) == 0 ? rect.yMin : rect.yMax, 0f);
                Vector2 on = by != null ? Rect.NormalizedToPoint(by.rect, by.WorldToViewportPoint(corner)) : new Vector2(corner.x / Screen.width, corner.y / Screen.height);   // else its world is the window's pixels
                edges = Vector4.Max(edges, new Vector4(-on.x, -on.y, on.x, on.y));
            }
        }

        /// <summary>The same in the picture of this lens, which may be a part of the window, with a little air.</summary>
        private Room.Part Part(Vector4 edges)
        {
            Rect see = Lens.rect;
            float left = (-edges.x - see.x) / see.width, right = (edges.z - see.x) / see.width, low = (-edges.y - see.y) / see.height, high = (edges.w - see.y) / see.height;
            bool top = low + high > 1f;
            if (top ? high < 0.8f : low > 0.2f) return new Room.Part { Left = 9f };   // somebody moved it into the middle of the picture: no kitchen can make room there
            return new Room.Part { Left = 2f * left - 1.01f, Right = 2f * right - 0.99f, Edge = top ? 2f * low - 1.01f : 2f * high - 0.99f, Top = top };
        }
    }

    /// <summary>At the highest tip a fire two tiles high burns on the coin, over whatever stands there. Half as big, it stays at its coin.</summary>
    internal sealed class SmallFlame : MonoBehaviour
    {
        private Vector3 at, size, fullAt, fullSize;
        private bool small;

        /// <summary>Gives the room the fire takes on its panel then, which in versus has it the other way round for the second team.</summary>
        internal static Rect On(Transform flame)
        {
            Vector3 coin = flame.parent.Find("Coin").localPosition;
            SmallFlame own = flame.GetComponent<SmallFlame>();
            if (own == null)
            {
                own = flame.gameObject.AddComponent<SmallFlame>();
                own.fullAt = flame.localPosition; own.fullSize = flame.localScale;
                own.at = (own.fullAt + coin) / 2f; own.size = own.fullSize / 2f;
            }
            return new Rect(coin.x - (own.at.x > coin.x ? 18f : 92f), 0f, 110f, coin.y + 115f);
        }

        private void LateUpdate()
        {
            bool on = Plugin.ClearHud.Value;
            if (on) { transform.localPosition = at; transform.localScale = size; }   // every time, because the panel's own animations set them back
            else if (small) { transform.localPosition = fullAt; transform.localScale = fullSize; }
            small = on;
        }
    }

    /// <summary>
    /// A kitchen as its camera sees it, and where that camera may be so that the HUD hides none of the stations. The game moves its camera
    /// a little to the sides (x), up and down (y) and away (d) about one point; everything here is measured from there, in metres along the
    /// lens's own axes.
    /// </summary>
    internal sealed class Room
    {
        /// <summary>A part of the HUD, on a screen from -1 to 1. It takes all from its edge to the top or the bottom of the screen.</summary>
        internal struct Part { internal float Left, Right, Edge; internal bool Top; }

        /// <summary>A station, and how far out each way the game's own camera lets it get: 1 is the edge of the screen.</summary>
        internal sealed class Thing { internal Vector3[] Corners; internal float Left = 1f, Right = 1f, Bottom = 1f, Top = 1f; internal bool Shown; }

        internal Vector3 Eye, Right, Up, Ahead;
        internal float Tan, Aspect;
        internal Rect Window;                      // the part of the window this camera has
        internal float X, Y, Near, Far;            // the game's camera goes from -X to X, -Y to Y, Near to Far
        internal List<Part> Hud = new List<Part>();
        internal List<Thing> Things = new List<Thing>();

        internal float X0, X1, Y0, Y1, D;          // the answer: X0 to X1, Y0 to Y1, at least D away
        internal float Missing;                    // metres of the kitchen that don't fit even so
        internal volatile bool Done;

        /// <summary>The camera goes along the kitchen with the chefs: no place shows all of it.</summary>
        private bool Travels { get { return X > 2f; } }

        internal bool SameView(Room other)
        {
            return (Eye - other.Eye).sqrMagnitude < 0.0001f && (Ahead - other.Ahead).sqrMagnitude + (Up - other.Up).sqrMagnitude < 0.00001f
                && Mathf.Abs(Tan - other.Tan) + Mathf.Abs(Aspect - other.Aspect) < 0.001f && Window == other.Window;
        }

        internal Vector3 Seen(Vector3 place)
        {
            place -= Eye;
            return new Vector3(Vector3.Dot(place, Right), Vector3.Dot(place, Up), Vector3.Dot(place, Ahead));
        }

        internal Thing See(Vector3[] corners)
        {
            for (int i = 0; i < corners.Length; i++) corners[i] = Seen(corners[i]);
            return Look(corners);
        }

        /// <summary>A station counts where the game's own camera shows three quarters of it: the rest is off the screen anyway.</summary>
        internal Thing Look(Vector3[] corners)
        {
            var t = new Thing { Corners = corners };
            Vector3 least = corners[0], most = corners[0];
            foreach (Vector3 c in corners)
            {
                least = Vector3.Min(least, c); most = Vector3.Max(most, c);
                float high = Tan * (c.z + Near), wide = high * Aspect;
                if (high < 0.1f) return t;   // behind the camera
                t.Left = Mathf.Max(t.Left, (X - c.x) / wide); t.Right = Mathf.Max(t.Right, (X + c.x) / wide);
                t.Bottom = Mathf.Max(t.Bottom, (Y - c.y) / high); t.Top = Mathf.Max(t.Top, (Y + c.y) / high);
            }
            Vector3 middle = (least + most) / 2f, size = most - least;
            float half = Tan * (middle.z + Far);
            t.Shown = Mathf.Abs(middle.y) + size.y / 4f < half + Y && Mathf.Abs(middle.x) + size.x / 4f < half * Aspect + X;
            return t;
        }

        /// <summary>How low and how high may the camera be, if it is anywhere from x0 to x1 and from d0 to d1? Gives the metres that are missing.</summary>
        private float Heights(float x0, float x1, float d0, float d1, out float lowest, out float highest)
        {
            lowest = -1000f; highest = 1000f;
            float beside = 0f;
            foreach (Thing t in Things)
            {
                float left = 1000f, right = -1000f;
                foreach (Vector3 c in t.Corners)
                    for (int far = 0; far < 2; far++)
                    {
                        float wide = Tan * Aspect * (c.z + (far == 0 ? d0 : d1)), l = c.x - x1, r = c.x - x0;
                        if (l / wide < left) left = l / wide;
                        if (r / wide > right) right = r / wide;
                        if (-l - t.Left * wide > beside) beside = -l - t.Left * wide;
                        if (r - t.Right * wide > beside) beside = r - t.Right * wide;
                    }
                float top = t.Top, bottom = -t.Bottom;
                foreach (Part p in Hud)
                    if (right > p.Left && left < p.Right)
                    {
                        if (p.Top && p.Edge < top) top = p.Edge;
                        if (!p.Top && p.Edge > bottom) bottom = p.Edge;
                    }
                foreach (Vector3 c in t.Corners)
                    for (int far = 0; far < 2; far++)
                    {
                        float high = Tan * (c.z + (far == 0 ? d0 : d1));
                        if (c.y - top * high > lowest) lowest = c.y - top * high;
                        if (c.y - bottom * high < highest) highest = c.y - bottom * high;
                    }
            }
            return (beside > 0.001f ? beside : 0f) + Mathf.Max(0f, lowest - highest);
        }

        /// <summary>Does this answer also do for the kitchen as it is now?</summary>
        internal bool Suits(Room now)
        {
            float lowest, highest;
            float missing = now.Heights(X0, X1, D, Mathf.Max(D, Far), out lowest, out highest), slack = Missing + 0.02f;
            return missing <= slack && lowest <= Y0 + slack && highest >= Y1 - slack;
        }

        internal void Solve()
        {
            float lowest, highest;
            X0 = -X; X1 = X; Y0 = -Y; Y1 = Y; D = Near;
            if (Heights(X0, X1, D, Far, out lowest, out highest) > 0f || lowest > -Y || highest < Y) Search();   // else nothing is ever hidden: all stays as it is
            Done = true;
        }

        /// <summary>The place nearest to the game's own, then as much of the game's to and fro as hides nothing.</summary>
        private void Search()
        {
            float lowest, highest, best = float.MaxValue, x = 0f, y = 0f;
            for (float d = Near; d <= 2f * Near; d += 0.2f)
            {
                float back = 1.5f * (d - Near);
                if (back * back >= best) break;
                for (int i = 0; ; i++)
                {
                    float side = 0.1f * ((i + 1) / 2) * (i % 2 == 0 ? -1f : 1f), cost = back * back + 2f * side * side;
                    if (cost >= best || side < -4f) break;
                    float missing = Heights(Travels ? -X : side, Travels ? X : side, d, Mathf.Max(d, Far), out lowest, out highest);
                    float at = lowest > highest ? (lowest + highest) / 2f : Mathf.Clamp(0f, lowest, highest);
                    cost += at * at + 1000f * missing;
                    if (cost < best) { best = cost; x = side; y = at; D = d; Missing = missing; }
                    if (Travels) break;
                }
            }
            if (!Travels)
            {
                X0 = X1 = x;
                while (X1 < X && Fits(X0, X1 + 0.1f, y)) X1 += 0.1f;
                while (X0 > -X && Fits(X0 - 0.1f, X1, y)) X0 -= 0.1f;
            }
            Heights(X0, X1, D, Mathf.Max(D, Far), out lowest, out highest);
            Y0 = Mathf.Min(y, Mathf.Max(lowest, -Y)); Y1 = Mathf.Max(y, Mathf.Min(highest, Y));
        }

        private bool Fits(float x0, float x1, float y)
        {
            float lowest, highest;
            return Heights(x0, x1, D, Mathf.Max(D, Far), out lowest, out highest) <= Missing && lowest <= y + 0.001f && highest >= y - 0.001f;
        }
    }

    /// <summary>The game's own camera: it stays round one point and goes a little to and fro with the chefs.</summary>
    [HarmonyPatch(typeof(MultiplayerCamera), "GetIdealLocation")]
    internal static class KitchenCamera
    {
        private static Vector3 mine;

        [HarmonyPostfix, HarmonyPriority(Priority.First)]
        private static void Own(MultiplayerCamera __instance, ref Vector3 __result, Camera ___m_camera, Vector3 ___m_basePos, float ___m_maxRDistance, float ___m_maxUDistance, float ___m_minDistance, float ___m_maxDistance)
        {
            if (!___m_camera.CompareTag("MainCamera")) return;   // in custom levels with a camera for each chef: those go about with their chefs
            HudRoom room = HudRoom.Of(__instance);
            Transform rig = __instance.transform, eye = ___m_camera.transform;
            Vector3 middle = ___m_basePos + (eye.forward - rig.forward) * (___m_minDistance + ___m_maxDistance) / 2f;   // for the few lenses that look another way than their camera
            room.Lens = ___m_camera;
            room.Eye = middle + room.Others + eye.position - rig.position;
            room.X = ___m_maxRDistance; room.Y = ___m_maxUDistance; room.Near = ___m_minDistance; room.Far = ___m_maxDistance;
            __result += room.Shift(__result - middle);
            mine = __result;
        }

        /// <summary>What other mods add to the place, such as custom levels that move their camera, isn't undone: the answer takes it in.</summary>
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void All(MultiplayerCamera __instance, Vector3 __result)
        {
            HudRoom room = __instance.GetComponent<HudRoom>();
            if (room != null) room.Others = __result - mine;
        }
    }

    /// <summary>
    /// Chef Cam with "Follow chefs" off holds the game's camera and shows the kitchen in views of its own that stand still: these move, too.
    /// Its views that follow a chef stay as they are, because there the kitchen passes under the HUD anyway.
    /// </summary>
    [HarmonyPatch]
    internal static class ChefCamViews
    {
        private static FieldInfo views, world, distance;
        private static ConfigEntry<bool> follow;

        private static bool Prepare()
        {
            return Chainloader.PluginInfos.ContainsKey(Plugin.ChefCam);
        }

        private static MethodBase TargetMethod()
        {
            Type plugin = Chainloader.PluginInfos[Plugin.ChefCam].Instance.GetType(), all = plugin.Assembly.GetType("ChefCam.Views");
            follow = (ConfigEntry<bool>)AccessTools.Field(plugin, "Enabled").GetValue(null);
            views = AccessTools.Field(all, "All");
            world = AccessTools.Field(AccessTools.Inner(all, "View"), "World");
            distance = AccessTools.Field(all, "s_distance");
            return AccessTools.Method(all, "Follow");
        }

        private static void Postfix()
        {
            if (follow.Value) return;
            int number = 0;
            foreach (object view in (IEnumerable)views.GetValue(null))   // Chef Cam has just put each of them in its own place
            {
                var lens = (Camera)world.GetValue(view);
                HudRoom room = HudRoom.Of(lens);
                Transform eye = lens.transform;
                Vector3 back = eye.forward * -(float)distance.GetValue(null);
                room.Lens = lens;
                room.View = ++number;
                room.Eye = eye.position - back;
                room.Near = room.Far = back.magnitude;
                Vector3 to = room.Shift(back);
                room.Gone = Vector3.SmoothDamp(room.Gone, to, ref room.Speed, 0.45f, 14f, Time.unscaledDeltaTime);   // as calmly as Chef Cam moves them
                eye.position += room.Gone;
            }
        }
    }
}
