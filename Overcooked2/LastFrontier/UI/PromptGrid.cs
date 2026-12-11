using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LastFrontier.UI
{
    /// <summary>One card of a shop grid: a picture with a price tag and a corner badge; the detail panel shows the picked card's lines.</summary>
    public sealed class Card
    {
        public string Icon = "", Price = "", Badge = "", Detail = "";
        public int Row;
        public bool Enabled = true;
        public Color Tint = new Color(0.96f, 0.9f, 0.78f, 1f);
    }

    /// <summary>
    /// The shop grid (general store, builder): rows of picture cards on the left, the picked card's name, effect and
    /// price on the right. Left/right moves along a row, up/down between rows.
    /// </summary>
    public static partial class Prompt
    {
        private const float TileW = 150f, TileH = 128f, TileGap = 10f, LabelW = 150f, DetailW = 320f, BigIcon = 104f;
        private static readonly Color Gold = new Color(1f, 0.74f, 0.12f, 1f);

        private sealed class Tile
        {
            internal RectTransform Inner;
            internal Image Frame;
            internal CanvasGroup Group;
        }

        /// <summary>
        /// A shop grid for that seat. Cards with the same Row share a line, in order; <paramref name="rowNames"/> (may be null)
        /// labels the lines. <paramref name="bought"/>: reopened after a buy, the picked card jumps and shows "+1".
        /// </summary>
        public static bool Grid(int playerSeat, string title, Card[] cards, string[] rowNames, string pick, string back, Action<int> choice,
            int start = -1, bool bought = false)
        {
            if (cards == null || cards.Length == 0) return false;
            var enabled = new bool[cards.Length];
            for (int i = 0; i < cards.Length; i++) enabled[i] = cards[i].Enabled;
            if (!Open(playerSeat, title, pick, back, null, choice, null, enabled, cards, rowNames)) return false;
            Seat seat = s_open[s_open.Count - 1];
            if (start >= 0 && start < cards.Length)
            {
                seat.Index = start;
                seat.Opened -= 0.15f;   // no pop-in on a reopen
            }
            else seat.Index = Math.Max(0, Array.IndexOf(enabled, true));
            if (bought) seat.Bought = Time.unscaledTime;
            MarkGrid(seat);
            return true;
        }

        private static void BuildGrid(Seat seat, RectTransform panel, Card[] cards, string[] rowNames)
        {
            seat.Cards = cards;
            // Lines in the order their first card comes.
            var order = new List<int>();
            foreach (Card c in cards)
                if (!order.Contains(c.Row)) order.Add(c.Row);
            int widest = 0;
            foreach (int r in order)
            {
                var line = new List<int>();
                for (int i = 0; i < cards.Length; i++)
                    if (cards[i].Row == r) line.Add(i);
                seat.Lines.Add(line);
                widest = Math.Max(widest, line.Count);
            }

            RectTransform body = Ui.Row(panel, "LF_Body", 16f);
            body.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            RectTransform grid = Ui.Child(body, "LF_Grid");
            VerticalLayoutGroup stack = grid.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = TileGap;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandWidth = stack.childForceExpandHeight = false;
            stack.childAlignment = TextAnchor.UpperLeft;
            bool named = rowNames != null;
            for (int l = 0; l < seat.Lines.Count; l++)
            {
                RectTransform row = Ui.Row(grid, "LF_Line", TileGap);
                row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                if (named)
                {
                    int r = order[l];
                    RectTransform cell = Ui.Child(row, "LF_LineName");
                    LayoutElement size = cell.gameObject.AddComponent<LayoutElement>();
                    size.preferredWidth = LabelW;
                    size.preferredHeight = TileH;
                    Text name = Ui.AddText(cell, GameArt.Header, 22, Ui.Ink, TextAnchor.MiddleLeft);
                    name.horizontalOverflow = HorizontalWrapMode.Wrap;
                    Ui.Stretch(name.rectTransform);
                    name.text = r >= 0 && r < rowNames.Length ? rowNames[r] ?? "" : "";
                }
                foreach (int i in seat.Lines[l]) seat.Tiles.Add(MakeTile(row, cards[i]));
            }
            // Tiles in card order (the lines may have taken them out of it).
            var byCard = new Tile[cards.Length];
            int t = 0;
            foreach (List<int> line in seat.Lines)
                foreach (int i in line) byCard[i] = seat.Tiles[t++];
            seat.Tiles.Clear();
            seat.Tiles.AddRange(byCard);

            Image detail = Ui.AddImage(body, "LF_Detail", GameArt.RoundBox, new Color(0.93f, 0.86f, 0.72f, 1f));
            LayoutElement dsize = detail.gameObject.AddComponent<LayoutElement>();
            dsize.preferredWidth = DetailW;
            dsize.minHeight = Math.Max(TileH * 2f + TileGap, seat.Lines.Count * (TileH + TileGap) - TileGap);
            VerticalLayoutGroup column = detail.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(18, 18, 16, 16);
            column.spacing = 10f;
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            seat.Detail = detail.rectTransform;
            seat.Shown = -1;

            seat.Width = 52f + (named ? LabelW + TileGap : 0f) + widest * (TileW + TileGap) - TileGap + 16f + DetailW;
            panel.sizeDelta = new Vector2(seat.Width, panel.sizeDelta.y);
        }

        private static Tile MakeTile(Transform row, Card card)
        {
            var tile = new Tile();
            RectTransform slot = Ui.Child(row, "LF_Card");
            LayoutElement size = slot.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = TileW;
            size.preferredHeight = TileH;
            tile.Inner = Ui.Child(slot, "LF_CardInner");
            Ui.Stretch(tile.Inner);
            tile.Group = tile.Inner.gameObject.AddComponent<CanvasGroup>();

            // The gold frame shows on the picked card only; the card sits on it, inset.
            tile.Frame = Ui.AddImage(tile.Inner, "LF_Frame", GameArt.RoundBox, Color.clear);
            RectTransform frame = tile.Frame.rectTransform;
            Ui.Stretch(frame);
            frame.offsetMin = new Vector2(-5f, -5f);
            frame.offsetMax = new Vector2(5f, 5f);
            Image back = Ui.AddImage(tile.Inner, "LF_Back", GameArt.RoundBox, card.Tint);
            Ui.Stretch(back.rectTransform);
            Shadow shadow = back.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.25f);
            shadow.effectDistance = new Vector2(0f, -3f);

            Sprite sprite;
            Color colour;
            if (Icons.Get(card.Icon, out sprite, out colour))
            {
                Image icon = Ui.AddImage(tile.Inner, "LF_Picture", sprite, colour);
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                RectTransform r = icon.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.sizeDelta = new Vector2(68f, 68f);
                r.anchoredPosition = new Vector2(0f, -12f);
                Outline rim = icon.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(0.22f, 0.15f, 0.11f, 0.6f);
                rim.effectDistance = new Vector2(1.5f, -1.5f);
            }
            else
            {
                // No picture: the name, so the card still says what it is.
                Text word = Ui.AddText(tile.Inner, GameArt.Header, 20, Ui.Ink, TextAnchor.MiddleCenter);
                word.horizontalOverflow = HorizontalWrapMode.Wrap;
                RectTransform r = word.rectTransform;
                Ui.Stretch(r);
                r.offsetMin = new Vector2(6f, 40f);
                r.offsetMax = new Vector2(-6f, -8f);
                word.text = Icons.Word(card.Icon);
            }

            // The price tag: a paper strip along the bottom (none on a card with no price).
            if (card.Price.Length == 0)
            {
                if (!card.Enabled) tile.Group.alpha = 0.5f;
                return tile;
            }
            Image tag = Ui.AddImage(tile.Inner, "LF_Tag", GameArt.RoundBox, new Color(1f, 0.98f, 0.93f, 0.95f));
            RectTransform tr = tag.rectTransform;
            tr.anchorMin = new Vector2(0f, 0f);
            tr.anchorMax = new Vector2(1f, 0f);
            tr.pivot = new Vector2(0.5f, 0f);
            tr.offsetMin = new Vector2(6f, 6f);
            tr.offsetMax = new Vector2(-6f, 40f);
            RectTransform price = Ui.Row(tag.rectTransform, "LF_Price", 2f);
            Ui.Stretch(price);
            Fill(price, card.Price, 24, 26f, TextAnchor.MiddleCenter, new Line());

            if (card.Badge.Length > 0)
            {
                RectTransform badge = Ui.Row(tile.Inner, "LF_Badge", 2f);
                badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 1f);
                badge.anchoredPosition = new Vector2(-6f, -4f);
                ContentSizeFitter fit = badge.gameObject.AddComponent<ContentSizeFitter>();
                fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                Fill(badge, card.Badge, 22, 24f, TextAnchor.MiddleRight, new Line());
            }
            if (!card.Enabled) tile.Group.alpha = 0.5f;
            return tile;
        }

        /// <summary>Up/down between lines (the nearest column), left/right along the line, round at the ends.</summary>
        private static void StepGrid(Seat seat, int across, int down)
        {
            int line = 0, col = 0;
            for (int l = 0; l < seat.Lines.Count; l++)
            {
                int c = seat.Lines[l].IndexOf(seat.Index);
                if (c >= 0) { line = l; col = c; }
            }
            if (down != 0)
            {
                line = (line + down + seat.Lines.Count) % seat.Lines.Count;
                col = Math.Min(col, seat.Lines[line].Count - 1);
            }
            int n = seat.Lines[line].Count;
            col = (col + across + n) % n;
            seat.Index = seat.Lines[line][col];
        }

        private static void MarkGrid(Seat seat)
        {
            for (int i = 0; i < seat.Tiles.Count; i++)
                if (seat.Tiles[i] != null && seat.Tiles[i].Frame != null)
                    seat.Tiles[i].Frame.color = i == seat.Index ? Gold : Color.clear;
            if (seat.Shown == seat.Index || seat.Detail == null) return;
            seat.Shown = seat.Index;
            for (int i = seat.Detail.childCount - 1; i >= 0; i--)
            {
                Transform child = seat.Detail.GetChild(i);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }
            Card card = seat.Cards[seat.Index];
            Sprite sprite;
            Color colour;
            if (Icons.Get(card.Icon, out sprite, out colour))
            {
                Image big = Ui.AddImage(seat.Detail, "LF_Big", sprite, colour);
                big.type = Image.Type.Simple;
                big.preserveAspect = true;
                LayoutElement size = big.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = size.preferredHeight = BigIcon;
                Outline rim = big.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(0.22f, 0.15f, 0.11f, 0.6f);
                rim.effectDistance = new Vector2(2f, -2f);
            }
            string[] lines = card.Detail.Split('\n');
            for (int i = 0; i < lines.Length; i++) Lines(seat.Detail, lines[i], i == 0 ? 30 : 24, i == 0 ? Ui.Ink : new Color(0.36f, 0.27f, 0.2f, 1f));
        }

        /// <summary>A line of words (wrapped to the column) or, with icons in it, a row of words and icons.</summary>
        private static void Lines(Transform column, string markup, int size, Color ink)
        {
            if (markup.Length == 0) return;
            if (markup.IndexOf(Labels.Mark) < 0)
            {
                Text text = Ui.AddText(column, GameArt.Header, size, ink, TextAnchor.MiddleCenter);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.text = markup;
                return;
            }
            Fill(Ui.Row(column, "LF_DetailRow", 6f), markup, size, size + 6f, TextAnchor.MiddleCenter, new Line());
        }

        /// <summary>The picked card bobs; after a buy it jumps and a "+1" rises off it.</summary>
        private static void AnimateGrid(Seat seat, float now)
        {
            for (int i = 0; i < seat.Tiles.Count; i++)
            {
                Tile tile = seat.Tiles[i];
                if (tile == null || tile.Inner == null) continue;
                bool on = i == seat.Index;
                float jump = 0f;
                if (on && seat.Bought > 0f)
                {
                    float t = (now - seat.Bought) / 0.35f;
                    if (t < 1f) jump = Mathf.Sin(t * Mathf.PI) * 0.18f;
                }
                float s = on ? 1.06f + jump : 1f;
                tile.Inner.localScale = new Vector3(s, s, 1f);
                tile.Inner.anchoredPosition = new Vector2(0f, on ? 3f + 3f * Mathf.Sin(now * 5f) : 0f);
            }
            if (seat.Bought <= 0f) return;
            float age = now - seat.Bought;
            if (seat.Plus == null && age < 0.9f && seat.Index < seat.Tiles.Count && seat.Tiles[seat.Index] != null)
            {
                seat.Plus = Ui.AddText(seat.Tiles[seat.Index].Inner, GameArt.Header, 40, new Color(0.3f, 0.75f, 0.3f, 1f), TextAnchor.MiddleCenter);
                seat.Plus.text = "+1";
                Outline rim = seat.Plus.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(1f, 1f, 1f, 0.9f);
                rim.effectDistance = new Vector2(2f, -2f);
            }
            if (seat.Plus == null) return;
            if (age >= 0.9f)
            {
                Object.Destroy(seat.Plus.gameObject);
                seat.Plus = null;
                seat.Bought = 0f;
                return;
            }
            seat.Plus.rectTransform.anchoredPosition = new Vector2(0f, 20f + age * 80f);
            Color c = seat.Plus.color;
            c.a = Mathf.Clamp01(1.6f - age * 1.8f);
            seat.Plus.color = c;
        }
    }
}
