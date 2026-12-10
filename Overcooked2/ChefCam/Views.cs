using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.PostProcessing;
using Object = UnityEngine.Object;

namespace ChefCam
{
    /// <summary>
    /// One view per player on this PC (or per chef, with EveryChef): a camera that keeps the
    /// kitchen camera's angle and distance and stays centred on that chef, drawn into its own part
    /// of a display. The first view is the kitchen camera itself (Camera.main, so the game's sound
    /// and anything reading Camera.main keep working); the others are copies with the same
    /// post-processing. With two or more views each also gets a UI camera that draws its own hover
    /// icons; the HUD is one per monitor (<see cref="UiMirror"/>). Only kitchens have the game's MultiplayerCamera, so
    /// menus and the world map are never touched.
    /// </summary>
    internal static class Views
    {
        internal sealed class View
        {
            internal PlayerInputLookup.Player Player;
            internal readonly List<PlayerControls> Chefs = new List<PlayerControls>();
            internal bool OneChef;   // EveryChef: always Chefs[0], never the player's selected chef
            internal Camera World;
            internal Camera Ui;
            internal int Display;
            internal Rect Rect;
            internal Vector3 Velocity;
        }

        internal static readonly List<View> All = new List<View>();
        internal static Camera Main { get { return s_main; } }

        private static Camera s_main;
        private static Rect s_mainRect;
        private static int s_mainDisplay;
        private static float s_distance;
        private static float s_floor;
        private static string s_key;
        private static float s_nextScan;
        private static bool s_broken;
        private static PlayerSwitchingManager s_switching;
        private static readonly List<Behaviour> s_paused = new List<Behaviour>();

        internal static void Tick()
        {
            if (s_broken) { Stop(); return; }
            ViewMode mode = Plugin.Mode.Value;
            Camera main = mode == ViewMode.Off ? null : Camera.main;
            MultiplayerCamera rig = main != null ? main.GetComponentInParent<MultiplayerCamera>() : null;
            if (rig == null && s_main == null) return;
            if (rig == null || (s_main != null && main != s_main)) { Stop(); return; }

            if (Time.unscaledTime >= s_nextScan)
            {
                s_nextScan = Time.unscaledTime + 0.5f;
                Rescan(main, rig, mode);
            }
            if (All.Count == 0) return;
            Follow();
            if (All.Count > 1) UiMirror.Tick();
        }

        /// <summary>Called when something failed: everything goes back to the game's camera until the next scene.</summary>
        internal static void Fail(Exception error)
        {
            if (s_broken) return;
            s_broken = true;
            Plugin.Log.LogError("Chef Cam turned itself off until the next level: " + error);
        }

        internal static void SceneChanged()
        {
            Stop();
            s_broken = false;
        }

        /// <summary>Who is playing on this PC; rebuilds the views when that or a setting changed.</summary>
        private static void Rescan(Camera main, MultiplayerCamera rig, ViewMode mode)
        {
            bool everyChef = Plugin.EveryChef.Value;
            var views = new List<View>();
            foreach (PlayerIDProvider provider in Object.FindObjectsOfType<PlayerIDProvider>().OrderBy(p => (int)p.GetID()).ThenBy(p => p.name))
            {
                if (!provider.IsLocallyControlled()) continue;
                PlayerControls chef = provider.GetComponent<PlayerControls>();
                if (chef == null) continue;
                View view = everyChef ? null : views.FirstOrDefault(v => v.Player == provider.GetID());
                if (view == null)
                {
                    view = new View { Player = provider.GetID(), OneChef = everyChef };
                    views.Add(view);
                }
                view.Chefs.Add(chef);
            }

            string key = mode + "|" + Plugin.PlayerMonitors.Value + "|" + Display.displays.Length + "|"
                + string.Join(",", views.Select(v => (int)v.Player + ":" + string.Join("+", v.Chefs.Select(c => c.GetInstanceID().ToString()).ToArray())).ToArray());
            if (key == s_key) return;
            Stop();
            s_key = key;
            if (views.Count > 0) Start(main, rig, mode, views);
        }

        private static void Start(Camera main, MultiplayerCamera rig, ViewMode mode, List<View> views)
        {
            s_main = main;
            s_mainRect = main.rect;
            s_mainDisplay = main.targetDisplay;
            s_switching = Object.FindObjectOfType<PlayerSwitchingManager>();

            // The game's camera scripts would move it back and reset its viewport every frame.
            Pause(rig);
            foreach (Behaviour b in main.GetComponents<Behaviour>())
                if (b is FixedAspectRatioCamera || b is LockCameraAspectRatio) Pause(b);

            // How far ahead of the camera the kitchen floor is: each view keeps that distance to its chef.
            Vector3 forward = main.transform.forward;
            s_floor = views[0].Chefs[0].transform.position.y;
            s_distance = forward.y < -0.1f ? (main.transform.position.y - s_floor) / -forward.y : 10f;

            var displays = new int[views.Count];
            var rects = new Rect[views.Count];
            // Only the Windows player opens extra monitors reliably: on the Mac, Display.Activate can abort the game.
            Place(mode, Plugin.PlayerMonitors.Value, Application.platform == RuntimePlatform.WindowsPlayer ? Display.displays.Length : 1, displays, rects);
            bool split = views.Count > 1;
            for (int i = 0; i < views.Count; i++)
            {
                View v = views[i];
                v.Display = displays[i];
                v.Rect = rects[i];
                if (v.Display > 0 && !Display.displays[v.Display].active) Display.displays[v.Display].Activate();
                v.World = i == 0 ? main : Copy(main, i);
                v.World.rect = v.Rect;
                v.World.targetDisplay = v.Display;
                v.World.ResetAspect();
                if (split) v.Ui = UiCamera(i, v);
                All.Add(v);
            }
            if (split) UiMirror.Start();
            Plugin.Log.LogInfo("Chef Cam: " + string.Join("; ", All.Select(v =>
                "player " + ((int)v.Player + 1) + " (" + string.Join(", ", v.Chefs.Select(c => c.name).ToArray()) + ") on display " + (v.Display + 1) + " " + v.Rect).ToArray())
                + ", distance " + s_distance.ToString("0.0"));
        }

