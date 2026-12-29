using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    internal static class ItemMsg
    {
        public const Msg Content = (Msg)52;   // any -> all: a state body (as MovMsg.State) its sender changed but could not take over; everyone applies it
        public const Msg Busy = (Msg)53;      // client -> host: in a mode on this object (slot+1) or out of it (0); host -> all: who is; host -> one: 255 refused
        public const Msg Skewer = (Msg)54;    // the actor -> all: a piece went onto a skewer (index, local pose) or came off it
    }

    // Item-level changes made in one game only: contents changed without taking the object over, modes on a shared
    // target, skewering.
    public sealed partial class Movables
    {
        // ------------------------------------------------------------------ forced content

        private static readonly HashSet<Track> contentDirty = new HashSet<Track>();
        private static float contentAt;

        // Our game changed what is in it or on it (poured, ladled, tasted, blended, took a piece). We take it over so our
        // state is sent; when it wasn't ours before (the take-over can be skipped or refused by the host after we
        // already went ahead), the change itself goes out as Content, or the owner's next state would wipe it.
        internal static void TakeContent(IMovable changed, IMovable claimRoot = null)
        {
            if (!Live || Applying || changed == null) return;
            var t = TrackOf(changed);
            if (t == null || t.LocalOnly) return;
            if (t.Owner != Local) contentDirty.Add(t);
            ContentClaim(claimRoot ?? changed);
        }

        // After the frame's coroutines, so a ladle's fill also has the pot's drain; at most 5 times a second during a pour.
        private static void FlushContent()
        {
            if (contentDirty.Count == 0 || Now < contentAt) return;
            contentAt = Now + 0.2f;
            foreach (var t in contentDirty)
            {
                if (!Alive(t.M)) continue;
                try { Session.SendAll(BuildState(t, ItemMsg.Content)); t.StateSig = StateSig(t.M); }
                catch (Exception e) { Guard.Report("Movables.Content", e); }
            }
            contentDirty.Clear();
        }

        private static void OnContent(Reader r) => ApplyState(r, true);

        // ------------------------------------------------------------------ one game simulates

        // Blades turn pieces into liquid at random: only the game owning the blender (its holder) or the jug blends.
        internal static bool MayBlend(GameObject mixer)
        {
            if (!Live || mixer == null) return true;
            var t = TrackOf(mixer.GetComponentInParent<IMovable>());
            return t == null || t.Owner == Local;
        }

        // A pot or pan spills only in its owner's game; what lands elsewhere comes with that game's states.
        internal static bool MayLeak(IMovable m)
        {
            if (!Live || m == null) return true;
            var t = TrackOf(m);
            return t == null || t.Owner == Local;
        }

        // Melted away: the owner's Destroy removes it, after the last of its melt reached the pan there.
        internal static bool MayDestroyMelted(IMovable m) => MayLeak(m);

        // ------------------------------------------------------------------ busy (someone is in a mode on it)

        private const byte BusyFree = 0, BusyRefused = 255;
        private static Track myBusy;
        private static bool closeMode;

        // What a target sits in or on, one step up: a skewer, a container, a board's spot.
        private static IMovable Up(IMovable m)
        {
            if (m is ProductPart pp && pp.OwnerSkewer != null) return pp.OwnerSkewer;
            var a = m.AttachedMovable;
            if (Alive(a)) return a;
            var sp = m.OwnerSpawnPoint;
            return sp != null && !(sp is PlayerHandSpawnPoint) ? sp.GetComponentInParent<IMovable>() : null;
        }

        private static IMovable RootOf(IMovable m)
        {
            for (int i = 0; i < 8 && Alive(m); i++)
            {
                var up = Up(m);
                if (!Alive(up) || ReferenceEquals(up, m)) break;
                m = up;
            }
            return m;
        }

        // Another player is in a mode on it or on what it sits in (heldToo: or holds one of those).
        internal static bool BusyElsewhere(IMovable m, bool heldToo)
        {
            if (!Live || !Alive(m)) return false;
            for (int i = 0; i < 8 && Alive(m); i++, m = Up(m))
            {
                var t = TrackOf(m);
                if (t != null && ((t.BusyBy >= 0 && t.BusyBy != Local) || (heldToo && t.Holder >= 0 && t.Holder != Local))) return true;
            }
            return false;
        }

        internal static bool BusyAt(Component data, bool heldToo) => data != null && BusyElsewhere(data.GetComponentInParent<IMovable>(), heldToo);

        internal static int BusyOf(int id) => byId.TryGetValue(id, out var t) ? t.BusyBy : -1;

        // A mode of ours just started on this target: its outermost holder is ours (our results are sent) and busy for the others.
        internal static void OnModeEntered(Component dst)
        {
            if (!Live || Applying || myBusy != null || dst == null) return;
            var root = RootOf(dst.GetComponentInParent<IMovable>());
            var t = TrackOf(root);
            if (t == null || t.LocalOnly || t.Holder == Local) return;
            myBusy = t;
            LocalClaim(root, false);
            // The host arbitrates its own mode too: a client's request granted a moment ago wins.
            if (Session.IsHost) { if (t.BusyBy >= 0 && t.BusyBy != Local && Session.Get(t.BusyBy) != null) { myBusy = null; closeMode = true; } else SetBusy(t, Local); }
            else Session.SendToHost(Wire.Begin(ItemMsg.Busy).Int(t.Id).Byte((byte)(Local + 1)));
        }

        private static void SetBusy(Track t, int slot)
        {
            t.BusyBy = slot;
            Session.SendAll(Wire.Begin(ItemMsg.Busy).Int(t.Id).Byte((byte)(slot + 1)));
        }

        private static void UpdateBusy()
        {
            if (myBusy != null && !InOwnContext())
            {
                if (Session.IsHost) { if (myBusy.BusyBy == Local) SetBusy(myBusy, -1); }
                else Session.SendToHost(Wire.Begin(ItemMsg.Busy).Int(myBusy.Id).Byte(BusyFree));
                myBusy = null;
            }
            if (!closeMode) return;
            var csc = WIUtils.Singleton<ContextStrategyController>.Me;
            if (csc == null || csc.CurrentContextRelation == null) { closeMode = false; return; }
            // As the Back button does, once the mode's enter steps are done (they would be cut half-way).
            if (csc.StrategiesToExecute != null && csc.StrategiesToExecute.Count > 0) { closeMode = false; csc.CloseCurrentContext(); }
        }

        private static void OnBusy(Reader r)
        {
            int id = r.Int();
            byte v = r.Byte();
            if (Session.IsHost)
            {
                int s = r.Origin;
                var m = Find(id);
                var t = m != null ? byId[id] : null;
                if (v == BusyFree) { if (t != null && t.BusyBy == s) SetBusy(t, -1); return; }
                bool taken = t == null || (t.BusyBy >= 0 && t.BusyBy != s && Session.Get(t.BusyBy) != null) || (t.Holder >= 0 && t.Holder != s);
                if (taken) { Session.SendTo(s, Wire.Begin(ItemMsg.Busy).Int(id).Byte(BusyRefused)); return; }
                SetBusy(t, s);
                return;
            }
            if (r.Origin != 0) return;
            var tr = GetTrack(id);
            if (v != BusyRefused) { tr.BusyBy = v - 1; return; }
            if (myBusy != tr) return;
            myBusy = null;
            closeMode = true;
            Log.Info($"Someone else is already using {(Alive(tr.M) ? tr.M.gameObject.name : id.ToString())}: leaving the mode");
        }

        // ------------------------------------------------------------------ skewers

        private struct Attaching { public ProductPart Part; public Skewer Skewer; public float Until; }
        private static readonly List<Attaching> attaching = new List<Attaching>();

        // The animated attach sets OwnerSkewer at the end of two moves: watched until then.
        internal static void OnSkewerAttach(Skewer s, ProductPart p, bool instant)
        {
            if (!Live || Applying || s == null || p == null) return;
            // The load path (a Spawn of a skewered piece) attaches in every game; only the skewer's owner tells.
            if (instant && TrackOf(s)?.Owner != Local) return;
            attaching.Add(new Attaching { Part = p, Skewer = s, Until = Now + 10f });
        }

        private static void FlushSkewers()
        {
            for (int i = attaching.Count - 1; i >= 0; i--)
            {
                var a = attaching[i];
                if (!Alive(a.Part) || !Alive(a.Skewer) || Now > a.Until) { attaching.RemoveAt(i); continue; }
                if (a.Part.OwnerSkewer != a.Skewer) continue;
                var pt = TrackOf(a.Part);
                var st = TrackOf(a.Skewer);
                if (pt == null || st == null || pt.LocalOnly || st.LocalOnly) continue;   // not announced yet
                attaching.RemoveAt(i);
                // The skewer and what is on it move as one from here: ours, unless someone holds it.
                if (st.Owner != Local && st.Holder < 0) LocalClaim(a.Skewer, false);
                var tr = a.Part.transform;
                Session.SendAll(Wire.Begin(ItemMsg.Skewer).Int(st.Id).Int(pt.Id).Bool(true)
                    .Short((short)a.Skewer.GetMyIndex(a.Part)).Vec3(tr.localPosition).Quat(tr.localRotation));
            }
        }

        internal static void OnSkewerDetach(Skewer s, ProductPart p)
        {
            if (!Live || Applying || InstantMoves > 0 || s == null || p == null) return;
            var pt = TrackOf(p);
            var st = TrackOf(s);
            if (pt == null || st == null || pt.LocalOnly) return;
            Session.SendAll(Wire.Begin(ItemMsg.Skewer).Int(st.Id).Int(pt.Id).Bool(false).Short(0).Vec3(Vector3.zero).Quat(Quaternion.identity));
        }

        private static void OnSkewer(Reader r)
        {
            int sid = r.Int(), pid = r.Int();
            bool attach = r.Bool();
            int index = r.Short();
            var lp = r.Vec3();
            var lr = r.Quat();
            var sk = Find(sid) as Skewer;
            var part = Find(pid) as ProductPart;
            if (sk == null || part == null) { Log.Warn($"Skewer {sid} / piece {pid} from {Session.NameOf(r.Origin)}: missing here"); return; }
            var pt = TrackOf(part);
            applying++;
            try
            {
                if (!attach)
                {
                    if (part.OwnerSkewer != null && part.OwnerSkewer.AttachedProducts.Contains(part)) InstantDetach(part);
                    // Off the stick it falls again, until its mover's stream or put-down arrives.
                    if (pt != null) { if (pt.Forced) pt.SavedKinematic = false; UpdatePhysics(pt); }
                    return;
                }
                if (part.OwnerSkewer != sk)
                {
                    if (part.OwnerSkewer != null && part.OwnerSkewer.AttachedProducts.Contains(part)) InstantDetach(part);
                    ReleaseIfLocalHand(part);
                    if (pt != null)
                    {
                        if (pt.Holder >= 0 && pt.Holder != Local) SetHolder(pt, -1);
                        pt.Driven = false; pt.Buf.Clear();
                    }
                    if (part.AttachedMovable != null && part.PhysicsController != null) part.PhysicsController.Detach();
                    if (part.OwnerSpawnPoint != null) part.OwnerSpawnPoint.UnregisterMovable(part);
                    // The load path: no animation, no input lock.
                    sk.InstantAttachProductPart(part);
                    int here = sk.GetMyIndex(part);
                    if (here != index) Log.Warn($"{part.gameObject.name} {pid} went onto {sk.gameObject.name} {sid} as piece {here}, {index} for {Session.NameOf(r.Origin)}");
                }
                part.transform.localPosition = lp;
                part.transform.localRotation = lr;
                if (pt != null)
                {
                    if (pt.Forced) pt.SavedKinematic = true;   // stays kinematic on the stick once the stream lets go
                    UpdatePhysics(pt);
                    var b = Body(part); pt.AuthPos = b.position; pt.AuthRot = b.rotation;
                }
            }
            catch (Exception e) { Guard.Report("Movables.Skewer", e); }
            finally { applying--; }
        }

        // The game's own take-off, without its animated move (MovMovePatch runs the move's end at once).
        internal static int InstantMoves;

        private static void InstantDetach(ProductPart part)
        {
            InstantMoves++;
            try { part.OwnerSkewer.DetachProductPart(part, null); }
            finally { InstantMoves--; }
        }

        // ------------------------------------------------------------------ module

        internal sealed class Items : Module
        {
            public override void Init()
            {
                Session.On(ItemMsg.Content, OnContent);
                Session.On(ItemMsg.Busy, OnBusy);
                Session.On(ItemMsg.Skewer, OnSkewer);
                Session.WorldExited += Reset;
                Session.Ended += _ => Reset();
                Session.PlayerLeft += p =>
                {
                    if (!Session.Active || p.IsLocal) return;
                    foreach (var t in byId.Values) if (t.BusyBy == p.Slot) t.BusyBy = -1;
                };
                // A joiner learns who is in a mode on what (never in the save).
                Session.PlayerReady += p =>
                {
                    foreach (var t in byId.Values)
                        if (t.BusyBy >= 0 && Alive(t.M)) Session.SendTo(p.Slot, Wire.Begin(ItemMsg.Busy).Int(t.Id).Byte((byte)(t.BusyBy + 1)));
                };
            }

            private static void Reset()
            {
                contentDirty.Clear(); attaching.Clear();
                myBusy = null; closeMode = false; InstantMoves = 0;
                foreach (var t in byId.Values) t.BusyBy = -1;
            }

            public override void Update()
            {
                if (Live) UpdateBusy();
            }

            public override void LateUpdate()
            {
                if (!Live) return;
                FlushSkewers();
                FlushContent();
            }
        }
    }

    // ------------------------------------------------------------------ patches

    [HarmonyPatch]
    internal static class ItemBladesPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(MixerBlades), "Update");

        static bool Prefix(MixerBlades __instance, List<ProductPart> ___toCut)
        {
            if (!Session.Active) return true;
            try
            {
                if (Movables.MayBlend(__instance.mixerObject)) return true;
                ___toCut?.Clear();
                return false;
            }
            catch (Exception e) { Guard.Report("Items.Blades", e); return true; }
        }
    }

    // The blender's owner blends into a bowl or pot someone else may own (a hand blender over a friend's soup).
    [HarmonyPatch(typeof(ProductPart), nameof(ProductPart.MixCut))]
    internal static class ItemMixCutPatch
    {
        static void Prefix(ProductPart __instance)
        {
            if (!Session.Active) return;
            try
            {
                var ct = __instance.PhysicsController != null ? __instance.PhysicsController.FirstContainsTrigger : null;
                if (ct != null && ct.Container != null) Movables.TakeContent(ct.Container);
            }
            catch (Exception e) { Guard.Report("Items.MixCut", e); }
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.TasteContent))]
    internal static class ItemTastePatch
    {
        static void Postfix(Container __instance)
        {
            if (!Session.Active) return;
            try { Movables.TakeContent(__instance); } catch (Exception e) { Guard.Report("Items.Taste", e); }
        }
    }

    // One piece taken from an opened pack by hand (or by a skewer, a sandwich basket): the pack's amount is ours to send.
    [HarmonyPatch(typeof(InfiniteSpawnProduct), nameof(InfiniteSpawnProduct.SpawnSingleProduct))]
    internal static class ItemPackTakePatch
    {
        static void Prefix(InfiniteSpawnProduct __instance)
        {
            if (!Session.Active) return;
            try { Movables.TakeContent(__instance); } catch (Exception e) { Guard.Report("Items.PackTake", e); }
        }
    }

    // Pipette drops straight onto a skewered piece (no sphere): the piece changed, the skewer it rides on is taken over.
    [HarmonyPatch(typeof(ProductPart), nameof(ProductPart.ReportLooseProductAdded))]
    internal static class ItemDropsPatch
    {
        static void Postfix(ProductPart __instance, VirtualProductSphereTrigger sphere)
        {
            if (sphere != null || !Session.Active) return;
            try { Movables.TakeContent(__instance, __instance.OwnerSkewer); } catch (Exception e) { Guard.Report("Items.Drops", e); }
        }
    }

    [HarmonyPatch]
    internal static class ItemMeltPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(ProductPartMeltingComponent), "TryToDestroyIfCompletelyMelted");

        static bool Prefix(ProductPart ___targetProductPart)
        {
            if (!Session.Active) return true;
            try { return Movables.MayDestroyMelted(___targetProductPart); }
            catch (Exception e) { Guard.Report("Items.Melt", e); return true; }
        }
    }

    [HarmonyPatch(typeof(WaterSurface), nameof(WaterSurface.OnLeakFromSource))]
    internal static class ItemLeakPatch
    {
        static bool Prefix(WaterSurface __instance)
        {
            if (!Session.Active) return true;
            try { return Movables.MayLeak(__instance.ownerContainer as IMovable); }
            catch (Exception e) { Guard.Report("Items.Leak", e); return true; }
        }
    }

    // Tongs grab in their user's game only: a remote put-down into them must not lock this player's own hand joint
    // or glue the piece to our copy (the piece follows its user's stream).
    [HarmonyPatch(typeof(Fork), nameof(Fork.CloseJaws))]
    internal static class ItemTongsPatch
    {
        static bool Prefix() => !(Session.Active && Movables.Applying);
    }

    [HarmonyPatch(typeof(Skewer), nameof(Skewer.AttachProductPart))]
    internal static class ItemSkewerAttachPatch
    {
        static void Postfix(Skewer __instance, ProductPart productPart)
        {
            if (!Session.Active) return;
            try { Movables.OnSkewerAttach(__instance, productPart, false); } catch (Exception e) { Guard.Report("Items.SkewerAttach", e); }
        }
    }

    [HarmonyPatch(typeof(Skewer), nameof(Skewer.InstantAttachProductPart))]
    internal static class ItemSkewerInstantPatch
    {
        static void Postfix(Skewer __instance, ProductPart productPart)
        {
            if (!Session.Active) return;
            try { Movables.OnSkewerAttach(__instance, productPart, true); } catch (Exception e) { Guard.Report("Items.SkewerInstant", e); }
        }
    }

    // GrillSkewer's override calls this base.
    [HarmonyPatch(typeof(Skewer), nameof(Skewer.DetachProductPart))]
    internal static class ItemSkewerDetachPatch
    {
        static void Prefix(Skewer __instance, ProductPart productPart)
        {
            if (!Session.Active) return;
            try { Movables.OnSkewerDetach(__instance, productPart); } catch (Exception e) { Guard.Report("Items.SkewerDetach", e); }
        }
    }

    // Modes: nobody starts one on what another player is in a mode on (or holds), and a started one marks its target busy.
    [HarmonyPatch]
    internal static class ItemModePatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var m in typeof(ContextStrategyController).GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (m.Name == nameof(ContextStrategyController.Execute)) yield return m;
        }

        static bool Prefix(ContextStrategyController __instance, object[] __args, out bool __state)
        {
            __state = false;
            if (!Session.Active) return true;
            try
            {
                __state = __instance.CurrentContextRelation == null;
                var dst = __args.Length > 1 ? __args[1] as Component : null;
                // The 3-argument one is always a mode; the 2-argument one is a plain pick or drop without one.
                bool mode = __args.Length > 2;
                if (!Movables.BusyAt(dst, mode)) return true;
                __state = false;
                return false;
            }
            catch (Exception e) { Guard.Report("Items.ModeGate", e); return true; }
        }

        static void Postfix(ContextStrategyController __instance, object[] __args, bool __state)
        {
            if (!__state || !Session.Active) return;
            try { if (__instance.CurrentContextRelation != null) Movables.OnModeEntered(__args[1] as Component); }
            catch (Exception e) { Guard.Report("Items.ModeEnter", e); }
        }
    }

    // The same gate for the 2-argument Execute's modes and for the cursor.
    [HarmonyPatch(typeof(ContextStrategyController), nameof(ContextStrategyController.IsAvailableContext))]
    internal static class ItemModeAvailablePatch
    {
        static void Postfix(ContextObjectData destData, ref bool __result)
        {
            if (!__result || !Session.Active) return;
            try
            {
                Component dst = destData;
                if (dst == null) dst = Game.KitchenServices.KitchenInput.CurrentHovered;
                if (Movables.BusyAt(dst, true)) __result = false;
            }
            catch (Exception e) { Guard.Report("Items.ModeAvailable", e); }
        }
    }
}
