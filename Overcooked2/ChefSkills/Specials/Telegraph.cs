using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefSkills
{
    /// <summary>
    /// Wind-ups for specials that do something to another player, so nobody is hit, moved or
    /// robbed without a moment to see it coming. Generalises Swap/Summon's WindUp + RunTransfers.
    ///
    /// How a module uses it, inside its ActiveHandler.Execute (host only):
    ///  1. Check everything as now; refuse with chef.Refuse(...) if it can't go.
    ///  2. Show the warning on every machine: <see cref="WarnChef"/>, <see cref="WarnArea"/> or
    ///     <see cref="WarnObject"/> (a filling clock ring, the special's icon and a word, a beam from
    ///     the caster).
    ///  3. <see cref="Schedule"/> the effect for the same number of seconds. Its check runs again
    ///     when the time is up (the target may have left, died, emptied their hands, the item may
    ///     have changed hands): null = apply; any other text = don't, and show it over the caster
    ///     ("" shows nothing). Use <see cref="Missed"/> for the usual word.
    ///  4. Return true, so the cooldown starts and the cast is announced at once (no refund on a
    ///     miss, like Swap).
    /// On landing, <see cref="Vanish"/>/<see cref="Appear"/> (teleports), <see cref="Struck"/>
    /// (a status taking hold) and <see cref="Handover"/> (an item jumping to someone) dress it up.
    ///
    /// Rules: the host is the only clock (clients just draw the warning for the seconds it was
    /// sent with). Don't freeze the victim of a hostile wind-up: Frozen stops them moving and
    /// using their own actives, which takes away the chance to react. Keep every protection
    /// check (Lone Wolf, Sticky Fingers, Bodyguard, versus teams) in the check, not only in
    /// Execute. Pending effects are dropped (nothing applied, nothing shown) when the level ends
    /// or restarts, or the caster's chef goes away; they pause with the game (they run on
    /// SpecialRuntime.Tick, which stops while paused).
    ///
    /// Example (Hex):
    /// <code>
    /// ChefState target = ...;                       // picked and checked as before
    /// Telegraph.WarnChef(chef, target, Special.Hex, Telegraph.Hostile, null);
    /// Telegraph.Schedule(chef, Special.Hex, Telegraph.Hostile,
    ///     delegate
    ///     {
    ///         if (!Telegraph.Standing(target)) return Telegraph.Missed;
    ///         if (Warp.FlatDistance(chef.Position, target.Position) > Range + 1f) return Telegraph.Missed; // Warp: ChefSkills.Specials
    ///         return null;
    ///     },
    ///     delegate
    ///     {
    ///         ApplyHex(chef, target);                // the old instant code
    ///         Telegraph.Struck(target, Special.Hex, HexSeconds, Lang.Both("HEXED!", "BỊ NGUYỀN!"));
    ///     });
    /// return true;
    /// </code>
    /// Swap in these terms: WarnChef(chef, mate, Swap, Friendly, null) + both Frozen buffs (a
    /// friendly move may freeze) + Schedule(chef, Swap, Friendly, check = Blocked/CanBeMoved ->
    /// Missed, apply = the flights) + Appear on landing.
    ///
    /// Visuals go through SpecialFx's broadcast helpers (Topic.Fx): ChargeAll / ChargeAllAt (new:
    /// a Mark or Burst message with E = 1, which an older build shows as a plain mark or burst),
    /// BeamAll, TextAll / TextAllAt, MarkAll, BurstAll. No new topic.
    /// </summary>
    internal sealed class Telegraph : ISpecialModule
    {
        /// <summary>Recommended wind-up for something done to a player against their will (seconds).</summary>
        internal const float Hostile = 0.55f;
        /// <summary>Recommended wind-up for moving or handing something to a teammate (seconds).</summary>
        internal const float Friendly = 0.4f;

        private sealed class Pending
        {
            public ChefState Caster;
            public Special Special;
            public float At;
            public Func<string> Check;
            public Action Apply;
        }

        // Host: effects in their wind-up, oldest first.
        private static readonly List<Pending> s_pending = new List<Pending>();
        // Those due this frame (kept, so a tick allocates nothing).
        private static readonly List<Pending> s_due = new List<Pending>();

        /// <summary>The usual word for a wind-up that no longer applies (both languages, for TextAll).</summary>
        internal static string Missed
        {
            get { return Lang.Both("MISSED!", "TRƯỢT RỒI!"); }
        }

        /// <summary>A warning word for a target when the special's own name won't do (both languages).</summary>
        internal static string Incoming
        {
            get { return Lang.Both("INCOMING!", "COI CHỪNG!"); }
        }

        public void Register()
        {
            SpecialRuntime.Tick += OnTick;
            SpecialRuntime.LevelStarted += Clear;
            SpecialRuntime.LevelEnded += Clear;
        }

        // --- the queue (host) --------------------------------------------------------------------

        /// <summary>
        /// Host: in <paramref name="delay"/> seconds of play, runs <paramref name="check"/> (null or
        /// returning null = go) and then <paramref name="apply"/>; if the check returns text, shows it
        /// over the caster on every machine instead ("" = nothing). A newer schedule by the same
        /// caster for the same special replaces the older one. Does nothing on a client.
        /// </summary>
        internal static void Schedule(ChefState caster, Special special, float delay, Func<string> check, Action apply)
        {
            if (caster == null || apply == null || !SpecialNet.IsServer) return;
            Cancel(caster, special);
            s_pending.Add(new Pending
            {
                Caster = caster, Special = special, At = SpecialRuntime.Now + Mathf.Max(0f, delay), Check = check, Apply = apply
            });
        }

        /// <summary>Host: drops this caster's pending <paramref name="special"/> (nothing applied or shown).</summary>
        internal static void Cancel(ChefState caster, Special special)
        {
            for (int i = s_pending.Count - 1; i >= 0; i--)
                if (s_pending[i].Caster == caster && s_pending[i].Special == special) s_pending.RemoveAt(i);
        }

        /// <summary>Is this caster's <paramref name="special"/> still winding up (host)?</summary>
        internal static bool IsPending(ChefState caster, Special special)
        {
            for (int i = 0; i < s_pending.Count; i++)
                if (s_pending[i].Caster == caster && s_pending[i].Special == special) return true;
            return false;
        }

        /// <summary>
        /// The usual re-check for a chef an effect lands on: still there, in play, not respawning
        /// (falling off, or between lives). Add the special's own checks (range, hands) to it.
        /// Not "controls enabled": a solo player's parked chef, or one knocked for a moment, still counts.
        /// </summary>
        internal static bool Standing(ChefState chef)
        {
            return chef != null && chef.Chef != null && chef.Chef.activeInHierarchy && chef.Controls != null &&
                !chef.Controls.m_bRespawning;
        }

        private static void OnTick(float dt)
        {
            if (s_pending.Count == 0 || !SpecialNet.IsServer) return;
            float now = SpecialRuntime.Now;
            // Taken out first: an apply may schedule (or cancel) another.
            for (int i = 0; i < s_pending.Count; i++)
                if (now >= s_pending[i].At) s_due.Add(s_pending[i]);
            if (s_due.Count == 0) return;
            for (int i = 0; i < s_due.Count; i++) s_pending.Remove(s_due[i]);
            for (int i = 0; i < s_due.Count; i++) Run(s_due[i]);
            s_due.Clear();
        }

        private static void Run(Pending pending)
        {
            ChefState caster = pending.Caster;
            // The caster's chef is gone (left, level torn down): nothing to show it over either.
            if (caster.Chef == null || !SpecialRuntime.Chefs.Contains(caster)) return;
            try
            {
                string why = pending.Check != null ? pending.Check() : null;
                if (why != null)
                {
                    if (why.Length > 0) SpecialFx.TextAll(caster.Chef, why, pending.Special);
                    return;
                }
                pending.Apply();
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail(pending.Special + ".Telegraph", error);
            }
        }

        private static void Clear()
        {
            s_pending.Clear();
            s_due.Clear();
        }

        // --- the warning (every machine; call from the host) --------------------------------------

        /// <summary>
        /// A chef is about to be hit (or moved, or handed something): on every screen a ring under
        /// them that fills up like a clock over <paramref name="seconds"/> (following them), the
        /// special's icon and <paramref name="word"/> over them (null: the special's name and "!";
        /// build any other with Lang.Both), and a beam from the caster. Call once per target.
        /// </summary>
        internal static void WarnChef(ChefState caster, ChefState target, Special special, float seconds, string word)
        {
            if (target == null || target.Chef == null) return;
            SpecialFx.ChargeAll(target.Chef, special, seconds, word ?? NameWord(special));
            Tether(caster, target.Position, special, seconds);
        }

        /// <summary>
        /// An area is about to go off: a ring of <paramref name="radius"/> m around
        /// <paramref name="centre"/> filling up over <paramref name="seconds"/>, the word (null: the
        /// special's name and "!") over the middle, and a beam from the caster if it is away from
        /// it. Warn the chefs inside too (<see cref="WarnChef"/>, without a word) if they're hit as
        /// they stand; a ring alone says "get out of here".
        /// </summary>
        internal static void WarnArea(ChefState caster, Vector3 centre, float radius, Special special, float seconds, string word)
        {
            SpecialFx.ChargeAllAt(centre, radius, special, seconds);
            SpecialFx.TextAllAt(centre + Vector3.up * 2.1f, word ?? NameWord(special), special);
            Tether(caster, centre, special, seconds);
        }

        /// <summary>
        /// A station, counter, belt or item (one in someone's hands too: the ring follows it) is
        /// about to be acted on: the filling ring on it with the icon and word, and a beam from the
        /// caster.
        /// </summary>
        internal static void WarnObject(ChefState caster, GameObject target, Special special, float seconds, string word)
        {
            if (target == null) return;
            SpecialFx.ChargeAll(target, special, seconds, word ?? NameWord(special));
            Tether(caster, target.transform.position, special, seconds);
        }

        // A beam's ends stay where they were sent (it doesn't follow a chef who moves).
        private static void Tether(ChefState caster, Vector3 to, Special special, float seconds)
        {
            if (caster == null || caster.Chef == null) return;
            Vector3 offset = to - caster.Position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.6f * 0.6f) return;
            SpecialFx.BeamAll(caster.Position, to, special, seconds);
        }

        private static string NameWord(Special special)
        {
            return Lang.BothF("{0}!", "{0}!", SpecialFx.NamePart(special));
        }

        // --- landing (every machine; call from the host) -----------------------------------------

        /// <summary>Something (a chef, an item) leaves <paramref name="at"/>: a small quick burst with sparks.</summary>
        internal static void Vanish(Vector3 at, Special special)
        {
            SpecialFx.BurstAll(at, SpecialFx.ColourOf(special), 0.8f, 0.35f);
        }

        /// <summary>
        /// Something arrives on <paramref name="target"/> (a chef that landed, the hands an item
        /// reached): a wide burst under it, its ring for a moment, and <paramref name="word"/>
        /// (Lang.Both; null for none) over it.
        /// </summary>
        internal static void Appear(GameObject target, Special special, string word)
        {
            if (target == null) return;
            SpecialFx.BurstAll(target.transform.position, SpecialFx.ColourOf(special), 1.6f, 0.55f);
            SpecialFx.MarkAll(target, special, 1f, null);
            if (word != null) SpecialFx.TextAll(target, word, special);
        }

        /// <summary>
        /// A status took hold of <paramref name="target"/> (frozen, slowed, hexed...): a burst, and its
        /// ring with the icon and <paramref name="word"/> (Lang.Both) for as long as it lasts.
        /// </summary>
        internal static void Struck(ChefState target, Special special, float seconds, string word)
        {
            if (target == null || target.Chef == null) return;
            SpecialFx.BurstAll(target.Position, SpecialFx.ColourOf(special), 1.1f, 0.4f);
            SpecialFx.MarkAll(target.Chef, special, Mathf.Max(0.6f, seconds), word);
        }

        /// <summary>
        /// An item jumps from <paramref name="from"/> to <paramref name="to"/> (Air Mail, Hand-Off,
        /// Pickpocket): it vanishes there, a spark runs along a beam, and it appears on the receiver
        /// with <paramref name="word"/>. Purely visual: the item itself still moves at once (Transfer).
        /// For a real flight, Carrying.cs's Strong Arm toss (OnTossRequest's body, private) would
        /// need exposing as a host helper there.
        /// </summary>
        internal static void Handover(Vector3 from, GameObject to, Special special, string word)
        {
            if (to == null) return;
            Vanish(from, special);
            SpecialFx.BeamAll(from, to.transform.position, special, 0.45f);
            Appear(to, special, word);
        }
    }
}
