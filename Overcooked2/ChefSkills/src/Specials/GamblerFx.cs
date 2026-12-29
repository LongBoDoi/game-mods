using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// GAMBLER's roll over the pass (this machine; the host sends it with SpecialFx.GambleAll): a big
    /// "xN" with its own show and sound (<see cref="GamblerSound"/>) for each roll.
    ///   x0: the number slams down, shakes, droops and falls, coins fly off and go grey, a rain cloud.
    ///   x1: the number pops up with a ring and a few sparkles.
    ///   x2: the number punches in gold and beats, party poppers throw ribbons and confetti.
    ///   x3: a spinning-in rainbow number on turning rays, four fireworks, ribbons and confetti rain.
    /// Drawn on a world canvas facing the camera, over the kitchen. The pictures are kept and reused.
    /// </summary>
    internal static class GamblerFx
    {
        private const float UnitsPerMetre = 250f;
        private const int MaxShows = 3;
        private const int Prewarm = 320;
        private static readonly float[] Lengths = { 2.3f, 1.4f, 2.0f, 3.0f };
        private static readonly float[] TextSize = { 1.7f, 1.5f, 2.0f, 2.5f };
        private static readonly Color[] Party =
        {
            new Color(1f, 0.3f, 0.35f), new Color(1f, 0.85f, 0.2f), new Color(0.35f, 0.9f, 0.45f), new Color(0.3f, 0.65f, 1f),
            new Color(0.75f, 0.45f, 1f), new Color(1f, 0.5f, 0.8f), new Color(1f, 0.6f, 0.2f),
        };

        /// <summary>One moving picture: a spark, a confetti piece, a coin, a raindrop, a ring, a rocket, or a ribbon (segments).</summary>
        private sealed class Bit
        {
            public Image Image;
            public Image[] Segments;
            public Vector2[] Trail;
            public float TrailAt;
            public Vector2 Pos, Vel;
            public float Born, Life, Gravity, Drag, Angle, Spin, Width, Height, Grow, Flutter, Phase, Twinkle, Wave;
            public Color Colour, TurnTo;
            /// <summary>A ring: grows from Width to Height across, fading.</summary>
            public bool Ring;
            /// <summary>A rocket: bursts this many seconds after it went up (0: not a rocket).</summary>
            public float Explode;
            public float Hue, NextTrail;
        }

        private sealed class Show
        {
            public GameObject Root;
            public RectTransform Back, Front, TextRect;
            public Text Text;
            public GamblerGradient Gradient;
            public Image Halo, Rays, Rays2;
            public Image[] Cloud;
            public readonly List<Bit> Bits = new List<Bit>();
            public int Roll, Done;
            public float Start, Age, NextDrip, ShakeUntil;
        }

        private static readonly List<Show> s_shows = new List<Show>();
        private static readonly List<Image> s_free = new List<Image>();
        private static GameObject s_poolRoot;
        private static int s_made;
        private static Sprite s_rays;

        // --- starting one ----------------------------------------------------------------------

        /// <summary>This machine: the show for a roll of 0 to 3 at <paramref name="at"/> (over the pass), with its sound.</summary>
        internal static void Play(Vector3 at, int roll)
        {
            if (roll < 0 || roll > 3 || !SpecialRuntime.InLevel) return;
            GamblerSound.Play(roll);
            while (s_shows.Count >= MaxShows) End(0);
            Camera camera = SpecialFx.GameCamera();
            // Kept on screen: a pass at the top or side edge would cut the number off.
            if (camera != null)
            {
                Vector3 view = camera.WorldToViewportPoint(at);
                if (view.z > 0f)
                {
                    view.x = Mathf.Clamp(view.x, 0.18f, 0.82f);
                    view.y = Mathf.Clamp(view.y, 0.25f, 0.72f);
                    at = camera.ViewportToWorldPoint(view);
                }
            }
            var show = new Show { Roll = roll, Start = Time.unscaledTime };
            show.Root = new GameObject("ChefSkills_Gambler x" + roll, typeof(RectTransform));
            Canvas canvas = show.Root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 130;
            var rect = (RectTransform)show.Root.transform;
            rect.sizeDelta = new Vector2(100f, 100f);
            rect.localScale = Vector3.one / UnitsPerMetre;
            rect.position = at;
            if (camera != null) rect.rotation = camera.transform.rotation;
            show.Back = Layer(rect, "Back");
            show.TextRect = Layer(rect, "Number");
            show.Front = Layer(rect, "Front");
            MakeText(show);
            s_shows.Add(show);
            Step(show, 0f);
        }

        private static RectTransform Layer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(100f, 100f);
            return rect;
        }

        private static void MakeText(Show show)
        {
            Text text = show.TextRect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = SpecialFx.Font;
            text.fontSize = 200;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.material = SpecialFx.OnTopMaterial;
            text.color = Color.white;
            text.text = "x" + show.Roll;
            // The gradient first, so the outline and shadow keep their own colour.
            show.Gradient = show.TextRect.gameObject.AddComponent<GamblerGradient>();
            Color top, bottom, edge;
            switch (show.Roll)
            {
                case 0: top = new Color(0.78f, 0.78f, 0.84f); bottom = new Color(0.5f, 0.12f, 0.14f); edge = new Color(0.08f, 0.06f, 0.08f); break;
                case 1: top = Color.white; bottom = new Color(0.55f, 0.85f, 1f); edge = new Color(0.04f, 0.14f, 0.34f); break;
                case 2: top = new Color(1f, 0.97f, 0.5f); bottom = new Color(1f, 0.55f, 0.1f); edge = new Color(0.36f, 0.14f, 0.02f); break;
                default: top = Color.white; bottom = Color.white; edge = new Color(0.16f, 0.03f, 0.26f); break;
            }
            show.Gradient.Top = top;
            show.Gradient.Bottom = bottom;
            Outline outline = show.TextRect.gameObject.AddComponent<Outline>();
            outline.effectColor = edge;
            outline.effectDistance = new Vector2(7f, -7f);
            Shadow shadow = show.TextRect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(4f, -16f);
            show.Text = text;
        }

        // --- every frame ----------------------------------------------------------------------

        /// <summary>Every frame (from SpecialFx.Update): runs the shows, and makes the pictures ahead while a Gambler plays.</summary>
        internal static void Update(bool hide)
        {
            if (s_shows.Count == 0)
            {
                if (s_made < Prewarm && SpecialRuntime.InLevel && SpecialRuntime.AnyHas(Special.Gambler))
                    for (int i = 0; i < 24 && s_made < Prewarm; i++) Give(NewImage());
                return;
            }
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = s_shows.Count - 1; i >= 0; i--)
            {
                Show show = s_shows[i];
                if (show.Root == null || now - show.Start >= Lengths[show.Roll])
                {
                    End(i);
                    continue;
                }
                if (show.Root.activeSelf == hide) show.Root.SetActive(!hide);
                if (hide) continue;
                show.Age = now - show.Start;
                Step(show, dt);
            }
        }

        private static void Step(Show show, float dt)
        {
            switch (show.Roll)
            {
                case 0: Bust(show); break;
                case 1: Even(show); break;
                case 2: Double(show); break;
                default: Jackpot(show); break;
            }
            MoveBits(show, dt);
        }

        /// <summary>True once, the first frame <paramref name="when"/> holds (step <paramref name="n"/> of the show).</summary>
        private static bool Once(Show show, int n, bool when)
        {
            if (!when || (show.Done & (1 << n)) != 0) return false;
            show.Done |= 1 << n;
            return true;
        }

        private static void PlaceText(Show show, Vector2 offset, float scaleX, float scaleY, float angle, float alpha)
        {
            if (show.Age < show.ShakeUntil) offset += Random.insideUnitCircle * 0.09f;
            float size = TextSize[show.Roll];
            show.TextRect.anchoredPosition = offset * UnitsPerMetre;
            show.TextRect.localScale = new Vector3(size * scaleX, size * scaleY, 1f);
            show.TextRect.localRotation = Quaternion.Euler(0f, 0f, angle);
            show.Text.canvasRenderer.SetAlpha(Mathf.Clamp01(alpha));
        }

        // x0: slams down, squashes, shakes; droops; falls away. Coins and dust at the slam; a rain cloud over it.
        private static void Bust(Show show)
        {
            float age = show.Age;
            Vector2 at = Vector2.zero;
            float sx = 1f, sy = 1f, angle = 0f;
            if (age < 0.15f)
            {
                float t = age / 0.15f;
                at.y = 1.6f * (1f - t * t);
            }
            else
            {
                float d = age - 0.15f;
                float squash = 0.35f * Mathf.Exp(-d * 10f) * Mathf.Cos(d * 28f);
                sx = 1f + squash;
                sy = 1f - squash;
                if (d < 0.3f) at.x = Mathf.Sin(age * 95f) * 0.07f * (1f - d / 0.3f);
                float droop = Mathf.SmoothStep(0f, 1f, (age - 0.55f) / 0.45f);
                angle = -16f * droop + 3f * Mathf.Sin(age * 7f) * droop;
            }
            if (age > 1.35f)
            {
                float f = age - 1.35f;
                at.y -= 3.5f * f * f;
                angle -= 40f * f;
            }
            PlaceText(show, at, sx, sy, angle, 1f - Mathf.Clamp01((age - 1.7f) / 0.5f));

            if (Once(show, 0, age >= 0.15f))
            {
                show.ShakeUntil = age + 0.25f;
                Ring(show, new Vector2(0f, -0.45f), new Color(0.6f, 0.6f, 0.65f), 0.5f, 2.6f, 0.45f);
                for (int i = 0; i < 10; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    Bit dust = Add(show, false, SpecialFx.Glow, new Color(0.62f, 0.62f, 0.66f, 0.7f), new Vector2(side * 0.3f, -0.5f),
                        new Vector2(side * Random.Range(1.5f, 3.2f), Random.Range(0.1f, 0.8f)), 0.45f, 0.45f, Random.Range(0.6f, 0.9f));
                    dust.Drag = 4f;
                    dust.Grow = 1.3f;
                }
                for (int i = 0; i < 7; i++)
                {
                    Bit coin = Add(show, true, SpecialFx.Disc, new Color(1f, 0.8f, 0.2f), new Vector2(Random.Range(-0.4f, 0.4f), 0f),
                        new Vector2(Random.Range(-2.6f, 2.6f), Random.Range(3f, 5f)), 0.26f, 0.26f, Random.Range(0.9f, 1.2f));
                    coin.Gravity = 9f;
                    coin.Flutter = Random.Range(12f, 20f);
                    coin.Phase = Random.value * 6f;
                    coin.TurnTo = new Color(0.35f, 0.35f, 0.38f);
                }
            }
            if (Once(show, 1, age >= 0.35f))
            {
                show.Cloud = new Image[3];
                for (int i = 0; i < 3; i++) show.Cloud[i] = Take(show.Back, SpecialFx.Disc, new Color(0.33f, 0.35f, 0.42f));
            }
            if (show.Cloud != null)
            {
                float pop = Mathf.Clamp01((age - 0.35f) / 0.2f);
                float fade = 1f - Mathf.Clamp01((age - 1.85f) / 0.4f);
                float bob = 0.04f * Mathf.Sin(age * 5f);
                Puff(show.Cloud[0], new Vector2(-0.38f, 1.35f + bob), 0.8f * pop, fade);
                Puff(show.Cloud[1], new Vector2(0f, 1.5f + bob), 1.05f * pop, fade);
                Puff(show.Cloud[2], new Vector2(0.4f, 1.35f + bob), 0.75f * pop, fade);
            }
            if (age >= 0.45f && age <= 1.75f)
                while (show.NextDrip <= age)
                {
                    show.NextDrip = Mathf.Max(show.NextDrip, 0.45f) + 0.035f;
                    Bit drop = Add(show, false, null, new Color(0.55f, 0.75f, 1f, 0.85f), new Vector2(Random.Range(-0.6f, 0.6f), 1.2f),
                        new Vector2(0f, -5.5f), 0.035f, 0.2f, 0.5f);
                    drop.Born = show.NextDrip - 0.035f;
                }
        }

        private static void Puff(Image image, Vector2 at, float size, float alpha)
        {
            image.rectTransform.anchoredPosition = at * UnitsPerMetre;
            image.rectTransform.localScale = new Vector3(size * UnitsPerMetre / 100f, size * 0.8f * UnitsPerMetre / 100f, 1f);
            image.canvasRenderer.SetAlpha(alpha);
        }

        // x1: pops up and floats, a ring and a few sparkles.
        private static void Even(Show show)
        {
            float age = show.Age;
            float t = age / 0.3f;
            float s = t < 1f ? BackOut(t) : 1f;
            PlaceText(show, new Vector2(0f, 0.3f * age), s, s, 7f * Mathf.Sin(age * 10f) * Mathf.Exp(-age * 3f), 1f - Mathf.Clamp01((age - 1.05f) / 0.35f));
            if (Once(show, 0, true))
            {
                show.Halo = Take(show.Back, SpecialFx.Glow, new Color(0.6f, 0.85f, 1f));
                Ring(show, Vector2.zero, new Color(0.5f, 0.85f, 1f), 0.4f, 2.8f, 0.5f);
                for (int i = 0; i < 12; i++)
                {
                    float a = (i + Random.value * 0.5f) / 12f * Mathf.PI * 2f;
                    Bit spark = Add(show, false, SpecialFx.Sparkle, i % 2 == 0 ? Color.white : new Color(0.6f, 0.88f, 1f), Vector2.zero,
                        new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2.6f, 3.4f), 0.3f, 0.3f, Random.Range(0.6f, 0.8f));
                    spark.Gravity = 1f;
                    spark.Drag = 2.2f;
                    spark.Twinkle = 18f;
                    spark.Phase = Random.value * 6f;
                }
            }
            if (Once(show, 1, age >= 0.12f)) Ring(show, Vector2.zero, Color.white, 0.3f, 1.8f, 0.4f);
            Glowing(show.Halo, new Vector2(0f, 0.3f * age), 2.4f * Mathf.Min(1f, t), 0.45f * (1f - Mathf.Clamp01((age - 0.9f) / 0.5f)));
        }

        // x2: punches in gold and beats twice; two party poppers, confetti, twinkles.
        private static void Double(Show show)
        {
            float age = show.Age;
            float t = age / 0.35f;
            float s = t < 1f ? Mathf.LerpUnclamped(2.4f, 1f, BackOut(t)) : 1f;
            if (age > 0.45f && age < 1.25f) s *= 1f + 0.1f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin((age - 0.45f) * Mathf.PI * 2.5f)), 2f);
            float alpha = 1f - Mathf.Clamp01((age - 1.6f) / 0.4f);
            PlaceText(show, new Vector2(0f, 0.15f * age), s, s, 5f * Mathf.Sin(age * 5f), alpha);
            if (Once(show, 0, true))
            {
                show.Halo = Take(show.Back, SpecialFx.Glow, new Color(1f, 0.8f, 0.3f));
                Ring(show, Vector2.zero, new Color(1f, 0.8f, 0.25f), 0.5f, 3.2f, 0.55f);
            }
            if (Once(show, 1, age >= 0.06f))
            {
                Poppers(show, 7, -0.8f);
                Confetti(show, 26);
            }
            if (Once(show, 2, age >= 0.15f)) Ring(show, Vector2.zero, Color.white, 0.4f, 2.2f, 0.45f);
            if (age >= 0.3f && age <= 1.6f)
                while (show.NextDrip <= age)
                {
                    show.NextDrip = Mathf.Max(show.NextDrip, 0.3f) + 0.12f;
                    Twinkle(show, new Color(1f, 0.95f, 0.6f), 1.4f, 0.9f);
                }
            Glowing(show.Halo, new Vector2(0f, 0.15f * age), 2.9f * Mathf.Min(1f, t) * s, 0.5f * alpha);
        }

        // x3: spins in on turning rays, rainbow; four fireworks, poppers, confetti rain.
        private static void Jackpot(Show show)
        {
            float age = show.Age;
            float t = age / 0.5f;
            float s, angle;
            if (t < 1f)
            {
                s = BackOut(t);
                angle = -540f * (1f - t) * (1f - t);
            }
            else
            {
                s = 1f + 0.06f * Mathf.Sin((age - 0.5f) * 8f);
                angle = 4f * Mathf.Sin(age * 3f);
            }
            float alpha = 1f - Mathf.Clamp01((age - 2.55f) / 0.45f);
            PlaceText(show, new Vector2(0f, 0.1f * age), s, s, angle, alpha);
            float hue = age * 0.5f % 1f;
            show.Gradient.Top = Color.HSVToRGB(hue, 0.55f, 1f);
            show.Gradient.Bottom = Color.HSVToRGB((hue + 0.2f) % 1f, 0.95f, 1f);
            show.Text.SetVerticesDirty();

            if (Once(show, 0, true))
            {
                show.Halo = Take(show.Back, SpecialFx.Glow, new Color(1f, 0.9f, 0.5f));
                show.Rays = Take(show.Back, Rays, new Color(1f, 0.82f, 0.3f));
                show.Rays2 = Take(show.Back, Rays, Color.white);
                Ring(show, Vector2.zero, new Color(1f, 0.85f, 0.3f), 0.5f, 4.5f, 0.7f);
            }
            for (int i = 0; i < GamblerSound.RocketAt.Length; i++)
                if (Once(show, 1 + i, age >= GamblerSound.RocketAt[i])) Rocket(show, i);
            if (Once(show, 6, age >= 0.45f))
            {
                Poppers(show, 9, -1.1f);
                Confetti(show, 30);
                Ring(show, Vector2.zero, Color.white, 0.4f, 3f, 0.5f);
            }
            if (age >= 0.6f && age <= 2.4f)
                while (show.NextDrip <= age)
                {
                    show.NextDrip = Mathf.Max(show.NextDrip, 0.6f) + 0.03f;
                    Bit piece = Add(show, true, null, Party[Random.Range(0, Party.Length)], new Vector2(Random.Range(-3.6f, 3.6f), 3.2f),
                        new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(-1.8f, -1f)), 0.09f, 0.14f, 2.2f);
                    piece.Gravity = 0.6f;
                    piece.Drag = 0.4f;
                    piece.Spin = Random.Range(-300f, 300f);
                    piece.Flutter = Random.Range(8f, 16f);
                    piece.Phase = Random.value * 6f;
                }
            float pop = Mathf.Min(1f, BackOut(Mathf.Clamp01(age / 0.35f)));
            Glowing(show.Halo, Vector2.zero, 3.6f * pop * (1f + 0.08f * Mathf.Sin(age * 6f)), 0.55f * alpha);
            Spin(show.Rays, 5.5f * pop, age * 35f, Color.Lerp(new Color(1f, 0.82f, 0.3f), Color.HSVToRGB(hue, 0.6f, 1f), 0.35f), 0.55f * alpha);
            Spin(show.Rays2, 4.2f * pop, -age * 50f, Color.white, 0.4f * alpha);
        }

        private static void Glowing(Image image, Vector2 at, float size, float alpha)
        {
            if (image == null) return;
            image.rectTransform.anchoredPosition = at * UnitsPerMetre;
            image.rectTransform.localScale = Vector3.one * (size * UnitsPerMetre / 100f);
            image.canvasRenderer.SetAlpha(Mathf.Clamp01(alpha));
        }

        private static void Spin(Image image, float size, float angle, Color colour, float alpha)
        {
            if (image == null) return;
            image.color = colour;
            image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            Glowing(image, Vector2.zero, size, alpha);
        }

        private static float BackOut(float t)
        {
            float u = t - 1f;
            return 1f + 2.7f * u * u * u + 1.7f * u * u;
        }

        // --- pieces ---------------------------------------------------------------------------

        private static Bit Add(Show show, bool front, Sprite sprite, Color colour, Vector2 at, Vector2 velocity, float width, float height, float life)
        {
            var bit = new Bit
            {
                Image = Take(front ? show.Front : show.Back, sprite, colour), Pos = at, Vel = velocity,
                Width = width, Height = height, Life = life, Born = show.Age, Colour = colour,
            };
            show.Bits.Add(bit);
            return bit;
        }

        private static void Ring(Show show, Vector2 at, Color colour, float from, float to, float life)
        {
            Bit ring = Add(show, false, SpecialFx.Ring, colour, at, Vector2.zero, from, to, life);
            ring.Ring = true;
        }

        /// <summary>A sparkle that flashes up somewhere round the number and shrinks away.</summary>
        private static void Twinkle(Show show, Color colour, float across, float up)
        {
            Bit spark = Add(show, true, SpecialFx.Sparkle, colour, new Vector2(Random.Range(-across, across), Random.Range(-up, up)),
                Vector2.zero, 0.45f, 0.45f, 0.45f);
            spark.Grow = -0.9f;
            spark.Spin = 200f;
        }

        /// <summary>Two party poppers under the number, left and right, each throwing <paramref name="count"/> ribbons up and out.</summary>
        private static void Poppers(Show show, int count, float y)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var from = new Vector2(1.2f * side, y);
                Bit flash = Add(show, false, SpecialFx.Glow, new Color(1f, 0.95f, 0.7f), from, Vector2.zero, 0.4f, 1.3f, 0.25f);
                flash.Ring = true;
                for (int i = 0; i < count; i++)
                {
                    float a = (side < 0 ? Random.Range(95f, 140f) : Random.Range(40f, 85f)) * Mathf.Deg2Rad;
                    Ribbon(show, from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(5.5f, 7.5f), Party[(i + (side < 0 ? 0 : 3)) % Party.Length]);
                }
            }
        }

        private static void Ribbon(Show show, Vector2 at, Vector2 velocity, Color colour)
        {
            const int segments = 5;
            var bit = new Bit
            {
                Pos = at, Vel = velocity, Width = 0.07f, Life = Random.Range(1.3f, 1.7f), Born = show.Age, Colour = colour,
                Gravity = 5f, Drag = 1.4f, Wave = 2.5f, Phase = Random.value * 6f,
                Segments = new Image[segments], Trail = new Vector2[segments],
            };
            for (int i = 0; i < segments; i++)
            {
                bit.Segments[i] = Take(show.Front, null, colour);
                bit.Trail[i] = at;
            }
            show.Bits.Add(bit);
        }

        private static void Confetti(Show show, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Bit piece = Add(show, true, null, Party[i % Party.Length], Vector2.zero,
                    new Vector2(Mathf.Cos(a), Mathf.Sin(a) + 0.4f) * Random.Range(3f, 6f), 0.09f, 0.14f, Random.Range(1.4f, 1.8f));
                piece.Gravity = 3.5f;
                piece.Drag = 2.2f;
                piece.Spin = Random.Range(-400f, 400f);
                piece.Flutter = Random.Range(10f, 18f);
                piece.Phase = Random.value * 6f;
            }
        }

        /// <summary>A firework going up from under the number, to burst <see cref="GamblerSound.Fuse"/> s later (with its boom).</summary>
        private static void Rocket(Show show, int n)
        {
            float[] across = { -2.4f, 2.3f, -1.3f, 1.5f };
            float x = across[n % across.Length];
            Bit rocket = Add(show, false, SpecialFx.Glow, new Color(1f, 0.85f, 0.55f), new Vector2(x, -1.8f),
                new Vector2(-x * 0.15f, Random.Range(6.4f, 7.4f)), 0.3f, 0.3f, GamblerSound.Fuse + 0.1f);
            rocket.Gravity = 6f;
            rocket.Explode = GamblerSound.Fuse;
            rocket.Hue = (n * 0.27f + Random.value * 0.15f) % 1f;
        }

        private static void Burst(Show show, Bit rocket)
        {
            Color colour = Color.HSVToRGB(rocket.Hue, 0.75f, 1f);
            Color light = Color.Lerp(colour, Color.white, 0.5f);
            for (int i = 0; i < 22; i++)
            {
                float a = (i + Random.value * 0.3f) / 22f * Mathf.PI * 2f;
                Bit spark = Add(show, false, SpecialFx.Sparkle, i % 3 == 0 ? light : colour, rocket.Pos,
                    new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(3f, 4.2f), 0.26f, 0.26f, Random.Range(0.9f, 1.3f));
                spark.Gravity = 2.2f;
                spark.Drag = 1.6f;
                spark.Twinkle = 25f;
                spark.Phase = Random.value * 6f;
            }
            for (int i = 0; i < 6; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Bit glow = Add(show, false, SpecialFx.Glow, light, rocket.Pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.5f, 0.35f, 0.35f, 0.6f);
                glow.Drag = 2f;
            }
            Ring(show, rocket.Pos, colour, 0.3f, 3.2f, 0.45f);
            Bit flash = Add(show, false, SpecialFx.Glow, Color.white, rocket.Pos, Vector2.zero, 0.5f, 2.2f, 0.3f);
            flash.Ring = true;
            show.ShakeUntil = show.Age + 0.15f;
        }

        private static void MoveBits(Show show, float dt)
        {
            float age0 = show.Age;
            for (int i = show.Bits.Count - 1; i >= 0; i--)
            {
                Bit bit = show.Bits[i];
                float age = age0 - bit.Born;
                if (bit.Explode > 0f && age >= bit.Explode) Burst(show, bit);
                if (age >= bit.Life || (bit.Explode > 0f && age >= bit.Explode))
                {
                    Drop(bit);
                    show.Bits.RemoveAt(i);
                    continue;
                }
                float k = Mathf.Clamp01(age / bit.Life);
                bit.Vel.y -= bit.Gravity * dt;
                if (bit.Drag > 0f) bit.Vel *= Mathf.Exp(-bit.Drag * dt);
                if (bit.Wave != 0f && bit.Vel.sqrMagnitude > 1e-4f)
                    bit.Pos += new Vector2(-bit.Vel.y, bit.Vel.x).normalized * (Mathf.Sin(age * 11f + bit.Phase) * bit.Wave * dt);
                bit.Pos += bit.Vel * dt;
                bit.Angle += bit.Spin * dt;
                // A rocket leaves a trail of warm sparks.
                if (bit.Explode > 0f && age >= bit.NextTrail)
                {
                    bit.NextTrail = age + 0.03f;
                    Add(show, false, SpecialFx.Glow, new Color(1f, 0.7f, 0.3f), bit.Pos, new Vector2(0f, -0.5f), 0.16f, 0.16f, 0.3f);
                }

                float alpha = bit.Ring ? (1f - k) * (1f - k) : k < 0.65f ? 1f : 1f - (k - 0.65f) / 0.35f;
                if (bit.Twinkle > 0f) alpha *= 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(age * bit.Twinkle + bit.Phase));
                if (bit.Segments != null)
                {
                    PlaceRibbon(bit, age, alpha);
                    continue;
                }
                float w = bit.Width, h = bit.Height;
                if (bit.Ring)
                    w = h = Mathf.Lerp(bit.Width, bit.Height, 1f - (1f - k) * (1f - k) * (1f - k));
                else if (bit.Grow != 0f)
                {
                    w *= Mathf.Max(0f, 1f + bit.Grow * k);
                    h *= Mathf.Max(0f, 1f + bit.Grow * k);
                }
                // Confetti and coins turn over as they fly.
                if (bit.Flutter > 0f) w *= Mathf.Cos(age * bit.Flutter + bit.Phase);
                RectTransform rect = bit.Image.rectTransform;
                rect.anchoredPosition = bit.Pos * UnitsPerMetre;
                rect.localRotation = Quaternion.Euler(0f, 0f, bit.Angle);
                rect.localScale = new Vector3(w * UnitsPerMetre / 100f, h * UnitsPerMetre / 100f, 1f);
                if (bit.TurnTo.a > 0f) bit.Image.color = Color.Lerp(bit.Colour, bit.TurnTo, k);
                bit.Image.canvasRenderer.SetAlpha(alpha);
            }
        }

        /// <summary>A ribbon: segments along where its head has been, thinning and fading towards the tail.</summary>
        private static void PlaceRibbon(Bit bit, float age, float alpha)
        {
            Vector2[] trail = bit.Trail;
            if (age >= bit.TrailAt)
            {
                bit.TrailAt = age + 0.03f;
                for (int i = trail.Length - 1; i > 0; i--) trail[i] = trail[i - 1];
                trail[0] = bit.Pos;
            }
            for (int i = 0; i < bit.Segments.Length; i++)
            {
                Vector2 from = i == 0 ? bit.Pos : trail[i - 1], to = trail[i];
                Vector2 d = to - from;
                float length = d.magnitude;
                RectTransform rect = bit.Segments[i].rectTransform;
                rect.anchoredPosition = (from + to) * 0.5f * UnitsPerMetre;
                rect.localRotation = Quaternion.Euler(0f, 0f, length > 1e-4f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg : 0f);
                float width = bit.Width * (1f - 0.4f * i / bit.Segments.Length);
                rect.localScale = new Vector3((length + width) * UnitsPerMetre / 100f, width * UnitsPerMetre / 100f, 1f);
                bit.Segments[i].canvasRenderer.SetAlpha(alpha * (1f - 0.5f * i / bit.Segments.Length));
            }
        }

        // --- the pictures, kept and reused -------------------------------------------------------

        /// <summary>Twelve soft white rays out of the middle (the jackpot's sunburst).</summary>
        private static Sprite Rays
        {
            get
            {
                if (s_rays == null)
                    s_rays = SpecialFx.MakeShape(128, delegate(float x, float y)
                    {
                        float r = Mathf.Sqrt(x * x + y * y);
                        float ray = Mathf.Clamp01((Mathf.Cos(Mathf.Atan2(y, x) * 12f) - 0.35f) * 2.5f);
                        return ray * Mathf.Pow(Mathf.Clamp01(1f - r), 1.2f) * Mathf.Clamp01(r * 6f);
                    });
                return s_rays;
            }
        }

        private static Image NewImage()
        {
            var go = new GameObject("Bit", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(PoolRoot(), false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(100f, 100f);
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            image.material = SpecialFx.OnTopMaterial;
            image.enabled = false;
            s_made++;
            return image;
        }

        private static Transform PoolRoot()
        {
            if (s_poolRoot == null)
            {
                // Inactive: what waits here draws nothing.
                s_poolRoot = new GameObject("ChefSkills_GamblerPool", typeof(RectTransform));
                s_poolRoot.SetActive(false);
                s_free.Clear();
                s_made = 0;
            }
            return s_poolRoot.transform;
        }

        private static Image Take(RectTransform parent, Sprite sprite, Color colour)
        {
            Image image = null;
            while (image == null && s_free.Count > 0)
            {
                image = s_free[s_free.Count - 1];
                s_free.RemoveAt(s_free.Count - 1);
            }
            if (image == null) image = NewImage();
            RectTransform rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.zero;
            image.sprite = sprite;
            image.color = colour;
            image.canvasRenderer.SetAlpha(1f);
            image.enabled = true;
            return image;
        }

        private static void Give(Image image)
        {
            if (image == null) return;
            image.enabled = false;
            image.rectTransform.SetParent(PoolRoot(), false);
            s_free.Add(image);
        }

        private static void Drop(Bit bit)
        {
            Give(bit.Image);
            if (bit.Segments != null)
                for (int i = 0; i < bit.Segments.Length; i++) Give(bit.Segments[i]);
        }

        private static void End(int index)
        {
            Show show = s_shows[index];
            s_shows.RemoveAt(index);
            for (int i = 0; i < show.Bits.Count; i++) Drop(show.Bits[i]);
            Give(show.Halo);
            Give(show.Rays);
            Give(show.Rays2);
            if (show.Cloud != null)
                for (int i = 0; i < show.Cloud.Length; i++) Give(show.Cloud[i]);
            if (show.Root != null) Object.Destroy(show.Root);
        }

        /// <summary>Removes every show and the kept pictures (the level ended).</summary>
        internal static void Clear()
        {
            for (int i = s_shows.Count - 1; i >= 0; i--) End(i);
            if (s_poolRoot != null) Object.Destroy(s_poolRoot);
            s_poolRoot = null;
            s_free.Clear();
            s_made = 0;
        }
    }

    /// <summary>Colours a text from <see cref="Top"/> to <see cref="Bottom"/> (before its outline and shadow).</summary>
    internal sealed class GamblerGradient : BaseMeshEffect
    {
        public Color Top = Color.white, Bottom = Color.white;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var v = new UIVertex();
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                min = Mathf.Min(min, v.position.y);
                max = Mathf.Max(max, v.position.y);
            }
            float span = Mathf.Max(1e-3f, max - min);
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                Color c = Color.Lerp(Bottom, Top, (v.position.y - min) / span);
                c.a *= v.color.a / 255f;
                v.color = c;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
