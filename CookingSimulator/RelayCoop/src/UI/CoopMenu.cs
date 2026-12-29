using System;
using System.Collections.Generic;
using System.Linq;
using CS.GUI;
using CS.GUI.Popups;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using WIUtils;

namespace RelayCoop
{
    // The co-op window, drawn with the game's own assets: its window frame, title decoration, fonts and menu
    // buttons (copies of the menu it was opened from). "Co-op" in the main menu and in the pause menu opens
    // it in place of that menu, as the game opens Settings; Back, Esc or the co-op key closes it.
    public class CoopMenu : Module
    {
        private const string EntryName = "RelayCoopButton";
        private static readonly Color Ink = new Color(0.118f, 0.114f, 0.149f, 1f);   // the game's window background

        private static Button mainEntry, pauseEntry;
        private static GameObject window, template, hiddenMenu;
        private static Transform buttonBox;
        private static TMP_Text info;
        private static readonly List<Button> buttons = new();
        private static string shape;              // which buttons exist; rebuilt when that changes
        private static int closedFrame = -1, clickEntryAt;

        private struct Choice { public string Text; public Action Click; }

        public static bool IsOpen => window != null;

        internal static bool KeyPressed(string keyName)
        {
            var kb = Keyboard.current;
            if (kb == null || !Enum.TryParse(keyName, true, out Key key) || key == Key.None) return false;
            try { return kb[key].wasPressedThisFrame; }
            catch (ArgumentException) { return false; }   // a Key value this keyboard layout has no control for
        }

        // The co-op key: opens the window wherever the game has a menu (in a kitchen over the pause menu).
        public static void Toggle()
        {
            if (LocalCoop.IsGuest) return;   // the other windows on this PC follow Player 1's session
            if (IsOpen) { Close(); return; }
            if (GameManager.DuringGame && GUIKitchen.Me != null)
            {
                var pause = GUIKitchen.Me.pauseMenu;
                if (pause != null && !pause.gameObject.activeInHierarchy)
                {
                    // The game's own pause key checks these too (KitchenInputService); pausing in them breaks the cursor or photo mode.
                    if (Singleton<PhotoModeEffects>.Me?.PhotoModeEnabled == true || Singleton<ContextStrategyController>.Me?.IsUseContextControll == true
                        || CameraLocking.LockedOrLocking) return;
                    pause.OpenWindow();   // refuses during a checkout and the like
                    clickEntryAt = Time.frameCount + 2;   // after it has set itself up
                    return;
                }
            }
            ClickEntry();
        }

        private static void ClickEntry()
        {
            if (GUIPopup.AnyPopupActive || (GUIKitchen.Me != null && GUIKitchen.Me.pauseMenu != null && GUIKitchen.Me.pauseMenu.Blocked)) return;   // a confirm popup is pending
            var entry = pauseEntry != null && pauseEntry.gameObject.activeInHierarchy ? pauseEntry
                      : mainEntry != null && mainEntry.gameObject.activeInHierarchy ? mainEntry : null;
            if (entry != null) entry.onClick.Invoke();
        }

        public override void Update()
        {
            if (KeyPressed(Plugin.PanelKey.Value)) Toggle();
            if (clickEntryAt > 0 && Time.frameCount >= clickEntryAt) { clickEntryAt = 0; ClickEntry(); }
            if (!IsOpen) return;
            if (template == null) { Close(); return; }   // the menu it was opened from is gone
            if (Game.Input.UICancel.GetButtonDown()) { Close(); return; }
            Refresh();
            // A gamepad needs a selection inside the window (opened with the mouse, it is on the menu below).
            var es = EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            if (Game.Input.IsUsingGamepad && es != null && buttons.Count > 0 && (sel == null || !sel.activeInHierarchy || !sel.transform.IsChildOf(window.transform)))
                es.SetSelectedGameObject(buttons[0].gameObject);
        }

        // Adds "Co-op" after `src` in a game menu list (a copy of `src`, so it looks and animates the same).
        private static Button AddEntry(Button src)
        {
            var go = UnityEngine.Object.Instantiate(src.gameObject, src.transform.parent);
            go.name = EntryName;
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var btn = go.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();   // Inspector listeners are persistent; only a new event drops them
            btn.onClick.AddListener(() => Guard.Run("CoopMenu.Open", () => Open(src.gameObject)));
            SetLabel(go, "Co-op");
            Log.Info($"CoopMenu: added Co-op after '{src.name}' in '{src.transform.parent.name}'");
            return btn;
        }

