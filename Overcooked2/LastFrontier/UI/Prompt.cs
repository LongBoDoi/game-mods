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
    /// pad), plus A/B read straight from a whole pad. With ChefCam's views, the panel sits in the view of that seat's
    /// chef, so only that player sees it, on their own monitor.
    /// </summary>
    public static partial class Prompt
    {
        private const float Width = 540f, ListWidth = 820f, Bottom = 120f, Gap = 40f, IconSize = 42f, RowIcon = 38f;
        private static readonly Color Picked = new Color(1f, 0.82f, 0.4f, 0.45f);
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
            internal readonly List<Line> Rows = new List<Line>();
            internal bool[] Enabled;
            internal int Index;
            internal ILogicalButton Up, Down, Left, Right;
            internal Card[] Cards;              // a shop grid (Grid): its cards, their tiles by card, and the lines of card indices
            internal readonly List<Tile> Tiles = new List<Tile>();
            internal readonly List<List<int>> Lines = new List<List<int>>();
            internal RectTransform Detail;
            internal int Shown;
            internal float Bought;
            internal Text Plus;
            internal Text YesText;              // the confirm button's words (a grid card may change them)
            internal string YesLabel;
            internal float Width;
            internal RectTransform Rect;
            internal CanvasGroup Group;
            internal float Opened;
            internal bool Primed, PadA, PadB;
        }

        /// <summary>A list row: its highlight, its marker, and its words and icons with their own colours.</summary>
        private sealed class Line
        {
            internal Image Back, Marker;
            internal readonly List<Graphic> Parts = new List<Graphic>();
            internal readonly List<Color> Base = new List<Color>();
        }

        private static readonly List<Seat> s_open = new List<Seat>();
        private static readonly List<Seat> s_sorted = new List<Seat>();
        private static Canvas s_canvas;
        private static readonly List<Canvas> s_views = new List<Canvas>();   // one per ChefCam view (Labels.ViewCanvases)

        public static bool IsOpen
        {
            get { return s_open.Count > 0; }
        }

        /// <summary>Opens the panel for that seat; false when it already has one or no local chef plays on it.</summary>
        public static bool Ask(int playerSeat, string question, string yes, string no, Action<bool> answer)
        {
            return Open(playerSeat, question, yes, no, answer, null, null, null, null, null);
        }

        /// <summary>A list for that seat: up/down moves, confirm picks an enabled row, back closes (-1).</summary>
        public static bool Choose(int playerSeat, string title, string[] rows, bool[] enabled, string pick, string back, Action<int> choice, int start = -1)
        {
            if (rows == null || enabled == null || rows.Length == 0 || rows.Length != enabled.Length) return false;
            if (!Open(playerSeat, title, pick, back, null, choice, rows, enabled, null, null)) return false;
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

        /// <summary>Closes that seat's panel as "back" (the probe opens one panel after another).</summary>
        internal static void Close(int playerSeat)
        {
            for (int i = s_open.Count - 1; i >= 0; i--)
                if (s_open[i].Id == playerSeat) Finish(s_open[i], false);
        }

        private static bool Open(int playerSeat, string question, string yes, string no, Action<bool> answer, Action<int> choice, string[] rows, bool[] enabled,
            Card[] cards, string[] rowNames)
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
                Build(seat, question, yes, no, rows, cards, rowNames);
                seat.Yes = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UISelect, seat.Player);
                seat.No = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UICancel, seat.Player);
                if (rows != null || cards != null)
                {
                    seat.Up = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIUp, seat.Player);
                    seat.Down = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIDown, seat.Player);
                    seat.Index = Math.Max(0, Array.IndexOf(enabled, true));
                }
                if (rows != null) Mark(seat);
                if (cards != null)
                {
                    seat.Left = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UILeft, seat.Player);
                    seat.Right = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIRight, seat.Player);
                }
                // Drop the press that opened it (and anything held): a held button stays claimed until released.
                Discard(seat.Yes);
                Discard(seat.No);
                Discard(seat.Up);
                Discard(seat.Down);
                Discard(seat.Left);
                Discard(seat.Right);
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
                    Discard(seat.Left);
                    Discard(seat.Right);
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
                else if (seat.Cards != null)
                {
                    int across = (Pressed(seat.Left) ? -1 : 0) + (Pressed(seat.Right) ? 1 : 0);
                    int down = (Pressed(seat.Up) ? -1 : 0) + (Pressed(seat.Down) ? 1 : 0);
                    if (across != 0 || down != 0)
                    {
                        StepGrid(seat, across, down);
                        MarkGrid(seat);
                        Ui.PlaySound(GameOneShotAudioTag.UIHighlight);
                    }
                    if (yes && !seat.Enabled[seat.Index]) yes = false;
                }
                if (no) Finish(seat, false);
                else if (yes) Finish(seat, true);
            }

            bool show = !hidden && s_open.Count > 0;
            if (s_canvas.enabled != show) s_canvas.enabled = show;
            foreach (Canvas view in s_views)
                if (view != null && view.enabled != show) view.enabled = show;
            if (!show) return;
            int order = Ui.BaseOrder() + 10;
            s_canvas.sortingOrder = order;
            s_sorted.Clear();
            s_sorted.AddRange(s_open);
            s_sorted.Sort(delegate(Seat x, Seat y) { return x.Id.CompareTo(y.Id); });
            // Each panel in its seat's ChefCam view (a panel whose view goes comes back to the screen first), else on the screen.
            bool views = Labels.ViewCanvases(s_views, "LF_Prompt", order, s_canvas.transform);
            for (int i = 0; i < s_sorted.Count; i++)
            {
                int at = views ? Labels.ViewOf(s_sorted[i].Chefs) : -1;
                Transform parent = at >= 0 ? s_views[at].transform : s_canvas.transform;
                if (s_sorted[i].Rect.parent != parent) s_sorted[i].Rect.SetParent(parent, false);
            }
            float now = Time.unscaledTime;
            Lay(s_canvas.transform, now);
            foreach (Canvas view in s_views) Lay(view.transform, now);
        }

        /// <summary>The panels on one canvas side by side along its bottom, in seat order; shrunk together when wider than it (two shop grids).</summary>
        private static void Lay(Transform canvas, float now)
        {
            float total = -Gap;
            for (int i = 0; i < s_sorted.Count; i++)
                if (s_sorted[i].Rect.parent == canvas) total += s_sorted[i].Width + Gap;
            if (total <= 0f) return;
            float fit = Mathf.Min(1f, Mathf.Max(1f, ((RectTransform)canvas).rect.width - 40f) / total);
            float left = -total * 0.5f * fit;
            for (int i = 0; i < s_sorted.Count; i++)
            {
                Seat seat = s_sorted[i];
                if (seat.Rect.parent != canvas) continue;
                seat.Rect.anchoredPosition = new Vector2(left + seat.Width * 0.5f * fit, Bottom);
                left += (seat.Width + Gap) * fit;
                float t = Mathf.Clamp01((now - seat.Opened) / 0.15f);
                float pop = Mathf.Lerp(0.85f, 1f, 1f - (1f - t) * (1f - t)) * fit;
                seat.Rect.localScale = new Vector3(pop, pop, 1f);
                seat.Group.alpha = t;
                if (seat.Cards != null) AnimateGrid(seat, now);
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

        private static bool Pressed(ILogicalButton button)
        {
            return button != null && button.JustPressed();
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

        // The picked row highlighted, bold and marked; locked rows faded, icons with them.
        private static void Mark(Seat seat)
        {
            for (int i = 0; i < seat.Rows.Count; i++)
            {
                Line row = seat.Rows[i];
                bool on = i == seat.Index;
                if (row.Back != null) row.Back.color = on ? Picked : Color.clear;
                if (row.Marker != null) row.Marker.color = on ? Ui.Ink : Color.clear;
                for (int p = 0; p < row.Parts.Count; p++)
                {
                    Graphic g = row.Parts[p];
                    if (g == null) continue;
                    Color c = row.Base[p];
                    if (!seat.Enabled[i]) c.a *= 0.4f;
                    g.color = c;
                    Text t = g as Text;
                    if (t != null) t.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                }
            }
        }

        /// <summary>
        /// Words and icons (<see cref="Labels.I"/>) along a layout row; a tab pushes what follows to the right edge.
        /// Words wrap when the row is short of room.
        /// </summary>
        private static void Fill(Transform row, string markup, int size, float icon, TextAnchor align, Line into)
        {
            string[] cells = (markup ?? "").Split('\t');
            for (int c = 0; c < cells.Length; c++)
            {
                if (c > 0) Ui.Child(row, "LF_Push").gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                string[] bits = cells[c].Split(Labels.Mark);
                for (int i = 0; i < bits.Length; i++)
                {
                    if (bits[i].Length == 0) continue;
                    Sprite sprite;
                    Color colour;
                    Graphic g;
                    if (i % 2 == 1 && Icons.Get(bits[i], out sprite, out colour))
                    {
                        Image image = Ui.AddImage(row, "LF_Icon", sprite, colour);
                        image.type = Image.Type.Simple;
                        image.preserveAspect = true;
                        LayoutElement layout = image.gameObject.AddComponent<LayoutElement>();
                        // A coin sits beside its number like a currency mark, smaller than the pictures.
                        layout.preferredWidth = layout.preferredHeight = bits[i] == "coin" ? icon * 0.7f : icon;
                        // Pale icons (salt, milk) need an edge on the paper.
                        Outline rim = image.gameObject.AddComponent<Outline>();
                        rim.effectColor = new Color(0.22f, 0.15f, 0.11f, 0.6f);
                        rim.effectDistance = new Vector2(1.5f, -1.5f);
                        g = image;
                    }
                    else
                    {
                        Text text = Ui.AddText(row, GameArt.Header, size, Ui.Ink, align);
                        text.horizontalOverflow = HorizontalWrapMode.Wrap;
                        text.text = i % 2 == 1 ? Icons.Word(bits[i]) : bits[i];
                        g = text;
                    }
                    into.Parts.Add(g);
                    into.Base.Add(g.color);
                }
            }
        }

        private static void Build(Seat seat, string question, string yes, string no, string[] rows, Card[] cards, string[] rowNames)
        {
            Font font = GameArt.Header;
            Image panel = Ui.AddImage(s_canvas.transform, "LF_PromptPanel", GameArt.RoundBox, Ui.Paper);
            RectTransform rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(Width, 160f);
            seat.Width = rows != null ? ListWidth : Width;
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

            question = question ?? "";
            if (question.IndexOf(Labels.Mark) < 0)
            {
                Text text = Ui.AddText(rect, font, TextSize, Ui.Ink, TextAnchor.MiddleCenter);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.text = question;
            }
            else
                foreach (string part in question.Split('\n'))
                    Fill(Ui.Row(rect, "LF_Title", 8f), part, TextSize, RowIcon, TextAnchor.MiddleCenter, new Line());
            if (rows != null)
            {
                rect.sizeDelta = new Vector2(ListWidth, 160f);
                RectTransform list = Ui.Child(rect, "LF_Rows");
                VerticalLayoutGroup stack = list.gameObject.AddComponent<VerticalLayoutGroup>();
                stack.spacing = 3f;
                stack.childControlWidth = stack.childControlHeight = true;
                stack.childForceExpandWidth = true;
                stack.childForceExpandHeight = false;
                Sprite arrow = GameArt.Shape("arrow");
                foreach (string markup in rows)
                {
                    var line = new Line();
                    RectTransform row = Ui.Row(list, "LF_Row", 10f);
                    HorizontalLayoutGroup across = row.GetComponent<HorizontalLayoutGroup>();
                    across.childAlignment = TextAnchor.MiddleLeft;
                    across.padding = new RectOffset(8, 14, 2, 2);
                    row.gameObject.AddComponent<LayoutElement>().minHeight = RowIcon + 6f;
                    line.Back = Ui.AddImage(row, "LF_Back", GameArt.RoundBox, Color.clear);
                    line.Back.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    Ui.Stretch(line.Back.rectTransform);
                    line.Marker = Ui.AddImage(row, "LF_Marker", arrow, Color.clear);
                    line.Marker.preserveAspect = true;
                    LayoutElement mark = line.Marker.gameObject.AddComponent<LayoutElement>();
                    mark.preferredWidth = mark.preferredHeight = RowIcon * 0.55f;
                    Fill(row, markup, TextSize - 6, RowIcon, TextAnchor.MiddleLeft, line);
                    seat.Rows.Add(line);
                }
            }

            if (cards != null) BuildGrid(seat, rect, cards, rowNames);

            RectTransform legend = Ui.Row(rect, "LF_Legend", 10f);
            GameArt.AddButtonIcon(legend, PlayerInputLookup.LogicalButtonID.UISelect, seat.Player, IconSize, "A", font);
            seat.YesText = Ui.AddText(legend, font, TextSize - 4, Ui.Ink, TextAnchor.MiddleLeft);
            seat.YesText.text = seat.YesLabel = yes ?? "";
            Ui.Child(legend, "LF_Space").gameObject.AddComponent<LayoutElement>().preferredWidth = 28f;
            GameArt.AddButtonIcon(legend, PlayerInputLookup.LogicalButtonID.UICancel, seat.Player, IconSize, "B", font);
            Ui.AddText(legend, font, TextSize - 4, Ui.Ink, TextAnchor.MiddleLeft).text = no ?? "";
        }
    }
}
