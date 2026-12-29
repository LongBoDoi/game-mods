using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Lily pads (DLC13 lotus pads, TriggerZone): a pad sinks about 2 s after a chef touches it, even one who only
    /// walks over it, drops whoever is on it then, and comes up again. Bots never wait on one (but where no firm floor is near: there they go from pad to pad), go over a row of them when
    /// none will be down as they come to it and nobody comes the other way, and get off one that sinks under them or leads nowhere now.
    /// </summary>
    internal static class Lilies
    {
        private sealed class Lily { internal Animator Pad; internal Bounds Zone; internal float Rim, Since = -99f; }   // how far it reaches past its zone, when it was touched

        // shortcut: the only kind of pad there is (tutu_11, tutu_13, rw_7): touched, it holds 1.75 s and is up again after 5.3. Another kind reads
        // as always up till its states are added here
        private const float Holds = 1.6f, Back = 5.4f;

        // seconds from the touch to where a state of its animator begins: touched, going under, under water, coming up; not touched: below 0
        private static float Begins(int state)
        {
            return state == -1215642860 ? 0f : state == -928984409 ? 1.75f : state == 1756372993 ? 2.25f : state == -347453644 ? 4.75f : -1f;
        }

        private static readonly FieldInfo PadF = AccessTools.Field(typeof(TriggerTimerOnAnimator), "m_targetAnimator");

        private static Nav s_nav;
        private static readonly Dictionary<int, List<Lily>> s_at = new Dictionary<int, List<Lily>>();   // its own pad first
        private static readonly List<Lily> s_all = new List<Lily>();
        private static int s_frame = -1;

        // the pads' cells, once per walking grid
        private static void Build()
        {
            Nav nav = Brain.Nav;
            if (nav == s_nav) return;
            s_nav = nav;
            s_at.Clear();
            if (nav == null) { s_all.Clear(); return; }
            s_all.RemoveAll(l => l.Pad == null || !l.Pad.gameObject.activeInHierarchy);
            foreach (TriggerZone z in Object.FindObjectsOfType<TriggerZone>())
            {
                // a plain pressure plate has no timer on its animator: only pads that sink
                TriggerTimerOnAnimator timer = z.GetComponent<TriggerTimerOnAnimator>();
                Animator pad = timer != null ? (Animator)PadF.GetValue(timer) : null;
                Collider c = z.GetComponent<Collider>();
                if (pad == null || c == null || !c.enabled) continue;
                int was = s_all.FindIndex(l => l.Pad == pad);
                if (was >= 0 && Begins(pad.GetCurrentAnimatorStateInfo(0).shortNameHash) >= 0f) continue;   // a new grid while it is under: it comes up where it was
                if (was >= 0) s_all.RemoveAt(was);
                // its floor reaches 0.15 m past its zone on a small pad, 0.45 on a large one. By its size: under water the collider is off and its bounds are empty
                BoxCollider floor = System.Array.Find(pad.GetComponentsInChildren<BoxCollider>(true), b => !b.isTrigger);
                s_all.Add(new Lily { Pad = pad, Zone = c.bounds, Rim = floor != null ? 0.5f * floor.size.x * floor.transform.lossyScale.x - c.bounds.extents.x : 0.15f * z.transform.lossyScale.x });
            }
            foreach (Lily l in s_all)
                foreach (int i in Cells(l, l.Rim)) if (!s_at.ContainsKey(i)) s_at[i] = new List<Lily> { l };
            List<Lily> here;
            foreach (Lily l in s_all)   // beside the seam of two pads half a chef is over the other one, and one push takes him there: such a cell needs both
                foreach (int i in Cells(l, 0.5f))
                    if (s_at.TryGetValue(i, out here)) { if (!here.Contains(l)) here.Add(l); }
                    else if (!nav.Open(i) || nav.Cracks.Contains(i)) s_at[i] = new List<Lily> { l };   // a strip of water a chef steps over goes with its pad, also one a raft closes later
            if (Brain.Trace && s_all.Count > 0) Plugin.Log.LogInfo("lá sen: " + s_all.Count + " lá, " + s_at.Count + " ô");
        }

        // the cells no further than this from a pad, open or not: a chef in the middle of a row is on a pad wherever it is; at the floor the pad lies on, not the zone's middle
        private static IEnumerable<int> Cells(Lily l, float off)
        {
            Bounds b = l.Zone;
            b.Expand(new Vector3(2f * off, 0f, 2f * off));
            for (float x = b.min.x; x <= b.max.x; x += 0.2f)
                for (float y = b.min.z; y <= b.max.z; y += 0.2f)
                {
                    int i = s_nav.Index(new Vector3(x, b.min.y, y));
                    if (i < 0) continue;
                    Vector3 p = s_nav.Pos(i);
                    if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) yield return i;
                }
        }

        private static void Look()
        {
            if (s_frame == Time.frameCount) return;
            s_frame = Time.frameCount;
            Build();
            if (s_all.Count == 0) return;
            // the pad's animator, not ServerTriggerZone.IsOccupied: that stayed true with no chef on the pad (tutu_11: bots waited all round)
            foreach (Lily l in s_all)
            {
                if (l.Pad == null) continue;
                AnimatorStateInfo a = l.Pad.GetCurrentAnimatorStateInfo(0);
                float begins = Begins(a.shortNameHash);
                l.Since = begins < 0f ? -99f : Time.time - begins - a.normalizedTime * a.length;   // read every time: the pause menu stops the pads, not Time.time
            }
        }

        /// <summary>A pad's own animation: a chef's step sets it off, no clock.</summary>
        internal static bool Moves(Animator a)
        {
            Build();
            return s_all.Exists(l => l.Pad == a);
        }

        internal static bool On(int cell)
        {
            Build();
            return cell >= 0 && s_at.ContainsKey(cell);
        }

        /// <summary>The pad a cell is on, or null.</summary>
        internal static object Of(int cell)
        {
            Build();
            List<Lily> here;
            return cell >= 0 && s_at.TryGetValue(cell, out here) ? here[0] : null;
        }

        /// <summary>The pad a cell is on will be under water <paramref name="secs"/> from now.</summary>
        internal static bool Down(int cell, float secs)
        {
            return Wait(cell, secs) > 0f;
        }

        /// <summary>A pad that bears a chef who comes to it <paramref name="secs"/> from now, and long enough to go on from there.</summary>
        internal static bool Bears(int cell, float secs)
        {
            return On(cell) && !Down(cell, secs) && !Down(cell, secs + 1.2f);
        }

        internal static bool Any { get { Build(); return s_at.Count > 0; } }

        /// <summary>Seconds a chef who comes to a cell <paramref name="secs"/> from now waits till the pad there is back up.</summary>
        internal static float Wait(int cell, float secs)
        {
            Look();
            List<Lily> here;
            float wait = 0f;
            if (cell < 0 || !s_at.TryGetValue(cell, out here)) return 0f;
            foreach (Lily l in here)
            {
                float t = Time.time + secs - l.Since;
                if (t > Holds && t < Back) wait = Mathf.Max(wait, Back - t);
            }
            return wait;
        }

        /// <summary>Walking costs: firm floor before any pad. The wait for one that is down is in the field itself (Nav.Fill).</summary>
        internal static void Stamp(Nav.Field f)
        {
            Build();
            foreach (int c in s_at.Keys)
            {
                if (c >= f.Extra.Length) continue;
                if (f.Extra[c] == 0f) f.Stamped.Add(c);
                f.Extra[c] += 3f;
            }
        }
    }

    internal sealed partial class Bot
    {
        private object onPad;
        private float onPadSince;
        private float iceAcc;
        private bool iceSeen;
        private float padWait = -1f;
        private int padFrame;   // the last frame it waited in
        private Bot padFront;   // the bot it waits behind there
        private readonly List<object> row = new List<object>();   // the pads ahead up to the next firm floor, as far as PadsShut looked
        private PlayerControls comer;   // who comes the other way over the pads ahead

        /// <summary>The route goes on over lily pads that can't be crossed now: wait on firm floor till they can, out of the way of a chef who comes off them, but never for long.</summary>
        private bool PadAhead(int next, int at, Vector3 dir)
        {
            if (Lilies.On(at))   // no firm floor near (OffPad): better wait on this pad, till it sinks too, than walk on into the water
            {
                padWait = -1f;
                return goalsFor != this && PadsShut(Speed) && comer == null;
            }
            // a bot that waits there already: stop well behind it, or what this one carries pushes it into the water
            Vector3 pos = Chef.transform.position;
            Bot front = Team.Bots.Find(b => b != this && b.PadWaits && b.Chef != null && Flat(b.Chef.transform.position, pos) < 2.3f && Vector3.Dot(b.Chef.transform.position - pos, dir) > 0f);
            // the next step too: it may cut a corner of the route. Behind another bot only once the pads are up now: that one starts first.
            // And who waits for these pads with a more urgent job goes first, or they are under again for that one
            if (!(front != null || Lilies.On(next))
                || !(PadsShut(Speed) || (front != null && PadsShut(1000f)) || Lilies.Down(next, 0.1f) || Team.Bots.Exists(b => b.PadWaits && b.padFront != this && First(b) && b.row.Exists(row.Contains)))) { padWait = -1f; return false; }
            if (!PadWaits) padWait = Time.time;
            padFrame = Time.frameCount;
            padFront = front;
            if (comer != null) Aside(comer);
            return Time.time - padWait < 6f || Lilies.Down(next, 0f);   // a pad that never seems free (a chef parked on it) doesn't hold the job for ever; but not into the water
        }

        private bool PadWaits { get { return padWait >= 0f && Time.frameCount - padFrame < 2; } }

        // how urgent its way over the pads is: as urgent as that of a bot behind it, or others keep the pads busy for both
        private float PadPrio()
        {
            float most = Job != null ? Job.Prio : 0f;
            foreach (Bot b in Team.Bots) if (b.PadWaits && b.padFront == this && b.Job != null) most = Mathf.Max(most, b.Job.Prio);
            return most;
        }

        // of two bots where only one can pass, the other one goes first: its job is the more urgent one
        private bool First(Bot o)
        {
            float own = PadPrio(), its = o.PadPrio();
            return its > own || (its == own && o.Index < Index);
        }

        // a straight run to there, off the route's own cells, crosses a pad that is down by then, or the corner of a lift that goes under
        private bool Sinks(Vector3 a, Vector3 b, float speed)
        {
            float len = Flat(a, b);
            for (float d = 0f; d < len; d += 0.2f)
            {
                Vector3 p = Vector3.Lerp(a, b, d / len);
                if (Lilies.Down(Nav.Index(p), d / speed) || Nav.Dives(p, d / speed)) return true;
            }
            return false;
        }

        // up to the next firm floor a pad is down as the chef comes to it at this speed, or another chef comes the other way, on the pads or
        // just before them: a row has no room to pass. Of two bots the one with the more urgent job goes first, but one on the pads before one that is not
        private bool PadsShut(float speed)
        {
            Vector3 here = Chef.transform.position, from = here;
            comer = null;
            row.Clear();
            float way = 0f, past = 0f;
            bool firm = !Lilies.On(Nav.Index(here)), pads = !firm;   // on its last pad it doesn't look as far as the next row
            float slack = firm ? 0f : 0.1f;   // once on its way, it doesn't turn back for a hair
            for (int i = pathAt; i < path.Count; i++)
            {
                Vector3 p = Nav.Pos(path[i]), last = from;
                float step = Flat(from, p);
                way += step;
                from = p;
                bool on = Lilies.On(path[i]);
                if (on) { pads = true; row.Add(Lilies.Of(path[i])); }
                else if (!pads) continue;
                else if ((past += step) > 1.2f) return false;
                if (Lilies.Down(path[i], way / speed - slack) && Lilies.Down(path[i], way / speed + slack)) return true;
                if (i == pathAt) continue;   // often just behind it: who runs along with it would seem to come
                foreach (PlayerControls h in Kitchen.Humans) if (Comes(h, p, last)) { comer = h; return true; }
                foreach (Bot o in Team.Bots)
                {
                    if (o == this || o.Chef == null || !Comes(o.Chef, p, last)) continue;
                    bool over = Lilies.On(Nav.Index(o.Chef.transform.position));   // not by the cell: one that waits at the edge is near the last pad too
                    if ((over && firm) || ((over || firm) && First(o))) { comer = o.Chef; return true; }
                }
            }
            return false;
        }

        // nearer to the bot, and against the way the route goes there, not just across it: who runs along with the bot is no comer, nor who runs straight on where the route bends
        private bool Comes(PlayerControls c, Vector3 at, Vector3 last)
        {
            Vector3 way = c.Motion.GetVelocityXZ();
            return Flat(c.transform.position, at) < 0.9f && Vector3.Angle(way, at - last) > 120f && Vector3.Dot(way, Chef.transform.position - c.transform.position) > 0f;
        }

        /// <summary>On a lily pad that is about to sink, and not just running over it, or with the way on over the next ones shut: step off to the nearest firm floor, or with none near on to another pad before this one sinks.</summary>
        private bool OffPad()
        {
            Vector3 pos = Chef.transform.position;
            int at = Nav.Index(pos);
            object pad = Lilies.Of(at);
            if (pad == null) { onPad = null; onPadSince = 0f; return false; }
            bool leaving = onPadSince < 0f;   // on its way off: all the way to firm floor
            if (pad != onPad) { onPad = pad; if (!leaving) onPadSince = Time.time; }
            bool soon = Lilies.Down(at, 0.5f), sinks = soon && (Job == null || phase != Phase.Walk || Time.time - onPadSince > 0.5f);
            bool hops = goalsFor == this && goals.Count == 1 && pad != Lilies.Of(goals[0]) && Lilies.Bears(goals[0], 0f);   // on its way to another pad: all the way, also over a third one
            if (Field == null || (!leaving && !hops && !sinks && (Job == null || phase != Phase.Walk || fresh || !PadsShut(Speed)))) return false;
            int best = -1;
            float bestD = float.MaxValue;
            s_cells.Clear();
            Nav.Near(pos, 0f, 4f, s_cells);
            foreach (int c in s_cells)
            {
                bool on = Lilies.On(c);
                if (on && !((soon || hops) && Lilies.Of(c) != pad && Field.Wait[c] == 0f && Lilies.Bears(c, Secs(c)))) continue;
                float d = Field.Dist[c] + (on ? 1000f : 0f);
                if (d < bestD && Free(c)) { bestD = d; best = c; }   // where a chef stands it would stop short, on the pad
            }
            if (best < 0) return false;
            bool firm = !Lilies.On(best);
            if (Brain.Trace && !leaving && !hops) Plugin.Log.LogInfo("máy " + (Index + 1) + (firm ? ": rời lá sen ở " : ": sang lá sen khác từ ") + pos.ToString("F1"));
            if (firm) onPadSince = -99f;
            ReleaseUse();
            goals.Clear();
            goals.Add(best);
            goalsFor = this;
            Walk();
            return true;
        }

        // Ice (PlayerPhysicsSurface): each 1/60 s step the game closes only a small share of the gap between the chef's
        // speed and the stick's (ClientPlayerControlsImpl_Default.ProgressVelocityWrtFriction), so a full stick to the end
        // of a route slides past it, and off the floor's edge.
        private bool Icy(out float top, out float lag)
        {
            top = lag = 0f;
            PlayerPhysicsSurface s = Chef.PhysicsSurface;
            if (s == null || s.Properties == null || s.Properties.Slippiness < 0.5f) return false;
            float k = 1f - s.Properties.Slippiness * (1f - 1f / 60f);
            lag = (1f / 60f) / Mathf.Max(0.01f, k);
            top = Mathf.Max(1f, s.Properties.SpeedMultiplier) * Speed;
            if (!iceSeen && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": trên băng (trơn " + s.Properties.Slippiness.ToString("F2") + ", nhanh x" + s.Properties.SpeedMultiplier.ToString("F1") + ")");
            iceSeen = true;
            return true;
        }

        /// <summary>Stand still: on ice that takes a stick against the slide; in the wind or on a walkway a step back once carried off the spot
        /// (any push of the stick is a full run: leaning against a light gust ran chefs off the edge).</summary>
        private void Halt()
        {
            Vector3 pos = Chef.transform.position, off = stoodAt - pos;
            off.y = 0f;
            float d = off.magnitude;
            if (Time.time > stoodTill || d > 1f) { stoodAt = pos; d = 0f; }
            stoodTill = Time.time + 0.3f;
            if (d < 0.2f || Nav.DriftAt(pos) == Vector3.zero) off = Vector3.zero;
            if (!Glide(off, off.magnitude)) Pad.Steer(off);
        }

        private Vector3 stoodAt;
        private float stoodTill;

        /// <summary>On ice: a speed the chef can still stop from in <paramref name="room"/> metres, held by pulsing the stick
        /// (any push is a full run: GetControlAxis normalises it). False off ice: the caller steers as usual.</summary>
        private bool Glide(Vector3 dir, float room)
        {
            float top, lag;
            if (!Icy(out top, out lag)) return false;
            Vector3 v = Chef.Motion.GetVelocityXZ();
            float brake = 0.4f * top / lag;   // a share of what a full reverse stick gives
            float cap = Mathf.Min(top, Mathf.Sqrt(2f * brake * Mathf.Max(0f, room - 0.2f)));
            dir.y = 0f;
            Vector3 want = dir.sqrMagnitude > 1e-6f ? dir.normalized * cap : Vector3.zero;
            Vector3 aim = want + 2f * (want - v);
            iceAcc += Mathf.Clamp01(aim.magnitude / top);
            if (iceAcc >= 1f) { iceAcc -= 1f; Pad.Steer(aim); }
            else Pad.Steer(Vector3.zero);
            return true;
        }
    }
}
