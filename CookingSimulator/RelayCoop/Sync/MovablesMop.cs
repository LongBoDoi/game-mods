using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    // The mop: only the top of its handle (MopGrabberHand) is a movable. The head moves by its own physics where
    // someone mops, and the stick just points from the head at the handle (or at its holder's hook). Whoever owns
    // the handle sends where the head is and whether the mop hangs in its holder; the others keep their head still
    // there and point their stick the same way.
    public sealed partial class Movables
    {
        private sealed class MopTx { public Vector3 Pos; public bool Hung; public int Still; }

        private static readonly Dictionary<Mop, MopTx> mopTx = new Dictionary<Mop, MopTx>();
        private static readonly Dictionary<Mop, Vector3> mopTo = new Dictionary<Mop, Vector3>();
        private static readonly List<Mop> mopDone = new List<Mop>();
        private static Mop[] mops = new Mop[0];
        private static float mopScan;

        private static Mop[] Mops()
        {
            if (Now >= mopScan || Array.Exists(mops, x => x == null))
            {
                mops = UnityEngine.Object.FindObjectsByType<Mop>(FindObjectsSortMode.None);
                mopScan = Now + 5f;
            }
            return mops;
        }

        private static void ResetMops() { mopTx.Clear(); mopTo.Clear(); mops = new Mop[0]; mopScan = 0f; }

        private static bool Hung(MopGrabberHand g) => g.OwnerSpawnPoint is MopSpawnPoint;

        private static Writer MopMsg(Mop mop, MopGrabberHand g) =>
            Wire.Begin(MovMsg.Mop).Int(g.GlobalId).Vec3(mop.transform.position).Quat(mop.transform.rotation).Bool(Hung(g));

        // Owner, every net tick: the heads of the mops whose handle we own, when they moved (unreliable), and once
        // more reliably when they stop.
        private static void SendMops()
        {
            foreach (var mop in Mops())
            {
                var g = mop != null ? mop.grabberHand : null;
                if (g == null || !byObj.TryGetValue(g, out var t) || t.Owner != Local) continue;
                var p = mop.transform.position;
                if (!mopTx.TryGetValue(mop, out var tx)) mopTx[mop] = tx = new MopTx { Pos = p + Vector3.up };
                bool hung = Hung(g);
                if ((p - tx.Pos).sqrMagnitude > MoveEps2 || hung != tx.Hung)
                {
                    tx.Pos = p; tx.Hung = hung; tx.Still = 0;
                    Session.SendAll(MopMsg(mop, g), reliable: false);
                }
                else if (++tx.Still == 5) Session.SendAll(MopMsg(mop, g));
            }
        }

        // Host, to a joiner: the snapshot only has the head where it was saved.
        private static void SendMopsTo(int slot)
        {
            foreach (var mop in UnityEngine.Object.FindObjectsByType<Mop>(FindObjectsSortMode.None))
                if (mop.grabberHand != null && byObj.ContainsKey(mop.grabberHand)) Session.SendTo(slot, MopMsg(mop, mop.grabberHand));
        }

        private static void OnMop(Reader r)
        {
            int id = r.Int();
            var pos = r.Vec3();
            var rot = r.Quat();
            bool hung = r.Bool();
            if (!(Find(id) is MopGrabberHand g) || g.mop == null) return;
            var t = byId[id];
            if (t.Owner == Local || (r.Origin != t.Owner && r.Origin != 0)) return;
            var mop = g.mop;
            if (mop.rb != null && !mop.rb.isKinematic) mop.rb.isKinematic = true;   // it goes where its owner mops, not by our physics
            mop.transform.rotation = rot;
            if (hung || (mop.transform.position - pos).sqrMagnitude > 1f) mop.transform.position = pos;
            mopTo[mop] = pos;
            var stick = mop.mopStick;
            if (stick == null) return;
            stick.FollowingGrabber = true;   // else it points at our own hand
            var holder = hung ? (g.OwnerSpawnPoint as MopSpawnPoint ?? UnityEngine.Object.FindFirstObjectByType<MopSpawnPoint>()) : null;
            stick.lookAtTarget = holder != null && holder.LookAtTarget != null ? holder.LookAtTarget : stick.startLookAtTarget;
        }

        // Every frame: heads someone else mops with glide to where they last were.
        private static void MoveMops()
        {
            if (mopTo.Count == 0) return;
            float k = 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime);
            foreach (var kv in mopTo)
            {
                var mop = kv.Key;
                var g = mop != null ? mop.grabberHand : null;
                if (g == null || !byObj.TryGetValue(g, out var t) || t.Owner == Local) { mopDone.Add(mop); continue; }
                mop.transform.position = Vector3.Lerp(mop.transform.position, kv.Value, k);
            }
            foreach (var mop in mopDone) mopTo.Remove(mop);
            mopDone.Clear();
        }
    }

    // A loaded save leaves the holder's record of its mop as the scene had it, even when the save's mop lay
    // elsewhere: a joiner loading the host's kitchen would hang it back in. Save what the holder really holds.
    [HarmonyPatch(typeof(MopSpawnPoint), nameof(MopSpawnPoint.SaveYourself))]
    internal static class MopHolderSavePatch
    {
        private static readonly AccessTools.FieldRef<MopSpawnPoint, int> Registered = AccessTools.FieldRefAccess<MopSpawnPoint, int>("registeredMopId");

        static void Prefix(MopSpawnPoint __instance)
        {
            if (Session.Active && !(__instance.spawn is MopGrabberHand)) Registered(__instance) = -1;
        }
    }
}
