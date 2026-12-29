using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// The UI art and fonts the skill-select screen borrows from the game. Everything here is
    /// looked up among assets the game already has in memory in a kitchen: the dialog art from
    /// the in-game menu scene (Mode Settings / Controls dialogs), button icons from the game's
    /// ControllerIconLookup and each chef's colour (with its chef-hat icon) from ChefColourData.
    /// </summary>
    internal sealed class GameArt
    {
        internal const string DialogSprite = "t_ui_dialog_large_01_d";
        internal const string HeaderSprite = "t_ui_dialog_header_01_d";
        internal const string BoxSprite = "t_ui_controls_inputbox_d";
        internal const string BadgeSprite = "t_ui_button_01_standard_d";
        internal const string LegendSprite = "control_bg";
        internal static readonly string[] CardSprites = { "UI_ControllerSettingsPanel_04", "UI_ControllerSettingsPanel_08" };

        // The coloured chef-select arrows, in the colour each one is drawn in.
        internal static readonly string[] ArrowColours = { "05", "04", "02", "03" };
        internal static readonly Color[] ArrowTints =
        {
            new Color32(24, 139, 231, 255), new Color32(233, 26, 54, 255),
            new Color32(41, 193, 41, 255), new Color32(244, 201, 51, 255),
        };

        private static readonly HashSet<string> Wanted = new HashSet<string>
        {
            DialogSprite, HeaderSprite, BoxSprite, BadgeSprite, LegendSprite,
            CardSprites[0], CardSprites[1],
            "UI_ChefSelectArrowsL_02", "UI_ChefSelectArrowsL_03", "UI_ChefSelectArrowsL_04", "UI_ChefSelectArrowsL_05",
            "UI_ChefSelectArrowsR_02", "UI_ChefSelectArrowsR_03", "UI_ChefSelectArrowsR_04", "UI_ChefSelectArrowsR_05",
            "t_ui_arrow_left_standard_01", "t_ui_arrow_right_standard_01",
        };

        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        internal Font HeaderFont;
        internal Font BodyFont;

        internal bool HasDialogArt
        {
            get { return Get(DialogSprite) != null && Get(HeaderSprite) != null && HeaderFont != null; }
        }

        internal static GameArt Load()
        {
            var art = new GameArt();
            foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sprite == null || sprite.texture == null || !Wanted.Contains(sprite.name)) continue;
                if (!art._sprites.ContainsKey(sprite.name)) art._sprites[sprite.name] = sprite;
            }
            foreach (Font font in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (font == null) continue;
                if (font.name == "Header_Font" && art.HeaderFont == null) art.HeaderFont = font;
                if (font.name == "Body_Font" && art.BodyFont == null) art.BodyFont = font;
            }
            return art;
        }

        internal Sprite Get(string name)
        {
            Sprite sprite;
            return _sprites.TryGetValue(name, out sprite) && sprite != null ? sprite : null;
        }

        internal Font Header
        {
            get { return HeaderFont != null ? HeaderFont : Fallback(); }
        }

        internal Font Body
        {
            get { return BodyFont != null ? BodyFont : Header; }
        }

        private static Font Fallback()
        {
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        /// <summary>
        /// A 9-sliced copy of one of the game's sprites, so a panel can be resized without
        /// stretching its corners (the taped corners of the controls panel, for instance).
        /// Larger <paramref name="pixelsPerUnit"/> draws the corners smaller.
        /// </summary>
        internal Sprite Sliced(string name, Vector4 border, float pixelsPerUnit)
        {
            Sprite source = Get(name);
            if (source == null) return null;
            try
            {
                Sprite sliced = Sprite.Create(source.texture, source.textureRect, new Vector2(0.5f, 0.5f),
                    pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
                sliced.name = name + " (ChefSkills)";
                return sliced;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không cắt được hình " + name + ": " + error.Message);
                return null;
            }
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

        /// <summary>Position of a chef colour in the game's colour list (what other machines are told), or -1.</summary>
        internal static int ColourIndex(ChefColourData colour)
        {
            try
            {
                AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
                if (colour == null || directory == null || directory.Colours == null) return -1;
                return Array.IndexOf(directory.Colours, colour);
            }
            catch (Exception)
            {
                return -1;
            }
        }

        /// <summary>The chef colour at a position in the game's colour list, or null.</summary>
        internal static ChefColourData ColourAt(int index)
        {
            try
            {
                AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
                if (index < 0 || directory == null || directory.Colours == null || index >= directory.Colours.Length)
                    return null;
                return directory.Colours[index];
            }
            catch (Exception)
            {
                return null;
            }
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

        /// <summary>The game's icon for one controller button, drawn for this player's device (null when it has none).</summary>
        internal static Sprite PadIcon(ControlPadInput.Button button, PlayerInputLookup.Player player)
        {
            if (button == ControlPadInput.Button.Invalid) return null;
            try
            {
                ControllerIconLookup lookup = GameUtils.RequestManager<ControllerIconLookup>();
                PlayerManager playerManager = GameUtils.RequestManager<PlayerManager>();
                if (lookup == null || playerManager == null) return null;
                ControllerIconLookup.DeviceContext device = PlayerButtonImage.GetDevice(playerManager, player);
                return lookup.GetIcon(button, ControllerIconLookup.IconContext.Bordered, device);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không lấy được biểu tượng nút: " + error.Message);
                return null;
            }
        }

        /// <summary>
        /// The key a keyboard player presses for this button, in InControl's spelling ("Return",
        /// "LeftControl", "E"...); null for anyone not on the keyboard. The same lookup the game's own
        /// "&lt;key index=N /&gt;" hints use.
        /// </summary>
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

        /// <summary>
        /// The game's own keycap picture for a key (Keyboard_Enter, Keyboard_Esc...), or null for the
        /// many keys it has none for. Most of them sit in a UI bundle every scene loads, unused in a
        /// kitchen, so they are loaded from it when not already in memory.
        /// </summary>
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

        /// <summary>The blank keycap drawn for keys the game has no picture of (9-sliced).</summary>
        internal static Sprite KeyCapSprite
        {
            get { return KeyCap; }
        }

        /// <summary>The font a drawn keycap letters its key in: the game's body font (<paramref name="fallback"/> without it).</summary>
        internal static Font KeyFont(Font fallback)
        {
            Font body = SpecialFx.BodyFont;
            return body != null ? body : fallback;
        }

        /// <summary>A drawn keycap's lettering colour (the dark rim's brown).</summary>
        internal static readonly Color KeyTextColour = new Color32(60, 45, 41, 255);

        /// <summary>
        /// A blank keycap in the game's keyboard-icon colours (dark rim, brown lip, light top),
        /// 9-sliced so it stretches to fit a key name: for keys the game draws no picture of.
        /// </summary>
        private static Sprite KeyCap

        {
            get
            {
                if (s_keyCap != null) return s_keyCap;
                const int size = 48;
                Color rim = new Color32(60, 45, 41, 255), lip = new Color32(146, 121, 112, 255), top = new Color32(190, 172, 164, 255);
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        Color colour = rim;
                        colour.a = Mathf.Clamp01(0.5f - RoundRect(px, py, 0f, 0f, size, size, 12f));
                        float inLip = Mathf.Clamp01(0.5f - RoundRect(px, py, 4f, 4f, size - 4f, size - 4f, 8f));
                        float inTop = Mathf.Clamp01(0.5f - RoundRect(px, py, 6f, 11f, size - 6f, size - 6f, 6f));
                        Color body = Color.Lerp(Color.Lerp(rim, lip, inLip), top, inTop);
                        body.a = colour.a;
                        texture.SetPixel(x, y, body);
                    }
                texture.Apply();
                s_keyCap = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
                return s_keyCap;
            }
        }

        /// <summary>Distance from a point to a rounded rectangle's edge (negative inside).</summary>
        private static float RoundRect(float px, float py, float x0, float y0, float x1, float y1, float radius)

        {
            float cx = Mathf.Clamp(px, x0 + radius, x1 - radius), cy = Mathf.Clamp(py, y0 + radius, y1 - radius);
            return Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - radius;
        }

        /// <summary>
        /// The icon for a game button in a legend row: the pad icon, or on the keyboard the bound
        /// key's keycap (the game's picture of it, else a keycap with its name); <paramref name="fallbackName"/>
        /// only when nothing else is known.
        /// </summary>
        internal static void AddButtonIcon(Transform row, PlayerInputLookup.LogicalButtonID id, PlayerInputLookup.Player player,
            float size, string fallbackName, Font font)

        {
            Sprite icon = ButtonIcon(id, player);
            string key = icon == null ? KeyFor(id, player) : null;
            AddIcon(row, icon != null ? icon : KeySprite(key), size, key != null ? KeyLabel(key) : fallbackName, font);
        }

        /// <summary>An icon in a legend row, or, when there is none, a keycap with <paramref name="label"/> on it.</summary>
        internal static void AddIcon(Transform row, Sprite icon, float size, string label, Font font)

        {
            AddIconRect(row, icon, size, label, font, null);
        }

        /// <summary>
        /// <see cref="AddIcon"/>, sized as it would be in a row so it can also stand on its own, and
        /// with <paramref name="cap"/> in place of the keycap when there is no icon (null: the keycap).
        /// </summary>
        internal static RectTransform AddIconRect(Transform row, Sprite icon, float size, string label, Font font, Sprite cap)

        {
            var go = new GameObject(icon != null ? "Icon" : "Key", typeof(RectTransform));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row, false);
            RectTransform root = (RectTransform)go.transform;
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            LayoutElement layout = go.AddComponent<LayoutElement>();
            layout.preferredHeight = size;
            if (icon != null)
            {
                image.sprite = icon;
                image.preserveAspect = true;
                layout.preferredWidth = size;
                root.sizeDelta = new Vector2(size, size);
                return root;
            }
            bool shoulder = cap != null;
            image.sprite = shoulder ? cap : KeyCap;
            image.type = Image.Type.Sliced;
            var textObject = new GameObject("Label", typeof(RectTransform));
            textObject.layer = go.layer;
            textObject.transform.SetParent(go.transform, false);
            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            // Over the raised top, not the lip under it (a shoulder button's lip is along its top).
            rect.offsetMin = new Vector2(0f, shoulder ? size * 0.04f : size * 0.2f);
            rect.offsetMax = new Vector2(0f, shoulder ? -size * 0.18f : -size * 0.1f);
            Text text = textObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            // The game's own keycap pictures (Esc, Ctrl, Enter) letter their keys in its plain body
            // font, not the chunky header one: drawn caps match them, whatever font the row uses.
            text.font = KeyFont(font);
            text.fontSize = Mathf.RoundToInt(size * (shoulder ? 0.42f : 0.44f));
            text.color = shoulder ? new Color(0.94f, 0.95f, 0.98f, 1f) : (Color)new Color32(60, 45, 41, 255);
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = label;
            layout.preferredWidth = Mathf.Max(size, text.preferredWidth + size * 0.6f);
            root.sizeDelta = new Vector2(layout.preferredWidth, size);
            return root;
        }

        private static Sprite s_shoulderCap;

        /// <summary>
        /// A blank controller shoulder button (LB, RT...) for when the game has no picture of it: a
        /// dark grey pill, flatter along its bottom, with a lit lip along its top edge where a
        /// bumper's curve catches the light. 9-sliced so it stretches to fit the name.
        /// </summary>
        private static Sprite ShoulderCap

        {
            get
            {
                if (s_shoulderCap != null) return s_shoulderCap;
                const int size = 48;
                Color rim = new Color32(22, 24, 30, 255), body = new Color32(58, 62, 74, 255), lip = new Color32(150, 156, 172, 255);
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        // Rounder along the top than the bottom, like a bumper.
                        float radius = py > size / 2f ? 16f : 8f;
                        float alpha = Mathf.Clamp01(0.5f - RoundRect(px, py, 0f, 0f, size, size, radius));
                        float inBody = Mathf.Clamp01(0.5f - RoundRect(px, py, 3f, 3f, size - 3f, size - 3f, radius - 3f));
                        float inLip = Mathf.Clamp01((py - (size - 12f)) / 4f) * inBody;
                        Color colour = Color.Lerp(Color.Lerp(rim, body, inBody), lip, inLip * 0.8f);
                        colour.a = alpha;
                        pixels[y * size + x] = colour;
                    }
                texture.SetPixels(pixels);
                texture.Apply(false, false);
                s_shoulderCap = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
                s_shoulderCap.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return s_shoulderCap;
            }
        }

        /// <summary>
        /// One controller button, by itself: the game's picture of it on this player's device, or a
        /// shoulder-button cap with its name (LB, RT...).
        /// </summary>
        internal static RectTransform AddPadButton(Transform row, ControlPadInput.Button button, PlayerInputLookup.Player player,
            float size, Font font)

        {
            return AddIconRect(row, PadIcon(button, player), size, SpecialInput.ButtonName(button), font, ShoulderCap);
        }

        /// <summary>
        /// The key this player presses to go to the previous (<paramref name="right"/> false) or next
        /// group of a tabbed panel: Q / E (U / O on the right half of a shared keyboard) as keycaps,
        /// or the shoulder buttons LB / RB (a shared controller half: its trigger and shoulder).
        /// A tab with no free key gets a hidden icon.
        /// </summary>
        internal static RectTransform AddTabIcon(Transform row, PlayerInputLookup.Player player, bool right, float size, Font font)

        {
            bool keyboard;
            KeyCode keyLeft, keyRight;
            ControlPadInput.Button buttonLeft, buttonRight;
            SpecialInput.PadNav.Tabs(player, out keyboard, out keyLeft, out keyRight, out buttonLeft, out buttonRight);
            RectTransform icon;
            if (!keyboard)
            {
                ControlPadInput.Button button = right ? buttonRight : buttonLeft;
                icon = AddPadButton(row, button, player, size, font);
                icon.gameObject.SetActive(button != ControlPadInput.Button.Invalid);
                return icon;
            }
            KeyCode key = right ? keyRight : keyLeft;
            icon = AddIconRect(row, KeySprite(key.ToString()), size, KeyLabel(key.ToString()), font, null);
            icon.gameObject.SetActive(key != KeyCode.None);
            return icon;
        }
    }
}
