using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ChefSkills.Specials;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Blind tickets (ROAD_AND_FARM_PROPOSAL.md §4.4): every machine covers each order card on its
    /// own bar with a "?" card while the order has more than RoadTuning.BlindTicketsReveal seconds
    /// left (the card's own timer: time left as a share x the card's time limit). Display only, and
    /// RoadKnobs.Has sees the twist on every machine, so nothing is sent.
    /// <para>The cover is a child of the bar, not of the card (the card recolours every Image under
    /// it while it animates), kept just above its card so the bounty and critic marks stay on top.
    /// The top strip of the dish tile stays clear: the card's time bar is there.</para>
    /// </summary>
    internal sealed class RoadBlind : ISpecialModule
    {
        private const float TimeStrip = 0.22f, Hug = 2f;
        private static readonly FieldInfo GuiWidgets = AccessTools.Field(typeof(RecipeFlowGUI), "m_widgets");
        private static readonly FieldInfo Expires = AccessTools.Field(typeof(ClientOrderControllerBase), "m_enableOrderExpiration");
        private static readonly Color CoverColour = new Color(0.14f, 0.13f, 0.18f, 1f);
        private static readonly Color InkColour = new Color(1f, 0.85f, 0.35f, 1f);

        private static readonly Dictionary<Component, RectTransform> s_covers = new Dictionary<Component, RectTransform>();
        private static readonly HashSet<Component> s_hidden = new HashSet<Component>();
        private static readonly List<Component> s_gone = new List<Component>();

        public void Register()
        {
            SpecialRuntime.LevelStarted += Clear;
            SpecialRuntime.LevelEnded += Clear;
            SpecialRuntime.Frame += OnFrame;
        }

        private static void Clear()
        {
            foreach (RectTransform cover in s_covers.Values)
                if (cover != null) Object.Destroy(cover.gameObject);
            s_covers.Clear();
            s_hidden.Clear();
        }

        private static void OnFrame()
        {
            bool on = RoadMode.LevelActive && RoadKnobs.Has(Twist.BlindTickets);
            if (!on && s_covers.Count == 0) return;
            try
            {
                s_hidden.Clear();
                // Not hidden under a menu: the cards stay visible there, so the cover must too.
                if (on) Cover(false);
                s_gone.Clear();
                foreach (KeyValuePair<Component, RectTransform> pair in s_covers)
                    if (!s_hidden.Contains(pair.Key)) s_gone.Add(pair.Key);
                foreach (Component widget in s_gone)
                {
                    RectTransform cover = s_covers[widget];
                    if (cover != null) Object.Destroy(cover.gameObject);
                    s_covers.Remove(widget);
                }
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.BlindTickets", e);
            }
        }

        private static void Cover(bool menu)
        {
            ClientOrderControllerBase controller = OrdersModule.ClientController(TeamID.One);
            if (controller == null || OrdersModule.ClientGui == null || GuiWidgets == null) return;
            // Orders that never run out never reach their last 15 s: nothing to hide.
            if (Expires != null && !(bool)Expires.GetValue(controller)) return;
            var gui = OrdersModule.ClientGui.GetValue(controller) as RecipeFlowGUI;
            IList widgets = gui != null ? GuiWidgets.GetValue(gui) as IList : null;
            if (widgets == null) return;
            foreach (object item in widgets)
            {
                var data = item as RecipeFlowGUI.RecipeWidgetData;
                if (data == null || data.m_widget == null || data.m_timeLimit <= 0f) continue;
                if (data.m_widget.GetTimePropRemaining() * data.m_timeLimit <= RoadTuning.BlindTicketsReveal) continue;
                s_hidden.Add(data.m_widget);
                Place(data.m_widget, menu);
            }
        }

        private static void Place(RecipeWidgetUIController widget, bool menu)
        {
            var bar = widget.transform.parent as RectTransform;
            if (bar == null) return;
            RectTransform cover;
            if (!s_covers.TryGetValue(widget, out cover) || cover == null || cover.parent != bar)
            {
                if (cover != null) Object.Destroy(cover.gameObject);
                cover = Make(bar, widget.gameObject.layer);
                s_covers[widget] = cover;
            }
            Vector2 min, max;
            bool show = Bounds(widget, bar, out min, out max) && !menu;
            if (cover.gameObject.activeSelf != show) cover.gameObject.SetActive(show);
            if (!show) return;

            // Just above its own card (moving it down past the card shifts the card's index by one).
            int card = widget.transform.GetSiblingIndex(), at = cover.GetSiblingIndex();
            int want = at < card ? card : card + 1;
            if (at != want) cover.SetSiblingIndex(want);

            min -= Vector2.one * Hug;
            max.x += Hug;
            cover.anchorMin = cover.anchorMax = new Vector2(0.5f, 0.5f);
            cover.pivot = new Vector2(0.5f, 0.5f);
            cover.anchoredPosition = (min + max) * 0.5f - bar.rect.center;
            cover.sizeDelta = max - min;
            var label = cover.GetComponentInChildren<Text>();
            if (label != null) label.fontSize = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(max.x - min.x, max.y - min.y) * 0.6f), 14, 120);
        }

        /// <summary>The card's tiles in the bar's space, less the time strip at the top of its dish tile (the last tile).</summary>
        private static bool Bounds(Component widget, Transform bar, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            IList tiles = OrdersModule.WidgetTiles != null ? OrdersModule.WidgetTiles.GetValue(widget) as IList : null;
            if (tiles == null || tiles.Count == 0) return false;
            var corners = new Vector3[4];
            float headTop = 0f, headBottom = 0f;
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i] as Component;
                RectTransform rect = tile != null ? tile.transform as RectTransform : null;
                if (rect == null) continue;
                rect.GetWorldCorners(corners);
                float top = float.MinValue, bottom = float.MaxValue;
                for (int c = 0; c < 4; c++)
                {
                    Vector3 p = bar.InverseTransformPoint(corners[c]);
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                    top = Mathf.Max(top, p.y);
                    bottom = Mathf.Min(bottom, p.y);
                }
                if (i == tiles.Count - 1)
                {
                    headTop = top;
                    headBottom = bottom;
                }
            }
            if (headTop > headBottom) max.y = Mathf.Min(max.y, headTop - (headTop - headBottom) * TimeStrip);
            return max.x > min.x && max.y > min.y;
        }

        private static RectTransform Make(RectTransform bar, int layer)
        {
            var go = new GameObject("ChefSkillsBlindTicket", typeof(RectTransform));
            go.layer = layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(bar, false);
            rect.localScale = Vector3.one;
            CanvasGroup group = go.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = SpecialFx.RoundBox;
            image.type = Image.Type.Sliced;
            image.color = CoverColour;

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.layer = layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            Text label = textGo.AddComponent<Text>();
            label.raycastTarget = false;
            label.supportRichText = false;
            label.font = SpecialFx.Font;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = InkColour;
            label.text = "?"; // a symbol, the same in every language
            return rect;
        }
    }
}
