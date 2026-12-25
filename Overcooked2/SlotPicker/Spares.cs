using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SlotPicker
{
    /// <summary>
    /// The kitchen's placed chefs nobody plays. The game destroys them as the level loads; on a co-op level they are
    /// kept instead, hidden, out of the game's list of chefs and with no pad behind them, until the spot screen is over,
    /// so a player added on the screen (a Chef Bots bot) can be given one with no reload. Every PC keeps them the same
    /// way, so a chef the host hands out exists everywhere; each PC shows it once its list of players says who has it.
    /// </summary>
    internal static class Spares
    {
        private sealed class Spare
        {
            public PlayerIDProvider Provider;
            public uint Entity;
            public string Tag;
            public bool Kinematic;
            public bool Taken;
            // In play: a player in this PC's list has it (hidden again if that player leaves).
            public bool Shown;
            // Its player number while kept.
            public PlayerInputLookup.Player Id;
            public readonly List<Collider> Colliders = new List<Collider>();
        }

        private static readonly List<Spare> s_spares = new List<Spare>();

        /// <summary>From the game, once every player has their chefs and before the rest are destroyed.</summary>
        internal static void Keep()
        {
            s_spares.RemoveAll(delegate(Spare s) { return s.Provider == null; });   // the last level's
            if (!Plugin.Enabled.Value || Spots.All.Count == 0 || Spots.IsVersus) return;
            var played = new HashSet<uint>();
            FastList<User> users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++)
            {
                played.Add(users._items[i].EntityID);
                played.Add(users._items[i].Entity2ID);
            }
            var spares = new List<PlayerIDProvider>();
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerIDProvider provider = all._items[i];
                uint entity = provider != null && provider.GetComponent<PlayerControls>() != null ? Spots.EntityOf(provider.gameObject) : 0;
                if (entity != 0 && !played.Contains(entity) && Spots.ByEntity(entity) != null) spares.Add(provider);
            }
            // The host (or offline) is where a bot would drive one: a player number of this PC's that no pad has
            // (Eight on), as a bot's chef has when the game sets chefs up next; elsewhere none (another PC's chef).
            bool host = !SlotSync.IsGuest();
            KitchenBootstrapManager bootstrap = GameUtils.RequestManager<KitchenBootstrapManager>();
            for (int i = 0; i < spares.Count; i++)
            {
                // Out of the list the game destroys from (and other mods find chefs in); in no chef-switching set.
                all.Remove(spares[i]);
                spares[i].OverridePlayerId(host ? (PlayerInputLookup.Player)((int)PlayerInputLookup.Player.Eight + i) : PlayerInputLookup.Player.Count);
                // Dressed now, as the game dresses players' chefs here: the model is built before the chef's parts
                // (its hands) are looked up as the level starts, so a later change of look only swaps head and colour.
                ChefMeshReplacer mesh = spares[i].GetComponentInChildren<ChefMeshReplacer>(true);
                GameSession.SelectedChefData look = bootstrap != null ? bootstrap.GetDefaultChef(users.Count + i) : null;
                if (mesh != null && look != null) mesh.SetChefData(look, true);
                BindHat(spares[i], null);
                s_spares.Add(Hide(spares[i]));
            }
            if (spares.Count > 0) Plugin.Log.LogInfo("Giữ " + spares.Count + " đầu bếp không ai chơi (ẩn) tới hết màn chọn chỗ.");
        }

        /// <summary>A kept chef nobody has been given yet (marked as given); 0: none.</summary>
        internal static uint Take()
        {
            Spare spare = Next();
            if (spare == null) return 0;
            spare.Taken = true;
            if (spare == s_preview) s_preview = null;   // shown for good once its player is in the list (Tick)
            return spare.Entity;
        }

        private static Spare Next()
        {
            foreach (Spare spare in s_spares)
                if (spare.Provider != null && !spare.Taken && !spare.Shown) return spare;
            return null;
        }

        private static Spare s_preview;
        private static int s_previewSpot;

        /// <summary>
        /// While a bot is being placed: the chef it would get (the next <see cref="Take"/>) stands on that spot, seen but
        /// not there yet (no collisions, no player), so the host sees the bot before adding it. Null: hidden again.
        /// </summary>
        internal static void Preview(Spot spot)
        {
            Spare next = spot != null ? Next() : null;
            if (s_preview != next) s_preview = null;
            if (next == null) return;
            if (s_preview != next || s_previewSpot != spot.Number)
            {
                Spots.Move(next.Provider.gameObject, spot);
                s_previewSpot = spot.Number;
            }
            s_preview = next;
        }

        // --- not drawn ---------------------------------------------------------------------------------------
        // A kept chef is left as the game has it (its scripts switch its parts on and off: its hands, the tool in
        // them, its hat), and only switched off while each camera draws, then back as it was.

        private static readonly List<Renderer> s_off = new List<Renderer>();
        private static readonly List<Renderer> s_parts = new List<Renderer>();
        private static bool s_hooked;

        private static void Hook()
        {
            if (s_hooked) return;
            s_hooked = true;
            Camera.onPreCull += BeforeDraw;
            Camera.onPostRender += AfterDraw;
        }

        private static void BeforeDraw(Camera camera)
        {
            AfterDraw(camera);   // a camera that culled and never drew
            for (int i = 0; i < s_spares.Count; i++)
            {
                Spare spare = s_spares[i];
                if (spare.Provider == null || spare.Shown || spare == s_preview) continue;
                spare.Provider.GetComponentsInChildren(false, s_parts);
                foreach (Renderer part in s_parts)
                    if (part.enabled)
                    {
                        part.enabled = false;
                        s_off.Add(part);
                    }
            }
        }

        private static void AfterDraw(Camera camera)
        {
            if (s_off.Count == 0) return;
            foreach (Renderer part in s_off)
                if (part != null) part.enabled = true;
            s_off.Clear();
        }

        /// <summary>A chef from <see cref="Take"/> that nobody was given after all, or one whose bot was taken out. After a
        /// restart that bot's chef is one the game gave it: from now on it is kept too, and Tick hides it.</summary>
        internal static void Return(uint entity)
        {
            Spare known = s_spares.Find(delegate(Spare s) { return s.Entity == entity; });
            if (known != null)
            {
                known.Taken = false;
                return;
            }
            GameObject chef = entity != 0 ? Spots.Chef(entity) : null;
            PlayerIDProvider provider = chef != null ? chef.GetComponent<PlayerIDProvider>() : null;
            if (provider == null) return;
            Hook();
            s_spares.Add(new Spare
            {
                Provider = provider, Entity = entity, Tag = chef.tag, Shown = true,
                Id = SlotSync.IsGuest() ? PlayerInputLookup.Player.Count : (PlayerInputLookup.Player)((int)PlayerInputLookup.Player.Eight + s_spares.Count)
            });
        }

        internal static int Free
        {
            get { return s_spares.FindAll(delegate(Spare s) { return s.Provider != null && !s.Taken && !s.Shown; }).Count; }
        }

        private static readonly MethodInfo DiyBind = AccessTools.Method("OC2DIYChef.PlayerHats:Bind");

        /// <summary>DIYChef: whose hat this chef wears. It binds only the chefs players have as the level loads; one it doesn't know
        /// gets the hat of each PC's own prefer.txt. Kept chefs are bound to nobody first, so it notes the level's own hat.</summary>
        private static void BindHat(PlayerIDProvider chef, User owner)
        {
            if (DiyBind != null) DiyBind.Invoke(null, new object[] { chef.gameObject, owner, false });
        }

        private static readonly MethodInfo BodyColour = AccessTools.Method(typeof(ChefMeshReplacer), "AssignBodyColour");

        /// <summary>
        /// The new owner's head and colour on a chef already built (a new model now would leave the parts the game
        /// looked up at the level's start, its hands among them, pointing at the old one). A look from another model
        /// stays as it is.
        /// </summary>
        private static void Dress(ChefMeshReplacer mesh, GameSession.SelectedChefData look)
        {
            GameSession.SelectedChefData now = mesh != null ? mesh.GetChefData() : null;
            if (now == null || look == null || look.Character == null || now.Character == null || look.Character.ModelPrefab != now.Character.ModelPrefab) return;
            mesh.SetChefData(look, false);
            if (BodyColour != null && mesh.ChefModel != null) BodyColour.Invoke(mesh, new object[] { mesh.ChefModel, look });
        }

        /// <summary>Every frame: a kept chef that a player in this PC's list now has comes back, in that player's look;
        /// one whose player left again (a bot taken out on the spot screen) is kept again, hidden.</summary>
        internal static void Tick()
        {
            for (int i = s_spares.Count - 1; i >= 0; i--)
            {
                Spare spare = s_spares[i];
                if (spare.Provider == null)
                {
                    s_spares.RemoveAt(i);
                    continue;
                }
                User owner = OwnerOf(spare.Entity);
                if ((owner != null) == spare.Shown) continue;
                spare.Shown = owner != null;
                try
                {
                    if (owner != null)
                    {
                        Show(spare);
                        PlayerIDProvider.s_AllProviders.Add(spare.Provider);
                        BindHat(spare.Provider, owner);
                        Dress(spare.Provider.GetComponentInChildren<ChefMeshReplacer>(true), owner.SelectedChefData);
                        Plugin.Log.LogInfo("Đầu bếp " + spare.Entity + " giờ là của " + owner.DisplayName + ".");
                    }
                    else
                    {
                        PlayerIDProvider.s_AllProviders.Remove(spare.Provider);
                        spare.Provider.OverridePlayerId(spare.Id);
                        Conceal(spare);
                        Plugin.Log.LogInfo("Đầu bếp " + spare.Entity + " lại không ai chơi (ẩn).");
                    }
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Không đổi được đầu bếp " + spare.Entity + ": " + error);
                }
            }
        }

        /// <summary>
        /// The spot screen is over: the kept chefs nobody was given are destroyed, as the game would have done, except
        /// those in <paramref name="keep"/> (given on the host, the one deciding, but not yet in this PC's list).
        /// </summary>
        internal static void Release(ICollection<uint> keep)
        {
            s_preview = null;
            Tick();
            int destroyed = 0;
            for (int i = s_spares.Count - 1; i >= 0; i--)
            {
                Spare spare = s_spares[i];
                if (spare.Provider != null && !spare.Shown && keep != null && keep.Contains(spare.Entity)) continue;
                s_spares.RemoveAt(i);
                if (spare.Provider == null || spare.Shown) continue;   // a player's now
                EntitySerialisationRegistry.UnregisterObject(spare.Provider.gameObject);
                Object.Destroy(spare.Provider.gameObject);
                destroyed++;
            }
            if (destroyed > 0) Plugin.Log.LogInfo("Bỏ " + destroyed + " đầu bếp không ai chơi.");
        }

        private static User OwnerOf(uint entity)
        {
            FastList<User> users = ClientUserSystem.m_Users;
            for (int i = 0; i < users.Count; i++)
                if (users._items[i].EntityID == entity || users._items[i].Entity2ID == entity) return users._items[i];
            return null;
        }

        private static Spare Hide(PlayerIDProvider provider)
        {
            GameObject chef = provider.gameObject;
            var spare = new Spare { Provider = provider, Entity = Spots.EntityOf(chef), Tag = chef.tag, Id = provider.GetID() };
            Rigidbody body = chef.GetComponent<Rigidbody>();
            if (body != null) spare.Kinematic = body.isKinematic;
            Hook();   // not drawn from now on
            Conceal(spare);
            return spare;
        }

        /// <summary>Out of play: not found as a chef, nothing touches it, physics doesn't move it.</summary>
        private static void Conceal(Spare spare)
        {
            GameObject chef = spare.Provider.gameObject;
            chef.tag = "Untagged";   // the game finds chefs by the Player tag too
            spare.Colliders.Clear();
            foreach (Collider collider in chef.GetComponentsInChildren<Collider>())
                if (collider.enabled)
                {
                    collider.enabled = false;
                    spare.Colliders.Add(collider);
                }
            Rigidbody body = chef.GetComponent<Rigidbody>();
            if (body != null && !Refreeze(body, true)) body.isKinematic = true;
        }

        private static void Show(Spare spare)
        {
            GameObject chef = spare.Provider.gameObject;
            chef.tag = spare.Tag;
            foreach (Collider collider in spare.Colliders)
                if (collider != null) collider.enabled = true;
            Rigidbody body = chef.GetComponent<Rigidbody>();
            if (body == null) return;
            // Another PC's chef is moved by what that PC sends, never by physics here (as the game sets it up).
            bool kinematic = spare.Provider.IsLocallyControlled() ? spare.Kinematic : true;
            // The spot screen pauses the kitchen, and the game's pause freezes every body and puts back, at the end,
            // what each was then: this one's "hidden" kinematic, which would leave the bot pushing a body that never
            // moves. While frozen, what it gets back at the end is changed instead.
            if (!Refreeze(body, kinematic)) body.isKinematic = kinematic;
        }

        private static readonly FieldInfo FrozenList = AccessTools.Field(typeof(TimeManager), "m_frozenPhysics");
        private static readonly Type FrozenType = AccessTools.Inner(typeof(TimeManager), "FrozenPhysicsData");
        private static readonly FieldInfo FrozenBody = FrozenType != null ? AccessTools.Field(FrozenType, "m_frozenBody") : null;
        private static readonly FieldInfo FrozenKinematic = FrozenType != null ? AccessTools.Field(FrozenType, "m_isKinematic") : null;

        /// <summary>The body is frozen by a pause: it gets <paramref name="kinematic"/> back when the pause ends. False: not frozen.</summary>
        private static bool Refreeze(Rigidbody body, bool kinematic)
        {
            TimeManager time = GameUtils.RequestManager<TimeManager>();
            IList frozen = time != null && FrozenList != null && FrozenBody != null && FrozenKinematic != null ? FrozenList.GetValue(time) as IList : null;
            bool found = false;
            for (int i = 0; frozen != null && i < frozen.Count; i++)
                if (frozen[i] != null && (Rigidbody)FrozenBody.GetValue(frozen[i]) == body)
                {
                    FrozenKinematic.SetValue(frozen[i], kinematic);
                    found = true;
                }
            return found;
        }
    }
}
