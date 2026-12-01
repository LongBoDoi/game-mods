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

        private Camera copy;
        private PostProcessingBehaviour copyPost;
        private RenderTexture target;
        private bool postPaused;
        private bool postWasOn;

        private bool msaaTaken;
        private bool gameMsaa;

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
            All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
            Stop();
            Msaa(false, 1, false);
            if (presenter != null) Destroy(presenter);
        }

        private void OnPreCull()
        {
            if (cam == null) return;
            presenter.Unhide();   // in case last frame's render never finished
            if (broken) return;
            try
            {
                bool on = Settings.Active && Plugin.Running;
                if (post != null) ProfileFx.Apply(post.profile, on);

                float scale = on ? Mathf.Clamp(Settings.RenderScale.Value, 1f, 3f) : 1f;
                bool supersample = scale > 1.01f && cam.targetTexture == null;
                int samples = on ? Settings.MsaaSamples : 1;
                Msaa(on, samples, supersample);

                if (supersample) Render(scale, samples);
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

        private void Render(float scale, int samples)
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

            RenderTextureFormat format = cam.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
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
