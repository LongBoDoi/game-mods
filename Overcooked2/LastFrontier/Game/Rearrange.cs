using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using LastFrontier.Art;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastFrontier.Game
{
    /// <summary>
    /// Homestead layout mode. Every child of Design/Counters is a unit (a station, or the sink and pass on two tiles);
    /// the coop, barn and sty move as one piece with their props. Each machine stands the units where World.layout
    /// says (Apply); in layout mode a chef with empty hands picks a unit up with PICK UP and puts it down on a free
    /// tile, and the host checks the move (Core/Layout.cs) against the generator's grid (levels/homestead.grid).
    /// </summary>
    internal static class Rearrange
    {
        // shortcut: homestead 40x28 hard-coded, read W/H from the grid if another scene gets layouts.
        private const float T = 1.2f;
        private const int OC = 20, OR = 14, W = 40, H = 28;

        private sealed class Piece
        {
            internal Unit u;
            internal Transform stub;
            internal StaticGridLocation sgl;
            internal float off;                 // the generator turns ovens and sinks half round
            internal Transform[] members;       // a group's props, at rel from the anchor stub
            internal Vector3[] rel;
            internal int c, r, q;               // where it stands now
        }

        private static bool s_on, s_sanitized;
        private static Board s_board;
        private static readonly List<Unit> s_units = new List<Unit>();
        private static readonly Dictionary<string, Piece> s_pieces = new Dictionary<string, Piece>();
        private static string s_stamp;
        private static readonly Dictionary<PlayerControls, string> s_carry = new Dictionary<PlayerControls, string>();
        // The tile each carried unit was lifted from: the host refuses the drop once someone else moved it meanwhile.
        private static readonly Dictionary<PlayerControls, Place> s_from = new Dictionary<PlayerControls, Place>();
        private static readonly Dictionary<PlayerControls, string> s_seen = new Dictionary<PlayerControls, string>();   // last checked spot -> result
        private static readonly Dictionary<PlayerControls, string> s_why = new Dictionary<PlayerControls, string>();
        private static GameObject s_root;
        private static readonly List<MeshRenderer> s_quads = new List<MeshRenderer>();
        private static Mesh s_green, s_red;

        internal static bool On { get { return s_on; } }
        internal static List<Unit> Units { get { return s_units; } }

        /// <summary>Every machine, right after Bind.Scan: the units at their default spots. Off unless the grid matches the scene.</summary>
        internal static void Scan()
        {
            Reset();
            string text = null;
            Stream stream = typeof(Rearrange).Assembly.GetManifestResourceStream("LastFrontier.homestead.grid");
            if (stream != null)
                using (var reader = new StreamReader(stream)) text = reader.ReadToEnd();
            Board board = Board.Parse(text);
            Marker sign = Bind.Find("sign", "restaurant");
            if (text == null || board.W != W || board.H != H || sign == null || sign.t.parent == null)
            {
                Plugin.Log.LogWarning("Last Frontier: không có lưới sắp xếp hợp lệ cho homestead, tắt chế độ sắp xếp.");
                return;
            }

            // Groups: a zone with a work station of its name inside; its members are the props inside the zone.
            var groups = new Dictionary<Transform, Piece>();
            foreach (Marker z in Bind.OfKind("zone"))
            {
                string[] parts = (z.id ?? "").Split('|');
                float zw, zh;
                Marker anchor = parts.Length == 2 ? Bind.Find("work", parts[0]) : null;
                if (anchor == null || !Dress.ParseSize(parts[1], out zw, out zh)) continue;
                int c0 = Mathf.RoundToInt(z.t.position.x / T + OC - (zw - 1f) / 2f), r0 = Mathf.RoundToInt(OR - z.t.position.z / T - (zh - 1f) / 2f);
                int ac, ar;
                Tile(anchor.t.position, out ac, out ar);
                if (ac < c0 || ar < r0 || ac >= c0 + zw || ar >= r0 + zh) continue;
                var offs = new List<int> { 0, 0 };
                var members = new List<Transform>();
                var rel = new List<Vector3>();
                foreach (Marker m in Bind.OfKind("prop"))
                {
                    int mc, mr;
                    Tile(m.t.position, out mc, out mr);
                    if (mc < c0 || mr < r0 || mc >= c0 + zw || mr >= r0 + zh) continue;
                    offs.Add(mc - ac);
                    offs.Add(mr - ar);
                    members.Add(m.t);
                    rel.Add(m.t.position - anchor.t.position);
                }
                groups[anchor.t] = new Piece { members = members.ToArray(), rel = rel.ToArray(), u = new Unit { offs = offs.ToArray() } };
            }

            foreach (Transform stub in sign.t.parent)
            {
                string name = stub.name ?? "";
                if (Where.Of(stub.position) != "homestead") continue;   // only the Homestead has a layout mode
                if (name.StartsWith("LF|crate|supply.", StringComparison.Ordinal) || name.StartsWith("LF|fish|", StringComparison.Ordinal)) continue;
                Piece p;
                if (!groups.TryGetValue(stub, out p)) p = new Piece { u = new Unit() };
                p.stub = stub;
                p.sgl = stub.GetComponentInChildren<StaticGridLocation>(true);
                p.off = name.StartsWith("Oven", StringComparison.Ordinal) || name.StartsWith("Sink", StringComparison.Ordinal) ? 180f : 0f;
                p.u.key = name;
                if (p.u.offs == null && (name.StartsWith("Sink", StringComparison.Ordinal) || name.StartsWith("ServingStation", StringComparison.Ordinal))) p.u.size = 2;
                p.u.q = Mathf.RoundToInt((stub.eulerAngles.y - p.off) / 90f) & 3;
                Vector3 at = stub.position;
                if (p.u.size == 2) at -= Dir(p.u.q + 1) * (T / 2f);
                Tile(at, out p.u.c, out p.u.r);
                p.c = p.u.c;
                p.r = p.u.r;
                p.q = p.u.q;
                foreach (int[] t in Layout.Tiles(p.u, p.u.c, p.u.r, p.u.q))
                    if (board.At(t[0], t[1]) != '.')
                    {
                        Plugin.Log.LogWarning("Last Frontier: lưới sắp xếp cũ hơn cảnh (" + name + " ở " + t[0] + "," + t[1] + "), tắt chế độ sắp xếp.");
                        Reset();
                        return;
                    }
                if (s_pieces.ContainsKey(name)) continue;
                s_pieces[name] = p;
                s_units.Add(p.u);
            }
            // levels/homestead.txt moved the builder across the road to the shops; a scene made before that still has
            // it against the sty, so its default spot moves here (Apply stands it there unless the team placed it).
            MoveDefault(board, Bind.Find("store", "upgrades"), 13, 23);
            s_board = board;
            s_on = true;
            Plugin.Log.LogInfo("Last Frontier: " + s_units.Count + " khối có thể sắp xếp.");
        }

        /// <summary>A unit's default spot as levels/homestead.txt now has it, when the scene's own is older; left alone
        /// when the tile is not open ground or another unit's default stands there.</summary>
        private static void MoveDefault(Board board, Marker m, int c, int r)
        {
            Piece p;
            if (m == null || !s_pieces.TryGetValue(m.t.name ?? "", out p) || p.stub != m.t || p.u.offs != null || p.u.size != 1) return;
            if ((p.u.c == c && p.u.r == r) || board.At(c, r) != '.') return;
            foreach (Unit u in s_units)
                if (u != p.u)
                    foreach (int[] t in Layout.Tiles(u, u.c, u.r, u.q))
                        if (t[0] == c && t[1] == r) return;
            p.u.c = c;
            p.u.r = r;
        }

        /// <summary>Every machine, each slow step (and the host right after a move): stands every unit where the World says.</summary>
        internal static void Apply(World w)
        {
            if (!s_on || w == null) return;
            if (FrontierSync.IsHost && !s_sanitized)
            {
                s_sanitized = true;
                if (Layout.Sanitize(w, s_board, s_units) > 0)
                {
                    FrontierSync.Commit();
                    Toasts.Push(Lang.T("Some stations could not stay where they were put and went back to their usual spot.",
                        "Vài món đồ bếp không để ở chỗ mới được nên đã về lại chỗ cũ."));
                }
            }
            var stamp = new StringBuilder();
            foreach (Place p in w.layout)
                if (p != null) stamp.Append(p.unit).Append(',').Append(p.c).Append(',').Append(p.r).Append(',').Append(p.q).Append(';');
            string now = stamp.ToString();
            if (now == s_stamp) return;
            s_stamp = now;

            var changed = new List<KeyValuePair<Piece, Place>>();
            foreach (Piece piece in s_pieces.Values)
            {
                Place p = Layout.Where(w, piece.u);
                if (p.c != piece.c || p.r != piece.r || (piece.u.offs == null && (p.q & 3) != piece.q)) changed.Add(new KeyValuePair<Piece, Place>(piece, p));
            }
            if (changed.Count == 0) return;
            // Free every old cell first: OccupyGrid does nothing on a taken cell.
            foreach (var kv in changed)
            {
                StaticGridLocation g = kv.Key.sgl;
                if (g != null && g.IsGridOccupant()) g.AccessGridManager.DeoccupyGrid(g.GridIndex);
            }
            foreach (var kv in changed)
            {
                Piece piece = kv.Key;
                Place p = kv.Value;
                Vector3 at = Pos(p.c, p.r, piece.stub.position.y);
                if (piece.u.offs != null)
                {
                    piece.stub.position = at;
                    for (int i = 0; i < piece.members.Length; i++)
                        if (piece.members[i] != null) piece.members[i].position = at + piece.rel[i];
                }
                else
                {
                    piece.q = p.q & 3;
                    if (piece.u.size == 2) at += Dir(piece.q + 1) * (T / 2f);
                    piece.stub.position = at;
                    piece.stub.rotation = Quaternion.Euler(0f, piece.q * 90f + piece.off, 0f);
                }
                piece.c = p.c;
                piece.r = p.r;
                if (piece.sgl == null) continue;
                piece.sgl.Initialise();
                if (!piece.sgl.IsGridOccupant()) Plugin.Log.LogError("Last Frontier: " + piece.u.key + " không chiếm được ô lưới ở " + p.c + "," + p.r + ".");
            }
            Physics.SyncTransforms();
            Dress.Scene(Bind.All);
            Dress.Gates(w);
        }

        /// <summary>Host: "layout" (n = on), "place" (a = unit, b = "fc,fr,c,r,q"), "relayout" (everything back).</summary>
        internal static bool HandleOp(World w, Op op)
        {
            if (!s_on || w == null || op == null) return false;
            Piece piece;
            switch (op.kind)
            {
                case "layout":
                    if (!Layout.SetMode(w, op.n != 0, op.who ?? "")) return false;
                    FrontierSync.Commit();
                    return true;
                case "place":
                {
                    string[] v = (op.b ?? "").Split(',');
                    var n = new int[5];
                    if (!w.layoutMode || op.a == null || !s_pieces.TryGetValue(op.a, out piece) || v.Length != 5) return false;
                    for (int i = 0; i < 5; i++)
                        if (!int.TryParse(v[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out n[i])) return false;
                    if (ChefOn(Layout.Tiles(piece.u, n[2], n[3], n[4]))) return false;
                    if (!Layout.Move(w, s_board, s_units, op.a, n[0], n[1], n[2], n[3], n[4])) return false;
                    Apply(w);
                    FrontierSync.Commit();
                    return true;
                }
                case "relayout":
                    if (!w.layoutMode) return false;
                    foreach (Place moved in w.layout)
                        if (s_pieces.TryGetValue(moved.unit, out piece) && ChefOn(Layout.Tiles(piece.u, piece.u.c, piece.u.r, piece.u.q))) return false;
                    Layout.Reset(w);
                    Apply(w);
                    FrontierSync.Commit();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The unit standing on (c,r) as the World has it, or null.</summary>
        internal static string At(World w, int c, int r)
        {
            if (!s_on || w == null) return null;
            foreach (Unit u in s_units)
            {
                Place p = Layout.Where(w, u);
                foreach (int[] t in Layout.Tiles(u, p.c, p.r, p.q))
                    if (t[0] == c && t[1] == r) return u.key;
            }
            return null;
        }

        /// <summary>null when the unit may go to (c,r,q) now; else Layout.Check's reason or "chef".</summary>
        internal static string Why(World w, string key, int c, int r, int q)
        {
            Piece piece;
            if (!s_on || w == null || key == null || !s_pieces.TryGetValue(key, out piece)) return "unknown";
            if (ChefOn(Layout.Tiles(piece.u, c, r, q))) return "chef";
            return Layout.Check(w, s_board, s_units, key, c, r, q);
        }

        internal static string WhyText(string why)
        {
            switch (why)
            {
                case "chef": return Lang.T("A chef is standing there.", "Có đầu bếp đang đứng ở đó.");
                case "taken": return Lang.T("Something already stands there.", "Chỗ đó có đồ rồi.");
                case "reach": return Lang.T("That would cut off a path: every station and every open tile must stay reachable.",
                    "Đặt vậy là bít lối: món đồ bếp nào, ô trống nào cũng phải đi tới được.");
                default: return Lang.T("It cannot stand there: put it on open ground.", "Không đặt ở đó được: hãy chọn chỗ đất trống.");
            }
        }

        /// <summary>An open tile beside the unit standing at `at` (south first, where the generator faces stations), or false.</summary>
        internal static bool Beside(World w, Vector3 at, out Vector3 to)
        {
            to = at;
            if (!s_on || w == null) return false;
            int c, r;
            Tile(at, out c, out r);
            string key = At(w, c, r);
            Piece piece;
            List<int[]> tiles = key != null && s_pieces.TryGetValue(key, out piece) ? Layout.Tiles(piece.u, piece.c, piece.r, piece.q) : new List<int[]> { new[] { c, r } };
            foreach (int d in new[] { 2, 0, 3, 1 })
                foreach (int[] t in tiles)
                {
                    int tc = t[0] + Layout.Dc(d), tr = t[1] + Layout.Dr(d);
                    char ch = s_board.At(tc, tr);
                    if ((ch == '.' || ch == ',' || (ch >= '1' && ch <= '4')) && At(w, tc, tr) == null)
                    {
                        to = Pos(tc, tr, at.y);
                        return true;
                    }
                }
            return false;
        }

        // ---- carrying (every machine, its own chefs) ----

        /// <summary>From the pick-up patch, a local chef with empty hands pressed PICK UP in layout mode: true = the press is ours.</summary>
        internal static bool Press(PlayerControls chef, int seat)
        {
            World w = Frontier.W;
            int c, r, q;
            Front(chef.transform, out c, out r, out q);
            string key;
            Piece piece;
            if (!s_carry.TryGetValue(chef, out key))
            {
                key = At(w, c, r);
                if (key == null || !s_pieces.TryGetValue(key, out piece)) return false;
                foreach (PlayerControls pc in Chefs())
                {
                    ClientInteractable busy = pc.GetCurrentlyInteracting();
                    if (busy != null && busy.transform.IsChildOf(piece.stub))
                    {
                        Toasts.Push(Lang.T("Someone is working there.", "Có người đang làm ở đó."));
                        return true;
                    }
                }
                s_carry[chef] = key;
                Place at = Layout.Where(w, piece.u);
                s_from[chef] = new Place { unit = at.unit, c = at.c, r = at.r, q = at.q };
                return true;
            }
            piece = s_pieces[key];
            Spot(chef.transform, piece.u, out c, out r, out q);
            string why = Why(w, key, c, r, q);
            if (why != null)
            {
                Toasts.Push(WhyText(why));
                return true;
            }
            Place from = s_from[chef];
            FrontierSync.Request(new Op
            {
                kind = "place",
                a = key,
                b = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4}", from.c, from.r, c, r, q),
                who = Players.LocalKey(seat) ?? ""
            });
            Drop(chef);
            return true;
        }

        /// <summary>Every frame: the carried unit's tiles under each carrying chef, green where it may go, red where not.</summary>
        internal static void PollCarry()
        {
            if (s_carry.Count == 0) return;
            World w = Frontier.W;
            if (!s_on || w == null || !w.layoutMode)
            {
                DropAll();
                return;
            }
            int used = 0;
            bool hidden = Ui.Hidden();
            var gone = new List<PlayerControls>();
            foreach (var kv in s_carry)
            {
                PlayerControls chef = kv.Key;
                Piece piece;
                Place from;
                if (chef == null || !s_pieces.TryGetValue(kv.Value, out piece) || !s_from.TryGetValue(chef, out from) ||
                    !Same(from, Layout.Where(w, piece.u)))
                {
                    gone.Add(chef);
                    continue;
                }
                int c, r, q;
                Spot(chef.transform, piece.u, out c, out r, out q);
                List<int[]> tiles = Layout.Tiles(piece.u, c, r, q);
                // Layout.Check floods the board: once per spot and layout, not every frame. Chefs move, so they are checked live.
                string spot = kv.Value + "|" + c + "|" + r + "|" + q + "|" + s_stamp;
                string why, seen;
                if (!s_seen.TryGetValue(chef, out seen) || seen != spot)
                {
                    s_seen[chef] = spot;
                    s_why[chef] = Layout.Check(w, s_board, s_units, kv.Value, c, r, q);
                }
                why = s_why[chef] ?? (ChefOn(tiles) ? "chef" : null);
                Labels.Put(chef, chef.transform, Lang.T("Put it down on a green tile", "Đặt xuống ô xanh"), null, -1f,
                    why == null ? new Color(0.27f, 0.66f, 0.3f, 1f) : new Color(0.78f, 0.27f, 0.22f, 1f));
                if (hidden) continue;
                foreach (int[] t in tiles)
                {
                    MeshRenderer quad = Quad(used++);
                    if (quad == null) continue;
                    quad.GetComponent<MeshFilter>().sharedMesh = why == null ? s_green : s_red;
                    quad.transform.position = Pos(t[0], t[1], 0.05f);
                    if (!quad.gameObject.activeSelf) quad.gameObject.SetActive(true);
                }
            }
            foreach (PlayerControls chef in gone) Drop(chef);
            for (int i = used; i < s_quads.Count; i++)
                if (s_quads[i] != null && s_quads[i].gameObject.activeSelf) s_quads[i].gameObject.SetActive(false);
        }

        /// <summary>Scene left: forget everything.</summary>
        internal static void Reset()
        {
            DropAll();
            if (s_root != null) Object.Destroy(s_root);
            s_root = null;
            s_quads.Clear();
            s_units.Clear();
            s_pieces.Clear();
            s_board = null;
            s_stamp = null;
            s_on = false;
            s_sanitized = false;
        }

        private static void Drop(PlayerControls chef)
        {
            s_carry.Remove(chef);
            s_from.Remove(chef);
            s_seen.Remove(chef);
            s_why.Remove(chef);
            if (chef != null) Labels.Remove(chef);
            if (s_carry.Count == 0)
                foreach (MeshRenderer quad in s_quads)
                    if (quad != null) quad.gameObject.SetActive(false);
        }

        private static void DropAll()
        {
            foreach (PlayerControls chef in new List<PlayerControls>(s_carry.Keys)) Drop(chef);
        }

        private static MeshRenderer Quad(int i)
        {
            if (s_root == null)
            {
                s_root = new GameObject("LF_Layout");
                s_quads.Clear();
                var b = new MeshKit.Builder();
                b.Box(Vector3.zero, new Vector3(1.1f, 0.04f, 1.1f), new Color32(70, 190, 80, 255));
                s_green = b.Build("layout_green");
                b.Clear();
                b.Box(Vector3.zero, new Vector3(1.1f, 0.04f, 1.1f), new Color32(210, 70, 55, 255));
                s_red = b.Build("layout_red");
            }
            while (s_quads.Count <= i)
            {
                var go = new GameObject("LF_LayoutTile");
                go.transform.SetParent(s_root.transform, false);
                go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mats.Get(MatKind.Usable);
                s_quads.Add(mr);
            }
            return s_quads[i];
        }

        private static List<PlayerControls> Chefs()
        {
            var all = new List<PlayerControls>();
            FastList<PlayerIDProvider> ids = PlayerIDProvider.s_AllProviders;
            for (int i = 0; ids != null && i < ids.Count; i++)
            {
                PlayerControls pc = ids._items[i] != null ? ids._items[i].GetComponent<PlayerControls>() : null;
                if (pc != null) all.Add(pc);
            }
            return all;
        }

        private static bool ChefOn(List<int[]> tiles)
        {
            foreach (PlayerControls pc in Chefs())
            {
                int c, r;
                Tile(pc.transform.position, out c, out r);
                foreach (int[] t in tiles)
                    if (t[0] == c && t[1] == r) return true;
            }
            return false;
        }

        // The tile in front of a chef, and the turn that faces a station there away from the chef (the generator's way).
        private static void Front(Transform chef, out int c, out int r, out int q)
        {
            Vector3 f = chef.forward;
            q = Mathf.Abs(f.x) > Mathf.Abs(f.z) ? (f.x > 0f ? 1 : 3) : (f.z > 0f ? 0 : 2);
            Tile(chef.position, out c, out r);
            c += Layout.Dc(q);
            r += Layout.Dr(q);
        }

        // Where a carried unit would go: the front tile, pushed further out while a group's footprint would cover the carrier.
        private static void Spot(Transform chef, Unit u, out int c, out int r, out int q)
        {
            Front(chef, out c, out r, out q);
            int cc, cr;
            Tile(chef.position, out cc, out cr);
            for (int step = 0; step < 6 && Covers(Layout.Tiles(u, c, r, q), cc, cr); step++)
            {
                c += Layout.Dc(q);
                r += Layout.Dr(q);
            }
        }

        private static bool Covers(List<int[]> tiles, int c, int r)
        {
            foreach (int[] t in tiles)
                if (t[0] == c && t[1] == r) return true;
            return false;
        }

        private static bool Same(Place a, Place b)
        {
            return a.c == b.c && a.r == b.r && a.q == b.q;
        }

        private static void Tile(Vector3 p, out int c, out int r)
        {
            c = Mathf.RoundToInt(p.x / T) + OC;
            r = OR - Mathf.RoundToInt(p.z / T);
        }

        private static Vector3 Pos(int c, int r, float y)
        {
            return new Vector3((c - OC) * T, y, -(r - OR) * T);
        }

        private static Vector3 Dir(int q)
        {
            return new Vector3(Layout.Dc(q), 0f, -Layout.Dr(q));
        }
    }

    /// <summary>Layout mode, on the chef's own machine: PICK UP with empty hands lifts or puts down a unit (Rearrange.Press).</summary>
    [HarmonyPatch(typeof(ClientPlayerControlsImpl_Default), "Update_Carry")]
    internal static class LayoutCarryPatch
    {
        private static readonly FieldInfo ControlsField = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_controls");

        private static bool Prefix(ClientPlayerControlsImpl_Default __instance)
        {
            try
            {
                World w = Frontier.W;
                if (!Rearrange.On || w == null || !w.layoutMode || ControlsField == null) return true;
                PlayerControls controls = ControlsField.GetValue(__instance) as PlayerControls;
                if (controls == null || controls.m_bRespawning || controls.ControlScheme == null || controls.ControlScheme.m_pickupButton == null) return true;
                // Peek only: claimed below when the press is ours, so the game's own pick-up never sees it.
                ILogicalButton button = controls.ControlScheme.m_pickupButton;
                if (!button.HasUnclaimedPressEvent()) return true;
                PlayerIDProvider id = controls.GetComponent<PlayerIDProvider>();
                if (id == null || !id.IsLocallyControlled()) return true;
                ClientPlayerAttachmentCarrier carrier = controls.GetComponent<ClientPlayerAttachmentCarrier>();
                if (carrier == null || carrier.InspectCarriedItem() != null) return true;
                if (!Rearrange.Press(controls, (int)id.GetID())) return true;
                button.ClaimPressEvent();
                return false;
            }
            catch (Exception e)
            {
                Plugin.Fail("Rearrange.Press", e);
                return true;
            }
        }
    }
}
