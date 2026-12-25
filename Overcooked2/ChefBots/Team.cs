using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChefBots
{
    /// <summary>
    /// Who the bots are. A bot is a player in the game's own list of players (<see cref="ServerUserSystem"/>),
    /// added from the lobby (<see cref="Lobby"/>) on the host's machine: the game gives it a lobby slot, a chef
    /// look, a chef in every kitchen, the level variant and chopping rules for the whole team, and shows it to
    /// online guests as one of the host's players. What marks it as a bot is that no pad is engaged for it
    /// (its <see cref="EngagementSlot"/> is past Count, another one for each bot), which every machine sees, since the
    /// slot is part of what the game sends about a player. In a kitchen, the host's bot chefs get player numbers Five to Seven: in no
    /// chef-switching set and with no pad behind them, so only the bot's own controller moves them.
    /// </summary>
    internal static class Team
    {
        internal const PlayerInputLookup.Player FirstBot = PlayerInputLookup.Player.Five;

        /// <summary>This level's bots, in the order they were made.</summary>
        internal static readonly List<Bot> Bots = new List<Bot>();

        /// <summary>How many bots the level was loaded for, on any machine (Stars.cs: later ones come and go on SlotPicker's screen).</summary>
        internal static int LoadedBots { get; private set; }

        /// <summary>A bot player, on any machine: no pad is engaged for it.</summary>
        internal static bool IsBot(User user)
        {
            return user != null && user.Engagement >= EngagementSlot.Count;
        }

        /// <summary>A slot of its own for each bot. Players are looked up by machine and slot, on every machine, and Count there
        /// means "any slot": a bot with it was taken for the host, custom chef and hat included. The game sends 3 bits, so up
        /// to 7: enough, as one of the four players is always a person.</summary>
        private static EngagementSlot FreeSlot(FastList<User> users)
        {
            EngagementSlot slot = EngagementSlot.Count + 1;
            while (UserSystemUtils.FindUser(users, null, User.MachineID.Count, slot) != null) slot++;
            return slot;
        }

        /// <summary>The bot players in this list (in lobby order).</summary>
        internal static int CountIn(FastList<User> users)
        {
            int n = 0;
            for (int i = 0; users != null && i < users.Count; i++)
                if (IsBot(users._items[i])) n++;
            return n;
        }

        /// <summary>Bots can be added here: offline, or hosting, with a free place.</summary>
        internal static bool CanAdd()
        {
            return ServerUserSystem.m_Users.Count < 4 && Hosting();
        }

        internal static bool Online() { return Status("IsInSession"); }

        /// <summary>This machine runs the kitchen, and so the bots: offline, or as the host.</summary>
        internal static bool Hosting() { return !Online() || Status("IsHost"); }

        // ConnectionStatus is internal to the game's assembly.
        private static readonly Dictionary<string, Func<bool>> s_status = new Dictionary<string, Func<bool>>();

        private static bool Status(string name)
        {
            Func<bool> f;
            if (!s_status.TryGetValue(name, out f))
            {
                MethodInfo method = AccessTools.Method("ConnectionStatus:" + name);
                f = method != null ? (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), method) : () => false;
                s_status[name] = f;
            }
            return f();
        }

        /// <summary>Adds a bot player on this machine, with a chef look nobody else wears.</summary>
        internal static User Add(uint chef = 0u)
        {
            if (!CanAdd()) return null;
            int number = CountIn(ServerUserSystem.m_Users) + 1;
            // Added as a remote player would be (a local one with no pad would be taken for the second half
            // of the first player's split pad), then marked local: it stays when the game goes offline.
            User user = ServerUserSystem.AddUser(false, ServerUserSystem.s_LocalMachineId, null, chef, 0u, FreeSlot(ServerUserSystem.m_Users),
                PadSide.Both, TeamID.None, User.PartyPersistance.Remain, null, FreeAvatar(), Lang.F("Bot chef {0}", "Đầu bếp máy {0}", number),
                User.SplitStatus.NotSplit);
            if (user != null)
            {
                user.IsLocal = true;
                // DIYChef told the guests this player's hat inside AddUser, before it was local, and so an empty one: again.
                MethodInfo hats = AccessTools.Method("OC2DIYChef.PlayerHatNetwork:Broadcast");
                try { if (hats != null) hats.Invoke(null, null); }
                catch (Exception error) { Plugin.Fail("PlayerHatNetwork.Broadcast", error); }
            }
            Plugin.Log.LogInfo(user != null ? "Đã thêm đầu bếp máy " + number + "." : "Không còn chỗ cho đầu bếp máy.");
            return user;
        }

        internal static void Remove(User user)
        {
            if (!IsBot(user)) return;
            Drop(user);
            Plugin.Log.LogInfo("Đã bỏ một đầu bếp máy.");
        }

        /// <summary>Takes every bot out: this machine is about to join someone else's game.</summary>
        internal static void RemoveAll()
        {
            for (int i = ServerUserSystem.m_Users.Count - 1; i >= 0; i--)
                if (IsBot(ServerUserSystem.m_Users._items[i])) Drop(ServerUserSystem.m_Users._items[i]);
        }

        private static void Drop(User user)
        {
            // The game deletes a removed player's chef by its ID; out of its kitchen that ID may be something else now.
            user.EntityID = 0u;
            user.Entity2ID = 0u;
            // The game's drop-in monitor looks up a local player's pad as one leaves; a bot has none, and the throw
            // there would skip telling everyone (the lobby, guests) that the list changed.
            user.IsLocal = false;
            ServerUserSystem.RemoveUser(user);
        }

        // --- bots for one level (SlotPicker's spot screen, which finds these by name) ----------------------

        private static readonly List<User> s_levelBots = new List<User>();
        private static string s_levelScene;

        /// <summary>How many bots the host (or an offline game) could add to this kitchen for this level only; 0: none.</summary>
        internal static int LevelSeats()
        {
            return CanAdd() && KitchenScene(null) ? 4 - ServerUserSystem.m_Users.Count : 0;
        }

        /// <summary>A bot for this level only, playing <paramref name="chef"/>: a chef of the loaded kitchen nobody plays,
        /// which SlotPicker kept on every machine (the game would have destroyed it). No reload: the level keeps the
        /// variant it was loaded in (unless that can't be played, see <see cref="LoadForAll"/>). The bot stays when the level restarts (which then loads for
        /// the whole team) and leaves with the level. Null: not added.</summary>
        internal static User AddLevelBot(uint chef)
        {
            EntitySerialisationEntry e = LevelSeats() > 0 ? EntitySerialisationRegistry.GetEntry(chef) : null;
            PlayerControls controls = e != null && e.m_GameObject != null ? e.m_GameObject.GetComponent<PlayerControls>() : null;
            if (controls == null) return null;
            User user = Add(chef);
            if (user == null) return null;
            // Its state so far is this machine's (the game moves it on with this machine's players from here).
            User host = UserSystemUtils.FindUser(ServerUserSystem.m_Users, null, ServerUserSystem.s_LocalMachineId);
            if (host != null) user.GameState = host.GameState;
            s_levelBots.Add(user);
            s_levelScene = SceneManager.GetActiveScene().name;
            // As a bot chef is set up while a level loads (BotChefNumberPatch, the game's input setup, TakeChefs),
            // on a number no bot has (one taken out again leaves a gap).
            int index = FreeIndex();
            controls.PlayerIDProvider.OverridePlayerId((PlayerInputLookup.Player)((int)FirstBot + index));
            ClientInputTransmitter input = controls.GetComponent<ClientInputTransmitter>();
            if (input != null) input.Setup();
            var bot = new Bot(controls, index);
            bot.Pad.Install();
            Bots.Add(bot);
            Brain.LevelLoaded();
            Plugin.Log.LogInfo("Đầu bếp máy chỉ cho màn này, ở đầu bếp " + chef + "; màn này có " + Bots.Count + " đầu bếp máy.");
            return user;
        }

        /// <summary>This chef is a bot's from <see cref="AddLevelBot"/>, kept through a restart too (SlotPicker asks).</summary>
        internal static bool IsLevelBot(uint chef)
        {
            return s_levelBots.Exists(delegate(User u) { return u.EntityID == chef; });
        }

        /// <summary>A bot from <see cref="AddLevelBot"/> taken out again (SlotPicker's spot screen, before the level runs):
        /// the player leaves, and its chef is nobody's again (SlotPicker hides it once the player is gone). False: none such.</summary>
        internal static bool RemoveLevelBot(uint chef)
        {
            User user = s_levelBots.Find(delegate(User u) { return u.EntityID == chef; });
            if (user == null) return false;
            s_levelBots.Remove(user);
            EntitySerialisationEntry e = EntitySerialisationRegistry.GetEntry(chef);
            Bot bot = e != null ? Of(e.m_GameObject) : null;
            if (bot != null)
            {
                bot.Stop();
                Bots.Remove(bot);
                Brain.LevelLoaded();
            }
            Drop(user);
            Plugin.Log.LogInfo("Bỏ đầu bếp máy ở đầu bếp " + chef + "; màn này còn " + Bots.Count + " đầu bếp máy.");
            return true;
        }

        /// <summary>A new scene: the bots added for one level leave unless it is that level itself.</summary>
        internal static void SceneChanged(string scene)
        {
            if (scene != "Loading") LeavingFor(scene);   // the loading screen also comes before a restart
        }

        /// <summary>The bots added for one level leave, unless the next scene is that level again.</summary>
        internal static void LeavingFor(string scene)
        {
            if (s_levelBots.Count == 0 || scene == s_levelScene) return;
            foreach (User user in s_levelBots)   // no-op for one already gone
            {
                // This machine's copy of the list follows only with the next batch of messages.
                int index = ServerUserSystem.m_Users.FindIndex(delegate(User u) { return u == user; });
                FastList<User> copy = ClientUserSystem.m_Users;
                if (index >= 0 && index < copy.Count && IsBot(copy._items[index])) copy.RemoveAt(index);
                Drop(user);
            }
            Plugin.Log.LogInfo("Hết màn: bỏ " + s_levelBots.Count + " đầu bếp máy chỉ dành cho màn đó.");
            s_levelBots.Clear();
        }

        /// <summary>Community levels made for a set number of players give every other number a round of 0 or 1 second. One
        /// loaded that way, before its bots were added on the spot screen, is loaded again for the whole team instead of
        /// starting, as the pause menu's Restart does it.</summary>
        internal static IEnumerator LoadForAll(IEnumerator intro)
        {
            bool reload = false;
            try { reload = OnlyForAll(); }
            catch (Exception error) { Plugin.Fail("LoadForAll", error); }
            if (reload)
            {
                // The game picks the variant by this machine's copy of the list, which follows a moment later.
                while (ClientUserSystem.m_Users.Count != ServerUserSystem.m_Users.Count) yield return null;
                Plugin.Log.LogInfo("Màn này chỉ chơi được với đủ người: tải lại cho " + ServerUserSystem.m_Users.Count + " người chơi, tính cả đầu bếp máy.");
                GameUtils.RequireManager<MultiplayerController>().StopSynchronisation();
                LevelBotsLeavePatch.LoadLevel.Invoke(null, new object[] { SceneManager.GetActiveScene().name, GameState.LoadKitchen, true, GameState.RunKitchen });
                while (true) yield return null;   // until the new load takes this scene away
            }
            while (intro.MoveNext()) yield return intro.Current;
        }

        /// <summary>The level can't be played as loaded, but can with the bots added since.</summary>
        private static bool OnlyForAll()
        {
            if (s_levelBots.Count == 0 || !Hosting()) return false;
            GameSession session = GameUtils.GetGameSession();
            return !Playable(session.LevelSettings.SceneDirectoryVarientEntry)
                && Playable(session.Progress.GetSceneDirectory().Scenes[GameUtils.GetLevelID()].GetSceneVarient(ServerUserSystem.m_Users.Count));
        }

        private static bool Playable(SceneDirectoryData.PerPlayerCountDirectoryEntry variant)
        {
            KitchenLevelConfigBase config = variant != null ? variant.LevelConfig as KitchenLevelConfigBase : null;
            return config != null && config.GetTimeLimit() >= 10f;
        }

        /// <summary>An unlocked chef no other player has picked (the game's index for it), else any.</summary>
        private static uint FreeAvatar()
        {
            AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
            MetaGameProgress progress = GameUtils.GetMetaGameProgress();
            if (directory == null || progress == null) return User.kInvalidChefAvatar;
            var taken = new HashSet<uint>();
            for (int i = 0; i < ServerUserSystem.m_Users.Count; i++) taken.Add(ServerUserSystem.m_Users._items[i].SelectedChefAvatar);
            var free = new List<uint>();
            foreach (ChefAvatarData a in progress.GetUnlockedAvatars())
            {
                int index = Array.IndexOf(directory.Avatars, a);
                if (index >= 0 && !taken.Contains((uint)index)) free.Add((uint)index);
            }
            return free.Count > 0 ? free[UnityEngine.Random.Range(0, free.Count)] : User.kInvalidChefAvatar;
        }

        // --- in a kitchen ----------------------------------------------------------------------------------

        /// <summary>A kitchen the bots can work: a co-op kitchen level (orders, a pass), not Versus, a story or a
        /// Last Frontier scene. Elsewhere a bot's chef stands still.</summary>
        internal static bool KitchenScene(Component anyInScene)
        {
            string scene = anyInScene != null ? anyInScene.gameObject.scene.name : SceneManager.GetActiveScene().name;
            if (scene != null && scene.StartsWith("s_lf_", StringComparison.Ordinal)) return false;   // Last Frontier
            GameSession session = GameUtils.GetGameSession();
            if (session == null || session.TypeSettings == null || session.TypeSettings.Type != GameSession.GameType.Cooperative) return false;
            return GameUtils.GetLevelConfig() is KitchenLevelConfigBase;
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

        /// <summary>A number no bot in this level has.</summary>
        internal static int FreeIndex()
        {
            int index = 0;
            while (Bots.Exists(delegate(Bot b) { return b.Index == index; })) index++;
            return index;
        }

        internal static void Clear()
        {
            Bots.Clear();
            Brain.Reset();
        }

        /// <summary>This machine's bot player that owns this chef, and its place among the bots; null if none.</summary>
        internal static User OwnerOf(uint entity, out int index)
        {
            index = 0;
            FastList<User> users = ClientUserSystem.m_Users;
            for (int i = 0; entity != 0 && i < users.Count; i++)
            {
                User user = users._items[i];
                if (!user.IsLocal || !IsBot(user)) continue;
                if (user.EntityID == entity || user.Entity2ID == entity) return user;
                index++;
            }
            return null;
        }

        /// <summary>After the game's chef setup: each of this machine's bot players' chef gets the bot controller.</summary>
        internal static void TakeChefs()
        {
            Clear();
            FastList<User> users = ClientUserSystem.m_Users;
            LoadedBots = CountIn(users);
            for (int i = 0; i < users.Count; i++)
            {
                User user = users._items[i];
                if (!user.IsLocal || !IsBot(user)) continue;
                EntitySerialisationEntry e = EntitySerialisationRegistry.GetEntry(user.EntityID);
                PlayerControls chef = e != null && e.m_GameObject != null ? e.m_GameObject.GetComponent<PlayerControls>() : null;
                if (chef == null || !KitchenScene(chef)) continue;
                var bot = new Bot(chef, Bots.Count);
                bot.Pad.Install();
                Bots.Add(bot);
            }
            if (Bots.Count > 0)
            {
                Plugin.Log.LogInfo("Màn này có " + Bots.Count + " đầu bếp máy.");
                Brain.LevelLoaded();
            }
        }
    }

    /// <summary>A bot's chef is numbered Five to Seven instead of the next local player number, before the game
    /// sorts chefs into chef-switching sets (and other mods count local players' chefs).</summary>
    [HarmonyPatch(typeof(ClientKitchenLoader), "SetupMyChef")]
    internal static class BotChefNumberPatch
    {
        private static void Postfix(uint entityID)
        {
            try
            {
                int index;
                if (Team.OwnerOf(entityID, out index) == null) return;
                EntitySerialisationEntry e = EntitySerialisationRegistry.GetEntry(entityID);
                PlayerIDProvider p = e != null && e.m_GameObject != null ? e.m_GameObject.GetComponent<PlayerIDProvider>() : null;
                if (p != null) p.OverridePlayerId((PlayerInputLookup.Player)((int)Team.FirstBot + index));
            }
            catch (Exception error) { Plugin.Fail("SetupMyChef", error); }
        }
    }

    /// <summary>A player alone gets one chef, not the game's two (setting OneChefAlone): the second is nobody's, so the
    /// game destroys it as the level loads (or SlotPicker keeps it for a bot added on its spot screen).</summary>
    [HarmonyPatch(typeof(CampaignKitchenLoaderManager), "AssignChefEntities")]
    internal static class OneChefAlonePatch
    {
        private static void Postfix(FastList<User> users)
        {
            if (Plugin.OneChefAlone.Value && users.Count == 1) users._items[0].Entity2ID = 0u;
        }
    }

    /// <summary>With one chef, a player alone chops as fast as a team. The game has a lone player chop each slice five
    /// times, to make up for the second chef. (It asks in two places; both give 1 for two players or more.)</summary>
    [HarmonyPatch]
    internal static class OneChefChopsPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(WorkableItem), "GetChopTimeMultiplier");
            yield return AccessTools.Method(typeof(GameUtils), "GetWorkableChopsPerSlice");
        }

        private static void Postfix(ref int __result)
        {
            FastList<User> users = ServerUserSystem.m_Users;
            if (__result > 1 && Plugin.OneChefAlone.Value && users.Count == 1 && users._items[0].Entity2ID == 0u) __result = 1;
        }
    }

    /// <summary>A scene is about to load: the bots added for another level leave first, since the game picks the variant
    /// (kitchen, order pace, star scores) by the players it counts here. On a restart they stay, and are counted.</summary>
    [HarmonyPatch]
    internal static class LevelBotsLeavePatch
    {
        // ServerMessenger is internal to the game's assembly.
        internal static readonly MethodInfo LoadLevel = AccessTools.Method(AccessTools.TypeByName("ServerMessenger"), "LoadLevel",
            new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) });

        private static MethodBase TargetMethod() { return LoadLevel; }

        private static void Prefix(string sceneName)
        {
            try { Team.LeavingFor(sceneName); }
            catch (Exception error) { Plugin.Fail("LevelBotsLeave", error); }
        }
    }

    /// <summary>Right after SlotPicker's spot screen and before ChefSkills' cards: each wraps what <c>Run</c> returns, the last one outermost.</summary>
    [HarmonyPatch(typeof(LevelIntroFlowroutine), "Run")]
    internal static class LoadForAllPatch
    {
        [HarmonyAfter("com.manhl.overcooked2.chefskills")]
        [HarmonyBefore("com.manhl.overcooked2.slotpicker")]
        private static void Postfix(ref IEnumerator __result)
        {
            __result = Team.LoadForAll(__result);
        }
    }

    [HarmonyPatch(typeof(ClientKitchenLoader), "AssignChefOwnershipFromNetwork")]
    internal static class ChefOwnershipPatch
    {
        private static Exception Finalizer(Exception __exception)
        {
            try
            {
                if (__exception == null) Team.TakeChefs();
                else Team.Clear();
            }
            catch (Exception error) { Plugin.Fail("TakeChefs", error); Team.Clear(); }
            return __exception;
        }
    }

    /// <summary>Host: a bot has its own name on this machine's screens too, as guests see it. Arcade MOD gives every player of
    /// this machine the host's name as the list comes in, so this runs after it.</summary>
    [HarmonyPatch(typeof(ClientUserSystem), "OnUsersChanged")]
    internal static class BotNamePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(Serialisable message)
        {
            FastList<UserData> users = ((UsersChangedMessage)message).m_Users;
            for (int i = 0; i < users.Count; i++) users._items[i].displayName = Name(users._items[i].machine, users._items[i].slot, users._items[i].displayName);
        }

        internal static string Name(User.MachineID machine, EngagementSlot slot, string shown)
        {
            User bot = slot > EngagementSlot.Count && Team.Hosting() ? UserSystemUtils.FindUser(ServerUserSystem.m_Users, null, machine, slot) : null;
            return bot != null ? bot.DisplayName : shown;
        }
    }

    /// <summary>The same for a player new in the list.</summary>
    [HarmonyPatch(typeof(ClientUserSystem), "AddUser")]
    internal static class NewBotNamePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(User __result)
        {
            __result.DisplayName = BotNamePatch.Name(__result.Machine, __result.Engagement, __result.DisplayName);
        }
    }

    /// <summary>Joining someone else's game: bots stay home (they only play on the host's machine). The game's own
    /// step here would also wait forever for a bot's pad to disengage.</summary>
    [HarmonyPatch(typeof(UserSystemUtils), "DisengageNonRequiredUsersForOnline")]
    internal static class JoinOtherPatch
    {
        private static void Prefix()
        {
            try { Team.RemoveAll(); }
            catch (Exception error) { Plugin.Fail("DisengageNonRequiredUsersForOnline", error); }
        }
    }

    /// <summary>Online Arcade: each player picks a theme; a bot picks Random as soon as anyone picks.</summary>
    [HarmonyPatch(typeof(ServerLobbyFlowController), "SelectTheme")]
    internal static class BotThemePatch
    {
        private static void Postfix(ServerLobbyFlowController __instance, LobbyFlowController.ThemeChoice[] ___m_userChoices)
        {
            try
            {
                FastList<User> users = ServerUserSystem.m_Users;
                for (int i = 0; ___m_userChoices != null && i < users.Count && i < ___m_userChoices.Length; i++)
                    if (Team.IsBot(users._items[i]) && (___m_userChoices[i] == null || ___m_userChoices[i].m_theme == SceneDirectoryData.LevelTheme.Count))
                    {
                        __instance.SelectTheme(SceneDirectoryData.LevelTheme.Random, i);
                        return;   // that call's own postfix picks for the next bot
                    }
            }
            catch (Exception error) { Plugin.Fail("SelectTheme", error); }
        }
    }
}