        private static void Open(GameObject buttonTemplate)
        {
            Close();
            template = buttonTemplate;

            window = new GameObject("RelayCoopWindow", typeof(RectTransform));
            var canvas = window.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;   // over the menu it was opened from
            var scaler = window.AddComponent<CanvasScaler>();
            var gameScaler = buttonTemplate.GetComponentInParent<Canvas>()?.rootCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = gameScaler != null ? gameScaler.referenceResolution : new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = gameScaler != null ? gameScaler.matchWidthOrHeight : 0.5f;
            window.AddComponent<GraphicRaycaster>();

            // Dims and blocks the menu below, like the game's popups.
            var dim = NewChild("Dim", window.transform).gameObject.AddComponent<Image>();
            Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.6f);

            var panel = NewChild("Panel", window.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(520f, 0f);
            var fill = panel.gameObject.AddComponent<Image>();
            if (!Look(fill, "CS_UI_Frame_Minor_2_Mask", "CS_UI_Frame_Main_1_Mask", "CS_UI_Frame_Main_2_Mask")) fill.sprite = null;
            fill.color = Ink;
            var frame = NewChild("Frame", panel).gameObject.AddComponent<Image>();
            Stretch(frame.rectTransform);
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            frame.raycastTarget = false;
            if (!Look(frame, "CS_UI_Frame_Minor_2_Normal", "CS_UI_Frame_Main_1_Normal", "CS_UI_Frame_Main_2_Normal")) frame.enabled = false;
            var col = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            col.padding = new RectOffset(40, 40, 30, 36);
            col.spacing = 14f;
            col.childAlignment = TextAnchor.UpperCenter;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = col.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Title between the game's title decorations, as in its windows.
            var titleRow = NewChild("Title", panel);
            var row = titleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 16f; row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
            Decor(titleRow);
            var title = Text(titleRow, "Co-op", 34f, "NotoSerif-Bold SDF");
            title.textWrappingMode = TextWrappingModes.NoWrap;
            Decor(titleRow);

            info = Text(panel, "", 22f, "NotoSerif-Regular SDF", "NotoSans-Regular SDF");
            info.gameObject.AddComponent<LayoutElement>().preferredWidth = 440f;

            var stripe = NewChild("Stripe", panel).gameObject.AddComponent<Image>();
            stripe.raycastTarget = false;
            var stripeSize = stripe.gameObject.AddComponent<LayoutElement>();
            stripeSize.preferredWidth = 400f; stripeSize.preferredHeight = 2f;
            if (!Look(stripe, "CS_UI_Paragraph_Stripe", "CS_UI_Pause_Decor_1")) stripe.color = new Color(1f, 1f, 1f, 0.25f);

            buttonBox = NewChild("Buttons", panel);
            var box = buttonBox.gameObject.AddComponent<VerticalLayoutGroup>();
            box.spacing = 6f; box.childAlignment = TextAnchor.UpperCenter;
            box.childControlWidth = box.childControlHeight = true; box.childForceExpandWidth = box.childForceExpandHeight = false;

            shape = null;
            Refresh();

            // Like the game's own windows (Settings, Load game), it replaces the menu it was opened from.
            var mainMenu = buttonTemplate.GetComponentInParent<GUIMainMenu>();
            if (mainMenu != null && mainEntry != null) mainMenu.LastSelectedButton = mainEntry.gameObject;   // its OnEnable reselects this for a gamepad
            hiddenMenu = ((Component)buttonTemplate.GetComponentInParent<GUIPauseMenu>() ?? mainMenu)?.gameObject;
            if (hiddenMenu != null) hiddenMenu.SetActive(false);
        }