        internal static void Stop()
        {
            UiMirror.Stop();
            foreach (View v in All)
            {
                if (v.World != null && v.World != s_main) Object.Destroy(v.World.gameObject);
                if (v.Ui != null) Object.Destroy(v.Ui.gameObject);
            }
            All.Clear();
            if (s_main != null)
            {
                s_main.rect = s_mainRect;
                s_main.targetDisplay = s_mainDisplay;
                s_main.ResetAspect();
            }
            foreach (Behaviour b in s_paused)
                if (b != null) b.enabled = true;
            s_paused.Clear();
            s_main = null;
            s_key = null;
            s_switching = null;
        }

        private static void Pause(Behaviour b)
        {
            if (b == null || !b.enabled) return;
            b.enabled = false;
            s_paused.Add(b);
        }

        private static void Follow()
        {
            Quaternion rotation = s_main.transform.rotation;
            Vector3 back = rotation * Vector3.forward * s_distance;
            float dt = Time.unscaledDeltaTime;
            foreach (View v in All)
            {
                Transform chef = Target(v);
                if (chef == null) continue;
                Transform t = v.World.transform;
                if (v.World != s_main) t.rotation = rotation;
                // shortcut: the floor height is taken once per level, so a chef falling or jumping doesn't drag the
                // camera down; a kitchen with floors at different heights would need the chef's height when grounded.
                Vector3 want = Aim(chef.position) - back;
                // A respawn or a teleport: cut to it rather than sweep across the kitchen.
                if ((want - t.position).sqrMagnitude > 64f)
                {
                    t.position = want;
                    v.Velocity = Vector3.zero;
                }
                else t.position = Vector3.SmoothDamp(t.position, want, ref v.Velocity, 0.15f, Mathf.Infinity, dt);
            }
        }

        /// <summary>The point a view centres on: its chef, at the kitchen floor's height. LastFrontier patches it
        /// by name (ChefCam.Views:Aim) to pan to what a new chapter opens, and reads <see cref="All"/>' World and Ui cameras for its labels.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]   // a Harmony patch on an inlined method would never run
        internal static Vector3 Aim(Vector3 chef)
        {
            return new Vector3(chef.x, s_floor, chef.z);
        }

        /// <summary>The chef the player controls now (the game's chef switching picks between their two).</summary>
        private static Transform Target(View v)
        {
            PlayerControls chef = null;
            if (!v.OneChef && s_switching != null) chef = s_switching.SelectedAvatar(v.Player);
            if (chef == null) chef = v.Chefs.FirstOrDefault(c => c != null);
            return chef != null ? chef.transform : null;
        }

        private static Camera Copy(Camera main, int index)
        {
            var go = new GameObject("ChefCam view " + (index + 1));
            go.transform.position = main.transform.position;
            go.transform.rotation = main.transform.rotation;
            Camera camera = go.AddComponent<Camera>();
            camera.CopyFrom(main);
            if (main.GetComponent<FlareLayer>() != null) go.AddComponent<FlareLayer>();
            PostProcessingBehaviour post = main.GetComponent<PostProcessingBehaviour>();
            if (post != null) go.AddComponent<PostProcessingBehaviour>().profile = post.profile;
            return camera;
        }

        private static Camera UiCamera(int index, View v)
        {
            var go = new GameObject("ChefCam UI " + (index + 1));
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Depth;
            camera.cullingMask = 1 << 5;   // the UI layer; UiMirror adds the layers of the canvases it moves here
            camera.depth = 90 + index;
            camera.orthographic = true;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 1000f;
            camera.useOcclusionCulling = false;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.rect = v.Rect;
            camera.targetDisplay = v.Display;
            return camera;
        }

        /// <summary>
        /// The display and the part of it each view gets. Split screen: all on display 0. Monitors:
        /// view i on the monitor PlayerMonitors names for it (1-based), else monitor i, wrapping round
        /// when there are fewer monitors. Views sharing a display split it: two side by side, three as two
        /// on top and one across the bottom, four in a 2x2 grid (left to right, top to bottom).
        /// </summary>
        internal static void Place(ViewMode mode, string monitors, int displayCount, int[] display, Rect[] rect)
        {
            string[] wanted = (monitors ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            int count = display.Length, displays = Math.Max(1, displayCount);
            for (int i = 0; i < count; i++)
            {
                int d = i;
                int n;
                if (i < wanted.Length && int.TryParse(wanted[i], out n) && n >= 1) d = n - 1;
                display[i] = mode == ViewMode.Monitors ? d % displays : 0;
            }
            for (int i = 0; i < count; i++)
            {
                int k = 0, shared = 0;
                for (int j = 0; j < count; j++)
                {
                    if (display[j] != display[i]) continue;
                    if (j < i) k++;
                    shared++;
                }
                rect[i] = Cell(k, shared);
            }
        }

        private static Rect Cell(int k, int shared)
        {
            if (shared <= 1) return new Rect(0f, 0f, 1f, 1f);
            if (shared == 2) return new Rect(k * 0.5f, 0f, 0.5f, 1f);
            if (shared == 3 && k == 2) return new Rect(0f, 0f, 1f, 0.5f);   // no empty quarter, which nothing would clear
            return new Rect((k % 2) * 0.5f, k < 2 ? 0.5f : 0f, 0.5f, 0.5f);
        }
    }
}
