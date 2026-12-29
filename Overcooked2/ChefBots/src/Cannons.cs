using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Cannons (Carnival of Chaos). A chef climbs into one with Pickup (it keeps what it holds) or, empty-handed, Use,
    /// and sits there with its controls off until another chef presses the cannon's button, which lights up once the
    /// cannon is ready; it then flies about a second to the cannon's target. Dash climbs back out. So a ride needs a
    /// second bot: each think a cannon another bot can fire is a ride from the cells beside it to where it lands, for one
    /// rider at a time (the next waits beside it for its turn), and a bot sitting in one is a Fire job for the others. A deck only a cannon reaches is left by
    /// walking off its edge (s_Inside_1_2's pass deck), so the drops from it are rides too.
    /// </summary>
    internal sealed partial class Nav
    {
        private Cannon[] guns;
        private readonly Dictionary<Cannon, List<int>> gunSides = new Dictionary<Cannon, List<int>>();   // where a chef climbs in from
        private readonly Dictionary<Cannon, float> gunBan = new Dictionary<Cannon, float>();
        private readonly Dictionary<int, float> sideBan = new Dictionary<int, float>();   // a cell a chef couldn't climb in from (the scan picked something else)
        private readonly List<int> dropped = new List<int>();
        private readonly HashSet<Cannon> told = new HashSet<Cannon>();   // trace: each cannon's setup once
        private int sidesGen = -1;

        internal bool HasGuns { get { return guns != null && guns.Length > 0; } }

        // each think (Transport): a ride through each cannon another bot can fire now, and the drops off where it lands
        private int Cannons(int key)
        {
            if (sidesGen != Kitchen.StationsGen) { sidesGen = Kitchen.StationsGen; gunSides.Clear(); }
            dropped.Clear();
            foreach (Cannon g in guns)
            {
                if (g == null || !g.isActiveAndEnabled || g.m_target == null || g.m_attachPoint == null || g.m_button == null) continue;
                Vector3 aim = g.m_target.position, fly = aim - g.transform.position;   // read live: a terminal turns some
                fly.y = 0f;
                Vector3 land = aim + fly.normalized * 0.4f;   // the landing slides the chef on a little
                int to = NearestOpen(land), firm = LayerOf(to) >= 0 ? Around(WorldIndex(land), land, c => LayerOf(c) < 0) : -1;   // NearestOpen looks round only on the floor that lies there
                // not a floor that passes by there. Of a stream of floes another one lies there by the time he lands, and he runs straight on over it: to the shore beside it
                if (firm >= 0 && (Floe(to) || (Pos(firm) - land).magnitude < 2f * Cell)) to = firm;
                if (to < 0) continue;
                key = Drops(to, key);
                float until;
                Station button = Kitchen.StationOf(g.m_button);
                PlayerControls inside = Loaded(g);
                // a player in it: no bot fires for one, so its turn has no known end
                if (button == null || button.Shut || (inside != null && !Team.IsBot(inside.gameObject)) || (gunBan.TryGetValue(g, out until) && until > Time.time)) continue;
                Bot rider = null, gunner = null;
                foreach (Bot b in Team.Bots) if (b.Boarding == g && (rider == null || b.BoardsBefore(rider))) rider = b;
                int gunners = 0;
                float walk = float.MaxValue;
                foreach (Bot b in Team.Bots)
                {
                    if (b == rider || b.Chef == null || !b.Chef.enabled || b.Chef.m_bRespawning || b.Gun != null || b.Field == null) continue;
                    // a bot climbing into another cannon first rides itself (two riders counting on each other sat till the timeout, tutu_8);
                    // one that must ride to the button needs a gunner of its own
                    if ((b.Boarding != null && b.Boarding != g && (rider == null || !rider.BoardsBefore(b))) || !OnFoot(b.Chef.transform.position, button)) continue;
                    float s = b.Reach(button);
                    if (s == float.MaxValue) continue;
                    gunners++;
                    gunner = b;
                    walk = Mathf.Min(walk, s);
                }
                if (gunners == 0) continue;   // nobody to press the button: no ride (never with one bot)
                List<int> sides;
                if (!gunSides.TryGetValue(g, out sides))
                {
                    sides = new List<int>();
                    Beside(Brain.Footprint(g.gameObject), 0.9f, sides);
                    gunSides[g] = sides;
                    if (Brain.Trace && told.Add(g)) Plugin.Log.LogInfo("pháo " + g.name + " ở " + g.transform.position.ToString("F1") + " bắn tới " + Pos(to).ToString("F1") + ", nút " + button + ", " + sides.Count + " chỗ vào");
                }
                float cost = (0.5f + Mathf.Max(1.5f, walk) + 0.8f + 0.5f) * 6f / Cell + Brain.Flat(land, Pos(to)) / Cell;   // climb in, wait for the gunner and the light, fly, land, and on to the shore
                if (inside != null) cost *= 2f;   // a bot sits in it: its ride first (the next rider waits beside it, Load)
                else if (Flying(g)) cost += 1.3f * 6f / Cell;   // the flight under way lands first
                foreach (int i in sides)
                {
                    if (!Open(i) || (sideBan.TryGetValue(i, out until) && until > Time.time)) continue;
                    Jump j = new Jump();
                    j.From = i; j.To = to; j.Cost = cost; j.Gun = g;
                    j.Only = rider != null ? rider.Field : null;
                    j.NotFor = gunners == 1 ? gunner.Field : null;
                    j.Next = jumpAt[i];
                    jumpAt[i] = j;
                    Jumps.Add(j);
                    key = key * 31 + i * 7919 + to;
                    if (walkPart == null || !doors.Exists(d => d.Gun == g && walkPart[d.From] == walkPart[i])) doors.Add(j);   // for Across: one in each region beside it, for behind it may lie a strip no chef gets to
                }
            }
            return key;
        }

        // a deck that no walk reaches from the ground floor is left by walking off its edge: a drop from each of its cells
        // beside a ledge to open floor below with room to land (a floor stairs lead up to keeps its stairs)
        private int Drops(int deck, int key)
        {
            if (walkPart == null || LevelOf(floorY[deck]) == 0) return key;   // regions come with the first ride's think
            int r = walkPart[deck];
            if (dropped.Contains(r)) return key;
            dropped.Add(r);
            for (int i = 0; i < Cost.Length; i++) if (walkPart[i] == r && LevelOf(floorY[i]) == 0) return key;
            bool door = false;
            for (int i = 0; i < Cost.Length; i++)
            {
                if (walkPart[i] != r || Cost[i] < 0f) continue;
                int x = i % W, z = i / W;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], nz = z + DZ[d], fx = nx + DX[d], fz = nz + DZ[d];
                    if (fx < 0 || fz < 0 || fx >= W || fz >= H) continue;
                    int n = nz * W + nx, f = fz * W + fx;
                    if (!Open(n) || !Open(f) || !Drop(i, n) || !Step(n, f)) continue;
                    Jump j = new Jump();
                    j.From = i; j.To = n;
                    j.Cost = 1f + (0.3f + Mathf.Sqrt(2f * (floorY[i] - floorY[n]) / 9.81f)) * 6f / Cell;   // the step off, the fall, the landing
                    j.Next = jumpAt[i];
                    jumpAt[i] = j;
                    Jumps.Add(j);
                    // shortcut: one ledge per deck stands for all in Across (each door costs a full fill per change), so its walk
                    // estimate may run to a farther ledge; a door per side if job choice off decks looks wrong
                    if (!door) { doors.Add(j); door = true; }
                    key = key * 31 + i * 7919 + n;
                }
            }
            return key;
        }

        /// <summary>The cannon a chef sits in (the game parents it to the cannon's attach point), or null.</summary>
        internal static Cannon Holding(PlayerControls chef)
        {
            Transform p = chef.transform.parent;
            Cannon g = p != null ? p.GetComponentInParent<Cannon>() : null;
            return g != null && g.m_attachPoint == p ? g : null;
        }

        internal static PlayerControls Loaded(Cannon g) { return g.m_attachPoint != null ? g.m_attachPoint.GetComponentInChildren<PlayerControls>() : null; }

        internal static bool Flying(Cannon g)
        {
            ServerCannon s = g.GetComponent<ServerCannon>();
            return s != null && s.IsFlying();
        }

        /// <summary>The game's own check: the cannon takes this empty-handed chef now (holding something: Kitchen.WouldPlace).</summary>
        internal static bool Takes(Cannon g, PlayerControls chef)
        {
            ServerInteractable i = g.GetComponent<ServerInteractable>();
            return i != null && i.CanInteract(chef.gameObject);
        }

        /// <summary>A chef fired now comes down on floor: where floors pass by under the target (a stream of islands), one lies there by then.</summary>
        internal bool Lands(Cannon g)
        {
            Vector3 at = g.m_target.position, fly = at - g.transform.position;
            fly.y = 0f;
            at += fly.normalized * 0.4f;
            int c = WorldIndex(at);
            if (decks == null || (c >= 0 && Open(c))) return true;
            bool known = false;
            foreach (Deck d in decks)
            {
                if (d.Reel == null || Blind(d)) continue;
                known = true;
                Placed(d, Mathf.RoundToInt((Time.time + 0.95f) / Reel.Step));   // the flight's time
                c = CellOn(decks.IndexOf(d), at);
                bool on = c >= 0 && Within(c);
                Placed(d);
                if (on) return true;
            }
            return !known;
        }

        /// <summary>The cannon's button is lit: a press now fires it.</summary>
        internal static bool Armed(Cannon g, PlayerControls chef)
        {
            ServerInteractable i = g.m_button != null ? g.m_button.GetComponent<ServerInteractable>() : null;
            return i != null && i.CanInteract(chef.gameObject);
        }

        // the cannon a button fires, the one a chef waits in first (a community level's cannons can share a button)
        internal Cannon GunOf(Station button)
        {
            Cannon any = null;
            if (guns == null) return null;
            foreach (Cannon g in guns)
            {
                if (g == null || g.m_button == null || Kitchen.StationOf(g.m_button) != button) continue;
                if (Loaded(g) != null && !Flying(g)) return g;
                any = g;
            }
            return any;
        }

        /// <summary>A cannon that didn't take a chef, or that nobody fired: no rides through it a while (and none from that
        /// cell, <paramref name="side"/>, for longer).</summary>
        internal void BanCannon(Cannon g, float seconds, int side = -1, float sideSeconds = 0f)
        {
            gunBan[g] = Time.time + seconds;
            if (side >= 0) sideBan[side] = Time.time + sideSeconds;
            foreach (Jump j in Jumps) if (j.Gun == g) j.Off = true;
        }

        /// <summary>From p a chef walks to the station, no ride on the way: a gunner that has to ride to the button would need
        /// a gunner of its own (tutu_8's two islands share one button).</summary>
        // shortcut: portal rides count as no way too (regions leave every ride out), a walk-only field if a level puts a button behind a portal
        internal bool OnFoot(Vector3 p, Station s)
        {
            if (walkPart == null) return true;   // before the first ride's think
            int c = Foothold(p);
            if (c < 0) return false;
            foreach (int i in s.Stand) if (walkPart[i] == walkPart[c]) return true;
            return false;
        }
    }

    internal sealed partial class Bot
    {
        private Cannon gun;          // the cannon the chef sits in or flies from
        private float gunAt;
        private bool flown;

        internal Cannon Gun { get { return gun; } }
        internal Cannon Boarding { get { return hop != null ? hop.Gun : null; } }
        internal string Rode;        // the job (its Key) it climbed into a cannon for
        // shortcut: first come, first served; where plates and pass both lie across, two bots (one after a plate, one with a dish) leave each
        // other without a gunner in turn. No level is like that; if one comes, the more urgent job rides first
        internal bool BoardsBefore(Bot o) { return hopSince < o.hopSince || (hopSince == o.hopSince && Index < o.Index); }

        // in a cannon or flying from one the game has the chef: wait for the gunner, and climb out (Dash) when none fires in time
        private bool Cannoned()
        {
            if (gun == null && (Chef.transform.parent == null || !Nav.HasGuns)) return false;
            Cannon g = Nav.Holding(Chef);
            if (g != null)
            {
                if (gun != g)
                {
                    gun = g;
                    gunAt = Time.time;
                    Rode = Job != null ? Job.Key : null;
                    flown = false;
                    hop = null;
                    if (!transit) { transit = true; transitFrom = Chef.transform.position; }
                    if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": ngồi trong pháo " + g.name + (Kitchen.Held(Chef) != null ? ", cầm " + Kitchen.Held(Chef).name : ""));
                }
                Pad.Steer(Vector3.zero);   // no ReleaseAll here: it would cancel the Dash tap
                if (Time.time - gunAt > 12f && Time.time > nextDash && !Nav.Flying(g))
                {
                    nextDash = Time.time + 1f;
                    Nav.BanCannon(g, 20f);
                    Pad.Dash.Tap();
                    if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": không ai bắn pháo, ra");
                }
                return true;
            }
            if (gun == null) return false;
            if (Nav.Flying(gun))   // the game's session end gives the controls back mid-flight: still the game's
            {
                if (!flown && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": pháo bắn, bay từ " + Chef.transform.position.ToString("F1"));
                flown = true;
                Pad.Steer(Vector3.zero);
                return true;
            }
            gun = null;   // landed, or climbed out: Tick's transit hands the chef back (Arrived)
            return false;
        }

        // beside the cannon on the route: turn to it and climb in (Pickup when holding something, which the chef keeps; else Use)
        private void Load(Vector3 pos)
        {
            Cannon g = hop.Gun;
            Nav.Jump ride = Nav.JumpOf(hop);
            // gone (banned, a player in it, no gunner now), or this bot must fire it: route again
            if (g == null || ride == null || ride.NotFor == Field) { hop = null; fresh = true; Pad.Steer(Vector3.zero); return; }
            // another bot's turn (the one that came first), one in it or its flight under way: wait here (the 1.5 s below don't run)
            if ((ride.Only != null && ride.Only != Field) || Nav.Loaded(g) != null || Nav.Flying(g)) { hopSince = Time.time; Pad.Steer(Vector3.zero); return; }
            if (Time.time - hopSince > 1.5f)
            {
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": pháo không nhận ở " + pos.ToString("F1"));
                Nav.BanCannon(g, 0f, hop.From, 20f);   // the scan picks something else from some sides (tutu_8): another side next, and the others' ways stay open
                hop = null;
                bestLeft = float.MaxValue;
                stuckFor = 0f;
                Sense();
                return;
            }
            Vector3 to = g.transform.position - pos;
            to.y = 0f;
            GameObject held = Kitchen.Held(Chef);
            bool aimed = held != null ? Kitchen.Targets(Chef, g.gameObject) && Kitchen.WouldPlace(Chef, g.gameObject)
                : Kitchen.InteractableIs(Chef, g.gameObject) && Nav.Takes(g, Chef);
            // straight on, what he holds can stop him a hand's breadth out of the scan's reach: side on it sticks out less. Away from the button, which the scan would take
            if (!aimed && held != null && Time.time - hopSince > 0.4f && !NearDeadly(Nav.Index(pos), 2))
                to = Quaternion.Euler(0f, Vector3.Cross(to, g.m_button.transform.position - pos).y < 0f ? 50f : -50f, 0f) * to;
            if (!aimed || Vector3.Angle(Chef.transform.forward, to) > 60f) { Pad.Steer(to); return; }   // turn to it; the cannon stops the chef
            Pad.Steer(Vector3.zero);
            if (Time.time - hopSince < 0.25f) return;   // a think sees it boarding first: two bots climbing into two cannons at once were each other's only gunner
            if (Time.time < nextPickup) return;
            nextPickup = Time.time + 0.5f;
            if (held != null) Pad.Pickup.Tap(); else Pad.Use.Tap();
        }

        /// <summary>Press the button of a cannon a bot waits in once it lights up, with empty hands and Use (an empty-handed
        /// Pickup would take what lies in front first).</summary>
        private void Fire()
        {
            Job j = Job;
            Cannon g = Nav.GunOf(j.To);
            if (g == null || Nav.Loaded(g) == null || Nav.Flying(g)) { Done(); return; }   // it fired, or its rider climbed out
            if (Kitchen.Held(Chef) != null)
            {
                // every free counter promised to other jobs stood a gunner still with an egg till both riders climbed out (tutu_8)
                if (j.Stash == null || !Nav.OnFoot(Chef.transform.position, j.Stash) || Reach(j.Stash) == float.MaxValue) j.Stash = Brain.Spare(this);
                // shortcut: no free counter at all keeps the rider waiting till its 12 s run out, a drop on open floor if a level runs out of counters
                if (j.Stash == null) { Pad.Steer(Vector3.zero); return; }
                Put(j.Stash);
                return;
            }
            Station s = j.To;
            if (!Approach(s, s.Target, s.Pos, true)) return;
            Still(s);
            if (Time.time < nextPickup || !Kitchen.InteractableIs(Chef, g.m_button) || !Nav.Armed(g, Chef) || !Nav.Lands(g)) return;   // not lit yet: wait there
            nextPickup = Time.time + 0.5f;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": bấm nút pháo " + g.name);
            Pad.Use.Tap();
        }
    }

    internal static partial class Brain
    {
        // a bot sits in a cannon: another presses its button (Bot.Fire)
        private static void Guns()
        {
            foreach (Bot b in Team.Bots)
            {
                Cannon g = b.Gun;
                if (g == null || g.m_button == null || Nav.Flying(g)) continue;
                Station s = Kitchen.StationOf(g.m_button);
                if (s != null && !s.Shut) Add(new Job { Act = Act.Fire, To = s, Prio = 980f, Why = "bắn pháo cho máy " + (b.Index + 1) });
            }
        }

        /// <summary>Where a gunner puts down what it holds: the free counter it walks to soonest, promised to a job or not. On foot: one
        /// rode to the other island with its egg, and nobody was left to press (tutu_8).</summary>
        internal static Station Spare(Bot b)
        {
            Station best = null;
            float bestS = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Counter || !s.Free || s.Shut || !Nav.OnFoot(b.Chef.transform.position, s)) continue;
                float t = b.Reach(s);
                if (t < bestS) { bestS = t; best = s; }
            }
            return best;
        }
    }
}
