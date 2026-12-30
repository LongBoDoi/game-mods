using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// A picture of a player's chef character for their card, drawn the way the pause menu draws its
    /// players: the game's menu chef model (<see cref="FrontendChef"/>, flat menu shading, idle
    /// animation), head and shoulders, on a clear background. Each card gets its own copy of the
    /// pause menu's chef, kept far out of sight on a layer nothing else uses, and a hidden camera
    /// shoots it into the card's picture.
    /// </summary>
    internal static class ChefPortrait
    {
        private const int Size = 256;
        // The light the pause menu puts on its chefs (UIPlayerMenuBehaviour.m_AmbientColor).
        private static readonly Color Ambient = new Color(0.839f, 0.890f, 0.898f, 1f);

        private static Camera s_camera;
        private static int s_layer = -1;
        private static int s_built;
        private static FrontendChef s_template;
        private static Texture2D s_readback;
        // Reused every frame for the chef's parts (GetComponentsInChildren would make a new array each time).
        private static readonly List<Renderer> s_parts = new List<Renderer>();

        /// <summary>Makes <paramref name="image"/> a portrait (its texture is freed with it).</summary>
        internal static void Attach(RawImage image)
        {
            var texture = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32) { name = "ChefPortrait" };
            image.texture = texture;
            image.gameObject.AddComponent<Owner>().Texture = texture;
        }

        /// <summary>Draws the character of this kitchen chef into <paramref name="image"/>; false when there is none.</summary>
        internal static bool Draw(GameObject chef, RawImage image)
        {
            Owner owner = image != null ? image.GetComponent<Owner>() : null;
            if (chef == null || owner == null || !Ready()) return false;
            try
            {
                // The kitchen chef's replacer is looked up once per chef, not every frame.
                if (owner.Source != chef || owner.Replacer == null)
                {
                    owner.Source = chef;
                    owner.Replacer = chef.GetComponentInChildren<ChefMeshReplacer>(true);
                }
                ChefMeshReplacer source = owner.Replacer;
                GameSession.SelectedChefData data = source != null ? source.GetChefData() : null;
                if (data == null || data.Character == null || data.Colour == null) return false;
                if (owner.Model == null)
                {
                    owner.Model = Build();
                    owner.Character = null;
                    if (owner.Model == null) return false;
                }
                if (owner.Character != data.Character || owner.Colour != data.Colour) Dress(owner, data);

                // The model can arrive a few frames later (other mods load it in the background), and
                // parts such as a seasonal hat can come on their own layer: take each frame as it is.
                List<Renderer> parts = s_parts;
                owner.Model.GetComponentsInChildren<Renderer>(false, parts);
                if (parts.Count == 0) return false;
                for (int i = 0; i < parts.Count; i++)
                    if (parts[i].gameObject.layer != s_layer) parts[i].gameObject.layer = s_layer;
                if (owner.Shown != owner.Model.ChefModel)
                {
                    owner.Shown = owner.Model.ChefModel;
                    // Nothing else ever sees this chef, so it must keep moving without a camera on it.
                    foreach (Animator animator in owner.Model.GetComponentsInChildren<Animator>(true)) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    // A first guess from the mesh bounds (loose: they hold every pose), refined below.
                    Bounds bounds = parts[0].bounds;
                    foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
                    owner.Centre = bounds.center;
                    owner.Reach = Mathf.Max(bounds.extents.x, bounds.extents.y, 0.05f) * 1.5f;
                    owner.Measures = 10;
                }

                // The whole chef, centred, from the front (the pause menu's camera looks the same way).
                Shoot(owner);
                // For its first frames (its idle pose settles in), find where the chef really is in the
                // picture and fit the camera to it.
                if (owner.Measures > 0 && Measure(owner))
                {
                    owner.Measures--;
                    Shoot(owner);
                }
                return true;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không vẽ được đầu bếp: " + error.Message);
                return false;
            }
        }

        /// <summary>
        /// A still picture of a thing of the kitchen (its prefab's meshes only, seen a little from
        /// above) on a clear background; null when there is nothing to draw. The caller frees it.
        /// </summary>
        internal static Sprite Still(GameObject prefab)
        {
            if (prefab == null || !Ready()) return null;
            var root = new GameObject("ChefSkills Still");
            RenderTexture target = RenderTexture.GetTemporary(Size, Size, 16, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            try
            {
                root.transform.position = new Vector3(5000f, -5200f, 0f);
                Bounds bounds = new Bounds();
                bool any = false;
                foreach (MeshRenderer part in prefab.GetComponentsInChildren<MeshRenderer>(true))
                {
                    MeshFilter filter = part.GetComponent<MeshFilter>();
                    if (!part.enabled || filter == null || filter.sharedMesh == null || !Shown(part.transform, prefab.transform)) continue;
                    var copy = new GameObject("Part") { layer = s_layer };
                    copy.transform.SetParent(root.transform, false);
                    copy.transform.position = root.transform.position + part.transform.position - prefab.transform.position;
                    copy.transform.rotation = part.transform.rotation;
                    copy.transform.localScale = part.transform.lossyScale;
                    copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    MeshRenderer renderer = copy.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = part.sharedMaterials;
                    if (any) bounds.Encapsulate(renderer.bounds);
                    else bounds = renderer.bounds;
                    any = true;
                }
                if (!any) return null;
                s_camera.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
                s_camera.transform.position = bounds.center - s_camera.transform.forward * 10f;
                s_camera.orthographicSize = Mathf.Max(0.05f, bounds.extents.magnitude);
                s_camera.targetTexture = target;
                // The kitchen's shaders don't write a usable alpha: what differs between a black and a
                // white background is see-through.
                Color32[] onBlack = Pixels(target, Color.black), onWhite = Pixels(target, Color.white);
                int left = Size, right = -1, bottom = Size, top = -1;
                for (int i = 0; i < onBlack.Length; i++)
                {
                    Color32 dark = onBlack[i];
                    int alpha = Mathf.Clamp(255 - (onWhite[i].g - dark.g), 0, 255);
                    if (alpha > 8)
                    {
                        left = Mathf.Min(left, i % Size);
                        right = Mathf.Max(right, i % Size);
                        bottom = Mathf.Min(bottom, i / Size);
                        top = Mathf.Max(top, i / Size);
                    }
                    float solid = Mathf.Max(1, alpha) / 255f;
                    onBlack[i] = new Color32((byte)Mathf.Min(255f, dark.r / solid), (byte)Mathf.Min(255f, dark.g / solid), (byte)Mathf.Min(255f, dark.b / solid), (byte)alpha);
                }
                if (right < 0) return null;
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels32(onBlack);
                texture.Apply(true);
                return Sprite.Create(texture, new Rect(left, bottom, right + 1 - left, top + 1 - bottom), new Vector2(0.5f, 0.5f));
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không vẽ được hình " + prefab.name + ": " + error.Message);
                return null;
            }
            finally
            {
                s_camera.targetTexture = null;
                s_camera.transform.rotation = Quaternion.identity;
                s_camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Is this part of a prefab switched on, up to the prefab itself?</summary>
        private static bool Shown(Transform part, Transform prefab)
        {
            for (Transform t = part; t != null && t != prefab; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        }

        private static Color32[] Pixels(RenderTexture target, Color background)
        {
            s_camera.backgroundColor = background;
            s_camera.Render();
            if (s_readback == null) s_readback = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            RenderTexture.active = target;
            s_readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
            return s_readback.GetPixels32();
        }

        private static void Shoot(Owner owner)
        {
            s_camera.transform.position = owner.Centre - new Vector3(0f, 0f, 10f);
            s_camera.orthographicSize = owner.Reach;
            s_camera.targetTexture = owner.Texture;
            try
            {
                s_camera.Render();
            }
            finally
            {
                s_camera.targetTexture = null;
            }
        }

        /// <summary>Re-centres the camera on the chef's drawn pixels, with a small margin; false when nothing was drawn.</summary>
        private static bool Measure(Owner owner)
        {
            if (s_readback == null) s_readback = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = owner.Texture;
            s_readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
            RenderTexture.active = previous;
            Color32[] pixels = s_readback.GetPixels32();
            int left = Size, right = -1, bottom = Size, top = -1;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (pixels[y * Size + x].a > 8)
                    {
                        if (x < left) left = x;
                        if (x > right) right = x;
                        if (y < bottom) bottom = y;
                        if (y > top) top = y;
                    }
            if (right < 0) return false;
            float perPixel = 2f * owner.Reach / Size;
            owner.Centre += new Vector3((left + right + 1 - Size) * 0.5f * perPixel, (bottom + top + 1 - Size) * 0.5f * perPixel, 0f);
            owner.Reach = Mathf.Max(right + 1 - left, top + 1 - bottom) * 0.5f * perPixel * 1.06f;
            return true;
        }

        /// <summary>A new copy of the pause menu's chef, far below the kitchen; null before the game has one loaded.</summary>
        private static FrontendChef Build()
        {
            if (s_template == null)
                foreach (FrontendChef menuChef in Resources.FindObjectsOfTypeAll<FrontendChef>())
                {
                    ChefMeshReplacer replacer = menuChef.GetComponent<ChefMeshReplacer>();
                    if (replacer != null && Equals(Field(replacer, "m_modelType"), ChefMeshReplacer.ChefModelType.UI))
                    {
                        s_template = menuChef;
                        break;
                    }
                }
            if (s_template == null) return null;

            var go = new GameObject("ChefPortrait Chef");
            go.SetActive(false);
            go.transform.position = new Vector3(5000f + 20f * s_built++, -5000f, 0f);
            // The replacer swaps the character's model in for a "Chef" child, so give it the menu's one,
            // at a size the camera can frame (the menu's is scaled up to canvas units).
            Transform model = Object.Instantiate(s_template.transform.Find("Chef"), go.transform, false);
            model.name = "Chef";
            model.localPosition = Vector3.zero;
            model.localScale = Vector3.one;
            // Facing the camera square on (the menu turns its chefs aside), so the chef sits centred.
            model.localRotation = Quaternion.Euler(0f, 180f, 0f);
            CopySettings(s_template.GetComponent<ChefMeshReplacer>(), go.AddComponent<ChefMeshReplacer>());
            CopySettings(s_template, go.AddComponent<FrontendChef>());
            go.SetActive(true);
            return go.GetComponent<FrontendChef>();
        }

        /// <summary>Puts this character and colour on the card's chef, set up as the pause menu sets its chefs.</summary>
        private static void Dress(Owner owner, GameSession.SelectedChefData data)
        {
            FrontendChef chef = owner.Model;
            chef.SetChefData(data, true);
            chef.SetChefHat(HatMeshVisibility.VisState.Fancy);
            chef.SetShaderMode(FrontendChef.ShaderMode.eUI);
            chef.SetUIChefAmbientLighting(Ambient);
            owner.Character = data.Character;
            owner.Colour = data.Colour;
            owner.Shown = null;
        }

        private static object Field(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return field != null ? field.GetValue(target) : null;
        }

        /// <summary>Copies the fields Unity fills in from the prefab (shaders, model template, model type).</summary>
        private static void CopySettings(Component from, Component to)
        {
            for (Type type = from.GetType(); type != typeof(MonoBehaviour); type = type.BaseType)
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (field.IsPublic || field.IsDefined(typeof(SerializeField), false))
                        field.SetValue(to, field.GetValue(from));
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
            s_camera.farClipPlane = 20f;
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
            public FrontendChef Model;
            public GameObject Source;
            public ChefMeshReplacer Replacer;
            public ChefAvatarData Character;
            public ChefColourData Colour;
            public GameObject Shown;
            public Vector3 Centre;
            public float Reach;
            public int Measures;

            private void OnDestroy()
            {
                if (Model != null) Destroy(Model.gameObject);
                if (Texture == null) return;
                Texture.Release();
                Destroy(Texture);
            }
        }
    }
}
