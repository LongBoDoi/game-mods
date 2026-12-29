using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Sauce and drink dispensers (a hot dog's ketchup and mustard, a glass's soda): a chef holding a plate presses Pickup at one and the game
    /// adds its sauce to what is on the plate, which stays in hand (ServerPlacementItemSpawner). Some turn to their
    /// next sauce when a button is pressed (PlacementItemSwitcher). A plate goes to be sauced once all else is on it.
    /// </summary>
    internal static partial class Brain
    {
        private sealed class Sauce
        {
            internal Station At;                      // where to stand: a dispenser is no attach station
            internal readonly List<AssembledDefinitionNode> Gives = new List<AssembledDefinitionNode>();
            internal Station Button;                  // turns it to its next sauce, or null
            internal bool Dipping;                    // this think: a plate goes to it for the sauce it gives now
            internal float PressPrio = -1f;           // this think: a plate waits for another of its sauces
            internal string PressWhy;
        }

        private static readonly FieldInfo SendToF = AccessTools.Field(typeof(SendTriggerToObject), "m_objectName");
        private static readonly List<Sauce> s_sauces = new List<Sauce>();
        private static Dictionary<GameObject, AssembledDefinitionNode> s_dipFor = new Dictionary<GameObject, AssembledDefinitionNode>(),
            s_dipNow = new Dictionary<GameObject, AssembledDefinitionNode>();
        private static Nav s_saucesOf;

        private static void FindSauces()
        {
            s_saucesOf = Nav;
            s_sauces.Clear();
            foreach (ServerPlacementItemSpawner d in UnityEngine.Object.FindObjectsOfType<ServerPlacementItemSpawner>())
            {
                Station at = null;
                foreach (Station k in Kitchen.Stations) if (k.Go == d.gameObject) at = k;   // not StationOf: that also gives the counter it sits in
                if (at == null)
                {
                    at = new Station { Kind = Spot.Other, Go = d.gameObject, Target = d.gameObject, Pos = d.transform.position, Clock = Nav.ClockOf(d.transform), Deck = Nav.DeckOf(d.transform) };
                    Nav.Beside(Footprint(d.gameObject), 0.9f, at.Stand, at.Deck);
                }
                if (at.Stand.Count == 0) continue;
                var s = new Sauce { At = at };
                PlacementItemSwitcher cycle = d.GetComponent<PlacementItemSwitcher>();
                if (cycle != null && cycle.m_ingredients != null)
                {
                    foreach (IngredientOrderNode n in cycle.m_ingredients) if (n != null) s.Gives.Add(Kitchen.Simple(new IngredientAssembledNode(n)));
                    s.Button = ButtonOf(d.gameObject);
                }
                else s.Gives.Add(Kitchen.NodeOf(d.gameObject));
                s_sauces.Add(s);
                if (Trace) Plugin.Log.LogInfo("sốt " + d.name + " ở " + at.Pos.ToString("F1") + ": " + at.Stand.Count + " chỗ đứng, cho "
                    + string.Join(", ", s.Gives.ConvertAll(g => Name(g)).ToArray()) + (cycle != null ? ", nút đổi " + (s.Button != null ? s.Button.ToString() : "-") : ""));
            }
        }

        // the button whose press reaches the dispenser's switch trigger
        private static Station ButtonOf(GameObject dispenser)
        {
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Switch && s.Moves.Count == 0 && Reached(s.Go).Contains(dispenser)) return s;   // not a belt's button
            return null;   // none: a pressure plate turns it (summer 1-4), and bots don't step on those
        }

        /// <summary>The objects a button's trigger gets to, one to the next or by an animator's states.</summary>
        internal static HashSet<GameObject> Reached(GameObject from)
        {
            var seen = new HashSet<GameObject>();
            var todo = new List<GameObject> { from };
            for (int i = 0; i < todo.Count; i++)   // to the end, each looked into once: a button that turns seven rooms names the first two over and over
            {
                GameObject go = todo[i];
                if (go == null || !seen.Add(go)) continue;
                foreach (TriggerOnObject o in go.GetComponents<TriggerOnObject>())
                {
                    todo.Add(o.m_targetObject);
                    if (o.m_targetObjects != null) todo.AddRange(o.m_targetObjects);
                }
                foreach (TriggerOnAnimator a in go.GetComponents<TriggerOnAnimator>()) if (a.m_targetAnimator != null) todo.Add(a.m_targetAnimator.gameObject);
                foreach (TriggerToggleOnAnimator a in go.GetComponents<TriggerToggleOnAnimator>()) if (a.m_targetAnimator != null) todo.Add(a.m_targetAnimator.gameObject);
                foreach (TriggerQueue q in go.GetComponents<TriggerQueue>()) todo.Add(q.m_targetType == TriggerQueue.TriggerType.Object ? q.m_targetObject : q.m_animator != null ? q.m_animator.gameObject : null);
                foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())   // the community levels' button relay (CustomStub.ButtonLogicRelay)
                {
                    FieldInfo f = m != null ? m.GetType().GetField("m_targetNames") : null;
                    string[] names = f != null ? f.GetValue(m) as string[] : null;
                    if (names != null) foreach (string name in names) todo.Add(GameObject.Find(name));
                }
                Animator an = go.GetComponent<Animator>();
                if (an == null || an.runtimeAnimatorController == null || SendToF == null) continue;
                foreach (SendTriggerToObject b in an.GetBehaviours<SendTriggerToObject>())
                {
                    string name = SendToF.GetValue(b) as string;
                    todo.Add(string.IsNullOrEmpty(name) ? go : GameObject.Find(name));
                }
            }
            return seen;
        }

        private static bool Offers(Sauce s, AssembledDefinitionNode part)
        {
            foreach (AssembledDefinitionNode g in s.Gives) if (Kitchen.Same(g, part)) return true;
            return false;
        }

        private static bool Saucy(AssembledDefinitionNode part)
        {
            foreach (Sauce s in s_sauces) if (Offers(s, part)) return true;
            return false;
        }

        /// <summary>A part no crate gives that a sauce dispenser does: the plate goes there once all else is on it, or
        /// asks for the dispenser's button (Sauces). False when no dispenser gives it.</summary>
        private static bool Dip(AssembledDefinitionNode part, Thing into, float prio, string why)
        {
            if (s_saucesOf != Nav) FindSauces();
            // shortcut: a dispenser of its own that moves (summer 1-5's float) is dropped, as nothing re-places its stand cells; follow it like Kitchen.Follow when a level needs one
            s_sauces.RemoveAll(s => s.At.Attach == null && (s.At.Go == null || Flat(s.At.Pos, s.At.Go.transform.position) > 0.2f));
            Sauce best = null;
            float bestD = float.MaxValue;
            Vector3 near = into != null ? into.Pos : PassPos();
            foreach (Sauce s in s_sauces)
            {
                if (!Offers(s, part) || s.At.Shut || !Reachable(s.At) || !Inside(s.At, s_in)) continue;
                float d = Away(s.At.Pos, near) + (Kitchen.Same(Kitchen.NodeOf(s.At.Go), part) ? 0f : 100f);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best == null) return false;
            Ticket t = null;
            foreach (Ticket k in Kitchen.Tickets) if (k.Id.m_id == s_ticket) t = k;
            if (into == null || into.Kind != Kind.Plate || t == null) { Why("chờ đĩa để chấm", part); return true; }
            if (into.HeldByHuman) { Why("người chơi cầm", part); return true; }
            // last: a plate dipped early waits half made, and holds the dispenser to its sauce
            foreach (AssembledDefinitionNode p in Kitchen.Missing(Kitchen.Parts(t.Simple), Kitchen.Contents(into)))
                if (!Saucy(p)) { Why("chờ đủ món mới chấm", part); return true; }
            if (!Kitchen.Same(Kitchen.NodeOf(best.At.Go), part))
            {
                if (best.Button == null) { Why("chờ sốt", part); return true; }
                if (prio > best.PressPrio) { best.PressPrio = prio; best.PressWhy = why; }
                Why("chờ đổi sốt", part);
                return true;
            }
            best.Dipping = true;
            s_dipNow[into.Go] = part;
            Add(new Job { Act = Act.Carry, Item = into, From = into.On, To = best.At, Prio = prio + 80f, Why = "chấm sốt " + why });
            return true;
        }

        // after the tickets: a dispenser's button is pressed for a plate that waits for another sauce, unless a plate
        // goes to one of the dispensers it turns, for the sauce that one gives now
        private static void Sauces()
        {
            Dictionary<GameObject, AssembledDefinitionNode> swap = s_dipFor;
            s_dipFor = s_dipNow;
            s_dipNow = swap;
            s_dipNow.Clear();
            foreach (Sauce s in s_sauces)
            {
                bool press = s.PressPrio >= 0f && s.Button != null && !s.Button.Shut && Kitchen.CanPress(s.Button, null) && Reachable(s.Button);
                foreach (Sauce o in s_sauces)   // one button can turn several dispensers (summer 1-5): it goes once, for the plate that waits most
                {
                    if (o.Button != s.Button) continue;
                    if (o.Dipping || o.PressPrio > s.PressPrio) press = false;
                    foreach (Bot b in Team.Bots) if (b.Job != null && b.Job.To == o.At) press = false;   // a dip under way
                }
                if (press && s_slots.Add(s.Button)) Add(new Job { Act = Act.Press, To = s.Button, Prio = s.PressPrio + 60f, Why = "đổi sốt cho " + s.PressWhy });
            }
            foreach (Sauce s in s_sauces) { s.Dipping = false; s.PressPrio = -1f; }
        }

        /// <summary>For the bot about to dip: the dispenser still gives the sauce the plate went there for (a press may
        /// have turned it since). True for any other station.</summary>
        internal static bool SauceOk(Station to, GameObject held)
        {
            if (to == null || held == null || to.Go == null || to.Go.GetComponent<ServerPlacementItemSpawner>() == null || Burns(Kitchen.NodeOf(to.Go))) return true;   // coal is always coal
            AssembledDefinitionNode want;
            return s_dipFor.TryGetValue(held, out want) && Kitchen.Same(Kitchen.NodeOf(to.Go), want);
        }

        /// <summary>Where to stand for what is in a backpack: beside one on the floor (a press there puts it on, and only a fall takes it off again),
        /// behind the chef who wears it. A bot turns its back to who comes for it (Bot.Lends): any side of it will do when a wall is behind it.</summary>
        private static void Packs()
        {
            foreach (Station p in Kitchen.Packs)
            {
                PlayerControls on = p.Wearer;
                Vector3 at = on != null ? on.transform.position : p.Pos;
                var cells = new List<int>();
                if (p.Go.activeInHierarchy) Nav.Near(at, on != null ? 1f : 0.3f, on != null ? 1.7f : 0.9f, cells);   // it fell: away till it is back at its place
                Good(cells, at, at.y);
                if (on != null)
                {
                    float half = p.Pack.m_pickupAngle * 0.5f - 30f;   // the game measures from the backpack, a little behind his middle, and nobody stands right on a cell's middle
                    System.Predicate<int> behind = c => { Vector3 d = at - Nav.Pos(c); d.y = 0f; return Vector3.Angle(on.transform.forward, d) < half; };
                    if (Team.IsBot(on.gameObject)) Keep(cells, behind); else cells.RemoveAll(c => !behind(c));
                }
                if (cells.Count == p.Stand.Count && cells.TrueForAll(p.Stand.Contains)) continue;
                p.Stand.Clear();
                p.Stand.AddRange(cells);
                p.Overs++;   // who is on his way there looks at its spots again (Bot.Approach)
            }
        }
    }
}
