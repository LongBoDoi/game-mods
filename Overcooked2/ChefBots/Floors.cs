using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Lily pads (DLC13 lotus pads, TriggerZone): a pad sinks about 2 s after a chef steps on it, even one who only
    /// walks over it, and drops whoever is on it then. Bots never wait on one, don't step onto one a chef was on lately,
    /// and get off one they have stood on for a second.
    /// </summary>
    internal static class Lilies
    {
        private sealed class Lily { internal Bounds Box; internal float Busy = -99f; }

        // shortcut: a fixed guess from probe falls (down ~2 s after a step, then back up), not the pad's animator;
        // read its animator state if pads still drop chefs
        private const float Sinks = 5f;

        private static Nav s_nav;
        private static readonly Dictionary<int, Lily> s_at = new Dictionary<int, Lily>();
        private static readonly List<Lily> s_all = new List<Lily>();
        private static int s_frame = -1;

        // the pads' cells, once per walking grid (all pads are up when a round starts)
        private static void Build()
        {
            Nav nav = Brain.Nav;
            if (nav == s_nav) return;
            s_nav = nav;
            s_at.Clear();
            s_all.Clear();
            if (nav == null) return;
            var cells = new List<int>();
            foreach (TriggerZone z in Object.FindObjectsOfType<TriggerZone>())
            {
                // a plain pressure plate has no timer on its animator: only pads that sink
                if (!z.m_fallPad && z.GetComponent<TriggerTimerOnAnimator>() == null) continue;
                Collider c = z.GetComponent<Collider>();
                if (c == null || !c.enabled) continue;
                var lily = new Lily { Box = c.bounds };
                Bounds b = c.bounds;
                b.Expand(new Vector3(0.3f, 0f, 0.3f));
                Vector3 foot = b.center;
                foot.y = b.min.y;   // the floor the pad lies on, not the zone's middle
                cells.Clear();
                nav.Near(foot, 0f, b.extents.magnitude, cells);
                foreach (int i in cells)
                {
                    Vector3 p = nav.Pos(i);
                    if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) s_at[i] = lily;
                }
                s_all.Add(lily);
            }
            if (Brain.Trace && s_all.Count > 0) Plugin.Log.LogInfo("lá sen: " + s_all.Count + " lá, " + s_at.Count + " ô");
        }

        private static void Look()
        {
            if (s_frame == Time.frameCount) return;
            s_frame = Time.frameCount;
            Build();
            if (s_all.Count == 0) return;
            // a chef's feet on the pad, not ServerTriggerZone.IsOccupied: that stayed true with no chef on the pad (tutu_11: bots waited all round)
            for (int i = 0; i < Kitchen.Humans.Count; i++) Mark(Kitchen.Humans[i]);
            for (int i = 0; i < Team.Bots.Count; i++) Mark(Team.Bots[i].Chef);
        }

        private static void Mark(PlayerControls chef)
        {
            if (chef == null || chef.m_bRespawning) return;
            Vector3 p = chef.transform.position;
            foreach (Lily l in s_all)
                if (p.x >= l.Box.min.x && p.x <= l.Box.max.x && p.z >= l.Box.min.z && p.z <= l.Box.max.z) l.Busy = Time.time;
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
            Lily l;
            return cell >= 0 && s_at.TryGetValue(cell, out l) ? l : null;
        }

        /// <summary>A pad a chef stood on lately (going down, or not back up yet), other than the one under <paramref name="mine"/>.</summary>
        internal static bool Sinking(int cell, int mine)
        {
            Look();
            Lily l, m;
            if (cell < 0 || !s_at.TryGetValue(cell, out l)) return false;
            if (mine >= 0 && s_at.TryGetValue(mine, out m) && m == l) return false;
            return Time.time - l.Busy < Sinks;
        }

        /// <summary>Walking costs: firm floor before any pad, and a sinking pad only when there is no other way.</summary>
        internal static void Stamp(Nav.Field f, int mine)
        {
            Look();
            if (s_at.Count == 0) return;
            Lily m = null;
            if (mine >= 0) s_at.TryGetValue(mine, out m);
            float now = Time.time;
            foreach (KeyValuePair<int, Lily> c in s_at)
            {
                if (c.Key >= f.Extra.Length) continue;
                if (f.Extra[c.Key] == 0f) f.Stamped.Add(c.Key);
                f.Extra[c.Key] += c.Value != m && now - c.Value.Busy < Sinks ? 60f : 3f;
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

        /// <summary>The next step is onto a pad a chef was on lately: wait on firm floor till it is back up, but never for long.</summary>
        private bool PadAhead(int next, int at)
        {
            if (Lilies.On(at) || !Lilies.Sinking(next, at)) { padWait = -1f; return false; }
            if (padWait < 0f) padWait = Time.time;
            return Time.time - padWait < 6f;   // a pad that never seems free (a chef parked on it) doesn't hold the job for ever
        }

        /// <summary>On one lily pad a second: step off to the nearest firm floor before it sinks.</summary>
        private bool OffPad()
        {
            Vector3 pos = Chef.transform.position;
            object pad = Lilies.Of(Nav.Index(pos));
            if (pad == null) { onPad = null; return false; }
            if (pad != onPad) { onPad = pad; onPadSince = Time.time; }
            if (Time.time - onPadSince < 1f || Field == null) return false;
            int best = -1;
            float bestD = float.MaxValue;
            s_cells.Clear();
            Nav.Near(pos, 0f, 2.5f, s_cells);
            foreach (int c in s_cells)
                if (!Lilies.On(c) && Field.Dist[c] < bestD) { bestD = Field.Dist[c]; best = c; }
            if (best < 0) return false;
            if (Brain.Trace && Time.time - onPadSince < 1f + Time.deltaTime * 1.5f) Plugin.Log.LogInfo("máy " + (Index + 1) + ": rời lá sen ở " + pos.ToString("F1"));
            ReleaseUse();
            Pad.Steer(Nav.Pos(best) - pos);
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
