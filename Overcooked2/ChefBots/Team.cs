using System;
using System.Collections.Generic;
using HarmonyLib;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChefBots
{
    /// <summary>
    /// Who the bots are. Every kitchen scene holds four chefs; the game keeps the ones players own and destroys
    /// the rest. With bots on, a player alone keeps only their first chef, and the spare chefs (up to the bot
    /// count) are kept and given player numbers Five to Seven: locally controlled, in no chef-switching set and
    /// with no pad behind them, so only the bot's own controller moves them. Offline only: other machines would
    /// destroy those chefs.
    /// </summary>
    internal static class Team
    {
        internal const PlayerInputLookup.Player FirstBot = PlayerInputLookup.Player.Five;

        /// <summary>This level's bots, in the order they were made.</summary>
        internal static readonly List<Bot> Bots = new List<Bot>();

        private static readonly List<uint> s_pending = new List<uint>();
        private static readonly List<PlayerIDProvider> s_hidden = new List<PlayerIDProvider>();
        private static int s_rules;

        /// <summary>Bots play in this level: the level runs by the rules of that many more players (chopping).</summary>
        internal static bool InPlay { get { return s_rules > 0; } }

        private static Func<bool> s_inSession;

        /// <summary>The bots a game with these users gets: none online, outside co-op, with a player on another
        /// machine or in a Last Frontier scene.</summary>
        internal static int CountFor(FastList<User> users)
        {
            if (users == null || users.Count == 0 || users.Count >= 4 || Plugin.Bots == null) return 0;
            int wanted = Mathf.Clamp(Plugin.Bots.Value, 0, 3);
            if (wanted == 0) return 0;
            for (int i = 0; i < users.Count; i++)
                if (users._items[i] == null || !users._items[i].IsLocal) return 0;
            if (InSession()) return 0;
            GameSession session = GameUtils.GetGameSession();
            if (session == null || session.TypeSettings == null || session.TypeSettings.Type != GameSession.GameType.Cooperative) return 0;
            return Mathf.Min(wanted, 4 - users.Count);
        }

        internal static bool InSession()
        {
            if (s_inSession == null)
            {
                var method = AccessTools.Method("ConnectionStatus:IsInSession");
                s_inSession = method != null ? (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), method) : () => false;
            }
            try { return s_inSession(); }
            catch (Exception) { return false; }
        }

        /// <summary>A kitchen the bots can work: a real kitchen level (orders, a pass), not a story or Frontier scene.</summary>
        internal static bool KitchenScene(Component anyInScene)
        {
            string scene = anyInScene != null ? anyInScene.gameObject.scene.name : SceneManager.GetActiveScene().name;
            if (scene != null && scene.StartsWith("s_lf_", StringComparison.Ordinal)) return false;   // Last Frontier
            LevelConfigBase config = GameUtils.GetLevelConfig();
            return config is KitchenLevelConfigBase;
        }

        internal static bool IsBot(GameObject chef)
        {
            return Of(chef) != null;
        }

        internal static Bot Of(GameObject chef)
        {
            if (chef == null) return null;
            for (int i = 0; i < Bots.Count; i++)
                if (Bots[i].Chef != null && Bots[i].Chef.gameObject == chef) return Bots[i];
            return null;
        }

        internal static void Clear()
        {
            Bots.Clear();
            s_pending.Clear();
            s_hidden.Clear();
            s_rules = 0;
            Brain.Reset();
        }

        // --- level load ------------------------------------------------------------------------------------

        /// <summary>Server side: which unowned chefs become bots (sorted by their scene number).</summary>
        internal static void PickChefs(CampaignKitchenLoaderManager loader, FastList<User> users)
        {
            Clear();
            int count = CountFor(users);
            if (count == 0 || !KitchenScene(loader)) return;
            if (users.Count == 1) users._items[0].Entity2ID = 0u;   // the player keeps one chef; the second is a bot's
            var all = new List<PlayerIDProvider>();
            for (int i = 0; i < PlayerIDProvider.s_AllProviders.Count; i++)
            {
                PlayerIDProvider p = PlayerIDProvider.s_AllProviders._items[i];
                if (p != null && p.GetComponent<PlayerControls>() != null) all.Add(p);
            }
            all.Sort(delegate (PlayerIDProvider a, PlayerIDProvider b) { return ((int)a.GetID()).CompareTo((int)b.GetID()); });
            foreach (PlayerIDProvider p in all)
            {
                if (s_pending.Count >= count) break;
                EntitySerialisationEntry e = EntitySerialisationRegistry.GetEntry(p.gameObject);
                if (e == null || Owned(users, e.m_Header.m_uEntityID)) continue;
                s_pending.Add(e.m_Header.m_uEntityID);
            }
            s_rules = s_pending.Count;
            Plugin.Log.LogInfo("Màn này có " + s_pending.Count + " đầu bếp máy.");
        }

        private static bool Owned(FastList<User> users, uint id)
        {
            for (int i = 0; i < users.Count; i++)
                if (users._items[i].EntityID == id || users._items[i].Entity2ID == id) return true;
            return false;
        }

        /// <summary>Client side, before the game destroys unowned chefs: the bots' chefs get their numbers and step out
        /// of the list the game destroys from (and sets players' controls up from).</summary>
        internal static void HideChefs()
        {
            s_hidden.Clear();
            for (int i = 0; i < s_pending.Count; i++)
            {
                EntitySerialisationEntry e = EntitySerialisationRegistry.GetEntry(s_pending[i]);
                if (e == null || e.m_GameObject == null) continue;
                PlayerIDProvider p = e.m_GameObject.GetComponent<PlayerIDProvider>();
                if (p == null) continue;
                p.OverridePlayerId((PlayerInputLookup.Player)((int)FirstBot + s_hidden.Count));
                PlayerIDProvider.s_AllProviders.Remove(p);
                s_hidden.Add(p);
            }
            s_pending.Clear();
        }

        /// <summary>After the game's chef setup: the bots' chefs come back, dressed, with the bot controller plugged in.</summary>
        internal static void ShowChefs(bool failed)
        {
            for (int i = 0; i < s_hidden.Count; i++)
            {
                PlayerIDProvider p = s_hidden[i];
                if (p == null) continue;
                if (!PlayerIDProvider.s_AllProviders.Contains(p)) PlayerIDProvider.s_AllProviders.Add(p);
                if (failed) continue;
                PlayerControls chef = p.GetComponent<PlayerControls>();
                if (chef == null) continue;
                try { Dress(p, ClientUserSystem.m_Users.Count + i); }   // a seat no player has: its colour is free
                catch (Exception error) { Plugin.Log.LogWarning("Không đổi được trang phục đầu bếp máy: " + error.Message); }
                var bot = new Bot(chef, Bots.Count);
                bot.Pad.Install();
                Bots.Add(bot);
            }
            s_hidden.Clear();
            if (Bots.Count > 0) Brain.LevelLoaded();
        }

        /// <summary>The look of player <paramref name="seat"/> + 1's default chef, in a chef other than the player's own.</summary>
        private static void Dress(PlayerIDProvider p, int seat)
        {
            ChefMeshReplacer mesh = p.GetComponent<ChefMeshReplacer>();
            KitchenBootstrapManager boot = GameUtils.RequireManager<KitchenBootstrapManager>();
            GameSession.SelectedChefData look = boot != null ? boot.GetDefaultChef(seat) : null;
            if (mesh == null || look == null) return;
            ChefAvatarData avatar = look.Character;
            var taken = new HashSet<ChefAvatarData>();
            FastList<User> users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++)
                if (users._items[i].SelectedChefData != null) taken.Add(users._items[i].SelectedChefData.Character);
            foreach (Bot other in Bots)
            {
                ChefMeshReplacer m = other.Chef.GetComponent<ChefMeshReplacer>();
                if (m != null && m.GetChefData() != null) taken.Add(m.GetChefData().Character);
            }
            if (avatar == null || taken.Contains(avatar))
            {
                AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
                if (directory != null)
                    foreach (ChefAvatarData a in directory.Avatars)
                        if (a != null && a.ActuallyAllowed && !taken.Contains(a)) { avatar = a; break; }
            }
            mesh.SetChefData(new GameSession.SelectedChefData(avatar, look.Colour), true);
        }
    }

    [HarmonyPatch(typeof(CampaignKitchenLoaderManager), "AssignChefEntities")]
    internal static class AssignChefsPatch
    {
        // After Last Frontier's own postfix (it also takes the solo player's second chef away, in its scenes).
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(CampaignKitchenLoaderManager __instance, FastList<User> users)
        {
            try { Team.PickChefs(__instance, users); }
            catch (Exception error) { Plugin.Fail("AssignChefEntities", error); Team.Clear(); }
        }
    }

    [HarmonyPatch(typeof(ClientKitchenLoader), "AssignChefOwnershipFromNetwork")]
    internal static class ChefOwnershipPatch
    {
        // First among the prefixes: Slot Picker's own prefix then records only the players' chefs, so it never
        // offers a bot's spot as a free one.
        [HarmonyPriority(Priority.First)]
        private static void Prefix()
        {
            try { Team.HideChefs(); }
            catch (Exception error) { Plugin.Fail("HideChefs", error); }
        }

        private static Exception Finalizer(Exception __exception)
        {
            try { Team.ShowChefs(__exception != null); }
            catch (Exception error) { Plugin.Fail("ShowChefs", error); }
            return __exception;
        }
    }

    /// <summary>With bots, a level plays as it does for that many players: the game picks the level's
    /// variant (order speed, star scores) by the number of players.</summary>
    [HarmonyPatch(typeof(SceneDirectoryData.SceneDirectoryEntry), "GetSceneVarient")]
    internal static class TeamVariantPatch
    {
        private static void Postfix(SceneDirectoryData.SceneDirectoryEntry __instance, int _playerCount, ref SceneDirectoryData.PerPlayerCountDirectoryEntry __result)
        {
            try
            {
                FastList<User> users = ClientUserSystem.m_Users;
                if (__result == null || users == null || _playerCount != users.Count) return;
                int bots = Team.CountFor(users);
                if (bots == 0 || !Kitchen(__result)) return;
                SceneDirectoryData.PerPlayerCountDirectoryEntry[] all = __instance.SceneVarients;
                for (int i = 0; all != null && i < all.Length; i++)
                    if (all[i] != null && all[i].PlayerCount == _playerCount + bots && Kitchen(all[i]) && all[i].SceneName == __result.SceneName)
                    {
                        __result = all[i];
                        return;
                    }
            }
            catch (Exception error) { Plugin.Fail("GetSceneVarient", error); }
        }

        private static bool Kitchen(SceneDirectoryData.PerPlayerCountDirectoryEntry v)
        {
            return v.LevelConfig is KitchenLevelConfigBase && (v.SceneName == null || !v.SceneName.StartsWith("s_lf_", StringComparison.Ordinal));
        }
    }

    /// <summary>A player alone chops each slice five times (the game's make-up for switching chefs while one keeps
    /// chopping); with bots the team chops as a team does. Both places the game asks.</summary>
    [HarmonyPatch(typeof(WorkableItem), "GetChopTimeMultiplier")]
    internal static class TeamChopPatch
    {
        private static void Postfix(ref int __result)
        {
            if (__result > 1 && Team.InPlay) __result = 1;
        }
    }

    [HarmonyPatch(typeof(GameUtils), "GetWorkableChopsPerSlice")]
    internal static class TeamChopsPerSlicePatch
    {
        private static void Postfix(ref int __result)
        {
            if (__result > 1 && Team.InPlay) __result = 1;
        }
    }
}
