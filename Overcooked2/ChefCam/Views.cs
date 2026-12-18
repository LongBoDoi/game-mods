using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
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
    /// post-processing. With two or more views, or a view on another monitor, each also gets a UI camera that
    /// draws its own hover icons; the HUD is one per monitor (<see cref="UiMirror"/>). Only kitchens have the game's
    /// MultiplayerCamera, so menus and the world map are never touched.
    /// </summary>
    internal static class Views
    {
        internal sealed class View
        {
            internal PlayerInputLookup.Player Player;
            internal int Slot;       // which player on this PC (0-based, in player order): picks the Distance setting
            internal readonly List<PlayerControls> Chefs = new List<PlayerControls>();
            internal bool OneChef;   // EveryChef: always Chefs[0], never the player's selected chef
            internal Camera World;
            internal Camera Ui;
            internal int Display;
            internal Rect Rect;
            internal Vector3 Pos;   // the view's own position: never read back from the camera, which the game may move
            internal Vector3 Velocity;
            internal Vector3 Focus;     // the floor point the view centres on: trails the chef with some slack (see Follow)
            internal bool HasFocus;
        }

        internal static readonly List<View> All = new List<View>();
        internal static Camera Main { get { return s_main; } }

        private static Camera s_main;
        private static Rect s_mainRect;
        private static int s_mainDisplay;
        private static Vector3 s_mainLocalPos;
        private static Quaternion s_mainLocalRot;
        private static Quaternion s_rotation;
        private static FixedAspectRatioManager s_ratio;
        private static GenericVoid<Rect, float, float> s_ratioCallback;
        private static Camera s_clear;   // clears the main window when no view is on it
        private static float s_distance;
        private static float s_mainFar;
        private static float s_floor;
        private static Vector3 s_center;   // the floor point the kitchen camera looked at when the views began (not following)
        private static string s_key;
        private static float s_nextScan;
        private static bool s_broken;
        private static string s_lastError;
        private static PlayerSwitchingManager s_switching;
        private static readonly List<Held> s_paused = new List<Held>();

        /// <summary>A game camera script kept off while the views run, and whether the game wants it on.</summary>
        private sealed class Held
        {
            internal Behaviour B;
            internal bool On;
        }

        private static readonly FieldInfo RatioManager = AccessTools.Field(typeof(FixedAspectRatioCamera), "m_ratioManager");
        private static readonly MethodInfo RatioChanged = AccessTools.Method(typeof(FixedAspectRatioCamera), "OnResolutionChanged");

        internal static void Tick()
        {
            if (s_broken) { Stop(); return; }
            ViewMode mode = Plugin.Current;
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
            KeepPaused();
            Follow();
            if (All[0].Ui != null) UiMirror.Tick();
        }

        /// <summary>Called when something failed: everything goes back to the game's camera until a setting changes or the
        /// next scene. The same error coming back after a setting change isn't logged again.</summary>
        internal static void Fail(Exception error)
        {
            if (s_broken) return;
            s_broken = true;
            string text = error.ToString();
            if (text == s_lastError) return;
            s_lastError = text;
            Plugin.Log.LogError("Chef Cam turned itself off until a setting changes or the next level: " + text);
        }

        internal static void SceneChanged()
        {
            Stop();
            s_broken = false;
            s_lastError = null;
        }

        /// <summary>A setting changed: look again on the next frame (not up to half a second later) and give a failed
        /// state another try.</summary>
        internal static void Poke()
        {
            s_nextScan = 0f;
            s_broken = false;
        }

        /// <summary>The World camera of the view under the mouse and the mouse in that camera's pixels (what
        /// ScreenPointToRay takes), on whichever monitor it is; false when no view is under it. Other mods call it by name.</summary>
        internal static bool Mouse(out Camera world, out Vector3 pixel)
        {
            world = null;
            Vector3 at = Displays.Cursor();
            pixel = new Vector3(at.x, at.y, 0f);
            int display = (int)at.z;
            foreach (View v in All)
                if (v.Display == display && v.World != null && v.World.pixelRect.Contains(pixel))
                {
                    world = v.World;
                    return true;
                }
            return false;
        }

        /// <summary>Who is playing on this PC; rebuilds the views when that or a setting changed.</summary>
        private static void Rescan(Camera main, MultiplayerCamera rig, ViewMode mode)
        {
            bool everyChef = Plugin.EveryChef.Value;
            var views = new List<View>();
            foreach (PlayerIDProvider provider in Object.FindObjectsOfType<PlayerIDProvider>().OrderBy(p => (int)p.GetID()).ThenBy(p => p.GetInstanceID()))
            {
                if (!provider.IsLocallyControlled()) continue;
                if (provider.GetID() >= PlayerInputLookup.Player.Five) continue;   // Chef Bots' computer chefs: nobody watches them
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

            string key = mode + "|" + Plugin.PlayerMonitors.Value + "|" + everyChef + "|" + Display.displays.Length + "|"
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
            s_mainLocalPos = main.transform.localPosition;
            s_mainLocalRot = main.transform.localRotation;
            s_rotation = main.transform.rotation;
            s_mainFar = main.farClipPlane;
            s_switching = Object.FindObjectOfType<PlayerSwitchingManager>();

            // The game's camera scripts would move it back and reset its viewport every frame.
            Pause(rig);
            foreach (Behaviour b in main.GetComponents<Behaviour>())
                if (b is FixedAspectRatioCamera || b is LockCameraAspectRatio) Pause(b);
            // Paused, FixedAspectRatioCamera still resets the viewport on every screen size change (a monitor opening,
            // alt-tab, a window resize): take it off the game's list until the views end.
            var ratioCam = main.GetComponent<FixedAspectRatioCamera>();
            s_ratio = ratioCam != null ? RatioManager.GetValue(ratioCam) as FixedAspectRatioManager : null;
            if (s_ratio != null)
            {
                s_ratioCallback = (GenericVoid<Rect, float, float>)Delegate.CreateDelegate(typeof(GenericVoid<Rect, float, float>), ratioCam, RatioChanged);
                s_ratio.UnregisterOnResolutionChanged(s_ratioCallback);
            }

            // How far ahead of the camera the kitchen floor is: each view keeps that distance to its chef.
            Vector3 forward = main.transform.forward;
            s_floor = views[0].Chefs[0].transform.position.y;
            s_distance = forward.y < -0.1f ? (main.transform.position.y - s_floor) / -forward.y : 10f;
            s_center = main.transform.position + forward * s_distance;

            var displays = new int[views.Count];
            var rects = new Rect[views.Count];
            // Only the Windows player opens extra monitors reliably: on the Mac, Display.Activate can abort the game.
            Place(mode, Plugin.PlayerMonitors.Value, Application.platform == RuntimePlatform.WindowsPlayer ? Display.displays.Length : 1, displays, rects);
            bool split = views.Count > 1 || displays.Any(d => d != 0);
            for (int i = 0; i < views.Count; i++)
            {
                View v = views[i];
                v.Slot = views.Select(w => w.Player).Distinct().TakeWhile(p => p != v.Player).Count();
                v.Display = displays[i];
                v.Rect = rects[i];
                v.Pos = main.transform.position;
                if (v.Display > 0 && !Display.displays[v.Display].active) Display.displays[v.Display].Activate();
                v.World = i == 0 ? main : Copy(main, i);
                v.World.rect = v.Rect;
                v.World.targetDisplay = v.Display;
                v.World.ResetAspect();
                if (split) v.Ui = UiCamera(i, v);
                All.Add(v);
            }
            if (split) UiMirror.Start();
            else UiMirror.Letterbox(true);   // the one view fills the window: the game's 16:9 bars would cover its edges
            // Nothing else draws on the main window then: without this it keeps smearing its last frame under the menus.
            if (!displays.Contains(0)) s_clear = ClearCamera();
            Plugin.Log.LogInfo("Chef Cam: " + string.Join("; ", All.Select(v =>
                "player " + ((int)v.Player + 1) + " (" + string.Join(", ", v.Chefs.Select(c => c.name).ToArray()) + ") on display " + (v.Display + 1) + " " + v.Rect).ToArray())
                + ", distance " + s_distance.ToString("0.0"));
        }

        internal static void Stop()
        {
            UiMirror.Stop();
            UiMirror.Letterbox(false);
            foreach (View v in All)
            {
                if (v.World != null && v.World != s_main) Object.Destroy(v.World.gameObject);
                if (v.Ui != null) Object.Destroy(v.Ui.gameObject);
            }
            All.Clear();
            if (s_clear != null) Object.Destroy(s_clear.gameObject);
            s_clear = null;
            if (s_main != null)
            {
                s_main.rect = s_mainRect;
                s_main.targetDisplay = s_mainDisplay;
                s_main.ResetAspect();
                s_main.transform.localPosition = s_mainLocalPos;
                s_main.transform.localRotation = s_mainLocalRot;
                s_main.farClipPlane = s_mainFar;
            }
            // Only while the kitchen's camera lives: after a scene change a dead callback would throw on the next resize
            // and keep the new scene's camera and HUD from hearing of it.
            Object target = s_ratioCallback != null ? s_ratioCallback.Target as Object : null;
            if (s_ratio != null && target != null)
            {
                s_ratio.RegisterOnResolutionChanged(s_ratioCallback);
                if (s_main != null) s_ratio.InitialiseComponent(s_ratioCallback);   // the viewport for the screen as it is now
            }
            s_ratio = null;
            s_ratioCallback = null;
            foreach (Held h in s_paused)
                if (h.B != null) h.B.enabled = h.On;
            s_paused.Clear();
            s_main = null;
            s_key = null;
            s_switching = null;
        }

        /// <summary>Takes a game camera script, on or off: the game may switch it on later (the group camera after the intro).</summary>
        private static void Pause(Behaviour b)
        {
            if (b == null) return;
            s_paused.Add(new Held { B = b, On = b.enabled });
            b.enabled = false;
        }

        /// <summary>Whatever the game switched back on goes off again, remembered for when the views end.</summary>
        private static void KeepPaused()
        {
            foreach (Held h in s_paused)
                if (h.B != null && h.B.enabled)
                {
                    h.On = true;
                    h.B.enabled = false;
                }
        }

        /// <summary>Each view from its own state only: whatever the game does to the kitchen camera (its group framing
        /// moving the parent, shakes, viewport resets) never reaches a view, and no view reads another.</summary>
        private static void Follow()
        {
            float dt = Time.unscaledDeltaTime;
            bool follow = Plugin.Enabled.Value;
            Steadiness s = Steadiness.Of(Plugin.Follow.Value);
            foreach (View v in All)
            {
                // Each player's own distance (Plugin.Distance): a change glides over like any other move.
                float zoom = Plugin.DistanceOf(v.Slot);
                Vector3 back = s_rotation * Vector3.forward * (s_distance * zoom);
                float far = s_mainFar * Mathf.Max(1f, zoom);   // a farther camera still reaches the far side of the kitchen
                if (v.World.farClipPlane != far) v.World.farClipPlane = far;
                Transform chef = follow ? Target(v) : null;
                if (!follow)
                {
                    // Not following: the kitchen camera's starting picture at this player's distance; through Aim so LastFrontier still pans it.
                    v.Pos = Vector3.SmoothDamp(v.Pos, Aim(s_center) - back, ref v.Velocity, s.Smooth, s.MaxSpeed, dt);
                    v.HasFocus = false;   // switched back on: cut straight to the chef
                }
                else if (chef != null)
                {
                    // shortcut: the floor height is taken once per level, so a chef falling or jumping doesn't drag the
                    // camera down; a kitchen with floors at different heights would need the chef's height when grounded.
                    Vector3 own = new Vector3(chef.position.x, s_floor, chef.position.z);
                    Vector3 aim = Aim(chef.position);
                    // A respawn or a teleport: cut to it rather than sweep across the kitchen.
                    if (!v.HasFocus || (aim - v.Focus).sqrMagnitude > 64f)
                    {
                        v.Focus = aim;
                        v.HasFocus = true;
                        v.Pos = aim - back;
                        v.Velocity = Vector3.zero;
                    }
                    else
                    {
                        // Aim moved off the chef (LastFrontier's chapter pans): go exactly there. Otherwise the chef walks
                        // about inside a box round the focus without moving it, the focus drifts slowly back onto them,
                        // and only a chef leaving the box pushes it along: small steps at a station don't move the picture.
                        if (aim != own || s.Slack <= 0f) v.Focus = aim;
                        else
                        {
                            Vector3 f = Vector3.Lerp(v.Focus, own, 1f - Mathf.Exp(-dt / s.Recentre));
                            float sx = s.Slack, sz = s.Slack * 0.7f;   // the view is tilted: less floor fits top to bottom
                            f.x = Mathf.Clamp(f.x, own.x - sx, own.x + sx);
                            f.z = Mathf.Clamp(f.z, own.z - sz, own.z + sz);
                            v.Focus = f;
                        }
                        v.Pos = Vector3.SmoothDamp(v.Pos, v.Focus - back, ref v.Velocity, s.Smooth, s.MaxSpeed, dt);
                    }
                }
                v.World.transform.SetPositionAndRotation(v.Pos, s_rotation);
                if (v.World.rect != v.Rect) v.World.rect = v.Rect;
                if (v.World.targetDisplay != v.Display) v.World.targetDisplay = v.Display;
            }
        }

        /// <summary>How the views follow their chefs, for each <see cref="FollowStyle"/>.</summary>
        private struct Steadiness
        {
            internal float Slack;     // metres the chef can move from the focus (across; 70% of it up and down) before it moves
            internal float Recentre;  // seconds for the focus to drift most of the way back onto a chef inside the box
            internal float Smooth;    // seconds for the camera to glide to the focus
            internal float MaxSpeed;  // metres a second

            internal static Steadiness Of(FollowStyle style)
            {
                switch (style)
                {
                    case FollowStyle.Tight: return new Steadiness { Slack = 0f, Recentre = 1f, Smooth = 0.15f, MaxSpeed = Mathf.Infinity };
                    case FollowStyle.Normal: return new Steadiness { Slack = 1f, Recentre = 1.2f, Smooth = 0.3f, MaxSpeed = 20f };
                    default: return new Steadiness { Slack = 1.8f, Recentre = 2f, Smooth = 0.45f, MaxSpeed = 14f };
                }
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
            // The game's chef switching throws for a player whose chef is gone: then the view keeps to its own chefs.
            if (!v.OneChef && s_switching != null)
                try { chef = s_switching.SelectedAvatar(v.Player); }
                catch (NullReferenceException) { }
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

        private static Camera ClearCamera()
        {
            var go = new GameObject("ChefCam clear display 1");
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;
            camera.depth = -100;
            camera.useOcclusionCulling = false;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.targetDisplay = 0;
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

        internal static Rect Cell(int k, int shared)
        {
            if (shared <= 1) return new Rect(0f, 0f, 1f, 1f);
            if (shared == 2) return new Rect(k * 0.5f, 0f, 0.5f, 1f);
            if (shared == 3 && k == 2) return new Rect(0f, 0f, 1f, 0.5f);   // no empty quarter, which nothing would clear
            return new Rect((k % 2) * 0.5f, k < 2 ? 0.5f : 0f, 0.5f, 0.5f);
        }
    }
}
