using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ChefCam
{
    /// <summary>
    /// Fixes for code that assumes one screen. Once a second monitor is open (Windows): Unity's own
    /// Display.RelativeMouseAt, which every UI raycaster asks which monitor the mouse is on, only gets it right for a
    /// full-screen game at the main monitor's own resolution; and every OnGUI is drawn again on each open monitor,
    /// where it can't be clicked. In kitchens, HostUtilities' mouse ping and object hiding aim through view 1 wherever
    /// the mouse is. Each patch is skipped when its target is missing or can't be patched.
    /// </summary>
    internal static class Patches
    {
        private static Harmony s_harmony;
        private static readonly HashSet<MethodBase> s_onGui = new HashSet<MethodBase>();

        private static Harmony Harmony
        {
            get
            {
                if (s_harmony == null) s_harmony = new Harmony(Plugin.Id);
                return s_harmony;
            }
        }

        /// <summary>Called once, when a second display is first open.</summary>
        internal static void SecondaryDisplays()
        {
            try
            {
                Harmony.Patch(AccessTools.Method(typeof(Display), "RelativeMouseAt", new[] { typeof(Vector3) }),
                    prefix: new HarmonyMethod(typeof(Patches), "RelativeMouseAt"));
            }
            catch (Exception error) { Plugin.Log.LogWarning("Không sửa được vị trí chuột trên các màn hình: " + error.Message); }

            // IMGUI input only ever arrives for the main monitor, so draw it only there.
            var prefix = new HarmonyMethod(typeof(Patches), "MainDisplayOnly");
            int count = 0;
            try
            {
                foreach (Assembly assembly in Chainloader.PluginInfos.Values.Where(p => p.Instance != null).Select(p => p.Instance.GetType().Assembly).Distinct())
                    foreach (Type type in TypesOf(assembly))
                    {
                        // A type touching a missing optional assembly can throw here: skip just that type.
                        try
                        {
                            if (type == null || type.ContainsGenericParameters || !typeof(MonoBehaviour).IsAssignableFrom(type)) continue;
                            MethodInfo onGui = type.GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                            if (onGui == null || onGui.IsAbstract || !s_onGui.Add(onGui)) continue;
                            Harmony.Patch(onGui, prefix: prefix);
                            count++;
                        }
                        catch (Exception error) { Plugin.Log.LogWarning("Bỏ qua OnGUI của " + (type != null ? type.FullName : "?") + ": " + error.Message); }
                    }
            }
            catch (Exception error) { Plugin.Log.LogWarning("Không duyệt hết được các plugin để chặn OnGUI: " + error.Message); }
            Plugin.Log.LogInfo("Giao diện OnGUI của " + count + " lớp chỉ vẽ trên màn hình chính.");
        }

        /// <summary>HostUtilities' collision ping and "hide object under mouse": through the view under the mouse. Called once at start.</summary>
        internal static void HostUtilities()
        {
            var transpiler = new HarmonyMethod(typeof(Patches), "UseViewMouse");
            foreach (string[] target in new[]
            {
                new[] { "HostUtilities.GameplayCollisionPing", "TryGetMouseWorldPoint" },
                new[] { "HostUtilities.GameplayMouseObjectHider", "HideObjectUnderMouse" },
            })
            {
                Type type = AccessTools.TypeByName(target[0]);
                MethodInfo method = type != null ? AccessTools.Method(type, target[1]) : null;
                if (method == null) continue;
                try { Harmony.Patch(method, transpiler: transpiler); }
                catch (Exception error) { Plugin.Log.LogWarning("Không sửa được " + target[0] + "." + target[1] + " cho các góc nhìn: " + error.Message); }
            }
        }

        private static IEnumerable<Type> TypesOf(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException partial) { return partial.Types; }
            catch (Exception) { return new Type[0]; }
        }

        // ---- the patches ----

        private static bool RelativeMouseAt(Vector3 inputMouseCoordinates, ref Vector3 __result)
        {
            try
            {
                // Only the mouse: anything else asked about keeps Unity's answer.
                Vector3 mouse = Input.mousePosition;
                if (inputMouseCoordinates.x != mouse.x || inputMouseCoordinates.y != mouse.y) return true;
                __result = Displays.Cursor();
                return false;
            }
            catch (Exception) { return true; }
        }

        private static bool MainDisplayOnly()
        {
            Event e = Event.current;
            return e == null || e.displayIndex == 0;
        }

        private static readonly MethodInfo CameraMain = AccessTools.PropertyGetter(typeof(Camera), "main");
        private static readonly MethodInfo InputMouse = AccessTools.PropertyGetter(typeof(Input), "mousePosition");

        private static IEnumerable<CodeInstruction> UseViewMouse(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction c in code)
            {
                if (c.opcode == OpCodes.Call && Equals(c.operand, CameraMain)) c.operand = AccessTools.Method(typeof(Patches), "MouseCamera");
                else if (c.opcode == OpCodes.Call && Equals(c.operand, InputMouse)) c.operand = AccessTools.Method(typeof(Patches), "MousePosition");
                yield return c;
            }
        }

        private static int s_mouseFrame = -1;
        private static Camera s_mouseCamera;
        private static Vector3 s_mousePixel;

        /// <summary>Camera.main for HostUtilities: the view under the mouse, none when the mouse is on no view, and
        /// Camera.main itself without views.</summary>
        private static Camera MouseCamera()
        {
            ReadMouse();
            return s_mouseCamera;
        }

        /// <summary>Input.mousePosition for HostUtilities: in the pixels of <see cref="MouseCamera"/>.</summary>
        private static Vector3 MousePosition()
        {
            ReadMouse();
            return s_mousePixel;
        }

        private static void ReadMouse()
        {
            if (s_mouseFrame == Time.frameCount) return;   // the camera and the point come from the same look
            s_mouseFrame = Time.frameCount;
            s_mouseCamera = Camera.main;
            s_mousePixel = Input.mousePosition;
            if (Views.All.Count == 0) return;
            Camera world;
            Vector3 pixel;
            try
            {
                if (!Views.Mouse(out world, out pixel)) world = null;
            }
            catch (Exception) { return; }
            s_mouseCamera = world;
            if (world != null) s_mousePixel = pixel;
        }
    }
}
