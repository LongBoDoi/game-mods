using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.PostProcessing;

namespace GraphicsPlus
{
    /// <summary>
    /// Added to each camera that draws a 3D scene (the ones the game gave a post-processing
    /// profile: every kitchen, the world map, the main menu). Each frame, just before the camera
    /// culls, it applies the profile changes (<see cref="ProfileFx"/>), MSAA and supersampling.
    ///
    /// <b>Supersampling.</b> The plain way, pointing the camera at a bigger render texture, would
    /// move the game's progress bars and icons: they are drawn with IMGUI at the camera's pixel
    /// rectangle, which would then be the texture's size. So the camera keeps drawing to the
    /// screen, at the screen's size, and draws nothing itself: a hidden copy of it (same position,
    /// lens and settings, copied every frame with Camera.CopyFrom) renders the scene into a
    /// texture <see cref="Settings.RenderScale"/> times larger, with the game's own profile, and
    /// the camera then shrinks that texture onto the screen (<see cref="Presenter"/>). While that
    /// happens the camera's own post-processing is paused, since the copy does it at full size.
    /// </summary>
    internal sealed class CameraFx : MonoBehaviour
    {
        internal static readonly List<CameraFx> All = new List<CameraFx>();

        private Camera cam;
        private PostProcessingBehaviour post;
        private Presenter presenter;
        private ScreenFx screen;
        private ScreenFx copyScreen;
        private OpaqueFx opaque;
        private OpaqueFx copyOpaque;

        private Camera copy;
        private PostProcessingBehaviour copyPost;
        private RenderTexture target;
        private bool postPaused;
        private bool postWasOn;

        private bool msaaTaken;
        private bool gameMsaa;

        private bool hdrTaken;
        private bool gameHdr;

        private float focus = -1f;
        private float aperture = -1f;

        private bool broken;

        internal int RenderWidth { get { return target != null && presenter != null && presenter.enabled ? target.width : 0; } }
        internal int RenderHeight { get { return target != null && presenter != null && presenter.enabled ? target.height : 0; } }

        /// <summary>Cameras worth improving: on, drawing to the screen, with a game profile.</summary>
        internal static bool Wants(Camera camera)
        {
            return camera != null && camera.targetTexture == null && camera.GetComponent<PostProcessingBehaviour>() != null
                && camera.GetComponent<CameraFx>() == null && camera.GetComponent<CopyMarker>() == null;
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            post = GetComponent<PostProcessingBehaviour>();
            presenter = gameObject.AddComponent<Presenter>();
            presenter.enabled = false;
            screen = gameObject.AddComponent<ScreenFx>();   // after the game's post-processing, so it runs after it
            screen.View = cam;
            screen.enabled = false;
            opaque = gameObject.AddComponent<OpaqueFx>();
            opaque.enabled = false;
            All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
            Stop();
            Msaa(false, 1, false);
            Hdr(false);
            if (presenter != null) Destroy(presenter);
            if (screen != null) Destroy(screen);
            if (opaque != null) Destroy(opaque);
        }

        private void OnPreCull()
        {
            if (cam == null) return;
            presenter.Unhide();   // in case last frame's render never finished
            if (broken) return;
            try
            {
                bool on = Settings.Active && Plugin.Running;
                Hdr(on && Settings.FilmLook.Value);
                float lensFocus = 0f, lensAperture = 0f;
                if (on && Settings.Miniature.Value != MiniatureMode.Off) Lens(Settings.Miniature.Value, out lensFocus, out lensAperture);
                if (post != null) ProfileFx.Apply(post.profile, on, lensFocus, lensAperture);

                float scale = on ? Mathf.Clamp(Settings.RenderScale.Value, 1f, 3f) : 1f;
                bool supersample = scale > 1.01f && cam.targetTexture == null;
                int samples = on ? Settings.MsaaSamples : 1;
                Msaa(on, samples, supersample);

                bool effects = screen.Wanted;
                if (screen.enabled != (effects && !supersample)) screen.enabled = effects && !supersample;
                bool scene = OpaqueFx.Wanted;
                if (opaque.enabled != (scene && !supersample)) opaque.enabled = scene && !supersample;

                if (supersample) Render(scale, samples, effects, scene);
                else Stop();
            }
            catch (Exception error)
            {
                broken = true;
                Plugin.Log.LogError("Graphics Plus turned itself off for camera " + name + ": " + error);
                try { Stop(); } catch { }
            }
        }

