using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Portals. A chef who walks into a teleporter's trigger from its front comes out at the exit about 1.4 s later,
    /// with what it holds (no button, no facing). Each think the live portals (some turn or move while a level plays)
    /// become rides from the cells in front of a mouth to the cell the exit leaves the chef in, and Fill takes a ride
    /// like a step. A closed ring in front of every mouth keeps ordinary routes from brushing one.
    /// </summary>
    internal sealed partial class Nav
    {
        internal sealed class Jump
        {
            internal int From, To;
            internal float Cost;          // plain steps, as Field.Time: the walk in and the ride
            internal Collider Trigger;    // walk into it: the game takes over on contact
            internal Teleportal Portal;
            internal Jump Next;           // another ride from the same cell
            internal bool Off;            // banned since it was built
            internal Exit Exit;
            internal int Rest;            // which of the exit's rests it lands at
            internal Cannon Gun;          // a cannon ride (Cannons.cs): Only, when set, is the one whose turn it is (the others ride after it); NotFor never
            internal Field Only, NotFor;
        }

        // An exit that moves (wizard 5-4's shuttles between two rooms over a drop; its bookcase portals turn): the
        // places it rests, and since when, so a chef only goes in when it will still rest there as it comes out.
        internal sealed class Exit
        {
            internal TeleportalPlayerReceiver Rx;
            internal Vector3 At;                  // where its attach point rests, or was last seen moving
            internal int Frame, Here = -1;        // Here: the rest it is at, -1 while it moves
            internal bool Moved;
            internal float Still = -1f, Pause = float.MaxValue;   // since when it rests (-1: since before the first look); its shortest rest seen
            internal float Last;                  // when it was last looked at
            internal readonly List<Vector3> Rests = new List<Vector3>();   // where it leaves a chef at each rest
            internal readonly List<float> Seen = new List<float>();
        }

        private struct Mouth { internal Vector3 C, Front; internal float Arc, R, Lo, Hi; }

        internal readonly List<Jump> Jumps = new List<Jump>();
        /// <summary>Portals, cannons, walkways or moving floors join parts of this kitchen: a way across takes a wait or a ride.</summary>
        internal bool InParts { get { return Jumps.Count > 0 || belts.Count > 0 || decks != null; } }
        /// <summary>No portal that takes chefs (one closed for now counts), cannon, walkway, raft or timed floor here: what is apart stays apart, but for a door a button opens.</summary>
        internal bool Fixed { get { return !InParts && clocks.Count == 0 && !rode && !shut && !HasGuns; } }
        private bool rode, shut;   // a portal had a ride in this level; one may get one later: closed, or its exit moves
        private readonly List<Jump> doors = new List<Jump>();
        private Jump[] jumpAt;
        private readonly List<Mouth> mouths = new List<Mouth>();
        private Teleportal[] portals;
        private int portalsGen = -1;
        private readonly Dictionary<Teleportal, float> portalBan = new Dictionary<Teleportal, float>();
        private readonly Dictionary<TeleportalPlayerReceiver, Exit> exits = new Dictionary<TeleportalPlayerReceiver, Exit>();
        private int[] walkPart, walkQueue;   // walk-connected part of each open cell, rides left out
        private readonly Dictionary<int, Field> lands = new Dictionary<int, Field>();   // a field from each landing cell, rides on
        private readonly List<Field> landPool = new List<Field>();
        private float landsAt;
        private int landsKey;

        // floors no chef starts on that a portal puts chefs on (wizard 3-4's pass deck): the ground under each exit
        private static void Landings(List<float> ys)
        {
            int ground = Bit("Ground") | Bit("SlopedGround");
            RaycastHit hit;
            foreach (TeleportalPlayerReceiver rx in Object.FindObjectsOfType<TeleportalPlayerReceiver>())
                if (rx.m_attachPoint != null && Physics.Raycast(rx.m_attachPoint.position, Vector3.down, out hit, 3f, ground, QueryTriggerInteraction.Ignore))
                    ys.Add(hit.point.y);
            foreach (Cannon g in Object.FindObjectsOfType<Cannon>())   // a cannon's deck (s_Inside_1_2's pass): its target sits in the slab, so look from above it
                if (g.m_target != null && Physics.Raycast(g.m_target.position + Vector3.up, Vector3.down, out hit, 3f, ground, QueryTriggerInteraction.Ignore))
                    ys.Add(hit.point.y);
        }

        /// <summary>Reads the portals again (each think): their rides, the rings in front of their mouths, what they connect.</summary>
        internal void Transport()
        {
            if (portalsGen != Kitchen.StationsGen) { portalsGen = Kitchen.StationsGen; portals = Object.FindObjectsOfType<Teleportal>(); guns = Object.FindObjectsOfType<Cannon>(); }
            for (int i = 0; i < Jumps.Count; i++) jumpAt[Jumps[i].From] = null;
            Jumps.Clear();
            doors.Clear();
            mouths.Clear();
            shut = false;
            if (portals.Length == 0 && guns.Length == 0) return;
            if (jumpAt == null) jumpAt = new Jump[Cost.Length];
            int key = 17;
            foreach (Teleportal t in portals)
            {
                if (t == null || t.m_exitPortal == null || t.GetComponent<TeleportalPlayerSender>() == null) continue;
                TeleportalPlayerReceiver rx = t.m_exitPortal.GetComponent<TeleportalPlayerReceiver>();
                if (rx == null || rx.m_attachPoint == null) continue;
                Exit e = Look(rx);   // every think, shut or banned too: a rest whose start went unseen can't be timed
                Collider trig = t.GetComponent<Collider>();
                shut |= !t.isActiveAndEnabled || trig == null || !trig.enabled || e.Here < 0;
                if (!t.isActiveAndEnabled || trig == null || !trig.enabled) continue;
                Bounds b = trig.bounds;
                Mouth m = new Mouth();
                m.C = b.center;
                m.Front = t.transform.right;   // the game sends only what is on this side of the trigger's centre
                m.Front.y = 0f;
                m.Front.Normalize();
                m.Arc = t.m_teleportArc;
                float touch = Mathf.Max(b.extents.x, b.extents.z) + radius;
                m.R = touch + 0.25f;   // a held plate sticks out, and the game sends its chef too
                m.Lo = b.min.y - height;
                m.Hi = b.max.y - 0.3f;
                mouths.Add(m);
                float until;
                if (portalBan.TryGetValue(t, out until) && until > Time.time) continue;
                bool shuttle = e.Pause < 10f;   // rests a few seconds at a time: rides to every place it rests, timed by Ready
                int c = Index(m.C);
                if (c < 0 || (shuttle && e.Pause < Transit(t))) continue;   // a shuttle that never rests long enough to come out of
                float ride = (1.4f + t.m_receiveDelay + t.m_cooldownTime + (shuttle ? 2f * e.Pause : 0f)) * 6f / Cell;   // send 0.67 s and receive 0.5 s animations, a few frames; a shuttle's wait, about half its round
                int cx = c % W, cz = c / W, r = Mathf.CeilToInt((m.R + 0.9f) / Cell);
                for (int k = 0; k < e.Rests.Count; k++)
                {
                    if (shuttle ? e.Seen[k] < Time.time - 30f : k != e.Here) continue;   // any other exit: where it rests now (none while it turns)
                    int to = NearestOpen(e.Rests[k]);
                    if (to < 0) continue;
                    Jump door = null;   // the portal's cheapest ride there, for estimates across portals
                    for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(H - 1, cz + r); z++)
                        for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(W - 1, cx + r); x++)
                        {
                            int i = z * W + x;
                            if (!Open(i) || High(i) < m.Lo || High(i) > m.Hi) continue;
                            Vector3 v = Pos(i) - m.C;
                            v.y = 0f;
                            float d = v.magnitude;
                            if (d < m.R || d > m.R + 0.9f || Vector3.Angle(m.Front, v) >= m.Arc - 15f || !WalkIn(i, m.C, touch)) continue;
                            Jump j = new Jump();
                            j.From = i; j.To = to; j.Cost = ride + (d - touch) / Cell; j.Trigger = trig; j.Portal = t; j.Exit = e; j.Rest = k;
                            j.Next = jumpAt[i];
                            jumpAt[i] = j;
                            Jumps.Add(j);
                            key = key * 31 + i * 7919 + to;
                            if (door == null || j.Cost < door.Cost) door = j;
                        }
                    if (door != null) doors.Add(door);
                }
            }
            if (guns.Length > 0) key = Cannons(key);
            if (Jumps.Count == 0) return;
            rode = true;
            if (key != landsKey || Time.time > landsAt) { landsKey = key; landsAt = Time.time + 1f; WalkParts(); Lands(); }
        }

        // where the exit leaves a chef: grounded under its point (or dropped there from higher up), half a metre out (scene data)
        private static Vector3 Landing(Transform at)
        {
            Vector3 p = at.position, fwd = at.forward;
            RaycastHit hit;
            if (Physics.Raycast(p, Vector3.down, out hit, 6f, Bit("Ground") | Bit("SlopedGround"), QueryTriggerInteraction.Ignore)) p = hit.point;
            fwd.y = 0f;
            return p + fwd.normalized * 0.5f;
        }

        // from contact to the chef's release at the exit: send 0.67 s, receive 0.5 s, a few frames and the step in
        private static float Transit(Teleportal t) { return 1.3f + t.m_receiveDelay; }

        // watches an exit move and rest (once a frame however often it is asked)
        private Exit Look(TeleportalPlayerReceiver rx)
        {
            Exit e;
            Vector3 p = rx.m_attachPoint.position;
            if (!exits.TryGetValue(rx, out e)) { e = new Exit(); e.Rx = rx; e.At = p; e.Frame = Time.frameCount; e.Last = Time.time; exits[rx] = e; return e; }   // whether it moves shows from the next look
            if (e.Frame == Time.frameCount) return e;
            e.Frame = Time.frameCount;
            bool gap = Time.time - e.Last > 0.5f;   // unwatched a while (no thinks, the portal out of the list): when it stopped or came back is unknown
            e.Last = Time.time;
            float moved = (p - e.At).sqrMagnitude;
            if (e.Here >= 0 ? moved > 0.04f : moved > 1e-4f)   // resting: left its spot (a bob is no move); moving: still going
            {
                if (e.Here >= 0 && e.Still >= 0f && !gap) e.Pause = Mathf.Min(e.Pause, Time.time - e.Still);
                e.Here = -1;
                e.Moved = !gap;
                e.At = p;
                return e;
            }
            if (e.Here < 0)   // it stopped: at which of its rests
            {
                e.Still = e.Moved && !gap ? Time.time : -1f;
                Vector3 land = Landing(rx.m_attachPoint);
                for (int k = 0; k < e.Rests.Count && e.Here < 0; k++) if ((e.Rests[k] - land).sqrMagnitude < 1f) e.Here = k;
                if (e.Here < 0) { e.Rests.Add(land); e.Seen.Add(0f); e.Here = e.Rests.Count - 1; }
            }
            else if (gap) e.Still = -1f;   // it may have gone and come back meanwhile
            e.Seen[e.Here] = Time.time;
            return e;
        }

        /// <summary>The ride's exit rests where the ride lands, and (a shuttle) still will when the chef comes out.</summary>
        internal bool Ready(Jump j)
        {
            if (j.Exit.Rx == null || j.Exit.Rx.m_attachPoint == null) return false;   // gone: the next think drops the ride
            Exit e = Look(j.Exit.Rx);
            if (e.Here != j.Rest) return false;
            if (e.Pause >= 10f) return true;
            // the game sends one chef at a time and none while it receives: one stepping in meanwhile goes later than timed.
            // shortcut: a cooldown (m_cooldownTime, 0 s but on Day 3-4) isn't seen; ServerTeleportal.CanTeleport(chef) if a shuttle's portal has one (it also holds back a chef just landed there till it faces in)
            ServerTeleportal st = j.Portal.GetComponent<ServerTeleportal>();
            if (st != null && (st.IsTeleporting() || st.IsReceiving())) return false;
            return e.Still >= 0f && Time.time - e.Still + Transit(j.Portal) <= e.Pause;
        }

        // from cell i a chef walks straight into the trigger over floor (the ring is closed only to routes)
        private bool WalkIn(int i, Vector3 c, float touch)
        {
            Vector3 a = Pos(i), d = c - a;
            d.y = 0f;
            float len = d.magnitude - touch - Cell * 0.5f;
            d.Normalize();
            for (float s = Cell * 0.5f; s < len; s += Cell * 0.5f)
            {
                int n = Index(a + d * s);
                if (n < 0 || (Flags[n] & Walk) == 0 || (Flags[n] & Deadly) != 0 || !Step(i, n)) return false;
            }
            return true;
        }

        // in front of a mouth, where a chef or what it holds would touch the trigger
        private bool InMouth(Vector3 p)
        {
            for (int k = 0; k < mouths.Count; k++)
            {
                Mouth m = mouths[k];
                if (p.y < m.Lo || p.y > m.Hi) continue;
                Vector3 v = p - m.C;
                v.y = 0f;
                if (v.magnitude < m.R && Vector3.Angle(m.Front, v) < m.Arc) return true;
            }
            return false;
        }

        // Fill takes the rides out of a cell like steps
        private void Ride(Field f, int cur, float k)
        {
            for (Jump j = jumpAt[cur]; j != null; j = j.Next)
            {
                if (j.Off || Cost[j.To] < 0f || j.NotFor == f) continue;
                float cost = j.Only != null && j.Only != f ? 2f * j.Cost : j.Cost;   // another bot climbs in: its ride first, as with one that sits in it (Cannons)
                float nd = k + cost + f.Extra[j.To];
                if (nd < f.Dist[j.To]) { f.Dist[j.To] = nd; f.Time[j.To] = f.Time[cur] + cost; f.Wait[j.To] = f.Wait[cur]; f.Parent[j.To] = cur; f.Push(j.To, nd); }
            }
        }

        internal Jump JumpOf(int from, int to)
        {
            if (jumpAt == null || from < 0) return null;
            for (Jump j = jumpAt[from]; j != null; j = j.Next) if (j.To == to && !j.Off) return j;
            return null;
        }

        /// <summary>The same ride in this think, or null when it is gone. Where it lands may change: floors pass by there.</summary>
        internal Jump JumpOf(Jump was)
        {
            for (Jump j = jumpAt != null ? jumpAt[was.From] : null; j != null; j = j.Next) if (j.Gun == was.Gun && j.Portal == was.Portal && j.Rest == was.Rest && !j.Off) return j;
            return null;
        }

        /// <summary>The first cell of the path from <paramref name="at"/> on that a ride lands on, or the path's length.</summary>
        internal int RideAt(Field f, List<int> path, int at)
        {
            if (jumpAt == null) return path.Count;
            for (int i = at; i < path.Count; i++)
            {
                int a = i == 0 ? f.Start : path[i - 1], b = path[i];
                if (a >= 0) for (Jump j = jumpAt[a]; j != null; j = j.Next) if (j.To == b && (j.Gun != null || j.Portal != null)) return i;   // a carrying floor's links skip cells too, and a drop off a cannon deck is walked: only a portal or cannon is a ride
            }
            return path.Count;
        }

        /// <summary>A portal that didn't take a chef: no routes through it a while.</summary>
        internal void BanPortal(Teleportal t, float seconds)
        {
            portalBan[t] = Time.time + seconds;
            foreach (Jump j in Jumps) if (j.Portal == t) j.Off = true;
        }

        private void WalkParts()
        {
            int n = Cost.Length, r = 0;
            if (walkPart == null) { walkPart = new int[n]; walkQueue = new int[n]; }
            for (int i = 0; i < n; i++) walkPart[i] = -1;
            for (int s = 0; s < n; s++)
            {
                if (walkPart[s] >= 0 || Cost[s] < 0f) continue;
                int head = 0, tail = 0;
                walkQueue[tail++] = s;
                walkPart[s] = r;
                while (head < tail)
                {
                    int cur = walkQueue[head++], x0 = cur % W, z0 = cur / W;
                    for (int d = 0; d < 8; d++)   // Fill's steps
                    {
                        int nx = x0 + DX[d], nz = z0 + DZ[d];
                        if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                        int nb = nz * W + nx;
                        if (walkPart[nb] >= 0 || Cost[nb] < 0f || !Step(cur, nb)) continue;
                        if (d >= 4 && (Cost[z0 * W + nx] < 0f || Cost[nz * W + x0] < 0f) && !Fits(cur, nb, z0 * W + nx, nz * W + x0)) continue;
                        walkPart[nb] = r;
                        walkQueue[tail++] = nb;
                    }
                }
                r++;
            }
        }

        private void Lands()
        {
            landPool.AddRange(lands.Values);
            lands.Clear();
            foreach (Jump j in doors)   // only Across reads these, and only through doors
            {
                if (lands.ContainsKey(j.To)) continue;
                Field f;
                if (landPool.Count > 0) { f = landPool[landPool.Count - 1]; landPool.RemoveAt(landPool.Count - 1); }
                else f = NewField();
                Fill(f, Pos(j.To));
                lands[j.To] = f;
            }
        }

        /// <summary>Walking metres (at run speed, rides included) from a to b when only portals lead there: -1 when no ride
        /// is needed or the kitchen has none open, float.MaxValue when nothing leads there now.</summary>
        internal float Across(Vector3 a, Vector3 b)
        {
            if (Jumps.Count == 0 || walkPart == null) return -1f;
            int ia = Foothold(a), ib = Foothold(b);
            if (ia < 0 || ib < 0 || walkPart[ia] == walkPart[ib]) return -1f;
            float best = float.MaxValue;
            foreach (Jump j in doors)
            {
                Field f;
                if (j.Off || walkPart[j.From] != walkPart[ia] || !lands.TryGetValue(j.To, out f) || f.Time[ib] == float.MaxValue) continue;
                Vector3 m = Pos(j.From);
                // shortcut: the walk to the mouth is a straight line, and regions and landing fields are up to 1 s old; a field from each mouth if job choice across portals looks wrong
                float metres = new Vector2(m.x - a.x, m.z - a.z).magnitude * 1.3f + (j.Cost + f.Time[ib]) * Cell;
                if (metres < best) best = metres;
            }
            return best;
        }

        // the open cell a chef reaches a point from: under it, or beside the counter it sits on (up to 1.5 m higher)
        private int Foothold(Vector3 p)
        {
            int c = Index(p);
            if (c < 0) return -1;
            int cx = c % W, cz = c / W;
            for (int r = 0; r <= 4; r++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(H - 1, cz + r); z++)
                    for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(W - 1, cx + r); x++)
                    {
                        int i = z * W + x;
                        if (!Open(i) || High(i) > p.y + 0.65f || High(i) < p.y - 1.5f) continue;
                        Vector3 q = Pos(i);
                        float d = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                        if (d < bestD) { bestD = d; best = i; }
                    }
                if (best >= 0) return best;
            }
            return -1;
        }
    }

    internal sealed partial class Bot
    {
        private Nav.Jump hop;        // the ride being taken: Walk steers into its trigger
        private float hopSince;
        private bool transit;        // the game moves the chef (a portal)
        private Vector3 transitFrom;

        // at a ride's mouth on the route: from now on walk into the trigger (the game takes over on contact)
        private bool Board(Vector3 pos, int lim)
        {
            if (lim >= path.Count) return false;
            Vector3 at = Nav.Pos(lim == 0 ? Field.Start : path[lim - 1]);
            if (lim > pathAt + 1 && Flat(at, pos) > 0.5f) return false;
            if (Flat(at, pos) > 0.9f) { Pad.Steer(Ease(at - pos)); return true; }   // pushed off the route: back to the mouth first
            hop = Nav.JumpOf(lim == 0 ? Field.Start : path[lim - 1], path[lim]);
            if (hop == null) { fresh = true; Pad.Steer(Vector3.zero); return true; }   // the ride went away since the route was made
            hopSince = Time.time;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": vào " + (hop.Gun != null ? "pháo " + hop.Gun.name : "cổng " + hop.Portal.name) + " ở " + pos.ToString("F1"));
            Hop(pos);
            return true;
        }

        private void Hop(Vector3 pos)
        {
            if (hop.Gun != null) { Load(pos); return; }
            // the ride went away (a ban, the exit left, the portal switched off: a dead trigger's bounds sit at the world's origin): route again
            if (hop.Trigger == null || hop.Portal == null || !hop.Trigger.enabled || !hop.Portal.isActiveAndEnabled || Nav.JumpOf(hop) == null)
            {
                hop = null;
                fresh = true;
                Pad.Steer(Vector3.zero);
                return;
            }
            Vector3 to = hop.Trigger.bounds.center - pos, front = hop.Portal.transform.right;
            to.y = 0f;
            front.y = 0f;
            bool facing = Vector3.Angle(front, -to) < hop.Portal.m_teleportArc;   // turned away (wizard 5-4): the game won't send
            // it takes one chef at a time, and one whose exit turns often only one each turn: the more urgent job first
            bool after = Job != null && Team.Bots.Exists(b => b != this && !b.transit && b.hop != null && b.hop.Portal == hop.Portal && b.hop.Rest == hop.Rest && b.Job != null && b.Job.Prio > Job.Prio
                && b.Ready && !OnLine(pos, b.Chef.transform.position, hop.Trigger.bounds.center, 0.5f));   // but not one that fell, nor one this bot stands in the way of
            if (facing && (after || !Nav.Ready(hop)))   // the exit is elsewhere or about to move on, or the portal is busy: wait at the mouth
            {
                hopSince = Time.time;
                int here = Nav.Index(pos);
                // out of the ring (where an arrival lands): in it a push sends the chef untimed, and it stands in the others' way in
                Pad.Steer(here >= 0 && (Nav.Flags[here] & Nav.Portal) != 0 ? Ease(Nav.Pos(hop.From) - pos) : Vector3.zero);
                return;
            }
            if (!facing || Time.time - hopSince > 3f)   // busy that long (one chef at a time), or blocked: route without it a while
            {
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": cổng không nhận ở " + pos.ToString("F1"));
                if (hop.Portal != null) Nav.BanPortal(hop.Portal, facing ? 5f : 1f);
                hop = null;
                bestLeft = float.MaxValue;
                stuckFor = 0f;
                Sense();
                return;
            }
            Pad.Steer(to.normalized);
        }

        // the game gave the chef back after moving it: route from here, and the jump in distance is no progress to judge
        private void Arrived()
        {
            transit = false;
            hop = null;
            bestLeft = float.MaxValue;
            stuckFor = 0f;
            Sense();
            if (Brain.Trace && Flat(transitFrom, Chef.transform.position) > 2f) Plugin.Log.LogInfo("máy " + (Index + 1) + ": qua tới " + Chef.transform.position.ToString("F1"));
        }
    }
}
