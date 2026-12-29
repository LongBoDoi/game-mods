using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// What the level's animations do next (turntables, floes, rafts, lorries, islands that turn, platforms that sink): bare copies of what they
    /// move, driven by the level's own animator controllers, are played ahead of the kitchen together with the timed queues that set them off, and
    /// again from how things stand whenever the kitchen does something else (a chef pressed a button). So where a station or a floor will be is
    /// known seconds early.
    /// </summary>
    internal sealed class Reel
    {
        internal const float Step = 0.25f;   // seconds between the looks ahead
        private const float Fine = 0.05f;    // and played so much at a time, or a clip's last look, which stays, is up to a step short of its end, and what it sends then as late
        internal const int Far = 72;         // how many of them: 18 s, as a corner that turns away for 12 s is to be seen coming back before what stirs on it is given up
        private const int Rows = Far + 3;
        private const float Fit = 0.3f;      // metres a part may be off what was read ahead, and a good half of what it moves in a step (a table that whips round)

        private static readonly List<Reel> s_all = new List<Reel>();   // the nearest animation to a part comes first
        private static readonly Dictionary<Animator, Reel> s_of = new Dictionary<Animator, Reel>();
        private static readonly List<Cue> s_cues = new List<Cue>();
        private static readonly List<Mail> s_mail = new List<Mail>();
        private static readonly HashSet<System.Type> s_muted = new HashSet<System.Type>();
        private static bool s_built, s_dead, s_again, s_syncing, s_wrong, s_far;   // far: once read all the way ahead
        private static float s_ahead, s_synced, s_syncAt, s_gap, s_due;   // when (Time.time) the copies stand at; when they were last set by what is seen; not again before; how long that is; when what is being sent was due
        private static int s_row, s_depth;                         // the last step read
        private static Reel s_driven;                              // the copy being played: its states' behaviours must not reach the game

        internal static int Now { get { return Mathf.FloorToInt(Time.time / Step); } }

        // --- one animation ---------------------------------------------------------------------------------------

        private readonly Animator real, twin;
        private bool slept;                                   // a clip played ahead switched its copy off: an animator then forgets its state and its parts
        private readonly Transform holder;                    // stands in for what the animator hangs on
        private readonly TriggerAnimationCoordinator gate;    // a queue of clips plays them one by one through a controller with one place for a clip,
        private readonly AnimatorOverrideController own;      // and the copy has one of its own; null: any other animator
        private readonly AnimatorControllerParameter[] knobs;
        private readonly int depth;
        private readonly bool laden;                          // stations move with it
        private readonly List<Transform> nodes = new List<Transform>(), origins = new List<Transform>(), parts = new List<Transform>(), copies = new List<Transform>();
        private readonly List<string> names = new List<string>();
        private readonly Dictionary<Transform, int> number = new Dictionary<Transform, int>();
        private readonly bool[] goes;                         // per part: it has moved, or will
        private readonly float[] outTill;                     // per part: something else moves it, left out until then
        private readonly bool[] padNodes, padParts;           // a lily pad's: its own animator takes it under a chef and up again, and that isn't followed (For)
        private readonly int[] strikes;                       // per part: how often in a row it was off just after the copies were set right
        private readonly float[] sets;                        // per part: when it next sets off, worked out at step setsAt
        private readonly int[] setsAt;
        private readonly Vector3[] rest;
        private readonly Quaternion[] restTurn;
        private readonly Vector3[][] at = new Vector3[Rows][];
        private readonly Quaternion[][] turn = new Quaternion[Rows][];

        /// <summary>The last step known of it.</summary>
        internal int Till { get; private set; }

        /// <summary>Counts new readings that differ from the last one: what was worked out from that is void.</summary>
        internal int Gen { get; private set; }

        internal bool Good { get { return !s_dead && !s_wrong && Till > Now; } }

        /// <summary>What was read ahead is wrong, and it is too soon to start afresh.</summary>
        internal static bool Lost { get { return s_wrong; } }

        /// <summary>An animation can move it, and in the level's first second nothing is known of that yet.</summary>
        internal static bool Unread(Transform t) { return !s_dead && !s_far && s_all.Exists(r => r.number.ContainsKey(t)); }

        /// <summary>Where this part will be is known.</summary>
        internal bool Reads(Transform t) { int i; return Knows(t, Now, out i); }

        /// <summary>The animation that moves this object or will soon, or null. <paramref name="seen"/>: it is moving now.</summary>
        internal static Reel Of(Transform t, bool seen = false)
        {
            int i;
            foreach (Reel r in s_all) if (r.number.TryGetValue(t, out i) && r.goes[i]) return r;
            if (seen && s_built && !s_dead) for (Transform u = t; u != null; u = u.parent) { Animator a = u.GetComponent<Animator>(); if (a != null) For(a); }   // read from the next think on
            return null;
        }

        /// <summary>Where a part is at step n (Now, and up to Till); where it is now when that isn't known.</summary>
        internal bool At(Transform t, int n, out Vector3 p, out Quaternion q)
        {
            int i;
            bool known = Knows(t, n, out i);
            p = known ? at[n % Rows][i] : t.position;
            q = known ? turn[n % Rows][i] : t.rotation;
            return known;
        }

        /// <summary>Where a part that is read ahead will be in less than a second.</summary>
        internal Vector3 Soon(Transform t, float secs)
        {
            float f = (Time.time + secs) / Step;
            int n = Mathf.FloorToInt(f);
            Vector3 a, b;
            Quaternion q;
            At(t, n, out a, out q);
            return !At(t, n + 1, out b, out q) || (b - a).sqrMagnitude > 64f ? a : Vector3.Lerp(a, b, f - n);   // further: it leaps back to its start
        }

        private bool Knows(Transform t, int n, out int i)
        {
            return number.TryGetValue(t, out i) && Good && n <= Till && n >= Now && Time.time >= outTill[i];
        }

        /// <summary>When a part next sets off (Time.time): now while it goes, MaxValue when that is further off than is known.</summary>
        internal float SetsOff(Transform t)
        {
            int i, now = Now;
            if (!Knows(t, now, out i)) return float.MaxValue;
            if (setsAt[i] == now) return sets[i];
            int first = -1;
            bool far = false;
            Vector3 p = at[now % Rows][i];
            Quaternion q = turn[now % Rows][i];
            for (int n = now + 1; n <= Till && !far; n++)
            {
                float d = (at[n % Rows][i] - p).sqrMagnitude, a = Quaternion.Angle(turn[n % Rows][i], q);
                if (first < 0 && (d > 0.0025f || a > 2f)) first = n - 1;
                far = d > 0.04f || a > 5f;   // less is only bobbing
            }
            setsAt[i] = now;
            return sets[i] = far ? first * Step : float.MaxValue;
        }

        private Reel(Animator a)
        {
            real = a;
            knobs = a.parameters;
            for (Transform u = a.transform; u != null; u = u.parent) depth++;
            var keep = new HashSet<Transform>();
            foreach (ServerAttachStation s in a.GetComponentsInChildren<ServerAttachStation>(true)) if (s.GetComponentInParent<ServerCarryableItem>() == null) Part(s.transform, keep);   // not a tray's slot
            foreach (ServerHeatedStation s in a.GetComponentsInChildren<ServerHeatedStation>(true)) Part(s.transform, keep);   // a furnace, on which nothing is laid
            laden = parts.Count > 0;
            foreach (ObjectContainer f in a.GetComponentsInChildren<ObjectContainer>(true)) if (f.GetComponent<DynamicLandscapeParenting>() == null) Part(f.transform, keep);   // a loose thing's own box goes where a chef carries the thing
            foreach (Collider c in a.GetComponentsInChildren<Collider>(true)) if (Nav.Ground(c)) Part(c.transform, keep);
            foreach (RespawnCollider c in a.GetComponentsInChildren<RespawnCollider>(true)) if (Nav.Rolls(c)) Part(c.transform, keep);
            int n = parts.Count;
            goes = new bool[n];
            outTill = new float[n];
            strikes = new int[n];
            sets = new float[n];
            setsAt = new int[n];
            rest = parts.ConvertAll(t => t.position).ToArray();
            restTurn = parts.ConvertAll(t => t.rotation).ToArray();
            for (int i = 0; i < Rows; i++) { at[i] = new Vector3[n]; turn[i] = new Quaternion[n]; }
            foreach (StateMachineBehaviour b in a.GetBehaviours<StateMachineBehaviour>()) Mute(b.GetType());
            holder = new GameObject("ChefBots").transform;
            twin = Copy(a.transform, holder, keep).gameObject.AddComponent<Animator>();
            padNodes = origins.ConvertAll(t => Lilies.Moves(t.GetComponentInParent<Animator>())).ToArray();
            padParts = parts.ConvertAll(t => Lilies.Moves(t.GetComponentInParent<Animator>())).ToArray();
            twin.enabled = false;            // played by hand only
            twin.fireEvents = false;
            twin.logWarnings = false;
            twin.applyRootMotion = false;
            twin.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            gate = a.GetComponent<TriggerAnimationCoordinator>();
            if (gate != null) own = new AnimatorOverrideController(gate.m_templateAnimator);
            twin.runtimeAnimatorController = own != null ? own : a.runtimeAnimatorController;
            Bind(() => Drive(0f));
            if (Brain.Trace) Plugin.Log.LogInfo("đọc trước hoạt ảnh " + a.name + ": " + n + " phần");
        }

        private void Part(Transform t, HashSet<Transform> keep)
        {
            if (number.ContainsKey(t)) return;
            number[t] = parts.Count;
            parts.Add(t);
            copies.Add(null);
            for (Transform u = t; u != real.transform; u = u.parent) keep.Add(u);
        }

        private Transform Copy(Transform t, Transform under, HashSet<Transform> keep)
        {
            Transform c = new GameObject("ChefBots").transform;
            c.SetParent(under, false);
            c.localPosition = t.localPosition;
            c.localRotation = t.localRotation;
            c.localScale = t.localScale;
            nodes.Add(c);
            origins.Add(t);
            names.Add(t.name);
            int i;
            if (number.TryGetValue(t, out i)) copies[i] = c;
            foreach (Transform child in t) if (keep.Contains(child)) Copy(child, c, keep);
            return c;
        }

        private void Drive(float dt)
        {
            slept |= !twin.gameObject.activeInHierarchy;
            Reel was = s_driven;
            s_driven = this;
            try { twin.Update(dt); }
            finally { s_driven = was; }
        }

        private void Bind(System.Action then)
        {
            for (int i = 0; i < nodes.Count; i++) nodes[i].name = names[i];   // an animator finds its parts by name
            twin.Rebind();
            bool was = s_syncing;
            s_syncing = true;
            then();
            s_syncing = was;
            foreach (Transform t in nodes) t.name = "ChefBots";               // so do the game's scripts (GameObject.Find): never these
        }

        private bool Shows { get { return real != null && real.isActiveAndEnabled && real.layerCount > 0; } }

        // the copy as the real one is now
        private void Follow()
        {
            if (!Shows) return;
            Transform up = real.transform.parent, by = null;
            if (up != null)
                foreach (Reel r in s_all)
                {
                    int k = r != this && r.Shows ? r.origins.IndexOf(up) : -1;   // inside another animation (a floating table on a turning disc): its copy carries this one along
                    if (k >= 0) { by = r.nodes[k]; break; }
                }
            holder.SetParent(by, false);
            if (slept) for (Transform u = twin.transform; u != null; u = u.parent) u.gameObject.SetActive(true);   // the real one is on, and nothing else switches the copy on again
            if (by != null)
            {
                holder.localPosition = Vector3.zero;
                holder.localRotation = Quaternion.identity;
                holder.localScale = Vector3.one;
            }
            else if (up != null)
            {
                holder.position = up.position;
                holder.rotation = up.rotation;
                holder.localScale = up.lossyScale;
            }
            AnimatorOverrideController clips = real.runtimeAnimatorController as AnimatorOverrideController;
            if (own != null && clips != null) Load(clips[gate.m_templateClip]);
            Pose();
            for (int i = 0; i < parts.Count; i++)
                if (slept || (Counts(i) && Of(parts[i]) == this && (copies[i].position - parts[i].position).sqrMagnitude > 0.01f && !(padParts[i] && copies[i].position.y > parts[i].position.y + 0.1f)))
                {
                    slept = false;
                    RuntimeAnimatorController plays = twin.runtimeAnimatorController;
                    twin.runtimeAnimatorController = null;   // in a state that moves nothing an animator puts back what it found when it was bound, and that is the copy's own, long ago. Bound again it would write that first: without a controller there is none
                    Place();
                    twin.runtimeAnimatorController = plays;
                    Bind(Pose);
                    return;
                }
        }

        // switched off it is checked again once it is back
        private bool Counts(int i) { return parts[i] != null && Time.time >= outTill[i] && parts[i].gameObject.activeInHierarchy; }

        private void Place()
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (origins[i] == null || (padNodes[i] && origins[i].position.y < nodes[i].position.y - 0.1f)) continue;   // a pad under a chef is read as up: it comes back by itself
                nodes[i].localPosition = origins[i].localPosition;
                nodes[i].localRotation = origins[i].localRotation;
                nodes[i].localScale = origins[i].localScale;
            }
        }

        private void Pose()
        {
            Place();   // a state that moves nothing leaves things where they are
            for (int i = 0; i < copies.Count; i++) { rest[i] = copies[i].position; restTurn[i] = copies[i].rotation; }
            twin.speed = real.speed;
            Knobs();
            for (int l = 0; l < real.layerCount; l++)
            {
                AnimatorStateInfo s = real.IsInTransition(l) ? real.GetNextAnimatorStateInfo(l) : real.GetCurrentAnimatorStateInfo(l);
                if (l > 0) twin.SetLayerWeight(l, real.GetLayerWeight(l));
                twin.Play(s.fullPathHash, l, s.normalizedTime);
            }
            Drive(0f);
            Knobs();   // the states it left and came to have set some
        }

        // the copy's next clip
        private void Load(AnimationClip clip)
        {
            if (own[gate.m_templateClip] == clip) return;
            own[gate.m_templateClip] = clip;
            Bind(() => Drive(0f));
        }

        // as the game's coordinator does
        private void Play(AnimationClip clip)
        {
            Load(clip);
            twin.CrossFade(gate.m_iAnimationReadyStateHash, 0f, 0, 0f);
            if (gate.m_triggerOnAnimator) twin.SetTrigger(gate.m_iAnimationStartTriggerHash);
            else Send(real.gameObject, gate.m_animationStartTrigger);
            for (int i = 0; i < 2; i++) Drive(0f);   // to the ready state and from there into the clip: a frame each in the game, but a whole step each here made every clip 0.1 s longer
        }

        private void Knobs()
        {
            foreach (AnimatorControllerParameter p in knobs)
            {
                int k = p.nameHash;
                if (real.IsParameterControlledByCurve(k)) continue;
                if (p.type == AnimatorControllerParameterType.Bool) twin.SetBool(k, real.GetBool(k));
                else if (p.type == AnimatorControllerParameterType.Float) twin.SetFloat(k, real.GetFloat(k));
                else if (p.type == AnimatorControllerParameterType.Int) twin.SetInteger(k, real.GetInteger(k));
                else if (real.GetBool(k)) twin.SetTrigger(k);
                else twin.ResetTrigger(k);
            }
        }

        private void Store(int n)
        {
            int row = n % Rows;
            bool differs = false;
            for (int i = 0; i < copies.Count; i++)
            {
                Vector3 p = copies[i].position;
                Quaternion q = copies[i].rotation;
                differs |= n <= Till && ((at[row][i] - p).sqrMagnitude > Fit * Fit || Quaternion.Angle(turn[row][i], q) > 10f);
                at[row][i] = p;
                turn[row][i] = q;
                goes[i] |= (p - rest[i]).sqrMagnitude > 0.04f || Quaternion.Angle(q, restTurn[i]) > 5f;
            }
            if (differs) { Gen++; for (int i = 0; i < setsAt.Length; i++) setsAt[i] = 0; }
            Till = differs ? n : Mathf.Max(Till, n);
        }

        // a part that is not where it was read to be by now
        private bool Off()
        {
            int now = Now;
            if (!Shows || Till <= now || real.IsInTransition(0)) return false;
            float f = Time.time / Step - now;
            bool off = false;
            for (int i = 0; i < parts.Count; i++)
            {
                if (!Counts(i)) continue;
                Reel by = Of(parts[i]);
                if (by != null && by != this) continue;   // an animation inside this one moves it
                Vector3 e = Vector3.Lerp(at[now % Rows][i], at[(now + 1) % Rows][i], f) - parts[i].position;
                if (padParts[i] && e.y > 0.1f) continue;   // lower than read: under a chef
                float run = Goes(i, now), most;
                if (Till > now + 1) run = Mathf.Max(run, Goes(i, now + 1));
                if (s_synced < (now - 1) * Step) run = Mathf.Max(run, Goes(i, now - 1));
                most = Fit + (run > 2f ? 1.1f : 0.6f) * run;   // back to where it began in one leap: at any moment of the step
                bool fits = Mathf.Abs(e.y) < most + 0.1f && e.x * e.x + e.z * e.z < most * most;   // up and down some more: what floats bobs by a script
                if (Time.time - s_synced > 0.6f) strikes[i] = 0;
                if (fits) continue;
                if (++strikes[i] > 2) { strikes[i] = 0; outTill[i] = Time.time + 10f; }   // time and again so soon: more than this animation moves it
                else off = true;
                if (Brain.Trace) s_why = real.name + ": " + parts[i].name + " lệch " + e.ToString("F1");
            }
            return off;
        }

        // metres it goes from a step to the next
        private float Goes(int i, int n) { return (at[(n + 1) % Rows][i] - at[n % Rows][i]).magnitude; }

        /// <summary>A floor will be gone from where it lies: sunk or drifted off, not turned on the spot.</summary>
        internal bool Goes(Collider c)
        {
            Transform t = c.transform;
            Vector3 mid = c.bounds.center, own = t.InverseTransformPoint(mid), p;
            Quaternion q;
            for (int n = Now; n <= Till; n++)
                if (At(t, n, out p, out q) && (Matrix4x4.TRS(p, q, t.lossyScale).MultiplyPoint3x4(own) - mid).sqrMagnitude > 0.16f) return true;
            return false;
        }

        /// <summary>It moves all the time, as far as is read ahead.</summary>
        internal bool Restless(Transform t)
        {
            int i, now = Now;
            if (!Knows(t, now, out i) || Till - now < 40) return false;
            for (int n = now; n < Till; n++) if (Goes(i, n) < 0.05f) return false;
            return true;
        }

        /// <summary>A floor with nothing to do on it that goes up and down for good: a lift between two others. What one is read to do, those the same animation
        /// moves and that haven't set off yet will do.</summary>
        internal static bool Shuttles(Transform t)
        {
            Reel r = t != null ? s_all.Find(o => o.number.ContainsKey(t)) : null;
            return r != null && !r.laden && r.real != null && s_all.Exists(o => o.real != null && o.real.runtimeAnimatorController == r.real.runtimeAnimatorController
                && o.parts.Count == r.parts.Count && o.Returns(r.number[t]));
        }

        // it stays somewhere, then half a metre or more higher or lower, and then there again, as far as is read ahead
        private bool Returns(int i)
        {
            Vector3 home = Vector3.zero;
            int stays = 0;
            for (int n = Now + 2; Good && n <= Till; n++)
            {
                Vector3 p = at[n % Rows][i];
                if ((p - at[(n - 2) % Rows][i]).sqrMagnitude > 0.0025f) continue;   // on its way
                if (stays == 0) { home = p; stays = 1; }
                else if (stays == 1 && Mathf.Abs(p.y - home.y) > 0.45f) stays = 2;
                else if (stays == 2 && (p - home).sqrMagnitude < 0.04f) return true;
            }
            return false;
        }

        /// <summary>When a part goes under, or back to where it began (Time.time); now when that isn't read, MaxValue: not as far as is known.</summary>
        internal float Gone(Transform t)
        {
            int i, now = Now;
            if (!Knows(t, now, out i)) return 0f;
            for (int n = now; n < Till; n++)
                if (Goes(i, n) > 2f || at[n % Rows][i].y < at[now % Rows][i].y - 1f) return n * Step;
            return float.MaxValue;
        }

        /// <summary>When a part that has sunk leaps elsewhere, from under whoever went down with it (Time.time); MaxValue: not as far as is known.</summary>
        internal float Leaps(Transform t)
        {
            int i, now = Now;
            if (Knows(t, now, out i))
                for (int n = now; n < Till; n++) if (Goes(i, n) > 2f && at[(n + 1) % Rows][i].y < at[now % Rows][i].y - 1f) return n * Step;
            return float.MaxValue;
        }

        /// <summary>What moves a part that will have moved by the last step read: the nearest object above it that moves by itself (the part, when that isn't told).</summary>
        internal Transform Mover(Transform t)
        {
            int i;
            if (s_row != Till || !number.TryGetValue(t, out i)) return t;   // the copies stand as at s_row
            Transform c = copies[i];
            for (Transform u = t; u != real.transform.parent; u = u.parent, c = c.parent)
                if ((c.localPosition - u.localPosition).sqrMagnitude > 0.0025f || Quaternion.Angle(c.localRotation, u.localRotation) > 2f) return u;
            return t;
        }

        /// <summary>The part a floor goes off with, to rest elsewhere, once that is read; else null. Not one that goes under there.</summary>
        internal static Transform Sails(Transform t)
        {
            Reel r = t != null ? Of(t) : null;
            int i;
            if (r == null || s_row != r.Till || !r.Knows(t, r.Till, out i)) return null;   // the copies stand as at Till
            Vector3 p = r.at[r.Till % Rows][i];
            if ((p - r.at[(r.Till - 4) % Rows][i]).sqrMagnitude > 0.0025f || p.y < t.position.y - 0.5f || (p - t.position).sqrMagnitude < 1f) return null;
            for (Transform c = r.copies[i]; t != r.real.transform && (c.parent.position - t.parent.position).sqrMagnitude > 0.04f; c = c.parent) t = t.parent;
            return t.GetComponentInParent<TriggerKillAttachments>() != null || t.GetComponentInChildren<TriggerKillAttachments>(true) != null ? null : t;
        }

        private static string s_why;

        // --- all of them, ahead of the kitchen --------------------------------------------------------------------

        internal static void Reset()
        {
            foreach (Reel r in s_all) if (r.holder != null) Object.Destroy(r.holder.gameObject);
            s_all.Clear();
            s_of.Clear();
            s_cues.Clear();
            s_mail.Clear();
            s_dead = s_built = s_again = s_syncing = s_wrong = s_far = false;
            s_syncAt = -9f;
        }

        /// <summary>Once a think: does the kitchen do what was read ahead?</summary>
        internal static void Refresh()
        {
            if (s_dead) return;
            if (TimeManager.IsPaused(TimeManager.PauseLayer.Main)) { s_again = true; s_syncAt = -9f; return; }   // queues and animators stand still, Time.time doesn't: read afresh when it goes on
            try
            {
                bool off = !s_built || s_again || (s_row < Now && s_all.Count + s_cues.Count > 0);   // nothing to read: never out of date
                if (!s_built) Build();
                foreach (Cue c in s_cues) if (c.Off()) { off = true; s_why = c.Q != null ? c.Q.name : c.T != null ? c.T.name : null; }
                foreach (Reel r in s_all) off |= r.Off();
                s_wrong = off && Time.time < s_syncAt;   // until then the bots go by what they see
                if (off && !s_wrong) Sync();
            }
            catch (System.Exception error) { s_dead = true; Plugin.Fail("Reel", error); }   // the bots go by what they see, as without it
        }

        /// <summary>Every frame: some more steps ahead.</summary>
        internal static void Run()
        {
            if (s_dead || !s_built || s_all.Count + s_cues.Count == 0) return;
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int to = Now + Far; s_row < to && clock.Elapsed.TotalMilliseconds < 2.0; )
                {
                    s_row++;
                    To(s_row * Step);
                    for (int i = 0; i < s_all.Count; i++) if (s_all[i].Shows) s_all[i].Store(s_row);
                }
                s_far |= s_row >= Now + Far;
            }
            catch (System.Exception error) { s_dead = true; Plugin.Fail("Reel", error); }
        }

        private static void Build()
        {
            s_built = true;
            foreach (ServerTimedQueue q in Object.FindObjectsOfType<ServerTimedQueue>())
            {
                TimedQueue tq = Nav.QueueF.GetValue(q) as TimedQueue;
                if (tq is TriggerQueue || (tq is TriggerAnimationQueue && tq.GetComponent<TriggerAnimationCoordinator>() != null)) s_cues.Add(new Cue { Queue = q, Q = tq });
            }
            foreach (ServerTriggerTimer t in Object.FindObjectsOfType<ServerTriggerTimer>())
            {
                TriggerTimer tt = Nav.TimerDefF.GetValue(t) as TriggerTimer;
                if (tt != null) s_cues.Add(new Cue { Timer = t, T = tt });
            }
            foreach (ServerDynamicFlowController f in Object.FindObjectsOfType<ServerDynamicFlowController>())
                if (f.GetType() == typeof(ServerDynamicFlowController)) s_cues.Add(new Cue { Flow = f, Phases = ((DynamicFlowController)PhasesF.GetValue(f)).m_transitions });   // the boss's phases go by what is served
            foreach (Animator a in Object.FindObjectsOfType<Animator>())
                if (new List<ServerAttachStation>(a.GetComponentsInChildren<ServerAttachStation>(true)).Exists(s => s.transform != a.transform)   // not a crate's lid
                    || a.GetComponentInChildren<ObjectContainer>(true) != null || System.Array.Exists(a.GetComponentsInChildren<Collider>(true), Nav.Ground) || System.Array.Exists(a.GetComponentsInChildren<RespawnCollider>(true), Nav.Rolls)) For(a);
        }

        private static Reel For(Animator a)
        {
            Reel r;
            if (s_of.TryGetValue(a, out r)) return r;
            s_of[a] = r = a.runtimeAnimatorController != null && a.GetComponentInParent<PlayerControls>() == null && !Lilies.Moves(a) ? new Reel(a) : null;
            if (r == null) return null;
            int i = s_all.FindIndex(o => o.depth < r.depth);
            s_all.Insert(i < 0 ? s_all.Count : i, r);
            s_again = true;
            return r;
        }

        // the copies and the queues as the kitchen is now, to be played ahead from here
        private static void Sync()
        {
            s_gap = Time.time - s_syncAt < 1.5f ? Mathf.Min(s_gap * 2f, 8f) : 0.5f;   // ever longer while it keeps going wrong
            s_syncAt = Time.time + s_gap;
            if (Brain.Trace && Time.time - s_synced < 1000f) Plugin.Log.LogInfo("đọc trước lại lúc " + Time.time.ToString("F1") + (s_why != null ? " vì " + s_why : ""));
            s_why = null;
            s_again = false;
            s_ahead = s_synced = Time.time;
            s_row = Now;
            s_mail.Clear();
            s_syncing = true;
            for (int i = s_all.Count - 1; i >= 0; i--) s_all[i].Follow();   // the outer ones first
            foreach (Cue c in s_cues) c.Follow();
            s_syncing = false;
            for (int i = 0; i < s_all.Count; i++) if (s_all[i].Shows) s_all[i].Store(s_row);
        }

        // plays everything to a moment, event by event
        private static void To(float end)
        {
            for (int guard = 0; guard < 200; guard++)
            {
                float t = Mathf.Min(end, s_ahead + Fine);
                Cue cue = null;
                Mail mail = null;
                foreach (Cue c in s_cues) if (c.Due <= t) { t = c.Due; cue = c; }
                foreach (Mail m in s_mail) if (m.At <= t) { t = m.At; mail = m; }
                float dt = t - s_ahead;
                if (dt > 0f)
                {
                    s_ahead = t;
                    int mails = s_mail.Count;
                    for (int i = 0; i < s_all.Count; i++) if (s_all[i].Shows) s_all[i].Drive(dt);
                    if (s_mail.Count != mails) continue;   // something to send came up on the way
                }
                if (mail != null) { s_mail.Remove(mail); s_due = mail.Due; mail.Do(); }
                else if (cue != null) { s_due = cue.Due; cue.Fire(); }
                else if (t >= end) return;
            }
        }

        // --- what sets them off -------------------------------------------------------------------------------------

        // one of the game's timed queues or timers, as it will be when the copies are
        private sealed class Cue
        {
            private struct Plan { internal int Next; internal float Due, From; }

            internal ServerTimedQueue Queue;
            internal TimedQueue Q;
            internal ServerTriggerTimer Timer;
            internal TriggerTimer T;
            internal ServerDynamicFlowController Flow;   // the level's phases: when one ends, the kitchen is laid out anew
            internal GameObject[] Phases;                // what each but the last ends with
            internal float Due = float.MaxValue;   // when its next event comes; MaxValue: it isn't running, or waits for its animation
            private int next = -1;
            private float at;   // when what it goes on from was due (s_due): from the copies' step instead, each event came up to a step later, and a cannon's rocks 0.2 s late after half a minute
            private readonly List<Plan> told = new List<Plan>();

            // the game's own: the event it comes to, or -1, and when
            private int Seen(out float due)
            {
                due = float.MaxValue;
                if (T != null)
                {
                    float left = Timer != null && T.isActiveAndEnabled ? (float)Nav.TimerF.GetValue(Timer) : 0f;   // switched off it stands still
                    if (left <= 0f) return -1;
                    due = Time.time + left;
                    return 0;
                }
                if (Flow != null)   // counted in a routine within a routine
                {
                    object run = RunF.GetValue(Flow), wait = run != null ? Menu.Get(run, "<phaseRoutine>__1") : null;
                    int phase = wait != null ? (int)Menu.Get(run, "<phaseNumber>__0") : -1;
                    float left = phase >= 0 && phase < Phases.Length ? (float)Menu.Get(wait, "_seconds") - (float)Menu.Get(wait, "<t>__0") : 0f;
                    if (left <= 0f) return -1;
                    due = Time.time + left;
                    return phase;
                }
                if (Queue == null || !Queue.isActiveAndEnabled) return -1;
                int i = (int)Nav.NextF.GetValue(Queue);
                float d = (float)Nav.DelayF.GetValue(Queue);
                if (i >= 0 && d >= 0f) due = Time.time + d;
                return i;
            }

            internal void Follow()
            {
                told.Clear();
                next = Seen(out Due);
                if (Due < float.MaxValue) told.Add(new Plan { Next = next, Due = Due, From = Time.time });
            }

            internal bool Off()
            {
                float due, now = Time.time;
                int i = Seen(out due);
                if (due < float.MaxValue) return due > now + 0.05f && !told.Exists(p => p.Next == i && Mathf.Abs(p.Due - due) < 0.2f);
                return told.Exists(p => p.From < now - 0.5f && p.Due > now + 0.5f);   // stopped, or its animation takes longer
            }

            private void Comes(int event_, float delay)
            {
                next = event_;
                Due = at + delay;
                told.RemoveAll(p => p.Due < Time.time - 1f);
                told.Add(new Plan { Next = next, Due = Due, From = s_ahead });
            }

            internal void Fire()
            {
                at = Due;
                Due = float.MaxValue;
                if (T != null) { next = -1; Send(T.gameObject, T.m_completeTrigger); return; }
                if (Flow != null) { Ends(Phases[next].GetComponent<DynamicTransitionBase>()); next = -1; return; }
                TriggerAnimationQueue clips = Q as TriggerAnimationQueue;
                if (clips != null)   // it goes on once the clip has ended; the object's other queues stop
                {
                    foreach (Cue c in s_cues) if (c != this && c.Q is TriggerAnimationQueue && c.Q.gameObject == Q.gameObject) { c.next = -1; c.Due = float.MaxValue; }
                    Animator by = Q.GetComponent<Animator>();
                    Reel r = by != null ? For(by) : null;
                    if (r != null && r.own != null) r.Play(clips.m_queue.m_clips[next]);
                    return;
                }
                TriggerQueue q = (TriggerQueue)Q;
                string trigger = q.m_queue.m_triggers[next];
                bool waits = q.m_targetType == TriggerQueue.TriggerType.Animator && q.m_waitForFinished;
                if (q.m_targetType == TriggerQueue.TriggerType.Object) Send(q.m_targetObject, trigger);
                else Set(q.m_animator, a => a.SetTrigger(trigger));
                if (!waits) Advance();
            }

            // shortcut: only what the change of phase begins with, the rest is read once that is seen; the graveyard's counters aren't followed
            private static void Ends(DynamicTransitionBase t)
            {
                Animator first = t is BeachAnimatedDynamicTransition ? TideF.GetValue(t) as Animator : t is CampsiteAnimatedDynamicTransition ? LakeF.GetValue(t) as Animator : null;
                string go = first == null && t is AnimatedDynamicTransition ? WorldGoF.GetValue(t) as string : null;
                if (first != null) Set(first, a => a.SetBool(t is BeachAnimatedDynamicTransition ? "TideInScene" : "RaftsAreChanging", true));
                else if (go != null) Set(WorldF.GetValue(t) as Animator, a => a.SetTrigger(go));
            }

            private void Advance()
            {
                if (next + 1 < Q.GetQueueLength()) { Comes(next + 1, Q.GetDelay(next + 1)); return; }
                Send(Q.m_endTriggerTarget != null ? Q.m_endTriggerTarget : Q.gameObject, Q.m_endTrigger);
                if (Q.m_loopWhenFinished) { Comes(0, Q.m_loopDelay); return; }
                next = -1;
                Due = float.MaxValue;
            }

            internal void Take(string trigger)
            {
                at = s_due;
                if (T != null) { if (T.m_startTrigger == trigger) Comes(0, T.m_time); return; }
                if (Q.m_startTrigger == trigger && Q.GetQueueLength() > 0f) Comes(0, Q.GetDelay(0));
                if (Q.m_cancelTrigger == trigger) { next = -1; Due = float.MaxValue; }
                TriggerQueue q = Q as TriggerQueue;
                bool ends = q != null ? q.m_finishedTrigger == trigger && q.m_targetType == TriggerQueue.TriggerType.Animator && q.m_waitForFinished
                    : Due == float.MaxValue && Q.GetComponent<TriggerAnimationCoordinator>().m_animationFinishedTrigger == trigger;
                if (ends && next >= 0) Advance();
            }
        }

        private static readonly FieldInfo RunF = AccessTools.Field(typeof(ServerDynamicFlowController), "m_runLevel"), PhasesF = AccessTools.Field(typeof(ServerDynamicFlowController), "m_dynamicFlowController"),
            WorldF = AccessTools.Field(typeof(AnimatedDynamicTransition), "m_worldAnimator"), WorldGoF = AccessTools.Field(typeof(AnimatedDynamicTransition), "m_worldAnimatorTrigger"),
            TideF = AccessTools.Field(typeof(BeachAnimatedDynamicTransition), "m_tideAnimator"), LakeF = AccessTools.Field(typeof(CampsiteAnimatedDynamicTransition), "m_lakeAnimator");

        // what a state of a copy sends a while after it began
        private sealed class Mail
        {
            internal float At, Due;   // Due: within the step now over; what goes on from there does from then on
            internal StateMachineBehaviour By;
            internal System.Action Do;
        }

        private static void Set(Animator a, System.Action<Animator> what)
        {
            Reel r = a != null ? For(a) : null;
            if (r != null) what(r.twin);
        }

        // a trigger to an object, as its receivers take it: they are the server's halves of these
        // shortcut: counters and random picks aren't followed; the copies are set right by what is seen
        private static void Send(GameObject go, string trigger)
        {
            if (go == null || string.IsNullOrEmpty(trigger) || s_depth > 20) return;
            s_depth++;
            foreach (MonoBehaviour b in go.GetComponents<MonoBehaviour>())
            {
                foreach (Cue c in s_cues) if (b != null && (b == c.Q || b == c.T)) { c.Take(trigger); break; }
                TriggerOnAnimator a = b as TriggerOnAnimator;
                if (a != null && a.enabled && a.m_triggerToReceive == trigger) Set(a.m_targetAnimator, x => x.SetTrigger(a.m_triggerToFireHash));
                TriggerToggleOnAnimator g = b as TriggerToggleOnAnimator;
                if (g != null && g.enabled && g.m_triggerToReceive == trigger) Set(g.m_targetAnimator, x => x.SetBool(g.m_targetParameterHash, !x.GetBool(g.m_targetParameterHash)));
                TriggerAnimatorSetVariable v = b as TriggerAnimatorSetVariable;
                if (v != null && v.enabled && !v.m_randomValue && v.m_triggerToReceive == trigger)
                    Set(v.m_targetAnimator, x =>
                    {
                        if (v.m_variableType == AnimatorVariableType.Bool) x.SetBool(v.m_variableNameHash, v.m_boolValue);
                        else if (v.m_variableType == AnimatorVariableType.Int) x.SetInteger(v.m_variableNameHash, v.m_intValue);
                        else if (v.m_variableType == AnimatorVariableType.Float) x.SetFloat(v.m_variableNameHash, v.m_floatValue);
                    });
                TriggerOnObject o = b as TriggerOnObject;
                if (o != null && o.m_trigger == trigger)
                {
                    Send(o.m_targetObject, o.m_triggerToFire);
                    if (o.m_targetObjects != null) foreach (GameObject to in o.m_targetObjects) Send(to, o.m_triggerToFire);
                }
                TriggerAdapter d = b as TriggerAdapter;
                if (d != null && d.m_inputTrigger == trigger) Send(go, d.m_outputTrigger);
                MultiTriggerAdapter ds = b as MultiTriggerAdapter;
                if (ds != null) foreach (var one in ds.m_adapters) if (one.m_inputTrigger == trigger) Send(go, one.m_outputTrigger);
                TriggerWithCooldown w = b as TriggerWithCooldown;
                if (w != null && w.m_InTrigger == trigger) Send(go, w.m_OutTrigger);
                if (b is ForwardTriggersToParent && go.transform.parent != null) Send(go.transform.parent.gameObject, trigger);
            }
            s_depth--;
        }

        private static readonly FieldInfo ToF = AccessTools.Field(typeof(SendTriggerToObject), "m_objectName"), WhatF = AccessTools.Field(typeof(SendTriggerToObject), "m_triggerToSend"),
            AfterF = AccessTools.Field(typeof(SendTriggerToObject), "m_triggerTime"), LastF = AccessTools.Field(typeof(SendTriggerToObject), "m_orTriggerOnExit"),
            OnF = AccessTools.Field(typeof(SendTriggerAfterTime), "m_animatorName"), EndF = AccessTools.Field(typeof(SendTriggerAfterTime), "OrTriggerOnExit"),
            BoolF = AccessTools.Field(typeof(SetBoolDuringState), "m_variableName"), OfF = AccessTools.Field(typeof(SetBoolDuringState), "m_animatorName"), NotF = AccessTools.Field(typeof(SetBoolDuringState), "m_invert");

        // the states' behaviours of the copies don't run: what the game's three trigger senders would do is noted instead
        private static void Mute(System.Type type)
        {
            for (System.Type t = type; t != null && t != typeof(StateMachineBehaviour) && s_muted.Add(t); t = t.BaseType)
                foreach (MethodInfo m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!m.Name.StartsWith("OnState") || m.IsAbstract) continue;
                    bool sends = t == typeof(SendTriggerToObject) || t == typeof(SendTriggerAfterTime) || t == typeof(SetBoolDuringState);
                    string by = sends && m.Name == "OnStateEnter" ? "Began" : sends && m.Name == "OnStateExit" ? "Ended" : "Quiet";
                    new Harmony(Plugin.Id).Patch(m, new HarmonyMethod(AccessTools.Method(typeof(Reel), by)));
                }
        }

        private static bool Quiet() { return s_driven == null; }

        private static bool Began(StateMachineBehaviour __instance, AnimatorStateInfo __1)
        {
            if (s_driven == null) return true;
            float after;
            System.Action does = Does(__instance, true, out after);
            if (does == null || after < 0f) return false;
            float at = s_ahead - __1.normalizedTime * __1.length + after;   // it may have begun within this step, or long ago (Follow)
            if (s_syncing && at < s_ahead) return false;                    // sent already
            s_mail.Add(new Mail { At = Mathf.Max(at, s_ahead), Due = at, By = __instance, Do = does });
            return false;
        }

        private static bool Ended(StateMachineBehaviour __instance)
        {
            if (s_driven == null) return true;
            if (s_syncing) return false;
            float after;
            System.Action does = Does(__instance, false, out after);
            s_mail.RemoveAll(m => m.By == __instance && m.At > s_ahead);
            if (does != null && after < 0f) s_mail.Add(new Mail { At = s_ahead, Due = s_ahead, Do = does });
            return false;
        }

        // what a sender does, and how long after its state began (-1: when that ends)
        private static System.Action Does(StateMachineBehaviour b, bool begins, out float after)
        {
            after = 0f;
            Reel r = s_driven;
            if (b is SendTriggerToObject)
            {
                string to = ToF.GetValue(b) as string, what = WhatF.GetValue(b) as string;
                after = (bool)LastF.GetValue(b) ? -1f : (float)AfterF.GetValue(b);
                return () => Send(string.IsNullOrEmpty(to) ? r.real.gameObject : GameObject.Find(to), what);
            }
            SendTriggerAfterTime s = b as SendTriggerAfterTime;
            if (s != null)
            {
                string on = OnF.GetValue(b) as string;
                after = (bool)EndF.GetValue(b) ? -1f : s.TriggerTime;
                return () => Set(Named(on, r), x => x.SetTrigger(s.TriggerName));
            }
            if (!(b is SetBoolDuringState)) return null;
            string knob = BoolF.GetValue(b) as string, of = OfF.GetValue(b) as string;
            bool value = begins != (bool)NotF.GetValue(b);
            after = begins ? 0f : -1f;
            return () => Set(Named(of, r), x => x.SetBool(knob, value));
        }

        private static Animator Named(string name, Reel own)
        {
            if (string.IsNullOrEmpty(name)) return own.real;
            GameObject go = GameObject.Find(name);
            return go != null ? go.GetComponent<Animator>() : null;
        }
    }

    /// <summary>A place a station that an animation moves will be at, from when to when (Time.time), and where to stand there.</summary>
    internal sealed class Stop
    {
        internal Station Of;
        internal float From, Till, To;   // To: Till, or MaxValue when it stays there as far as is known
        internal Vector3 Pos;
        internal bool Passes;            // gone again before a bot has done a thing there
        internal int[] Under;            // the kitchen's cells no chef stands on while it is there (Nav.Taken)
        internal List<int> Spots;        // where to stand there, as last worked out
        internal float SpotsAt, SpotsTill;

        internal List<int> Stand { get { return Of.Stops.Count == 0 || Of.Stops[0] == this ? Of.Stand : Brain.StandAt(this); } }
    }

    internal static partial class Brain
    {
        // where the stations an animation moves will be in the next seconds
        private static void Foresee()
        {
            int now = Reel.Now;
            foreach (Station s in Kitchen.Stations)
            {
                s.Stops.Clear();
                if (s.Block != null) { s.Block.Foresee(s); continue; }
                if (s.Deck >= 0) continue;
                Transform own = s.Go.transform;
                Reel reel = Reel.Of(own) ?? s.Reel;
                if (reel == null) continue;
                List<Stop> read = s.Read;
                if (reel != s.Reel || reel.Gen != s.ReadGen || s.ReadTo < now || !reel.Reads(own)) { read.Clear(); s.ReadTo = now - 1; s.ReadGen = reel.Gen; }
                s.Reel = reel;
                while (read.Count > 0 && read[0].Till <= now * Reel.Step) read.RemoveAt(0);
                Stop stop = read.Count > 0 ? read[read.Count - 1] : null;
                for (int n = s.ReadTo + 1; n <= now + Reel.Far; n++)
                {
                    Vector3 p;
                    Quaternion q;
                    if (!reel.At(own, n, out p, out q)) break;
                    s.ReadTo = n;
                    float t = n * Reel.Step;
                    if (stop != null && Flat(p, stop.Pos) < 0.3f && Mathf.Abs(p.y - stop.Pos.y) < 0.3f) { stop.Till = t + Reel.Step; continue; }
                    stop = new Stop { Of = s, From = t, Till = t + Reel.Step, Pos = p };
                    read.Add(stop);
                }
                if (read.Count < 2) continue;   // it stays, as far as is known: like any other
                s.Stops.AddRange(read);
                for (int i = 0; i < read.Count; i++)
                {
                    read[i].To = i + 1 == read.Count && read[i].Till - read[i].From > 2f ? float.MaxValue : read[i].Till;   // there it stays
                    read[i].Passes = read[i].To - read[i].From < 0.6f && (i + 1 == read.Count || Flat(read[i].Pos, read[i + 1].Pos) > 0.8f);
                }
            }
        }

        // the spots of a station at a stop still to come, by what stands round it then
        internal static List<int> StandAt(Stop at)
        {
            if (at.Spots != null && Time.time < at.SpotsTill && (at.SpotsAt > Nav.SteeredAt + 1f || !Nav.Moors)) return at.Spots;
            Station s = at.Of;
            Vector3 p = at.Pos;
            float then = Mathf.Max(at.From, Time.time) + 0.3f;
            List<int> cells = at.Spots = new List<int>();
            at.SpotsAt = Time.time;
            at.SpotsTill = Time.time + 5f + Mathf.Abs(s.Go.GetInstanceID() % 25) * 0.1f;   // what is round it changes too; not all in one think
            GridIndex tile = s.Grid != null ? s.Grid.GetUnclampedGridLocationFromPos(p) : default(GridIndex);
            if (s.Grid != null && Flat(s.Grid.GetPosFromGridLocation(tile), p) < 0.3f) Sides(s, tile, cells, false, then);
            if (cells.Count == 0)
            {
                Bounds b = Footprint(s.Go);
                b.center += p - s.Go.transform.position;
                Nav.Beside(b, 0.9f, cells, Nav.Anywhere, then);
            }
            else if (s.Deck < 0 && Nav.Moors)
            {
                Bounds b = Footprint(s.Go);
                b.center += p - s.Go.transform.position;
                Nav.Moored(b, cells);
            }
            Good(cells, p, p.y);
            return cells;
        }
    }

    internal sealed partial class Bot
    {
        private readonly Dictionary<Station, KeyValuePair<float, Stop>> when = new Dictionary<Station, KeyValuePair<float, Stop>>();   // as of the last Sense

        internal bool Gets(Stop p) { return !p.Passes && (p.Of.Stops.Count <= 20 || Nigh(p.Pos)) && Secs(p.Stand) < float.MaxValue; }

        // near what this bot can walk to: of what slides past all the time most places are not
        private Bounds nigh;
        private float nighAt = -1f;
        private bool Nigh(Vector3 p)
        {
            if (nighAt != Time.time) { nighAt = Time.time; nigh = Nav.Reached(Field); }
            return p.x > nigh.min.x - 2.5f && p.x < nigh.max.x + 2.5f && p.z > nigh.min.z - 2.5f && p.z < nigh.max.z + 2.5f;
        }

        // the seconds until this bot can use a station that an animation moves, and the place where: the first it gets to while the station is there
        private float When(Station s, out Stop at)
        {
            KeyValuePair<float, Stop> known;
            if (when.TryGetValue(s, out known)) { at = known.Value; return known.Key; }
            at = null;
            float best = float.MaxValue;
            for (int i = 0; i < s.Stops.Count; i++)
            {
                Stop p = s.Stops[i];
                float from = p.From - Time.time;
                if (from >= best) break;
                if (p.Passes || (s.Stops.Count > 20 && !Nigh(p.Pos))) continue;
                float t = Secs(p.Stand);
                if (t == float.MaxValue) continue;
                t = Mathf.Max(t, from);
                if (t < best && !Slips(s, i, t)) { best = t; at = p; }
            }
            when[s] = new KeyValuePair<float, Stop>(best, at);
            return best;
        }

        // the same for one who has something to do elsewhere till then; MaxValue: it has gone by that time, as far as is known
        internal float When(Station s, float after)
        {
            if (s.Stops.Count == 0) return Mathf.Max(after, Reach(s));
            for (int i = 0; i < s.Stops.Count; i++)
            {
                Stop p = s.Stops[i];
                if (p.To - Time.time < after || !Gets(p)) continue;   // gone from there by then, or never near this bot
                float t = Mathf.Max(Secs(p.Stand), Mathf.Max(p.From - Time.time, after));
                if (!Slips(s, i, t)) return t;
            }
            return float.MaxValue;
        }

        // seconds till it lifts off a counter that drifts what lies there in so many: at a second try too, and from its work it needs longer to come
        internal float Lifts(Station s, float laid) { return When(s, laid + (Job == null || Job.Act == Act.Go ? 2f : 6f)); }

        // gone again before a bot there in t seconds has done a thing; one that only drifts on is followed
        private static bool Slips(Station s, int i, float t)
        {
            float left = s.Stops[i].To - Time.time;
            return t > left || (t + 0.6f > left && (i + 1 == s.Stops.Count || Flat(s.Stops[i].Pos, s.Stops[i + 1].Pos) > 0.8f));
        }

        // seconds until a station this bot gets to now goes off for more than 5 s; MaxValue: it doesn't, as far as is known
        private float Shuts(Station s)
        {
            Stop at;
            if (s == null || s.Stops.Count == 0 || When(s, out at) == float.MaxValue || at != s.Stops[0]) return float.MaxValue;
            float till = at.To;
            foreach (Stop p in s.Stops) if (p != at && p.From < till + 5f && Gets(p)) till = p.To;
            return till == float.MaxValue ? till : till - Time.time;
        }

        /// <summary>Seconds this bot has to spare for a job before one of its stations goes off for a while.</summary>
        internal float Slack(Job j, float secs)
        {
            Station from = j.From ?? (j.Item != null ? j.Item.On : null);
            float spare = Mathf.Min(Shuts(from), Shuts(j.To)) - secs;
            return from != null && j.To != null && j.To.Deck == Nav.LayerOf(Field.Start) ? Mathf.Min(spare, Closes(from)) : spare;   // the last fetch from a floor that leaves
        }

        // how much later it could set out for a station before floors on the way part for a while; MaxValue: they don't, as far as is known
        internal float Closes(Station s)
        {
            int best = s == null ? -1 : Closest(s.Stand);
            return best < 0 ? float.MaxValue : Nav.Closes(Field, best);
        }

        /// <summary>Work that is all on a floor about to leave for a while with no bot on it, nor one on its way there: somebody goes along.</summary>
        internal bool Mans(Job j)
        {
            Station from = j.From ?? (j.Item != null ? j.Item.On : null);
            if (j.To == null || j.To.Deck < 0 || j.To.Deck == Nav.LayerOf(Field.Start) || (from != null && from.Deck != j.To.Deck)) return false;
            float spare = Closes(j.To);
            return spare > 0f && spare < 5f && !Team.Bots.Exists(o => o != this && o.Field != null && o.Field.Start >= 0
                && (Nav.LayerOf(o.Field.Start) == j.To.Deck ? o.Job == null || o.Stays(o.Job) : o.Job != null && o.Job.To != null && o.Job.To.Deck == j.To.Deck));   // one whose job takes it off there is as good as gone
        }

        /// <summary>It walks up to it as things lie now: what is only read ahead doesn't count.</summary>
        internal bool Here(Station s) { return Reach(s) < float.MaxValue && Idle(s) < 1f; }

        /// <summary>Seconds this bot could do something else first and have the job done no later: until two floors meet, or the station comes.</summary>
        internal float Idle(Job j)
        {
            Vector3 fire;
            float to = j.Act == Act.Spray && j.To == null && SprayAt(j, out fire) ? Nav.Leeway(Field, Closest(s_jet), 0f) : Idle(j.To, false, true);
            Toss t;
            if (to > 0f && (t = TossFor(j, WalkCost(j))) != null && t.How != Stage) to = Mathf.Min(to, Nav.Leeway(Field, t.Cell, 0f));   // thrown: only till it is where it lets go of it
            return Mathf.Max(Idle(j.From ?? (j.Item != null ? j.Item.On : null), false, true), to);
        }

        // of the seconds to a station, those it would only stand, on a floor that carries it too. way: only on the way there; spare: how much later it could set out
        internal float Idle(Station s, bool way = false, bool spare = false)
        {
            if (s == null) return 0f;
            Stop at = null;
            float secs = s.Stops.Count > 0 ? When(s, out at) : 0f;
            int best = Closest(at != null ? at.Stand : s.Stand);
            if (best < 0) return 0f;
            float there = at != null && !way ? Mathf.Max(0f, secs - Secs(best)) : 0f;
            return spare ? Nav.Leeway(Field, best, there) : Field.Wait[best] * Nav.Cell / 6f + there;
        }
    }

    internal sealed partial class Nav
    {
        /// <summary>A box round all the cells a route reaches.</summary>
        internal Bounds Reached(Field f)
        {
            var b = new Bounds();
            bool any = false;
            for (int c = 0; c < f.Dist.Length; c++)
                if (f.Dist[c] < float.MaxValue) { if (any) b.Encapsulate(Pos(c)); else { b = new Bounds(Pos(c), Vector3.zero); any = true; } }
            return b;
        }

        // an edge cell of one floor and the first cell of another it will lie beside, from when to when: floors whose animation is read ahead
        private sealed class Meet
        {
            internal int A, B, Key;
            internal float From, Until;
        }

        private readonly List<Meet> meets = new List<Meet>();
        private readonly Dictionary<int, Meet> latest = new Dictionary<int, Meet>();
        private int readTo, readGen;

        private static int MeetKey(int cell, int floor) { return cell * 128 + floor + 1; }

        // ten times a second, before the links of now: some more steps ahead
        private void Coming()
        {
            int gen = 17, now = Reel.Now;
            bool any = false;
            foreach (Deck d in decks)
            {
                if (d.Reel == null) continue;
                bool read = !Blind(d);
                gen = gen * 31 + (read ? d.Reel.Gen : -1);
                any |= read;
            }
            if (gen != readGen) { readGen = gen; meets.Clear(); latest.Clear(); Spans(); readTo = now; }
            if (!any) return;
            meets.RemoveAll(m => m.Until < Time.time);
            readTo = Mathf.Max(readTo, now);
            int to = readTo + 10;
            foreach (Deck d in decks) if (d.Reel != null && d.Reel.Good) to = Mathf.Min(to, d.Reel.Till);
            if (to <= readTo) return;
            var was = decks.ConvertAll(d => d.PrevToBuild);
            foreach (Deck d in decks) Placed(d, readTo);
            while (readTo < to)
            {
                readTo++;
                foreach (Deck d in decks) { d.PrevToBuild = d.ToBuild; Placed(d, readTo); }
                Scan(readTo * Reel.Step);
            }
            for (int k = 0; k < decks.Count; k++) { decks[k].PrevToBuild = was[k]; Placed(decks[k]); }
            Spans();
        }

        // from which floor on to which, and from when until when: the meetings of all their edge cells together
        private sealed class Span { internal int A, B; internal float From, Until; }
        private readonly List<Span> spans = new List<Span>();
        private readonly Dictionary<int, Span> lately = new Dictionary<int, Span>();
        private readonly Dictionary<int, float> onward = new Dictionary<int, float>();   // from now on; till the spans are read again
        private float[] gets;

        private void Spans()
        {
            spans.Clear();
            lately.Clear();
            onward.Clear();
            foreach (Meet m in meets)   // the sooner ones first
            {
                Span s;
                int a = LayerOf(m.A), b = LayerOf(m.B), key = (a + 1) * 128 + b + 1;
                if (lately.TryGetValue(key, out s) && m.From <= s.Until + 0.3f) { s.Until = Mathf.Max(s.Until, m.Until); continue; }
                lately[key] = s = new Span { A = a, B = b, From = m.From, Until = m.Until };
                spans.Add(s);
            }
        }

        // seconds a chef on floor a from a moment on (Time.time) waits until he can be over on floor b, by way of others too. 0: nothing is read of b, or a portal or cannon may lead there. At most 15: what comes after the look-ahead is a guess
        private float Onward(int a, int b, float at)
        {
            if (gets == null || gets.Length <= decks.Count) gets = new float[decks.Count + 1];
            for (int i = 0; i < gets.Length; i++) gets[i] = float.MaxValue;
            gets[a + 1] = at;
            bool known = false;
            for (bool more = true; more; )
            {
                more = false;
                foreach (Span s in spans)
                {
                    known |= s.B == b;
                    float t = Mathf.Max(gets[s.A + 1], s.From);
                    if (t > s.Until - 1f || t >= gets[s.B + 1]) continue;   // Hop keeps a second to spare too
                    gets[s.B + 1] = t;
                    more = true;
                }
            }
            return known ? Mathf.Min(15f, gets[b + 1] - at) : 0f;
        }

        /// <summary>Seconds a chef who has something in hand at one station from a moment on (Time.time) waits for floors to meet on his way to another.</summary>
        internal float Onward(Station from, Station to, float at)
        {
            if (spans.Count == 0 || Jumps.Count > 0) return 0f;
            float best = float.MaxValue;
            for (int i = 0; i < from.Stand.Count; i++)
            {
                int a = LayerOf(from.Stand[i]);
                if (i > 0 && a == LayerOf(from.Stand[i - 1])) continue;
                for (int k = 0; k < to.Stand.Count; k++)
                {
                    int b = LayerOf(to.Stand[k]), key = (a + 1) * 128 + b + 1;
                    if (a == b) return 0f;
                    if (k > 0 && b == LayerOf(to.Stand[k - 1])) continue;
                    float wait;
                    if (at > Time.time) wait = Onward(a, b, at);
                    else if (!onward.TryGetValue(key, out wait)) onward[key] = wait = Onward(a, b, at);
                    best = Mathf.Min(best, wait);
                }
            }
            return best < float.MaxValue ? best : 0f;
        }

        // an animation moves it that isn't read just now: where it lies now says nothing of later
        private static bool Blind(Deck d) { return d.Reel != null && !d.Reel.Reads(d.Ride); }

        // where a floor is at a step ahead
        private void Placed(Deck d, int n)
        {
            Vector3 p;
            Quaternion q;
            if (d.Reel == null || d.Ride == null || !d.Reel.At(d.Ride, n, out p, out q)) { Placed(d); return; }
            Placed(d, Matrix4x4.TRS(p, q, d.Ride.lossyScale));
        }

        // with the floors placed as they are then: every edge cell with an open cell of another floor a step off it (as Links)
        private void Scan(float t)
        {
            for (int k = 0; k < decks.Count; k++)
            {
                Deck d = decks[k];
                if (Blind(d)) continue;
                for (int r = 0; r < d.Rim.Count && !Steering(k); r++)
                {
                    int b = d.Rim[r] >> 2, dir = d.Rim[r] & 3;
                    if (Cost[b] < 0f) continue;
                    Vector3 off = d.ToWorld.MultiplyVector(dir == 0 ? d.CU : dir == 1 ? -d.CU : dir == 2 ? d.CV : -d.CV);
                    off.y = 0f;
                    Vector3 pb = Pos(b);
                    int c = Beyond(b, off.normalized * Cell, k);
                    if (c < 0) continue;
                    bool go = Onto(pb, Pos(c)), come = Onto(Pos(c), pb);
                    if (!go && !come) continue;
                    int o = LayerOf(c);
                    if ((d.Reel == null && (o < 0 || decks[o].Reel == null)) || (o >= 0 && (Steering(o) || Blind(decks[o])))) continue;
                    Vector3 u = Shift(k, pb) - (o >= 0 ? Shift(o, pb) : Vector3.zero);   // over one step
                    if (Mathf.Abs(u.y) > 0.3f * Reel.Step || new Vector2(u.x, u.z).magnitude > Sweep(k, o) * Reel.Step) continue;   // rising past it, or sweeping
                    if (go) Meets(b, c, o, t);
                    if (come) Meets(c, b, k, t);
                }
            }
        }

        private Vector3 Shift(int k, Vector3 p) { return decks[k].ToWorld.MultiplyPoint3x4(decks[k].PrevToBuild.MultiplyPoint3x4(p)) - p; }

        private void Meets(int a, int b, int floor, float t)
        {
            Meet m;
            int key = MeetKey(a, floor);
            if (latest.TryGetValue(key, out m) && m.Until > t - 0.01f) { m.Until = t + Reel.Step; return; }
            latest[key] = m = new Meet { A = a, B = b, Key = key, From = t, Until = t + Reel.Step };
            meets.Add(m);
        }

        // until when two floors that meet here now go on doing so: known to the moment, or the guess
        private float Until(int a, int floor, float guess)
        {
            if (meets.Count == 0) return guess;
            foreach (Meet m in meets) if (m.Key == MeetKey(a, floor) && m.From <= Time.time + Reel.Step) return m.Until + Exact;
            return guess;
        }

        private const float Exact = 0.7f;   // of the second Hop keeps to spare for guesses

        internal const int Any = -9;

        /// <summary>Until when two floors (-1: the ground; Any: whichever a chef gets on to the second from) that lie beside each other go on doing so, and when
        /// they do again (MaxValue: not as far as is read ahead); MaxValue: they stay, or don't meet now. go: only from the first on to the second.</summary>
        internal float Parts(int a, int b, out float again, bool go = false)
        {
            float till = 0f;
            again = float.MaxValue;
            foreach (Meet m in meets)   // the sooner ones first
            {
                int from = LayerOf(m.A), to = LayerOf(m.B);
                if (a == Any ? to != b : (from != a || to != b) && (go || from != b || to != a)) continue;   // also one way only, down a step
                if (m.From <= Mathf.Max(till, Time.time + 0.5f) + 0.3f) till = Mathf.Max(till, m.Until);
                else again = Mathf.Min(again, m.From);
            }
            return till == 0f || till > readTo * Reel.Step - 0.5f ? float.MaxValue : till;
        }

        /// <summary>When a chef who leaves the floor these routes start on gets on to it again, from a moment on (Time.time); MaxValue: not as far as is read ahead.</summary>
        internal float Back(Field f, float after)
        {
            float best = float.MaxValue;
            foreach (Meet m in meets)
                if (m.Until > after && Mathf.Max(m.From, after) < best && f.Dist[m.B] < float.MaxValue && LayerOf(m.A) != LayerOf(f.Start) && Stays(f, m.B)) best = Mathf.Max(m.From, after);
            return best;
        }

        /// <summary>Seconds a chef who is over at a cell by a moment (Time.time) waits there till he can be back on the floor these routes start on. 0: nothing is read of that one.</summary>
        internal float Homeward(Field f, int cell, float at) { return cell < 0 || spans.Count == 0 || Jumps.Count > 0 ? 0f : Onward(LayerOf(cell), LayerOf(f.Start), at); }

        /// <summary>A route to this cell doesn't leave the floor it starts on.</summary>
        internal bool Stays(Field f, int cell)
        {
            for (int c = cell; c >= 0; c = f.Parent[c]) if (LayerOf(c) != LayerOf(f.Start)) return false;
            return true;
        }

        /// <summary>The floor a chef on the ground waits for, to step on to it from one cell to another, will lie on p by then.</summary>
        internal bool Docks(int from, int onto, Vector3 p)
        {
            int k = LayerOf(onto);
            Meet m = k < 0 || LayerOf(from) >= 0 ? null : meets.Find(x => x.A == from && x.B == onto && x.From > Time.time);
            if (m == null) return false;
            Placed(decks[k], Mathf.CeilToInt(m.From / Reel.Step));
            int c = CellOn(k, p);
            Placed(decks[k]);
            return c >= 0 && (Flags[c] & Deadly) == 0;
        }

        private int[] docked;
        private float dockedAt = -9f;

        /// <summary>A floor with stations is read to come down on the ground within so many seconds (a lorry) and to part what one walks between now: per cell the part it is in then, floors that
        /// meet it there with it; -1: closed then, or elsewhere. null: none does.</summary>
        internal int[] Docked(float within)
        {
            if (Time.time - dockedAt < 0.5f) return docked;
            dockedAt = Time.time;
            docked = null;
            Meet next = null;
            foreach (Meet m in meets)
                if (m.From > Time.time && m.From < Time.time + within && m.Until > m.From + 5f && (next == null || m.From < next.From) && LayerOf(m.A) < 0 && LayerOf(m.B) >= 0 && decks[LayerOf(m.B)].Stations > 0) next = m;
            if (next == null) return null;
            float then = next.From + 3f;   // it lies still by then
            Regions();
            int[] now = region;
            int count = regions;
            var cost = (float[])Cost.Clone();
            foreach (Deck d in decks) Placed(d, Mathf.CeilToInt(then / Reel.Step));
            for (int c = 0; c < WH; c++) if (Cost[c] >= 0f && Covered(c)) Cost[c] = -1f;
            foreach (Deck d in decks) Placed(d);
            region = null;
            Regions();
            for (int i = 0; i < regions; i++) root[i] = i;
            foreach (Meet m in meets) if (m.From < then && m.Until > then) Join(m.A, m.B);
            int[] part = System.Array.ConvertAll(region, r => r < 0 ? -1 : Find(r));
            region = now;   // all as it was
            regions = count;
            cost.CopyTo(Cost, 0);
            var first = new Dictionary<int, int>();
            var parts = new HashSet<int>();
            foreach (int c in Brain.StandAll)   // by the ground's own stations: a corner cut off is no part
            {
                int p;
                if (c >= WH || now[c] < 0 || part[c] < 0) continue;
                if (!first.TryGetValue(now[c], out p)) first[now[c]] = part[c];
                else if (p != part[c]) { parts.Add(p); parts.Add(part[c]); }
            }
            if (parts.Count > 0) docked = System.Array.ConvertAll(part, p => parts.Contains(p) ? p : -1);
            return docked;
        }

        /// <summary>A carrying floor's cell will lie elsewhere by then: a flight from where it is now tells nothing.</summary>
        internal bool Elsewhere(int cell, float secs)
        {
            int k = LayerOf(cell);
            if (k < 0 || decks[k].Reel == null || Time.time + secs < decks[k].Reel.SetsOff(decks[k].Ride)) return false;
            if (decks[k].Climbs) return true;   // a lift: what is told below is how far off it will be, not how high
            Transform ride = decks[k].Ride;
            Vector3 p, at = Pos(cell);
            Quaternion q;
            return decks[k].Reel.At(ride, Mathf.CeilToInt((Time.time + secs) / Reel.Step), out p, out q) && Brain.Flat(p + q * (Quaternion.Inverse(ride.rotation) * (at - ride.position)), at) > 1.5f;
        }

        // ---- floor that a counter comes to stand on (slots that stations leave and come back to, rows that slide) ----
        private float[] takenFrom, takenTill;   // per cell: when it next comes (Time.time; MaxValue: none known of), and till when it stays
        private readonly List<int> taken = new List<int>();
        private readonly HashSet<int> slots = new HashSet<int>();   // the cells where one has stood, or will
        private int[] area;                     // per cell: the area it is in while all the slots are filled, or -1
        private readonly List<int> own = new List<int>();   // per area: the stations that are used from there only

        // the kitchen's cells no chef stands on while a station is at p
        private void Under(Vector3 p, List<int> into)
        {
            into.Clear();
            int mid = WorldIndex(p), r = Mathf.CeilToInt((0.6f + radius) / Cell);
            if (mid < 0) return;
            for (int z = Mathf.Max(0, mid / W - r); z <= Mathf.Min(Hw - 1, mid / W + r); z++)
                for (int x = Mathf.Max(0, mid % W - r); x <= Mathf.Min(W - 1, mid % W + r); x++)
                {
                    Vector3 q = Pos(z * W + x);
                    if (Mathf.Max(Mathf.Abs(q.x - p.x), Mathf.Abs(q.z - p.z)) < 0.6f + 0.9f * radius && Mathf.Abs(q.y - p.y) < 0.9f) into.Add(z * W + x);
                }
        }

        private readonly List<int> under = new List<int>();
        private readonly HashSet<int> once = new HashSet<int>();   // of the slots' cells: seen open, so only what stands there now shuts them
        private float[] opens;                                     // per cell a counter stands on that leaves it: when (Time.time); MaxValue: not known to
        private readonly List<int> opening = new List<int>(), opened = new List<int>();
        private readonly List<Stop> later = new List<Stop>();

        /// <summary>Each think, once the stations' next places are known.</summary>
        internal void Taken()
        {
            foreach (int c in taken) takenFrom[c] = float.MaxValue;
            foreach (int c in opening) opens[c] = float.MaxValue;
            taken.Clear();
            covers.Clear();
            opened.Clear();
            opened.AddRange(opening);
            opening.Clear();
            later.Clear();
            foreach (int c in slots) if (Cost[c] >= 0f) once.Add(c);
            foreach (Station s in Kitchen.Stations)
                for (int i = 0; i < s.Stops.Count && s.Stops[i].From < Time.time + 12f; i++)
                {
                    Stop p = s.Stops[i];
                    if (takenFrom == null)
                    {
                        takenFrom = new float[Cost.Length];
                        takenTill = new float[Cost.Length];
                        opens = new float[Cost.Length];
                        for (int c = 0; c < Cost.Length; c++) takenFrom[c] = opens[c] = float.MaxValue;
                    }
                    if (p.Under == null) { Under(p.Pos, under); p.Under = under.ToArray(); }
                    if (i == 0)
                    {
                        foreach (int c in p.Under)
                            if (Cost[c] >= 0f) { if (p.To - p.From > 1f && Time.time - p.From < 1f) Look(c); }   // it has just come
                            else if (once.Contains(c))
                            {
                                if (opens[c] == float.MaxValue) { opening.Add(c); opens[c] = p.To; }
                                else opens[c] = Mathf.Max(opens[c], p.To);
                            }
                        continue;
                    }
                    later.Add(p);
                }
            later.Sort((a, b) => a.From.CompareTo(b.From));   // as they come, not as they are listed: the first of a row is the one that shuts a cell
            foreach (Stop p in later)
                foreach (int c in p.Under)
                {
                    if (p.To - p.From > 1f) slots.Add(c);
                    if (takenFrom[c] == float.MaxValue) { taken.Add(c); takenFrom[c] = p.From; takenTill[c] = p.To; }
                    else if (p.From < takenTill[c] + 0.3f) takenTill[c] = Mathf.Max(takenTill[c], p.To);
                }
            if (opening.Count > 0)   // what comes right behind it, or stands beside it, shuts the cell too
            {
                foreach (Stop p in later) foreach (int c in p.Under) if (opens[c] < p.To && p.From < opens[c] + 0.3f) opens[c] = p.To;
                float half = 0.6f + 0.9f * radius;
                foreach (int c in opening)
                {
                    Vector3 q = Pos(c);
                    if (Kitchen.Stations.Exists(s => s.Stops.Count == 0 && s.Deck < 0 && Mathf.Abs(s.Pos.x - q.x) < half && Mathf.Abs(s.Pos.z - q.z) < half && Mathf.Abs(s.Pos.y - q.y) < 0.9f)) opens[c] = float.MaxValue;
                }
            }
            foreach (int c in opened) if (opens[c] == float.MaxValue && Cost[c] < 0f) Look(c);   // it has just gone
        }

        /// <summary>Seconds until sliding counters have come over all of these spots a route gets to; MaxValue: not, as far as is known.</summary>
        internal float Swept(List<int> cells, Field f)
        {
            float last = -1f;
            foreach (int c in cells)
            {
                if (f.Dist[c] == float.MaxValue) continue;
                if (taken.Count == 0 || takenFrom[c] == float.MaxValue) return float.MaxValue;
                last = Mathf.Max(last, Mathf.Max(0f, takenFrom[c] - Time.time));
            }
            return last < 0f ? float.MaxValue : last;
        }

        // open now (then: 0), or at that time, as far as the stations' next places are known
        private bool OpenAt(int c, float then)
        {
            if (then == 0f || c >= WH) return Open(c);
            if (Cost[c] < 0f && (opens == null || opens[c] > then)) return false;
            HashSet<int> shut;
            int key = Mathf.RoundToInt(then / Reel.Step);
            if (!covers.TryGetValue(key, out shut))
            {
                covers[key] = shut = new HashSet<int>();
                foreach (Station s in Kitchen.Stations)
                {
                    Stop at = s.Stops.Find(p => p.From <= then && p.To > then);
                    if (at == null) continue;
                    if (at.Under == null) { Under(at.Pos, under); at.Under = under.ToArray(); }
                    shut.UnionWith(at.Under);
                }
            }
            return !shut.Contains(c);
        }

        private readonly Dictionary<int, HashSet<int>> covers = new Dictionary<int, HashSet<int>>();   // per moment asked about since the last think: the cells stations stand on then

        // shut now, but the counter that stands there leaves within 8 s
        private bool Opens(int c) { return opening.Count > 0 && Cost[c] < 0f && opens[c] < Time.time + 8f; }

        /// <summary>A counter still stands on the route's next cells, about to leave, or a floor is about to rise there.</summary>
        internal bool Shut(List<int> path, int from)
        {
            for (int i = from; i < Mathf.Min(path.Count, from + 3); i++) if (Opens(path[i]) || Rises(path[i])) return true;
            return false;
        }

        // a counter stands there, or on its way through, when a chef who gets there so many seconds from now would still be on it
        private bool Comes(int c, float secs, float stay)
        {
            return taken.Count > 0 && takenFrom[c] < float.MaxValue && takenTill[c] - takenFrom[c] > 1f && Time.time + secs + stay > takenFrom[c] && Time.time + secs < takenTill[c];
        }

        /// <summary>An area that counters shut off now and then, with no station that can't be used from elsewhere: nobody waits there, or goes in just before it is shut.</summary>
        internal bool Closet(int c) { return area != null && c >= 0 && area[c] >= 0 && own[area[c]] == 0; }

        /// <summary>After each scan of the stations and their spots.</summary>
        internal void Closets()
        {
            if (slots.Count == 0) return;
            if (area == null) area = new int[Cost.Length];
            own.Clear();
            for (int n = Areas(area, c => Cost[c] >= 0f && !slots.Contains(c)); n > 0; n--) own.Add(0);
            foreach (Station s in Kitchen.Stations)
            {
                int only = -1;
                foreach (int c in s.Stand) if (area[c] >= 0) only = only == -1 || only == area[c] ? area[c] : -2;
                if (only >= 0 && s.Stops.Count == 0) own[only]++;
            }
        }

        // per cell the area of open cells it is in, or -1; how many there are
        private int Areas(int[] of, System.Predicate<int> open)
        {
            int n = 0;
            for (int c = 0; c < of.Length; c++) of[c] = -1;
            for (int from = 0; from < WH; from++)
            {
                if (of[from] >= 0 || !open(from)) continue;
                queue.Clear();
                queue.Add(from);
                of[from] = n;
                for (int i = 0; i < queue.Count; i++)
                    for (int d = 0; d < 4; d++)
                    {
                        int x = queue[i] % W + DX[d], z = queue[i] / W + DZ[d], c = z * W + x;
                        if (x < 0 || z < 0 || x >= W || z >= Hw || of[c] >= 0 || !open(c) || !Step(queue[i], c)) continue;
                        of[c] = n;
                        queue.Add(c);
                    }
                n++;
            }
            return n;
        }

        private int[] rooms;   // as of the last Rooms,
        private readonly Dictionary<int, Vector2> shuts = new Dictionary<int, Vector2>();   // and per cell counters come over till then: from when to when, the last time

        /// <summary>When the counters that slide next have all come to rest for a while (Time.time); 0: none slides before long, or one goes on soon.</summary>
        internal float Rests()
        {
            float at = 0f;
            foreach (Stop p in later) if (at == 0f || p.From < at + 3f) at = p.From;   // some set off while others still slide: when the last has come
            return Kitchen.Stations.Exists(s => s.Stops.Count > 0 && !s.Stops.Exists(p => p.From <= at && p.To > at + 12f)) ? 0f : at;   // for less it isn't worth standing ready for
        }

        /// <summary>Per cell the room it will be in at that time; -1: a counter stands there.</summary>
        internal int[] Rooms(float then)
        {
            if (rooms == null) rooms = new int[Cost.Length];
            Areas(rooms, c => OpenAt(c, then));
            shuts.Clear();
            foreach (Stop p in later)
                if (p.From <= then) foreach (int c in p.Under)
                {
                    Vector2 s;
                    bool on = shuts.TryGetValue(c, out s) && p.From < s.y + 0.3f;   // else the one that stood there has slid off, and this is the next
                    shuts[c] = new Vector2(on ? s.x : p.From, on ? Mathf.Max(s.y, p.To) : p.To);
                }
            return rooms;
        }

        /// <summary>When counters shut the way to this cell for as long as Rooms says (Time.time). MaxValue: they don't.</summary>
        internal float ShutAt(Field f, int cell)
        {
            float at = float.MaxValue;
            Vector2 s;
            for (int c = cell; c >= 0; c = f.Parent[c]) if (rooms[c] < 0 && shuts.TryGetValue(c, out s)) at = Mathf.Min(at, s.x);
            return at;
        }

        // where floors will meet: a chef walks up and waits
        private void LinkAhead()
        {
            foreach (Meet m in meets) if (m.From > Time.time && m.Until - m.From >= 0.5f) Link(m.A, m.B, m.Until + Exact, m.From);
        }
    }
}
