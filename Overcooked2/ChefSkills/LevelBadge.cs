using UnityEngine;
using UnityEngine.UI;

namespace ChefSkills
{
    /// <summary>
    /// A passive's level drawn as a small tag of cut gems: one gem per level, all in the level's
    /// own colour (green level 1, blue level 2, purple level 3, like loot rarities), on a dark
    /// pill rimmed in that colour; a level 3 also glows. Used under a passive's icon on the card,
    /// along the top of the picker, on the picker's tiles and in its details strip, so a level
    /// reads the same everywhere. <see cref="LevelMeter"/> draws the 3-level budget the same way.
    /// </summary>
    internal sealed class LevelBadge
    {
        private static readonly Color[] TierColours =
        {
            new Color(0.46f, 0.93f, 0.5f, 1f),
            new Color(0.36f, 0.7f, 1f, 1f),
            new Color(0.84f, 0.48f, 1f, 1f),
        };

        private static readonly Color BackColour = new Color(0.05f, 0.07f, 0.12f, 0.94f);
        private static Sprite s_gem;

        /// <summary>The colour of a passive level (1 to 3); grey for anything else.</summary>
        internal static Color ColourOf(int level)
        {
            return level >= 1 && level <= TierColours.Length ? TierColours[level - 1] : new Color(0.5f, 0.55f, 0.62f, 1f);
        }

        /// <summary>
        /// A cut gem (a diamond), white so it takes any colour: a flat top face, lit facets to the
        /// upper left, shaded ones to the lower right, and a darker rim.
        /// </summary>
        internal static Sprite Gem
        {
            get
            {
                if (s_gem != null) return s_gem;
                const int size = 48;
                var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                var pixels = new Color32[size * size];
                float half = size * 0.5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                        float d = Mathf.Abs(dx) + Mathf.Abs(dy);
                        float alpha = Mathf.Clamp01((1f - d) * 20f);
                        float shade;
                        if (d > 0.84f) shade = 0.5f;
                        else if (d < 0.46f) shade = 0.88f;
                        else if (dy >= 0f) shade = dx <= 0f ? 1f : 0.8f;
                        else shade = dx <= 0f ? 0.7f : 0.58f;
                        // A small glint on the top face.
                        float gx = dx + 0.16f, gy = dy - 0.18f;
                        if (gx * gx + gy * gy < 0.012f) shade = 1f;
                        byte c = (byte)(shade * 255f);
                        pixels[y * size + x] = new Color32(c, c, c, (byte)(alpha * 255f));
                    }
                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                s_gem = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
                s_gem.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return s_gem;
            }
        }

        internal readonly RectTransform Root;
        // Made on first use: most badges never show a level 3 (the glow) or all three gems, and a
        // picker grid holds dozens of badges, so unused parts are never built.
        private Image _glow, _rim, _back;
        private readonly Image[] _gems;
        private readonly float _gem, _gap, _pad;
        private int _shown = -1;

        /// <param name="gem">How big a gem is, across.</param>
        internal LevelBadge(Transform parent, Vector2 position, float gem)
        {
            _gem = gem;
            _gap = Mathf.Max(1f, gem * 0.12f);
            _pad = Mathf.Max(2f, gem * 0.3f);
            Root = Child("Level", parent, position, Vector2.zero);
            _gems = new Image[SpecialCatalog.PassiveBudget];
            Show(0);
        }

        /// <summary>Shows a level (0: hidden).</summary>
        internal void Show(int level)
        {
            if (level == _shown) return;
            _shown = level;
            Root.gameObject.SetActive(level > 0);
            if (level <= 0) return;
            if (_rim == null)
            {
                _rim = AddImage(Child("Rim", Root, Vector2.zero, Vector2.zero), SpecialFx.RoundBox);
                _rim.type = Image.Type.Sliced;
                _back = AddImage(Child("Back", Root, Vector2.zero, Vector2.zero), SpecialFx.RoundBox);
                _back.type = Image.Type.Sliced;
                _back.color = BackColour;
            }
            int count = Mathf.Min(level, _gems.Length);
            Color colour = ColourOf(level);
            float width = count * _gem + (count - 1) * _gap + 2f * _pad;
            float height = _gem + _pad;
            Root.sizeDelta = new Vector2(width, height);
            _back.rectTransform.sizeDelta = new Vector2(width, height);
            float rim = Mathf.Max(1.5f, _gem * 0.14f);
            _rim.rectTransform.sizeDelta = new Vector2(width + 2f * rim, height + 2f * rim);
            _rim.color = colour;
            // Only a level 3 glows: the build-defining picks stand out at a glance.
            if (level >= 3 && _glow == null)
            {
                _glow = AddImage(Child("Glow", Root, Vector2.zero, Vector2.zero), SpecialFx.Glow);
                // Behind the rim, as if it had been made first.
                _glow.rectTransform.SetAsFirstSibling();
            }
            if (_glow != null)
            {
                _glow.gameObject.SetActive(level >= 3);
                _glow.rectTransform.sizeDelta = new Vector2(width * 1.9f, height * 2.6f);
                _glow.color = WithAlpha(colour, 0.6f);
            }
            float x = -(count - 1) * (_gem + _gap) / 2f;
            for (int k = 0; k < _gems.Length; k++)
            {
                if (_gems[k] == null)
                {
                    if (k >= count) continue;
                    _gems[k] = AddImage(Child("Gem" + k, Root, Vector2.zero, new Vector2(_gem, _gem)), Gem);
                }
                _gems[k].gameObject.SetActive(k < count);
                _gems[k].rectTransform.anchoredPosition = new Vector2(x + k * (_gem + _gap), 0f);
                _gems[k].color = Color.Lerp(colour, Color.white, 0.12f);
            }
        }

