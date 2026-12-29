using System;
using System.Collections.Generic;
using System.Reflection;
using BC.GamingPlatforms;
using CS.ChaosTool;
using DarkTonic.MasterAudio;
using HarmonyLib;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    internal static class PhysMsg
    {
        public const Msg Gravity = (Msg)100;    // any -> all: Sandbox gravity off (true) or back on
        public const Msg Explode = (Msg)101;    // the explosive's owner -> all: it went off here (id, pose)
        public const Msg Ignite = (Msg)102;     // the lighter -> all: a firecracker's fuse is lit (id, explodes on impact)
        public const Msg Break = (Msg)103;      // the breaker -> all: a plate or bottle shattered (id, strength, kind, sound)
        public const Msg ChaosLock = (Msg)104;  // client -> host: Chaos Tool combat mode accepted, saving is off
        public const Msg ChaosFx = (Msg)105;    // any -> all: Chaos Tool mode shown (kind 0) or shot fired (kind 1)
        public const Msg Scale = (Msg)106;      // the scaler -> all: Chaos Tool scaled objects [id, localScale]...
        public const Msg Torch = (Msg)107;      // any -> all: a blowtorch's flame on or off
    }

    // Physics toys and their effects: Sandbox no-gravity, explosions and firecrackers, shattering plates and
    // bottles, the Chaos Tool (save lock, scale, shots, mode display, DLC mismatch) and the blowtorch flame.
    public class PhysicsFx : Module
    {
        private static readonly Action<PhysicManager> GravityOff = AccessTools.MethodDelegate<Action<PhysicManager>>(AccessTools.Method(typeof(PhysicManager), "TurnGravityOff"));
        private static readonly Action<PhysicManager, bool> GravityOn = AccessTools.MethodDelegate<Action<PhysicManager, bool>>(AccessTools.Method(typeof(PhysicManager), "TurnGravityOn"));
        private static readonly Action<Blowtorch> TorchOn = AccessTools.MethodDelegate<Action<Blowtorch>>(AccessTools.Method(typeof(Blowtorch), "TurnOn"));
        private static readonly Action<Blowtorch> TorchOff = AccessTools.MethodDelegate<Action<Blowtorch>>(AccessTools.Method(typeof(Blowtorch), "TurnOff"));
        internal static readonly AccessTools.FieldRef<Firecracker, bool> CanExplode = AccessTools.FieldRefAccess<Firecracker, bool>("canExplode");
        private static readonly AccessTools.FieldRef<ChaosToolVisuals, List<Renderer>> Lights = AccessTools.FieldRefAccess<ChaosToolVisuals, List<Renderer>>("lightRenderer");
        private static readonly AccessTools.FieldRef<ChaosToolVisuals, Renderer> Screen = AccessTools.FieldRefAccess<ChaosToolVisuals, Renderer>("screenRenderer");

        private static readonly HashSet<IMovable> scaled = new HashSet<IMovable>();
        private static readonly List<Firecracker> lit = new List<Firecracker>();
        internal static readonly HashSet<Firecracker> CollideArmed = new HashSet<Firecracker>();
        private static readonly List<Writer> breaks = new List<Writer>();
        private static bool lockSent;
        internal static bool ExplodeApplying;
        // What remote messages did here, for the physics check.
        internal static readonly HashSet<int> RemoteExplosions = new HashSet<int>(), RemoteShots = new HashSet<int>(), RemoteModes = new HashSet<int>();
        internal static readonly List<int> LastShards = new List<int>();

        internal static bool Live => Session.Active && Session.WorldReady && !Session.ApplyingRemote;
        private static int Local => Session.LocalSlot;

        public override void Init()
        {
            Session.On(PhysMsg.Gravity, OnGravity);
            Session.On(PhysMsg.Explode, OnExplode);
            Session.On(PhysMsg.Ignite, OnIgnite);
            Session.On(PhysMsg.Break, OnBreak);
            Session.On(PhysMsg.ChaosLock, OnChaosLock);
            Session.On(PhysMsg.ChaosFx, OnChaosFx);
            Session.On(PhysMsg.Scale, OnScale);
            Session.On(PhysMsg.Torch, OnTorch);
            Session.WorldEntered += Clear;
            Session.WorldExited += Clear;
            Session.Ended += _ => Clear();
            Session.NetTick += OnNetTick;
            Session.PlayerReady += p => Guard.Run("PhysicsFx.SendFull", () => SendFull(p));
        }

        private static void Clear()
        {
            scaled.Clear(); lit.Clear(); CollideArmed.Clear(); breaks.Clear(); lockSent = false;
        }

        // After Movables.Update (modules run by name): a firecracker lit as it was made has had its Spawn sent by now.
        public override void Update()
        {
            if (lit.Count == 0) return;
            if (!Session.Active || !Session.WorldReady) { lit.Clear(); return; }
            for (int i = lit.Count - 1; i >= 0; i--)
            {
                var f = lit[i];
                if (f != null && Movables.SharedOwner(f) < 0 && Movables.BornPending(f)) continue;
                lit.RemoveAt(i);
                if (f != null && Movables.SharedOwner(f) >= 0)
                    Session.SendAll(Wire.Begin(PhysMsg.Ignite).Int(f.GlobalId).Bool(CollideArmed.Contains(f)));
            }
        }

        // After Movables.LateUpdate: the Places of a broken plate's freed contents go out before the break.
        public override void LateUpdate()
        {
            if (breaks.Count == 0) return;
            if (Session.Active && Session.WorldReady) foreach (var w in breaks) Session.SendAll(w);
            breaks.Clear();
        }

        private static void OnNetTick()
        {
            if (scaled.Count > 0)
            {
                var w = Wire.Begin(PhysMsg.Scale);
                int n = 0;
                foreach (var m in scaled)
                    if (m is UnityEngine.Object o && o != null && m.PhysicsController != null && Movables.SharedOwner(m) >= 0) n++;
                w.Short((short)n);
                foreach (var m in scaled)
                    if (m is UnityEngine.Object o && o != null && m.PhysicsController != null && Movables.SharedOwner(m) >= 0)
                        w.Int(m.GlobalId).Vec3(m.PhysicsController.transform.localScale);
                scaled.Clear();
                if (n > 0) Session.SendAll(w);
            }
            // The host owns the saves: a client's combat mode keeps the host from saving the wreck, as in single player.
            if (!ChaosTool.Active) lockSent = false;
            else if (Session.IsClient && !lockSent) { lockSent = true; Session.SendToHost(Wire.Begin(PhysMsg.ChaosLock)); }
        }

        // Neither gravity nor a lit torch is in the save.
        private static void SendFull(Peer p)
        {
            var pm = Singleton<PhysicManager>.Me;
            if (pm != null && pm.GravityState == GravityState.NoGravity) Session.SendTo(p.Slot, Wire.Begin(PhysMsg.Gravity).Bool(true));
            foreach (var b in UnityEngine.Object.FindObjectsByType<Blowtorch>(FindObjectsSortMode.None))
                if (b.IsActive) Session.SendTo(p.Slot, Wire.Begin(PhysMsg.Torch).Int(b.GlobalId).Bool(true));
        }

        private static bool Finite(Vector3 v) => !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);

        // ------------------------------------------------------------------ apply

        private static void OnGravity(Reader r)
        {
            bool off = r.Bool();
            var pm = Singleton<PhysicManager>.Me;
            var gm = Singleton<GameManager>.Me;
            if (pm == null || gm == null || (gm.GameState & GameState.Shelter) != 0) return;
            if ((pm.GravityState == GravityState.NoGravity) == off) return;
            if (off) GravityOff(pm); else GravityOn(pm, false);
        }

        private static void OnExplode(Reader r)
        {
            int id = r.Int();
            var pos = r.Vec3();
            var rot = r.Quat();
            if (Finite(pos) && Finite(new Vector3(rot.x, rot.y, rot.z)) && !float.IsNaN(rot.w) && Movables.ApplyExplode(id, pos, rot)) RemoteExplosions.Add(id);
        }

        private static void OnIgnite(Reader r)
        {
            int id = r.Int();
            bool onImpact = r.Bool();
            if (!(Movables.Find(id) is Firecracker f)) return;
            if (CanExplode(f)) f.InitExplosion();
            // Each call adds another handler.
            if (onImpact && CollideArmed.Add(f)) f.SetExplodeOnCollision(true);
        }

        private static void OnBreak(Reader r)
        {
            int id = r.Int();
            float strength = r.Float();
            r.Byte();   // kind (plate, bottle, other), for logs: the host goes by its own copy
            string sound = r.Str();
            if (float.IsNaN(strength) || float.IsInfinity(strength)) return;
            strength = Mathf.Clamp(strength, 0f, 50f);
            if (sound.Length > 64) sound = "";
            // The day's broken plate and bottle counts reach the host through DayEnd's counters, not here.
            Movables.ApplyBreak(id, strength, sound, r.Origin);
        }

        private static void OnChaosLock(Reader r)
        {
            if (!Session.IsHost || ChaosTool.Active) return;
            ChaosTool.Active = true;
            Log.Info($"{Session.NameOf(r.Origin)} turned on the Chaos Tool's combat mode: saving is off until the kitchen is left");
        }

        private static void OnChaosFx(Reader r)
        {
            int id = r.Int();
            byte kind = r.Byte();
            int idx = r.Byte();
            var hit = r.Vec3();
            if (!(Movables.Find(id) is ChaosTool tool)) return;
            if (kind == 0)
            {
                // Not ChaosToolVisuals' own handler: it flashes the mode name on our HUD and turns our hand.
                if (idx >= tool.AvailableModesCount) return;
                var mode = tool.AvailableModes[idx];
                var vis = tool.Visuals != null ? tool.Visuals : tool.GetComponentInChildren<ChaosToolVisuals>(true);
                if (mode == null || vis == null) return;
                foreach (var l in Lights(vis)) if (l != null) l.material.SetColor("_EmissionColor", mode.LightColor);
                if (Screen(vis) != null) Screen(vis).material.SetTexture("_EmissionMap", mode.ScreenTexture);
                RemoteModes.Add(id);
            }
            else if (kind == 1 && Finite(hit))
            {
                var modes = tool.GetComponentsInChildren<BulletChaosToolMode>(true);
                if (idx >= modes.Length) return;
                // The point overload only flies a bullet and plays the hit; the shot's effect arrives on its own.
                modes[idx].HandleLeftClick(hit);
                RemoteShots.Add(id);
            }
        }

        private static void OnScale(Reader r)
        {
            int n = r.Short();
            for (int i = 0; i < n; i++)
            {
                int id = r.Int();
                var s = r.Vec3();
                if (!Finite(s) || Mathf.Abs(s.x) < 1e-3f || Mathf.Abs(s.y) < 1e-3f || Mathf.Abs(s.z) < 1e-3f || s.sqrMagnitude > 1e6f) continue;
                var m = Movables.Find(id);
                if (m?.PhysicsController != null) m.PhysicsController.transform.localScale = s;
            }
        }

        private static void OnTorch(Reader r)
        {
            int id = r.Int();
            bool on = r.Bool();
            if (!(Movables.Find(id) is Blowtorch b) || b.IsActive == on) return;
            if (on) TorchOn(b); else TorchOff(b);
        }

        // ------------------------------------------------------------------ hook entry points

        internal static void OnGravityChanged(PhysicManager pm) =>
            Session.SendAll(Wire.Begin(PhysMsg.Gravity).Bool(pm.GravityState == GravityState.NoGravity));

        // Only the owner's explosion is real: it blasts, then tells everyone. Another copy (its own fuse, a heated copy
        // crossing the limit from a relayed temperature) stays quiet and waits for that.
        internal static bool MayExplode(IMovable m)
        {
            if (ExplodeApplying || !Session.WorldReady) return true;
            if (Movables.Applying) return false;   // a side effect of applying someone else's state
            int owner = Movables.SharedOwner(m);
            return owner < 0 || owner == Local;
        }

        internal static void OnExploding(Explosive e, IMovable m)
        {
            if (ExplodeApplying || m == null || Movables.SharedOwner(m) != Local) return;
            var tr = m.gameObject.transform;
            Session.SendAll(Wire.Begin(PhysMsg.Explode).Int(m.GlobalId).Vec3(tr.position).Quat(tr.rotation));
        }

        internal static void OnLit(Firecracker f)
        {
            if (Live && !Movables.Applying && !lit.Contains(f)) lit.Add(f);
        }

        internal static void QueueBreak(IMovable m, float strength, string sound)
        {
            byte kind = (byte)(m is Container ? 0 : m is InfiniteFluidProduct ? 1 : 2);
            breaks.Add(Wire.Begin(PhysMsg.Break).Int(m.GlobalId).Float(strength).Byte(kind).Str(sound ?? ""));
        }

        internal static void OnScaled(IMovable m)
        {
            if (!Live || Movables.Applying || m == null) return;
            if (scaled.Add(m)) Movables.LocalClaim(m, false);
        }

        internal static void OnChaosMode(ChaosTool tool) =>
            Session.SendAll(Wire.Begin(PhysMsg.ChaosFx).Int(tool.GlobalId).Byte(0).Byte((byte)tool.CurrentModeIndex).Vec3(Vector3.zero));

        internal static void OnChaosShot(BulletChaosToolMode mode, Vector3 hit)
        {
            var tool = mode.GetComponentInParent<ChaosTool>(true);
            int idx = tool != null ? Array.IndexOf(tool.GetComponentsInChildren<BulletChaosToolMode>(true), mode) : -1;
            if (idx >= 0) Session.SendAll(Wire.Begin(PhysMsg.ChaosFx).Int(tool.GlobalId).Byte(1).Byte((byte)idx).Vec3(hit));
        }

        // ------------------------------------------------------------------ patches

        [HarmonyPatch(typeof(PhysicManager), "ChangeGravity")]
        private static class GravityPatch
        {
            // Only the key press: ReInit and scene loads change it with instant on every machine by themselves.
            static void Postfix(PhysicManager __instance, bool instant)
            {
                if (instant || !Live) return;
                try { OnGravityChanged(__instance); } catch (Exception e) { Guard.Report("PhysicsFx.Gravity", e); }
            }
        }

        [HarmonyPatch(typeof(Explosive), nameof(Explosive.Explode))]
        private static class ExplodePatch
        {
            static bool Prefix(Explosive __instance)
            {
                if (!Session.Active) return true;
                try
                {
                    var m = __instance.GetComponentInParent<IMovable>();
                    if (!MayExplode(m)) return false;
                    if (Traverse.Create(__instance).Field("_fireData").GetValue() != null) OnExploding(__instance, m);
                    return true;
                }
                catch (Exception e) { Guard.Report("PhysicsFx.Explode", e); return true; }
            }
        }

        // A shot (Shelter rifle) sets it off in the shooter's game only: take it first, or MayExplode stops the blast everywhere.
        [HarmonyPatch(typeof(ExplosiveShootableComponent), nameof(ExplosiveShootableComponent.GetShot))]
        private static class ShotExplodePatch
        {
            static void Prefix(ExplosiveShootableComponent __instance)
            {
                if (!Session.Active || Session.ApplyingRemote) return;
                try { Movables.LocalClaim(__instance.GetComponentInParent<IMovable>(), false); }
                catch (Exception e) { Guard.Report("PhysicsFx.Shot", e); }
            }
        }

        // Its own Explode also detaches it from a container and stops every fuse sound: only where the blast is real.
        [HarmonyPatch(typeof(Firecracker), nameof(Firecracker.Explode))]
        private static class FirecrackerExplodePatch
        {
            static bool Prefix(Firecracker __instance)
            {
                if (!Session.Active) return true;
                try { return MayExplode(__instance); }
                catch (Exception e) { Guard.Report("PhysicsFx.Firecracker", e); return true; }
            }
        }

        [HarmonyPatch(typeof(Firecracker), nameof(Firecracker.InitExplosion))]
        private static class IgnitePatch
        {
            static void Postfix(Firecracker __instance)
            {
                if (!Session.Active) return;
                try { OnLit(__instance); } catch (Exception e) { Guard.Report("PhysicsFx.Ignite", e); }
            }
        }

        [HarmonyPatch(typeof(Firecracker), nameof(Firecracker.SetExplodeOnCollision))]
        private static class ImpactPatch
        {
            static void Postfix(Firecracker __instance, bool explodeOnCollision)
            {
                if (Session.Active && explodeOnCollision) CollideArmed.Add(__instance);
            }
        }

        // Firecrackers and blowtorches never register for the save, so the born hook misses them when made at runtime
        // (bought, or shot from the Chaos Tool).
        [HarmonyPatch(typeof(Tool), nameof(Tool.GetInstance))]
        private static class ToolBornPatch
        {
            static void Postfix(Tool __result)
            {
                if (!Session.Active || !(__result is Firecracker || __result is Blowtorch)) return;
                try { Movables.OnBorn((IMovable)__result); } catch (Exception e) { Guard.Report("PhysicsFx.ToolBorn", e); }
            }
        }

        [HarmonyPatch(typeof(MovablePhysics), nameof(MovablePhysics.Break))]
        private static class BreakSoundPatch
        {
            internal static string Sound;
            static void Prefix(string breakSound) => Sound = breakSound;
            static void Postfix() => Sound = null;
        }

        // Reached only by a break the game counted (after the unbreakable-plates perk check).
        [HarmonyPatch(typeof(FracturedObjectsService), nameof(FracturedObjectsService.SetFracturedObject))]
        private static class ShatterPatch
        {
            static void Prefix(GameObject fracturedObject, GameObject parentObject, out FracturedDummyMovable[] __state)
            {
                __state = null;
                if (!Session.Active || fracturedObject == null || parentObject == null || fracturedObject.activeSelf) return;
                try { __state = fracturedObject.GetComponentsInChildren<FracturedDummyMovable>(true); }
                catch (Exception e) { Guard.Report("PhysicsFx.Shatter", e); }
            }

            static void Postfix(GameObject parentObject, float strength, FracturedDummyMovable[] __state)
            {
                if (__state == null) return;
                try { Movables.ShareShards(parentObject, __state, strength, BreakSoundPatch.Sound); }
                catch (Exception e) { Guard.Report("PhysicsFx.Shatter", e); }
            }
        }

        [HarmonyPatch]
        private static class ScalePatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ScaleChaosToolMode), "TryScaleObject");
                yield return AccessTools.Method(typeof(ScaleChaosToolMode), nameof(ScaleChaosToolMode.TryResetObjectScale));
            }
            static void Postfix(IMovable movable)
            {
                if (!Session.Active) return;
                try { OnScaled(movable); } catch (Exception e) { Guard.Report("PhysicsFx.Scale", e); }
            }
        }

        // Without the DLC the game removes the tool it was sent; that removal is ours alone, not a Destroy for everyone.
        [HarmonyPatch(typeof(ChaosTool), nameof(ChaosTool.Start))]
        private static class ChaosDlcPatch
        {
            static void Prefix(ChaosTool __instance)
            {
                if (!Session.Active) return;
                try
                {
                    var gm = Singleton<GameManager>.Me;
                    if (!GamingPlatformManager.InAppPurchases.IsDlcPurchased("chaosToolDlc", out var owned) || !owned
                        || (gm != null && gm.GameStateHasAllFlags(GameState.CookingChallenge)))
                        Movables.KeepRemovalLocal(__instance);
                }
                catch (Exception e) { Guard.Report("PhysicsFx.ChaosDlc", e); }
            }
        }

        [HarmonyPatch(typeof(ChaosTool), "ApplyCurrentMode")]
        private static class ChaosModePatch
        {
            static void Postfix(ChaosTool __instance)
            {
                if (!Live) return;
                try { OnChaosMode(__instance); } catch (Exception e) { Guard.Report("PhysicsFx.ChaosMode", e); }
            }
        }

        [HarmonyPatch]
        private static class ChaosShotPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BulletChaosToolMode), nameof(BulletChaosToolMode.HandleLeftClick), new[] { typeof(Clickable), typeof(Vector3) });
                yield return AccessTools.Method(typeof(BulletChaosToolMode), nameof(BulletChaosToolMode.HandleLeftClick), new[] { typeof(Vector3) });
            }
            static void Postfix(BulletChaosToolMode __instance, Vector3 hitPoint)
            {
                if (!Live) return;
                try { OnChaosShot(__instance, hitPoint); } catch (Exception e) { Guard.Report("PhysicsFx.ChaosShot", e); }
            }
        }

        // Whoever flips it sends it; Start's TurnOff changes nothing and sends nothing.
        [HarmonyPatch]
        private static class TorchPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Blowtorch), "TurnOn");
                yield return AccessTools.Method(typeof(Blowtorch), "TurnOff");
            }
            static void Prefix(Blowtorch __instance, out bool __state) => __state = __instance.IsActive;
            static void Postfix(Blowtorch __instance, bool __state)
            {
                if (!Live || __instance.IsActive == __state) return;
                try { Session.SendAll(Wire.Begin(PhysMsg.Torch).Int(__instance.GlobalId).Bool(__instance.IsActive)); }
                catch (Exception e) { Guard.Report("PhysicsFx.Torch", e); }
            }
        }
    }

    public sealed partial class Movables
    {
        private static int shatterFrom = -1;   // the breaker whose plate ApplyBreak is shattering here

        // Owner slot of an object every machine has, or -1 (untracked, or one only this game has).
        internal static int SharedOwner(IMovable m)
        {
            var t = TrackOf(m);
            return t == null || t.LocalOnly ? -1 : t.Owner;
        }

        internal static bool BornPending(IMovable m) => IsBornPending(m);

        internal static void KeepRemovalLocal(IMovable m) { if (m != null) remoteGone.Add(m.GlobalId); }

        internal static bool ApplyExplode(int id, Vector3 pos, Quaternion rot)
        {
            var m = Find(id);
            var ex = m != null ? m.gameObject.GetComponentInChildren<Explosive>(true) : null;
            if (ex == null) return false;
            remoteGone.Add(id);
            ReleaseIfLocalHand(m);
            applying++;
            PhysicsFx.ExplodeApplying = true;
            try
            {
                Teleport(m, pos, rot);
                if (m is Firecracker f)
                {
                    MasterAudio.StopAllOfSound("Firecracker");
                    (f.Owner as Container)?.MovableDetached(f);
                }
                // Not detachHand: our own held item is no part of their blast.
                ex.Explode(detachHand: false);
            }
            catch (Exception e) { Guard.Report("PhysicsFx.ApplyExplode", e); }
            finally { PhysicsFx.ExplodeApplying = false; applying--; }
            return true;
        }

        // The breaker's plate shatters here the way MovablePhysics.Break does it, without its counting and mode closing.
        internal static void ApplyBreak(int id, float strength, string sound, int origin)
        {
            var m = Find(id);
            var pc = m?.PhysicsController;
            if (pc == null) return;
            remoteGone.Add(id);
            ReleaseIfLocalHand(m);
            applying++;
            shatterFrom = origin;
            try
            {
                if (m is Container c)
                    foreach (var x in c.MovablesRecursive) if (x?.PhysicsController != null) x.PhysicsController.Detach();
                if (m.OwnerSpawnPoint != null) m.OwnerSpawnPoint.UnregisterMovable(m);
                if (pc.ContainsTriggerContainer != null) pc.Detach();
                else MovableBackup.Detach(m.gameObject);
                if (!string.IsNullOrEmpty(sound)) MasterAudio.PlaySound3DAtTransform(sound, pc.transform);
                Game.KitchenServices.FracturedObjects.SetFracturedObject(pc.FracturedObject, pc.gameObject, strength);
                MovableBackup.CollapseMovable(m);
                UnityEngine.Object.Destroy(m.gameObject);
            }
            catch (Exception e) { Guard.Report("PhysicsFx.ApplyBreak", e); }
            finally { shatterFrom = -1; applying--; }
        }

        // Shards get the same ids in every game (from the plate's id and their order in its prefab) and belong to the
        // breaker, whose game throws them and streams them; anyone can then pick them up, bin them or clear them.
        internal static void ShareShards(GameObject parent, FracturedDummyMovable[] shards, float strength, string sound)
        {
            var mp = parent.GetComponent<MovablePhysics>();
            var t = Live && mp != null ? TrackOf(mp.Movable) : null;
            if (t == null || t.LocalOnly) return;
            int owner;
            if (Applying) { if (shatterFrom < 0) return; owner = shatterFrom; }
            else if (t.Owner != Local) return;
            else owner = Local;
            if (owner == Local) PhysicsFx.LastShards.Clear();
            for (int i = 0; i < shards.Length; i++)
            {
                var s = shards[i];
                if (s == null) continue;
                s.GlobalId = (int)(((uint)t.Id * 2654435761u + (uint)(i + 1) * 40503u) & 0x1FFFFFFF) | 0x20000000;   // outside the slot and scene ranges
                var st = Know(s);
                st.LocalOnly = false;
                st.ClaimBy = owner; st.ClaimTime = Now;
                ApplyOwner(st, owner, -1);
                if (owner == Local) PhysicsFx.LastShards.Add(s.GlobalId);
            }
            if (owner == Local) PhysicsFx.QueueBreak(t.M, strength, sound);
        }
    }
}
