using System;
using System.Collections.Generic;
using LastFrontier.Core;
using LastFrontier.Net;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// Host: a road sign moves the chef who used it to another place of the one-world level (split mode), or the
    /// whole team when not every PC can show each player their own place (<see cref="Split.Allowed"/>). The host
    /// moves the chef; the game's own position sync carries the move to the machine that controls it.
    /// </summary>
    public static class Journey
    {
        /// <summary>Why a trip was refused, for the probe and the toast ("" when it went).</summary>
        internal static string Refusal = "";

        public static bool Go(string to, uint chefId, string who)
        {
            try
            {
                Refusal = "";
                World w = Frontier.W;
                if (!FrontierSync.IsHost || !Frontier.Active || w == null) return Refuse("not host");
                EntitySerialisationEntry entry = EntitySerialisationRegistry.GetEntry(chefId);
                PlayerControls chef = entry != null && entry.m_GameObject != null ? entry.m_GameObject.GetComponent<PlayerControls>() : null;
                if (chef == null) return Refuse("no chef");
                if (!Travel.CanGo(w, Where.OfChef(chef), to)) return Refuse("cannot go");
                bool team = !Split.Allowed;
                List<PlayerControls> chefs = Chefs();
                foreach (PlayerControls c in chefs)
                    if ((team || c == chef) && Holding(c)) return Refuse("holding");   // the wagon is the only way to move goods

                if (!Frontier.Save()) Plugin.Log.LogWarning("Last Frontier: không lưu được trước khi lên đường; vẫn đi tiếp.");
                for (int i = 0; i < chefs.Count; i++)
                    if (team || chefs[i] == chef) Move(chefs[i], Where.Spawn(to, i + 1));
                Travel.Arrive(w, team ? "" : who ?? "", to);
                FrontierSync.Commit();
                Plugin.Log.LogInfo("Last Frontier: " + (team ? "cả đội" : who) + " lên đường tới " + to + ".");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Fail("Journey.Go", e);
                return false;
            }
        }

        private static bool Refuse(string why)
        {
            Refusal = why;
            return false;
        }

        /// <summary>The level's chefs by player ID: chef i stands on spawn i + 1 when it arrives.</summary>
        internal static List<PlayerControls> Chefs()
        {
            var providers = new List<PlayerIDProvider>();
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            if (all != null)
                for (int i = 0; i < all.Count; i++)
                {
                    PlayerIDProvider p = all._items[i];
                    if (p != null && p.GetComponent<PlayerControls>() != null) providers.Add(p);
                }
            providers.Sort(delegate(PlayerIDProvider a, PlayerIDProvider b) { return ((int)a.GetID()).CompareTo((int)b.GetID()); });
            return providers.ConvertAll(p => p.GetComponent<PlayerControls>());
        }

        /// <summary>Something in the chef's hands, by the host's own record or this machine's synced copy.</summary>
        internal static bool Holding(PlayerControls chef)
        {
            if (chef == null) return false;
            var server = chef.GetComponent<ServerPlayerAttachmentCarrier>();
            var client = chef.GetComponent<ClientPlayerAttachmentCarrier>();
            return (server != null && server.InspectCarriedItem() != null) || (client != null && client.InspectCarriedItem() != null);
        }

        /// <summary>Every machine: a chef that drowns or falls comes back in the place it is in, on its spawn of that place.
        /// Only a respawn point in another place is moved, so a mod's own point nearby (ChefSkills' Quick Respawn) stays.</summary>
        internal static void KeepRespawns()
        {
            List<PlayerControls> chefs = Chefs();
            for (int i = 0; i < chefs.Count; i++)
            {
                PlayerRespawnBehaviour r = chefs[i].GetComponent<PlayerRespawnBehaviour>();
                string place = Where.OfChef(chefs[i]);
                if (r == null || place == "") continue;
                Vector3 at = r.m_startParent != null ? r.m_startParent.TransformPoint(r.m_startLocation) : r.m_startLocation;
                if (Where.Of(at) == place) continue;
                r.m_startParent = null;
                r.m_startLocation = Where.Spawn(place, i + 1);
            }
        }

        internal static void Move(PlayerControls chef, Vector3 to)
        {
            Rigidbody body = chef.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = to;
                body.velocity = Vector3.zero;
            }
            chef.transform.position = to;
        }
    }
}
