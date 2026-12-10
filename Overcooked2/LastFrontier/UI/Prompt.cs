using System;
using System.Collections.Generic;
using LastFrontier.Game;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LastFrontier.UI
{
    /// <summary>
    /// A small yes/no panel near the bottom for one local seat. It never pauses: only that seat's
    /// chefs are held (PlayerControls.Suppress, as the game's emote wheel does) while it is open.
    /// Confirm/back are that seat's own UI buttons from the game's lookup (keyboard side, pad or half
    /// pad), plus A/B read straight from a whole pad.
    /// </summary>
    public static class Prompt
    {
        private const float Width = 540f, ListWidth = 820f, Bottom = 120f, Gap = 40f, IconSize = 42f;
        private const int TextSize = 32;

        private sealed class Seat
        {
            internal int Id;
            internal PlayerInputLookup.Player Player;
            internal ILogicalButton Yes, No;
            internal readonly List<PlayerControls> Chefs = new List<PlayerControls>();
            internal readonly List<Suppressor> Holds = new List<Suppressor>();
            internal Action<bool> Answer;
            internal Action<int> Choice;        // a list (Choose): the picked row, -1 = back
            internal readonly List<Text> Rows = new List<Text>();
            internal readonly List<string> Lines = new List<string>();
            internal bool[] Enabled;
            internal int Index;
            internal ILogicalButton Up, Down;
            internal RectTransform Rect;
            internal CanvasGroup Group;
            internal float Opened;
            internal bool Primed, PadA, PadB;
        }

        private static readonly List<Seat> s_open = new List<Seat>();
        private static readonly List<Seat> s_sorted = new List<Seat>();
        private static Canvas s_canvas;

        public static bool IsOpen
        {
            get { return s_open.Count > 0; }
        }

        /// <summary>Opens the panel for that seat; false when it already has one or no local chef plays on it.</summary>
        public static bool Ask(int playerSeat, string question, string yes, string no, Action<bool> answer)
        {
            return Open(playerSeat, question, yes, no, answer, null, null, null);
        }

        /// <summary>A list for that seat: up/down moves, confirm picks an enabled row, back closes (-1).</summary>
        public static bool Choose(int playerSeat, string title, string[] rows, bool[] enabled, string pick, string back, Action<int> choice, int start = -1)
        {
            if (rows == null || enabled == null || rows.Length == 0 || rows.Length != enabled.Length) return false;
            if (!Open(playerSeat, title, pick, back, null, choice, rows, enabled)) return false;
            Seat seat = s_open[s_open.Count - 1];
            if (start >= 0 && start < enabled.Length)
            {
                // A store reopened after a buy: same row (a faded one ignores the press), no pop-in.
                seat.Index = start;
                seat.Opened -= 0.15f;
                Mark(seat);
            }
            return true;
        }

        private static bool Open(int playerSeat, string question, string yes, string no, Action<bool> answer, Action<int> choice, string[] rows, bool[] enabled)
        {
            Seat seat = null;
            try
            {
                if (playerSeat < 0 || !Frontier.Active) return false;
                for (int i = 0; i < s_open.Count; i++)
                    if (s_open[i].Id == playerSeat) return false;
                seat = new Seat { Id = playerSeat, Player = (PlayerInputLookup.Player)playerSeat, Answer = answer, Choice = choice, Enabled = enabled };
                foreach (PlayerIDProvider provider in Object.FindObjectsOfType<PlayerIDProvider>())
                {
                    if (provider == null || !provider.IsLocallyControlled() || provider.GetID() != seat.Player) continue;
                    PlayerControls controls = provider.GetComponent<PlayerControls>();
                    if (controls != null) seat.Chefs.Add(controls);
                }
                if (seat.Chefs.Count == 0) return false;

                Ui.Ensure();
                if (s_canvas == null)
                {
                    s_canvas = Ui.MakeCanvas("LF_Prompt", Ui.BaseOrder() + 10);
                    s_canvas.enabled = false;
                }
                Build(seat, question, yes, no, rows);
                seat.Yes = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UISelect, seat.Player);
                seat.No = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UICancel, seat.Player);
                if (rows != null)
                {
                    seat.Up = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIUp, seat.Player);
                    seat.Down = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIDown, seat.Player);
                    seat.Index = Math.Max(0, Array.IndexOf(enabled, true));
                    Mark(seat);
                }
                // Drop the press that opened it (and anything held): a held button stays claimed until released.
                Discard(seat.Yes);
                Discard(seat.No);
                Discard(seat.Up);
                Discard(seat.Down);
                bool a, b;
                PollPad(seat, out a, out b);
                seat.Opened = Time.unscaledTime;
                for (int i = 0; i < seat.Chefs.Count; i++) seat.Holds.Add(seat.Chefs[i].Suppress(seat.Rect.gameObject));
                s_open.Add(seat);
                Ui.PlaySound(GameOneShotAudioTag.UIHighlight);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Fail("UI.Prompt.Ask", e);
                if (seat != null && !s_open.Contains(seat)) Release(seat);
                return false;
            }
        }

        internal static void Frame(bool hidden)
        {
            if (s_canvas == null) return;
            for (int i = s_open.Count - 1; i >= 0; i--)
            {
                Seat seat = s_open[i];
                bool chefs = false;
                for (int c = 0; c < seat.Chefs.Count; c++) chefs |= seat.Chefs[c] != null;
                // A game menu reads the same UI buttons, so an answer from inside it would be wrong: close as "no".
                if (!Frontier.Active || !chefs || seat.Rect == null || Ui.GameMenuOpen())
                {
                    Finish(seat, false);
                    continue;
                }
                bool padYes, padNo;
                PollPad(seat, out padYes, out padNo);
                if (hidden)
                {
                    Discard(seat.Yes);
                    Discard(seat.No);
                    Discard(seat.Up);
                    Discard(seat.Down);
                    continue;
                }
                bool yes = (seat.Yes != null && seat.Yes.JustPressed()) | padYes;
                bool no = (seat.No != null && seat.No.JustPressed()) | padNo;
                if (seat.Rows.Count > 0)
                {
                    int step = (seat.Up != null && seat.Up.JustPressed() ? -1 : 0) + (seat.Down != null && seat.Down.JustPressed() ? 1 : 0);
                    if (step != 0)
                    {
                        seat.Index = (seat.Index + step + seat.Rows.Count) % seat.Rows.Count;
                        Mark(seat);
                        Ui.PlaySound(GameOneShotAudioTag.UIHighlight);
                    }
                    if (yes && !seat.Enabled[seat.Index]) yes = false;   // a locked place cannot be picked
                }
                if (no) Finish(seat, false);
                else if (yes) Finish(seat, true);
            }

            bool show = !hidden && s_open.Count > 0;
            if (s_canvas.enabled != show) s_canvas.enabled = show;
            if (!show) return;
            s_canvas.sortingOrder = Ui.BaseOrder() + 10;
            // Side by side along the bottom, in seat order.
            s_sorted.Clear();
            s_sorted.AddRange(s_open);
            s_sorted.Sort(delegate(Seat x, Seat y) { return x.Id.CompareTo(y.Id); });
            float now = Time.unscaledTime;
            for (int i = 0; i < s_sorted.Count; i++)
            {
                Seat seat = s_sorted[i];
                float x = (i - (s_sorted.Count - 1) * 0.5f) * ((seat.Rows.Count > 0 ? ListWidth : Width) + Gap);
                seat.Rect.anchoredPosition = new Vector2(x, Bottom);
                float t = Mathf.Clamp01((now - seat.Opened) / 0.15f);
                float pop = Mathf.Lerp(0.85f, 1f, 1f - (1f - t) * (1f - t));
                seat.Rect.localScale = new Vector3(pop, pop, 1f);
                seat.Group.alpha = t;
            }
        }

        private static void Finish(Seat seat, bool answer)
        {
            s_open.Remove(seat);
            Release(seat);
            Ui.PlaySound(answer ? GameOneShotAudioTag.UISelect : GameOneShotAudioTag.UIBack);
            try
            {
                if (seat.Choice != null) seat.Choice(answer ? seat.Index : -1);
                else if (seat.Answer != null) seat.Answer(answer);
            }
            catch (Exception e)
            {
                Plugin.Fail("UI.Prompt.Answer", e);
            }
        }

        /// <summary>Lets the chefs go and removes the panel.</summary>
        private static void Release(Seat seat)
        {
            for (int i = 0; i < seat.Holds.Count; i++)
            {
                PlayerControls controls = i < seat.Chefs.Count ? seat.Chefs[i] : null;
                if (controls == null || seat.Holds[i] == null) continue;
                try
                {
                    controls.ReleaseSuppressor(seat.Holds[i]);
                    // The confirm button (A is also pick-up) may still be held: the game must not take it as a new press.
                    if (controls.ControlScheme != null) controls.ControlScheme.ClearEvents();
                }
                catch (Exception e)
                {
                    Plugin.Fail("UI.Prompt.Release", e);
                }
            }
            seat.Holds.Clear();
            if (seat.Rect != null) Object.Destroy(seat.Rect.gameObject);
            seat.Rect = null;
        }

        private static void Discard(ILogicalButton button)
        {
            if (button != null) button.JustPressed();
        }

        /// <summary>A and B just pressed on a whole pad (nothing for a keyboard or half a pad); the first poll only learns what is held.</summary>
        private static void PollPad(Seat seat, out bool yes, out bool no)
        {
            yes = no = false;
            bool a = false, b = false;
            try
            {
                GameInputConfig config = PlayerInputLookup.GetInputConfig();
                PlayerGameInput input = config != null ? config.GetInputData(seat.Player) : null;
                if (input != null && !KeyboardUtils.IsKeyboard(input) && input.Side == PadSide.Both
                    && input.Pad != ControlPadInput.PadNum.Invalid)
                {
                    PCPadInputProvider pads = Singleton<PCPadInputProvider>.Get();
                    if (pads != null)
                    {
                        a = pads.IsDown(input.Pad, ControlPadInput.Button.A);
                        b = pads.IsDown(input.Pad, ControlPadInput.Button.B);
                        if (PlayerManagerShared<PCPlayerManager.PCPlayerProfile>.AcceptAndCancelButtonsInverted)
                        {
                            bool swap = a;
                            a = b;
                            b = swap;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            if (seat.Primed)
            {
                yes = a && !seat.PadA;
                no = b && !seat.PadB;
            }
            seat.Primed = true;
            seat.PadA = a;
            seat.PadB = b;
        }

        // The picked row in ink with a marker, the others plain, locked ones faded.
        private static void Mark(Seat seat)
        {
            for (int i = 0; i < seat.Rows.Count; i++)
            {
                Text row = seat.Rows[i];
                if (row == null) continue;
                row.text = (i == seat.Index ? "▶ " : "    ") + seat.Lines[i];
                Color c = seat.Enabled[i] ? Ui.Ink : new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.45f);
                row.color = c;
                row.fontStyle = i == seat.Index ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        private static void Build(Seat seat, string question, string yes, string no, string[] rows)
        {
            Font font = GameArt.Header;
            Image panel = Ui.AddImage(s_canvas.transform, "LF_PromptPanel", GameArt.RoundBox, Ui.Paper);
            RectTransform rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(Width, 160f);
            seat.Rect = rect;
            seat.Group = panel.gameObject.AddComponent<CanvasGroup>();
            seat.Group.alpha = 0f;
            seat.Group.interactable = false;
            seat.Group.blocksRaycasts = false;
            Shadow shadow = panel.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -5f);
            VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(26, 26, 24, 18);
            column.spacing = 14f;
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // The seat's chef colour along the top, so each player sees which panel is theirs.
            ChefColourData colour = GameArt.ColourOf(seat.Player);
            Image stripe = Ui.AddImage(rect, "LF_Stripe", null, colour != null ? colour.UIColour : Ui.Ink);
            stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform stripeRect = stripe.rectTransform;
            stripeRect.anchorMin = new Vector2(0f, 1f);
            stripeRect.anchorMax = new Vector2(1f, 1f);
            stripeRect.offsetMin = new Vector2(20f, -11f);
            stripeRect.offsetMax = new Vector2(-20f, -5f);

            Text text = Ui.AddText(rect, font, TextSize, Ui.Ink, TextAnchor.MiddleCenter);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.text = question ?? "";
            if (rows != null)
            {
                rect.sizeDelta = new Vector2(ListWidth, 160f);
                foreach (string line in rows)
                {
                    Text row = Ui.AddText(rect, font, TextSize - 8, Ui.Ink, TextAnchor.MiddleLeft);
                    row.horizontalOverflow = HorizontalWrapMode.Wrap;
                    seat.Rows.Add(row);
                    seat.Lines.Add(line ?? "");
                }
            }

            RectTransform legend = Ui.Row(rect, "LF_Legend", 10f);
            GameArt.AddButtonIcon(legend, PlayerInputLookup.LogicalButtonID.UISelect, seat.Player, IconSize, "A", font);
            Ui.AddText(legend, font, TextSize - 4, Ui.Ink, TextAnchor.MiddleLeft).text = yes ?? "";
            Ui.Child(legend, "LF_Space").gameObject.AddComponent<LayoutElement>().preferredWidth = 28f;
            GameArt.AddButtonIcon(legend, PlayerInputLookup.LogicalButtonID.UICancel, seat.Player, IconSize, "B", font);
            Ui.AddText(legend, font, TextSize - 4, Ui.Ink, TextAnchor.MiddleLeft).text = no ?? "";
        }
    }
}
