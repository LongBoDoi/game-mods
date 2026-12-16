using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Team17.Online;
using UnityEngine;

[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ChefMemory
{
    /// <summary>
    /// Chef Memory: remembers the chef each player on this PC last picked (official or a DIYChef custom chef)
    /// and gives it back to them the next time the game starts, instead of DIYChef's prefer.txt default.
    ///
    /// Restore: the game and DIYChef both hand chefs to new local players in NetworkUtils.SelectRandomAvatar,
    /// to every one still on "no chef" (127). Our prefix runs first, sends the remembered chef the way DIYChef's
    /// ApplyDefaultChefSelection sends its default, and sets it on the user, so DIYChef and the game skip them.
    /// Record: a poll saves each player's chef by name when it changes and has held for two polls, never while a chef
    /// menu (DIYChef's grid or the game's carousel) is open, so previews and cancelled picks aren't kept.
    /// DIYChef (dev.gua.overcooked.diychef 2.5.0) is reached only through reflection.
    /// </summary>
    [BepInPlugin(Id, "Chef Memory", Version)]
    [BepInDependency(DiyGuid)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.chefmemory";
        public const string Version = "1.0.0";
        private const string DiyGuid = "dev.gua.overcooked.diychef";
        private const uint NoChef = 127;      // User.kInvalidChefAvatar
        private const byte NoCustom = 255;    // DIYChef: an official chef, no custom one
        private const int SplitPadGuest = 1;  // SplitStatus: the second player on a split pad

        private static ManualLogSource log;
        private static ConfigFile store;

        // DIYChef internals (OC2DIYChef.DIYChefCustomisation unless noted).
        private static FieldInfo customChefs;      // List<DIYChefAvatarData> diyChefs
        private static FieldInfo customIds;        // byte[] userDIYChefID, indexed like ClientUserSystem.m_Users
        private static FieldInfo defaultChefId;    // uint defaultChefID, the official chef sent along with a custom one
        private static FieldInfo registered;       // bool registered: prefer.txt and the custom chefs are loaded
        private static FieldInfo localClient;      // Client localClient
        private static FieldInfo customIdField;    // byte DIYChefAvatarData.id
        private static FieldInfo gridActive;       // ChefGridMenu ChefGridMenu.Active, set while the chef grid is open
        private static FieldInfo menuSnapshots;    // ChefSelectionMenu.snapshots: one per open chef menu (its cancel state)
        private static FieldInfo preferred;        // KeyValuePair<string, string>[] preferredChefs: the chefs DIYChef offers
        private static MethodInfo sendCustom;      // void SendClientDIYChefMessage(byte, User)
        private static MethodInfo sendHat;         // void PlayerHatNetwork.Send(User)

        // The game's own, internal: ClientMessenger.ChefAvatar(uint, User), ConnectionStatus.IsInSession/IsHost.
        private static Action<uint, User> sendChef;
        private static Func<bool> inSession, isHost;

        /// <summary>Per player key: the chef they were handed when they joined, while their memory couldn't be restored.</summary>
        private static readonly Dictionary<string, string> firstSeen = new Dictionary<string, string>();

        /// <summary>Player keys whose chef is now theirs to save: restored, nothing to restore, or changed by them.</summary>
        private static readonly HashSet<string> settled = new HashSet<string>();

        /// <summary>Per player key: the chef read on the last poll. A chef is saved only when two polls agree, which skips
        /// the frames where DIYChef's custom id is already reverted or shifted but the official id waits for the server.</summary>
        private static readonly Dictionary<string, string> lastRead = new Dictionary<string, string>();

        private Harmony harmony;
        private float nextPoll;

        private void Awake()
        {
            log = Logger;
            store = new ConfigFile(Path.Combine(Paths.ConfigPath, Id + ".chefs.cfg"), true);

            Type diy = AccessTools.TypeByName("OC2DIYChef.DIYChefCustomisation");
            Type customChef = AccessTools.TypeByName("OC2DIYChef.DIYChefAvatarData");
            Type grid = AccessTools.TypeByName("OC2DIYChef.ChefGridMenu");
            Type hats = AccessTools.TypeByName("OC2DIYChef.PlayerHatNetwork");
            Type menus = AccessTools.TypeByName("OC2DIYChef.ChefSelectionMenu");
            if (diy != null && customChef != null && grid != null && hats != null && menus != null)
            {
                customChefs = AccessTools.Field(diy, "diyChefs");
                customIds = AccessTools.Field(diy, "userDIYChefID");
                defaultChefId = AccessTools.Field(diy, "defaultChefID");
                registered = AccessTools.Field(diy, "registered");
                localClient = AccessTools.Field(diy, "localClient");
                sendCustom = AccessTools.Method(diy, "SendClientDIYChefMessage", new[] { typeof(byte), typeof(User) });
                customIdField = AccessTools.Field(customChef, "id");
                gridActive = AccessTools.Field(grid, "Active");
                sendHat = AccessTools.Method(hats, "Send", new[] { typeof(User) });
                menuSnapshots = AccessTools.Field(menus, "snapshots");
                preferred = AccessTools.Field(diy, "preferredChefs");
            }
            MethodInfo chef = AccessTools.Method("ClientMessenger:ChefAvatar", new[] { typeof(uint), typeof(User) });
            MethodInfo session = AccessTools.Method("ConnectionStatus:IsInSession");
            MethodInfo host = AccessTools.Method("ConnectionStatus:IsHost");
            if (chef != null) sendChef = (Action<uint, User>)Delegate.CreateDelegate(typeof(Action<uint, User>), chef);
            if (session != null) inSession = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), session);
            if (host != null) isHost = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), host);
            object[] needed = { sendChef, inSession, isHost, customChefs, customIds, defaultChefId, registered, localClient, sendCustom, customIdField, gridActive, sendHat, menuSnapshots, preferred };
            if (Array.IndexOf(needed, null) >= 0)
            {
                log.LogError("This DIYChef or game version isn't the one Chef Memory knows (DIYChef 2.5.0); chefs are not remembered.");
                return;
            }

            harmony = new Harmony(Id);
            try
            {
                harmony.Patch(AccessTools.Method(typeof(NetworkUtils), "SelectRandomAvatar"),
                    prefix: new HarmonyMethod(typeof(Plugin), "BeforeChefsAreHandedOut") { priority = Priority.First });
            }
            catch (Exception e)
            {
                log.LogError("Patching failed; chefs are not remembered: " + e);
                harmony.UnpatchSelf();
                harmony = null;
                return;
            }
            log.LogInfo("Chef Memory " + Version + " ready; chefs are kept in " + store.ConfigFilePath);
        }

        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
        }

        /// <summary>Prefix of NetworkUtils.SelectRandomAvatar: local players still without a chef get their remembered one.</summary>
        private static void BeforeChefsAreHandedOut()
        {
            try
            {
                if (!OurChoice()) return;
                FastList<User> users = ClientUserSystem.m_Users;
                for (int i = 0; i < users.Count; i++)
                {
                    User user = users._items[i];
                    if (user == null || !user.IsLocal || user.SelectedChefAvatar != NoChef) continue;
                    string key = Key(user);
                    if (Restore(user, i, Remembered(key))) settled.Add(key);
                }
            }
            catch (Exception e) { log.LogError("Restoring a chef failed: " + e); }
        }

        private void Update()
        {
            if (harmony == null || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 0.5f;
            try { Poll(); }
            catch (Exception e)
            {
                log.LogError("Chef Memory stopped: " + e);
                harmony.UnpatchSelf();
                harmony = null;
            }
        }

        /// <summary>Saves each local player's chef when it changes. A player whose memory couldn't be restored when they
        /// joined (chef not unlocked, or not in prefer.txt) keeps that memory until they change the chef they were handed.
        /// shortcut: confirming the very chef they were handed doesn't count as a pick; a confirm hook in DIYChef's grid
        /// and the game's carousel would, if players ask for it.</summary>
        private static void Poll()
        {
            if (!OurChoice()) return;
            if ((UnityEngine.Object)gridActive.GetValue(null) != null || ((ICollection)menuSnapshots.GetValue(null)).Count > 0)
            {
                lastRead.Clear();  // a chef menu is open: its previews aren't picks
                return;
            }
            FastList<User> users = ClientUserSystem.m_Users;
            var present = new List<string>();
            for (int i = 0; i < users.Count; i++)
            {
                User user = users._items[i];
                if (user == null || !user.IsLocal) continue;
                string key = Key(user);
                present.Add(key);
                if (user.SelectedChefAvatar == NoChef) continue;
                string chef = CurrentChef(user, i);
                string previous;
                bool steady = lastRead.TryGetValue(key, out previous) && previous == chef;
                lastRead[key] = chef;
                if (chef == null || !steady) continue;
                string remembered = Remembered(key);
                if (!settled.Contains(key))
                {
                    if (!firstSeen.ContainsKey(key)) firstSeen[key] = chef;
                    if (remembered.Length > 0 && chef == firstSeen[key]) continue;
                    settled.Add(key);
                }
                if (chef != remembered)
                {
                    store.Bind("LastChef", key, "").Value = chef;
                    log.LogInfo(key + " now remembers " + chef);
                }
            }
            Forget(firstSeen, present);
            Forget(lastRead, present);
            settled.RemoveWhere(key => !present.Contains(key));  // a player who left starts afresh when they rejoin
        }

        private static void Forget(Dictionary<string, string> map, List<string> present)
        {
            var gone = new List<string>();
            foreach (string key in map.Keys) if (!present.Contains(key)) gone.Add(key);
            foreach (string key in gone) map.Remove(key);
        }

        /// <summary>Gives the user the named chef, as DIYChef gives its default chef. False when this game doesn't
        /// have it now: not unlocked, or a custom chef that prefer.txt no longer lists.</summary>
        private static bool Restore(User user, int index, string chef)
        {
            uint official;
            byte custom;
            if (chef.Length == 0 || !Resolve(chef, out official, out custom)) return false;
            // In ChefGridRoster.Select's order: the user's chef first (the hat message reads it), then the messages.
            byte[] ids = (byte[])customIds.GetValue(null);
            if (ids != null && index < ids.Length) ids[index] = custom;
            user.SelectedChefAvatar = official;  // also makes DIYChef's default and the game's random pick skip this user
            sendChef(official, user);
            // Same guard as DIYChef's ChefGridRoster.Select: DIYChef Enabled (defaultChefID != 127) and a local client.
            if ((uint)defaultChefId.GetValue(null) != NoChef && localClient.GetValue(null) != null)
            {
                sendCustom.Invoke(null, new object[] { custom, user });
                sendHat.Invoke(null, new object[] { user });
            }
            log.LogInfo(Key(user) + " gets back " + chef);
            return true;
        }

        /// <summary>A chef name to what DIYChef sends for it, in the order DIYChef reads prefer.txt: a custom chef
        /// first (with its default official chef), else an unlocked official chef.</summary>
        private static bool Resolve(string chef, out uint official, out byte custom)
        {
            official = NoChef;
            custom = NoCustom;
            // With DIYChef on, players only get to pick prefer.txt's chefs (its keys are head names once loaded).
            if ((uint)defaultChefId.GetValue(null) != NoChef && !Offered(chef)) return false;
            if ((bool)registered.GetValue(null))
            {
                foreach (ChefAvatarData data in (IEnumerable)customChefs.GetValue(null))
                {
                    if (data == null || !Same(data.HeadName, chef)) continue;
                    official = (uint)defaultChefId.GetValue(null);
                    custom = (byte)customIdField.GetValue(data);
                    return official != NoChef;
                }
            }
            MetaGameProgress progress = GameUtils.GetMetaGameProgress();
            AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
            if (progress == null || directory == null) return false;
            ChefAvatarData[] unlocked = progress.GetUnlockedAvatars();
            for (int i = 0; i < directory.Avatars.Length && i < NoChef; i++)
            {
                ChefAvatarData data = directory.Avatars[i];
                if (data == null || !Same(data.HeadName, chef) || Array.IndexOf(unlocked, data) < 0) continue;
                official = (uint)i;
                return true;
            }
            return false;
        }

        private static bool Offered(string chef)
        {
            foreach (KeyValuePair<string, string> entry in (KeyValuePair<string, string>[])preferred.GetValue(null))
                if (entry.Key == chef) return true;
            return false;
        }

        /// <summary>The user's chef by name: their custom chef if they have one, else their official chef.</summary>
        private static string CurrentChef(User user, int index)
        {
            byte[] ids = (byte[])customIds.GetValue(null);
            if (ids != null && index < ids.Length && ids[index] != NoCustom)
            {
                foreach (ChefAvatarData data in (IEnumerable)customChefs.GetValue(null))
                    if (data != null && (byte)customIdField.GetValue(data) == ids[index]) return data.HeadName;
            }
            AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
            uint avatar = user.SelectedChefAvatar;
            if (directory == null || avatar >= directory.Avatars.Length || directory.Avatars[avatar] == null) return null;
            return directory.Avatars[avatar].HeadName;
        }

        /// <summary>Player1..Player4 by pad order; the second player on a split pad is PlayerNGuest. A pad that
        /// splits keeps its own key, as it is the same player.</summary>
        private static string Key(User user)
        {
            return "Player" + ((int)user.Engagement + 1) + ((int)user.Split == SplitPadGuest ? "Guest" : "");
        }

        private static string Remembered(string key)
        {
            return store.Bind("LastChef", key, "").Value ?? "";
        }

        /// <summary>Offline or hosting. A non-host client's chef follows the host, who may not have DIYChef.</summary>
        private static bool OurChoice()
        {
            return !inSession() || isHost();
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
