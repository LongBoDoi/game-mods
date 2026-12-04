using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Steamworks;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The Road overlay on one machine, for one context the host opened (the level intro, or the
    /// results): waits for the host's snapshot of that context, draws its prompts, turns this
    /// machine's players' pad presses into cursor moves and votes (RoadSync), and ends when the
    /// host marks the context done, or starts loading another kitchen (<see cref="Redirecting"/>).
    /// The host decides everything; this only shows and votes.
    /// </summary>
    internal static class RoadScreen
    {
        private const float WaitSeconds = 20f;
        private const float WaitTextAfter = 1f;
        private const float ArtWaitSeconds = 5f;
        private const float ArtPollSeconds = 0.25f;
        // The overlay stays up while the next kitchen loads; the scene unload removes it sooner.
        private const float RedirectLinger = 20f;
        // The overlay waits for the loading screen / screen transition to lift, at most this long.
        private const float CoverWaitSeconds = 8f;
        // Host: holding Skip this long decides the prompt with the host's cursor (a remote voter never answers).
        private const float ForceHoldSeconds = 1.5f;
        // Client: a confirm sent to the host counts as made until the host's answer shows it, at most this long.
        private const float ConfirmPendingSeconds = 1f;

        private static RoadView s_view;
        private static GameArt s_art;
        private static float s_artSince, s_artPolled;
        private static bool s_open;
        private static float s_tick = -10f;
        private static float s_runStart;
        // The context serial each kind last handled, the revision then (a host that started over counts from 1 again),
        // and the lobby/owner/role it was handled in (another host's serials and revisions mean nothing here).
        private static readonly int[] s_handled = new int[3];
        private static readonly int[] s_handledRev = new int[3];
        private static readonly int[] s_handledEpoch = { -1, -1, -1 };
        // Seat key -> when its confirm was sent (cleared when the host's answer shows it, or on a new prompt).
        private static readonly Dictionary<string, float> s_confirmSentAt = new Dictionary<string, float>();
        private static RoadPrompt s_pendingPrompt;

        /// <summary>The last intro ended because the host is loading another kitchen: don't start this one.</summary>
        internal static bool Redirecting;

        /// <summary>
        /// The last intro ran to the host's "done" for this kitchen. When it didn't (Road off, no host
        /// state, a timeout), the level plays with vanilla knobs on this machine.
        /// </summary>
        internal static bool IntroCompleted;

        internal static bool IsOpen
        {
            get { return s_open && Time.unscaledTime - s_tick < 1f; }
        }

        /// <summary>
        /// Chef Skills runs this before its skill screen (RoadHooks.Intro): the intro context, then,
        /// when the host is loading the chosen kitchen, holds this one until it unloads. A failed load
        /// clears redirecting, and this kitchen is played as a normal level. Throws are Chef Skills'
        /// to catch (it then calls <see cref="IntroFailed"/>).
        /// </summary>
        internal static IEnumerator Intro()
        {
            IEnumerator run = Run(CtxKind.Intro);
            while (run.MoveNext()) yield return run.Current;
            if (!IntroCompleted) RoadMode.Level.active = false;
            if (!Redirecting) yield break;
            while (RoadSync.Session != null && RoadSync.Session.redirecting) yield return null;
            RoadMode.Level.active = false;
        }

        internal static void IntroFailed()
        {
            Abort();
            if (!IntroCompleted) RoadMode.Level.active = false;
        }

        private sealed class Seat
        {
            public string Key;
            public PlayerInputLookup.Player Pad;
            public ILogicalButton Up, Down, Left, Right, Select, Cancel, Skip;
            public SpecialInput.PadNav Nav;
            public bool SkipArmed;
            public float SkipHeld;
        }

        /// <summary>
        /// This kitchen as Road names it: the scene directory variant's SceneName (what the map routes
        /// to), else the active scene's name. RoadFlow must name ctxScene the same way.
        /// </summary>
        internal static string CurrentScene()
        {
            try
            {
                GameSession session = GameUtils.GetGameSession();
                if (session != null && session.LevelSettings != null && session.LevelSettings.SceneDirectoryVarientEntry != null &&
                    !string.IsNullOrEmpty(session.LevelSettings.SceneDirectoryVarientEntry.SceneName))
                    return session.LevelSettings.SceneDirectoryVarientEntry.SceneName;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Con đường đầu bếp: không đọc được tên màn: " + error.Message);
            }
            return SceneManager.GetActiveScene().name;
        }

        /// <summary>Runs the overlay for one context; step it inside a pause (the caller's), every frame.</summary>
        internal static IEnumerator Run(CtxKind kind)
        {
            if (kind == CtxKind.Intro)
            {
                Redirecting = false;
                IntroCompleted = false;
            }
            bool available = false;
            bool host = true;
            string scene = "";
            try
            {
                available = RoadMode.Available();
                host = RoadMode.IsHost;
                scene = CurrentScene();
                if (available && host && kind == CtxKind.Intro) RoadFlow.BeginIntro(scene);
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.Begin", error);
                available = false;
            }
            if (!available) yield break;

            s_open = true;
            s_art = null;
            s_confirmSentAt.Clear();
            float start = Time.unscaledTime;
            s_runStart = start;
            RoadSession session;
            // The host's context for this kitchen (on the host it is there already).
            while (true)
            {
                s_tick = Time.unscaledTime;
                session = RoadSync.Session;
                if (Matches(session, kind, scene)) break;
                float waited = Time.unscaledTime - start;
                if (waited > WaitSeconds)
                {
                    Plugin.Log.LogWarning("Con đường đầu bếp: chủ phòng không gửi trạng thái sau " + WaitSeconds +
                        " giây; màn này chơi không có Con đường.");
                    Finish(kind, -1);
                    yield break;
                }
                if (waited >= WaitTextAfter && EnsureView(PlayerInputLookup.Player.One, host)) s_view.ShowWaiting(RoadText.Waiting());
                yield return null;
            }

            int serial = session.ctxSerial;
            var seats = new List<Seat>();
            string seatSignature = null;
            int seenSeq = int.MinValue;
            int focus = 0;
            float stalledSince = -1f;
            while (true)
            {
                s_tick = Time.unscaledTime;
                session = RoadSync.Session;
                if (RoadMode.IsHost != host)
                {
                    Plugin.Log.LogWarning("Con đường đầu bếp: phòng đã đổi chủ; đóng màn hình Con đường.");
                    break;
                }
                if (session.ctxKind != (int)kind || session.ctxSerial != serial) break;
                if (session.redirecting)
                {
                    Redirecting = true;
                    break;
                }
                if (session.ctxDone) break;

                seatSignature = UpdateSeats(seats, seatSignature);
                if (!EnsureView(seats.Count > 0 ? seats[0].Pad : PlayerInputLookup.Player.One, host))
                {
                    yield return null;
                    continue;
                }

                RoadPrompt prompt = session.prompt;
                // Nobody here or there to answer (no players read, or a prompt without options): don't hang the kitchen.
                bool stalled = prompt.kind == (int)PromptKind.None || prompt.options.Count == 0 || RoadPlayers.All().Count == 0;
                if (!stalled) stalledSince = -1f;
                else if (stalledSince < 0f) stalledSince = Time.unscaledTime;
                else if (Time.unscaledTime - stalledSince > WaitSeconds)
                {
                    Plugin.Log.LogWarning("Con đường đầu bếp: không có lựa chọn nào để trả lời trong " + WaitSeconds + " giây; đóng màn hình.");
                    break;
                }
                if (stalled)
                {
                    s_view.ShowWaiting(RoadText.Waiting());
                    yield return null;
                    continue;
                }

                if (prompt.seq != seenSeq)
                {
                    // A new prompt: presses made for the last one mean nothing here.
                    seenSeq = prompt.seq;
                    foreach (Seat seat in seats) Discard(seat);
                    s_confirmSentAt.Clear();
                    focus = FirstLocalCursor(seats, prompt);
                }
                if (host)
                {
                    float hold = SkipProgress(seats);
                    s_view.ShowSkipProgress(hold);
                    if (hold >= 1f)
                    {
                        foreach (Seat seat in seats) seat.SkipArmed = false;
                        int option = ForcedOption(seats, session);
                        Plugin.Log.LogInfo("Con đường đầu bếp: chủ phòng giữ Bỏ qua, chốt lựa chọn " +
                            option.ToString(CultureInfo.InvariantCulture) + " cho cả phòng.");
                        RoadSync.Force(option);
                        yield return null;
                        continue;
                    }
                }
                int moved = HandleInput(seats, session);
                if (moved >= 0) focus = moved;
                s_view.Render(session, RoadSync.Save, Marks(prompt), focus, Status(prompt, seats));
                yield return null;
            }

            Finish(kind, serial);
        }

        /// <summary>Closes the overlay after an error in the caller's loop (the level then plays as configured).</summary>
        internal static void Abort()
        {
            // The host's own screen failing must still close everyone's: end the context for all.
            RoadSession session = RoadSync.Session;
            if (RoadMode.IsHost && session != null && session.ctxKind != (int)CtxKind.None && !session.ctxDone) RoadFlow.Abandon();
            Finish(CtxKind.None, -1);
        }

        private static bool Matches(RoadSession session, CtxKind kind, string scene)
        {
            if (session == null || session.ctxKind != (int)kind) return false;
            // The intro must be this kitchen's (not the last one's, still in the snapshot during a load).
            if (kind == CtxKind.Intro && session.ctxScene != scene) return false;
            int k = (int)kind;
            return !(session.ctxSerial == s_handled[k] && s_handledEpoch[k] == RoadSync.Epoch && RoadSync.Rev >= s_handledRev[k]);
        }

        private static void Finish(CtxKind kind, int serial)
        {
            RoadSession done = RoadSync.Session;
            if (kind == CtxKind.Intro)
                IntroCompleted = serial >= 0 && done != null && done.ctxSerial == serial && (done.ctxDone || done.redirecting);
            if (serial >= 0)
            {
                s_handled[(int)kind] = serial;
                s_handledRev[(int)kind] = RoadSync.Rev;
                s_handledEpoch[(int)kind] = RoadSync.Epoch;
            }
            if (s_view != null)
            {
                if (Redirecting && kind == CtxKind.Intro)
                {
                    RoadPrompt prompt = RoadSync.Session.prompt;
                    int node = prompt.kind == (int)PromptKind.Redirect && prompt.args.Count > 0 ? prompt.args[0] : RoadSync.Save.run.pendingNode;
                    s_view.ShowWaiting(RoadText.Heading(RoadSync.Save, node));
                    s_view.Close(RedirectLinger);
                }
                else s_view.Close();
            }
            s_view = null;
            s_art = null;
            s_open = false;
        }

        /// <summary>Builds the view once the game's dialog art is there (or after waiting for it long enough).</summary>
        private static bool EnsureView(PlayerInputLookup.Player legendPad, bool host)
        {
            if (s_view != null && s_view.IsAlive) return true;
            float now = Time.unscaledTime;
            // Not over the black loading screen: wait for it to lift (a stuck transition only delays us).
            if (now - s_runStart < CoverWaitSeconds && ScreenCovered()) return false;
            if (s_art == null)
            {
                s_art = GameArt.Load();
                s_artSince = s_artPolled = now;
            }
            if (!s_art.HasDialogArt && now - s_artSince < ArtWaitSeconds)
            {
                if (now - s_artPolled < ArtPollSeconds) return false;
                s_artPolled = now;
                s_art = GameArt.Load();
                if (!s_art.HasDialogArt) return false;
            }
            if (!s_art.HasDialogArt) Plugin.Log.LogWarning("Con đường đầu bếp: chưa tải được hình giao diện của game; dùng màn hình đơn giản.");
            s_view = RoadView.Build(s_art, legendPad, host);
            return true;
        }

        /// <summary>The loading screen is up, or the screen transition hasn't finished revealing the kitchen.</summary>
        private static bool ScreenCovered()
        {
            try
            {
                if (LoadingScreenFlow.IsLoading) return true;
                ScreenTransitionManager transition = GameUtils.RequestManager<ScreenTransitionManager>();
                return transition != null && !transition.IsIdle;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Con đường đầu bếp: không đọc được màn chuyển cảnh: " + error.Message);
                return false;
            }
        }

        // ---- players and input ------------------------------------------------------------------

        /// <summary>Keeps one seat per local player (rebuilt when they change), each with their own buttons.</summary>
        private static string UpdateSeats(List<Seat> seats, string signature)
        {
            List<RoadVoter> local = RoadPlayers.Local();
            var text = new StringBuilder();
            foreach (RoadVoter voter in local) text.Append(voter.Key).Append('@').Append((int)voter.Pad).Append(';');
            string value = text.ToString();
            if (value == signature) return signature;
            seats.Clear();
            foreach (RoadVoter voter in local)
            {
                if (voter.Pad >= PlayerInputLookup.Player.Count) continue;
                PlayerInputLookup.Player pad = voter.Pad;
                var seat = new Seat
                {
                    Key = voter.Key,
                    Pad = pad,
                    Up = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIUp, pad),
                    Down = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIDown, pad),
                    Left = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UILeft, pad),
                    Right = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIRight, pad),
                    Select = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UISelectNotStart, pad),
                    Cancel = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UICancel, pad),
                    Skip = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UISkip, pad),
                    Nav = new SpecialInput.PadNav(pad),
                };
                // Presses left over from the loading screen or the score screen.
                Claim(seat.Up);
                Claim(seat.Down);
                Claim(seat.Left);
                Claim(seat.Right);
                Claim(seat.Select);
                Claim(seat.Cancel);
                Claim(seat.Skip);
                seat.Nav.Poll();
                seats.Add(seat);
            }
            return value;
        }

        /// <summary>Reads every seat's presses; returns the option a local cursor moved to (-1 if none moved).</summary>
        private static int HandleInput(List<Seat> seats, RoadSession session)
        {
            RoadPrompt prompt = session.prompt;
            // A new prompt object on a client means the host acted (a Pantry buy keeps the seq): nothing is still on its way.
            if (!ReferenceEquals(prompt, s_pendingPrompt))
            {
                s_confirmSentAt.Clear();
                s_pendingPrompt = prompt;
            }
            List<int> options = prompt.options;
            int count = options.Count;
            int columns = RoadView.ColumnsFor(prompt.kind, count);
            IList<string> voters = RoadSync.Voters();
            int moved = -1;
            // Every pad is polled every frame, even when the loop stops early, so a held button isn't a new press later.
            var pads = new List<bool[]>(seats.Count);
            foreach (Seat seat in seats) pads.Add(seat.Nav.Poll());
            for (int i = 0; i < seats.Count; i++)
            {
                Seat seat = seats[i];
                // A host confirm can decide the prompt (or refill a Pantry/PreLevel list) mid-loop; later seats' presses are dropped.
                if (RoadSync.Session.prompt != prompt || prompt.options != options) break;
                bool[] pad = pads[i];
                // Every button is read every frame, so a press never waits for a later prompt.
                bool up = Pressed(seat.Up) | pad[SpecialInput.PadNav.Up];
                bool down = Pressed(seat.Down) | pad[SpecialInput.PadNav.Down];
                bool left = Pressed(seat.Left) | pad[SpecialInput.PadNav.Left];
                bool right = Pressed(seat.Right) | pad[SpecialInput.PadNav.Right];
                bool select = Pressed(seat.Select) | pad[SpecialInput.PadNav.Select];
                bool cancel = Pressed(seat.Cancel) | pad[SpecialInput.PadNav.Cancel];
                bool mayVote = string.IsNullOrEmpty(prompt.voter) ? voters.Contains(seat.Key) : prompt.voter == seat.Key;
                if (!mayVote) continue;

                RoadSync.Vote vote = RoadSync.VoteOf(seat.Key);
                int cursor = Mathf.Clamp(vote.Cursor, 0, count - 1);
                // A confirm still on its way to the host counts as made, so the cursor can't move under it.
                float sentAt;
                bool pending = s_confirmSentAt.TryGetValue(seat.Key, out sentAt);
                if (pending && (vote.Confirmed != RoadSync.NoVote || Time.unscaledTime - sentAt > ConfirmPendingSeconds))
                {
                    s_confirmSentAt.Remove(seat.Key);
                    pending = false;
                }
                bool confirmed = vote.Confirmed != RoadSync.NoVote || pending;
                if (cancel)
                {
                    if (confirmed)
                    {
                        s_confirmSentAt.Remove(seat.Key);
                        RoadSync.Confirm(seat.Key, RoadSync.NoVote);
                        PlaySound(GameOneShotAudioTag.UIBack);
                    }
                    continue;
                }
                if (select)
                {
                    int option = prompt.options[cursor];
                    if (Refused(session, option))
                    {
                        PlaySound(GameOneShotAudioTag.UIBack);
                    }
                    else if (vote.Confirmed != option)
                    {
                        // Only a client's confirm travels; the host's is decided (or counted) at once.
                        if (!RoadMode.IsHost) s_confirmSentAt[seat.Key] = Time.unscaledTime;
                        RoadSync.Confirm(seat.Key, option);
                        PlaySound(GameOneShotAudioTag.UISelect);
                    }
                    continue;
                }
                // A confirmed player undoes first, then moves.
                int next = confirmed ? cursor : Navigate(cursor, count, columns, up, down, left, right);
                if (next != cursor)
                {
                    PlaySound(GameOneShotAudioTag.UIHighlight);
                    moved = next;
                }
                if (next != vote.Cursor) RoadSync.Move(seat.Key, next);
            }
            return moved;
        }

        private static int Navigate(int cursor, int count, int columns, bool up, bool down, bool left, bool right)
        {
            if (count <= 1) return 0;
            if (left) return (cursor - 1 + count) % count;
            if (right) return (cursor + 1) % count;
            if (up && cursor - columns >= 0) return cursor - columns;
            if (down)
            {
                if (cursor + columns < count) return cursor + columns;
                // From the row above a shorter last row: its last card.
                if (cursor / columns < (count - 1) / columns) return count - 1;
            }
            return cursor;
        }

        /// <summary>
        /// How far (0..1) the longest hold of Skip is (Esc on a keyboard, as on the skill screen). A hold
        /// counts only once the button was seen released, so one held through the loading screen doesn't.
        /// </summary>
        private static float SkipProgress(List<Seat> seats)
        {
            float progress = 0f;
            foreach (Seat seat in seats)
            {
                bool down = (seat.Skip != null && seat.Skip.IsDown()) || (SpecialInput.IsKeyboard(seat.Pad) && Input.GetKey(KeyCode.Escape));
                if (!down)
                {
                    seat.SkipArmed = true;
                    seat.SkipHeld = 0f;
                    continue;
                }
                if (!seat.SkipArmed) continue;
                seat.SkipHeld += Time.unscaledDeltaTime;
                progress = Mathf.Max(progress, seat.SkipHeld / ForceHoldSeconds);
            }
            return progress;
        }

        /// <summary>What the host's hold-Skip decides: the option under the host's cursor (or under the prompt's
        /// one voter's, when no seat here votes), Leave instead of a refused one.</summary>
        private static int ForcedOption(List<Seat> seats, RoadSession session)
        {
            RoadPrompt prompt = session.prompt;
            int cursor = -1;
            foreach (Seat seat in seats)
                if (string.IsNullOrEmpty(prompt.voter) || prompt.voter == seat.Key)
                {
                    cursor = RoadSync.VoteOf(seat.Key).Cursor;
                    break;
                }
            if (cursor < 0) cursor = string.IsNullOrEmpty(prompt.voter) ? 0 : RoadSync.VoteOf(prompt.voter).Cursor;
            int option = prompt.options[Mathf.Clamp(cursor, 0, prompt.options.Count - 1)];
            if (Refused(session, option)) option = prompt.options.Contains(RoadIds.Leave) ? RoadIds.Leave : prompt.options[0];
            return option;
        }

        /// <summary>Shop and pre-level options that can't be taken now (too dear, nothing to plant, no slot left).</summary>
        private static bool Refused(RoadSession session, int option)
        {
            int kind = session.prompt.kind;
            if (option == RoadIds.Leave || (kind != (int)PromptKind.Pantry && kind != (int)PromptKind.PreLevel)) return false;
            return RoadText.Option(session, RoadSync.Save, option).Dim;
        }

        private static int FirstLocalCursor(List<Seat> seats, RoadPrompt prompt)
        {
            foreach (Seat seat in seats)
                if (string.IsNullOrEmpty(prompt.voter) || prompt.voter == seat.Key) return RoadSync.VoteOf(seat.Key).Cursor;
            return 0;
        }

        /// <summary>Every player who votes on this prompt, with their cursor, colour and confirmation.</summary>
        private static List<RoadMark> Marks(RoadPrompt prompt)
        {
            var marks = new List<RoadMark>();
            List<RoadVoter> all = RoadPlayers.All();
            IList<string> voters = RoadSync.Voters();
            for (int i = 0; i < all.Count; i++)
            {
                RoadVoter voter = all[i];
                if (!voters.Contains(voter.Key)) continue;
                RoadSync.Vote vote = RoadSync.VoteOf(voter.Key);
                // A confirmed mark sits on the card its vote is for (what TryDecide uses), not where the cursor went.
                int at = vote.Confirmed != RoadSync.NoVote ? prompt.options.IndexOf(vote.Confirmed) : -1;
                marks.Add(new RoadMark
                {
                    Name = voter.Name,
                    Colour = ColourFor(i),
                    Cursor = Mathf.Clamp(at >= 0 ? at : vote.Cursor, 0, Mathf.Max(0, prompt.options.Count - 1)),
                    Confirmed = vote.Confirmed != RoadSync.NoVote,
                });
            }
            return marks;
        }

        /// <summary>A player's colour: the game's chef colour for their place in the session (the same on every machine).</summary>
        private static Color ColourFor(int index)
        {
            ChefColourData data = GameArt.ColourAt(index);
            Color colour = data != null ? data.UIColour : GameArt.ArrowTints[index % GameArt.ArrowTints.Length];
            colour.a = 1f;
            return colour;
        }

        /// <summary>The line under the options: whom the prompt waits for, how many agreed, or that they disagree.</summary>
        private static string Status(RoadPrompt prompt, List<Seat> seats)
        {
            if (!string.IsNullOrEmpty(prompt.voter))
            {
                foreach (Seat seat in seats)
                    if (seat.Key == prompt.voter) return "";
                return RoadText.WaitingFor(RoadPlayers.NameOf(prompt.voter));
            }
            IList<string> voters = RoadSync.Voters();
            int done = 0;
            int first = RoadSync.NoVote;
            bool same = true;
            var missing = new List<string>();
            bool localMissing = false;
            foreach (string key in voters)
            {
                RoadSync.Vote vote = RoadSync.VoteOf(key);
                if (vote.Confirmed == RoadSync.NoVote)
                {
                    missing.Add(RoadPlayers.NameOf(key));
                    foreach (Seat seat in seats)
                        if (seat.Key == key) localMissing = true;
                    continue;
                }
                done++;
                if (first == RoadSync.NoVote) first = vote.Confirmed;
                else if (vote.Confirmed != first) same = false;
            }
            if (done == 0) return "";
            if (!same) return RoadText.SameOption();
            if (!localMissing && missing.Count > 0) return RoadText.WaitingFor(string.Join(", ", missing.ToArray()));
            return RoadText.Confirmed(done, voters.Count);
        }

        private static bool Pressed(ILogicalButton button)
        {
            if (button == null || !button.JustPressed()) return false;
            button.ClaimPressEvent();
            return true;
        }

        private static void Claim(ILogicalButton button)
        {
            if (button != null) button.ClaimPressEvent();
        }

        // A bare ClaimPressEvent would swallow the next real press too (see SkillSelectScreen.Discard).
        private static void Discard(ILogicalButton button)
        {
            if (button != null) button.JustPressed();
        }

        private static void Discard(Seat seat)
        {
            Discard(seat.Up);
            Discard(seat.Down);
            Discard(seat.Left);
            Discard(seat.Right);
            Discard(seat.Select);
            Discard(seat.Cancel);
        }

        private static void PlaySound(GameOneShotAudioTag tag)
        {
            try
            {
                GameUtils.TriggerAudio(tag, LayerMask.NameToLayer("UI"));
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Con đường đầu bếp: không phát được âm thanh UI: " + error.Message);
            }
        }

        // ---- the results screen -----------------------------------------------------------------

        /// <summary>
        /// Wraps the score screen's outro: on a Road or Heat level, the Road results run first (the
        /// host hands the final score to RoadFlow), with the kitchen paused; then the game's own
        /// results, without the presses that confirmed ours.
        /// </summary>
        internal static IEnumerator WrapResults(IEnumerator original, ScoreScreenFlowroutineData data, ILogicalButton select, ILogicalButton restart)
        {
            bool run = false;
            try
            {
                run = RoadMode.Available() && RoadMode.Level.active;
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.Results", error);
            }
            if (run)
            {
                TimeManager time = GameUtils.RequestManager<TimeManager>();
                object pauseKey = new object();
                if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, true, pauseKey);
                if (RoadMode.IsHost)
                {
                    try
                    {
                        int score = data != null ? data.m_points : 0;
                        var scoreData = data != null ? data.m_scoreData as CoopStarRatingUIController.ScoreData : null;
                        RoadFlow.BeginResults(score, scoreData != null ? scoreData.Tips : 0);
                    }
                    catch (Exception error)
                    {
                        SpecialRuntime.Fail("Road.BeginResults", error);
                        run = false;
                    }
                }
                if (run)
                {
                    IEnumerator screen = Run(CtxKind.Results);
                    while (true)
                    {
                        bool more;
                        try
                        {
                            more = screen.MoveNext();
                        }
                        catch (Exception error)
                        {
                            SpecialRuntime.Fail("Road.Screen", error);
                            Abort();
                            more = false;
                        }
                        if (!more) break;
                        yield return screen.Current;
                    }
                }
                Discard(select);
                Discard(restart);
                // The outro takes its own pause on its first step: release ours only after that.
                bool hasMore;
                try
                {
                    hasMore = original.MoveNext();
                }
                finally
                {
                    if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, false, pauseKey);
                }
                if (!hasMore) yield break;
                yield return original.Current;
            }
            while (original.MoveNext())
                yield return original.Current;
        }
    }

    [HarmonyPatch(typeof(ScoreScreenOutroFlowroutine), "Run")]
    internal static class RoadResultsPatch
    {
        private static void Postfix(ref IEnumerator __result, ScoreScreenFlowroutineData ___m_flowroutineData,
            ILogicalButton ___m_selectButton, ILogicalButton ___m_restartButton)
        {
            try
            {
                __result = RoadScreen.WrapResults(__result, ___m_flowroutineData, ___m_selectButton, ___m_restartButton);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.ResultsPatch", e);
            }
        }
    }
}