        /// <summary>MSAA on this camera: on for the screen when not supersampling (the texture
        /// carries its own samples when supersampling). Kitchen cameras ship with it off.</summary>
        private void Msaa(bool on, int samples, bool supersample)
        {
            bool want = on && Settings.AntiAliasing.Value != AntiAliasingMode.Game;
            if (want)
            {
                if (!msaaTaken) { gameMsaa = cam.allowMSAA; msaaTaken = true; }
                bool allow = samples > 1 && !supersample;
                if (cam.allowMSAA != allow) cam.allowMSAA = allow;
            }
            else if (msaaTaken)
            {
                if (cam != null) cam.allowMSAA = gameMsaa;   // null while the scene unloads
                msaaTaken = false;
            }
        }

        /// <summary>HDR for Film look, so lights and flames can be brighter than white until the
        /// tonemapper develops them. Kitchen cameras ship with it off.</summary>
        private void Hdr(bool want)
        {
            if (want)
            {
                if (!hdrTaken) { gameHdr = cam.allowHDR; hdrTaken = true; }
                if (!cam.allowHDR) cam.allowHDR = true;
            }
            else if (hdrTaken)
            {
                if (cam != null) cam.allowHDR = gameHdr;
                hdrTaken = false;
            }
        }

        /// <summary>
        /// The lens for Miniature. A real lens's blur grows with how far something is from the
        /// focus, smoothly, so the lens is fitted to the kitchen in view: focused where the near
        /// and far edges of the kitchen are equally soft, and opened only as far as keeps those
        /// edges within <see cref="EdgeBlur"/>. What lies well in front of the kitchen (trees,
        /// beams, the street) and behind it then goes soft by itself. No kitchen in view (menus,
        /// the world map, or no chef yet): no Miniature.
        /// </summary>
        private void Lens(MiniatureMode mode, out float lensFocus, out float lensAperture)
        {
            lensFocus = lensAperture = 0f;
            float near, far;
            if (!Kitchen.Depths(cam, out near, out far)) { focus = aperture = -1f; return; }
            float wantFocus = 2f * near * far / (near + far);
            float edge = (far - near) / (far + near);   // |d - focus| / d at both edges
            float coefficient = EdgeBlur(mode) / Mathf.Max(edge, 0.02f);
            float f = ProfileFx.FocalLength / 1000f;
            // The stack's own lens formula: coefficient = f² / (N (s - f) 2 filmHeight), filmHeight 24 mm.
            float wantAperture = Mathf.Clamp(f * f / (coefficient * Mathf.Max(wantFocus - f, 0.1f) * 0.048f), 0.7f, 32f);
            float ease = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f);
            focus = focus <= 0f ? wantFocus : Mathf.Lerp(focus, wantFocus, ease);
            aperture = aperture <= 0f ? wantAperture : Mathf.Lerp(aperture, wantAperture, ease);
            lensFocus = focus;
            lensAperture = aperture;

            // With the mod's own Miniature shader, the kitchen's whole depth is sharp and the blur
            // grows outside it; then it can be much stronger than a real lens allows.
            if (ShaderPack.Miniature != null)
            {
                bool strong = mode == MiniatureMode.Strong;
                Band = new Vector4(near, far, strong ? 0.05f : 0.028f, strong ? 0.07f : 0.035f);
                Shader.SetGlobalVector(MiniatureId, Band);
                ShaderPack.MiniatureFrame = Time.frameCount;
            }
        }

        private static readonly int MiniatureId = Shader.PropertyToID("_GraphicsPlusMiniature");

        /// <summary>Miniature's sharp band this frame (near, far, blur in front, blur behind).</summary>
        internal static Vector4 Band;

        /// <summary>How soft the kitchen's own near and far edges may get, as a blur radius in
        /// screen heights (0.001 of a 1080p screen is about a pixel).</summary>
        private static float EdgeBlur(MiniatureMode mode)
        {
            return mode == MiniatureMode.Strong ? 0.004f : 0.002f;
        }

