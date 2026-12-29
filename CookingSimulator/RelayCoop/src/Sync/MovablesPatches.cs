using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    // Every saveable movable registers to the save list in Awake: one hook catches all creations.
    [HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.RegisterToSave))]
    internal static class MovBornPatch
    {
        static void Postfix(ISaveable saveable)
        {
            if (!(saveable is IMovable m) || !Session.Active) return;
            try { Movables.OnBorn(m); } catch (Exception e) { Guard.Report("Movables.OnBorn", e); }
        }
    }

    // ...and unregisters in OnDestroy; Movables checks next frame whether it really died.
    [HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.UnregisterFromSave))]
    internal static class MovGonePatch
    {
        static void Prefix(ISaveable saveable)
        {
            if (!(saveable is IMovable m) || !Session.Active) return;
            try { Movables.OnGone(m); } catch (Exception e) { Guard.Report("Movables.OnGone", e); }
        }
    }

    // Every override but TemporarySpawnpoint calls base, and that one forwards to its parent spot.
    [HarmonyPatch(typeof(SpawnPoint), nameof(SpawnPoint.RegisterMovable))]
    internal static class MovRegisterPatch
    {
        static void Postfix(SpawnPoint __instance, IMovable toRegister, bool copy)
        {
            if (copy || !Session.Active) return;
            try
            {
                // Some code puts things straight into the hand without ActionsManager.Move.
                if (__instance is PlayerHandSpawnPoint) Movables.LocalClaim(toRegister, true);
                Movables.MarkPlaced(toRegister, __instance);
            }
            catch (Exception e) { Guard.Report("Movables.Register", e); }
        }
    }

    [HarmonyPatch]
    internal static class MovUnregisterPatch
    {
        static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(SpawnPoint), nameof(SpawnPoint.UnregisterMovable), new[] { typeof(IMovable), typeof(bool) });

        static void Postfix(IMovable what)
        {
            if (!Session.Active) return;
            try { Movables.MarkPlaced(what, null); } catch (Exception e) { Guard.Report("Movables.Unregister", e); }
        }
    }

    // Every animated pick, drop and put-down goes through Move: the mover takes the object.
    [HarmonyPatch(typeof(ActionsManager), nameof(ActionsManager.Move))]
    internal static class MovMovePatch
    {
        static bool Prefix(IMovable what, SpawnPoint where, OnMoveEndCallback moveSuccessful)
        {
            if (!Session.Active) return true;
            // A remote skewer take-off replays the game's own detach without its animated move (MovablesItems).
            if (Movables.InstantMoves > 0)
            {
                try { moveSuccessful?.Invoke(); } catch (Exception e) { Guard.Report("Movables.InstantMove", e); }
                return false;
            }
            try { Movables.OnLocalMove(what, where); } catch (Exception e) { Guard.Report("Movables.Move", e); }
            return true;
        }
    }

    // Moves into containers skip RegisterMovable, so the move end is reported here.
    [HarmonyPatch]
    internal static class MovMoveEndPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(ActionsManager), "OnMoveEnd");

        static void Postfix(IMovable what, SpawnPoint where)
        {
            if (!Session.Active) return;
            try { Movables.MarkPlaced(what, where); } catch (Exception e) { Guard.Report("Movables.MoveEnd", e); }
        }
    }

    [HarmonyPatch]
    internal static class MovThrowPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var m in typeof(ActionsManager).GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (m.Name == nameof(ActionsManager.Throw)) yield return m;
        }

        static void Postfix(IMovable movable)
        {
            if (!Session.Active) return;
            try { Movables.OnLocalThrow(movable); } catch (Exception e) { Guard.Report("Movables.Throw", e); }
        }
    }

    // Only the owner's simulation may break a plate or bottle; the others get its Destroy.
    [HarmonyPatch(typeof(MovablePhysics), nameof(MovablePhysics.Break))]
    internal static class MovBreakPatch
    {
        static bool Prefix(MovablePhysics __instance)
        {
            if (!Session.Active) return true;
            try { return Movables.AllowBreak(__instance.Movable); }
            catch (Exception e) { Guard.Report("Movables.Break", e); return true; }
        }
    }

    [HarmonyPatch(typeof(ProductPart), nameof(ProductPart.OnVirtualProductSphereHit))]
    internal static class MovPartPourPatch
    {
        static void Postfix(ProductPart __instance, VirtualProductSphereTrigger sphere)
        {
            if (!Session.Active) return;
            try { Movables.OnLocalPour(__instance, sphere); } catch (Exception e) { Guard.Report("Movables.PourPart", e); }
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.OnVirtualProductSphereHit))]
    internal static class MovContainerPourPatch
    {
        static void Postfix(Container __instance, VirtualProductSphereTrigger sphere)
        {
            if (!Session.Active) return;
            try { Movables.OnLocalPour(__instance, sphere); } catch (Exception e) { Guard.Report("Movables.PourContainer", e); }
        }
    }

    // Fluids and loose products added directly (base of every container's add path); Movables keeps only our own context actions.
    [HarmonyPatch(typeof(Container), nameof(Container.AddVirtualProductToContainer))]
    internal static class MovContainerAddPatch
    {
        static void Postfix(Container __instance)
        {
            if (!Session.Active) return;
            try { Movables.OnContentAdded(__instance); } catch (Exception e) { Guard.Report("Movables.AddFluid", e); }
        }
    }

    // Another player's stream is still moving it (their put-down or throw): a grab now would race their move.
    // Only a plain click into the hand: game flows that wait for the pick's callback (cake stack, spatula) or Move an
    // item elsewhere (onto a skewer) lock input first and would hang on a refusal.
    [HarmonyPatch]
    internal static class MovPickPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(ActionsManager), nameof(ActionsManager.Pick),
            new[] { typeof(IMovable), typeof(OnMoveEndCallback), typeof(SpawnPoint), typeof(bool), typeof(bool) });

        static bool Prefix(IMovable movable, OnMoveEndCallback onPickEnd, SpawnPoint customWhere, ref bool __result)
        {
            if (!Session.Active || onPickEnd != null || customWhere != null) return true;
            // ...or another player is in a mode on it or on what it sits in (cutting on that board, ladling from that pot).
            try { if (Movables.IsRemoteDriven(movable) || Movables.BusyElsewhere(movable, false)) { __result = false; return false; } }
            catch (Exception e) { Guard.Report("Movables.Pick", e); }
            return true;
        }
    }

    [HarmonyPatch(typeof(InfiniteProduct), nameof(InfiniteProduct.StartAdd))]
    internal static class MovTiltPourPatch
    {
        static bool Prefix(InfiniteProduct __instance)
        {
            if (!Session.Active) return true;
            try { return Movables.MayPour(__instance); }
            catch (Exception e) { Guard.Report("Movables.TiltPour", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.MovableDetached))]
    internal static class MovDetachedPatch
    {
        static void Postfix(IMovable movable, bool __result)
        {
            if (!__result || !Session.Active) return;
            try { Movables.OnDetached(movable); } catch (Exception e) { Guard.Report("Movables.Detached", e); }
        }
    }

    // Runs in every kitchen load, in a session or not: hosting can start later in the same kitchen.
    [HarmonyPatch(typeof(KitchenServices), nameof(KitchenServices.HandleKitchenSceneLoaded))]
    internal static class MovSceneLoadedPatch
    {
        static void Postfix()
        {
            Guard.Run("Movables.SceneIds", Movables.RecordSceneIds);
            Guard.Run("Movables.StaleMode", Movables.ClearStaleMode);
        }
    }

    // Hit effects (breakups, spills, breaking) run on the owner only; a driven copy would repeat them.
    [HarmonyPatch]
    internal static class MovCollisionPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(MovablePhysics), "OnCollisionEnter");

        static bool Prefix(MovablePhysics __instance, Collision collision)
        {
            if (!Session.Active) return true;
            try
            {
                Movables.OnContact(__instance.Movable, collision.gameObject);
                return Movables.AllowBreak(__instance.Movable);
            }
            catch (Exception e) { Guard.Report("Movables.Collision", e); return true; }
        }
    }

    // A container put down here that was picked up elsewhere (another player carried it) never cloned its
    // colliders here, and the game's drop clean-up throws on its first line, so its contents were never let go.
    // That line only unhooks the trigger from the cloned colliders: hide the trigger for it and run the rest.
    [HarmonyPatch(typeof(Container), nameof(Container.SetDefaultColliders))]
    internal static class ContainerDropEndPatch
    {
        static void Prefix(Container __instance, GameObject ___clonedColliders, out ContainsTrigger __state)
        {
            __state = ___clonedColliders == null ? __instance.ContainsTrigger : null;
            if (__state != null) __instance.ContainsTrigger = null;
        }
        static void Finalizer(Container __instance, ContainsTrigger __state) { if (__state != null) __instance.ContainsTrigger = __state; }
    }

    // Walking into an item pushes it (the game adds a push force there, on the same terms): that item is ours to take over.
    // A dummy whose prefab lists its BurnPart first (asset 10 in the Skyscraper kitchen): the factory hands back the
    // BurnPart, so the load gives the saved id to it and the dummy itself takes a new id, different in every game.
    // Others then can't take it ("Lost 10(Clone)"). Hand back the saved movable, as the save meant.
    [HarmonyPatch(typeof(DummySave), nameof(DummySave.AfterLoadMovable))]
    internal static class DummyLoadPatch
    {
        static void Postfix(ref IMovable __result)
        {
            if (!(__result is Component c) || c == null || __result is ISaveable) return;
            foreach (var m in c.GetComponents<IMovable>())
                if (m is ISaveable) { __result = m; return; }
        }
    }

    // A pack (eggs, buns) hides a random piece for each one taken: in a session every game hides the last one
    // instead, so the same pieces are left everywhere (the list comes from the same prefab).
    [HarmonyPatch(typeof(InfiniteSpawnProduct), "DestroySpawn")]
    internal static class PackPiecePatch
    {
        static bool Prefix(InfiniteSpawnProduct __instance)
        {
            var list = __instance.objectsTodestroyWhenSpawned;
            if (!Session.Active || list == null || list.Count == 0) return true;
            var piece = list[list.Count - 1];
            list.RemoveAt(list.Count - 1);
            if (piece != null) UnityEngine.Object.Destroy(piece);
            return false;
        }
    }

    [HarmonyPatch(typeof(Player), "OnControllerColliderHit")]
    internal static class MovPlayerHitPatch
    {
        static void Postfix(ControllerColliderHit hit, CollisionFlags ___m_CollisionFlags)
        {
            var rb = Session.Active && hit != null && hit.collider != null ? hit.collider.attachedRigidbody : null;
            if (rb == null || rb.isKinematic || ___m_CollisionFlags == CollisionFlags.Below) return;
            try { Movables.OnLocalPush(rb.gameObject); }
            catch (Exception e) { Guard.Report("Movables.PlayerHit", e); }
        }
    }

    // The Chaos Tool's shockwave and gravity shot push items without touching them.
    [HarmonyPatch(typeof(CS.ChaosTool.ShockwaveChaosToolMode), "ProcessColliders")]
    internal static class MovShockwavePatch
    {
        static void Prefix(HashSet<Collider> ___collidersToProcess)
        {
            if (!Session.Active || ___collidersToProcess == null) return;
            try { foreach (var c in ___collidersToProcess) if (c != null) Movables.OnLocalPush(c.gameObject); }
            catch (Exception e) { Guard.Report("Movables.Shockwave", e); }
        }
    }

    [HarmonyPatch(typeof(CS.ChaosTool.ChaosToolGravityMode), nameof(CS.ChaosTool.ChaosToolGravityMode.HandleOnTargetReached))]
    internal static class MovGravityShotPatch
    {
        static void Postfix(Clickable clickable)
        {
            if (!Session.Active || clickable == null) return;
            try { Movables.OnLocalPush(clickable.gameObject); }
            catch (Exception e) { Guard.Report("Movables.GravityShot", e); }
        }
    }
}

