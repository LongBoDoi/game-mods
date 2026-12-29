using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    internal static partial class Brain
    {
        // stuck = nothing of it on the heat and no job a bot can do for so long. Where the kitchen changes its layout a place that is free now is gone by then
        private static float NoLeadWait { get { return s_along || s_shifters.Count > 0 ? 6f : 20f; } }

        private static readonly Dictionary<GameObject, Vector2> s_waits = new Dictionary<GameObject, Vector2>();
        private static uint s_leadId;        // the leftmost ticket when last planned
        private static float s_leadWorkAt;   // when it last had a job some bot can do
        private static float s_leadPlateAt;  // when it last had a plate, or a clean one it could be given

        /// <summary>From Plan, for the leftmost ticket: its jobs this tick are s_jobs from <paramref name="from"/> on.</summary>
        private static void LeadWork(Ticket t, int from)
        {
            bool work = t.Id.m_id != s_leadId || s_things.Exists(v => v.Count > 0 && (OnCooker(v) ? v.Progress < 1f : OnMixer(v) && v.Mixed < 1f) && s_potNow.ContainsKey(v.Go) && s_potNow[v.Go] == t.Id.m_id);
            for (int i = from; i < s_jobs.Count && !work; i++)
                foreach (Bot b in Team.Bots)
                    if (b.Chef != null && b.Cost(s_jobs[i]) < float.MaxValue) { work = true; break; }
            s_leadId = t.Id.m_id;
            if (work) s_leadWorkAt = Time.time;
        }

        /// <summary>The leftmost ticket has had no job a bot can do for NoLeadWait: it can't be made now (no crate or pot for
        /// a part, or no bot reaches where it goes). One still being made, however slowly, keeps the combo wait.</summary>
        private static bool LeadStuck()
        {
            return Kitchen.Tickets.Count > 0 && Kitchen.Tickets[0].Id.m_id == s_leadId && Time.time - s_leadWorkAt > NoLeadWait;
        }

        /// <summary>Seconds a finished plate has waited for the leftmost ticket's to go out. Long-lived
        /// tickets (community levels: 3-4 minutes) whose leftmost one can't be made otherwise hold every other dish until
        /// it runs out. Counted afresh once the plate is not seen waiting for a second.</summary>
        private static float Waited(Job serve)
        {
            if (serve.Item == null || serve.Item.Go == null) return 0f;
            if (s_waits.Count > 64) s_waits.Clear();
            float now = Time.time;
            Vector2 w;   // x: since, y: last seen
            if (!s_waits.TryGetValue(serve.Item.Go, out w) || now - w.y > 1f) w.x = now;
            w.y = now;
            s_waits[serve.Item.Go] = w;
            if (now - w.x > NoLeadWait) serve.Why = "giao trước " + serve.Why.Substring(serve.Why.StartsWith("giao ") ? 5 : 0);
            return now - w.x;
        }
    }
}
