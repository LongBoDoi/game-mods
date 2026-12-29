using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Kitchen lights: real-time lights where the kitchen has fire. Nearly every light a level
    /// designer placed is baked into the level's textures, so nothing that moves (chefs, pans,
    /// plates) is lit by them, and a fire on a counter lights nothing at all. These are live:
    ///
    /// - fire pits and barbecues glow all the time;
    /// - hobs, ovens, fryers and burners glow while they cook;
    /// - anything on fire lights the kitchen around it, by how strong the fire is, and casts
    ///   shadows when shadows are on.
    ///
    /// Every light flickers like a flame and fades in and out. The kitchen is scanned twice a
    /// second for stations and fires; the lights themselves are updated every frame. Purely
    /// local: the stations and fires are the ones the game already shows on this screen.
    /// </summary>
    internal static class KitchenLights
    {
        private enum Kind { Pit, Cooker, Fire }

        private sealed class Glow
        {
            internal Component Source;
            internal Kind Kind;
            internal Light Light;
            internal float Level;     // 0..1, eased toward Wanted
            internal float Wanted;
            internal float Seed;
        }

        private static readonly FieldInfo IsCooking = AccessTools.Field(typeof(ClientCookingStation), "m_isCooking");
        private static readonly FieldInfo FireStrength = AccessTools.Field(typeof(ClientFlammable), "m_fireStrength");

        private static readonly Dictionary<Component, Glow> glows = new Dictionary<Component, Glow>();
        private static readonly List<Component> gone = new List<Component>();
        private static float nextScan;
        private static int seed;

        private static readonly Color PitColour = new Color(1f, 0.46f, 0.14f);
        private static readonly Color CookerColour = new Color(1f, 0.56f, 0.24f);
        private static readonly Color FireColour = new Color(1f, 0.42f, 0.1f);

        internal static void ForceScan() { nextScan = 0f; }

        /// <summary>A flame for <see cref="ScreenFx"/>'s heat haze: where its base is, how tall
        /// its hot air rises (metres) and how strong it is now (0..1).</summary>
        internal struct Flame
        {
            internal Vector3 Position;
            internal float Size;
            internal float Strength;
        }

        /// <summary>The flames burning now (fires, fire pits, cookers at work).</summary>
        internal static void CollectFlames(List<Flame> into)
        {
            into.Clear();
            foreach (KeyValuePair<Component, Glow> pair in glows)
            {
                Glow glow = pair.Value;
                if (pair.Key == null || glow.Level < 0.05f) continue;
                float size = glow.Kind == Kind.Fire ? 1.3f : glow.Kind == Kind.Pit ? 0.9f : 0.6f;
                float strength = glow.Kind == Kind.Fire ? 1f : glow.Kind == Kind.Pit ? 0.7f : 0.45f;
                into.Add(new Flame
                {
                    Position = pair.Key.transform.position + Vector3.up * (glow.Kind == Kind.Fire ? 0.6f : 0.9f),
                    Size = size,
                    Strength = strength * glow.Level,
                });
            }
        }

        /// <summary>Run every frame from <see cref="Plugin"/>. <paramref name="track"/>: find
        /// the flames (for the lights or the heat haze); <paramref name="lights"/>: light them.</summary>
        internal static void Tick(bool track, bool lights)
        {
            if (!track)
            {
                if (glows.Count > 0) ReleaseAll();
                return;
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.5f;
                Scan();
            }

            float strength = Mathf.Clamp(Settings.KitchenLightStrength.Value, 0.25f, 2f);
            bool shadows = QualitySettings.shadows != ShadowQuality.Disable;
            float ease = 1f - Mathf.Exp(-Time.deltaTime * 4f);
            float time = Time.time;
            gone.Clear();
            foreach (KeyValuePair<Component, Glow> pair in glows)
            {
                Glow glow = pair.Value;
                if (pair.Key == null) { gone.Add(pair.Key); continue; }
                glow.Level = Mathf.Lerp(glow.Level, glow.Wanted, ease);
                if (glow.Wanted <= 0f && glow.Level < 0.01f) { gone.Add(pair.Key); continue; }
                if (lights)
                {
                    if (glow.Light == null) glow.Light = MakeLight(pair.Key);
                    Shine(glow, strength, shadows, time);
                }
                else if (glow.Light != null)
                {
                    UnityEngine.Object.Destroy(glow.Light.gameObject);
                    glow.Light = null;
                }
            }
            foreach (Component source in gone) Drop(source);
        }

        /// <summary>Finds the stations and fires, and what each should be doing now.</summary>
        private static void Scan()
        {
            foreach (Glow glow in glows.Values) glow.Wanted = 0f;

            foreach (ClientCookingStation client in UnityEngine.Object.FindObjectsOfType<ClientCookingStation>())
            {
                CookingStation station = client.GetComponent<CookingStation>();
                if (station == null || !station.isActiveAndEnabled) continue;
                Kind kind;
                bool lit;
                switch (station.m_stationType)
                {
                    case CookingStationType.FirePit:
                    case CookingStationType.Barbeque:
                        kind = Kind.Pit;
                        lit = true;
                        break;
                    case CookingStationType.Hob:
                    case CookingStationType.Oven:
                    case CookingStationType.DeepFatFryer:
                    case CookingStationType.FloorBurner:
                        kind = Kind.Cooker;
                        lit = Cooking(client) || (station.m_flameEffect != null && station.m_flameEffect.activeInHierarchy);
                        break;
                    default:
                        continue;
                }
                if (lit) Want(client, kind, 1f);
            }

            foreach (ClientFlammable flammable in ClientFlammable.GetAllOnFire())
            {
                if (flammable == null || !flammable.isActiveAndEnabled) continue;
                float strength = 1f;
                if (FireStrength != null)
                {
                    try { strength = Mathf.Clamp01((float)FireStrength.GetValue(flammable)); }
                    catch (Exception) { }
                }
                Want(flammable, Kind.Fire, Mathf.Max(0.35f, strength));
            }
        }

        private static bool Cooking(ClientCookingStation client)
        {
            if (IsCooking == null) return false;
            try { return (bool)IsCooking.GetValue(client); }
            catch (Exception) { return false; }
        }

        private static void Want(Component source, Kind kind, float level)
        {
            Glow glow;
            if (!glows.TryGetValue(source, out glow))
            {
                glow = new Glow { Source = source, Kind = kind, Seed = (seed++ % 97) * 7.31f };
                glows[source] = glow;
            }
            glow.Kind = kind;
            glow.Wanted = level;
        }

        private static Light MakeLight(Component source)
        {
            var holder = new GameObject("GraphicsPlus kitchen light");
            holder.transform.SetParent(source.transform, false);
            Light light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.renderMode = LightRenderMode.ForcePixel;
            light.shadows = LightShadows.None;
            light.intensity = 0f;
            return light;
        }

        /// <summary>Sets one light for this frame: colour, reach, height and a flame's flicker.</summary>
        private static void Shine(Glow glow, float strength, bool shadows, float time)
        {
            Light light = glow.Light;
            float intensity, range, height, flicker;
            Color colour;
            switch (glow.Kind)
            {
                case Kind.Pit:
                    colour = PitColour; intensity = 1.8f; range = 4.5f; height = 0.9f; flicker = 0.14f;
                    break;
                case Kind.Cooker:
                    colour = CookerColour; intensity = 1.2f; range = 3f; height = 1.1f; flicker = 0.08f;
                    break;
                default:
                    colour = FireColour; intensity = 3.8f; range = 6f; height = 1.4f; flicker = 0.18f;
                    break;
            }
            // Two noises at different speeds: a slow sway and a quick crackle.
            float slow = Mathf.PerlinNoise(glow.Seed, time * 1.7f) - 0.5f;
            float quick = Mathf.PerlinNoise(glow.Seed + 31.7f, time * 9f) - 0.5f;
            float wobble = 1f + flicker * (slow * 1.4f + quick);

            light.color = colour;
            light.range = range * (0.85f + 0.15f * glow.Level);
            light.intensity = Mathf.Max(0f, intensity * strength * glow.Level * wobble);
            Vector3 jitter = new Vector3(quick, 0f, slow) * (glow.Kind == Kind.Cooker ? 0.03f : 0.08f);
            Vector3 up = Vector3.up * height;
            light.transform.position = glow.Source.transform.position + up + jitter;
            LightShadows want = shadows && glow.Kind == Kind.Fire ? LightShadows.Soft : LightShadows.None;
            if (light.shadows != want) light.shadows = want;
        }

        private static void Drop(Component source)
        {
            // Works for a destroyed source too: the dictionary goes by the object's identity.
            Glow glow;
            if (!glows.TryGetValue(source, out glow)) return;
            if (glow.Light != null) UnityEngine.Object.Destroy(glow.Light.gameObject);
            glows.Remove(source);
        }

        /// <summary>Removes every light (switched off, or the mod is being unloaded).</summary>
        internal static void ReleaseAll()
        {
            foreach (Glow glow in glows.Values)
                if (glow.Light != null) UnityEngine.Object.Destroy(glow.Light.gameObject);
            glows.Clear();
        }
    }
}
