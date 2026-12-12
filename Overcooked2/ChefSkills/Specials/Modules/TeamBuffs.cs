using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChefSkills.Specials
{
    /// <summary>
    /// Team buffs and timed self-buffs: Rally Cry, Bodyguard, Battery, Buddy System, Frenzy,
    /// Second Wind, Adrenaline, Glass Cannon, Slow Starter, Sneeze Bomb and Lone Wolf.
    ///
    /// Who decides what (everything that changes movement or skill levels is a buff, and every
    /// buff is the same on every machine):
    /// - Rally Cry / Frenzy: OnActivated on every machine (the server's confirmation), no extra messages.
    /// - Sneeze Bomb, Battery: the host picks the targets and tells every machine (own topics).
    /// - Bodyguard, Buddy System, Second Wind, Slow Starter: the host decides from its own view
    ///   (positions, the round timer) and keeps a short buff going with BroadcastBuff.
    /// - Adrenaline / Glass Cannon (knocks, slips, falls): the host sees it happen and broadcasts a buff.
    ///
    /// What players see is drawn on each machine from its own buff state (<see cref="DrawAuras"/>):
    /// a coloured ring under every buffed chef while the buff lasts, and a word when it starts.
    ///
    /// Lone Wolf: every effect here that comes from a teammate (Rally Cry, Bodyguard, Battery,
    /// Buddy System, Sneeze Bomb) skips a Lone Wolf teammate; buffs also go through AddBuffLocal,
    /// which refuses them.
    /// </summary>
    internal sealed class TeamBuffs : ISpecialModule
    {
        // Buffs of our own, so they never merge with another module's in a shared slot and each
        // machine can tell which ring to draw.
        internal const int RallyBuff = 7201;
        internal const int GuardedBuff = 7501;
        internal const int BuddyBuff = 7701;
        internal const int FrenzyBuff = 7901;
        internal const int SecondWindBuff = 8101;
        internal const int AdrenalineBuff = 8201;
        internal const int GlassCannonBuff = 8501;
        internal const int SlowRampBuff = 8601;
        internal const int SlowReadyBuff = 8602;
        // ESCORT's fall cover (its knock and slip cover is Bodyguard's GuardedBuff) and SAFETY ROPE's.
        internal const int EscortBuff = 11901;
        internal const int RopeBuff = 12201;

        private const ushort BatteryTopic = (ushort)((int)Special.Battery * 10);
        private const ushort BatteryChargeTopic = (ushort)((int)Special.Battery * 10 + 1);
        private const ushort SneezeTopic = (ushort)((int)Special.SneezeBomb * 10);

        private const float RallySeconds = 8f;
        private const float RallyStrength = 0.3f;
        private const float BodyguardRange = 6f;
        private const float BuddyRange = 5f;
        private const float BuddyStrength = 0.15f;
        private const float FrenzyHigh = 10f;
        private const float FrenzyCrash = 4f;
        private const float SecondWindSeconds = 60f;
        private const float AdrenalineSeconds = 8f;
        private const float AdrenalineStrength = 0.5f;
        private const float GlassCannonSeconds = 20f;
        private const float SlowStarterSeconds = 45f;
        // Slow Starter: the bonus once warmed up.
        private const int SlowStarterBonus = 1;
        private const float SneezeRange = 4f;
        private const float SneezeSeconds = 2f;
        private const float EscortSeconds = 12f;
        private const float FocusSeconds = 6f;
        // FOCUS: chopping and washing x(1 + this).
        private const float FocusStrength = 1f;
        private const float FocusReach = 2.5f;
        // Battery (with two actives, PASSIVE_LEVELS_PROPOSAL 6.4): a charge takes off at most half
        // the target slot's cooldown, and at most 65% of the trigger's own (taxed) cooldown, itself
        // counted up to 10 s; one charge per holder every 10 s.
        private const float BatteryShare = 0.5f;
        private const float BatteryTriggerShare = 0.65f;
        private const float BatteryTriggerCap = 10f;
        private const float BatteryEvery = 10f;
        // Battery: a trigger whose catalog cooldown is shorter charges nothing (Pocket, Pack Mule).
        private const float BatteryMinCooldown = 5f;
        // Battery: the teammate you face counts first (from your press), within this far and arc.
        private const float BatteryFaceRange = 8f;
        private const float BatteryFaceArc = 60f;
        // One knock often comes as several impacts (dash collisions on consecutive frames).
        private const float KnockDebounce = 0.5f;
        // Host: how often the renewed buffs (guard, buddy) are sent, and how long each lasts.
        private const float AuraSendEvery = 0.35f;
        private const float AuraSendSeconds = 0.9f;
        // Rings: refreshed this often, each lasting a little longer.
        private const float RingEvery = 0.1f;
        private const float RingSeconds = 0.3f;

        private static readonly FieldInfo TimeLimitField = AccessTools.Field(typeof(ServerRoundTimer), "m_timeLimit");

        // Speed buffs Buddy System shares.
        private static readonly int[] SpeedBuffs =
        {
            BuffId.RunSpeed, BuffId.DashSpeed, BuffId.NoDashCooldown, BuffId.MoveBonus, RallyBuff, AdrenalineBuff
        };

        // Ring colours, all different (a mark is keyed by its colour).
        private static readonly Color RallyColour = SpecialFx.ColourOf(Special.RallyCry);
        private static readonly Color GuardColour = Color.Lerp(SpecialFx.ColourOf(Special.Bodyguard), Color.white, 0.45f);
        private static readonly Color BuddyColour = new Color(1f, 0.62f, 0.5f);
        private static readonly Color FrenzyColour = new Color(1f, 0.32f, 0.55f);
        private static readonly Color CrashColour = new Color(0.5f, 0.52f, 0.6f);
        private static readonly Color SecondWindColour = Color.Lerp(SpecialFx.ColourOf(Special.SecondWind), Color.white, 0.35f);
        private static readonly Color AdrenalineColour = new Color(1f, 0.85f, 0.25f);
        private static readonly Color CrackedColour = new Color(0.62f, 0.8f, 0.95f);
        private static readonly Color SlowColour = new Color(0.55f, 0.58f, 0.66f);
        private static readonly Color SneezeColour = SpecialFx.ColourOf(Special.SneezeBomb);
        private static readonly Color IceColour = new Color(0.7f, 0.92f, 1f);
        private static readonly Color EscortColour = SpecialFx.ColourOf(Special.Escort);
        private static readonly Color RopeColour = SpecialFx.ColourOf(Special.SafetyRope);
        private static readonly Color FocusColour = Color.Lerp(SpecialFx.ColourOf(Special.Focus), Color.white, 0.25f);

        // Bodyguard: some chef is guarded on this machine (cheap early-out for the patches).
        internal static bool AnyGuarded;
        // Host: some chef has Adrenaline or Glass Cannon, so knocks matter.
        internal static bool WatchKnocks;
        // A cannon landing nudge is under way (not a knock).
        internal static bool Landing;

        private static readonly Dictionary<ChefState, bool> WasRespawning = new Dictionary<ChefState, bool>();
        private static readonly Dictionary<ChefState, float> LastKnock = new Dictionary<ChefState, float>();
        private static readonly Dictionary<ChefState, float[]> SeenBuffs = new Dictionary<ChefState, float[]>();
        private static readonly List<KeyValuePair<ChefState, int>> Grants = new List<KeyValuePair<ChefState, int>>();
        // Host: Battery chefs holding a charge nobody could use yet.
        private static readonly HashSet<ChefState> BatteryCharged = new HashSet<ChefState>();
        // Host: what a kept charge is worth (its trigger's capped share), and when each holder may charge again.
        private static readonly Dictionary<ChefState, float> BatteryStored = new Dictionary<ChefState, float>();
        private static readonly Dictionary<ChefState, float> BatteryNext = new Dictionary<ChefState, float>();
        // Bodyguard "BLOCKED!" words (instance ID -> unscaled time), so one knock shows one word.
        private static readonly Dictionary<int, float> LastBlocked = new Dictionary<int, float>();
        // Which of the buffs below each chef had last frame (this machine), to say when one starts or ends.
        private static readonly Dictionary<ChefState, int> LastFlags = new Dictionary<ChefState, int>();
        private const int FlagRally = 1, FlagAdrenaline = 2, FlagWind = 4, FlagCrash = 8, FlagCracked = 16, FlagSlow = 32, FlagRope = 64;
        private static readonly Dictionary<PlayerPhysicsSurfaceProperties, PlayerPhysicsSurfaceProperties> NoSlip =
            new Dictionary<PlayerPhysicsSurfaceProperties, PlayerPhysicsSurfaceProperties>();

        private static ServerKitchenFlowControllerBase s_flow;
        private static float s_nextFlowSearch;
        private static float s_nextSecondWind;
        private static float s_nextAuraSend;
        private static float s_nextSlowSend;
        private static float s_nextRing;
        // Host: seconds the round timer has actually run (Slow Starter).
        private static float s_roundElapsed;
        private static float s_lastTimerValue;

        public void Register()
        {
            SpecialRuntime.RegisterActive(Special.RallyCry, new ActiveHandler
            {
                Execute = delegate(ChefState state) { return true; },
                OnActivated = RallyActivated,
                Duration = RallySeconds
            });
            SpecialRuntime.RegisterActive(Special.Frenzy, new ActiveHandler
            {
                Execute = delegate(ChefState state) { return true; },
                OnActivated = FrenzyActivated,
                Duration = FrenzyHigh + FrenzyCrash
            });
            SpecialRuntime.RegisterActive(Special.SneezeBomb, new ActiveHandler
            {
                // The freeze lands after the wind-up (see SneezeExecute); the HUD ring counts from the cast.
                Execute = SneezeExecute, Duration = Telegraph.Hostile + SneezeSeconds
            });
            SpecialRuntime.RegisterActive(Special.Escort, new ActiveHandler
            {
                Execute = EscortExecute, Targets = TeleportSpecials.MateTargets, Duration = EscortSeconds
            });
            SpecialRuntime.RegisterActive(Special.Focus, new ActiveHandler
            {
                Execute = FocusExecute, OnActivated = FocusActivated, Duration = FocusSeconds
            });
            SpecialRuntime.LevelBonusProviders.Add(LevelBonus);
            SpecialRuntime.RunSpeedModifiers.Add(RunModifier);
            SpecialRuntime.DashCooldownModifiers.Add(DashCooldownModifier);
            SpecialRuntime.Tick += OnTick;
            SpecialRuntime.LevelStarted += Reset;
            SpecialRuntime.LevelEnded += Reset;
            SpecialRuntime.Activated += OnAnyActivated;
            SpecialNet.Register(BatteryTopic, OnBattery);
            SpecialNet.Register(BatteryChargeTopic, OnBatteryCharge);
            SpecialNet.Register(SneezeTopic, OnSneeze);
        }

        private static void Reset()
        {
            AnyGuarded = false;
            WatchKnocks = false;
            Landing = false;
            WasRespawning.Clear();
            LastKnock.Clear();
            SeenBuffs.Clear();
            Grants.Clear();
            BatteryCharged.Clear();
            BatteryStored.Clear();
            BatteryNext.Clear();
            LastBlocked.Clear();
            LastFlags.Clear();
            foreach (PlayerPhysicsSurfaceProperties copy in NoSlip.Values)
                if (copy != null) Object.Destroy(copy);
            NoSlip.Clear();
            s_flow = null;
            s_nextFlowSearch = 0f;
            s_nextSecondWind = 0f;
            s_nextAuraSend = 0f;
            s_nextSlowSend = 0f;
            s_nextRing = 0f;
            s_roundElapsed = 0f;
            s_lastTimerValue = -1f;
            s_boards = null;
            s_sinks = null;
            s_guns = null;
            s_stationsAt = -100f;
        }

        // --- helpers ----------------------------------------------------------------------------

        /// <summary>Can an effect from <paramref name="source"/> reach <paramref name="target"/> (Lone Wolf)?</summary>
        internal static bool Affects(ChefState source, ChefState target)
        {
            if (target == null) return false;
            if (source == null || source == target || source.Team != target.Team) return true;
            return !target.Has(Special.LoneWolf);
        }

        private static bool Respawning(ChefState chef)
        {
            return chef.Controls != null && chef.Controls.m_bRespawning;
        }

        private static float FlatSqrDistance(Vector3 a, Vector3 b)
        {
            Vector3 offset = a - b;
            offset.y = 0f;
            return offset.sqrMagnitude;
        }

        private static ChefState NearestTeammate(ChefState chef, float range)
        {
            ChefState best = null;
            float bestDistance = range * range;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState other = chefs[i];
                if (other == chef || other.Chef == null || other.Team != chef.Team || Respawning(other)) continue;
                float distance = FlatSqrDistance(chef.Position, other.Position);
                if (distance < bestDistance)
                {
                    best = other;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static float BuffUntil(ChefState chef, int buff)
        {
            Buff value;
            return chef.Buffs.TryGetValue(buff, out value) && value.Until > SpecialRuntime.Now ? value.Until : 0f;
        }

        internal static bool IsGuarded(GameObject chef)
        {
            if (!AnyGuarded || chef == null || !SpecialRuntime.InLevel) return false;
            ChefState state = SpecialRuntime.StateOf(chef);
            return state != null && SpecialRuntime.HasBuff(state, GuardedBuff);
        }

        /// <summary>
        /// Bodyguard: "BLOCKED!" over a chef whose knock was stopped, once per knock. Knocks run on
        /// the host and the chef's owner only, so the host shows it to every machine.
        /// </summary>
        internal static void ShowBlocked(GameObject chef)
        {
            if (chef == null || !SpecialNet.IsServer) return;
            int key = chef.GetInstanceID();
            float last;
            if (LastBlocked.TryGetValue(key, out last) && Time.unscaledTime - last < 0.8f) return;
            LastBlocked[key] = Time.unscaledTime;
            SpecialFx.TextAll(chef, Lang.Both("BLOCKED!", "CHẶN!"), Special.Bodyguard);
            SpecialFx.BurstAll(chef.transform.position, Special.Bodyguard);
        }

        // --- what movement and skills read (every machine) --------------------------------------

        private static int LevelBonus(ChefState state, Skill skill)
        {
            int bonus = 0;
            float now = SpecialRuntime.Now;
            Buff frenzy;
            if (state.Buffs.TryGetValue(FrenzyBuff, out frenzy) && frenzy.Until > now)
                bonus += frenzy.Until - now > FrenzyCrash ? 2 : -1;
            if (state.Has(Special.GlassCannon))
                bonus += SpecialRuntime.HasBuff(state, GlassCannonBuff) ? -1 : 1;
            if (state.Has(Special.SlowStarter))
                bonus += SpecialRuntime.HasBuff(state, SlowReadyBuff) ? SlowStarterBonus : -1;
            if (SpecialRuntime.HasBuff(state, SecondWindBuff))
                bonus += skill == Skill.Running || skill == Skill.Dashing ? 3 : 1;
            return bonus;
        }

        private static float RunModifier(ChefState state)
        {
            if (state.Buffs.Count == 0) return 1f;
            return 1f + SpecialRuntime.BuffStrength(state, RallyBuff) + SpecialRuntime.BuffStrength(state, AdrenalineBuff) +
                SpecialRuntime.BuffStrength(state, BuddyBuff);
        }

        private static float DashCooldownModifier(ChefState state)
        {
            // Adrenaline: the dash recharges at once.
            return state.Buffs.Count != 0 && SpecialRuntime.HasBuff(state, AdrenalineBuff) ? 0f : 1f;
        }

        // --- Rally Cry, Frenzy (every machine, on the server's confirmation) ---------------------

        private static void RallyActivated(ChefState state)
        {
            SpecialRuntime.AddBuffLocal(state, RallyBuff, RallySeconds, RallyStrength, state);
            SpecialFx.Burst(state.Position, RallyColour, 3.5f, 0.7f);
            foreach (ChefState mate in SpecialRuntime.Teammates(state))
            {
                if (mate.Chef == null || !Affects(state, mate)) continue;
                SpecialRuntime.AddBuffLocal(mate, RallyBuff, RallySeconds, RallyStrength, state);
                SpecialFx.Beam(state.Position, mate.Position, RallyColour, 0.6f);
            }
        }

        private static void FrenzyActivated(ChefState state)
        {
            // One buff: +2 while more than FrenzyCrash seconds are left, -1 after (see LevelBonus).
            SpecialRuntime.AddBuffLocal(state, FrenzyBuff, FrenzyHigh + FrenzyCrash, 1f, state);
        }

        // --- Escort (host decides, the buffs go to every machine) ---------------------------------

        /// <summary>
        /// Host: the chosen teammate gets Bodyguard's own guard buff for 12 s (no knocks or slips,
        /// blocked on every machine by the same patches) and the fall cover TeleportSpecials reads.
        /// </summary>
        private static bool EscortExecute(ChefState state)
        {
            string refusal;
            ChefState mate = TeleportSpecials.PickTeammate(state, state.RequestPosition, state.RequestForward, null, out refusal);
            if (mate == null) return state.Refuse(refusal);
            SpecialRuntime.BroadcastBuff(mate, GuardedBuff, EscortSeconds, 1f, state);
            SpecialRuntime.BroadcastBuff(mate, EscortBuff, EscortSeconds, 1f, state);
            SpecialFx.BeamAll(state.Position, mate.Position, Special.Escort, 0.6f);
            SpecialFx.BurstAll(mate.Position, Special.Escort);
            SpecialFx.MarkAll(mate.Chef, Special.Escort, 1.2f, null);
            SpecialFx.TextAll(mate.Chef, Lang.BothF("{0}! {1}s", "{0}! {1}s", SpecialFx.NamePart(Special.Escort),
                Mathf.RoundToInt(EscortSeconds).ToString()), Special.Escort);
            return true;
        }

        // --- Focus --------------------------------------------------------------------------------

        private static ServerWorkstation[] s_boards;
        private static ServerWashingStation[] s_sinks;
        private static ServerWaterGunSpray[] s_guns;
        private static float s_stationsAt = -100f;

        /// <summary>Host: only next to a board, sink or water gun (it would do nothing anywhere else).</summary>
        private static bool FocusExecute(ChefState state)
        {
            if (Respawning(state)) return state.Refuse(Lang.Both("RESPAWNING", "ĐANG HỒI SINH"));
            float now = SpecialRuntime.Now;
            if (s_boards == null || s_sinks == null || s_guns == null || now - s_stationsAt > 5f)
            {
                s_boards = Object.FindObjectsOfType<ServerWorkstation>();
                s_sinks = Object.FindObjectsOfType<ServerWashingStation>();
                s_guns = Object.FindObjectsOfType<ServerWaterGunSpray>();
                s_stationsAt = now;
            }
            Vector3 at = state.RequestPosition.sqrMagnitude > 1e-4f ? state.RequestPosition : state.Position;
            float reach = FocusReach * FocusReach;
            bool near = false;
            for (int i = 0; i < s_boards.Length && !near; i++)
                near = s_boards[i] != null && s_boards[i].isActiveAndEnabled && FlatSqrDistance(s_boards[i].transform.position, at) <= reach;
            for (int i = 0; i < s_sinks.Length && !near; i++)
                near = s_sinks[i] != null && s_sinks[i].isActiveAndEnabled && FlatSqrDistance(s_sinks[i].transform.position, at) <= reach;
            // A water gun in hand (or within reach) washes with it.
            for (int i = 0; i < s_guns.Length && !near; i++)
                near = s_guns[i] != null && s_guns[i].isActiveAndEnabled && FlatSqrDistance(s_guns[i].transform.position, at) <= reach;
            if (!near) return state.Refuse(Lang.Both("NO BOARD, SINK OR WATER GUN NEAR", "KHÔNG CÓ THỚT, BỒN RỬA HAY SÚNG NƯỚC GẦN ĐÂY"));
            return true;
        }

        /// <summary>
        /// Every machine, on the host's confirmation: the work-speed buff. Chopping and washing run
        /// on every machine (the bars) and on the host (the real progress), and all of them read it
        /// through Skills.Multiplier, so they stay in step.
        /// </summary>
        private static void FocusActivated(ChefState state)
        {
            SpecialRuntime.AddBuffLocal(state, BuffId.WorkSpeed, FocusSeconds, FocusStrength, state);
        }

        // --- Sneeze Bomb ------------------------------------------------------------------------

        /// <summary>
        /// Host: a wind-up first ("AH... AH...": a 4 m ring filling up around where the sneezer
        /// stood, a warning over every chef inside), then the sneeze. Who is hit is decided when it
        /// goes off, so stepping out of the ring dodges it. Victims aren't frozen during the wind-up.
        /// </summary>
        private static bool SneezeExecute(ChefState state)
        {
            // Where the sneezer's own machine had it at the press (the host's view lags).
            Vector3 centre = state.RequestPosition;
            if (Sneeze(state, centre, false) == 0)
            {
                int range = Mathf.RoundToInt(SneezeRange);
                return state.Refuse(Lang.BothF("NOBODY WITHIN {0} M", "KHÔNG CÓ AI TRONG {0} M", range.ToString()));
            }
            Telegraph.WarnArea(state, centre, SneezeRange, Special.SneezeBomb, Telegraph.Hostile, Lang.Both("AH... AH...", "HẮT... HẮT..."));
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
                if (InSneeze(state, chefs[i], centre))
                    SpecialFx.ChargeAll(chefs[i].Chef, Special.SneezeBomb, Telegraph.Hostile, Telegraph.Incoming);
            Telegraph.Schedule(state, Special.SneezeBomb, Telegraph.Hostile,
                delegate { return Respawning(state) || Sneeze(state, centre, false) == 0 ? Telegraph.Missed : null; },
                delegate
                {
                    SpecialFx.BurstAll(centre, SneezeColour, SneezeRange, 0.6f);
                    SpecialFx.TextAll(state.Chef, Lang.Both("ACHOO!", "HẮT XÌ!"), Special.SneezeBomb);
                    Sneeze(state, centre, true);
                });
            return true;
        }

        private static bool InSneeze(ChefState state, ChefState other, Vector3 centre)
        {
            return other != state && other.Chef != null && other.Chef.activeInHierarchy && !Respawning(other) && Affects(state, other) &&
                FlatSqrDistance(centre, other.Position) <= SneezeRange * SneezeRange;
        }

        /// <summary>Host: how many chefs a sneeze at <paramref name="centre"/> hits now; with <paramref name="apply"/>, hits them.</summary>
        private static int Sneeze(ChefState state, Vector3 centre, bool apply)
        {
            int hit = 0;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState other = chefs[i];
                if (!InSneeze(state, other, centre)) continue;
                hit++;
                if (!apply) continue;
                DropHeld(other);
                if (other.Id == 0) ApplySneeze(other, state, SneezeSeconds);
                else SpecialNet.SendToAll(new SpecialMessage { Topic = SneezeTopic, Chef = other.Id, D = state.Id, A = SneezeSeconds });
            }
            return hit;
        }

        /// <summary>Host: a sneezed-on chef drops what it holds (the game's own drop, as Clumsy does).</summary>
        private static void DropHeld(ChefState victim)
        {
            try
            {
                ServerPlayerAttachmentCarrier carrier = victim.Chef.GetComponent<ServerPlayerAttachmentCarrier>();
                GameObject item = carrier != null ? carrier.InspectCarriedItem() : null;
                if (item == null) return;
                carrier.TakeItem();
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("SneezeBomb.Drop", error);
            }
        }

        private static void OnSneeze(SpecialMessage message)
        {
            ApplySneeze(SpecialRuntime.StateById(message.Chef), SpecialRuntime.StateById((uint)message.D),
                message.A > 0f ? message.A : SneezeSeconds);
        }

        private static void ApplySneeze(ChefState target, ChefState source, float seconds)
        {
            if (target == null || !Affects(source, target)) return;
            // An opponent's sneeze still reaches a Lone Wolf (AddBuffLocal refuses any other
            // chef's buff on one), so only a teammate is named as the source.
            ChefState from = source != null && source.Team == target.Team ? source : null;
            SpecialRuntime.AddBuffLocal(target, BuffId.Frozen, seconds, 1f, from);
            if (target.Chef == null) return;
            // The status: the special's icon and word for as long as it lasts, an icy ring and burst (frozen).
            SpecialFx.Mark(target.Chef, Special.SneezeBomb, seconds, Lang.F("ACHOO! FROZEN {0}s", "HẮT XÌ! ĐỨNG HÌNH {0}s", Mathf.RoundToInt(seconds)));
            SpecialFx.Mark(target.Chef, IceColour, seconds, null, 0.55f);
            SpecialFx.Burst(target.Position, IceColour, 1.2f, 0.45f, 6);
            if (source != null && source.Chef != null)
                SpecialFx.Beam(source.Position, target.Position, SneezeColour, 0.4f);
            // The game's own bump puff and sound, at the head.
            try
            {
                ClientPlayerControlsImpl_Default impl = target.Chef.GetComponent<ClientPlayerControlsImpl_Default>();
                if (impl != null) impl.DoImpactEffect(Vector3.up);
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("SneezeBomb.Effect", error);
            }
        }

        // --- Battery ----------------------------------------------------------------------------

        /// <summary>
        /// The mate's active slot waiting longest (-1 if none is): not "once per level" actives
        /// (Spare Pan), as half of forever is still forever.
        /// </summary>
        private static int RechargeableSlot(ChefState mate, float now)
        {
            if (mate.Chef == null) return -1;
            int best = -1;
            float longest = 1f;
            for (int slot = 0; slot < mate.Timing.Length; slot++)
            {
                ActiveTimer timing = mate.Timing[slot];
                if (mate.ActiveAt(slot) == Special.None || timing.CooldownTotal <= 0f || timing.CooldownTotal > 600f) continue;
                float left = timing.CooldownUntil - now;
                if (left <= longest) continue;
                longest = left;
                best = slot;
            }
            return best;
        }

        /// <summary>
        /// What a charge from this trigger can be worth at most: 65% of the trigger's cooldown as
        /// used (with the second-active tax), counted up to 10 s. 0 when the trigger can't charge
        /// (a catalog cooldown under 5 s: Pocket, Pack Mule would recycle a big active off a near-free press).
        /// </summary>
        private static float TriggerShare(ChefState holder, Special trigger)
        {
            SpecialInfo info = SpecialCatalog.Info(trigger);
            if (info == null || info.Cooldown < BatteryMinCooldown) return 0f;
            ActiveTimer timing = holder.TimingOf(trigger);
            float used = timing != null && timing.CooldownTotal > 0f ? timing.CooldownTotal : info.Cooldown;
            // A use that set only a short pause (Recall planting its flag) isn't a real use yet:
            // it charges nothing and leaves the 10 s window for the return.
            if (used < BatteryMinCooldown) return 0f;
            return BatteryTriggerShare * Mathf.Min(used, BatteryTriggerCap);
        }

        /// <summary>Can a charge from <paramref name="holder"/> go to <paramref name="mate"/> (not the holder's own other chef)?</summary>
        private static bool BatteryReaches(ChefState holder, ChefState mate)
        {
            return Affects(holder, mate) && !SpecialRuntime.SamePlayer(holder, mate);
        }

        /// <summary>
        /// Host, after any active is confirmed. A Battery chef's active (5 s+ cooldown) charges a
        /// teammate's, at most once every 10 s: the one it faced at the press if that one is
        /// recharging, else the one with the longest wait, on the teammate's slot waiting longest.
        /// If nobody is recharging the charge is kept and goes to the next teammate who uses
        /// theirs. Never to the holder's own other chef (a player alone).
        /// </summary>
        private static void OnAnyActivated(ChefState state, Special special)
        {
            if (!SpecialNet.IsServer || !SpecialRuntime.AnyHas(Special.Battery)) return;
            float now = SpecialRuntime.Now;

            // A teammate just used theirs: a kept charge goes to them.
            if (BatteryCharged.Count > 0 && RechargeableSlot(state, now) >= 0)
            {
                foreach (ChefState holder in SpecialRuntime.Teammates(state))
                {
                    float stored;
                    if (!BatteryCharged.Contains(holder) || !BatteryReaches(holder, state) || !BatteryStored.TryGetValue(holder, out stored)) continue;
                    SendBattery(holder, state, stored);
                    SetCharge(holder, false);
                    break;
                }
            }

            if (!state.Has(Special.Battery)) return;
            float share = TriggerShare(state, special);
            float next;
            if (share <= 0f || (BatteryNext.TryGetValue(state, out next) && now < next)) return;
            ChefState best = null;
            float bestScore = float.MinValue;
            bool anyReachable = false;
            Vector3 from = state.RequestPosition, facing = state.RequestForward;
            facing.y = 0f;
            foreach (ChefState mate in SpecialRuntime.Teammates(state))
            {
                if (mate.Chef == null || !BatteryReaches(state, mate)) continue;
                anyReachable = true;
                int slot = RechargeableSlot(mate, now);
                if (slot < 0) continue;
                Vector3 offset = mate.Position - from;
                offset.y = 0f;
                float score = mate.Timing[slot].CooldownUntil - now;
                if (offset.magnitude <= BatteryFaceRange && offset.sqrMagnitude > 0.0001f && facing.sqrMagnitude > 0.0001f &&
                    Vector3.Angle(facing, offset) <= BatteryFaceArc)
                    score += 10000f - offset.magnitude;
                if (score > bestScore)
                {
                    best = mate;
                    bestScore = score;
                }
            }
            // Nobody recharging: kept only if someone could ever take it, and only one at a time.
            if (best == null && (!anyReachable || BatteryCharged.Contains(state))) return;
            BatteryNext[state] = now + BatteryEvery;
            SendRecharge(state);
            if (best != null) SendBattery(state, best, share);
            else
            {
                BatteryStored[state] = share;
                SetCharge(state, true);
            }
        }

        /// <summary>Host: the charge comes off the target's slot waiting longest, at most half that slot's cooldown.</summary>
        private static void SendBattery(ChefState holder, ChefState target, float share)
        {
            int slot = RechargeableSlot(target, SpecialRuntime.Now);
            if (slot < 0) return;
            ActiveTimer timing = target.Timing[slot];
            float left = timing.CooldownUntil - SpecialRuntime.Now;
            float amount = Mathf.Min(left, Mathf.Min(timing.CooldownTotal * BatteryShare, share));
            if (amount <= 0f) return;
            Special special = target.ActiveAt(slot);
            var message = new SpecialMessage { Topic = BatteryTopic, Chef = target.Id, D = holder.Id, A = amount, I = (int)special };
            if (target.Id == 0) ApplyBattery(target, holder, special, amount);
            else SpecialNet.SendToAll(message);
        }

        /// <summary>Every machine: the holder's Battery icon shows its 10 s recharge.</summary>
        private static void SendRecharge(ChefState holder)
        {
            if (holder.Id == 0) holder.SetTimer(Special.Battery, SpecialRuntime.Now + BatteryEvery, BatteryEvery);
            else SpecialNet.SendToAll(new SpecialMessage { Topic = BatteryChargeTopic, Chef = holder.Id, I = -1 });
        }

        private static void OnBattery(SpecialMessage message)
        {
            ApplyBattery(SpecialRuntime.StateById(message.Chef), SpecialRuntime.StateById((uint)message.D), (Special)message.I, message.A);
        }

        /// <summary>Every machine: the same number of seconds comes off that active's cooldown.</summary>
        private static void ApplyBattery(ChefState target, ChefState holder, Special special, float seconds)
        {
            if (target == null || seconds <= 0f) return;
            SpecialRuntime.ShortenCooldownLocal(target, special, seconds);
            if (target.Chef == null) return;
            Color colour = SpecialFx.ColourOf(Special.Battery);
            if (holder != null && holder.Chef != null) SpecialFx.Beam(holder.Position, target.Position, colour, 0.8f);
            Received(target.Chef, Special.Battery, Lang.F("CHARGED -{0}s", "ĐƯỢC SẠC -{0}s", Mathf.RoundToInt(seconds)));
        }

        private static void SetCharge(ChefState holder, bool charged)
        {
            if (charged) BatteryCharged.Add(holder);
            else BatteryCharged.Remove(holder);
            if (holder.Id == 0) holder.SetCount(Special.Battery, charged ? 1 : 0);
            else SpecialNet.SendToAll(new SpecialMessage { Topic = BatteryChargeTopic, Chef = holder.Id, I = charged ? 1 : 0 });
        }

        private static void OnBatteryCharge(SpecialMessage message)
        {
            ChefState holder = SpecialRuntime.StateById(message.Chef);
            if (holder == null) return;
            if (message.I < 0)
            {
                holder.SetTimer(Special.Battery, SpecialRuntime.Now + BatteryEvery, BatteryEvery);
                return;
            }
            holder.SetCount(Special.Battery, message.I);
            if (message.I > 0 && holder.Chef != null)
                SpecialFx.Text(holder.Chef, Lang.T("CHARGE STORED", "ĐÃ TÍCH ĐIỆN"), SpecialFx.ColourOf(Special.Battery));
        }

        // --- every frame ------------------------------------------------------------------------

        private static void OnTick(float deltaTime)
        {
            if (SpecialNet.IsServer)
            {
                WatchRespawns();
                SendAuras();
                ShareBuddyBuffs();
                UpdateSecondWind();
                UpdateSlowStarter(deltaTime);
            }
            else WatchKnocks = false;
            DrawAuras();
        }

        /// <summary>
        /// Host: Bodyguard and Buddy System, from the host's view of where everyone is. A short buff
        /// is renewed while it holds, so every machine agrees who is guarded or buddied.
        /// </summary>
        private static void SendAuras()
        {
            if (SpecialRuntime.Now < s_nextAuraSend) return;
            s_nextAuraSend = SpecialRuntime.Now + AuraSendEvery;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState chef = chefs[i];
                if (chef.Chef == null || Respawning(chef)) continue;
                if (chef.Has(Special.Bodyguard))
                {
                    for (int j = 0; j < chefs.Count; j++)
                    {
                        ChefState mate = chefs[j];
                        if (mate == chef || mate.Chef == null || mate.Team != chef.Team || !Affects(chef, mate)) continue;
                        if (FlatSqrDistance(chef.Position, mate.Position) > BodyguardRange * BodyguardRange) continue;
                        SpecialRuntime.BroadcastBuff(mate, GuardedBuff, AuraSendSeconds, 1f, chef);
                    }
                }
                if (chef.Has(Special.BuddySystem))
                {
                    ChefState partner = NearestTeammate(chef, BuddyRange);
                    if (partner == null) continue;
                    SpecialRuntime.BroadcastBuff(chef, BuddyBuff, AuraSendSeconds, BuddyStrength, chef);
                    if (Affects(chef, partner))
                        SpecialRuntime.BroadcastBuff(partner, BuddyBuff, AuraSendSeconds, BuddyStrength, chef);
                }
            }
        }

        /// <summary>Host: falls (Glass Cannon) and respawns (Adrenaline), from PlayerControls.m_bRespawning.</summary>
        private static void WatchRespawns()
        {
            bool watch = false;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState chef = chefs[i];
                if (!chef.Has(Special.Adrenaline) && !chef.Has(Special.GlassCannon)) continue;
                watch = true;
                if (chef.Controls == null) continue;
                bool now = chef.Controls.m_bRespawning;
                bool before;
                WasRespawning.TryGetValue(chef, out before);
                if (now == before) continue;
                WasRespawning[chef] = now;
                if (now)
                {
                    if (chef.Has(Special.GlassCannon))
                        SpecialRuntime.BroadcastBuff(chef, GlassCannonBuff, GlassCannonSeconds, 1f, chef);
                }
                else if (chef.Has(Special.Adrenaline))
                    SpecialRuntime.BroadcastBuff(chef, AdrenalineBuff, AdrenalineSeconds, AdrenalineStrength, chef);
            }
            WatchKnocks = watch;
        }

        /// <summary>
        /// Host: <paramref name="team"/> let an order expire or handed in a wrong dish: cracks
        /// every Glass Cannon and fires every Adrenaline on that team.
        /// </summary>
        internal static void OnTeamMistake(TeamID team)
        {
            if (!SpecialNet.IsServer) return;
            if (!SpecialRuntime.AnyHas(Special.GlassCannon) && !SpecialRuntime.AnyHas(Special.Adrenaline)) return;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState chef = chefs[i];
                if (chef.Team != team) continue;
                if (chef.Has(Special.GlassCannon))
                    SpecialRuntime.BroadcastBuff(chef, GlassCannonBuff, GlassCannonSeconds, 1f, chef);
                if (chef.Has(Special.Adrenaline))
                    SpecialRuntime.BroadcastBuff(chef, AdrenalineBuff, AdrenalineSeconds, AdrenalineStrength, chef);
            }
        }

        /// <summary>Host: a chef was knocked back or slipped (Adrenaline, Glass Cannon).</summary>
        internal static void OnKnocked(ChefState chef)
        {
            if (chef == null || !SpecialNet.IsServer) return;
            bool adrenaline = chef.Has(Special.Adrenaline), glass = chef.Has(Special.GlassCannon);
            if (!adrenaline && !glass) return;
            float last;
            if (LastKnock.TryGetValue(chef, out last) && SpecialRuntime.Now - last < KnockDebounce) return;
            LastKnock[chef] = SpecialRuntime.Now;
            if (adrenaline) SpecialRuntime.BroadcastBuff(chef, AdrenalineBuff, AdrenalineSeconds, AdrenalineStrength, chef);
            if (glass) SpecialRuntime.BroadcastBuff(chef, GlassCannonBuff, GlassCannonSeconds, 1f, chef);
        }

        /// <summary>
        /// Host: Buddy System's sharing. Watches every chef's speed buffs; when one starts or is
        /// extended on a chef, the same buff (time left, strength) goes to that chef's buddy
        /// partners. What it gives is recorded at once (BroadcastBuff applies on the host
        /// synchronously), so a shared buff is never seen as new and passed back or on.
        /// </summary>
        private static void ShareBuddyBuffs()
        {
            if (!SpecialRuntime.AnyHas(Special.BuddySystem)) return;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState chef = chefs[i];
                float[] seen;
                bool fresh = !SeenBuffs.TryGetValue(chef, out seen);
                if (fresh)
                {
                    seen = new float[SpeedBuffs.Length];
                    SeenBuffs[chef] = seen;
                }
                for (int k = 0; k < SpeedBuffs.Length; k++)
                {
                    float until = BuffUntil(chef, SpeedBuffs[k]);
                    if (!fresh && until > seen[k] + 0.01f) Grants.Add(new KeyValuePair<ChefState, int>(chef, k));
                    seen[k] = until;
                }
            }
            if (Grants.Count == 0) return;

            for (int g = 0; g < Grants.Count; g++)
            {
                ChefState chef = Grants[g].Key;
                int k = Grants[g].Value;
                if (chef.Chef == null) continue;
                // Your buddy is the teammate nearest you within range; you are the buddy of anyone
                // with Buddy System whose nearest teammate in range is you ("and vice versa").
                ChefState partner = chef.Has(Special.BuddySystem) ? NearestTeammate(chef, BuddyRange) : null;
                if (partner != null) Share(chef, partner, k);
                for (int i = 0; i < chefs.Count; i++)
                {
                    ChefState other = chefs[i];
                    if (other == chef || other == partner || other.Chef == null || other.Team != chef.Team) continue;
                    if (other.Has(Special.BuddySystem) && NearestTeammate(other, BuddyRange) == chef) Share(chef, other, k);
                }
            }
            Grants.Clear();
        }

        private static void Share(ChefState from, ChefState to, int index)
        {
            int id = SpeedBuffs[index];
            Buff buff;
            if (!from.Buffs.TryGetValue(id, out buff)) return;
            float left = buff.Until - SpecialRuntime.Now;
            if (left <= 0.05f || !Affects(from, to)) return;
            // Already has it at least as long (a Rally Cry both got): nothing to send.
            if (BuffUntil(to, id) >= buff.Until - 0.05f) return;
            SpecialRuntime.BroadcastBuff(to, id, left, buff.Strength, from);
            float[] seen;
            if (SeenBuffs.TryGetValue(to, out seen)) seen[index] = BuffUntil(to, id);
            if (to.Chef != null && from.Chef != null) SpecialFx.BeamAll(from.Position, to.Position, Special.BuddySystem, 0.6f);
        }

        /// <summary>
        /// Host: Second Wind. While the round timer shows 60 s or less, keeps a short buff going on
        /// every Second Wind chef (renewed twice a second), so added time or a pause is followed.
        /// </summary>
        private static void UpdateSecondWind()
        {
            if (SpecialRuntime.Now < s_nextSecondWind) return;
            s_nextSecondWind = SpecialRuntime.Now + 0.5f;
            if (!SpecialRuntime.AnyHas(Special.SecondWind)) return;
            float left = TimeLeft();
            if (left <= 0f || left > SecondWindSeconds) return;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
                if (chefs[i].Has(Special.SecondWind))
                    SpecialRuntime.BroadcastBuff(chefs[i], SecondWindBuff, 1.5f, 1f, chefs[i]);
        }

        /// <summary>
        /// Host: Slow Starter. Counts the seconds the round timer has run (not the intro); while
        /// under 45 a ramp buff carries the time left (for the players' icons), after that a
        /// level-long buff gives the +1, so every machine switches at the same moment.
        /// </summary>
        private static void UpdateSlowStarter(float deltaTime)
        {
            if (!SpecialRuntime.AnyHas(Special.SlowStarter)) return;
            IServerRoundTimer timer = RoundTimer();
            if (timer == null) s_roundElapsed += deltaTime;
            else
            {
                float value = timer.TimeElapsed;
                if (s_lastTimerValue >= 0f)
                {
                    float step = timer is ServerModifiableRoundTimer ? s_lastTimerValue - value : value - s_lastTimerValue;
                    // Time added to the clock (or a reset) isn't time played.
                    if (step > 0f && step < 1f) s_roundElapsed += step;
                }
                s_lastTimerValue = value;
            }

            if (SpecialRuntime.Now < s_nextSlowSend) return;
            bool ready = s_roundElapsed >= SlowStarterSeconds;
            // While ramping, often (a short last ramp); once ready, now and then in case a chef was missed.
            s_nextSlowSend = SpecialRuntime.Now + (ready ? 5f : 1f);
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState chef = chefs[i];
                if (!chef.Has(Special.SlowStarter)) continue;
                if (ready) SpecialRuntime.BroadcastBuff(chef, SlowReadyBuff, 100000f, 1f, chef);
                else
                {
                    float left = SlowStarterSeconds - s_roundElapsed;
                    SpecialRuntime.BroadcastBuff(chef, SlowRampBuff, left, 1f, chef);
                    // The last stretch is shorter than the next send: be ready on time.
                    if (left < 1f) s_nextSlowSend = SpecialRuntime.Now + Mathf.Max(0.1f, left);
                }
            }
        }

        private static IServerRoundTimer RoundTimer()
        {
            if (s_flow == null)
            {
                if (Time.unscaledTime < s_nextFlowSearch) return null;
                s_nextFlowSearch = Time.unscaledTime + 1f;
                s_flow = Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
                if (s_flow == null) return null;
            }
            return s_flow.RoundTimer;
        }

        /// <summary>Host: seconds left on the level's round timer; negative if there is none.</summary>
        private static float TimeLeft()
        {
            IServerRoundTimer timer = RoundTimer();
            if (timer == null) return -1f;
            // Counts down from the limit (levels that add time).
            if (timer is ServerModifiableRoundTimer) return timer.TimeElapsed;
            ServerRoundTimer fixedTimer = timer as ServerRoundTimer;
            if (fixedTimer == null || TimeLimitField == null) return -1f; // unlimited
            float limit = (float)TimeLimitField.GetValue(fixedTimer);
            return limit > 0f ? limit - timer.TimeElapsed : -1f;
        }

        // --- what players see (every machine, from its own buff state) --------------------------

        /// <summary>
        /// Every machine: a ring under each chef for each of this module's buffs it has, a word when
        /// one starts, and the local players' skill-bar timers and lines.
        /// </summary>
        private static void DrawAuras()
        {
            bool ring = Time.unscaledTime >= s_nextRing;
            if (ring) s_nextRing = Time.unscaledTime + RingEvery;
            bool anyGuarded = false;
            float now = SpecialRuntime.Now;
            IList<ChefState> chefs = SpecialRuntime.Chefs;
            for (int i = 0; i < chefs.Count; i++)
            {
                ChefState chef = chefs[i];
                GameObject go = chef.Chef;
                if (go == null) continue;
                bool guarded = SpecialRuntime.HasBuff(chef, GuardedBuff);
                anyGuarded |= guarded;
                bool hidden = Respawning(chef);

                Buff frenzy;
                float frenzyLeft = chef.Buffs.TryGetValue(FrenzyBuff, out frenzy) ? frenzy.Until - now : 0f;
                bool high = frenzyLeft > FrenzyCrash, crash = frenzyLeft > 0f && !high;
                bool rally = SpecialRuntime.HasBuff(chef, RallyBuff);
                bool buddy = SpecialRuntime.HasBuff(chef, BuddyBuff);
                bool wind = SpecialRuntime.HasBuff(chef, SecondWindBuff);
                bool adrenaline = SpecialRuntime.HasBuff(chef, AdrenalineBuff);
                bool cracked = chef.Has(Special.GlassCannon) && SpecialRuntime.HasBuff(chef, GlassCannonBuff);
                bool slow = chef.Has(Special.SlowStarter) && !SpecialRuntime.HasBuff(chef, SlowReadyBuff);
                bool escorted = SpecialRuntime.HasBuff(chef, EscortBuff);
                bool roped = SpecialRuntime.HasBuff(chef, RopeBuff);
                bool focus = SpecialRuntime.HasBuff(chef, BuffId.WorkSpeed);

                // Words as each one starts (or ends, for the bad ones).
                int flags = (rally ? FlagRally : 0) | (adrenaline ? FlagAdrenaline : 0) | (wind ? FlagWind : 0) |
                    (crash ? FlagCrash : 0) | (cracked ? FlagCracked : 0) | (slow ? FlagSlow : 0) | (roped ? FlagRope : 0);
                int before;
                if (!LastFlags.TryGetValue(chef, out before)) before = flags & FlagSlow;
                if (flags != before)
                {
                    LastFlags[chef] = flags;
                    int started = flags & ~before, ended = before & ~flags;
                    // (The chef who rallied already gets the special's name over its head.)
                    // Teammates who got it: a ring, the icon, what it does and for how long.
                    if ((started & FlagRally) != 0 && chef.Buffs[RallyBuff].Source != chef.Id)
                        Received(go, Special.RallyCry, Lang.F("RALLIED! +{0}% {1}s", "HĂNG HÁI! +{0}% {1}s",
                            Mathf.RoundToInt(RallyStrength * 100f), Mathf.CeilToInt(BuffUntil(chef, RallyBuff) - now)));
                    if ((started & FlagRope) != 0 && chef.Buffs[RopeBuff].Source != chef.Id)
                        Received(go, Special.SafetyRope, Lang.F("{0}! {1}s", "{0}! {1}s", SpecialCatalog.NameOf(Special.SafetyRope),
                            Mathf.CeilToInt(BuffUntil(chef, RopeBuff) - now)));
                    if ((started & FlagAdrenaline) != 0) Pop(go, SpecialCatalog.NameOf(Special.Adrenaline) + "!", AdrenalineColour);
                    if ((started & FlagWind) != 0) Pop(go, SpecialCatalog.NameOf(Special.SecondWind) + "!", SecondWindColour);
                    if ((started & FlagCrash) != 0) SpecialFx.Text(go, Lang.T("CRASH -1", "KIỆT SỨC -1"), CrashColour);
                    if ((started & FlagCracked) != 0) Pop(go, Lang.T("CRACKED! -1", "NỨT! -1"), CrackedColour);
                    else if ((ended & FlagCracked) != 0) SpecialFx.Text(go, Lang.T("MENDED +1", "LÀNH LẠI +1"), CrackedColour);
                    if ((ended & FlagSlow) != 0 && chef.Has(Special.SlowStarter))
                        Pop(go, Lang.F("WARMED UP! +{0}", "NÓNG MÁY! +{0}", SlowStarterBonus), SpecialFx.ColourOf(Special.SlowStarter));
                }

                if (ring && !hidden)
                {
                    // Different sizes, so several at once read as rings inside each other.
                    if (guarded) SpecialFx.Mark(go, GuardColour, RingSeconds, null, 0.5f);
                    if (buddy) SpecialFx.Mark(go, BuddyColour, RingSeconds, null, 0.62f);
                    if (rally) SpecialFx.Mark(go, RallyColour, RingSeconds, null, 0.75f);
                    if (high) SpecialFx.Mark(go, FrenzyColour, RingSeconds, null, 0.88f);
                    if (crash || cracked) SpecialFx.Mark(go, cracked ? CrackedColour : CrashColour, RingSeconds, null, 0.88f);
                    if (adrenaline) SpecialFx.Mark(go, AdrenalineColour, RingSeconds, null, 1f);
                    if (wind) SpecialFx.Mark(go, SecondWindColour, RingSeconds, null, 1.1f);
                    if (slow) SpecialFx.Mark(go, SlowColour, RingSeconds, null, 0.42f);
                    if (escorted) SpecialFx.Mark(go, EscortColour, RingSeconds, null, 0.56f);
                    if (roped) SpecialFx.Mark(go, RopeColour, RingSeconds, null, 1.2f);
                    if (focus) SpecialFx.Mark(go, FocusColour, RingSeconds, null, 0.68f);
                }

                if (chef.Local) UpdateHud(chef, now, frenzyLeft);
            }
            AnyGuarded = anyGuarded;
        }

        /// <summary>A word and a burst (something big just started).</summary>
        private static void Pop(GameObject go, string text, Color colour)
        {
            SpecialFx.Text(go, text, colour);
            SpecialFx.Burst(go.transform.position, colour, 1.6f, 0.5f);
        }

        /// <summary>A teammate's buff reached this chef (this machine): a burst, the special's ring, and its icon with <paramref name="text"/>.</summary>
        private static void Received(GameObject go, Special special, string text)
        {
            SpecialFx.Burst(go.transform.position, SpecialFx.ColourOf(special), 1.3f, 0.45f);
            SpecialFx.Mark(go, special, 1.2f, null);
            SpecialFx.Text(go, text, special);
        }

        /// <summary>The chef has this buff now, and a teammate gave it.</summary>
        private static bool FromTeammate(ChefState chef, int buff)
        {
            Buff value;
            return chef.Buffs.TryGetValue(buff, out value) && value.Until > SpecialRuntime.Now && value.Source != 0 && value.Source != chef.Id;
        }

        private static void UpdateHud(ChefState chef, float now, float frenzyLeft)
        {
            if (chef.Has(Special.SlowStarter))
            {
                float until = BuffUntil(chef, SlowRampBuff);
                if (until > 0f && !SpecialRuntime.HasBuff(chef, SlowReadyBuff)) chef.SetTimer(Special.SlowStarter, until, SlowStarterSeconds);
            }
            if (chef.Has(Special.GlassCannon))
            {
                float until = BuffUntil(chef, GlassCannonBuff);
                if (until > 0f) chef.SetTimer(Special.GlassCannon, until, GlassCannonSeconds);
            }
            if (chef.Has(Special.Adrenaline))
            {
                float until = BuffUntil(chef, AdrenalineBuff);
                if (until > 0f) chef.SetTimer(Special.Adrenaline, until, AdrenalineSeconds);
            }
            if (chef.Has(Special.Bodyguard))
            {
                // How many teammates this chef is guarding right now.
                int guarding = 0;
                IList<ChefState> chefs = SpecialRuntime.Chefs;
                for (int i = 0; i < chefs.Count; i++)
                {
                    Buff buff;
                    if (chefs[i] != chef && chefs[i].Buffs.TryGetValue(GuardedBuff, out buff) && buff.Until > now && buff.Source == chef.Id)
                        guarding++;
                }
                chef.SetCount(Special.Bodyguard, guarding);
            }
            chef.SetStatus("SecondWind", SpecialRuntime.HasBuff(chef, SecondWindBuff) ? Lang.F("{0}: ALL +1, MOVE +3", "{0}: TẤT CẢ +1, CHẠY +3", SpecialCatalog.NameOf(Special.SecondWind)) : null, Special.SecondWind);
            // Buffs from a teammate's special show on this player's bar too, not only on theirs.
            int buddy = Mathf.RoundToInt(BuddyStrength * 100f);
            chef.SetStatus("Buddy", SpecialRuntime.HasBuff(chef, BuddyBuff) ? Lang.F("BUDDY +{0}% SPEED", "CẠ CỨNG +{0}% TỐC ĐỘ", buddy) : null, Special.BuddySystem);
            int rally = Mathf.RoundToInt(RallyStrength * 100f);
            chef.SetStatus("Rally", FromTeammate(chef, RallyBuff) ? Lang.F("{0} +{1}% SPEED", "{0} +{1}% TỐC ĐỘ", SpecialCatalog.NameOf(Special.RallyCry), rally) : null, Special.RallyCry);
            bool escorted = FromTeammate(chef, EscortBuff);
            chef.SetStatus("Guarded", !escorted && FromTeammate(chef, GuardedBuff) ? Lang.T("GUARDED: NO KNOCKBACK", "ĐƯỢC BẢO VỆ: KHÔNG BỊ ĐẨY") : null, Special.Bodyguard);
            chef.SetStatus("Escort", escorted ? Lang.F("{0}: NO KNOCKS, FALLS PUT BACK ({1}s)", "{0}: KHÔNG BỊ ĐẨY, RƠI ĐƯỢC ĐƯA VỀ ({1}s)",
                SpecialCatalog.NameOf(Special.Escort), Mathf.CeilToInt(BuffUntil(chef, EscortBuff) - now)) : null, Special.Escort);
            chef.SetStatus("Rope", SpecialRuntime.HasBuff(chef, RopeBuff) ? Lang.F("{0}: FALLS PUT BACK ({1}s)", "{0}: RƠI ĐƯỢC ĐƯA VỀ ({1}s)",
                SpecialCatalog.NameOf(Special.SafetyRope), Mathf.CeilToInt(BuffUntil(chef, RopeBuff) - now)) : null, Special.SafetyRope);
            chef.SetStatus("Focus", SpecialRuntime.HasBuff(chef, BuffId.WorkSpeed) ? Lang.F("{0}: CHOP & WASH x2 ({1}s)", "{0}: THÁI & RỬA x2 ({1}s)",
                SpecialCatalog.NameOf(Special.Focus), Mathf.CeilToInt(BuffUntil(chef, BuffId.WorkSpeed) - now)) : null, Special.Focus);

            if (!chef.HasActive(Special.Frenzy))
            {
                chef.SetStatus("Frenzy", null);
                return;
            }
            int key = frenzyLeft <= 0f ? 0 : (frenzyLeft > FrenzyCrash ? 100 : 200) +
                Mathf.CeilToInt(frenzyLeft > FrenzyCrash ? frenzyLeft - FrenzyCrash : frenzyLeft);
            if (chef.Get("Frenzy.Key", -1) == key) return;
            chef.Set("Frenzy.Key", key);
            if (key == 0) chef.SetStatus("Frenzy", null);
            else if (key < 200) chef.SetStatus("Frenzy", Lang.F("{0} +2 ({1}s)", "{0} +2 ({1}s)", SpecialCatalog.NameOf(Special.Frenzy), key - 100), Special.Frenzy);
            else chef.SetStatus("Frenzy", Lang.F("CRASH -1 ({0}s)", "KIỆT SỨC -1 ({0}s)", key - 200), Special.Frenzy);
        }

        /// <summary>A copy of a slippery surface without the slip (Bodyguard), made once per surface.</summary>
        internal static PlayerPhysicsSurfaceProperties Unslipped(PlayerPhysicsSurfaceProperties surface)
        {
            PlayerPhysicsSurfaceProperties copy;
            if (NoSlip.TryGetValue(surface, out copy) && copy != null) return copy;
            copy = ScriptableObject.CreateInstance<PlayerPhysicsSurfaceProperties>();
            copy.SpeedMultiplier = surface.SpeedMultiplier;
            copy.Slippiness = 0f;
            copy.Slidiness = surface.Slidiness;
            copy.UseOverrideGravityNormal = surface.UseOverrideGravityNormal;
            copy.OverrideGravityNormal = surface.OverrideGravityNormal;
            copy.GravityMultiplier = surface.GravityMultiplier;
            NoSlip[surface] = copy;
            return copy;
        }
    }

    /// <summary>
    /// Bodyguard: a guarded chef's knock-back never starts (every machine simulates movement and
    /// has the same guard buff, so every machine blocks it). Adrenaline / Glass Cannon: on the
    /// host, an impact that really started counts as a knock.
    /// </summary>
    [HarmonyPatch(typeof(ClientPlayerControlsImpl_Default), "ApplyImpact")]
    internal static class TeamBuffsImpactPatch
    {
        private static readonly FieldInfo ImpactTimerField =
            AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_impactTimer");

        private static bool Prefix(ClientPlayerControlsImpl_Default __instance, float _impactTime)
        {
            try
            {
                if (!TeamBuffs.AnyGuarded || TeamBuffs.Landing || __instance == null) return true;
                if (!TeamBuffs.IsGuarded(__instance.gameObject)) return true;
                TeamBuffs.ShowBlocked(__instance.gameObject);
                // Glass Cannon still cracks on a knock the guard stopped (host; OnKnocked checks).
                if (TeamBuffs.WatchKnocks && _impactTime > 0f)
                {
                    ChefState state = SpecialRuntime.StateOf(__instance.gameObject);
                    if (state != null && state.Has(Special.GlassCannon)) TeamBuffs.OnKnocked(state);
                }
                return false;
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Bodyguard.ApplyImpact", error);
                return true;
            }
        }

        private static void Postfix(ClientPlayerControlsImpl_Default __instance, float _impactTime)
        {
            try
            {
                if (!TeamBuffs.WatchKnocks || TeamBuffs.Landing || _impactTime <= 0f || __instance == null) return;
                if (ImpactTimerField == null || !SpecialRuntime.InLevel) return;
                // Skipped by a prefix (Bodyguard, Immovable...): the timer wasn't set, so no knock.
                if ((float)ImpactTimerField.GetValue(__instance) != _impactTime) return;
                TeamBuffs.OnKnocked(SpecialRuntime.StateOf(__instance.gameObject));
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Adrenaline.ApplyImpact", error);
            }
        }
    }

    /// <summary>Landing from a cannon gives a small impact that isn't a knock.</summary>
    [HarmonyPatch(typeof(ClientCannonPlayerHandler), "Land")]
    internal static class TeamBuffsCannonLandPatch
    {
        private static void Prefix()
        {
            if (SpecialRuntime.InLevel) TeamBuffs.Landing = true;
        }

        private static void Finalizer()
        {
            TeamBuffs.Landing = false;
        }
    }

    /// <summary>Bodyguard: no sliding on ice for a guarded chef (every machine).</summary>
    [HarmonyPatch(typeof(ClientPlayerControlsImpl_Default), "ProgressVelocityWrtFriction")]
    internal static class TeamBuffsFrictionPatch
    {
        private static void Prefix(ClientPlayerControlsImpl_Default __instance, ref PlayerPhysicsSurfaceProperties _surface)
        {
            if (!TeamBuffs.AnyGuarded) return;
            try
            {
                if (ReferenceEquals(_surface, null) || _surface == null || _surface.Slippiness <= 0f) return;
                if (__instance == null || !TeamBuffs.IsGuarded(__instance.gameObject)) return;
                _surface = TeamBuffs.Unslipped(_surface);
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Bodyguard.Friction", error);
            }
        }
    }

    /// <summary>
    /// Host: slipping on a puddle. Bodyguard stops it; a slip that happens counts as a knock for
    /// Adrenaline / Glass Cannon (the slip disables the chef's controls at once).
    /// </summary>
    [HarmonyPatch(typeof(ServerSlipCollider), "Slip", new Type[] { typeof(GameObject) })]
    internal static class TeamBuffsSlipPatch
    {
        private static bool Prefix(GameObject _object, out bool __state)
        {
            __state = false;
            try
            {
                if (_object == null || !SpecialRuntime.InLevel) return true;
                if (TeamBuffs.IsGuarded(_object))
                {
                    // Host only: everyone sees the slip that didn't happen.
                    ChefState state = SpecialRuntime.StateOf(_object);
                    if (state != null && state.Chef != null) SpecialFx.TextAll(state.Chef, Lang.Both("BLOCKED!", "CHẶN!"), Special.Bodyguard);
                    // Glass Cannon still cracks on a slip the guard stopped.
                    if (state != null && state.Has(Special.GlassCannon)) TeamBuffs.OnKnocked(state);
                    return false;
                }
                if (TeamBuffs.WatchKnocks)
                {
                    PlayerControls controls = _object.GetComponent<PlayerControls>();
                    __state = controls != null && controls.enabled;
                }
                return true;
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Bodyguard.Slip", error);
                return true;
            }
        }

        private static void Postfix(GameObject _object, bool __state)
        {
            if (!__state) return;
            try
            {
                PlayerControls controls = _object != null ? _object.GetComponent<PlayerControls>() : null;
                if (controls != null && !controls.enabled) TeamBuffs.OnKnocked(SpecialRuntime.StateOf(_object));
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Adrenaline.Slip", error);
            }
        }
    }
}
