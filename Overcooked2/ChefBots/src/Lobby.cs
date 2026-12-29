using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online;
using UnityEngine;
using UnityEngine.UI;

namespace ChefBots
{
    /// <summary>
    /// The lobby's player slots. Pressing the empty slot (the "+") shows the game's Invite and Split Pad
    /// buttons; Chef Bots adds an ADD BOT CHEF button under them, a copy of Split Pad. A bot's slot shows the
    /// game's own Remove button. Offline, or for the host of an online game.
    /// </summary>
    internal static class Lobby
    {
        private const string ButtonName = "ChefBots_AddBot";

        private static readonly FieldInfo s_slot = AccessTools.Field(typeof(FrontendPlayerLobby), "m_CurrentExpandedSlot");

        /// <summary>The player in the slot whose menu is open (this list: the host's own, or the copy every
        /// machine keeps), or null for an empty slot.</summary>
        internal static User SlotUser(FrontendPlayerLobby lobby, FastList<User> users)
        {
            FrontendPlayerSlot slot = (FrontendPlayerSlot)s_slot.GetValue(lobby);
            if (slot == null) return null;
            int index = (int)slot.m_EngagementSlot;
            return index < users.Count ? users._items[index] : null;
        }

        /// <summary>The empty slot's menu: our button under the game's.</summary>
        internal static void ShowAdd(FrontendPlayerLobby lobby)
        {
            GameObject button = Button(lobby);
            if (button == null) return;
            button.SetActive(Team.CanAdd());
            T17Text text = button.GetComponentInChildren<T17Text>(true);
            if (text != null) text.SetNonLocalizedText(Lang.T("ADD BOT CHEF", "THÊM ĐẦU BẾP MÁY"));
            RectTransform options = lobby.m_OptionsParent != null ? lobby.m_OptionsParent.transform as RectTransform : null;
            if (options != null) LayoutRebuilder.ForceRebuildLayoutImmediate(options);
        }

        internal static void Hide(FrontendPlayerLobby lobby)
        {
            Transform parent = Model(lobby) != null ? Model(lobby).transform.parent : null;
            Transform mine = parent != null ? parent.Find(ButtonName) : null;
            if (mine != null) mine.gameObject.SetActive(false);
            Scale(Options(lobby), 1f);
        }

        /// <summary>The chalkboard has room for three rows of buttons; with another mod's row as well (Host Utilities'
        /// Create Room) ours is a fourth, so the rows shrink together until they fit, from the top.</summary>
        internal static void Fit(FrontendPlayerLobby lobby)
        {
            RectTransform options = lobby.m_OptionsParent != null ? lobby.m_OptionsParent.transform as RectTransform : null;
            if (options == null) return;
            VerticalLayoutGroup layout = options.GetComponent<VerticalLayoutGroup>();
            float need = 0f;
            int rows = 0;
            foreach (Transform child in options)
            {
                LayoutElement element = child.GetComponent<LayoutElement>();
                if (!child.gameObject.activeSelf || (element != null && element.ignoreLayout) || !(child is RectTransform)) continue;
                need += ((RectTransform)child).rect.height;
                rows++;
            }
            if (layout != null && rows > 1) need += layout.spacing * (rows - 1) + layout.padding.vertical;
            Scale(options, need > options.rect.height ? options.rect.height / need : 1f);
        }

        private static RectTransform Options(FrontendPlayerLobby lobby)
        {
            return lobby.m_OptionsParent != null ? lobby.m_OptionsParent.transform as RectTransform : null;
        }

        /// <summary>Scales a button list, keeping its top edge where it is.</summary>
        internal static void Scale(RectTransform options, float scale)
        {
            if (options == null || Mathf.Approximately(options.localScale.y, scale)) return;
            float above = options.rect.height * (1f - options.pivot.y);   // pivot to top edge, unscaled
            Vector2 position = options.anchoredPosition;
            position.y += (options.localScale.y - scale) * above;
            options.localScale = new Vector3(scale, scale, 1f);
            options.anchoredPosition = position;
        }

        /// <summary>A bot's slot: only Remove.</summary>
        internal static void ShowRemove(FrontendPlayerLobby lobby)
        {
            lobby.m_OptionsParent.SetActive(true);
            if (lobby.m_RemoveButton == null) return;
            lobby.m_RemoveButton.SetActive(true);
            T17EventSystem events = lobby.CachedEventSystem;
            if (events != null) events.SetSelectedGameObject(lobby.m_RemoveButton);
        }