        public static void Close()
        {
            clickEntryAt = 0;
            if (window == null && buttons.Count == 0 && hiddenMenu == null) return;
            if (window != null) UnityEngine.Object.Destroy(window);
            if (hiddenMenu != null) hiddenMenu.SetActive(true);
            hiddenMenu = null;
            window = null; template = null; info = null; buttonBox = null;
            buttons.Clear();
            closedFrame = Time.frameCount;
            var entry = pauseEntry != null && pauseEntry.gameObject.activeInHierarchy ? pauseEntry : mainEntry;
            if (Game.Input.IsUsingGamepad && entry != null && entry.gameObject.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(entry.gameObject);
        }

        private static string Status()
        {
            var lines = new List<string> { string.IsNullOrEmpty(Session.Status) ? "Not in a co-op session" : Session.Status };
            if (Session.Active)
                foreach (var p in Session.Players.Values.Where(p => !p.IsLocal).OrderBy(p => p.Slot))
                    lines.Add($"{p.Name}   <alpha=#99>{(p.PingMs >= 0 ? p.PingMs + " ms" : "...")}{(p.State != PeerState.Ready ? $" ({p.State})" : "")}<alpha=#FF>");
            if (Session.IsHost && Lobby.CurrentLobby != Steamworks.CSteamID.Nil)
                lines.Add("<size=80%><alpha=#99>Friends join from their Steam friends list, or accept your invite.<alpha=#FF></size>");
            if (Session.IsHost && GameManager.DuringGame && !Session.WorldReady && !string.IsNullOrEmpty(Snapshot.RefuseReason))
                lines.Add($"<color=#ffd080>Can't share this kitchen yet: {Snapshot.RefuseReason}</color>");
            if (!string.IsNullOrEmpty(Lobby.LastError)) lines.Add($"<color=#ff9a80>{Lobby.LastError}</color>");
            if (Lobby.Busy) lines.Add(Lobby.BusyText);
            return string.Join("\n", lines);
        }

        private static List<Choice> Choices()
        {
            var m = new List<Choice>();
            void Add(string t, Action a) => m.Add(new Choice { Text = t, Click = a });
            if (!Lobby.Busy)
            {
                bool online = Lobby.CurrentLobby != Steamworks.CSteamID.Nil;
                // Hosting only for this PC's windows has no lobby: hosting online replaces it and the windows rejoin.
                if (!Session.IsClient && !online) Add("Host online (Steam)", Lobby.HostOnline);
                if (Session.IsHost && online) Add("Invite friends", Lobby.InviteFriends);
                if (Session.Active) Add("Leave", () => { LocalLink.UserLeft(); Session.Leave("left"); });
            }
            if (Launcher.GuestCount + 1 < LocalCoop.MaxPlayers && !Session.IsClient)
                Add($"Add a player ({LocalCoop.AddPlayerKey.Value})", () => Launcher.Add());
            if (Launcher.HasGuests)
            {
                Add("Remove a player", Launcher.RemoveLast);
                if (!Session.Active && LocalLink.HostingSuppressed) Add("Host for this PC's players", LocalLink.HostForGuests);
            }
            Add("Back", Close);
            return m;
        }

        private static void Refresh()
        {
            string text = Status();
            if (info.text != text) info.text = text;
            var choices = Choices();
            string s = string.Join("|", choices.Select(c => c.Text));
            if (s != shape) Build(choices, s);
        }

        private static void Build(List<Choice> choices, string s)
        {
            // Keep the selected button by its label: buttons above it come and go.
            var sel = EventSystem.current?.currentSelectedGameObject;
            int old = sel != null ? buttons.FindIndex(b => b != null && b.gameObject == sel) : -1;
            string keep = old >= 0 && shape != null ? shape.Split('|')[old] : null;
            foreach (var b in buttons) if (b != null) UnityEngine.Object.Destroy(b.gameObject);
            buttons.Clear();
            shape = s;

            float height = template.GetComponent<LayoutElement>() is LayoutElement le && le.preferredHeight > 0 ? le.preferredHeight : 54f;
            foreach (var c in choices)
            {
                var go = UnityEngine.Object.Instantiate(template, buttonBox);
                go.name = "RelayCoop " + c.Text;
                // The pause menu shows or hides its buttons by this component; ours stay.
                var pmb = go.GetComponent<GUIPauseMenuButton>();
                if (pmb != null) UnityEngine.Object.DestroyImmediate(pmb);
                go.SetActive(true);
                var size = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
                size.preferredWidth = 340f; size.preferredHeight = height;
                var btn = go.GetComponent<Button>();
                btn.onClick = new Button.ButtonClickedEvent();
                var click = c.Click;
                btn.onClick.AddListener(() => Guard.Run("CoopMenu click", () => click()));
                SetLabel(go, c.Text);
                buttons.Add(btn);
            }
            WIUtils.Extensions.SetVerticalNavigationInOrder(buttons);
            if (Game.Input.IsUsingGamepad && buttons.Count > 0 && EventSystem.current != null)
            {
                var again = buttons.FirstOrDefault(b => b.name == "RelayCoop " + keep);
                EventSystem.current.SetSelectedGameObject((again ?? buttons[0]).gameObject);
            }
        }

        // ---- building blocks from the game's assets ----

        private static RectTransform NewChild(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // Gives `img` the sprite and draw settings of the first of these game sprites that is loaded.
        private static bool Look(Image img, params string[] spriteNames)
        {
            var all = Resources.FindObjectsOfTypeAll<Image>();
            foreach (var n in spriteNames)
            {
                var src = all.FirstOrDefault(i => i.sprite != null && i.sprite.name == n);
                if (src == null) continue;
                img.sprite = src.sprite; img.type = src.type; img.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier;
                return true;
            }
            return false;
        }

        private static void Decor(Transform parent)
        {
            var img = NewChild("Decor", parent).gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            var size = img.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 90f; size.preferredHeight = 3f;
            if (!Look(img, "CS_UI_Frame_Title_Decor")) img.enabled = false;
        }

        private static TMP_Text Text(Transform parent, string text, float size, params string[] fonts)
        {
            var t = NewChild("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            var font = fonts.Select(n => all.FirstOrDefault(f => f.name == n)).FirstOrDefault(f => f != null);
            if (font != null) t.font = font;
            t.text = text; t.fontSize = size; t.color = Color.white;
            t.alignment = TextAlignmentOptions.Center;
            t.richText = true; t.raycastTarget = false;
            return t;
        }

        // Sets a copied menu button's label, which the game would otherwise re-translate from its string id.
        private static void SetLabel(GameObject go, string text)
        {
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t is AutoLocalizedTextMeshProUGUI auto) { auto.LocalizeText = false; auto.text = text; }
                else t.text = text;
            }
            foreach (var t in go.GetComponentsInChildren<Text>(true))
            {
                if (t is AutoLocalizedText auto) { auto.LocalizeText = false; auto.text = text; }
                else t.text = text;
            }
        }

        // Main menu: "Co-op" after the first button that is always shown. Runs before the menu's next-frame
        // callback that builds gamepad navigation, so the copy gets it too.
        [HarmonyPatch(typeof(GUIMainMenu), "OnEnable")]
        private static class MainMenuPatch
        {
            private static readonly AccessTools.FieldRef<GUIMainMenu, GameObject> mainButtons = AccessTools.FieldRefAccess<GUIMainMenu, GameObject>("mainButtons");
            private static readonly string[] hiddenSometimes = { "continueButton", "loadButton", "challengesButton", "cookingChallengeButton", "pretzelChallengeFallbackButton" };

            static void Postfix(GUIMainMenu __instance)
            {
                if (LocalCoop.IsGuest) return;
                try
                {
                    var root = mainButtons(__instance);
                    if (root == null || root.GetComponentsInChildren<Button>(true).Any(b => b.name == EntryName)) return;
                    var skip = hiddenSometimes.Select(f => AccessTools.Field(typeof(GUIMainMenu), f)?.GetValue(__instance) as Button).Where(b => b != null).ToList();
                    var src = root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.gameObject.activeSelf && !skip.Contains(b));
                    if (src == null) { Log.Warn("CoopMenu: no main menu button to copy"); return; }
                    mainEntry = AddEntry(src);
                }
                catch (Exception e) { Guard.Report("CoopMenu.MainMenu", e); }
            }
        }

