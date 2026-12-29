using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// The effects that belong to the scene itself rather than the finished picture: Better AO,
    /// Floor Reflections and Light Shafts. They run on the opaque scene (ImageEffectOpaque), before
    /// smoke, fire and other transparent effects are drawn and before the game's colour grading,
    /// on the camera that renders the kitchen (the game's camera, or its supersampled copy; see
    /// <see cref="CameraFx"/>). Each needs the mod's own shaders (<see cref="ShaderPack"/>).
    /// </summary>
    internal sealed class OpaqueFx : MonoBehaviour
    {
        private Camera cam;
        private Material ao;
        private Material floor;
        private Material shafts;
        private readonly Vector3[] corners = new Vector3[4];

        private static readonly int RayBL = Shader.PropertyToID("_GPRayBL");
        private static readonly int RayTL = Shader.PropertyToID("_GPRayTL");
        private static readonly int RayTR = Shader.PropertyToID("_GPRayTR");
        private static readonly int RayBR = Shader.PropertyToID("_GPRayBR");
        private static readonly int ViewBL = Shader.PropertyToID("_GPViewBL");
        private static readonly int ViewTR = Shader.PropertyToID("_GPViewTR");
        private static readonly int CameraPos = Shader.PropertyToID("_GPCameraPos");
        private static readonly int CameraForward = Shader.PropertyToID("_GPCameraForward");
        private static readonly int AOTex = Shader.PropertyToID("_AOTex");
        private static readonly int AOParams = Shader.PropertyToID("_AOParams");
        private static readonly int BlurStep = Shader.PropertyToID("_BlurStep");
        private static readonly int FloorId = Shader.PropertyToID("_Floor");
        private static readonly int KitchenMin = Shader.PropertyToID("_KitchenMin");
        private static readonly int KitchenMax = Shader.PropertyToID("_KitchenMax");
        private static readonly int ShaftTex = Shader.PropertyToID("_ShaftTex");

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void OnDestroy()
        {
            if (ao != null) Destroy(ao);
            if (floor != null) Destroy(floor);
            if (shafts != null) Destroy(shafts);
        }

        private static bool WantAo { get { return ShaderPack.AmbientOcclusion != null && Settings.AmbientOcclusion.Value && Settings.BetterAO.Value; } }
        private static bool WantFloor { get { return ShaderPack.FloorReflections != null && Settings.FloorReflections.Value > 0f; } }

        /// <summary>Whether there may be anything to draw (checked by <see cref="CameraFx"/>).</summary>
        internal static bool Wanted
        {
            get { return Settings.Active && Plugin.Running && (WantAo || WantFloor || LightShafts.Wanted); }
        }

        private void OnPreCull()
        {
            if (cam == null) return;
            cam.depthTextureMode |= DepthTextureMode.Depth;
            // The view rays every effect rebuilds positions from, for this camera (the light
            // shafts are marched during this camera's render, so they need them before it).
            cam.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), 1f, Camera.MonoOrStereoscopicEye.Mono, corners);
            Transform t = cam.transform;
            Shader.SetGlobalVector(RayBL, t.TransformVector(corners[0]));
            Shader.SetGlobalVector(RayTL, t.TransformVector(corners[1]));
            Shader.SetGlobalVector(RayTR, t.TransformVector(corners[2]));
            Shader.SetGlobalVector(RayBR, t.TransformVector(corners[3]));
            Shader.SetGlobalVector(ViewBL, corners[0]);
            Shader.SetGlobalVector(ViewTR, corners[2]);
            Shader.SetGlobalVector(CameraPos, t.position);
            Shader.SetGlobalVector(CameraForward, t.forward);
        }

        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            Bounds kitchen;
            bool inKitchen = Kitchen.TryGet(out kitchen);
            bool aoOn = WantAo;
            bool floorOn = WantFloor && inKitchen;
            bool shaftsOn = LightShafts.Ready && inKitchen;
            int passes = (aoOn ? 1 : 0) + (floorOn ? 1 : 0) + (shaftsOn ? 1 : 0);
            if (passes == 0)
            {
                Graphics.Blit(source, destination);
                return;
            }

            RenderTexture current = source;
            RenderTexture spare = null;

            if (aoOn)
            {
                if (ao == null) ao = new Material(ShaderPack.AmbientOcclusion) { hideFlags = HideFlags.HideAndDontSave };
                int samples = Settings.AoSamples.Value == AoQuality.High ? 16 : Settings.AoSamples.Value == AoQuality.Low ? 8 : 12;
                ao.SetVector(AOParams, new Vector4(0.55f, Mathf.Clamp(Settings.AoIntensity.Value, 0f, 3f) * 0.75f, samples, 80f));
                int w = Mathf.Max(1, source.width / 2), h = Mathf.Max(1, source.height / 2);
                RenderTexture a = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear);
                RenderTexture b = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear);
                a.filterMode = b.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, a, ao, 0);
                ao.SetTexture(AOTex, a);
                ao.SetVector(BlurStep, new Vector2(1f / w, 0f));
                Graphics.Blit(a, b, ao, 1);
                ao.SetTexture(AOTex, b);
                ao.SetVector(BlurStep, new Vector2(0f, 1f / h));
                Graphics.Blit(b, a, ao, 2);
                ao.SetTexture(AOTex, a);
                current = Next(current, ref spare, source, destination, --passes == 0, ao, 3);
                RenderTexture.ReleaseTemporary(a);
                RenderTexture.ReleaseTemporary(b);
            }

            if (floorOn)
            {
                if (floor == null) floor = new Material(ShaderPack.FloorReflections) { hideFlags = HideFlags.HideAndDontSave };
                floor.SetVector(FloorId, new Vector4(Kitchen.FloorY, 0.12f, Mathf.Clamp01(Settings.FloorReflections.Value), 7f));
                floor.SetVector(KitchenMin, kitchen.min);
                floor.SetVector(KitchenMax, kitchen.max);
                current = Next(current, ref spare, source, destination, --passes == 0, floor, 0);
            }

            if (shaftsOn)
            {
                if (shafts == null) shafts = new Material(ShaderPack.LightShafts) { hideFlags = HideFlags.HideAndDontSave };
                RenderTexture shaftTexture = RenderTexture.GetTemporary(Mathf.Max(16, source.width / 2), Mathf.Max(16, source.height / 2), 0,
                    RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear);
                shaftTexture.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, shaftTexture, shafts, 0);
                RenderTexture blurred = RenderTexture.GetTemporary(shaftTexture.width, shaftTexture.height, 0, shaftTexture.format, RenderTextureReadWrite.Linear);
                blurred.filterMode = FilterMode.Bilinear;
                shafts.SetTexture(ShaftTex, shaftTexture);
                shafts.SetVector(BlurStep, new Vector2(1.5f / shaftTexture.width, 0f));
                Graphics.Blit(shaftTexture, blurred, shafts, 1);
                shafts.SetTexture(ShaftTex, blurred);
                shafts.SetVector(BlurStep, new Vector2(0f, 1.5f / shaftTexture.height));
                Graphics.Blit(blurred, shaftTexture, shafts, 1);
                shafts.SetTexture(ShaftTex, shaftTexture);
                current = Next(current, ref spare, source, destination, --passes == 0, shafts, 2);
                RenderTexture.ReleaseTemporary(blurred);
                RenderTexture.ReleaseTemporary(shaftTexture);
            }

            if (spare != null) RenderTexture.ReleaseTemporary(spare);
        }

        /// <summary>One effect: from <paramref name="current"/> into the destination when it is
        /// the last, otherwise into a temporary texture (two are swapped as needed).</summary>
        private static RenderTexture Next(RenderTexture current, ref RenderTexture spare, RenderTexture source,
            RenderTexture destination, bool last, Material material, int pass)
        {
            if (last)
            {
                Graphics.Blit(current, destination, material, pass);
                return destination;
            }
            RenderTexture target = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            Graphics.Blit(current, target, material, pass);
            if (current != source) RenderTexture.ReleaseTemporary(current);
            if (spare != null && spare != current) RenderTexture.ReleaseTemporary(spare);
            spare = target;
            return target;
        }
    }
}
