using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SlotPicker
{
    /// <summary>One starting spot of the kitchen: where one of the scene's placed chefs stood when it loaded.</summary>
    internal sealed class Spot
    {
        /// <summary>1..4, in the order of the placed chefs' player IDs (One, Two...).</summary>
        public int Number;
        /// <summary>0 on a co-op level; 1 (red) or 2 (blue) on a Versus level.</summary>
        public int Team;
        /// <summary>The network entity ID of the chef placed here (0 if it had none).</summary>
        public uint Entity;
        public Vector3 Position;
        public Quaternion Rotation;
        public Transform Parent;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
        /// <summary>
        /// Where a chef on this spot comes back after a fall: the placed chef's own respawn point when
        /// that chef is still in the kitchen (it may sit on a moving part of it).
        /// </summary>
        public bool HasRespawn;
        public Transform RespawnParent;
        public Vector3 RespawnLocal;

        /// <summary>Where the spot is now (it moves with its parent on a moving kitchen).</summary>
        public Vector3 WorldPosition
        {
            get { return Parent != null ? Parent.TransformPoint(LocalPosition) : Position; }
        }

        public Quaternion WorldRotation
        {
            get { return Parent != null ? Parent.rotation * LocalRotation : Rotation; }
        }
    }

    /// <summary>
    /// The level's starting spots, and moving a chef onto one.
    ///
    /// Every kitchen scene has one chef placed per player number. While the level loads, the game
    /// gives user i the i-th placed chef, then (on every PC) destroys the chefs nobody plays and
    /// renumbers the rest to local player numbers. The spots are recorded just before that, so every
    /// spot is known (also those of chefs nobody plays), and the list is the same on every PC because
    /// the scene is. Picking a spot then only moves the chef and its respawn point.
    /// </summary>
    internal static class Spots
    {
        private static readonly FieldInfo RedPlayersField =
            AccessTools.Field(typeof(CompetitiveKitchenLoaderManager), "m_redPlayersInScene");

        private static readonly List<Spot> s_spots = new List<Spot>();

        // The placed chefs the spots were recorded from: the same chefs again means the same level load.
        private static readonly HashSet<int> s_recorded = new HashSet<int>();
        private static bool s_respawnsTaken;

        /// <summary>The kitchen scene's name (the same on every PC), or "" before any.</summary>
        internal static string Scene { get; private set; }

        internal static List<Spot> All
        {
            get { return s_spots; }
        }

        internal static bool IsVersus
        {
            get
            {
                foreach (Spot spot in s_spots)
                    if (spot.Team != 0) return true;
                return false;
            }
        }

        internal static void Forget()
        {
            s_spots.Clear();
            s_recorded.Clear();
            s_respawnsTaken = false;
            Scene = "";
        }

        /// <summary>
        /// Records the spots of the level being loaded, once per load: a second call for the same
        /// load (when the players change) finds chefs already recorded, already renumbered, and
        /// leaves the spots alone.
        /// </summary>
        internal static void Record(ClientKitchenLoader loader)
        {
            var providers = new List<PlayerIDProvider>();
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerIDProvider provider = all._items[i];
                if (provider != null && provider.GetComponent<PlayerControls>() != null) providers.Add(provider);
            }
            if (providers.Count == 0) return;
            foreach (PlayerIDProvider provider in providers)
                if (s_recorded.Contains(provider.GetInstanceID())) return;
            Forget();
            foreach (PlayerIDProvider provider in providers) s_recorded.Add(provider.GetInstanceID());
            // The kitchen's own scene (the loader itself lives on an object that outlasts levels).
            Scene = providers[0].gameObject.scene.name ?? "";

            providers.Sort(delegate(PlayerIDProvider a, PlayerIDProvider b) { return ((int)a.GetID()).CompareTo((int)b.GetID()); });

            // On a Versus level the scene says which placed chefs play red. A provider's own team is
            // only set on the host, so it can't be read here.
            PlayerInputLookup.Player[] red = RedPlayers();
            foreach (PlayerIDProvider provider in providers)
            {
                Transform transform = provider.transform;
                s_spots.Add(new Spot
                {
                    Number = s_spots.Count + 1,
                    Team = red == null ? 0 : Array.IndexOf(red, provider.GetID()) >= 0 ? 1 : 2,
                    Entity = EntityOf(provider.gameObject),
                    Position = transform.position,
                    Rotation = transform.rotation,
                    Parent = transform.parent,
                    LocalPosition = transform.localPosition,
                    LocalRotation = transform.localRotation,
                });
            }
            Plugin.Log.LogInfo(string.Format("Màn {0}: {1} chỗ đứng{2}.", Scene, s_spots.Count, red != null ? " (màn đối kháng)" : ""));
        }

        private static PlayerInputLookup.Player[] RedPlayers()
        {
            try
            {
                CompetitiveKitchenLoaderManager versus = Object.FindObjectOfType<CompetitiveKitchenLoaderManager>();
                if (versus == null || RedPlayersField == null) return null;
                return RedPlayersField.GetValue(versus) as PlayerInputLookup.Player[];
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được đội của các chỗ đứng: " + error.Message);
                return null;
            }
        }

        /// <summary>
        /// Takes each spot's respawn point from the chef placed there, while every chef is still on
        /// its own spot (the game records it when the level's entities start, before the intro).
        /// Once per level load, before any chef is moved.
        /// </summary>
        internal static void TakeRespawns()
        {
            if (s_respawnsTaken) return;
            s_respawnsTaken = true;
            foreach (Spot spot in s_spots)
            {
                GameObject chef = Chef(spot.Entity);
                PlayerRespawnBehaviour respawn = chef != null ? chef.GetComponent<PlayerRespawnBehaviour>() : null;
                if (respawn == null) continue;
                spot.HasRespawn = true;
                spot.RespawnParent = respawn.m_startParent;
                spot.RespawnLocal = respawn.m_startLocation;
            }
        }

        internal static Spot ByNumber(int number)
        {
            return number >= 1 && number <= s_spots.Count ? s_spots[number - 1] : null;
        }

        /// <summary>The spot whose placed chef is this one (a chef's lobby spot), or null.</summary>
        internal static Spot ByEntity(uint entity)
        {
            if (entity == 0) return null;
            foreach (Spot spot in s_spots)
                if (spot.Entity == entity) return spot;
            return null;
        }

        internal static uint EntityOf(GameObject go)
        {
            if (go == null) return 0;
            EntitySerialisationEntry entry = EntitySerialisationRegistry.GetEntry(go);
            return entry != null ? entry.m_Header.m_uEntityID : 0;
        }

        /// <summary>The chef with this entity ID, while it exists.</summary>
        internal static GameObject Chef(uint entity)
        {
            if (entity == 0) return null;
            EntitySerialisationEntry entry = EntitySerialisationRegistry.GetEntry(entity);
            return entry != null && entry.m_GameObject != null ? entry.m_GameObject : null;
        }

        /// <summary>
        /// Puts a chef on a spot: its position and facing, no leftover movement, and its respawn
        /// point, so a fall brings it back to this spot. Done the same way on every PC.
        /// </summary>
        internal static void Move(GameObject chef, Spot spot)
        {
            if (chef == null || spot == null) return;
            Vector3 position = spot.WorldPosition;
            Quaternion rotation = spot.WorldRotation;
            Transform parent;
            Vector3 local;
            RespawnPoint(spot, chef, position, out parent, out local);

            // Parented the way a respawn on this spot would parent it (a truck, a raft...).
            Transform transform = chef.transform;
            if (transform.parent != parent) transform.SetParent(parent, true);
            transform.position = position;
            transform.rotation = rotation;
            Rigidbody body = chef.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = position;
                body.rotation = rotation;
                if (!body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
            PlayerRespawnBehaviour respawn = chef.GetComponent<PlayerRespawnBehaviour>();
            if (respawn != null)
            {
                respawn.m_startParent = parent;
                respawn.m_startLocation = local;
            }

            // The host (or offline) owns the position: the ground under the chef is read again, as
            // the game's portals do. A guest's sync of the chef is put back in step with the host's.
            if (SlotSync.IsGuest()) Resync.Ask(EntityOf(chef), chef);
            else
            {
                GroundCast ground = chef.GetComponent<GroundCast>();
                if (ground != null) ground.ForceUpdateNow();
            }
        }

        /// <summary>
        /// The respawn point for a chef on this spot: the placed chef's own when it is known;
        /// otherwise the moving part of the kitchen under the spot (as the game picks it when a chef
        /// first lands), or the spot's own parent.
        /// </summary>
        private static void RespawnPoint(Spot spot, GameObject chef, Vector3 position, out Transform parent, out Vector3 local)
        {
            if (spot.HasRespawn)
            {
                parent = spot.RespawnParent;
                local = spot.RespawnLocal;
                return;
            }
            Transform ground = GroundAttachPoint(chef, position);
            parent = ground != null ? ground : spot.Parent;
            local = parent != null ? parent.InverseTransformPoint(position) : position;
        }

        private static Transform GroundAttachPoint(GameObject chef, Vector3 position)
        {
            try
            {
                RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, delegate(RaycastHit a, RaycastHit b) { return a.distance.CompareTo(b.distance); });
                foreach (RaycastHit hit in hits)
                {
                    if (hit.collider == null || hit.collider.GetComponentInParent<PlayerIDProvider>() != null) continue;
                    IParentable parentable = hit.collider.gameObject.RequestInterfaceUpwardsRecursive<IParentable>();
                    return parentable != null ? parentable.GetAttachPoint(chef) : null;
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không tìm được nền dưới chỗ đứng: " + error.Message);
            }
            return null;
        }
    }

    /// <summary>
    /// Guest: puts a moved chef's position sync back in step with the host, the way the game's
    /// portals do: this PC pauses the chef's <see cref="ClientWorldObjectSynchroniser"/>, the host sends its
    /// resume data (its exact position and parent), and the sync resumes from it once every answer
    /// asked for has come in. The host only answers a PC that asked, so resume data never reaches a
    /// sync that isn't paused (there it would start the chef's correction from an old position and
    /// shove it off its spot, or out of the kitchen).
    /// </summary>
    internal static class Resync
    {
        private const float RetrySeconds = 1.5f;
        private const float GiveUpSeconds = 6f;

        private sealed class Wait
        {
            public uint Chef;
            public ClientWorldObjectSynchroniser Sync;
            public int Asked;
            public int Got;
            public float Since;
            public float AskedAt;
        }

        private static readonly FieldInfo PausedField = AccessTools.Field(typeof(ClientWorldObjectSynchroniser), "m_bPaused");
        private static readonly List<Wait> s_waits = new List<Wait>();

        /// <summary>Some moved chef is still waiting for the host's position.</summary>
        internal static bool Busy
        {
            get { return s_waits.Count > 0; }
        }

        internal static void Ask(uint chef, GameObject go)
        {
            ClientWorldObjectSynchroniser sync = go != null ? go.GetComponent<ClientWorldObjectSynchroniser>() : null;
            if (chef == 0 || sync == null) return;
            Wait wait = s_waits.Find(delegate(Wait w) { return w.Sync == sync; });
            if (wait == null)
            {
                wait = new Wait { Chef = chef, Sync = sync, Since = Time.unscaledTime };
                s_waits.Add(wait);
                sync.Pause();
            }
            Send(wait);
        }

        private static void Send(Wait wait)
        {
            wait.Asked++;
            wait.AskedAt = Time.unscaledTime;
            SlotSync.AskResync(wait.Chef);
        }

        /// <summary>From the game: resume data arrived for a sync.</summary>
        internal static void Received(ClientWorldObjectSynchroniser sync)
        {
            foreach (Wait wait in s_waits)
                if (wait.Sync == sync) wait.Got++;
        }

        /// <summary>Every frame: resumes each sync whose answers are all in; asks again, or gives up, when none comes.</summary>
        internal static void Tick()
        {
            for (int i = s_waits.Count - 1; i >= 0; i--)
            {
                Wait wait = s_waits[i];
                try
                {
                    if (wait.Sync == null)
                    {
                        s_waits.RemoveAt(i);
                        continue;
                    }
                    bool ready = wait.Sync.IsReadyToResume();
                    float now = Time.unscaledTime;
                    if (ready && wait.Got >= wait.Asked) wait.Sync.Resume();
                    else if (now - wait.Since >= GiveUpSeconds)
                    {
                        Plugin.Log.LogWarning("Không nhận được vị trí của đầu bếp " + wait.Chef + " từ chủ phòng; tiếp tục với vị trí hiện có.");
                        if (ready) wait.Sync.Resume();
                        else if (PausedField != null) PausedField.SetValue(wait.Sync, false);
                    }
                    else
                    {
                        if (now - wait.AskedAt >= RetrySeconds) Send(wait);
                        continue;
                    }
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Không đồng bộ lại được vị trí đầu bếp " + wait.Chef + ": " + error);
                }
                s_waits.RemoveAt(i);
            }
        }
    }

    /// <summary>Counts the resume data each chef's sync gets, for <see cref="Resync"/>.</summary>
    [HarmonyPatch]
    internal static class ResyncReceivedPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ClientWorldObjectSynchroniser), "OnResumeDataReceived");
            // The chef's own override doesn't call the base one.
            yield return AccessTools.Method(typeof(ClientChefSynchroniser), "OnResumeDataReceived");
        }

        private static void Postfix(ClientWorldObjectSynchroniser __instance)
        {
            Resync.Received(__instance);
        }
    }
}