        // Pause menu: "Co-op" after Settings, added before the menu first collects its buttons so it gets
        // the same show/hide rule as Settings and gamepad navigation.
        [HarmonyPatch(typeof(GUIPauseMenu), nameof(GUIPauseMenu.OpenWindow))]
        private static class PauseOpenPatch
        {
            static void Prefix(GUIPauseMenu __instance)
            {
                if (LocalCoop.IsGuest || pauseEntry != null) return;
                try
                {
                    var all = __instance.GetComponentsInChildren<GUIPauseMenuButton>(true);
                    var src = all.FirstOrDefault(b => b.MenuButtonType == GUIPauseMenuButtonType.Settings) ?? all.FirstOrDefault();
                    if (src == null) { Log.Warn("CoopMenu: no pause menu button to copy"); return; }
                    pauseEntry = AddEntry(src.GetComponent<Button>());
                }
                catch (Exception e) { Guard.Report("CoopMenu.PauseMenu", e); }
            }
        }

        // Esc in the co-op window goes back to the pause menu instead of closing it.
        [HarmonyPatch(typeof(GUIPauseMenu), "Update")]
        private static class PauseUpdatePatch
        {
            static bool Prefix() => !IsOpen && closedFrame != Time.frameCount;
        }

        [HarmonyPatch(typeof(GUIPauseMenu), nameof(GUIPauseMenu.CloseWindow))]
        private static class PauseClosePatch
        {
            static void Prefix() { if (IsOpen) Close(); }
        }
    }
}
