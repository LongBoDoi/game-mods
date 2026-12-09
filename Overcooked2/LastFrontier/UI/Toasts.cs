using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.UI
{
    /// <summary>Short messages stacked bottom-left (newest lowest), above the game's score; each fades after about 4 s.</summary>
    public static class Toasts
    {
        private const float Life = 4f, FadeIn = 0.2f, FadeOut = 0.6f;
        private const int MaxShown = 6, TextSize = 28;
        private const float MaxWidth = 620f, PadX = 20f, PadY = 9f, Gap = 8f;
        // Clear of the game's coin/score counter in the bottom-left corner.
        private static readonly Vector2 Corner = new Vector2(32f, 190f);

        private sealed class Toast
        {
            internal float Start, End, Y, Height;
            internal bool Placed;
            internal RectTransform Rect;
            internal Image Back;
            internal Text Text;
        }

        private static readonly List<Toast> s_toasts = new List<Toast>();
        private static Canvas s_canvas;

        public static void Push(string text, float life = Life)
        {
            if (string.IsNullOrEmpty(text)) return;
            Ui.Ensure();
            if (s_canvas == null)
            {
                s_canvas = Ui.MakeCanvas("LF_Toasts", Ui.BaseOrder() + 2);
                s_canvas.enabled = false;
            }
            float now = Time.unscaledTime;
            var toast = new Toast { Start = now, End = now + life };
            toast.Back = Ui.AddImage(s_canvas.transform, "LF_Toast", GameArt.RoundBox, Ui.Dim);
            toast.Rect = toast.Back.rectTransform;
            toast.Rect.anchorMin = toast.Rect.anchorMax = toast.Rect.pivot = Vector2.zero;
            toast.Text = Ui.AddText(toast.Rect, GameArt.Body, TextSize, Ui.Cream, TextAnchor.MiddleLeft);
            toast.Text.text = text;
            float width = toast.Text.preferredWidth;
            if (width > MaxWidth - 2f * PadX)
            {
                toast.Text.horizontalOverflow = HorizontalWrapMode.Wrap;
                width = MaxWidth - 2f * PadX;
            }
            // The text's preferred height depends on its width when it wraps.
            RectTransform textRect = toast.Text.rectTransform;
            textRect.anchorMin = textRect.anchorMax = textRect.pivot = new Vector2(0f, 0.5f);
            textRect.sizeDelta = new Vector2(width, TextSize * 1.3f);
            textRect.anchoredPosition = new Vector2(PadX, 0f);
            toast.Height = Mathf.Max(TextSize * 1.3f, toast.Text.preferredHeight) + 2f * PadY;
            textRect.sizeDelta = new Vector2(width, toast.Height - 2f * PadY);
            toast.Rect.sizeDelta = new Vector2(width + 2f * PadX, toast.Height);
            s_toasts.Add(toast);
            // Too many: the oldest go early.
            for (int i = 0; i < s_toasts.Count - MaxShown; i++)
                s_toasts[i].End = Mathf.Min(s_toasts[i].End, now + FadeOut * 0.5f);
        }

        internal static void Frame(bool hidden)
        {
            if (s_canvas == null) return;
            float now = Time.unscaledTime;
            for (int i = s_toasts.Count - 1; i >= 0; i--)
                if (now >= s_toasts[i].End)
                {
                    if (s_toasts[i].Rect != null) Object.Destroy(s_toasts[i].Rect.gameObject);
                    s_toasts.RemoveAt(i);
                }
            bool show = !hidden && s_toasts.Count > 0;
            if (s_canvas.enabled != show) s_canvas.enabled = show;
            if (!show) return;
            s_canvas.sortingOrder = Ui.BaseOrder() + 2;
            float step = Mathf.Clamp01(Time.unscaledDeltaTime * 12f);
            float y = Corner.y;
            for (int i = s_toasts.Count - 1; i >= 0; i--)
            {
                Toast toast = s_toasts[i];
                if (toast.Rect == null) continue;
                // A new toast rises into place; older ones slide up to make room.
                if (!toast.Placed)
                {
                    toast.Y = y - toast.Height * 0.5f;
                    toast.Placed = true;
                }
                toast.Y = Mathf.Lerp(toast.Y, y, step);
                toast.Rect.anchoredPosition = new Vector2(Corner.x, toast.Y);
                float alpha = Mathf.Min(Mathf.Clamp01((now - toast.Start) / FadeIn), Mathf.Clamp01((toast.End - now) / FadeOut));
                Color back = Ui.Dim;
                back.a *= alpha;
                toast.Back.color = back;
                Color ink = Ui.Cream;
                ink.a = alpha;
                toast.Text.color = ink;
                y += toast.Height + Gap;
            }
        }
    }
}
