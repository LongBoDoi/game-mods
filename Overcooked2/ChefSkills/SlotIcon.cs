using UnityEngine;
using UnityEngine.UI;

namespace ChefSkills
{
    /// <summary>
    /// A special pick drawn in its slot's own style, the same on the skill card and along the top
    /// of the picker, so the kinds tell apart at a glance: an active is the biggest, a disc with a
    /// gold ring and a soft gold glow; a passive is a smaller disc with a green ring and its level
    /// as a gem tag on the ring's bottom edge (see <see cref="LevelBadge"/>); the quirk is a rounded square with a red frame, and a red tag
    /// with the points it frees. The fill is the pick's category colour. An empty slot keeps its
    /// shape and border, faded, with a "+". A filled slot has a soft gloss over its top, and where
    /// the owner calls <see cref="Tick"/> every frame (the skill card), a small glint that twinkles
    /// across it now and then.
    /// </summary>
    internal sealed class SlotIcon
    {
        internal static readonly Color ActiveColour = new Color(1f, 0.8f, 0.28f, 1f);
        internal static readonly Color PassiveColour = new Color(0.52f, 0.95f, 0.46f, 1f);
        internal static readonly Color QuirkColour = new Color(1f, 0.46f, 0.4f, 1f);
        private static readonly Color EmptyFill = new Color(0.06f, 0.09f, 0.15f, 0.8f);
        private static readonly Color ShadowColour = new Color(0.08f, 0.14f, 0.22f, 0.65f);

        internal readonly RectTransform Root;
        private readonly SpecialSlot _slot;
        private readonly Image _glow, _fill, _picture, _border;
        private readonly Text _glyph, _refund;
        private readonly GameObject _refundTag;
        // Passive slots: the pick's level, as a gem tag on the ring (null on other slots).
        private readonly LevelBadge _level;
        private readonly Image _gloss, _glint;
        // Each icon twinkles at its own moment, so a row of them doesn't flash in step.
        private readonly float _phase;
        private static int s_made;
        private static Sprite s_gloss, s_glint;
        private int _shown = -1;
        // The quirk refund shown: a client takes the host's table while the screen is open.
        private int _shownRefund;
        private bool _filled;

        // A glint every few seconds, lasting a moment.
        private const float GlintPeriod = 4.2f;
        private const float GlintSeconds = 0.55f;

        /// <summary>The colour that marks a slot's kind: gold active, green passive, red quirk.</summary>
        internal static Color ColourOf(SpecialSlot slot)
        {
            SpecialKind kind = SpecialCatalog.KindFor(slot);
            return kind == SpecialKind.Active ? ActiveColour : kind == SpecialKind.Quirk ? QuirkColour : PassiveColour;
        }

        /// <summary>How big a slot's icon is, as a share of an active's.</summary>
        internal static float SizeOf(SpecialSlot slot)
        {
            return SpecialCatalog.KindFor(slot) == SpecialKind.Active ? 1f : 0.82f;
        }

        /// <param name="size">The icon's fill, across (its border sits just outside it).</param>
        internal SlotIcon(Transform parent, SpecialSlot slot, float size, Font font)
        {
            _slot = slot;
            SpecialKind kind = SpecialCatalog.KindFor(slot);
            bool quirk = kind == SpecialKind.Quirk;
            bool active = kind == SpecialKind.Active;
            Color colour = ColourOf(slot);
            Root = Child("Slot" + (int)slot, parent, Vector2.zero, new Vector2(size, size));

            if (active)
            {
                _glow = AddImage(Child("Glow", Root, Vector2.zero, new Vector2(size * 1.7f, size * 1.7f)), SpecialFx.Glow);
                _glow.color = WithAlpha(colour, 0.45f);
            }
            _fill = AddImage(Child("Fill", Root, Vector2.zero, new Vector2(size, size)), quirk ? SpecialFx.RoundBox : SpecialFx.Disc);
            if (quirk) _fill.type = Image.Type.Sliced;
            _picture = AddImage(Child("Picture", Root, Vector2.zero, new Vector2(size * 0.88f, size * 0.88f)), null);
            _picture.preserveAspect = true;
            _picture.enabled = false;
            // Over the picture, faint, so the pick looks like a glossy token rather than a flat sticker.
            _gloss = AddImage(Child("Gloss", Root, Vector2.zero, new Vector2(size * 0.9f, size * 0.9f)), Gloss);
            _gloss.color = new Color(1f, 1f, 1f, 0.32f);
            _gloss.enabled = false;

            RectTransform glyph = Child("Glyph", Root, Vector2.zero, new Vector2(size, size));
            _glyph = glyph.gameObject.AddComponent<Text>();
            _glyph.raycastTarget = false;
            _glyph.font = font;
            _glyph.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.42f));
            _glyph.alignment = TextAnchor.MiddleCenter;
            _glyph.horizontalOverflow = HorizontalWrapMode.Overflow;
            _glyph.verticalOverflow = VerticalWrapMode.Overflow;
            AddShadow(_glyph.gameObject);

            // The border, just outside the fill: a ring round a disc, a frame round the square.
            float grow = active ? 10f : 7f;
            if (quirk)
            {
                RectTransform frame = Child("Border", Root, Vector2.zero, new Vector2(size + 6f, size + 6f));
                _border = AddImage(frame, SpecialFx.RoundFrame);
                _border.type = Image.Type.Sliced;
            }
            else _border = AddImage(Child("Border", Root, Vector2.zero, new Vector2(size + grow, size + grow)), SpecialFx.Ring);