        private void Render(float scale, int samples, bool effects, bool scene)
        {
            Rect pixels = cam.pixelRect;
            int width = Mathf.Max(16, Mathf.RoundToInt(pixels.width * scale));
            int height = Mathf.Max(16, Mathf.RoundToInt(pixels.height * scale));
            int max = SystemInfo.maxTextureSize;
            if (width > max || height > max)
            {
                float fit = Mathf.Min((float)max / width, (float)max / height);
                width = Mathf.FloorToInt(width * fit);
                height = Mathf.FloorToInt(height * fit);
            }

            // HDR whenever multisampled, not only for Film look: a non-HDR MSAA texture measured far
            // slower (32 vs 50 fps at 1.75x, MSAA 4x). Without Film look's tonemapper it looks the same.
            bool hdr = cam.allowHDR || samples > 1;
            RenderTextureFormat format = hdr ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
            if (target == null || target.width != width || target.height != height || target.antiAliasing != samples || target.format != format)
            {
                Release();
                target = new RenderTexture(width, height, 24, format);
                target.name = "GraphicsPlus supersampled";
                target.antiAliasing = samples;
                target.filterMode = FilterMode.Bilinear;
                target.Create();
            }

            if (copy == null) MakeCopy();

            copy.CopyFrom(cam);
            copy.enabled = false;
            copy.rect = new Rect(0f, 0f, 1f, 1f);
            copy.targetTexture = target;
            copy.aspect = pixels.width / Mathf.Max(1f, pixels.height);
            copy.allowMSAA = samples > 1;
            copy.allowHDR = hdr;
            copy.depthTextureMode = DepthTextureMode.None;   // the profile asks for what it needs

            if (post != null)
            {
                // Paused here; if it is on again, the game switched it on since, so follow that.
                if (!postPaused || post.enabled) postWasOn = post.enabled;
                postPaused = true;
                if (post.enabled) post.enabled = false;
                if (copyPost.profile != post.profile) copyPost.profile = post.profile;
                if (copyPost.enabled != postWasOn) copyPost.enabled = postWasOn;
            }

            if (copyScreen.enabled != effects) copyScreen.enabled = effects;
            if (copyOpaque.enabled != scene) copyOpaque.enabled = scene;
            copy.Render();
            presenter.Show(cam, target);
        }

        private void MakeCopy()
        {
            var holder = new GameObject("GraphicsPlus copy of " + name);
            holder.transform.SetParent(transform, false);
            holder.AddComponent<CopyMarker>();
            copy = holder.AddComponent<Camera>();
            copy.enabled = false;
            if (GetComponent<FlareLayer>() != null) holder.AddComponent<FlareLayer>();
            copyPost = holder.AddComponent<PostProcessingBehaviour>();
            copyPost.enabled = false;
            copyScreen = holder.AddComponent<ScreenFx>();
            copyScreen.View = cam;
            copyScreen.enabled = false;
            copyOpaque = holder.AddComponent<OpaqueFx>();
            copyOpaque.enabled = false;
        }

        /// <summary>Back to the camera drawing the scene itself.</summary>
        private void Stop()
        {
            if (presenter != null) { presenter.Unhide(); presenter.enabled = false; }
            if (postPaused && post != null) post.enabled = postWasOn;
            postPaused = false;
            if (copy != null)
            {
                Destroy(copy.gameObject);
                copy = null;
                copyPost = null;
                copyScreen = null;
                copyOpaque = null;
            }
            Release();
        }

        private void Release()
        {
            if (target == null) return;
            if (copy != null) copy.targetTexture = null;
            target.Release();
            Destroy(target);
            target = null;
        }

        /// <summary>Marks the hidden copies, so they are never improved themselves.</summary>
        internal sealed class CopyMarker : MonoBehaviour { }
    }

    /// <summary>
    /// The screen side of supersampling, on the game's camera: while it is on the camera draws
    /// nothing (culling mask 0 from just before culling to just after rendering, so game code
    /// always reads the real mask), and its image becomes the big texture, shrunk to fit.
    /// Halving with bilinear filtering averages each 2x2 block exactly, so the texture is halved
    /// until it is less than twice the screen's size, then drawn once more to the screen.
    /// </summary>
    internal sealed class Presenter : MonoBehaviour
    {
        private Camera cam;
        private RenderTexture source;
        private int savedMask;
        private bool hidden;

        internal void Show(Camera camera, RenderTexture texture)
        {
            cam = camera;
            source = texture;
            if (!hidden)
            {
                savedMask = cam.cullingMask;
                cam.cullingMask = 0;
                hidden = true;
            }
            enabled = true;
        }

        internal void Unhide()
        {
            if (!hidden) return;
            if (cam != null) cam.cullingMask = savedMask;
            hidden = false;
        }

        private void OnPostRender() { Unhide(); }

        private void OnDisable() { Unhide(); }

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (source == null || !source.IsCreated())
            {
                Graphics.Blit(src, dst);
                return;
            }
            int width = src.width, height = src.height;
            RenderTexture current = source;
            RenderTexture temporary = null;
            while (current.width >= width * 2 && current.height >= height * 2)
            {
                RenderTexture half = RenderTexture.GetTemporary(current.width / 2, current.height / 2, 0, source.format);
                half.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, half);
                if (temporary != null) RenderTexture.ReleaseTemporary(temporary);
                temporary = half;
                current = half;
            }
            Graphics.Blit(current, dst);
            if (temporary != null) RenderTexture.ReleaseTemporary(temporary);
        }
    }
}
