using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes
{
    /// <summary>
    /// The signs of a pot, pan, mixer, plate...: the ingredients in it, its cooking bar, tick and burn warning. The game draws them
    /// at one distance (6% of the screen's height above, 5% below) and in one size, however big the kitchen is: in a big one that
    /// is on the next crate or on the next pot. Here a sign stays on the tile of its own utensil.
    /// </summary>
    internal abstract class UtensilSign : MonoBehaviour
    {
        /// <summary>The utensil's tile on the screen, in screen heights.</summary>
        protected Vector2 Tile;
        protected HoverIconUIController Sign;

        private Vector2 offset;

        /// <summary>Not Awake, which waits until a sign shows.</summary>
        internal virtual void Begin()
        {
            Sign = GetComponent<HoverIconUIController>();
            offset = Sign.GetOffset();
            Sign.SetAnchorOffset(Vector2.zero);
        }

        /// <summary>Gives the sign back as the game had it.</summary>
        internal virtual void End()
        {
            Sign.SetAnchorOffset(offset);
            DestroyImmediate(this);
        }

        /// <summary>The setting was changed: every sign of the kitchen, also those that don't show now, is drawn anew.</summary>
        internal static void Switch()
        {
            foreach (IngredientContentsUIContainer sign in Resources.FindObjectsOfTypeAll<IngredientContentsUIContainer>())
                if (sign.gameObject.scene.IsValid()) sign.RefreshSubElements();   // not the prefabs
            foreach (ClientCookingHandler pot in Resources.FindObjectsOfTypeAll<ClientCookingHandler>())
                CookingSign.Take(Traverse.Create(pot).Field("m_gui").GetValue<CookingUIController>());
            foreach (ClientMixingHandler bowl in Resources.FindObjectsOfTypeAll<ClientMixingHandler>())
                CookingSign.Take(Traverse.Create(bowl).Field("m_progressUI").GetValue<CookingUIController>());
        }

        internal void LateUpdate()
        {
            Camera eye = Camera.main;
            Transform thing = Sign.GetFollowTransform();
            if (eye == null || thing == null) return;
            Vector3 ahead = eye.transform.forward, to = thing.position - eye.transform.position;
            // ChefCam's other views draw the signs in the size of the first one, which may be far from the utensil: near the middle's distance
            float middle = to.y / ahead.y, far = Mathf.Clamp(Vector3.Dot(to, ahead), 0.75f * middle, 1.25f * middle);
            float wide = 1.2f * eye.projectionMatrix.m11 / (2f * far);   // a tile is 1.2 m
            if (Mathf.Abs(wide - Tile.x) < 0.0005f) return;   // half a pixel at 1080p
            Tile = new Vector2(wide, wide * -ahead.y);
            Fit();
        }

        protected abstract void Fit();

        /// <summary>Never bigger than the game draws it, and never too small to read.</summary>
        protected static float Limit(float size) { return Mathf.Clamp(size, 0.4f, 1f); }
    }

    /// <summary>The ingredients: a row of up to three, from the fourth on two rows.</summary>
    internal sealed class ContentsSign : UtensilSign
    {
        private const float Icon = 0.04f;      // the game's own size, in screen heights
        private const float Overlap = 0.25f;

        private RectTransformExtension shape;
        private Vector2 full, gap;
        private AnchorGridLayoutGroup rows;
        private TextAnchor middle;
        private AnchorGridLayoutGroup.Constraint rule;
        private int columns;
        private int icons = 1;
        private bool cooks;

        internal override void Begin()
        {
            base.Begin();
            shape = GetComponent<RectTransformExtension>();
            full = shape.scale;
            transform.SetAsFirstSibling();   // under the bars, ticks and warnings
            Transform thing = Sign.GetFollowTransform();
            cooks = thing != null && (thing.GetComponentInParent<CookingHandler>() != null || thing.GetComponentInParent<MixingHandler>() != null);
        }

        internal override void End()
        {
            shape.scale = full;
            rows.childAlignment = middle; rows.constraint = rule; rows.constraintCount = columns; rows.spacing = gap;
            base.End();
        }

        internal void Show(AnchorGridLayoutGroup grid, int count)
        {
            if (rows == null) { rows = grid; middle = grid.childAlignment; rule = grid.constraint; columns = grid.constraintCount; gap = grid.spacing; }
            icons = count;
            grid.childAlignment = TextAnchor.MiddleCenter;
            grid.constraint = AnchorGridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns(count);
            grid.spacing = -Overlap * grid.cellSize;
            LateUpdate();
            Fit();
        }

        protected override void Fit()
        {
            float size = Size(Tile, icons);
            shape.scale = full * size;
            Sign.SetAnchorOffset(new Vector2(0f, Up(Tile, icons, cooks)));
        }

        /// <summary>How big the icons are; 1 is the game's own size. The rows of two utensils side by side never touch.</summary>
        internal static float Size(Vector2 tile, int icons)
        {
            return Limit(Mathf.Min(0.9f * tile.x / Side(Columns(icons)), (Rows(icons) == 1 ? 0.62f : 0.8f) * tile.y / Side(Rows(icons))));
        }

        /// <summary>The icons' middle over the utensil: they stand on the cooking bar, or at the tile's front edge, in front of the food.</summary>
        internal static float Up(Vector2 tile, int icons, bool cooks)
        {
            return Size(tile, icons) * Side(Rows(icons)) / 2f - (cooks ? 0.2f : 0.5f) * tile.y;
        }

        internal static int Rows(int icons) { return (icons + 2) / 3; }
        internal static int Columns(int icons) { return Mathf.CeilToInt((float)icons / Rows(icons)); }

        /// <summary>The length of so many icons in the game's own size, in screen heights.</summary>
        internal static float Side(int icons) { return Icon * (icons - (icons - 1) * Overlap); }
    }

    /// <summary>The cooking bar at the utensil's foot; the tick and the burn warning on the utensil.</summary>
    internal sealed class CookingSign : UtensilSign
    {
        private const float Whole = 0.1f;   // the sign's side, in screen heights

        private RectTransform bar, warning, tick;
        private Vector2 low, high, pivot, down, up;
        private Vector3 barSize, warningSize, tickSize;

        internal static void Take(CookingUIController sign)
        {
            if (sign == null) return;
            var own = sign.GetComponent<CookingSign>();
            if (Plugin.UtensilIcons.Value == (own != null)) return;
            if (own != null) { own.End(); return; }
            own = sign.gameObject.AddComponent<CookingSign>();
            own.Begin();
            own.bar = Part(sign, "m_progressBar"); own.warning = Part(sign, "m_warningIcon"); own.tick = Part(sign, "m_tick");
            own.pivot = own.bar.pivot; own.down = own.bar.anchorMin; own.up = own.bar.anchorMax;
            own.barSize = own.bar.localScale; own.warningSize = own.warning.localScale; own.tickSize = own.tick.localScale;
            own.bar.pivot = new Vector2(0.5f, 0.5f);
            Vector2 middle = new Vector2(0f, 0.5f - (own.bar.anchorMin.y + own.bar.anchorMax.y) / 2f);
            own.low = own.bar.anchorMin + middle; own.high = own.bar.anchorMax + middle;
            own.LateUpdate();
        }

        internal override void End()
        {
            bar.pivot = pivot; bar.anchorMin = down; bar.anchorMax = up;
            bar.localScale = barSize; warning.localScale = warningSize; tick.localScale = tickSize;
            base.End();
        }

        private static RectTransform Part(CookingUIController sign, string field)
        {
            return (RectTransform)Traverse.Create(sign).Field(field).GetValue<Component>().transform;
        }

        protected override void Fit()
        {
            Scale(bar, Limit(0.9f * Tile.x / (Whole * (high.x - low.x))));
            Scale(warning, Limit(0.95f * Tile.y / (Whole * (warning.anchorMax.y - warning.anchorMin.y))));
            Scale(tick, 0.5f * Limit(0.95f * Tile.y / (Whole * 0.5f)));   // the game shows it at half its size
            var foot = new Vector2(0f, -0.36f * Tile.y / Whole);
            bar.anchorMin = low + foot; bar.anchorMax = high + foot;
        }

        private static void Scale(RectTransform part, float size) { part.localScale = new Vector3(size, size, 1f); }
    }

    [HarmonyPatch(typeof(IngredientContentsUIContainer), "RefreshIcons")]
    internal static class ContentsPatch
    {
        private static void Postfix(IngredientContentsUIContainer __instance, GameObject _container, List<Image> ___m_icons, int ___m_iconsInUse, Sprite ___m_emptySprite)
        {
            var sign = __instance.GetComponent<ContentsSign>();
            if (!Plugin.UtensilIcons.Value)
            {
                if (sign != null) sign.End();
                return;
            }
            // one + after the food as long as something still fits, none on an empty utensil
            int food = 0;
            while (food < ___m_iconsInUse && ___m_icons[food].sprite != ___m_emptySprite) food++;
            int shown = food == 0 ? 0 : Mathf.Min(food + 1, ___m_iconsInUse);
            for (int i = shown; i < ___m_iconsInUse; i++) ___m_icons[i].gameObject.SetActive(false);
            if (shown == 0) return;
            if (sign == null)
            {
                sign = __instance.gameObject.AddComponent<ContentsSign>();
                sign.Begin();
            }
            sign.Show(_container.GetComponent<AnchorGridLayoutGroup>(), shown);
        }
    }

    [HarmonyPatch(typeof(ClientCookingHandler), "StartSynchronising")]
    internal static class CookingPatch
    {
        private static void Postfix(CookingUIController ___m_gui) { CookingSign.Take(___m_gui); }
    }

    [HarmonyPatch(typeof(ClientMixingHandler), "StartSynchronising")]
    internal static class MixingPatch
    {
        private static void Postfix(CookingUIController ___m_progressUI) { CookingSign.Take(___m_progressUI); }
    }
}
