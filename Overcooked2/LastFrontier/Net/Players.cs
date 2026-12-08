using System;
using System.Collections.Generic;
using System.Globalization;
using Team17.Online;

namespace LastFrontier.Net
{
    public sealed class PlayerInfo
    {
        public string key;        // "<steam id>.<n>" online, "local.<n>" offline/couch: n = order among that machine's players
        public string name;
        public bool local;
        public int machine;
        public int chefEntity;
    }

    public static class Players
    {
        public static List<PlayerInfo> All()
        {
            var all = new List<PlayerInfo>();
            try
            {
                FastList<User> users = ClientUserSystem.m_Users;
                if (users == null) return all;
                var seen = new Dictionary<string, int>();
                for (int i = 0; i < users.Count; i++)
                {
                    User user = users._items[i];
                    if (user == null) continue;
                    string machine = MachineOf(user);
                    int n;
                    seen.TryGetValue(machine, out n);
                    seen[machine] = n + 1;
                    string key = machine + "." + n.ToString(CultureInfo.InvariantCulture);
                    all.Add(new PlayerInfo
                    {
                        key = key,
                        name = string.IsNullOrEmpty(user.DisplayName) ? key : user.DisplayName,
                        local = user.IsLocal,
                        machine = (int)user.Machine,
                        chefEntity = (int)user.EntityID
                    });
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Net.Players", e);
            }
            return all;
        }

        // Key of this machine's localIndex-th player (in m_Users order).
        public static string LocalKey(int localIndex)
        {
            List<PlayerInfo> all = All();
            int n = 0;
            string prefix = null;
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].local) continue;
                if (n++ == localIndex) return all[i].key;
                if (prefix == null) prefix = all[i].key.Substring(0, all[i].key.LastIndexOf('.') + 1);
            }
            return (prefix ?? "local.") + localIndex.ToString(CultureInfo.InvariantCulture);
        }

        private static string MachineOf(User user)
        {
            var steam = user.SessionId as SteamOnlineMultiplayerSessionUserId;
            if (steam != null && steam.m_steamId.IsValid()) return steam.m_steamId.m_SteamID.ToString(CultureInfo.InvariantCulture);
            return user.IsLocal ? "local" : "m" + ((int)user.Machine).ToString(CultureInfo.InvariantCulture);
        }
    }
}
