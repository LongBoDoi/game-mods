using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// A picture of a player's chef character for their card. The game has no flat pictures of its
    /// chefs (its menus show the 3D models), so a hidden camera shoots the chef standing in the
    /// kitchen, from the front, on a clear background. For the shot the chef's meshes move to a layer
    /// nothing else uses, so nothing around it gets in; they move back straight after.
    /// </summary>
    internal static class ChefPortrait
    {
        private const int Size = 192;

        private static Camera s_camera;
        private static int s_layer = -1;
        private static readonly List<SkinnedMeshRenderer> s_parts = new List<SkinnedMeshRenderer>();
        private static readonly List<int> s_layers = new List<int>();

        /// <summary>A texture to draw portraits into, freed when <paramref name="owner"/> is destroyed.</summary>
        internal static RenderTexture TextureFor(GameObject owner)
        {
            var texture = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32) { name = "ChefPortrait" };
            owner.AddComponent<Owner>().Texture = texture;
            return texture;
        }

        /// <summary>Draws this chef into <paramref name="target"/>; false when there is no chef to draw.</summary>
        internal static bool Draw(GameObject chef, RenderTexture target)
        {
            if (chef == null || target == null || !Ready()) return false;
            try
            {
                s_parts.Clear();
                chef.GetComponentsInChildren(false, s_parts);
                s_parts.RemoveAll(delegate(SkinnedMeshRenderer part) { return !part.enabled; });
                if (s_parts.Count == 0) return false;
                Bounds bounds = s_parts[0].bounds;
                foreach (SkinnedMeshRenderer part in s_parts) bounds.Encapsulate(part.bounds);

                // From the front and a little above, the whole chef in view whichever way it faces.
                Vector3 forward = chef.transform.forward;
                forward.y = 0f;
                forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
                float reach = Mathf.Max(bounds.extents.magnitude, 0.1f);
                Transform view = s_camera.transform;
                view.position = bounds.center + forward * (reach * 4f) + Vector3.up * reach;
                view.LookAt(bounds.center);
                // Fill the frame: half the chef's height (or width, when wider), plus a margin.
                s_camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x, bounds.extents.z, 0.05f) * 1.12f;
                s_camera.farClipPlane = reach * 10f;
                s_camera.targetTexture = target;

                s_layers.Clear();
                foreach (SkinnedMeshRenderer part in s_parts)
                {
                    s_layers.Add(part.gameObject.layer);
                    part.gameObject.layer = s_layer;
                }
                try
                {
                    s_camera.Render();
                }
                finally
                {
                    for (int i = 0; i < s_parts.Count; i++)
                        if (s_parts[i] != null) s_parts[i].gameObject.layer = s_layers[i];
                    s_camera.targetTexture = null;
                }
                return true;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không vẽ được đầu bếp: " + error.Message);
                return false;
            }
        }

        private static bool Ready()
        {
            if (s_layer < 0)
                for (int i = 31; i > 7 && s_layer < 0; i--)
                    if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) s_layer = i;
            if (s_layer < 0) return false;
            if (s_camera != null) return true;

            var go = new GameObject("ChefPortrait Camera");
            Object.DontDestroyOnLoad(go);
            s_camera = go.AddComponent<Camera>();
            s_camera.enabled = false;
            s_camera.orthographic = true;
            s_camera.nearClipPlane = 0.01f;
            s_camera.clearFlags = CameraClearFlags.SolidColor;
            s_camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            s_camera.cullingMask = 1 << s_layer;
            s_camera.allowHDR = false;
            s_camera.allowMSAA = false;
            return true;
        }

        private sealed class Owner : MonoBehaviour
        {
            public RenderTexture Texture;

            private void OnDestroy()
            {
                if (Texture == null) return;
                Texture.Release();
                Destroy(Texture);
            }
        }
    }
}
