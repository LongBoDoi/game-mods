using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraphicsPlus
{
    /// <summary>
    /// Every other mod set aside while the benchmark runs, so the demo kitchens play as the game
    /// ships them and every computer is measured on the same work: Chef Skills, Slot Picker,
    /// Level Browser, Clean Plates, Throw Any and any other plugin installed.
    ///
    /// For each plugin's DLL, while the run lasts:
    /// - its Harmony patches (prefixes, postfixes, transpilers, finalizers, IL manipulators) are
    ///   taken off the game's methods, and put back afterwards with the same owner, priority and
    ///   ordering;
    /// - its handlers of the scene events (loaded, unloaded, active scene changed) are taken off;
    /// - its components that are switched on are switched off (so no Update, LateUpdate or OnGUI).
    ///
    /// The run starts from the main menu and ends there, so the mods see a normal trip from the
    /// menu back to the menu: nothing of theirs ran in the kitchens in between. They are put back
    /// as soon as the last kitchen is unloaded, before the main menu is built.
    ///
    /// Kept as they are: this mod, and the mods that only change words, fonts and menus, never a
    /// kitchen (<see cref="Kept"/>). Anything a mod changes outside Harmony, the scene events and
    /// its own components (a MonoMod detour of its own, say) is out of reach and stays.
    /// </summary>
    internal static class OtherMods
    {
        /// <summary>Plugins left running: words, fonts, menus and updates only.</summary>
        private static readonly string[] Kept =
        {
            Plugin.Id,
            "com.manhl.overcooked2.tiengviet",              // translation and fonts
            "com.manhl.overcooked2.modupdater",             // update checks at the main menu
            "com.ch3ngyz.plugin.overcooked2.modsettings",   // the MOD Settings screen
        };

        private static readonly string[] SceneEvents = { "sceneLoaded", "sceneUnloaded", "activeSceneChanged" };

        private struct Lifted
        {
            public MethodBase Original;
            public Patch Patch;
            public HarmonyPatchType Type;
        }

        private static HashSet<Assembly> quiet;                 // the DLLs set aside, or null
        private static readonly List<Lifted> patches = new List<Lifted>();
        private static readonly List<KeyValuePair<FieldInfo, Delegate>> handlers = new List<KeyValuePair<FieldInfo, Delegate>>();
        private static readonly List<Behaviour> switchedOff = new List<Behaviour>();

        /// <summary>The other mods are set aside now.</summary>
        internal static bool Paused { get { return quiet != null; } }

        // ---- setting aside ---------------------------------------------------------------------------

        /// <summary>Sets every other mod aside (see the class). Nothing happens when already done.</summary>
        internal static void Pause()
        {
            if (quiet != null) return;
            var clock = Stopwatch.StartNew();
            var names = new List<string>();
            quiet = PluginAssemblies(names);
            if (quiet.Count == 0) { Plugin.Log.LogInfo("Graphics Plus benchmark: no other mods to set aside."); return; }
            try { LiftPatches(); } catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus benchmark (other mods' patches): " + error); }
            try { MuteHandlers(); } catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus benchmark (other mods' scene handlers): " + error); }
            SwitchOff();
            Plugin.Log.LogInfo("Graphics Plus benchmark: set aside " + names.Count + " mods (" + string.Join(", ", names.ToArray()) + "): "
                + patches.Count + " patches, " + handlers.Count + " scene handlers, " + switchedOff.Count + " components, in "
                + clock.ElapsedMilliseconds + " ms.");
        }

        /// <summary>Switches off the set-aside mods' components that came up since (a kitchen's,
        /// say). Looks through every object: never while frames are measured.</summary>
        internal static void SwitchOff()
        {
            if (quiet == null) return;
            try
            {
                foreach (MonoBehaviour b in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                {
                    if (b == null || !b.enabled || b.gameObject.scene.name == null) continue;   // prefabs and assets have no scene
                    if (!quiet.Contains(b.GetType().Assembly)) continue;
                    b.enabled = false;
                    switchedOff.Add(b);
                }
            }
            catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus benchmark (other mods' components): " + error.Message); }
        }

        /// <summary>The DLLs of every loaded plugin except the kept ones; their names in <paramref name="names"/>.</summary>
        private static HashSet<Assembly> PluginAssemblies(List<string> names)
        {
            var set = new HashSet<Assembly>();
            var keep = new HashSet<Assembly> { typeof(OtherMods).Assembly };
            foreach (PluginInfo info in Chainloader.PluginInfos.Values)
            {
                if (info == null || info.Instance == null) continue;
                Assembly dll = info.Instance.GetType().Assembly;
                if (Array.IndexOf(Kept, info.Metadata.GUID) >= 0) { keep.Add(dll); continue; }
                if (set.Add(dll) || !names.Contains(info.Metadata.Name)) names.Add(info.Metadata.Name);
            }
            set.ExceptWith(keep);   // a DLL holding a kept plugin stays whole
            return set;
        }

        private static bool Quiet(Patch patch)
        {
            return patch != null && patch.PatchMethod != null && patch.PatchMethod.DeclaringType != null
                && quiet.Contains(patch.PatchMethod.DeclaringType.Assembly);
        }

        private static IEnumerable<KeyValuePair<HarmonyPatchType, Patch>> All(Patches info)
        {
            var lists = new[]
            {
                new KeyValuePair<HarmonyPatchType, IEnumerable<Patch>>(HarmonyPatchType.Prefix, info.Prefixes),
                new KeyValuePair<HarmonyPatchType, IEnumerable<Patch>>(HarmonyPatchType.Postfix, info.Postfixes),
                new KeyValuePair<HarmonyPatchType, IEnumerable<Patch>>(HarmonyPatchType.Transpiler, info.Transpilers),
                new KeyValuePair<HarmonyPatchType, IEnumerable<Patch>>(HarmonyPatchType.Finalizer, info.Finalizers),
                new KeyValuePair<HarmonyPatchType, IEnumerable<Patch>>(HarmonyPatchType.ILManipulator, info.ILManipulators),
            };
            foreach (var list in lists)
                if (list.Value != null)
                    foreach (Patch p in list.Value) yield return new KeyValuePair<HarmonyPatchType, Patch>(list.Key, p);
        }

        private static void LiftPatches()
        {
            foreach (MethodBase original in new List<MethodBase>(Harmony.GetAllPatchedMethods()))
            {
                Patches info = Harmony.GetPatchInfo(original);
                if (info == null) continue;
                var mine = new List<Lifted>();
                var owners = new Dictionary<string, bool>();   // owner → every patch of theirs here is set aside
                foreach (var entry in All(info))
                {
                    bool q = Quiet(entry.Value);
                    if (q) mine.Add(new Lifted { Original = original, Patch = entry.Value, Type = entry.Key });
                    bool whole;
                    owners[entry.Value.owner] = (owners.TryGetValue(entry.Value.owner, out whole) ? whole : true) && q;
                }
                if (mine.Count == 0) continue;
                // One rebuild of the method per owner when all of that owner's patches go; one per
                // patch otherwise (an owner id shared with a kept mod).
                foreach (var owner in owners)
                {
                    if (!owner.Value) continue;
                    try { new Harmony(owner.Key).Unpatch(original, HarmonyPatchType.All, owner.Key); }
                    catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus benchmark: can't lift " + owner.Key + " from " + Name(original) + ": " + error.Message); }
                }
                Patches left = Harmony.GetPatchInfo(original);
                if (left != null)
                    foreach (var entry in All(left))
                        if (Quiet(entry.Value))
                            try { new Harmony(entry.Value.owner).Unpatch(original, entry.Value.PatchMethod); }
                            catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus benchmark: can't lift " + Name(entry.Value.PatchMethod) + ": " + error.Message); }
                // Only what really came off is put back.
                left = Harmony.GetPatchInfo(original);
                var still = new HashSet<MethodInfo>();
                if (left != null) foreach (var entry in All(left)) still.Add(entry.Value.PatchMethod);
                foreach (Lifted l in mine) if (!still.Contains(l.Patch.PatchMethod)) patches.Add(l);
            }
        }

        private static void MuteHandlers()
        {
            foreach (string name in SceneEvents)
            {
                FieldInfo field = typeof(SceneManager).GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                Delegate all = field != null ? field.GetValue(null) as Delegate : null;
                if (all == null) continue;
                Delegate kept = all;
                foreach (Delegate d in all.GetInvocationList())
                {
                    if (d.Method == null || d.Method.DeclaringType == null || !quiet.Contains(d.Method.DeclaringType.Assembly)) continue;
                    kept = Delegate.Remove(kept, d);
                    handlers.Add(new KeyValuePair<FieldInfo, Delegate>(field, d));
                }
                if (kept != all) field.SetValue(null, kept);
            }
        }

        // ---- putting back ----------------------------------------------------------------------------

        /// <summary>Puts every other mod back as it was. Nothing happens when nothing is set aside.</summary>
        internal static void Resume()
        {
            if (quiet == null) return;
            var clock = Stopwatch.StartNew();
            int restored = 0, failed = 0;

            foreach (Behaviour b in switchedOff)
                try { if (b != null) b.enabled = true; } catch (Exception) { }
            switchedOff.Clear();

            foreach (var h in handlers)
                try { h.Key.SetValue(null, Delegate.Combine(h.Key.GetValue(null) as Delegate, h.Value)); }
                catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus benchmark (putting back a scene handler): " + error.Message); }
            handlers.Clear();

            // Within each kind of patch, in the order they were first made, so equal priorities
            // keep running in the same order as before.
            patches.Sort(delegate(Lifted a, Lifted b)
            {
                int c = a.Type.CompareTo(b.Type);
                return c != 0 ? c : a.Patch.index.CompareTo(b.Patch.index);
            });
            foreach (Lifted l in patches)
            {
                try
                {
                    Patch p = l.Patch;
                    var method = new HarmonyMethod(p.PatchMethod, p.priority, p.before, p.after, p.debug) { wrapTryCatch = p.wrapTryCatch };
                    PatchProcessor processor = new Harmony(p.owner).CreateProcessor(l.Original);
                    switch (l.Type)
                    {
                        case HarmonyPatchType.Prefix: processor.AddPrefix(method); break;
                        case HarmonyPatchType.Postfix: processor.AddPostfix(method); break;
                        case HarmonyPatchType.Transpiler: processor.AddTranspiler(method); break;
                        case HarmonyPatchType.Finalizer: processor.AddFinalizer(method); break;
                        case HarmonyPatchType.ILManipulator: processor.AddILManipulator(method); break;
                        default: continue;
                    }
                    processor.Patch();
                    restored++;
                }
                catch (Exception error)
                {
                    failed++;
                    Plugin.Log.LogError("Graphics Plus benchmark: can't put back " + l.Patch.owner + "'s " + Name(l.Patch.PatchMethod) + " on " + Name(l.Original) + ": " + error.Message);
                }
            }
            patches.Clear();
            quiet = null;
            Plugin.Log.LogInfo("Graphics Plus benchmark: other mods put back (" + restored + " patches" + (failed > 0 ? ", " + failed + " failed" : "")
                + "), in " + clock.ElapsedMilliseconds + " ms.");
        }

        private static string Name(MethodBase m)
        {
            return m == null ? "?" : (m.DeclaringType != null ? m.DeclaringType.FullName + "." : "") + m.Name;
        }
    }
}
