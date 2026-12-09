using System;
using System.Collections.Generic;
using System.Globalization;
using LastFrontier.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.UI
{
    /// <summary>
    /// The cards: the dawn results (yesterday's money and service as icons and numbers), and notices (a chapter
    /// reached, an event announced, the festival) as a ribbon, a big icon and a line. Paper tickets top centre
    /// under the HUD; each pops in, stays a few seconds and fades, the next one waits its turn; play goes on under them.
    /// </summary>
    public static class Results
    {
        private const float Life = 9f, FadeIn = 0.25f, FadeOut = 0.7f, Pop = 0.35f;
        private static readonly Color Green = new Color(0.3f, 0.62f, 0.2f, 1f), Red = new Color(0.78f, 0.25f, 0.2f, 1f);

        private static Canvas s_canvas;
        private static RectTransform s_card;
        private static CanvasGroup s_group;
        private static float s_start, s_end;
        private static readonly Queue<KeyValuePair<float, Action>> s_queue = new Queue<KeyValuePair<float, Action>>();

        /// <summary>Day <paramref name="day"/>'s card; <paramref name="y"/> = the day before (null: just the day).</summary>
        public static void Show(int day, Ledger y)
        {
            Enqueue(y != null ? Life : 4f, delegate { Build(day, y); });
        }

        /// <summary>A notice: <paramref name="ribbon"/> on a coloured ribbon, a big icon (Icons key), a headline and a line under it.</summary>
        public static void Notice(string ribbon, Color colour, string icon, string headline, string line)
        {
            Enqueue(Life, delegate { BuildNotice(ribbon, colour, icon, headline, line); });
        }

        private static void Enqueue(float life, Action build)
        {
            Ui.Ensure();
            if (s_canvas == null)
            {
                s_canvas = Ui.MakeCanvas("LF_Results", Ui.BaseOrder() + 3);
                s_canvas.enabled = false;
            }
            s_queue.Enqueue(new KeyValuePair<float, Action>(life, build));
            if (s_card == null) Next();
        }

        private static void Next()
        {
            if (s_queue.Count == 0) return;
            KeyValuePair<float, Action> next = s_queue.Dequeue();
            next.Value();
            s_start = Time.unscaledTime;
            s_end = s_start + next.Key;
        }

        internal static void Frame(bool hidden)
        {
            if (s_canvas == null) return;
            float now = Time.unscaledTime;
            if (s_card != null && now >= s_end)
            {
                UnityEngine.Object.Destroy(s_card.gameObject);
                s_card = null;
                Next();
            }
            bool show = !hidden && s_card != null;
            if (s_canvas.enabled != show) s_canvas.enabled = show;
            if (!show) return;
            s_canvas.sortingOrder = Ui.BaseOrder() + 3;
            s_group.alpha = Mathf.Min(Mathf.Clamp01((now - s_start) / FadeIn), Mathf.Clamp01((s_end - now) / FadeOut));
            // Lands with a small overshoot (ease-out-back), like the game's own result stamps.
            float u = Mathf.Clamp01((now - s_start) / Pop) - 1f;
            float scale = Mathf.LerpUnclamped(0.8f, 1f, 1f + 2.70158f * u * u * u + 1.70158f * u * u);
            s_card.localScale = new Vector3(scale, scale, 1f);
        }

        private static void BuildNotice(string ribbonText, Color colour, string icon, string headline, string line)
        {
            Card();
            Ribbon(ribbonText, colour);
            Sprite sprite;
            Color tint;
            if (Icons.Get(icon, out sprite, out tint))
            {
                Image image = Ui.AddImage(s_card, "LF_Big", sprite, tint);
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                LayoutElement layout = image.gameObject.AddComponent<LayoutElement>();
                layout.preferredWidth = layout.preferredHeight = 96f;
                Outline rim = image.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.55f);
                rim.effectDistance = new Vector2(2f, -2f);
            }
            if (!string.IsNullOrEmpty(headline)) Ui.AddText(s_card, GameArt.Header, 38, Ui.Ink, TextAnchor.MiddleCenter).text = headline;
            if (string.IsNullOrEmpty(line)) return;
            Text text = Ui.AddText(s_card, GameArt.Body, 24, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.85f), TextAnchor.MiddleCenter);
            text.text = line;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.gameObject.AddComponent<LayoutElement>().preferredWidth = 620f;
        }

        private static void Ribbon(string text, Color colour)
        {
            Image ribbon = Ui.AddImage(s_card, "LF_Ribbon", GameArt.RoundBox, colour);
            HorizontalLayoutGroup pill = ribbon.gameObject.AddComponent<HorizontalLayoutGroup>();
            pill.padding = new RectOffset(34, 34, 4, 6);
            pill.childControlWidth = pill.childControlHeight = true;
            pill.childForceExpandWidth = pill.childForceExpandHeight = false;
            Ui.AddText(ribbon.transform, GameArt.Header, 44, Color.white, TextAnchor.MiddleCenter).text = text.ToUpper(CultureInfo.CurrentCulture);
        }

        private static void Card()
        {
            Image card = Ui.AddImage(s_canvas.transform, "LF_Card", GameArt.RoundBox, Ui.Paper);
            s_card = card.rectTransform;
            s_card.anchorMin = s_card.anchorMax = s_card.pivot = new Vector2(0.5f, 1f);
            s_card.anchoredPosition = new Vector2(0f, -120f);
            s_group = card.gameObject.AddComponent<CanvasGroup>();
            s_group.alpha = 0f;
            s_group.blocksRaycasts = s_group.interactable = false;
            Shadow shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -6f);
            VerticalLayoutGroup column = card.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(40, 40, 18, 22);
            column.spacing = 14f;
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = false;
            ContentSizeFitter fit = card.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private static void Build(int day, Ledger y)
        {
            Font body = GameArt.Body;
            Card();
            // The day on a red ribbon.
            Ribbon(Lang.F("Day {0}", "Ngày {0}", Num(day)), new Color(0.78f, 0.27f, 0.22f, 1f));
            if (y == null) return;

            Caption(s_card, body, Lang.T("Yesterday", "Hôm qua"));

            int net = y.income - y.expense;
            RectTransform money = Ui.Row(s_card, "LF_Money", 44f);
            Tile(money, "coin", "+" + Num(y.income), Green, 40, Lang.T("Earned", "Thu"));
            Tile(money, "coin", "−" + Num(y.expense), Red, 40, Lang.F("Spent (upkeep {0})", "Chi (phí duy trì {0})", Num(y.upkeep)));
            Tile(money, "coin", Signed(net), net >= 0 ? Green : Red, 56, Lang.T("Net", "Lãi"));

            Image rule = Ui.AddImage(s_card, "LF_Rule", null, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.18f));
            LayoutElement line = rule.gameObject.AddComponent<LayoutElement>();
            line.preferredHeight = 3f;
            line.preferredWidth = 560f;

            RectTransform service = Ui.Row(s_card, "LF_Service", 36f);
            Tile(service, "tick", Num(y.served), Ui.Ink, 36, Lang.T("Served", "Phục vụ"));
            Tile(service, "cross", Num(y.lost), y.lost > 0 ? Red : Ui.Ink, 36, Lang.T("Left", "Bỏ về"));
            Tile(service, "crate", Num(y.sold), Ui.Ink, 36, Lang.T("Sold", "Đã bán"));
            Tile(service, "wheat", Num(y.harvested), Ui.Ink, 36, Lang.T("Harvested", "Thu hoạch"));
            Tile(service, "star", Signed(y.rep), y.rep >= 0 ? Green : Red, 36, Lang.T("Reputation", "Danh tiếng"));

            Caption(s_card, body, Lang.T("Market prices have changed.", "Giá chợ đã thay đổi."));
        }

        // An icon and a number over a small caption.
        private static void Tile(Transform row, string icon, string value, Color colour, int size, string caption)
        {
            RectTransform tile = Ui.Child(row, "LF_Tile");
            VerticalLayoutGroup column = tile.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 0f;
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = false;
            RectTransform top = Ui.Row(tile, "LF_Top", 6f);
            Sprite sprite;
            Color tint;
            if (Icons.Get(icon, out sprite, out tint))
            {
                Image image = Ui.AddImage(top, "LF_Icon", sprite, tint);
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                LayoutElement layout = image.gameObject.AddComponent<LayoutElement>();
                layout.preferredWidth = layout.preferredHeight = size * 1.05f;
                Outline rim = image.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.55f);
                rim.effectDistance = new Vector2(1.5f, -1.5f);
            }
            Ui.AddText(top, GameArt.Header, size, colour, TextAnchor.MiddleCenter).text = value;
            Text label = Ui.AddText(tile, GameArt.Body, 20, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.7f), TextAnchor.MiddleCenter);
            label.text = caption;
        }

        private static void Caption(Transform parent, Font font, string text)
        {
            Ui.AddText(parent, font, 22, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.75f), TextAnchor.MiddleCenter).text = text;
        }

        private static string Num(int n)
        {
            return n.ToString(CultureInfo.InvariantCulture);
        }

        private static string Signed(int n)
        {
            return n > 0 ? "+" + Num(n) : n < 0 ? "−" + Num(-n) : "0";
        }
    }
}
