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

        // The signature of what is shown.
        private static int s_lastDay = -1, s_lastHour = -1, s_lastMinute = -1, s_lastCoins = int.MinValue, s_lastRep = -1;
        private static string s_lastWeather, s_lastCode;
        private static bool s_lastOpen;

        public static void Show(bool on)
        {
            Ui.Ensure();
            s_wanted = on;
        }

        public static void Refresh(World w)
        {
            if (w == null) return;
            Ui.Ensure();
            if (!Build()) return;
            int day = Sim.Day(w), hour = Sim.Hour(w), minute = Sim.Minute(w);
            string code = Lang.Code;
            bool same = s_hasData && day == s_lastDay && hour == s_lastHour && minute == s_lastMinute && w.coins == s_lastCoins
                && w.reputation == s_lastRep && w.weather == s_lastWeather && w.restaurantOpen == s_lastOpen && code == s_lastCode;
            if (same) return;
            s_lastDay = day;
            s_lastHour = hour;
            s_lastMinute = minute;
            s_lastCoins = w.coins;
            s_lastRep = w.reputation;
            s_lastWeather = w.weather;
            s_lastOpen = w.restaurantOpen;
            s_lastCode = code;
            s_hasData = true;

            Font font = GameArt.Header;
            s_day.text = Lang.F("Day {0}", "Ngày {0}", day.ToString(CultureInfo.InvariantCulture));
            s_time.text = hour.ToString("00", CultureInfo.InvariantCulture) + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
            s_weather.text = WeatherWord(w.weather);
            s_weatherIcon.color = WeatherColour(w.weather);
            s_coins.text = w.coins.ToString(CultureInfo.InvariantCulture);
            float stars = Mathf.Clamp(w.reputation / 200f, 0f, 5f);
            for (int i = 0; i < s_stars.Length; i++) s_stars[i].fillAmount = Mathf.Clamp01(stars - i);
            s_open.text = w.restaurantOpen ? Lang.T("OPEN", "MỞ CỬA") : Lang.T("CLOSED", "ĐÓNG CỬA");
            s_openPill.color = w.restaurantOpen ? new Color(0.27f, 0.66f, 0.3f, 1f) : new Color(0.78f, 0.27f, 0.22f, 1f);
            foreach (Text text in new[] { s_day, s_time, s_weather, s_coins, s_open })
                if (text.font != font) text.font = font;
        }

        private static string WeatherWord(string weather)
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

            RectTransform coins = Ui.Row(rect, "LF_Coins", 8f);
            Image coin = Icon(coins, GameArt.Disc, new Color(0.96f, 0.72f, 0.16f, 1f), 26f);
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
