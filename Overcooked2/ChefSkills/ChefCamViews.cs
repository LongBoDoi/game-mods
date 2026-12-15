using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefSkills
{
    /// <summary>
    /// ChefCam's views (read by name: ChefCam is optional). While it gives every view its own UI camera
    /// (split screen, or a view on another monitor), what belongs to a player (the skill bar, the details
    /// card) goes in that player's view, and the words over the kitchen in every view that sees them, on
    /// canvases of the views' UI cameras. A screen-wide canvas would line up with no view: ChefCam copies
    /// it onto every monitor at the main monitor's positions.
    /// </summary>
    internal static class ChefCamViews
    {
        internal sealed class View
        {
            internal Camera World, Ui;
            internal int Display;
            /// <summary>The view's part of its monitor (fractions).</summary>
            internal Rect Rect;
            internal PlayerInputLookup.Player Player;
            /// <summary>The chefs (PlayerControls) it follows; null if ChefCam doesn't say.</summary>
            internal IList Chefs;
        }

        private static readonly List<View> s_views = new List<View>();
        // Read every frame: the View objects are reused rather than made again.
        private static readonly List<View> s_pool = new List<View>();
        private static int s_frame = -1;
        private static bool s_looked;
        private static FieldInfo s_all, s_world, s_ui, s_player, s_chefs;

        /// <summary>ChefCam's views this frame when each has its own UI camera; empty otherwise (draw screen-wide then).</summary>
        internal static List<View> Current()
        {
            if (s_frame == Time.frameCount) return s_views;
            s_frame = Time.frameCount;
            s_views.Clear();
            try
            {
                Read();
            }
            catch (Exception error)
            {
                s_views.Clear();
                SpecialRuntime.Fail("ChefCamViews", error);
            }
            return s_views;
        }

        private static void Read()
        {
            if (!s_looked)
            {
                s_looked = true;
                Type views = AccessTools.TypeByName("ChefCam.Views");
                Type view = AccessTools.TypeByName("ChefCam.Views+View");
                if (views != null && view != null)
                {
                    s_all = AccessTools.Field(views, "All");
                    s_world = AccessTools.Field(view, "World");
                    s_ui = AccessTools.Field(view, "Ui");
                    s_player = AccessTools.Field(view, "Player");
                    s_chefs = AccessTools.Field(view, "Chefs");
                }
                if (s_all == null || s_world == null || s_ui == null) s_all = null;
                else Plugin.Log.LogInfo("Chef Skills: có Chef Cam, thanh kỹ năng và chữ sẽ hiện trong từng góc nhìn.");
            }
            IList all = s_all != null ? s_all.GetValue(null) as IList : null;
            if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                object item = all[i];
                var world = s_world.GetValue(item) as Camera;
                var ui = s_ui.GetValue(item) as Camera;
                if (world == null || ui == null)
                {
                    s_views.Clear();
                    return;
                }
                if (i == s_pool.Count) s_pool.Add(new View());
                View view = s_pool[i];
                view.World = world;
                view.Ui = ui;
                view.Display = ui.targetDisplay;
                view.Rect = ui.rect;
                view.Player = s_player != null ? (PlayerInputLookup.Player)s_player.GetValue(item) : default(PlayerInputLookup.Player);
                view.Chefs = s_chefs != null ? s_chefs.GetValue(item) as IList : null;
                s_views.Add(view);
            }
        }

        /// <summary>The view the player of <paramref name="chef"/> looks through: the one following that chef, else the player's own; null for none.</summary>
        internal static View Of(GameObject chef, PlayerInputLookup.Player player)
        {
            List<View> views = Current();
            PlayerControls controls = chef != null ? chef.GetComponent<PlayerControls>() : null;
            if (controls != null)
                foreach (View view in views)
                    if (view.Chefs != null && view.Chefs.Contains(controls)) return view;
            foreach (View view in views)
                if (view.Player == player) return view;
            return null;
        }

        /// <summary>
        /// The scale a 1920x1080 layout gets in a view, matching width and height halfway like the
        /// screen-wide canvases (a CanvasScaler would size by the whole monitor, not the view).
        /// </summary>
        internal static float Scale(Camera ui)
        {
            Rect px = ui.pixelRect;
            return Mathf.Max(0.01f, Mathf.Sqrt(px.width / 1920f * (px.height / 1080f)));
        }

        /// <summary>A canvas drawn by a view's UI camera: cut off at the view's edge, and never copied by ChefCam.</summary>
        internal static Canvas MakeCanvas(string name, View view, int layer, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = view.Ui;
            canvas.targetDisplay = view.Display;
            canvas.planeDistance = 10f;
            canvas.sortingOrder = order;
            canvas.scaleFactor = Scale(view.Ui);
            return canvas;
        }

        /// <summary>
        /// The mouse on the main monitor, in its pixels; false while it is on another one (the skill
        /// screen lives on the main monitor; ChefCam's copies of it elsewhere are only pictures).
        /// </summary>
        internal static bool MouseOnMain(out Vector3 position)
        {
            position = Input.mousePosition;
            Vector3 relative = Display.RelativeMouseAt(position);
            // Zero: only one monitor in use, the plain position is on it.
            if (relative == Vector3.zero) return true;
            if ((int)relative.z != 0) return false;
            position = new Vector3(relative.x, relative.y, 0f);
            return true;
        }
    }
}
