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
                    if (team || chefs[i] == chef)
                    {
                        string from = Where.OfChef(chefs[i]);
                        if (from != "") s_left[Key(chefs[i], from)] = chefs[i].transform.position;
                        Move(chefs[i], Return(chefs[i], to, i + 1));
                    }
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

        // Host: where each chef stood when it last left a place (chef ID + place), so a trip back puts it there again.
        private static readonly Dictionary<string, Vector3> s_left = new Dictionary<string, Vector3>();

        internal static void Reset()
        {
            s_left.Clear();
        }

        private static string Key(PlayerControls chef, string place)
        {
            PlayerIDProvider id = chef.GetComponent<PlayerIDProvider>();
            return (id != null ? ((int)id.GetID()).ToString(System.Globalization.CultureInfo.InvariantCulture) : chef.name) + "|" + place;
        }

        /// <summary>Where a chef arriving at a place stands: where it left that place last time if that spot is still free
        /// (the layout may have changed since), else its spawn there.</summary>
        private static Vector3 Return(PlayerControls chef, string to, int slot)
        {
            Vector3 at;
            if (s_left.TryGetValue(Key(chef, to), out at) && Where.Of(at) == to && Free(at, chef)) return at;
            return Where.Spawn(to, slot);
        }

        // Nothing solid at a chef's body height over the spot (the ground under it is not in the sphere).
        private static bool Free(Vector3 at, PlayerControls chef)
        {
            foreach (Collider c in Physics.OverlapSphere(at + Vector3.up * 0.7f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                if (c != null && c.attachedRigidbody == null && !c.transform.IsChildOf(chef.transform)) return false;
            return true;
        }

        /// <summary>Every machine: a chef that drowns or falls comes back where it last stood on solid ground, not at the
        /// place's spawn. Only moved while the chef is up and standing, so a point a mod names as it falls (ChefSkills'
        /// Quick Respawn) stays for that respawn.</summary>
        internal static void KeepRespawns()
        {
            List<PlayerControls> chefs = Chefs();
            for (int i = 0; i < chefs.Count; i++)
            {
                PlayerControls chef = chefs[i];
                PlayerRespawnBehaviour r = chef.GetComponent<PlayerRespawnBehaviour>();
                string place = Where.OfChef(chef);
                if (r == null || place == "" || chef.m_bRespawning) continue;
                GroundCast ground = chef.GetComponent<GroundCast>();
                Vector3 at = r.m_startParent != null ? r.m_startParent.TransformPoint(r.m_startLocation) : r.m_startLocation;
                if (ground != null && ground.HasGroundContact() && ground.GetGroundCollider() != null && !ground.GetGroundCollider().isTrigger)
                {
                    r.m_startParent = null;
                    r.m_startLocation = chef.transform.position;
                }
                else if (Where.Of(at) != place)
                {
                    r.m_startParent = null;
                    r.m_startLocation = Where.Spawn(place, i + 1);
                }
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

        /// <summary>
        /// Every machine: the respawn countdown stands over the spot the chef comes back to. The game places it as an offset
        /// from the respawn point's parent, and with no parent (the point is a world position here, as ChefSkills' Quick
        /// Respawn's) it reads the offset as a screen position; a transform at the origin turns it back into the world point.
        /// </summary>
        [HarmonyLib.HarmonyPatch(typeof(ClientPlayerRespawnBehaviour), "ApplyServerEvent")]
        private static class CounterAtSpot
        {
            private static readonly System.Reflection.FieldInfo BehaviourField = HarmonyLib.AccessTools.Field(typeof(ClientPlayerRespawnBehaviour), "m_PlayerRespawnBehaviour");
            private static readonly System.Reflection.FieldInfo CounterField = HarmonyLib.AccessTools.Field(typeof(ClientPlayerRespawnBehaviour), "m_hoverIconUiController");
            private static Transform s_origin;

            private static bool Prepare() { return BehaviourField != null && CounterField != null; }

            private static void Postfix(ClientPlayerRespawnBehaviour __instance)
            {
                try
                {
                    if (!Frontier.Active) return;
                    var r = BehaviourField.GetValue(__instance) as PlayerRespawnBehaviour;
                    var counter = CounterField.GetValue(__instance) as HoverIconUIController;
                    if (r == null || counter == null || r.m_startParent != null) return;
                    if (s_origin == null)
                    {
                        var go = new GameObject("LF_RespawnOrigin");
                        UnityEngine.Object.DontDestroyOnLoad(go);
                        s_origin = go.transform;   // stays at the origin, unrotated, unscaled: its points are world points
                    }
                    counter.SetFollowTransform(s_origin, r.m_startLocation);
                }
                catch (Exception e)
                {
                    Plugin.Fail("Journey.CounterAtSpot", e);
                }
            }
        }
    }
}
