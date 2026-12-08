using System;
using System.Collections.Generic;
using HarmonyLib;
using LastFrontier.Game;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LastFrontier.UI
{
    /// <summary>
    /// The fonts and icons the mod borrows from the game (found by name among loaded assets, with
    /// fallbacks), and the few shapes it draws itself. Subset of SlotPicker/GameArt.cs.
    /// </summary>
    internal static class GameArt
    {
        private static Font s_header, s_body;
        private static float s_fontsAt = -10f;

        /// <summary>The game's Header_Font, else Arial.</summary>
        internal static Font Header
        {
            get
            {
                FindFonts();
                return s_header != null ? s_header : Fallback();
            }
        }

        /// <summary>The game's Body_Font, else <see cref="Header"/>.</summary>
        internal static Font Body
        {
            get
            {
                FindFonts();
                return s_body != null ? s_body : Header;
            }
        }

        private static void FindFonts()
        {
            if (s_header != null && s_body != null) return;
            // Fonts load with the kitchen; look again now and then until both are there.
            if (Time.unscaledTime - s_fontsAt < 2f) return;
            s_fontsAt = Time.unscaledTime;
            foreach (Font font in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (font == null) continue;
                if (font.name == "Header_Font" && s_header == null) s_header = font;
                if (font.name == "Body_Font" && s_body == null) s_body = font;
            }
        }

        private static Font s_arial;

        private static Font Fallback()
        {
            if (s_arial == null) s_arial = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return s_arial;
        }

        /// <summary>The colour the game gave this player's chef (null if it can't be found).</summary>
        internal static ChefColourData ColourOf(PlayerInputLookup.Player player)
        {
            try
            {
                foreach (PlayerIDProvider provider in Object.FindObjectsOfType<PlayerIDProvider>())
                {
                    if (!provider.IsLocallyControlled() || provider.GetID() != player) continue;
                    ChefMeshReplacer replacer = provider.GetComponent<ChefMeshReplacer>();
                    if (replacer == null) replacer = provider.GetComponentInChildren<ChefMeshReplacer>(true);
                    if (replacer == null) continue;
                    GameSession.SelectedChefData data = replacer.GetChefData();
                    if (data != null && data.Colour != null) return data.Colour;
                }
                AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
                if (directory != null && directory.Colours != null && (int)player < directory.Colours.Length)
                    return directory.Colours[(int)player];
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được màu đầu bếp: " + error.Message);
            }
            return null;
        }

        /// <summary>The icon the game shows for this button on this player's device, or null.</summary>
        internal static Sprite ButtonIcon(PlayerInputLookup.LogicalButtonID id, PlayerInputLookup.Player player)
        {
            try
            {
                ControllerIconLookup lookup = GameUtils.RequestManager<ControllerIconLookup>();
                PlayerManager playerManager = GameUtils.RequestManager<PlayerManager>();
                if (lookup == null || playerManager == null) return null;
                ControllerIconLookup.DeviceContext device = PlayerButtonImage.GetDevice(playerManager, player);
                ControlPadInput.Button? found =
                    PlayerButtonImage.GetControlPadButton<ControlPadInput.Button>(id, player, device);
                if (!found.HasValue) return null;
                // Same swap PlayerButtonImage does for players who inverted accept/cancel.
                ControlPadInput.Button button = found.Value;
                if (PlayerManagerShared<PCPlayerManager.PCPlayerProfile>.AcceptAndCancelButtonsInverted)
                {
                    if (button == ControlPadInput.Button.A) button = ControlPadInput.Button.B;
                    else if (button == ControlPadInput.Button.B) button = ControlPadInput.Button.A;
                }
                return lookup.GetIcon(button, ControllerIconLookup.IconContext.Bordered, device);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không lấy được biểu tượng nút: " + error.Message);
                return null;
            }
        }

        /// <summary>The key a keyboard player presses for this button ("Return", "E"...); null for anyone not on the keyboard.</summary>
        internal static string KeyFor(PlayerInputLookup.LogicalButtonID id, PlayerInputLookup.Player player)
        {
            try
            {
                PlayerManager playerManager = GameUtils.RequestManager<PlayerManager>();
                if (playerManager == null || !PlayerButtonImage.IsKeyBoard(playerManager, player)) return null;
                PadSide side = PlayerInputLookup.GetInputConfig().GetInputData(player).Side;
                foreach (ControlPadInput.Button button in PlayerInputLookup.GetRealButtons(id, side))
                {
                    List<InControl.Key> keys = PCPadInputProvider.GetBindings(button, side != PadSide.Both);
                    if (keys != null && keys.Count > 0) return keys[0].ToString();
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được phím của nút: " + error.Message);
            }
            return null;
        }

        private static readonly Dictionary<string, Sprite> s_keySprites = new Dictionary<string, Sprite>();

        /// <summary>The game's own keycap picture for a key, or null for the many keys it has none for.</summary>
        internal static Sprite KeySprite(string key)
        {
            string name = KeySpriteName(key);
            if (name == null) return null;
            Sprite found;
            if (s_keySprites.TryGetValue(name, out found) && found != null) return found;
            found = null;
            try
            {
                foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
                    if (sprite != null && sprite.name == name && sprite.texture != null)
                    {
                        found = sprite;
                        break;
                    }
                string path = "assets/gui/overcooked_legacy/icons/keyboard/" + name.ToLowerInvariant() + ".png";
                if (found == null)
                    foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
                        if (bundle != null && !bundle.isStreamedSceneAssetBundle && bundle.Contains(path))
                        {
                            found = bundle.LoadAsset<Sprite>(path);
                            if (found != null) break;
                        }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không tải được hình phím " + name + ": " + error.Message);
            }
            if (found != null) s_keySprites[name] = found;
            return found;
        }

        private static string KeySpriteName(string key)
        {
            switch (key)
            {
                case null: return null;
                case "Return": case "PadEnter": return "Keyboard_Enter";
                case "Escape": return "Keyboard_Esc";
                case "Space": return "Keyboard_Space";
                case "Control": case "LeftControl": case "RightControl": return "Keyboard_Ctrl";
                case "Shift": case "LeftShift": case "RightShift": return "Keyboard_Shift";
                case "Alt": case "LeftAlt": case "RightAlt": return "Keyboard_Alt";
                case "LeftArrow": return "Keyboard_Left";
                case "RightArrow": return "Keyboard_Right";
                case "UpArrow": return "Keyboard_Up";
                case "DownArrow": return "Keyboard_Down";
                case "Period": return "Keyboard_FullStop";
                case "E": case "I": case "P": case "R": case "T": return "Keyboard_" + key;
                default: return null;
            }
        }

        /// <summary>A key's name as the game's Controls menu writes it ("ENTER", "TAB"; one letter as is).</summary>
        internal static string KeyLabel(string key)
        {
            if (key.Length == 1) return key.ToUpperInvariant();
            try
            {
                string tag = "Text.ControlsMenu." + key.ToUpperInvariant();
                string text = Localization.Get(tag, new LocToken[0]);
                if (!string.IsNullOrEmpty(text) && text != tag) return text;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được tên phím: " + error.Message);
            }
            return key.ToUpperInvariant();
        }

        private static Sprite s_keyCap;

        /// <summary>A blank keycap in the game's keyboard-icon colours, 9-sliced, for keys the game draws no picture of.</summary>
        private static Sprite KeyCap
        {
            get
            {
                if (s_keyCap != null) return s_keyCap;
                const int size = 48;
                Color rim = new Color32(60, 45, 41, 255), lip = new Color32(146, 121, 112, 255), top = new Color32(190, 172, 164, 255);
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float alpha = Mathf.Clamp01(0.5f - RoundRect(px, py, 0f, 0f, size, size, 12f));
                        float inLip = Mathf.Clamp01(0.5f - RoundRect(px, py, 4f, 4f, size - 4f, size - 4f, 8f));
                        float inTop = Mathf.Clamp01(0.5f - RoundRect(px, py, 6f, 11f, size - 6f, size - 6f, 6f));
                        Color body = Color.Lerp(Color.Lerp(rim, lip, inLip), top, inTop);
                        body.a = alpha;
                        texture.SetPixel(x, y, body);
                    }
                texture.Apply();
                s_keyCap = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
                s_keyCap.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return s_keyCap;
            }
        }

        /// <summary>Distance from a point to a rounded rectangle's edge (negative inside).</summary>
        private static float RoundRect(float px, float py, float x0, float y0, float x1, float y1, float radius)
        {
            float cx = Mathf.Clamp(px, x0 + radius, x1 - radius), cy = Mathf.Clamp(py, y0 + radius, y1 - radius);
            return Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - radius;
        }

        /// <summary>The pad icon for a game button, or on the keyboard the bound key's keycap; <paramref name="fallbackName"/> when nothing is known.</summary>
        internal static void AddButtonIcon(Transform row, PlayerInputLookup.LogicalButtonID id, PlayerInputLookup.Player player,
            float size, string fallbackName, Font font)
        {
            Sprite icon = ButtonIcon(id, player);
            string key = icon == null ? KeyFor(id, player) : null;
            AddIcon(row, icon != null ? icon : KeySprite(key), size, key != null ? KeyLabel(key) : fallbackName, font);
        }

        /// <summary>An icon in a layout row, or, when there is none, a keycap with <paramref name="label"/> on it.</summary>
        internal static void AddIcon(Transform row, Sprite icon, float size, string label, Font font)
        {
            var go = new GameObject(icon != null ? "LF_Icon" : "LF_Key", typeof(RectTransform));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row, false);
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            LayoutElement layout = go.AddComponent<LayoutElement>();
            layout.preferredHeight = size;
            if (icon != null)
            {
                image.sprite = icon;
                image.preserveAspect = true;
                layout.preferredWidth = size;
                return;
            }
            image.sprite = KeyCap;
            image.type = Image.Type.Sliced;
            Text text = Ui.AddText(go.transform, font, Mathf.RoundToInt(size * 0.5f), new Color32(60, 45, 41, 255), TextAnchor.MiddleCenter);
            RectTransform rect = text.rectTransform;
            Ui.Stretch(rect);
            // Over the raised top, not the lip under it.
            rect.offsetMin = new Vector2(0f, size * 0.2f);
            rect.offsetMax = new Vector2(0f, -size * 0.1f);
            text.text = label ?? "";
            layout.preferredWidth = Mathf.Max(size, text.preferredWidth + size * 0.6f);
        }

        // --- shapes drawn here (white; tint with Image.color) ------------------------------------

        private static Sprite s_roundBox, s_disc, s_star;

        /// <summary>A white rounded box that stretches (9-sliced, corner radius 14).</summary>
        internal static Sprite RoundBox
        {
            get
            {
                if (s_roundBox == null)
                {
                    const int size = 64;
                    float half = size * 0.5f, radius = 14f, box = half - radius;
                    s_roundBox = Make(size, new Vector4(16f, 16f, 16f, 16f), delegate(float x, float y)
                    {
                        float qx = Mathf.Abs(x - half) - box, qy = Mathf.Abs(y - half) - box;
                        float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                        return 0.5f - (outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius);
                    });
                }
                return s_roundBox;
            }
        }

        /// <summary>A white disc.</summary>
        internal static Sprite Disc
        {
            get
            {
                if (s_disc == null)
                    s_disc = Make(64, Vector4.zero, delegate(float x, float y)
                    {
                        return 0.5f + 31f - new Vector2(x - 32f, y - 32f).magnitude;
                    });
                return s_disc;
            }
        }

        /// <summary>A white five-pointed star.</summary>
        internal static Sprite Star
        {
            get
            {
                if (s_star != null) return s_star;
                var points = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                    float r = i % 2 == 0 ? 31f : 13f;
                    points[i] = new Vector2(32f + Mathf.Cos(angle) * r, 30f + Mathf.Sin(angle) * r);
                }
                s_star = Make(64, Vector4.zero, delegate(float x, float y)
                {
                    var p = new Vector2(x, y);
                    bool inside = false;
                    float nearest = float.MaxValue;
                    for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                    {
                        Vector2 a = points[i], b = points[j];
                        if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        nearest = Mathf.Min(nearest, (a + ab * t - p).magnitude);
                    }
                    return 0.5f + (inside ? nearest : -nearest);
                });
                return s_star;
            }
        }

        /// <summary>A white sprite whose alpha at each pixel centre is <paramref name="alpha"/>(x, y), clamped.</summary>
        private static Sprite Make(int size, Vector4 border, Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f));
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }
    }

    /// <summary>Shared pieces of the mod's screens: canvases, hide rules, the per-frame driver, small builders.</summary>
    internal static class Ui
    {
        // The game's paper-ticket look: cream panels, dark brown ink.
        internal static readonly Color Paper = new Color(0.99f, 0.96f, 0.88f, 0.96f);
        internal static readonly Color Ink = new Color(0.22f, 0.15f, 0.11f, 1f);
        internal static readonly Color Dim = new Color(0.12f, 0.09f, 0.07f, 0.86f);
        internal static readonly Color Cream = new Color(1f, 0.97f, 0.9f, 1f);

        private static GameObject s_driver;

        /// <summary>Makes sure the per-frame driver exists (every public UI entry calls this).</summary>
        internal static void Ensure()
        {
            if (s_driver != null) return;
            s_driver = new GameObject("LF_UI");
            Object.DontDestroyOnLoad(s_driver);
            s_driver.AddComponent<UiDriver>();
        }

        /// <summary>A screen-overlay canvas for the session (lives across scenes; hidden with canvas.enabled).</summary>
        internal static Canvas MakeCanvas(string name, int order)
        {
            var root = new GameObject(name, typeof(RectTransform));
            Object.DontDestroyOnLoad(root);
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) root.layer = uiLayer;
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static float s_orderAt = -10f;
        private static int s_order = 4500;

        /// <summary>Over the game's kitchen icons and HUD (like ChefSkills' words): max(4500, their root orders + 1).</summary>
        internal static int BaseOrder()
        {
            if (Time.unscaledTime - s_orderAt < 1f) return s_order;
            s_orderAt = Time.unscaledTime;
            int order = 4500;
            try
            {
                order = Mathf.Max(order, OverlayOrder("HoverIconCanvas") + 1);
                order = Mathf.Max(order, OverlayOrder("ScalingHUDCanvas") + 1);
            }
            catch (Exception)
            {
            }
            s_order = Mathf.Min(order, 32000);
            return s_order;
        }

        private static int OverlayOrder(string name)
        {
            GameObject named = GameUtils.GetNamedCanvas(name);
            Canvas canvas = named != null ? named.GetComponent<Canvas>() : null;
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            return root != null && root.renderMode == RenderMode.ScreenSpaceOverlay ? root.sortingOrder : 0;
        }

        private static int s_hiddenFrame = -1;
        private static bool s_hidden;

        /// <summary>Everything the mod draws hides: outside Frontier scenes, under game menus, during loads and transitions.</summary>
        internal static bool Hidden()
        {
            if (s_hiddenFrame == Time.frameCount) return s_hidden;
            s_hiddenFrame = Time.frameCount;
            bool hidden = true;
            try
            {
                hidden = !Frontier.Active || LoadingScreenFlow.IsLoading || GameMenuOpen() || KitchenUiHidden();
            }
            catch (Exception)
            {
            }
            s_hidden = hidden;
            return hidden;
        }

        private static readonly System.Reflection.FieldInfo InRoundResults =
            AccessTools.Field(typeof(T17InGameFlow), "m_bInRoundResults");

        /// <summary>A game menu is over the level: pause menu, its options, a dialog, the round results.</summary>
        internal static bool GameMenuOpen()
        {
            try
            {
                if (T17DialogBoxManager.HasAnyOpenDialogs()) return true;
                T17InGameFlow flow = T17InGameFlow.Instance;
                if (flow == null) return false;
                if (flow.m_Rootmenu != null && flow.m_Rootmenu.GetCurrentOpenMenu() != null) return true;
                if (flow.IsPauseMenuOpen()) return true;
                return InRoundResults != null && (bool)InRoundResults.GetValue(flow);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static Canvas s_hoverIcons;
        private static ScreenTransitionManager s_transitions;

        /// <summary>The game hid its kitchen icons (tutorial popup, cutscene, level transition) or a screen wipe runs.</summary>
        internal static bool KitchenUiHidden()
        {
            try
            {
                if (s_hoverIcons == null)
                {
                    GameObject named = GameUtils.GetNamedCanvas("HoverIconCanvas");
                    s_hoverIcons = named != null ? named.GetComponent<Canvas>() : null;
                }
                if (s_hoverIcons != null && !s_hoverIcons.isActiveAndEnabled) return true;
                if (s_transitions == null) s_transitions = GameUtils.RequestManager<ScreenTransitionManager>();
                return s_transitions != null && !s_transitions.IsIdle;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int s_cameraFrame = -1;
        private static Camera s_camera;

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

        internal static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static Image AddImage(Transform parent, string name, Sprite sprite, Color colour)
        {
            Image image = Child(parent, name).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            image.color = colour;
            return image;
        }

        internal static Text AddText(Transform parent, Font font, int size, Color colour, TextAnchor alignment)
        {
            Text text = Child(parent, "LF_Text").gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>A horizontal layout row whose children keep their preferred sizes.</summary>
        internal static RectTransform Row(Transform parent, string name, float spacing)
        {
            RectTransform rect = Child(parent, name);
            HorizontalLayoutGroup row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            return rect;
        }

        internal static void PlaySound(GameOneShotAudioTag tag)
        {
            try
            {
                GameUtils.TriggerAudio(tag, LayerMask.NameToLayer("UI"));
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không phát được âm thanh UI: " + error.Message);
            }
        }
    }

    /// <summary>Runs the UI each frame, after the game moved the camera and chefs.</summary>
    internal sealed class UiDriver : MonoBehaviour
    {
        private void LateUpdate()
        {
            bool hidden = Ui.Hidden();
            try { Hud.Frame(hidden); }
            catch (Exception e) { Plugin.Fail("UI.Hud", e); }
            try { Labels.Frame(hidden); }
            catch (Exception e) { Plugin.Fail("UI.Labels", e); }
            try { Toasts.Frame(hidden); }
            catch (Exception e) { Plugin.Fail("UI.Toasts", e); }
            try { Prompt.Frame(hidden); }
            catch (Exception e) { Plugin.Fail("UI.Prompt", e); }
        }
    }
}
