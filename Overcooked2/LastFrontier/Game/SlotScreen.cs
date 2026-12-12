using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.Game
{
    /// <summary>
    /// Last Frontier's slot picker is the game's own save-slot screen (SelectSaveDialog, the one Story's New Game and Load
    /// Game open), opened after the player picks Continue or New campaign. While it shows our slots it never touches the
    /// game's save system: each slot is filled from FrontierStore (day and chapter in the level-name line, coins where the
    /// stars go, the game's empty and corrupt looks for the rest), and a pick goes to <see cref="Picked"/> instead of the
    /// game's load / new-game routine. Story's own New Game and Load Game see the screen unchanged.
    /// </summary>
    internal static class SlotScreen
    {
        private static SelectSaveDialog s_dialog;   // the screen while it shows our slots
        private static bool s_new, s_starting;
        private static readonly Dictionary<Image, KeyValuePair<Sprite, Color>> s_stars = new Dictionary<Image, KeyValuePair<Sprite, Color>>();

        /// <summary>The screen is showing Last Frontier's slots (false once it closed or its scene went).</summary>
        internal static bool Active { get { return s_dialog != null; } }

        internal static bool NewCampaign { get { return s_new; } }

        /// <summary>Opens the game's save-slot screen on our slots: New campaign (<paramref name="fresh"/>) or Continue.</summary>
        internal static bool Open(FrontendCampaignTabOptions tab, bool fresh)
        {
            if (tab == null) return false;
            var t = Traverse.Create(tab);
            var root = t.Field("m_frontendRootMenu").GetValue<FrontendRootMenu>();
            var dialog = t.Field("m_saveDialog").GetValue<SelectSaveDialog>();
            if (root == null || dialog == null) return false;
            s_dialog = dialog;
            s_new = fresh;
            s_starting = false;
            dialog.Mode = fresh ? SaveDialogMode.NewGame : SaveDialogMode.LoadGame;
            dialog.DLC = -1;
            root.OpenFrontendMenu(dialog);
            if (dialog.gameObject.activeInHierarchy) return true;
            s_dialog = null;
            return false;
        }

        internal static void End() { s_dialog = null; s_starting = false; }

        /// <summary>The screen's slot elements in order (slot 1 first).</summary>
        internal static SaveSlotElement[] Elements(SelectSaveDialog dialog)
        {
            return dialog != null ? Traverse.Create(dialog).Field("m_saveElements").GetValue<SaveSlotElement[]>() : null;
        }

        internal static SelectSaveDialog Dialog { get { return s_dialog; } }

        /// <summary>Which of our slots (1..Slots) an element shows; 0 for none.</summary>
        private static int SlotOf(SaveSlotElement element)
        {
            SaveSlotElement[] all = Elements(s_dialog);
            int i = all != null ? Array.IndexOf(all, element) : -1;
            return i >= 0 && i < FrontierStore.Slots ? i + 1 : 0;
        }

        /// <summary>A slot pressed. Continue: play it (an empty slot starts a new campaign there). New campaign: an empty
        /// slot starts at once; a used one asks first, then its campaign moves to a backup folder.</summary>
        internal static void Picked(int slot)
        {
            if (slot < 1 || slot > FrontierStore.Slots || s_starting || T17DialogBoxManager.HasAnyOpenDialogs()) return;
            if (slot != FrontierStore.Slot) Frontier.DropCarry();   // the world kept in memory belongs to the other slot
            FrontierStore.Slot = slot;
            if (!s_new || !FrontierStore.Exists()) { Go(); return; }
            T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
            if (dialog == null) return;
            dialog.Initialize("Text.OverwriteSlot.Title",
                Lang.T("Start a new campaign in this slot? The old one is kept in a backup folder.",
                    "Bắt đầu chiến dịch mới ở ô này? Chiến dịch cũ sẽ được cất vào thư mục sao lưu."),
                "Text.Button.Confirm", null, "Text.Button.Cancel", T17DialogBox.Symbols.Warning, true, false);
            dialog.OnConfirm = delegate
            {
                Frontier.DropCarry();
                if (FrontierStore.Archive() != null) Go();
            };
            dialog.Show();
        }

        private static void Go()
        {
            s_starting = MainMenuEntry.Start();
        }

        // --- the slots' look ---

        /// <summary>Fills an element from our slot; false when it is not one of ours (the game draws it).</summary>
        internal static bool Draw(SaveSlotElement element)
        {
            if (!Active) { PutStarsBack(element); return false; }
            var t = Traverse.Create(element);
            var valid = t.Field("m_validSaveSlot").GetValue<GameObject>();
            var corrupt = t.Field("m_corruptSaveSlot").GetValue<GameObject>();
            var none = t.Field("m_noSaveSlot").GetValue<GameObject>();
            var marker = t.Field("m_newGamePlusMarker").GetValue<GameObject>();
            if (marker != null) marker.SetActive(false);
            int slot = SlotOf(element);
            World w = slot > 0 && FrontierStore.Exists(slot) ? FrontierStore.Peek(slot) : null;
            bool broken = slot > 0 && w == null && FrontierStore.Exists(slot);
            if (valid != null) valid.SetActive(w != null);
            if (corrupt != null) corrupt.SetActive(broken);
            if (none != null) none.SetActive(w == null && !broken);
            if (w == null) return true;
            var name = t.Field("m_levelName").GetValue<T17Text>();
            if (name != null)
            {
                // Story writes a short level name here ("1-4"); ours is longer, so it shrinks to fit the box.
                if (!s_fit.ContainsKey(name)) s_fit[name] = new Fit { on = name.resizeTextForBestFit, min = name.resizeTextMinSize, max = name.resizeTextMaxSize,
                    h = name.horizontalOverflow, v = name.verticalOverflow };
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = Mathf.Max(8, name.fontSize / 3);
                // The line's box is wider than the dark panel drawn behind it: start smaller than Story's size.
                name.resizeTextMaxSize = Mathf.Max(name.resizeTextMinSize, Mathf.RoundToInt(name.fontSize * 0.72f));
                name.horizontalOverflow = HorizontalWrapMode.Wrap;   // best fit only shrinks text that is kept in its box
                name.verticalOverflow = VerticalWrapMode.Truncate;
                name.SetNonLocalizedText(Lang.F("Day {0} - Chapter {1}", "Ngày {0} - Chương {1}", Sim.Day(w), w.chapter)
                    .ToUpper(CultureInfo.InvariantCulture));
            }
            var coins = t.Field("m_starCount").GetValue<T17Text>();
            if (coins != null)
            {
                coins.m_bNeedsLocalization = false;
                coins.text = w.coins.ToString(CultureInfo.InvariantCulture);
            }
            if (valid != null) CoinsForStars(valid);
            return true;
        }

        private struct Fit { public bool on; public int min, max; public HorizontalWrapMode h; public VerticalWrapMode v; }
        private static readonly Dictionary<Text, Fit> s_fit = new Dictionary<Text, Fit>();
        private static readonly Dictionary<Image, Vector3> s_scale = new Dictionary<Image, Vector3>();

        /// <summary>The star picture beside the count becomes a coin (the count is coins here), drawn at the size the
        /// star looks: the star has room around its points, a coin fills its box.</summary>
        private static void CoinsForStars(GameObject valid)
        {
            Sprite coin = GameArt.Shape("coin");
            if (coin == null) return;
            foreach (Image image in valid.GetComponentsInChildren<Image>(true))
            {
                if (!IsStar(image)) continue;
                if (!s_stars.ContainsKey(image))
                {
                    s_stars[image] = new KeyValuePair<Sprite, Color>(image.sprite, image.color);
                    s_scale[image] = image.rectTransform.localScale;
                }
                image.sprite = coin;
                image.color = Icons.Coin;
                image.preserveAspect = true;
                image.rectTransform.localScale = s_scale[image] * 0.7f;
            }
        }

        private static bool IsStar(Image image)
        {
            if (image == null) return false;
            if (s_stars.ContainsKey(image)) return true;
            return image.sprite != null && image.sprite.name.IndexOf("star", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Story's look back on an element we drew.</summary>
        private static void PutStarsBack(SaveSlotElement element)
        {
            if (element == null || (s_stars.Count == 0 && s_fit.Count == 0)) return;
            foreach (Image image in element.GetComponentsInChildren<Image>(true))
            {
                KeyValuePair<Sprite, Color> was;
                if (image == null || !s_stars.TryGetValue(image, out was)) continue;
                image.sprite = was.Key;
                image.color = was.Value;
                Vector3 scale;
                if (s_scale.TryGetValue(image, out scale)) image.rectTransform.localScale = scale;
                s_stars.Remove(image);
                s_scale.Remove(image);
            }
            foreach (Text text in element.GetComponentsInChildren<Text>(true))
            {
                Fit fit;
                if (text == null || !s_fit.TryGetValue(text, out fit)) continue;
                text.resizeTextForBestFit = fit.on;
                text.resizeTextMinSize = fit.min;
                text.resizeTextMaxSize = fit.max;
                text.horizontalOverflow = fit.h;
                text.verticalOverflow = fit.v;
                s_fit.Remove(text);
            }
        }

        /// <summary>The screen's heading and its line under the slots, in our words.</summary>
        internal static void Words(SelectSaveDialog dialog)
        {
            var t = Traverse.Create(dialog);
            var header = t.Field("m_header").GetValue<T17Text>();
            if (header != null)
                header.SetNonLocalizedText((s_new ? Lang.T("New campaign", "Chiến dịch mới") : Lang.T("Continue", "Chơi tiếp"))
                    .ToUpper(CultureInfo.InvariantCulture));
            var info = t.Field("m_info").GetValue<T17Text>();
            if (info != null)
                info.SetNonLocalizedText(Lang.T("LAST FRONTIER has its own three save slots, apart from Story and custom levels.",
                    "LAST FRONTIER có ba ô lưu riêng, không dính tới Cốt truyện hay màn tự tạo."));
        }
    }

    [HarmonyPatch(typeof(SelectSaveDialog), "Show")]
    internal static class SlotScreenShow
    {
        private static void Postfix(SelectSaveDialog __instance, bool __result)
        {
            try
            {
                if (__result && SlotScreen.Active && __instance == SlotScreen.Dialog) SlotScreen.Words(__instance);
            }
            catch (Exception e)
            {
                Plugin.Fail("SlotScreen.Show", e);
            }
        }
    }

    [HarmonyPatch(typeof(SelectSaveDialog), "Hide")]
    internal static class SlotScreenHide
    {
        private static void Postfix(SelectSaveDialog __instance, bool __result)
        {
            if (__result && __instance == SlotScreen.Dialog) SlotScreen.End();
        }
    }

    /// <summary>Story's own New Game and Load Game always get the game's slots.</summary>
    [HarmonyPatch(typeof(FrontendCampaignTabOptions))]
    internal static class SlotScreenStoryButtons
    {
        [HarmonyPrefix, HarmonyPatch("OnNewGameClicked")]
        private static void NewGame() { SlotScreen.End(); }

        [HarmonyPrefix, HarmonyPatch("OnLoadGameClicked")]
        private static void LoadGame() { SlotScreen.End(); }

        [HarmonyPrefix, HarmonyPatch("OnContinueGameClicked")]
        private static void ContinueGame() { SlotScreen.End(); }
    }

    /// <summary>Our slots are read from FrontierStore: the game's slot loading (which makes a game session per slot) is skipped.</summary>
    [HarmonyPatch(typeof(SaveSlotElement), "LoadSlotData")]
    internal static class SlotScreenLoad
    {
        private static bool Prefix(ref IEnumerator __result)
        {
            if (!SlotScreen.Active) return true;
            __result = Nothing();
            return false;
        }

        private static IEnumerator Nothing() { yield break; }
    }

    [HarmonyPatch(typeof(SaveSlotElement), "UpdateUI")]
    internal static class SlotScreenDraw
    {
        private static bool Prefix(SaveSlotElement __instance)
        {
            try
            {
                return !SlotScreen.Draw(__instance);
            }
            catch (Exception e)
            {
                Plugin.Fail("SlotScreen.Draw", e);
                return !SlotScreen.Active;
            }
        }
    }

    [HarmonyPatch(typeof(SaveSlotElement), "OnSlotClicked")]
    internal static class SlotScreenClick
    {
        private static bool Prefix(SaveSlotElement __instance)
        {
            if (!SlotScreen.Active) return true;
            try
            {
                SaveSlotElement[] all = SlotScreen.Elements(SlotScreen.Dialog);
                SlotScreen.Picked(all != null ? Array.IndexOf(all, __instance) + 1 : 0);
            }
            catch (Exception e)
            {
                Plugin.Fail("SlotScreen.Picked", e);
            }
            return false;
        }
    }
}
