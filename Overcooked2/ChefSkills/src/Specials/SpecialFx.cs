using System;
using System.Collections.Generic;
using UnityEngine;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// What players see when a special does something: a burst ring on the floor where it went off,
    /// a coloured ring under whatever it is working on (a pot cooking faster, a buffed chef, an
    /// item being pulled), a beam between two places, a word floating up ("x2", "SAVED!").
    ///
    /// Every effect is drawn on this machine only. Effects started from code that runs on every
    /// machine (movement, buffs, OnActivated) can use the plain methods; code that only runs on the
    /// host (cooking, orders, fire, items) uses the ...All methods, which send the effect through
    /// <see cref="SpecialNet"/> to every machine, the host included. Those are throttled, so they
    /// can be called every frame while something holds (a mark is re-sent before it runs out).
    ///
    /// Colours: each group of specials has its own (<see cref="ColourOf"/>), the same as its icon in
    /// the skill bar, so a ring's colour says what kind of special made it.
    ///
    /// Shapes: a burst is a flash, a double shockwave and a fan of sparks thrown up; a mark is a
    /// glowing ring with spinning dashes inside and a ripple going out of it now and then (so a
    /// held effect reads as alive from across the kitchen); a beam is a soft band with a bright
    /// spark running along it. An active going off (<see cref="Announce"/>) adds a wide shockwave
    /// and its icon popping up in a disc over the chef, its name under it. The effects' objects
    /// are kept and reused, and their pictures made once.
    /// </summary>
    internal static class SpecialFx
    {
        // Charge is drawn here only: on the wire a charge is a Burst (area) or a Mark (target) with E = ChargeFlag.
        private enum Kind { Burst = 1, Mark = 2, Text = 3, Beam = 4, Charge = 5, Gamble = 6 }

        // In a Burst or Mark message's E (unused before): a warning that fills up over G seconds.
        // An older build ignores E and shows a plain burst or mark instead.
        private const float ChargeFlag = 1f;

        private const int MaxEffects = 96;
        private const float RingLift = 0.04f;
        // World canvases: this many canvas units per metre.
        private const float UnitsPerMetre = 250f;

        private sealed class Effect
        {
            public Kind Kind;
            public GameObject Root;
            public RectTransform Rect;
            public Canvas Canvas;
            public Image Image;
            public Image Inner;
            /// <summary>Burst: the trailing shockwave; mark: the spinning dashes; beam: the running spark.</summary>
            public Image Extra;
            /// <summary>Mark: the ripple going out of it.</summary>
            public Image Ping;
            /// <summary>A charge (warning): the pie that fills up like a clock face over its life.</summary>
            public Image Fill;
            /// <summary>A mark drawn as a warning (Telegraph): filling pie, ring closing in, no spin.</summary>
            public bool Charge;
            /// <summary>Burst: the sparks, on a plane facing the camera (made with the first burst that has any).</summary>
            public RectTransform SparkRoot;
            public Image[] Sparks;
            /// <summary>Each spark's speed across and up (metres a second) and its size (metres).</summary>
            public Vector3[] SparkVel;
            public int SparkCount;
            /// <summary>A mark's word, in the stack over what it marks.</summary>
            public FxLabels.Line Line;
            public Transform Follow;
            /// <summary>A station's work surface (rings lie on it rather than on the floor inside the counter).</summary>
            public Transform Surface;
            public Renderer[] Renderers;
            public Vector3 Position, To;
            public Color Colour;
            public float Start, End, Radius;
            public string Key;
        }

        private static readonly List<Effect> s_effects = new List<Effect>();
        // Finished effects kept to be used again (a burst can go off several times a second).
        private static readonly List<Effect> s_pool = new List<Effect>();
        private const int MaxPooled = 48;
        private const int MaxSparks = 16;
        private const float SparkGravity = 9f;
        private static readonly Dictionary<string, Effect> s_marks = new Dictionary<string, Effect>();
        private static readonly Dictionary<string, float> s_sent = new Dictionary<string, float>();

        // Marks sent for an object this machine doesn't have yet, tried again for a moment.
        private sealed class Waiting
        {
            public SpecialMessage Message;
            public Color Colour;
            public float Until;
        }

        private static readonly List<Waiting> s_waiting = new List<Waiting>();
        private const float WaitSeconds = 1.5f;
        private static Sprite s_disc, s_ring, s_glow, s_dashes, s_sparkle;
        private static Font s_font;
        private static Material s_onTop;
        private static Camera s_camera;
        private static int s_cameraFrame = -1;
        private static bool s_registered;

        // --- colours and glyphs -----------------------------------------------------------------

        private static readonly Color Movement = new Color(0.3f, 0.82f, 1f);
        private static readonly Color Carrying = new Color(1f, 0.62f, 0.2f);
        private static readonly Color Stations = new Color(0.45f, 0.92f, 0.38f);
        private static readonly Color Cooking = new Color(1f, 0.36f, 0.2f);
        private static readonly Color Orders = new Color(1f, 0.84f, 0.22f);
        private static readonly Color Team = new Color(1f, 0.46f, 0.76f);
        private static readonly Color Buffs = new Color(0.74f, 0.52f, 1f);
        private static readonly Color Hazards = new Color(0.28f, 1f, 0.8f);
        private static readonly Color Versus = new Color(1f, 0.24f, 0.3f);
        private static readonly Color Quirks = new Color(0.72f, 0.74f, 0.8f);

        /// <summary>The colour of a special's group (rings, bursts, its icon).</summary>
        internal static Color ColourOf(Special special)
        {
            // One map: by the category the catalog puts it in (index into CategoryNames).
            int category = SpecialCatalog.CategoryOf(special);
            if (category < 0) return Movement; // None (as before)
            return category < GroupColours.Length ? GroupColours[category] : Quirks;
        }

        private static readonly Color[] GroupColours =
        {
            Movement, Carrying, Stations, Cooking, Orders, Team, Buffs, Hazards, Versus, Quirks,
        };

        // --- icons -------------------------------------------------------------------------------

        private const int IconCell = 128;
        private const int IconColumns = 16;
        private static Texture2D s_iconSheet;
        private static bool s_iconSheetTried;
        private static readonly Dictionary<int, Sprite> s_icons = new Dictionary<int, Sprite>();

        /// <summary>
        /// The special's picture from the icon sheet built into the mod (Art/SpecialIcons.png,
        /// cell n = Special value n), or null when there is none.
        /// </summary>
        internal static Sprite IconOf(Special special)
        {
            int n = (int)special;
            if (n <= 0) return null;
            Sprite sprite;
            if (s_icons.TryGetValue(n, out sprite) && sprite != null) return sprite;
            Texture2D sheet = IconSheet();
            if (sheet == null) return null;
            int rows = sheet.height / IconCell;
            int col = n % IconColumns, row = n / IconColumns;
            if (row >= rows) return null;
            var rect = new Rect(col * IconCell, sheet.height - (row + 1) * IconCell, IconCell, IconCell);
            // An empty cell: no picture for this one.
            if (sheet.GetPixel(col * IconCell + IconCell / 2, sheet.height - row * IconCell - IconCell / 2).a <= 0f &&
                sheet.GetPixel(col * IconCell + IconCell / 3, sheet.height - row * IconCell - IconCell / 3).a <= 0f &&
                sheet.GetPixel(col * IconCell + IconCell * 2 / 3, sheet.height - row * IconCell - IconCell * 2 / 3).a <= 0f)
                return null;
            sprite = Sprite.Create(sheet, rect, new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s_icons[n] = sprite;
            return sprite;
        }

        private static Texture2D IconSheet()
        {
            if (s_iconSheet != null || s_iconSheetTried) return s_iconSheet;
            s_iconSheetTried = true;
            try
            {
                using (System.IO.Stream stream = typeof(SpecialFx).Assembly.GetManifestResourceStream("ChefSkills.SpecialIcons.png"))
                {
                    if (stream == null) return null;
                    var bytes = new byte[stream.Length];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int n = stream.Read(bytes, read, bytes.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    var texture = new Texture2D(2, 2, TextureFormat.ARGB32, true);
                    if (!ImageConversion.LoadImage(texture, bytes, false)) return null;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    texture.filterMode = FilterMode.Trilinear;
                    texture.anisoLevel = 2;
                    texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    s_iconSheet = texture;
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không tải được biểu tượng kỹ năng: " + error.Message);
            }
            return s_iconSheet;
        }

        /// <summary>
        /// Shows a special on an icon: its picture in <paramref name="picture"/>, or (no picture)
        /// its two letters in <paramref name="glyph"/>.
        /// </summary>
        internal static void ShowIcon(Image picture, Text glyph, Special special)
        {
            Sprite sprite = special != Special.None ? IconOf(special) : null;
            if (picture != null)
            {
                picture.sprite = sprite;
                picture.enabled = sprite != null;
            }
            if (glyph != null) glyph.text = sprite == null ? Glyph(special) : "";
        }

        /// <summary>Two letters for a special's icon: the first letters of its first two words, or of its one word.</summary>
        internal static string Glyph(Special special)
        {
            string name = SpecialCatalog.EnglishNameOf(special);
            if (string.IsNullOrEmpty(name) || special == Special.None) return "";
            var words = new List<string>();
            foreach (string part in name.Split(' ', '-', '\''))
                if (part.Length > 0 && char.IsLetter(part[0])) words.Add(part);
            if (words.Count >= 2) return (words[0].Substring(0, 1) + words[1].Substring(0, 1)).ToUpperInvariant();
            if (words.Count == 1) return words[0].Substring(0, Math.Min(2, words[0].Length)).ToUpperInvariant();
            return name.Substring(0, Math.Min(2, name.Length)).ToUpperInvariant();
        }

        /// <summary>
        /// A special's name in both languages, as a <see cref="Lang.BothF"/> part, for text sent to
        /// other machines: each screen shows it in its own player's language. The words around it
        /// go in the template: <c>Lang.BothF("{0}: NO PENALTY", "{0}: KHÔNG BỊ PHẠT", NamePart(special))</c>.
        /// </summary>
        internal static string NamePart(Special special)
        {
            SpecialInfo info = SpecialCatalog.Info(special);
            string nameEn = info != null ? info.NameEn : "NONE";
            string nameVi = info != null && !string.IsNullOrEmpty(info.NameVi) ? info.NameVi : nameEn;
            return Lang.Part(nameEn, nameVi);
        }

        /// <summary>Just a special's name, for text sent to other machines (see <see cref="NamePart"/>).</summary>
        internal static string NameBoth(Special special)
        {
            return Lang.BothF("{0}", "{0}", NamePart(special));
        }

        // --- shared art -------------------------------------------------------------------------

        /// <summary>A soft white disc.</summary>
        internal static Sprite Disc
        {
            get
            {
                if (s_disc == null) s_disc = MakeSprite(128, delegate(float r) { return Mathf.Clamp01((1f - r) * 24f); });
                return s_disc;
            }
        }

        /// <summary>A white ring (outer edge at the sprite's edge, 14% thick).</summary>
        internal static Sprite Ring
        {
            get
            {
                if (s_ring == null)
                    s_ring = MakeSprite(128, delegate(float r) { return Mathf.Clamp01((1f - r) * 24f) * Mathf.Clamp01((r - 0.84f) * 24f); });
                return s_ring;
            }
        }

        /// <summary>A white glow, brightest in the middle.</summary>
        internal static Sprite Glow
        {
            get
            {
                if (s_glow == null) s_glow = MakeSprite(64, delegate(float r) { float a = Mathf.Clamp01(1f - r); return a * a; });
                return s_glow;
            }
        }

        /// <summary>Twelve white dashes round a circle (inside the <see cref="Ring"/>'s band): a held effect spinning.</summary>
        internal static Sprite Dashes
        {
            get
            {
                if (s_dashes == null)
                    s_dashes = MakeShape(128, delegate(float x, float y)
                    {
                        float r = Mathf.Sqrt(x * x + y * y);
                        float band = Mathf.Clamp01((0.76f - r) * 40f) * Mathf.Clamp01((r - 0.6f) * 40f);
                        float turn = (Mathf.Atan2(y, x) / (2f * Mathf.PI) + 1f) * 12f;
                        float dash = Mathf.Clamp01((0.3f - Mathf.Abs(turn - Mathf.Floor(turn) - 0.5f)) * 24f);
                        return band * dash;
                    });
                return s_dashes;
            }
        }

        /// <summary>A white four-pointed sparkle with a soft middle.</summary>
        internal static Sprite Sparkle
        {
            get
            {
                if (s_sparkle == null)
                    s_sparkle = MakeShape(64, delegate(float x, float y)
                    {
                        float r = Mathf.Sqrt(x * x + y * y);
                        float core = Mathf.Clamp01(1f - r * 2.2f);
                        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                        float arms = Mathf.Max(Mathf.Clamp01(1f - ay * 9f) * Mathf.Clamp01(1f - ax),
                            Mathf.Clamp01(1f - ax * 9f) * Mathf.Clamp01(1f - ay));
                        return Mathf.Max(core * core, arms);
                    });
                return s_sparkle;
            }
        }

        /// <summary>The game's header font (falls back to Arial).</summary>
        internal static Font Font
        {
            get
            {
                if (s_font != null) return s_font;
                foreach (Font font in Resources.FindObjectsOfTypeAll<Font>())
                    if (font != null && font.name == "Header_Font")
                    {
                        s_font = font;
                        break;
                    }
                if (s_font == null) s_font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return s_font;
            }
        }

        private static Font s_bodyFont;

        /// <summary>The game's body font (plain, easy to read in sentences; falls back to the header font).</summary>
        internal static Font BodyFont
        {
            get
            {
                if (s_bodyFont != null) return s_bodyFont;
                foreach (Font font in Resources.FindObjectsOfTypeAll<Font>())
                    if (font != null && font.name == "Body_Font")
                    {
                        s_bodyFont = font;
                        break;
                    }
                return s_bodyFont ?? Font;
            }
        }

        private static Sprite s_pill, s_frame, s_halo;

        /// <summary>A white rounded box that stretches (9-sliced, corner radius 14): tags, labels.</summary>
        internal static Sprite RoundBox
        {
            get
            {
                if (s_pill == null) s_pill = MakeSliced(64, 16, 0f, 14f, delegate(float d) { return Mathf.Clamp01(0.5f - d); });
                return s_pill;
            }
        }

        /// <summary>A white rounded outline, 5 thick, that stretches (9-sliced).</summary>
        internal static Sprite RoundFrame
        {
            get
            {
                if (s_frame == null)
                    s_frame = MakeSliced(64, 20, 0f, 14f, delegate(float d) { return Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + 5.5f); });
                return s_frame;
            }
        }

        /// <summary>A soft white glow round a box that stretches (9-sliced): the glow fades over its 24 px border.</summary>
        internal static Sprite RoundHalo
        {
            get
            {
                if (s_halo == null)
                    s_halo = MakeSliced(64, 31, 24f, 6f, delegate(float d)
                    {
                        if (d <= 0f) return 1f;
                        float a = Mathf.Clamp01(1f - d / 24f);
                        return a * a;
                    });
                return s_halo;
            }
        }

        /// <summary>
        /// A 9-sliced sprite from the signed distance (pixels, negative inside) to a rounded box
        /// inset <paramref name="inset"/> from the texture's edge.
        /// </summary>
        private static Sprite MakeSliced(int size, int border, float inset, float radius, Func<float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float box = half - inset - radius;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - box, qy = Mathf.Abs(y + 0.5f - half) - box;
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(d)) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        /// <summary>A sprite from the alpha at each point (x and y from -1 to 1 across it).</summary>
        internal static Sprite MakeShape(int size, Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = alpha((x + 0.5f - half) / half, (y + 0.5f - half) / half);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        private static Sprite MakeSprite(int size, Func<float, float> alpha)
        {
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
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(r)) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        /// <summary>UI material drawn over the kitchen (labels never hide behind a counter).</summary>
        private static Material OnTop
        {
            get
            {
                if (s_onTop == null)
                {
                    s_onTop = new Material(Canvas.GetDefaultCanvasMaterial());
                    s_onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                    s_onTop.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                return s_onTop;
            }
        }

        /// <summary>The same, for other drawing over the kitchen (the aim rings).</summary>
        internal static Material OnTopMaterial
        {
            get { return OnTop; }
        }

        /// <summary>The camera the kitchen is seen through (cached per frame).</summary>
        internal static Camera GameCamera()
        {
            if (s_cameraFrame == Time.frameCount && s_camera != null) return s_camera;
            s_cameraFrame = Time.frameCount;
            s_camera = null;
            Camera main = Camera.main;
            if (main != null && main.isActiveAndEnabled)
            {
                s_camera = main;
                return main;
            }
            foreach (Camera candidate in Camera.allCameras)
            {
                if (!candidate.isActiveAndEnabled || candidate.targetTexture != null || candidate.orthographic) continue;
                if (s_camera == null || candidate.depth < s_camera.depth) s_camera = candidate;
            }
            return s_camera;
        }

        // --- this machine -----------------------------------------------------------------------

        /// <summary>
        /// Something went off here: a flash and a ring that spreads out on the floor with a second
        /// one behind it, and a few sparks thrown up (more for a wider burst), all fading.
        /// </summary>
        internal static void Burst(Vector3 position, Color colour, float radius, float seconds)
        {
            Burst(position, colour, radius, seconds, Mathf.Clamp(Mathf.RoundToInt(radius * 4f), 3, 8));
        }

        /// <summary>The same with <paramref name="sparks"/> sparks (0 for none, at most 16).</summary>
        internal static void Burst(Vector3 position, Color colour, float radius, float seconds, int sparks)
        {
            Effect effect = Make(Kind.Burst, "Burst", null, false);
            if (effect == null) return;
            effect.Image.sprite = Ring;
            effect.Inner.sprite = Glow;
            effect.Extra.sprite = Ring;
            effect.Extra.enabled = true;
            effect.Image.color = colour;
            effect.Inner.color = colour;
            effect.Extra.color = Color.Lerp(colour, Color.white, 0.5f);
            effect.Position = position;
            effect.Colour = colour;
            effect.Radius = Mathf.Max(0.3f, radius);
            effect.End = effect.Start + Mathf.Max(0.15f, seconds);
            Throw(effect, sparks);
            Place(effect);
        }

        /// <summary>Fans <paramref name="count"/> sparks up out of a burst (across the camera's view, so they read as up).</summary>
        private static void Throw(Effect effect, int count)
        {
            count = Mathf.Min(count, MaxSparks);
            effect.SparkCount = Mathf.Max(0, count);
            if (count <= 0) return;
            if (effect.SparkRoot == null)
            {
                var go = new GameObject("Sparks", typeof(RectTransform));
                effect.SparkRoot = (RectTransform)go.transform;
                effect.SparkRoot.SetParent(effect.Root.transform, false);
                effect.SparkRoot.sizeDelta = Vector2.zero;
                effect.Sparks = new Image[MaxSparks];
                effect.SparkVel = new Vector3[MaxSparks];
                for (int i = 0; i < MaxSparks; i++)
                {
                    effect.Sparks[i] = AddImage(effect.SparkRoot, "Spark", false);
                    // Half sparkles, half soft dots.
                    effect.Sparks[i].sprite = i % 2 == 0 ? Sparkle : Glow;
                }
            }
            effect.SparkRoot.gameObject.SetActive(true);
            Color spark = Color.Lerp(effect.Colour, Color.white, 0.4f);
            // A wider burst throws them faster (further).
            float speed = Mathf.Lerp(2.2f, 4.4f, Mathf.InverseLerp(0.5f, 2.6f, effect.Radius));
            for (int i = 0; i < MaxSparks; i++)
            {
                Image image = effect.Sparks[i];
                image.enabled = i < count;
                if (i >= count) continue;
                image.color = spark;
                // Spread evenly over a fan, each a little off its place.
                float angle = Mathf.Lerp(-1.1f, 1.1f, (i + UnityEngine.Random.value) / count);
                float s = speed * UnityEngine.Random.Range(0.6f, 1.1f);
                effect.SparkVel[i] = new Vector3(Mathf.Sin(angle) * s, Mathf.Cos(angle) * s, UnityEngine.Random.Range(0.16f, 0.3f));
            }
        }

        internal static void Burst(Vector3 position, Special special)
        {
            Burst(position, ColourOf(special), 1.4f, 0.5f);
        }

        /// <summary>
        /// A coloured ring under <paramref name="target"/> (following it) for <paramref name="seconds"/>,
        /// with an optional word over it. Marking the same target with the same label again just
        /// keeps it longer, so it can be called every frame while something holds.
        /// </summary>
        internal static void Mark(GameObject target, Color colour, float seconds, string label, float radius)
        {
            Mark(target, colour, seconds, label, radius, FxLabels.LabelSize);
        }

        /// <summary>A mark whose label is <paramref name="labelSize"/> metres tall (FxLabels sizes).</summary>
        internal static void Mark(GameObject target, Color colour, float seconds, string label, float radius, float labelSize)
        {
            MarkWith(target, colour, seconds, label, radius, labelSize, null);
        }

        /// <summary>The same with <paramref name="icon"/> (a special's picture) at the start of its label.</summary>
        private static void MarkWith(GameObject target, Color colour, float seconds, string label, float radius, float labelSize, Sprite icon)
        {
            MarkWith(target, colour, seconds, label, radius, labelSize, icon, false);
        }

        /// <summary>The same, drawn as a warning that fills up over <paramref name="seconds"/> when <paramref name="charge"/>.</summary>
        private static void MarkWith(GameObject target, Color colour, float seconds, string label, float radius, float labelSize, Sprite icon,
            bool charge)
        {
            if (target == null) return;
            string key = target.GetInstanceID() + "/" + (label ?? "") + "/" + ColorUtility.ToHtmlStringRGB(colour) + (charge ? "/charge" : "");
            Effect effect;
            float now = Time.unscaledTime;
            if (s_marks.TryGetValue(key, out effect) && effect.Root != null)
            {
                effect.End = Mathf.Max(effect.End, now + seconds);
                return;
            }
            effect = Make(Kind.Mark, "Mark", null, false);
            if (effect == null) return;
            if (!string.IsNullOrEmpty(label))
                effect.Line = FxLabels.Hold(target, Vector3.zero, key, label, colour, seconds, labelSize, icon);
            effect.Image.sprite = Ring;
            effect.Inner.sprite = Glow;
            effect.Extra.sprite = Dashes;
            effect.Ping.sprite = Ring;
            effect.Extra.enabled = true;
            effect.Ping.enabled = true;
            effect.Image.color = colour;
            effect.Inner.color = colour;
            effect.Extra.color = Color.Lerp(colour, Color.white, 0.35f);
            effect.Ping.color = colour;
            effect.Follow = target.transform;
            effect.Surface = SurfaceOf(target);
            effect.Renderers = target.GetComponentsInChildren<Renderer>();
            effect.Colour = colour;
            // On a counter top the station's whole width would overhang it: keep to the work surface.
            effect.Radius = radius > 0f ? radius
                : effect.Surface != null ? Mathf.Min(DefaultRadius(target), 0.62f)
                : DefaultRadius(target);
            effect.End = now + seconds;
            effect.Key = key;
            if (charge) StartCharge(effect, colour);
            s_marks[key] = effect;
            Place(effect);
        }

        /// <summary>Turns a new mark or charge into a warning: the clock pie, and a ring closing in instead of the dashes.</summary>
        private static void StartCharge(Effect effect, Color colour)
        {
            effect.Charge = true;
            effect.Ping.enabled = false;
            effect.Extra.sprite = Ring;
            effect.Extra.enabled = true;
            effect.Extra.color = Color.Lerp(colour, Color.white, 0.5f);
            effect.Fill.sprite = Disc;
            effect.Fill.color = colour;
            effect.Fill.fillAmount = 0f;
            effect.Fill.enabled = true;
        }

        /// <summary>
        /// A warning on <paramref name="target"/> (this machine): its ring with the special's icon and
        /// <paramref name="label"/>, a pie inside that fills up like a clock over
        /// <paramref name="seconds"/> and a ring closing in on it, so the time left reads at a glance.
        /// It follows the target. See <see cref="Telegraph"/>.
        /// </summary>
        internal static void Charge(GameObject target, Special special, float seconds, string label)
        {
            MarkWith(target, ColourOf(special), seconds, label, 0f, FxLabels.LabelSize, IconOf(special), true);
        }

        /// <summary>The same warning on the floor: a ring of <paramref name="radius"/> m around <paramref name="centre"/>.</summary>
        internal static void Charge(Vector3 centre, float radius, Color colour, float seconds)
        {
            Effect effect = Make(Kind.Charge, "Charge", null, false);
            if (effect == null) return;
            effect.Image.sprite = Ring;
            effect.Inner.sprite = Glow;
            effect.Image.color = colour;
            effect.Inner.color = colour;
            effect.Position = centre;
            effect.Colour = colour;
            effect.Radius = Mathf.Max(0.3f, radius);
            effect.End = effect.Start + Mathf.Max(0.15f, seconds);
            StartCharge(effect, colour);
            Place(effect);
        }

        internal static void Mark(GameObject target, Special special, float seconds, string label)
        {
            MarkWith(target, ColourOf(special), seconds, label, 0f, FxLabels.LabelSize, IconOf(special));
        }

        /// <summary>Stops every mark on this target now.</summary>
        internal static void Unmark(GameObject target)
        {
            if (target == null) return;
            Transform t = target.transform;
            for (int i = 0; i < s_effects.Count; i++)
                if (s_effects[i].Kind == Kind.Mark && s_effects[i].Follow == t) s_effects[i].End = 0f;
        }

        /// <summary>
        /// A word that pops up over <paramref name="target"/> and fades, in the stack of words over
        /// it (FxLabels: with the other words there, above the game's icons).
        /// </summary>
        internal static void Text(GameObject target, string text, Color colour)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;
            FxLabels.Float(target, Vector3.zero, text, colour);
        }

        /// <summary>A word that pops up at <paramref name="position"/> (joining the words over anything there) and fades.</summary>
        internal static void Text(Vector3 position, string text, Color colour)
        {
            if (string.IsNullOrEmpty(text)) return;
            // SpecialRuntime names an active that just went off this way (its name and "!" over
            // the chef): that gets the full show instead of a bare word.
            if (s_activatedFrame == Time.frameCount && text == s_activatedName)
            {
                s_activatedFrame = -1;
                // Over the chef, following them (the spot is only where they pressed the key, never
                // an aim point); at that spot when the chef isn't known.
                Announce(s_activatedChef, position - Vector3.up * 2.1f, s_activated, text);
                return;
            }
            FxLabels.Float(null, position, text, colour);
        }

        /// <summary>A word tied to a special: on a plate in its colour, with its icon in front.</summary>
        internal static void Text(GameObject target, string text, Special special)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;
            FxLabels.Float(target, Vector3.zero, text, ColourOf(special), IconOf(special));
        }

        /// <summary>The same at <paramref name="position"/>.</summary>
        internal static void Text(Vector3 position, string text, Special special)
        {
            if (string.IsNullOrEmpty(text)) return;
            FxLabels.Float(null, position, text, ColourOf(special), IconOf(special));
        }

        /// <summary>
        /// A special's big moment (this machine): a wide shockwave in its colour with a spray of
        /// sparks on the floor at <paramref name="floor"/>, and its icon popping up in a disc over
        /// <paramref name="chef"/> (or over the spot) with <paramref name="text"/> under it. Every
        /// active going off shows this; a module can call it for another big moment.
        /// </summary>
        internal static void Announce(GameObject chef, Vector3 floor, Special special, string text)
        {
            Color colour = ColourOf(special);
            // On top of SpecialRuntime's own smaller burst there: two shockwaves, one wide and slower.
            Burst(floor, colour, 2.6f, 0.8f, 10);
            if (!string.IsNullOrEmpty(text))
                FxLabels.Badge(chef, floor + Vector3.up * 2.1f, text, colour, IconOf(special));
        }

        // The active that went off this frame (SpecialRuntime.Activated, just before it names it).
        private static Special s_activated;
        private static GameObject s_activatedChef;
        private static string s_activatedName;
        private static int s_activatedFrame = -1;

        private static void NoteActivated(ChefState state, Special special)
        {
            s_activated = special;
            s_activatedChef = state != null ? state.Chef : null;
            s_activatedName = SpecialCatalog.NameOf(special) + "!";
            s_activatedFrame = Time.frameCount;
        }

        /// <summary>A band along the floor from one place to another (a teleport, a pull, a throw), fading.</summary>
        internal static void Beam(Vector3 from, Vector3 to, Color colour, float seconds)
        {
            Effect effect = Make(Kind.Beam, "Beam", null, false);
            if (effect == null) return;
            effect.Image.sprite = null;
            effect.Inner.sprite = Glow;
            effect.Extra.sprite = Glow;
            effect.Extra.enabled = true;
            effect.Image.color = colour;
            effect.Inner.color = colour;
            effect.Extra.color = Color.Lerp(colour, Color.white, 0.6f);
            effect.Position = from;
            effect.To = to;
            effect.Colour = colour;
            effect.End = effect.Start + Mathf.Max(0.15f, seconds);
            Place(effect);
        }

        // --- every machine ----------------------------------------------------------------------

        /// <summary><see cref="Burst(Vector3, Special)"/> on every machine.</summary>
        internal static void BurstAll(Vector3 position, Special special)
        {
            Send(Kind.Burst, 0, position, new Vector3(1.4f, 0f, 0f), 0.5f, special, null);
        }

        /// <summary>
        /// <see cref="Mark(GameObject, Special, float, string)"/> on every machine. Throttled: while
        /// the same mark is still showing it isn't sent again until it's over half gone, so call it
        /// as often as you like while the effect holds.
        /// </summary>
        internal static void MarkAll(GameObject target, Special special, float seconds, string label)
        {
            if (target == null) return;
            uint id = SkillManager.EntityId(target);
            if (id == 0)
            {
                Mark(target, special, seconds, label);
                return;
            }
            string key = "M" + id + "/" + (int)special + "/" + label;
            if (Throttled(key, seconds * 0.5f)) return;
            Send(Kind.Mark, id, target.transform.position, Vector3.zero, seconds, special, label);
        }

        /// <summary><see cref="Text(GameObject, string, Color)"/> on every machine (the same word at most every 0.4 s).</summary>
        internal static void TextAll(GameObject target, string text, Special special)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;
            uint id = SkillManager.EntityId(target);
            if (Throttled("T" + (id != 0 ? id.ToString() : target.GetInstanceID().ToString()) + "/" + text, 0.4f)) return;
            if (id == 0)
            {
                Text(target, text, special);
                return;
            }
            Send(Kind.Text, id, Top(target), Vector3.zero, 0f, special, text);
        }

        /// <summary><see cref="Text(Vector3, string, Color)"/> on every machine.</summary>
        internal static void TextAllAt(Vector3 position, string text, Special special)
        {
            if (string.IsNullOrEmpty(text)) return;
            Send(Kind.Text, 0, position, Vector3.zero, 0f, special, text);
        }

        /// <summary>GAMBLER's roll (0 to 3) as its big show and sound at <paramref name="at"/>, on every machine (<see cref="GamblerFx"/>).</summary>
        internal static void GambleAll(Vector3 at, int roll)
        {
            Send(Kind.Gamble, 0, at, new Vector3(roll, 0f, 0f), 0f, Special.Gambler, null);
        }

        /// <summary><see cref="Beam"/> on every machine.</summary>
        internal static void BeamAll(Vector3 from, Vector3 to, Special special, float seconds)
        {
            Send(Kind.Beam, 0, from, to, seconds, special, null);
        }

        /// <summary>
        /// <see cref="Charge(GameObject, Special, float, string)"/> on every machine (not throttled:
        /// call it once per warning). The label goes over the network, so build it with Lang.Both.
        /// </summary>
        internal static void ChargeAll(GameObject target, Special special, float seconds, string label)
        {
            if (target == null) return;
            uint id = SkillManager.EntityId(target);
            if (id == 0)
            {
                Charge(target, special, seconds, label);
                return;
            }
            Send(Kind.Mark, id, target.transform.position, new Vector3(0f, ChargeFlag, 0f), seconds, special, label);
        }

        /// <summary><see cref="Charge(Vector3, float, Color, float)"/> on every machine, in the special's colour.</summary>
        internal static void ChargeAllAt(Vector3 centre, float radius, Special special, float seconds)
        {
            Send(Kind.Burst, 0, centre, new Vector3(radius, ChargeFlag, 0f), seconds, special, null);
        }

        private static bool Throttled(string key, float seconds)
        {
            float now = Time.unscaledTime;
            float last;
            if (s_sent.TryGetValue(key, out last) && now - last < seconds) return true;
            s_sent[key] = now;
            if (s_sent.Count > 512) s_sent.Clear();
            return false;
        }

        private static void Send(Kind kind, uint target, Vector3 a, Vector3 b, float seconds, Special special, string text)
        {
            Register();
            SpecialNet.SendToAll(new SpecialMessage
            {
                Topic = SpecialNet.Topic.Fx, Chef = target, Vector1 = a, Vector2 = b, G = seconds,
                I = (int)kind | ((int)special << 8), Text = text
            });
        }

        // --- every machine, any colour (the base skills have no special to take a colour from) ---

        // In I: the kind's low byte carries this flag, and the top 16 bits the colour (RGB 5-6-5).
        private const int OwnColour = 0x80;
        // With OwnColour (whose bits 8-15 are free): the mark's label is a skill's, drawn smaller.
        private const int SmallLabel = 0x100;

        private static float LabelSizeOf(SpecialMessage message)
        {
            return (message.I & OwnColour) != 0 && (message.I & SmallLabel) != 0 ? FxLabels.SkillLabelSize : FxLabels.LabelSize;
        }

        /// <summary><see cref="Burst(Vector3, Color, float, float)"/> on every machine.</summary>
        internal static void BurstAll(Vector3 position, Color colour, float radius, float seconds)
        {
            SendColoured(Kind.Burst, 0, position, new Vector3(radius, 0f, 0f), seconds, colour, null);
        }

        /// <summary>
        /// <see cref="Mark(GameObject, Color, float, string, float)"/> on every machine, throttled
        /// like <see cref="MarkAll(GameObject, Special, float, string)"/>. The label goes over the
        /// network, so build it with Lang.Both.
        /// </summary>
        internal static void MarkAll(GameObject target, Color colour, float seconds, string label, float radius)
        {
            MarkAll(target, colour, seconds, label, radius, false);
        }

        /// <summary>The same, with a smaller label when <paramref name="smallLabel"/> (the skills' ones, FxLabels.SkillLabelSize).</summary>
        internal static void MarkAll(GameObject target, Color colour, float seconds, string label, float radius, bool smallLabel)
        {
            if (target == null) return;
            uint id = SkillManager.EntityId(target);
            if (id == 0)
            {
                Mark(target, colour, seconds, label, radius, smallLabel ? FxLabels.SkillLabelSize : FxLabels.LabelSize);
                return;
            }
            string key = "C" + id + "/" + ColorUtility.ToHtmlStringRGB(colour) + "/" + label;
            if (Throttled(key, seconds * 0.5f)) return;
            SendColoured(Kind.Mark, id, target.transform.position, new Vector3(radius, 0f, 0f), seconds, colour, label, smallLabel ? SmallLabel : 0);
        }

        /// <summary><see cref="Text(GameObject, string, Color)"/> on every machine (build the text with Lang.Both).</summary>
        internal static void TextAll(GameObject target, string text, Color colour)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;
            uint id = SkillManager.EntityId(target);
            if (Throttled("T" + (id != 0 ? id.ToString() : target.GetInstanceID().ToString()) + "/" + text, 0.4f)) return;
            if (id == 0)
            {
                Text(target, text, colour);
                return;
            }
            SendColoured(Kind.Text, id, Top(target), Vector3.zero, 0f, colour, text);
        }

        private static void SendColoured(Kind kind, uint target, Vector3 a, Vector3 b, float seconds, Color colour, string text)
        {
            SendColoured(kind, target, a, b, seconds, colour, text, 0);
        }

        private static void SendColoured(Kind kind, uint target, Vector3 a, Vector3 b, float seconds, Color colour, string text, int flags)
        {
            Register();
            int r = Mathf.Clamp(Mathf.RoundToInt(colour.r * 31f), 0, 31);
            int g = Mathf.Clamp(Mathf.RoundToInt(colour.g * 63f), 0, 63);
            int bl = Mathf.Clamp(Mathf.RoundToInt(colour.b * 31f), 0, 31);
            int packed = (r << 11) | (g << 5) | bl;
            SpecialNet.SendToAll(new SpecialMessage
            {
                Topic = SpecialNet.Topic.Fx, Chef = target, Vector1 = a, Vector2 = b, G = seconds,
                I = unchecked((int)kind | OwnColour | flags | (packed << 16)), Text = text
            });
        }

        private static Color Unpack(int i)
        {
            int packed = (i >> 16) & 0xFFFF;
            return new Color(((packed >> 11) & 31) / 31f, ((packed >> 5) & 63) / 63f, (packed & 31) / 31f);
        }

        /// <summary>Hooks the effect messages up (from SpecialRuntime.RegisterModules).</summary>
        internal static void Register()
        {
            if (s_registered) return;
            s_registered = true;
            SpecialNet.Register(SpecialNet.Topic.Fx, OnMessage);
            SpecialRuntime.Activated += NoteActivated;
        }

        private static void OnMessage(SpecialMessage message)
        {
            if (!SpecialRuntime.InLevel) return;
            var kind = (Kind)(message.I & 0x7F);
            Color colour = (message.I & OwnColour) != 0 ? Unpack(message.I) : ColourOf((Special)((message.I >> 8) & 0xFF));
            GameObject target = null;
            if (message.Chef != 0)
            {
                EntitySerialisationEntry entry = EntitySerialisationRegistry.GetEntry(message.Chef);
                target = entry != null ? entry.m_GameObject : null;
            }
            switch (kind)
            {
                case Kind.Burst:
                    if (message.E > 0f) Charge(message.Vector1, message.D > 0f ? message.D : 1.4f, colour, message.G);
                    else Burst(message.Vector1, colour, message.D > 0f ? message.D : 1.4f, message.G > 0f ? message.G : 0.5f);
                    break;
                case Kind.Mark:
                    if (target != null)
                        MarkWith(target, colour, message.G, message.Text, message.D, LabelSizeOf(message), IconOf(message), message.E > 0f);
                    // Something the host has only just made (an item out of a crate, a conjured
                    // pan): the game's own message creating it here can come a little after ours.
                    else if (message.Chef != 0) Wait(message, colour);
                    break;
                case Kind.Text:
                    if (string.IsNullOrEmpty(message.Text)) break;
                    // A special's word gets its icon; a skill's (own colour) just its colour.
                    if (target != null) FxLabels.Float(target, Vector3.zero, message.Text, colour, IconOf(message));
                    else FxLabels.Float(null, message.Vector1, message.Text, colour, IconOf(message));
                    break;
                case Kind.Beam:
                    Beam(message.Vector1, message.Vector2, colour, message.G);
                    break;
                case Kind.Gamble:
                    GamblerFx.Play(message.Vector1, Mathf.RoundToInt(message.D));
                    break;
            }
        }

        /// <summary>The icon of the special an effect message is for; null for one in its own colour (a skill's).</summary>
        private static Sprite IconOf(SpecialMessage message)
        {
            return (message.I & OwnColour) != 0 ? null : IconOf((Special)((message.I >> 8) & 0xFF));
        }

        private static void Wait(SpecialMessage message, Color colour)
        {
            if (s_waiting.Count >= 32) s_waiting.RemoveAt(0);
            s_waiting.Add(new Waiting { Message = message, Colour = colour, Until = Time.unscaledTime + WaitSeconds });
        }

        private static void RetryWaiting()
        {
            float now = Time.unscaledTime;
            for (int i = s_waiting.Count - 1; i >= 0; i--)
            {
                Waiting waiting = s_waiting[i];
                EntitySerialisationEntry entry = EntitySerialisationRegistry.GetEntry(waiting.Message.Chef);
                GameObject target = entry != null ? entry.m_GameObject : null;
                if (target == null && now < waiting.Until) continue;
                s_waiting.RemoveAt(i);
                if (target == null) continue;
                // Only what is left of it.
                float seconds = waiting.Message.G - (now - (waiting.Until - WaitSeconds));
                if (seconds > 0.1f)
                    MarkWith(target, waiting.Colour, seconds, waiting.Message.Text, waiting.Message.D, LabelSizeOf(waiting.Message), IconOf(waiting.Message),
                        waiting.Message.E > 0f);
            }
        }

        // --- drawing ----------------------------------------------------------------------------

        private static float DefaultRadius(GameObject target)
        {
            if (target.GetComponent<PlayerControls>() != null) return 0.7f;
            Bounds bounds;
            if (!BoundsOf(target.GetComponentsInChildren<Renderer>(), out bounds)) return 0.5f;
            return Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) + 0.15f, 0.35f, 1.1f);
        }

        /// <summary>
        /// Where a station's items sit (a counter's top, a cooker's hob, a sink's rim), so a ring
        /// marking the station shows on it; null for anything else (chefs, items).
        /// </summary>
        internal static Vector3 SurfacePoint(GameObject target)
        {
            Vector3 at = target.transform.position;
            Transform surface = SurfaceOf(target);
            if (surface != null) at.y = surface.position.y;
            return at;
        }

        private static Transform SurfaceOf(GameObject target)
        {
            if (target.GetComponent<PlayerControls>() != null) return null;
            AttachStation attach = target.GetComponent<AttachStation>();
            if (attach != null && attach.m_attachPoint != null) return attach.m_attachPoint;
            WashingStation sink = target.GetComponent<WashingStation>();
            if (sink != null)
            {
                // A sink has no attach point of its own; its drying rack stands at the same height.
                attach = sink.m_dryingStation != null ? sink.m_dryingStation.GetComponent<AttachStation>() : null;
                if (attach != null && attach.m_attachPoint != null) return attach.m_attachPoint;
                if (sink.m_dirtyPlates != null && sink.m_dirtyPlates.Length > 0 && sink.m_dirtyPlates[0] != null)
                    return sink.m_dirtyPlates[0].transform;
            }
            return null;
        }

        private static bool BoundsOf(Renderer[] renderers, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            if (renderers == null) return false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || r.GetType().Name == "ParticleSystemRenderer") continue;
                if (!any)
                {
                    bounds = r.bounds;
                    any = true;
                }
                else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        /// <summary>Just over the top of an object (chefs: over the head).</summary>
        private static Vector3 Top(GameObject target)
        {
            if (target.GetComponent<PlayerControls>() != null) return target.transform.position + Vector3.up * 2.1f;
            Bounds bounds;
            if (BoundsOf(target.GetComponentsInChildren<Renderer>(), out bounds))
                return new Vector3(bounds.center.x, bounds.max.y + 0.35f, bounds.center.z);
            return target.transform.position + Vector3.up * 0.8f;
        }

        private static Effect Make(Kind kind, string name, string label, bool onTop)
        {
            if (!SpecialRuntime.InLevel) return null;
            while (s_effects.Count >= MaxEffects) Remove(0);
            Effect effect = null;
            while (effect == null && s_pool.Count > 0)
            {
                effect = s_pool[s_pool.Count - 1];
                s_pool.RemoveAt(s_pool.Count - 1);
                // Gone with the scene it was made in.
                if (effect.Root == null) effect = null;
            }
            if (effect == null) effect = Build();
            else effect.Root.SetActive(true);
            effect.Kind = kind;
            effect.Start = effect.End = Time.unscaledTime;
            effect.Follow = effect.Surface = null;
            effect.Renderers = null;
            effect.Line = null;
            effect.Key = null;
            effect.Radius = 0f;
            effect.Charge = false;
            Reset(effect.Fill, false);
            effect.Canvas.sortingOrder = onTop ? 120 : 60;
            Reset(effect.Ping, false);
            Reset(effect.Inner, true);
            Reset(effect.Image, true);
            Reset(effect.Extra, false);
            effect.SparkCount = 0;
            if (effect.SparkRoot != null) effect.SparkRoot.gameObject.SetActive(false);
            s_effects.Add(effect);
            return effect;
        }

        /// <summary>A new effect's objects: a world canvas with its pictures, back to front.</summary>
        private static Effect Build()
        {
            var root = new GameObject("ChefSkillsFx", typeof(RectTransform));
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(100f, 100f);
            rect.localScale = Vector3.one / UnitsPerMetre;
            var effect = new Effect { Root = root, Rect = rect, Canvas = canvas };
            effect.Ping = AddImage(root.transform, "Ping", false);
            effect.Inner = AddImage(root.transform, "Inner", false);
            effect.Fill = AddImage(root.transform, "Fill", false);
            effect.Fill.type = Image.Type.Filled;
            effect.Fill.fillMethod = Image.FillMethod.Radial360;
            effect.Fill.fillOrigin = (int)Image.Origin360.Top;
            effect.Fill.fillClockwise = true;
            effect.Image = AddImage(root.transform, "Ring", false);
            effect.Extra = AddImage(root.transform, "Extra", false);
            return effect;
        }

        private static void Reset(Image image, bool enabled)
        {
            image.enabled = enabled;
            image.sprite = null;
            image.rectTransform.anchoredPosition = Vector2.zero;
            image.rectTransform.localScale = Vector3.one;
        }

        /// <summary>A picture <paramref name="metres"/> across (pictures are 100 canvas units; sized by scale, which needs no rebuild).</summary>
        private static void Size(Image image, float metres)
        {
            float s = metres * UnitsPerMetre / 100f;
            image.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        private static void Size(Image image, float width, float length)
        {
            image.rectTransform.localScale = new Vector3(width * UnitsPerMetre / 100f, length * UnitsPerMetre / 100f, 1f);
        }

        /// <summary>Fades a picture (its colour stays; the alpha goes on its renderer, so it needs no rebuild).</summary>
        private static void Fade(Image image, float alpha)
        {
            image.canvasRenderer.SetAlpha(Mathf.Clamp01(alpha));
        }

        private static Image AddImage(Transform parent, string name, bool onTop)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(100f, 100f);
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            if (onTop) image.material = OnTop;
            return image;
        }

        /// <summary>Every frame (from SpecialRuntime.Update): moves, fades and ends the effects.</summary>
        internal static void Update()
        {
            if (s_waiting.Count > 0) RetryWaiting();
            bool hide = SpecialHud.GameMenuOpen();
            UpdateEffects(hide);
            GamblerFx.Update(hide);
            // After the rings, which keep their labels' time. The words are drawn over the screen,
            // so they also give way to whatever the game puts over its kitchen icons.
            FxLabels.Update(hide || SpecialHud.KitchenUiHidden() || SkillSelectScreen.IsOpen);
        }

        private static void UpdateEffects(bool hide)
        {
            if (s_effects.Count == 0) return;
            float now = Time.unscaledTime;
            Camera camera = GameCamera();
            // A warning clock counts kitchen time: it holds still while the game is paused, like the
            // wind-up it shows (Telegraph lands on SpecialRuntime.Now, which stops in a pause).
            bool paused = TimeManager.IsPaused(TimeManager.PauseLayer.Main);
            float dt = Time.unscaledDeltaTime;
            for (int i = s_effects.Count - 1; i >= 0; i--)
            {
                Effect effect = s_effects[i];
                if (paused && (effect.Charge || effect.Kind == Kind.Charge))
                {
                    effect.Start += dt;
                    effect.End += dt;
                    if (effect.Line != null) effect.Line.End = effect.End;
                }
                if (effect.Root == null || now >= effect.End || (effect.Kind == Kind.Mark && effect.Follow == null))
                {
                    Remove(i);
                    continue;
                }
                // Nothing of ours over the pause menu or a dialog.
                if (effect.Root.activeSelf == hide) effect.Root.SetActive(!hide);
                if (hide) continue;
                Place(effect, now, camera);
            }
        }

        private static void Place(Effect effect)
        {
            Place(effect, Time.unscaledTime, GameCamera());
        }

        private static void Place(Effect effect, float now, Camera camera)
        {
            float life = Mathf.Max(0.01f, effect.End - effect.Start);
            float t = Mathf.Clamp01((now - effect.Start) / life);
            Transform root = effect.Root.transform;
            switch (effect.Kind)
            {
                case Kind.Burst:
                {
                    root.position = effect.Position + Vector3.up * RingLift;
                    root.rotation = Quaternion.Euler(90f, 0f, 0f);
                    float across = effect.Radius * 2f;
                    float ease = 1f - (1f - t) * (1f - t) * (1f - t);
                    // A flash, the shockwave, and a second, brighter one just behind it.
                    Size(effect.Inner, across * Mathf.Lerp(0.45f, 1.05f, ease));
                    Fade(effect.Inner, 0.5f * (1f - t) * (1f - t));
                    Size(effect.Image, across * Mathf.Lerp(0.2f, 1f, ease));
                    Fade(effect.Image, 1f - t);
                    float late = Mathf.Clamp01((t - 0.15f) / 0.85f);
                    Size(effect.Extra, across * Mathf.Lerp(0.15f, 0.75f, 1f - (1f - late) * (1f - late) * (1f - late)));
                    Fade(effect.Extra, t > 0.15f ? 0.7f * (1f - late) : 0f);
                    if (effect.SparkCount > 0) PlaceSparks(effect, now - effect.Start, t, camera);
                    break;
                }
                case Kind.Mark:
                {
                    Vector3 at = effect.Follow.position;
                    Bounds bounds;
                    float floor = effect.Surface != null ? effect.Surface.position.y
                        : effect.Follow.GetComponent<PlayerControls>() != null || !BoundsOf(effect.Renderers, out bounds)
                        ? at.y
                        : bounds.min.y;
                    root.position = new Vector3(at.x, floor + RingLift, at.z);
                    // The dashes inside turn with it, so it reads as working (a warning's clock stays still).
                    root.rotation = Quaternion.Euler(90f, effect.Charge ? 0f : (now * 60f) % 360f, 0f);
                    // Pops in, then breathes; fades over its last quarter second.
                    float age = now - effect.Start;
                    float pop = age < 0.2f ? Mathf.Lerp(1.5f, 1f, age / 0.2f) : 1f + 0.06f * Mathf.Sin(age * 6f);
                    float across = effect.Radius * 2f * pop;
                    float fade = Mathf.Clamp01((effect.End - now) / 0.25f);
                    Size(effect.Image, across);
                    Fade(effect.Image, 0.95f * fade);
                    Size(effect.Inner, across * 1.1f);
                    Fade(effect.Inner, (0.26f + 0.08f * Mathf.Sin(age * 4f)) * fade);
                    Size(effect.Extra, across);
                    Fade(effect.Extra, 0.8f * fade);
                    // A ripple going out every 1.4 s (less far on a counter top, to keep off the next one).
                    float ripple = (age % 1.4f) / 1.4f;
                    Size(effect.Ping, across * Mathf.Lerp(1f, effect.Surface != null ? 1.3f : 1.55f, ripple));
                    Fade(effect.Ping, 0.5f * (1f - ripple) * (1f - ripple) * fade);
                    if (effect.Charge) PlaceCharge(effect, across, t, fade);
                    // Its word (in the stack over the thing, FxLabels) lasts as long as the ring.
                    if (effect.Line != null) effect.Line.End = effect.End;
                    break;
                }
                case Kind.Charge:
                {
                    root.position = effect.Position + Vector3.up * RingLift;
                    root.rotation = Quaternion.Euler(90f, 0f, 0f);
                    float across = effect.Radius * 2f;
                    Size(effect.Image, across);
                    Fade(effect.Image, 0.95f);
                    Size(effect.Inner, across * 1.05f);
                    Fade(effect.Inner, 0.15f + 0.15f * t);
                    PlaceCharge(effect, across, t, 1f);
                    break;
                }
                case Kind.Beam:
                {
                    Vector3 from = effect.Position, to = effect.To;
                    Vector3 flat = to - from;
                    flat.y = 0f;
                    float length = Mathf.Max(0.1f, flat.magnitude);
                    root.position = (from + to) * 0.5f + Vector3.up * (RingLift + 0.02f);
                    root.rotation = Quaternion.LookRotation(Vector3.down, flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward);
                    // A soft wide band, the bright core, and a spark running from the start to the end.
                    Size(effect.Inner, 0.95f * (1f - 0.3f * t), length + 0.7f);
                    Fade(effect.Inner, 0.4f * (1f - t));
                    Size(effect.Image, 0.28f * (1f - 0.5f * t), length);
                    Fade(effect.Image, 0.85f * (1f - t));
                    float run = Mathf.Clamp01(t / 0.6f);
                    effect.Extra.rectTransform.anchoredPosition = new Vector2(0f, (run - 0.5f) * length * UnitsPerMetre);
                    Size(effect.Extra, 0.8f);
                    Fade(effect.Extra, t < 0.6f ? 0.95f : 0.95f * (1f - (t - 0.6f) / 0.4f));
                    break;
                }
            }
        }

        /// <summary>A warning's clock: the pie filled to <paramref name="t"/>, and a ring closing in that meets the edge when it is full.</summary>
        private static void PlaceCharge(Effect effect, float across, float t, float fade)
        {
            effect.Fill.fillAmount = t;
            Size(effect.Fill, across * 0.96f);
            Fade(effect.Fill, (0.3f + 0.25f * t) * fade);
            Size(effect.Extra, across * Mathf.Lerp(1.9f, 1f, t * t));
            Fade(effect.Extra, (0.25f + 0.7f * t) * fade);
        }

        /// <summary>The sparks <paramref name="age"/> seconds after they were thrown: flying up, falling, shrinking and fading.</summary>
        private static void PlaceSparks(Effect effect, float age, float t, Camera camera)
        {
            Transform sparks = effect.SparkRoot;
            sparks.position = effect.Position + Vector3.up * 0.15f;
            sparks.rotation = camera != null ? camera.transform.rotation : Quaternion.identity;
            float alpha = 1f - t * t;
            for (int i = 0; i < effect.SparkCount; i++)
            {
                Vector3 v = effect.SparkVel[i];
                Image image = effect.Sparks[i];
                image.rectTransform.anchoredPosition =
                    new Vector2(v.x * age, v.y * age - 0.5f * SparkGravity * age * age) * UnitsPerMetre;
                Size(image, v.z * (1f - 0.6f * t));
                Fade(image, alpha);
            }
        }

        private static void Remove(int index)
        {
            Effect effect = s_effects[index];
            s_effects.RemoveAt(index);
            if (effect.Key != null)
            {
                Effect current;
                if (s_marks.TryGetValue(effect.Key, out current) && current == effect) s_marks.Remove(effect.Key);
            }
            if (effect.Line != null) effect.Line.End = 0f;
            effect.Line = null;
            effect.Follow = null;
            effect.Renderers = null;
            if (effect.Root == null) return;
            if (s_pool.Count < MaxPooled)
            {
                effect.Root.SetActive(false);
                s_pool.Add(effect);
            }
            else Object.Destroy(effect.Root);
        }

        /// <summary>Removes every effect (the level ended).</summary>
        internal static void Clear()
        {
            for (int i = s_effects.Count - 1; i >= 0; i--) Remove(i);
            s_effects.Clear();
            for (int i = 0; i < s_pool.Count; i++)
                if (s_pool[i].Root != null) Object.Destroy(s_pool[i].Root);
            s_pool.Clear();
            s_activatedChef = null;
            s_activatedFrame = -1;
            s_marks.Clear();
            s_sent.Clear();
            s_waiting.Clear();
            FxLabels.Clear();
            GamblerFx.Clear();
        }
    }
}
