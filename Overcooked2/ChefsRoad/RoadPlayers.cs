using System;
using System.Collections.Generic;
using System.Globalization;
using Steamworks;
using Team17.Online;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>One player of the session, as Road knows them: who votes, under which key, with which pad.</summary>
    internal class RoadVoter
    {
        /// <summary><c>&lt;steamId&gt;:&lt;k&gt;</c>: the machine's Steam id ("local" without Steam) and the
        /// player's place among that machine's users. The same text on every machine, and across levels.</summary>
        public string Key;
        public string Name;
        public bool Local;
        /// <summary>The player's input slot on this machine; PlayerInputLookup.Player.Count for another machine's player.</summary>
        public PlayerInputLookup.Player Pad;
    }

    /// <summary>
    /// The session's players, read from <c>ClientUserSystem.m_Users</c> (kept by the game in every
    /// scene, the same list and order on every machine). A local user's input slot is their place
    /// among the local users in m_Users order: that is how the game gives each local chef its
    /// <c>PlayerIDProvider</c> id (ClientKitchenLoader.AssignChefOwnershipFromNetwork counts the
    /// IsLocal users and calls SetupMyChef(user.EntityID, (Player)count)); other machines' chefs get
    /// Player.Count. So key k and pad k are the same player, in couch and online alike.
    /// </summary>
    internal static class RoadPlayers
    {
        internal const string NoSteam = "local";

        private static int s_frame = -1;
        private static List<RoadVoter> s_all = new List<RoadVoter>();
        private static bool s_warned;

        /// <summary>Every player of the session, in m_Users order (cached per frame; don't keep the list).</summary>
        internal static List<RoadVoter> All()
        {
            if (s_frame == Time.frameCount) return s_all;
            s_frame = Time.frameCount;
            s_all = Build();
            return s_all;
        }

        /// <summary>This machine's players, in input-slot order.</summary>
        internal static List<RoadVoter> Local()
        {
            var local = new List<RoadVoter>();
            foreach (RoadVoter voter in All())
                if (voter.Local) local.Add(voter);
            return local;
        }

        /// <summary>The key of this machine's player on that pad, or null.</summary>
        internal static string KeyOf(PlayerInputLookup.Player pad)
        {
            foreach (RoadVoter voter in All())
                if (voter.Local && voter.Pad == pad) return voter.Key;
            return null;
        }

        internal static RoadVoter Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            foreach (RoadVoter voter in All())
                if (voter.Key == key) return voter;
            return null;
        }

        /// <summary>A player's name: from the session, else the name saved with their chef profile, else "?".</summary>
        internal static string NameOf(string key)
        {
            RoadVoter voter = Find(key);
            if (voter != null) return voter.Name;
            RoadSave save = RoadSync.Save;
            if (save != null && save.profile != null && save.profile.chefs != null)
                foreach (ChefProfile chef in save.profile.chefs)
                    if (chef != null && chef.key == key && !string.IsNullOrEmpty(chef.name)) return chef.name;
            return "?";
        }

        /// <summary>This machine's part of a key: its Steam id, or "local" when Steam isn't running.</summary>
        internal static string LocalMachine()
        {
            CSteamID self = RoadNet.Self();
            return self.IsValid() ? self.m_SteamID.ToString(CultureInfo.InvariantCulture) : NoSteam;
        }

        /// <summary>The machine part of a key ("7656...", "local"), or null when the key is malformed.</summary>
        internal static string MachineOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            int colon = key.LastIndexOf(':');
            if (colon <= 0 || colon == key.Length - 1) return null;
            int k;
            if (!int.TryParse(key.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out k) || k < 0) return null;
            return key.Substring(0, colon);
        }

        private static List<RoadVoter> Build()
        {
            var voters = new List<RoadVoter>();
            try
            {
                FastList<User> users = ClientUserSystem.m_Users;
                if (users == null) return voters;
                string self = LocalMachine();
                // A remote machine's Steam id comes from any of its users' session ids.
                var machineIds = new Dictionary<int, string>();
                for (int i = 0; i < users.Count; i++)
                {
                    User user = users._items[i];
                    if (user == null || user.IsLocal) continue;
                    var steam = user.SessionId as SteamOnlineMultiplayerSessionUserId;
                    if (steam != null && steam.m_steamId.IsValid() && !machineIds.ContainsKey((int)user.Machine))
                        machineIds[(int)user.Machine] = steam.m_steamId.m_SteamID.ToString(CultureInfo.InvariantCulture);
                }
                var counts = new Dictionary<string, int>();
                var firstNames = new Dictionary<string, string>();
                for (int i = 0; i < users.Count; i++)
                {
                    User user = users._items[i];
                    if (user == null) continue;
                    string machine;
                    if (user.IsLocal) machine = self;
                    else if (!machineIds.TryGetValue((int)user.Machine, out machine))
                    {
                        // Never matches the votes that machine sends, so its players can't vote.
                        machine = "machine" + ((int)user.Machine).ToString(CultureInfo.InvariantCulture);
                        if (!s_warned)
                        {
                            s_warned = true;
                            Plugin.Log.LogWarning("Con đường đầu bếp: không biết Steam id của máy " + user.Machine + "; người chơi máy đó không bỏ phiếu được.");
                        }
                    }
                    int k;
                    counts.TryGetValue(machine, out k);
                    counts[machine] = k + 1;

                    var voter = new RoadVoter
                    {
                        Key = machine + ":" + k.ToString(CultureInfo.InvariantCulture),
                        Local = user.IsLocal,
                        Pad = user.IsLocal ? (PlayerInputLookup.Player)k : PlayerInputLookup.Player.Count,
                    };
                    if (user.IsLocal)
                    {
                        var chefs = new List<uint>();
                        if (user.EntityID != 0) chefs.Add(user.EntityID);
                        if (user.Entity2ID != 0) chefs.Add(user.Entity2ID);
                        voter.Name = PlayerNames.Local(chefs, k);
                        // A split-pad guest shows the owner's account name: number it, as RemoteName does.
                        string first;
                        if (k > 0 && firstNames.TryGetValue(machine, out first) && voter.Name == first)
                            voter.Name = first + " " + (k + 1).ToString(CultureInfo.InvariantCulture);
                    }
                    else voter.Name = RemoteName(user, k, machine, firstNames, voters.Count + 1);
                    if (k == 0) firstNames[machine] = voter.Name;
                    voters.Add(voter);
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Con đường đầu bếp: không đọc được danh sách người chơi: " + error.Message);
            }
            return voters;
        }

        /// <summary>Another machine's player: their name, or their machine's first name with their number (as PlayerNames does locally).</summary>
        private static string RemoteName(User user, int k, string machine, Dictionary<string, string> firstNames, int number)
        {
            string name = user.DisplayName;
            name = string.IsNullOrEmpty(name) ? null : name.Trim();
            string first;
            firstNames.TryGetValue(machine, out first);
            if (k > 0 && !string.IsNullOrEmpty(first) && (name == null || name == first || IsDeviceName(name)))
                return first + " " + (k + 1).ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(name) || IsDeviceName(name)) return Lang.F("PLAYER {0}", "NGƯỜI CHƠI {0}", number);
            return name;
        }

        /// <summary>The game's placeholder names for a player without an account ("Controller", "Keyboard").</summary>
        private static bool IsDeviceName(string name)
        {
            if (name == "Unknown") return true;
            try
            {
                return name == Localization.Get("StartScreen.Engagement.ControllerDevice") ||
                    name == Localization.Get("StartScreen.Engagement.KeyboardDevice");
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