        internal static RectTransform Child(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        internal static Image AddImage(RectTransform rect, Sprite sprite)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.color = Color.white;
            return image;
        }

        internal static Color WithAlpha(Color colour, float alpha)
        {
            colour.a = alpha;
            return colour;
        }
    }

    /// <summary>
    /// The passive budget as a row of gem sockets (3): each passive picked fills as many as its
    /// level, in its level's colour, so a level 2 and a level 1 read as two blue gems and a green
    /// one. A passive being looked at shows where it would go: its gems fade in and out in the
    /// free sockets, or the free sockets flash red when it is too heavy.
    /// </summary>
    internal sealed class LevelMeter
    {
        private static readonly Color SocketColour = new Color(0.02f, 0.03f, 0.06f, 0.75f);
        private static readonly Color SocketRim = new Color(0.55f, 0.62f, 0.72f, 0.45f);
        private static readonly Color OverColour = new Color(1f, 0.38f, 0.34f, 1f);

        internal readonly RectTransform Root;
        private readonly Image[] _rims, _gems;
        private readonly float _gem;

        internal LevelMeter(Transform parent, float gem)
        {
            _gem = gem;
            int count = SpecialCatalog.PassiveBudget;
            float gap = gem * 0.28f;
            float width = count * gem + (count - 1) * gap;
            Root = LevelBadge.Child("Meter", parent, Vector2.zero, new Vector2(width, gem));
            _rims = new Image[count];
            _gems = new Image[count];
            for (int k = 0; k < count; k++)
            {
                Vector2 at = new Vector2(-width / 2f + gem / 2f + k * (gem + gap), 0f);
                // A socket: a dim outline gem with a dark one inside it.
                _rims[k] = LevelBadge.AddImage(LevelBadge.Child("Socket" + k, Root, at, new Vector2(gem, gem)), LevelBadge.Gem);
                _rims[k].color = SocketRim;
                Image inner = LevelBadge.AddImage(LevelBadge.Child("Hole", _rims[k].rectTransform, Vector2.zero,
                    new Vector2(gem * 0.72f, gem * 0.72f)), LevelBadge.Gem);
                inner.color = SocketColour;
                _gems[k] = LevelBadge.AddImage(LevelBadge.Child("Gem" + k, Root, at, new Vector2(gem, gem)), LevelBadge.Gem);
            }
        }

        /// <summary>How wide the meter is.</summary>
        internal float Width
        {
            get { return Root.sizeDelta.x; }
        }

        /// <param name="loadout">The chef's picks (its passives fill the sockets).</param>
        /// <param name="preview">A passive level to show where it would go (0: none).</param>
        /// <param name="fits">Whether that passive fits in what is left.</param>
        /// <param name="pulse">0..1, for the preview's fade.</param>
        internal void Show(int[] loadout, int preview, bool fits, float pulse)
        {
            int filled = 0;
            if (loadout != null)
                foreach (int slot in SpecialCatalog.PassiveSlots)
                {
                    if (slot >= loadout.Length) continue;
                    int level = SpecialCatalog.LevelOf((Special)loadout[slot]);
                    Color colour = Color.Lerp(LevelBadge.ColourOf(level), Color.white, 0.12f);
                    for (int k = 0; k < level && filled < _gems.Length; k++) Set(filled++, colour, 1f);
                }
            for (int k = filled; k < _gems.Length; k++)
            {
                int ahead = k - filled;
                if (preview > 0 && fits && ahead < preview)
                    Set(k, Color.Lerp(LevelBadge.ColourOf(preview), Color.white, 0.12f), 0.3f + 0.55f * pulse);
                else if (preview > 0 && !fits)
                    Set(k, OverColour, 0.25f + 0.6f * pulse);
                else Set(k, Color.clear, 0f);
            }
        }

        private void Set(int k, Color colour, float alpha)
        {
            _gems[k].enabled = alpha > 0.01f;
            _gems[k].color = LevelBadge.WithAlpha(colour, alpha);
            float grow = alpha >= 1f ? 1f : 0.9f;
            _gems[k].rectTransform.sizeDelta = new Vector2(_gem * grow, _gem * grow);
        }
    }
}
