using System;
using System.Globalization;
using LastFrontier.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.UI
{
    /// <summary>
    /// The top strip: Day N · HH:MM · weather · coins · reputation stars · Open/Closed. Top right,
    /// clear of the game's order tickets along the top left. Rebuilt only when a shown value changes.
    /// </summary>
    public static class Hud
    {
        private const int TextSize = 30;

        private static bool s_wanted, s_hasData;
        private static Canvas s_canvas;
        private static Text s_day, s_time, s_weather, s_coins, s_open;
        private static Image s_weatherIcon, s_openPill;
        private static readonly Image[] s_stars = new Image[5];
        private static RectTransform s_coinRow, s_eventRow;
        private static readonly Image[] s_eventIcon = new Image[Defs.MaxEvents], s_eventWhen = new Image[Defs.MaxEvents];
        private static string s_lastEvent;
        // "+48" / "-150" under the coins for a moment after each change (in place of a toast per sale).
        private sealed class Pop
        {
            internal Text Text;
            internal float Born;
        }
        private static readonly System.Collections.Generic.List<Pop> s_pops = new System.Collections.Generic.List<Pop>();
        private const float PopLife = 1.6f;

        // The signature of what is shown.
        private static int s_lastDay = -1, s_lastHour = -1, s_lastMinute = -1, s_lastCoins = int.MinValue, s_lastRep = -1;
        private static string s_lastWeather, s_lastCode;
        private static bool s_lastOpen, s_lastLayout;

        public static void Show(bool on)
        {
            Ui.Ensure();
            s_wanted = on;
            // A new session: hide the strip until its own data comes, and no coin pop against the last session's coins.
            if (on) { s_hasData = false; s_lastCoins = int.MinValue; s_lastDay = -1; }
        }

        public static void Refresh(World w)
        {
            if (w == null) return;
            Ui.Ensure();
            if (!Build()) return;
            int day = Sim.Day(w), hour = Sim.Hour(w), minute = Sim.Minute(w);
            string code = Lang.Code;
            if (s_hasData && w.coins != s_lastCoins) PopCoins(w.coins - s_lastCoins);
            string evt = "";
            if (w.events != null)
                foreach (Core.Event e in w.events)
                    if (e != null) evt += e.kind + "|" + e.good + "|" + (e.day > day ? "t" : "n") + (e.fixedUp ? "f" : "") + ";";
            bool same = evt == s_lastEvent && s_hasData && day == s_lastDay && hour == s_lastHour && minute == s_lastMinute && w.coins == s_lastCoins
                && w.reputation == s_lastRep && w.weather == s_lastWeather && w.restaurantOpen == s_lastOpen && w.layoutMode == s_lastLayout && code == s_lastCode;
            if (same) return;
            s_lastDay = day;
            s_lastHour = hour;
            s_lastMinute = minute;
            s_lastCoins = w.coins;
            s_lastRep = w.reputation;
            s_lastWeather = w.weather;
            s_lastOpen = w.restaurantOpen;
            s_lastLayout = w.layoutMode;
            s_lastCode = code;
            s_lastEvent = evt;
            s_hasData = true;
            ShowEvent(w);

            Font font = GameArt.Header;
            s_day.text = Lang.F("Day {0}", "Ngày {0}", day.ToString(CultureInfo.InvariantCulture));
            s_time.text = hour.ToString("00", CultureInfo.InvariantCulture) + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
            s_weather.text = WeatherWord(w.weather);
            s_weatherIcon.color = WeatherColour(w.weather);
            s_coins.text = w.coins.ToString(CultureInfo.InvariantCulture);
            float stars = Mathf.Clamp(w.reputation / 200f, 0f, 5f);
            for (int i = 0; i < s_stars.Length; i++) s_stars[i].fillAmount = Mathf.Clamp01(stars - i);
            // Rearranging keeps the restaurant closed, so the pill says that instead.
            s_open.text = w.layoutMode ? Lang.T("LAYOUT", "SẮP XẾP") : w.restaurantOpen ? Lang.T("OPEN", "MỞ CỬA") : Lang.T("CLOSED", "ĐÓNG CỬA");
            s_openPill.color = w.layoutMode ? new Color(0.25f, 0.5f, 0.85f, 1f) : w.restaurantOpen ? new Color(0.27f, 0.66f, 0.3f, 1f) : new Color(0.78f, 0.27f, 0.22f, 1f);
            foreach (Text text in new[] { s_day, s_time, s_weather, s_coins, s_open })
                if (text.font != font) text.font = font;
        }

        internal static string WeatherWord(string weather)
        {
            switch (weather)
            {
                case "sun": return Lang.T("Sunny", "Nắng");
                case "cloud": return Lang.T("Cloudy", "Nhiều mây");
                case "rain": return Lang.T("Rain", "Mưa");
                case "storm": return Lang.T("Storm", "Bão");
                default: return weather ?? "";
            }
        }

        private static Color WeatherColour(string weather)
        {
            switch (weather)
            {
                case "cloud": return new Color(0.72f, 0.75f, 0.8f, 1f);
                case "rain": return new Color(0.33f, 0.58f, 0.92f, 1f);
                case "storm": return new Color(0.45f, 0.38f, 0.62f, 1f);
                default: return new Color(1f, 0.76f, 0.18f, 1f);
            }
        }

        internal static void Frame(bool hidden)
        {
            if (s_canvas == null) return;
            bool show = s_wanted && s_hasData && !hidden;
            if (show) s_canvas.sortingOrder = Ui.BaseOrder() + 1;
            if (s_canvas.enabled != show) s_canvas.enabled = show;
            float now = Time.unscaledTime;
            for (int i = s_pops.Count - 1; i >= 0; i--)
            {
                Pop pop = s_pops[i];
                float age = now - pop.Born;
                if (pop.Text == null || age > PopLife)
                {
                    if (pop.Text != null) UnityEngine.Object.Destroy(pop.Text.gameObject);
                    s_pops.RemoveAt(i);
                    continue;
                }
                pop.Text.rectTransform.anchoredPosition = new Vector2(0f, -8f - 36f * Mathf.Sqrt(age / PopLife));
                Color c = pop.Text.color;
                c.a = Mathf.Clamp01((PopLife - age) / 0.5f);
                pop.Text.color = c;
            }
        }

        // The warned or running events: each one's icon, with a clock while it is still tomorrow's.
        private static void ShowEvent(World w)
        {
            int shown = 0;
            if (w.events != null)
                foreach (Core.Event e in w.events)
                {
                    if (e == null || (e.kind == "breakdown" && e.fixedUp) || shown >= s_eventIcon.Length) continue;
                    string key = e.kind == "drought" ? "drop" : e.kind == "shortage" ? "good:" + e.good : e.kind == "breakdown" ? "cross" : "star";
                    Sprite sprite;
                    Color colour;
                    if (!Icons.Get(key, out sprite, out colour)) Icons.Get("cross", out sprite, out colour);
                    s_eventIcon[shown].sprite = sprite;
                    s_eventIcon[shown].color = colour;
                    s_eventIcon[shown].gameObject.SetActive(true);
                    s_eventWhen[shown].gameObject.SetActive(e.day > Sim.Day(w));
                    shown++;
                }
            for (int i = shown; i < s_eventIcon.Length; i++)
            {
                s_eventIcon[i].gameObject.SetActive(false);
                s_eventWhen[i].gameObject.SetActive(false);
            }
            s_eventRow.gameObject.SetActive(shown > 0);
        }

        private static void PopCoins(int delta)
        {
            if (s_coinRow == null || delta == 0) return;
            Text text = Ui.AddText(s_coinRow, GameArt.Header, TextSize, delta > 0 ? new Color(0.32f, 0.72f, 0.2f, 1f) : new Color(0.8f, 0.25f, 0.2f, 1f), TextAnchor.UpperCenter);
            text.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(200f, TextSize + 8f);
            text.text = (delta > 0 ? "+" : "") + delta.ToString(CultureInfo.InvariantCulture);
            Outline outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Ui.Paper;
            outline.effectDistance = new Vector2(2f, -2f);
            s_pops.Add(new Pop { Text = text, Born = Time.unscaledTime });
        }

        private static bool Build()
        {
            if (s_canvas != null) return true;
            s_canvas = Ui.MakeCanvas("LF_Hud", Ui.BaseOrder() + 1);
            s_canvas.enabled = false;
            Font font = GameArt.Header;

            Image strip = Ui.AddImage(s_canvas.transform, "LF_Strip", GameArt.RoundBox, Ui.Paper);
            RectTransform rect = strip.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -18f);
            Shadow shadow = strip.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -4f);
            HorizontalLayoutGroup row = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(22, 14, 8, 8);
            row.spacing = 22f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            ContentSizeFitter fit = strip.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            s_day = Ui.AddText(rect, font, TextSize, Ui.Ink, TextAnchor.MiddleCenter);
            s_time = Ui.AddText(rect, font, TextSize, Ui.Ink, TextAnchor.MiddleCenter);

            RectTransform weather = Ui.Row(rect, "LF_Weather", 8f);
            s_weatherIcon = Icon(weather, GameArt.Disc, Color.white, 24f);
            s_weather = Ui.AddText(weather, font, TextSize, Ui.Ink, TextAnchor.MiddleCenter);

            // The event chip: a warm pill with the event's icon (and a clock while it is announced for tomorrow).
            Image chip = Ui.AddImage(rect, "LF_Event", GameArt.RoundBox, new Color(0.98f, 0.82f, 0.55f, 1f));
            HorizontalLayoutGroup chipRow = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            chipRow.padding = new RectOffset(10, 10, 4, 4);
            chipRow.spacing = 4f;
            chipRow.childControlWidth = chipRow.childControlHeight = true;
            chipRow.childForceExpandWidth = chipRow.childForceExpandHeight = false;
            s_eventRow = chip.rectTransform;
            for (int i = 0; i < s_eventIcon.Length; i++)
            {
                s_eventIcon[i] = Icon(s_eventRow, GameArt.Shape("cross"), Color.white, 30f);
                s_eventWhen[i] = Icon(s_eventRow, GameArt.Shape("clock"), Ui.Ink, 22f);
            }
            s_eventRow.gameObject.SetActive(false);

            RectTransform coins = Ui.Row(rect, "LF_Coins", 8f);
            s_coinRow = coins;
            Image coin = Icon(coins, GameArt.Shape("coin"), Icons.Coin, 28f);
            Outline rim = coin.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.6f, 0.38f, 0.05f, 1f);
            rim.effectDistance = new Vector2(1.5f, -1.5f);
            s_coins = Ui.AddText(coins, font, TextSize, Ui.Ink, TextAnchor.MiddleCenter);

            RectTransform stars = Ui.Row(rect, "LF_Stars", 2f);
            for (int i = 0; i < s_stars.Length; i++)
            {
                Image back = Icon(stars, GameArt.Star, new Color(0.22f, 0.15f, 0.11f, 0.25f), 26f);
                Image fill = Ui.AddImage(back.transform, "LF_Fill", GameArt.Star, new Color(1f, 0.74f, 0.12f, 1f));
                Ui.Stretch(fill.rectTransform);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                s_stars[i] = fill;
            }

            s_openPill = Ui.AddImage(rect, "LF_Open", GameArt.RoundBox, Color.white);
            HorizontalLayoutGroup pill = s_openPill.gameObject.AddComponent<HorizontalLayoutGroup>();
            pill.padding = new RectOffset(16, 16, 4, 4);
            pill.childControlWidth = pill.childControlHeight = true;
            pill.childForceExpandWidth = pill.childForceExpandHeight = false;
            s_open = Ui.AddText(s_openPill.transform, font, TextSize - 4, Color.white, TextAnchor.MiddleCenter);
            return true;
        }

        private static Image Icon(Transform row, Sprite sprite, Color colour, float size)
        {
            Image image = Ui.AddImage(row, "LF_Icon", sprite, colour);
            image.preserveAspect = true;
            LayoutElement layout = image.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = layout.preferredHeight = size;
            return image;
        }
    }
}
