using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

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
        static void Prefix(IMovable what, SpawnPoint where)
        {
            if (!Session.Active) return;
            try { Movables.OnLocalMove(what, where); } catch (Exception e) { Guard.Report("Movables.Move", e); }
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

    // Hit effects (breakups, spills, breaking) run on the owner only; a driven copy would repeat them.
    [HarmonyPatch]
    internal static class MovCollisionPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(MovablePhysics), "OnCollisionEnter");

        static bool Prefix(MovablePhysics __instance)
        {
            if (!Session.Active) return true;
            try { return Movables.AllowBreak(__instance.Movable); }
            catch (Exception e) { Guard.Report("Movables.Collision", e); return true; }
        }
    }
}