            if (quirk)
            {
                // The points it frees, on its bottom-right corner.
                RectTransform tag = Child("Refund", Root, new Vector2(size / 2f - 2f, -size / 2f + 4f), new Vector2(28f, 18f));
                Image tagBack = AddImage(tag, SpecialFx.RoundBox);
                tagBack.type = Image.Type.Sliced;
                tagBack.color = colour;
                RectTransform tagText = Child("Text", tag, Vector2.zero, new Vector2(28f, 18f));
                _refund = tagText.gameObject.AddComponent<Text>();
                _refund.raycastTarget = false;
                _refund.font = font;
                _refund.fontSize = 14;
                _refund.alignment = TextAnchor.MiddleCenter;
                _refund.horizontalOverflow = HorizontalWrapMode.Overflow;
                _refund.color = new Color(0.14f, 0.05f, 0.05f, 1f);
                _refundTag = tag.gameObject;
                _refundTag.SetActive(false);
            }
            if (kind == SpecialKind.Passive)
            {
                // The pick's level: a gem tag sitting on the bottom of the ring, like a medal's clasp.
                float gem = Mathf.Clamp(size * 0.21f, 7f, 11f);
                _level = new LevelBadge(Root, new Vector2(0f, -size / 2f - 1f), gem);
            }
            // The glint sits on the top-left shoulder, over the border; Tick scales it in and out.
            _glint = AddImage(Child("Glint", Root, new Vector2(-size * 0.27f, size * 0.27f), new Vector2(size * 0.55f, size * 0.55f)), Glint);
            _glint.color = new Color(1f, 1f, 1f, 0.9f);
            _glint.enabled = false;
            _phase = (s_made++ * 0.83f) % GlintPeriod;
            Show(Special.None, true);
        }

        /// <summary>
        /// One frame of the filled slot's glint (only scale and turn change, so no mesh is rebuilt).
        /// Icons nobody ticks just keep their gloss.
        /// </summary>
        internal void Tick(float now)
        {
            float t = (now + _phase) % GlintPeriod;
            bool on = _filled && t < GlintSeconds;
            if (_glint.enabled != on) _glint.enabled = on;
            if (!on) return;
            float s = Mathf.Sin(Mathf.PI * t / GlintSeconds);
            RectTransform rect = _glint.rectTransform;
            rect.localScale = new Vector3(s, s, 1f);
            rect.localRotation = Quaternion.Euler(0f, 0f, -70f * t / GlintSeconds);
        }

        /// <summary>Shows a pick (None: the slot is empty). True when it changed.</summary>
        internal bool Show(Special pick, bool force = false)
        {
            SpecialInfo info = SpecialCatalog.Info(pick);
            int refundNow = info != null && info.Kind == SpecialKind.Quirk ? info.Refund : 0;
            if (!force && _shown == (int)pick && _shownRefund == refundNow) return false;
            _shown = (int)pick;
            _shownRefund = refundNow;
            Color colour = ColourOf(_slot);
            bool empty = info == null;
            _fill.color = empty ? EmptyFill : SpecialFx.ColourOf(pick);
            SpecialFx.ShowIcon(_picture, _glyph, empty ? Special.None : pick);
            _gloss.enabled = !empty;
            _filled = !empty;
            _glyph.color = empty ? WithAlpha(colour, 0.75f) : Color.white;
            if (empty) _glyph.text = "+";
            _border.color = WithAlpha(colour, empty ? 0.5f : 1f);
            if (_glow != null) _glow.color = WithAlpha(colour, empty ? 0.12f : 0.45f);
            if (_level != null) _level.Show(SpecialCatalog.LevelOf(pick));
            if (_refundTag != null)
            {
                bool refund = refundNow > 0;
                _refundTag.SetActive(refund);
                if (refund) _refund.text = "+" + refundNow;
            }
            return true;
        }

        /// <summary>A soft white sheen across the top of a round token (made once).</summary>
        private static Sprite Gloss
        {
            get
            {
                if (s_gloss == null)
                    s_gloss = MakeSprite(64, delegate(float x, float y)
                    {
                        // An ellipse over the upper part, brightest along its top edge, inside any slot's shape.
                        float ex = x / 0.66f, ey = (y - 0.36f) / 0.4f;
                        float inside = Mathf.Clamp01((1f - (ex * ex + ey * ey)) * 6f);
                        return inside * Mathf.Clamp01(0.25f + (y - 0.05f) * 1.1f);
                    });
                return s_gloss;
            }
        }

        /// <summary>A four-pointed sparkle with a bright centre (made once).</summary>
        private static Sprite Glint
        {
            get
            {
                if (s_glint == null)
                    s_glint = MakeSprite(64, delegate(float x, float y)
                    {
                        // An astroid (|x|^2/3 + |y|^2/3 = 1) is a four-pointed star.
                        float star = Mathf.Clamp01((1f - (Mathf.Pow(Mathf.Abs(x), 0.66f) + Mathf.Pow(Mathf.Abs(y), 0.66f))) * 3f);
                        float core = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 3f);
                        return Mathf.Max(star, core);
                    });
                return s_glint;
            }
        }

        /// <summary>A white sprite whose alpha is <paramref name="alpha"/> at (x, y), both -1..1, y up.</summary>
        private static Sprite MakeSprite(int size, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size * 2f - 1f, y = (py + 0.5f) / size * 2f - 1f;
                    pixels[py * size + px] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        private static Color WithAlpha(Color colour, float alpha)
        {
            colour.a = alpha;
            return colour;
        }

        private static RectTransform Child(string name, Transform parent, Vector2 position, Vector2 size)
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

        private static Image AddImage(RectTransform rect, Sprite sprite)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.color = Color.white;
            return image;
        }

        private static void AddShadow(GameObject target)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectColor = ShadowColour;
            shadow.effectDistance = new Vector2(1.5f, -2f);
        }
    }
}
