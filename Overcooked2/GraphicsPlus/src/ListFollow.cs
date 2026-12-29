using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GraphicsPlus
{
    /// <summary>
    /// Keeps the selected row of a settings list in view, the way the game's own lists scroll: when
    /// the selection moves to a row that is not fully shown, the list glides (0.3 s, the game's own
    /// step) just far enough to show it, and never past either end of the list.
    ///
    /// The game's list (T17ScrollView) only scrolls for rows it hooked up itself when it was first
    /// set up, and it guesses one row's height per key press, so it loses track of our rows (added
    /// after that, and lent to each level's pause menu) and of any jump (a mouse click, Save to the
    /// last row). Its own scrolling is switched off on our two lists; the glide still goes through
    /// its fields, so its scrollbar and mouse wheel keep working with it.
    /// </summary>
    internal sealed class ListFollow : MonoBehaviour
    {
        private static readonly FieldInfo FromField = AccessTools.Field(typeof(T17ScrollView), "m_OriginalPosition");
        private static readonly FieldInfo ToField = AccessTools.Field(typeof(T17ScrollView), "m_DesiredPosition");
        private static readonly FieldInfo GlideField = AccessTools.Field(typeof(T17ScrollView), "m_LerpTime");

        /// <summary>The game's T17ScrollView.LERP_STEP.</summary>
        private const float Glide = 0.3f;

        private static readonly Vector3[] Corners = new Vector3[4];

        private T17ScrollView scroll;
        private RectTransform content;
        private RectTransform view;
        private Func<GameObject> selected;
        private GameObject last;
        private bool snap;

        // Used only if the game's fields are missing: our own glide.
        private float left;
        private Vector2 from, to;

        /// <summary>Makes <paramref name="scroll"/> keep the row holding
        /// <paramref name="selected"/>'s object in view. <paramref name="content"/> is the list
        /// the rows are children of.</summary>
        internal static void Attach(T17ScrollView scroll, RectTransform content, Func<GameObject> selected)
        {
            if (scroll == null || content == null || selected == null) return;
            scroll.m_bScrollToSelectedElement = false;
            ListFollow follow = scroll.gameObject.AddComponent<ListFollow>();
            follow.scroll = scroll;
            follow.content = content;
            follow.view = scroll.m_ViewPort != null ? scroll.m_ViewPort : (RectTransform)scroll.transform;
            follow.selected = selected;
        }

        /// <summary>The row (a child of <paramref name="content"/>) that holds
        /// <paramref name="target"/>, or null when it is not in the list (Save, Cancel).</summary>
        internal static RectTransform RowOf(GameObject target, RectTransform content)
        {
            if (target == null || content == null) return null;
            for (Transform at = target.transform; at != null; at = at.parent)
                if (at.parent == content) return at as RectTransform;
            return null;
        }

        private void OnEnable()
        {
            // A screen that opens shows its first row straight away, without a glide.
            last = null;
            snap = true;
            left = 0f;
        }

        private void Update()
        {
            try
            {
                if (left > 0f)
                {
                    left -= Time.unscaledDeltaTime;
                    content.localPosition = Vector2.Lerp(from, to, 1f - Mathf.Max(0f, left) / Glide);
                }

                GameObject at = selected();
                if (at == last) return;
                last = at;
                RectTransform row = RowOf(at, content);
                if (row == null) return;
                Reveal(row, snap);
                snap = false;
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Graphics Plus (list scroll): " + error);
                enabled = false;
            }
        }

        private void Reveal(RectTransform row, bool instantly)
        {
            var space = content.parent;
            if (space == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            Vector2 now = content.localPosition;
            bool gameGlide = FromField != null && ToField != null && GlideField != null && scroll.m_ContentParent == content;
            // Where the list is heading, if it is already gliding: the next row is measured from there.
            Vector2 heading = now;
            if (gameGlide && (float)GlideField.GetValue(scroll) > 0f) heading = (Vector2)ToField.GetValue(scroll);
            else if (!gameGlide && left > 0f) heading = to;
            float moved = heading.y - now.y;

            float rowBottom, rowTop, viewBottom, viewTop, listBottom, listTop;
            Span(row, space, out rowBottom, out rowTop);
            Span(view, space, out viewBottom, out viewTop);
            Span(content, space, out listBottom, out listTop);
            rowBottom += moved;
            rowTop += moved;

            float y = heading.y;
            if (rowTop > viewTop) y += viewTop - rowTop;
            else if (rowBottom < viewBottom) y += viewBottom - rowBottom;

            // Never past either end: the top of the list at or above the top of the view, and (when
            // the list is taller than the view) its bottom at or below the view's bottom.
            float lowest = viewTop - (listTop - now.y);
            float highest = viewBottom - (listBottom - now.y);
            y = highest < lowest ? lowest : Mathf.Clamp(y, lowest, highest);

            if (Mathf.Abs(y - heading.y) < 0.5f && !instantly) return;
            var target = new Vector2(now.x, y);

            if (instantly)
            {
                if (gameGlide) GlideField.SetValue(scroll, 0f);
                left = 0f;
                content.localPosition = new Vector3(target.x, target.y, content.localPosition.z);
            }
            else if (gameGlide)
            {
                FromField.SetValue(scroll, now);
                ToField.SetValue(scroll, target);
                GlideField.SetValue(scroll, Glide);
            }
            else
            {
                from = now;
                to = target;
                left = Glide;
            }
        }

        /// <summary>The bottom and top of <paramref name="rect"/> in <paramref name="space"/>'s
        /// own coordinates (those of the list's localPosition).</summary>
        private static void Span(RectTransform rect, Transform space, out float bottom, out float top)
        {
            rect.GetWorldCorners(Corners);
            bottom = float.MaxValue;
            top = float.MinValue;
            foreach (Vector3 corner in Corners)
            {
                float y = space.InverseTransformPoint(corner).y;
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
        }
    }
}