        private static GameObject Model(FrontendPlayerLobby lobby)
        {
            return lobby.m_SplitPadButton != null ? lobby.m_SplitPadButton : lobby.m_InviteButton;
        }

        private static GameObject Button(FrontendPlayerLobby lobby)
        {
            GameObject model = Model(lobby);
            if (model == null) return null;
            Transform parent = model.transform.parent;
            Transform mine = parent.Find(ButtonName);
            if (mine != null) return mine.gameObject;

            GameObject copy = UnityEngine.Object.Instantiate(model, parent, false);
            copy.name = ButtonName;
            copy.transform.SetSiblingIndex(model.transform.GetSiblingIndex() + 1);
            T17Button click = copy.GetComponent<T17Button>();
            if (click == null) click = copy.GetComponentInChildren<T17Button>(true);
            click.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();   // drop the copied Split Pad call
            click.onClick.AddListener(delegate { Clicked(lobby); });
            click.m_bShowTooltip = false;
            return copy;
        }

        private static void Clicked(FrontendPlayerLobby lobby)
        {
            try
            {
                Team.Add();
                lobby.CloseOptionsMenu();
            }
            catch (Exception error) { Plugin.Fail("Lobby.Add", error); }
        }
    }

    [HarmonyPatch(typeof(FrontendPlayerLobby), "ConfigureMenuForHeadChef")]
    internal static class HeadChefMenuPatch
    {
        // A bot has no pad, so the game's own menu for a player on this machine (pad halves) can't be built.
        private static bool Prefix(FrontendPlayerLobby __instance)
        {
            try
            {
                if (!Team.IsBot(Lobby.SlotUser(__instance, ClientUserSystem.m_Users))) return true;
                Lobby.ShowRemove(__instance);
                return false;
            }
            catch (Exception error) { Plugin.Fail("ConfigureMenuForHeadChef", error); return true; }
        }

        private static void Postfix(FrontendPlayerLobby __instance)
        {
            try
            {
                if (Lobby.SlotUser(__instance, ClientUserSystem.m_Users) == null) Lobby.ShowAdd(__instance);
            }
            catch (Exception error) { Plugin.Fail("Lobby.ShowAdd", error); }
        }
    }

    /// <summary>Once the slot's menu is complete, other mods' rows included (Host Utilities adds its own here).</summary>
    [HarmonyPatch(typeof(FrontendPlayerLobby), "OpenOptionsMenuForPlayerslot")]
    internal static class FitMenuPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(FrontendPlayerLobby __instance)
        {
            try { Lobby.Fit(__instance); }
            catch (Exception error) { Plugin.Fail("Lobby.Fit", error); }
        }
    }

    [HarmonyPatch(typeof(FrontendPlayerLobby), "HideAllOptionsButtons")]
    internal static class HideOptionsPatch
    {
        private static void Postfix(FrontendPlayerLobby __instance)
        {
            try { Lobby.Hide(__instance); }
            catch (Exception error) { Plugin.Fail("Lobby.Hide", error); }
        }
    }

    /// <summary>Split Pad splits the first player who isn't split yet: never a bot, which has no pad.</summary>
    [HarmonyPatch(typeof(FrontendPlayerLobby), "GetFirstUnsplitUser")]
    internal static class SplitPadPatch
    {
        private static void Postfix(ref User __result)
        {
            if (!Team.IsBot(__result)) return;
            __result = null;
            FastList<User> users = ServerUserSystem.m_Users;
            for (int i = 0; i < users.Count && __result == null; i++)
                if (users._items[i].Split == User.SplitStatus.NotSplit && !Team.IsBot(users._items[i])) __result = users._items[i];
        }
    }

    [HarmonyPatch(typeof(FrontendPlayerLobby), "OnRemovePlayer")]
    internal static class RemoveBotPatch
    {
        private static bool Prefix(FrontendPlayerLobby __instance)
        {
            try
            {
                User user = Lobby.SlotUser(__instance, ServerUserSystem.m_Users);
                if (!Team.IsBot(user)) return true;
                Team.Remove(user);
                __instance.CloseOptionsMenu();
                return false;
            }
            catch (Exception error) { Plugin.Fail("OnRemovePlayer", error); return true; }
        }
    }

    /// <summary>A bot has no gamer card (a guest's menu shows its name button).</summary>
    [HarmonyPatch(typeof(FrontendPlayerLobby), "OnOpenGamertag")]
    internal static class BotGamertagPatch
    {
        private static bool Prefix(FrontendPlayerLobby __instance)
        {
            return !Team.IsBot(Lobby.SlotUser(__instance, ClientUserSystem.m_Users));
        }
    }
}
