using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelayCoop
{
    // Remote player avatars. Each peer sends its own pose 20 times a second (unreliable); receivers draw a
    // primitive chef per remote slot and interpolate ~100 ms behind the newest pose.
    //
    // PlayerPose payload: float senderTime, Vec3 feet, float yaw, float pitch, float eyeHeight,
    //                     Vec3 handPos, Quat handRot, bool atStation
    public class Players : Module
    {
        private const float Delay = 0.1f;
        private const float StaleAfter = 1.5f;

        private static readonly Dictionary<int, Avatar> avatars = new Dictionary<int, Avatar>();
        private static Shader shader;

        // Where a remote player's hand is (follows the interpolated pose), or null if that avatar isn't shown.
        public static Transform HandAnchor(int slot)
            => avatars.TryGetValue(slot, out var a) && a.Root != null && a.Root.activeSelf ? a.Hand : null;

        public override void Init()
        {
            Session.On(Msg.PlayerPose, OnPose);
            Session.NetTick += SendPose;
            Session.PlayerLeft += p => Remove(p.Slot);
            Session.WorldExited += Clear;
            Session.Ended += _ => Clear();
        }

        private static void SendPose()
        {
            var me = Player.Me;
            // Not isActiveAndEnabled: camera-path tweens disable the Player component and the avatar should stay.
            if (me == null || !me.gameObject.activeInHierarchy) return;
            var cam = FpsCamera.Me != null && FpsCamera.Me.normalCamera != null ? FpsCamera.Me.normalCamera.transform : Camera.main?.transform;
            if (cam == null) return;

            var cc = me.m_CharacterController;
            Vector3 feet = me.transform.position;
            if (cc != null) feet += me.transform.rotation * cc.center - Vector3.up * (cc.height * 0.5f);
            bool atStation = Stand.LockedStand != null && Stand.LockedStand != me;
            // At a station the body stays where the player stands; the look comes from the station camera.
            Vector3 fwd = cam.forward;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            float eye = me.CameraPoint != null ? me.CameraPoint.position.y - feet.y : 1.6f;
            var hand = me.HandSpawnPoint != null ? me.HandSpawnPoint.transform : cam;

            var w = Wire.Begin(Msg.PlayerPose).Float(Time.realtimeSinceStartup).Vec3(feet).Float(yaw).Float(pitch)
                .Float(Mathf.Clamp(eye, 0.6f, 2.2f)).Vec3(hand.position).Quat(hand.rotation).Bool(atStation);
            Session.SendAll(w, reliable: false);
        }

        private static void OnPose(Reader r)
        {
            int slot = r.Origin;
            if (slot == Session.LocalSlot || Session.Get(slot) == null) return; // a late pose must not revive a removed slot
            var s = new Pose
            {
                T = r.Float(), Feet = r.Vec3(), Yaw = r.Float(), Pitch = r.Float(), Eye = r.Float(),
                Hand = r.Vec3(), HandRot = r.Quat(), AtStation = r.Bool(), Received = Time.unscaledTime,
            };
            // NaN or Infinity in any part makes the sum non-finite.
            float sum = s.T + s.Feet.x + s.Feet.y + s.Feet.z + s.Yaw + s.Pitch + s.Eye + s.Hand.x + s.Hand.y + s.Hand.z;
            float q = Quaternion.Dot(s.HandRot, s.HandRot);
            if (float.IsNaN(sum) || float.IsInfinity(sum) || !(q > 0.5f && q < 2f)) return;
            if (!avatars.TryGetValue(slot, out var a)) avatars[slot] = a = new Avatar { Slot = slot };
            a.Add(s);
        }

        public override void LateUpdate()
        {
            if (avatars.Count == 0) return;
            var cam = Camera.main;
            foreach (var a in avatars.Values)
            {
                var peer = Session.Get(a.Slot);
                bool show = Session.WorldReady && peer != null && peer.State == PeerState.Ready
                            && a.Count > 0 && Time.unscaledTime - a.LastReceived < StaleAfter;
                if (!show) { if (a.Root != null) a.Root.SetActive(false); continue; }
                if (a.Root == null) Build(a);   // also rebuilds after a scene change destroyed it
                a.Root.SetActive(true);
                a.Apply(Time.unscaledDeltaTime, Delay);
                if (a.LabelName != peer.Name) a.SetName(peer.Name);
                if (cam != null) a.Label.rotation = Quaternion.LookRotation(a.Label.position - cam.transform.position);
            }
        }

        private static void Remove(int slot)
        {
            if (!avatars.TryGetValue(slot, out var a)) return;
            if (a.Root != null) Object.Destroy(a.Root);
            avatars.Remove(slot);
        }

        private static void Clear()
        {
            foreach (var a in avatars.Values) if (a.Root != null) Object.Destroy(a.Root);
            avatars.Clear();
        }

        // ------------------------------------------------------------------ model

        private static readonly Color[] SlotColors =
        {
            new Color(0.85f, 0.25f, 0.2f), new Color(0.2f, 0.45f, 0.9f), new Color(0.2f, 0.75f, 0.3f), new Color(0.95f, 0.75f, 0.15f),
        };

        private static void Build(Avatar a)
        {
            var root = new GameObject($"RelayCoop Avatar P{a.Slot + 1}");
            var color = SlotColors[Mathf.Clamp(a.Slot, 0, SlotColors.Length - 1)];
            a.Root = root;
            a.Body = Part(PrimitiveType.Capsule, root.transform, color).transform;
            a.Head = new GameObject("Head").transform;
            a.Head.SetParent(root.transform, false);
            var skull = Part(PrimitiveType.Sphere, a.Head, new Color(0.96f, 0.82f, 0.7f)).transform;
            skull.localScale = Vector3.one * 0.3f;
            var visor = Part(PrimitiveType.Cube, a.Head, new Color(0.1f, 0.1f, 0.1f)).transform;
            visor.localPosition = new Vector3(0f, 0.03f, 0.13f); visor.localScale = new Vector3(0.2f, 0.05f, 0.05f);
            var hatBand = Part(PrimitiveType.Cylinder, a.Head, Color.white).transform;
            hatBand.localPosition = new Vector3(0f, 0.2f, 0f); hatBand.localScale = new Vector3(0.26f, 0.08f, 0.26f);
            var hatTop = Part(PrimitiveType.Sphere, a.Head, Color.white).transform;
            hatTop.localPosition = new Vector3(0f, 0.32f, 0f); hatTop.localScale = new Vector3(0.34f, 0.2f, 0.34f);
            a.Arm = Part(PrimitiveType.Cube, root.transform, color * 0.8f).transform;
            // Unscaled anchor so other modules can parent held items to it; the visible fist is a child.
            a.Hand = new GameObject("HandAnchor").transform;
            a.Hand.SetParent(root.transform, false);
            Part(PrimitiveType.Cube, a.Hand, new Color(0.96f, 0.82f, 0.7f)).transform.localScale = Vector3.one * 0.08f;
            a.Label = new GameObject("Name").transform;
            a.Label.SetParent(root.transform, false);
            a.LabelName = null;
            a.MakeLabel();
        }

        private static GameObject Part(PrimitiveType type, Transform parent, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            // Immediate, so the collider never blocks a raycast, click or the local player's movement.
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            if (parent != null) go.transform.SetParent(parent, false);
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.material = MakeMaterial(mr.sharedMaterial, color);
            return go;
        }

        private static Material MakeMaterial(Material fallback, Color color)
        {
            if (shader == null)
            {
                // The game renders with the built-in pipeline (Post Processing v2, no URP/HDRP runtime), but try the others too.
                foreach (var n in new[] { "Standard", "Universal Render Pipeline/Lit", "HDRP/Lit", "Legacy Shaders/Diffuse", "Unlit/Color" })
                {
                    shader = Shader.Find(n);
                    if (shader != null && shader.isSupported) break;
                    shader = null;
                }
                if (shader == null && fallback != null) shader = fallback.shader;
                Log.Info($"Players: avatar shader = {(shader != null ? shader.name : "none")}");
            }
            var m = shader != null ? new Material(shader) : new Material(fallback);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.2f);
            return m;
        }

        // ------------------------------------------------------------------ state

        private struct Pose
        {
            public float T, Yaw, Pitch, Eye, Received;
            public Vector3 Feet, Hand;
            public Quaternion HandRot;
            public bool AtStation;
        }

        private sealed class Avatar
        {
            public int Slot;
            public GameObject Root;
            public Transform Body, Head, Arm, Hand, Label;
            public string LabelName;
            private TMP_Text tmp;
            private TextMesh legacy;

            private readonly Pose[] buf = new Pose[16];
            private int head, count;
            private float clock;
            public int Count => count;
            public float LastReceived => count > 0 ? At(count - 1).Received : -999f;

            private Pose At(int i) => buf[(head + i) % buf.Length];

            public void Add(Pose p)
            {
                if (count > 0 && p.T < At(count - 1).T - 1f) { head = 0; count = 0; }   // sender's clock restarted (new player in this slot)
                if (count > 0 && p.T <= At(count - 1).T) return;   // out of order or duplicate
                if (count == buf.Length) { head = (head + 1) % buf.Length; count--; }
                buf[(head + count) % buf.Length] = p;
                count++;
            }

            public void Apply(float dt, float delay)
            {
                // The render clock runs in the sender's time, pulled toward (newest - delay) so jitter is absorbed.
                float target = At(count - 1).T - delay;
                clock += dt;
                if (Mathf.Abs(clock - target) > 0.5f) clock = target;
                else clock = Mathf.Lerp(clock, target, 0.1f);

                Pose a = At(0), b = a;
                float k = 0f;
                if (clock >= At(count - 1).T) a = b = At(count - 1);
                else
                {
                    for (int i = 0; i < count - 1; i++)
                    {
                        var p0 = At(i); var p1 = At(i + 1);
                        if (clock < p0.T) { a = b = p0; break; }
                        if (clock <= p1.T) { a = p0; b = p1; k = (clock - p0.T) / Mathf.Max(p1.T - p0.T, 0.0001f); break; }
                    }
                }

                Vector3 feet = Vector3.Lerp(a.Feet, b.Feet, k);
                float yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, k);
                float pitch = Mathf.LerpAngle(a.Pitch, b.Pitch, k);
                float eye = Mathf.Lerp(a.Eye, b.Eye, k);
                Vector3 hand = Vector3.Lerp(a.Hand, b.Hand, k);
                Quaternion handRot = Quaternion.Slerp(a.HandRot, b.HandRot, k);

                var t = Root.transform;
                t.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
                float bodyH = Mathf.Max(eye - 0.12f, 0.4f);
                Body.localPosition = new Vector3(0f, bodyH * 0.5f, 0f);
                Body.localScale = new Vector3(0.5f, bodyH * 0.5f, 0.4f);
                Head.localPosition = new Vector3(0f, eye, 0f);
                Head.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -80f, 80f), 0f, 0f);
                Label.localPosition = new Vector3(0f, eye + 0.6f, 0f);

                Hand.SetPositionAndRotation(hand, handRot);
                Vector3 shoulder = t.TransformPoint(new Vector3(0.22f, eye - 0.3f, 0f));
                Vector3 d = hand - shoulder;
                float len = d.magnitude;
                Arm.gameObject.SetActive(len > 0.05f && len < 1.5f);   // the hand can drift far at stations; don't draw a giant arm
                if (Arm.gameObject.activeSelf)
                {
                    Arm.SetPositionAndRotation(shoulder + d * 0.5f, Quaternion.LookRotation(d));
                    Arm.localScale = new Vector3(0.08f, 0.08f, len);
                }
            }

            public void MakeLabel()
            {
                var go = Label.gameObject;
                if (TMP_Settings.defaultFontAsset != null)
                {
                    var t = go.AddComponent<TextMeshPro>();
                    t.alignment = TextAlignmentOptions.Center;
                    t.fontSize = 1.2f;
                    t.color = Color.white;
                    t.outlineWidth = 0.2f;
                    t.outlineColor = Color.black;
                    t.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
                    tmp = t;
                }
                else
                {
                    var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    legacy = go.AddComponent<TextMesh>();
                    legacy.font = font;
                    legacy.anchor = TextAnchor.MiddleCenter;
                    legacy.characterSize = 0.05f;
                    legacy.fontSize = 48;
                    legacy.color = Color.white;
                    go.GetComponent<MeshRenderer>().material = font.material;
                }
                var r = go.GetComponent<Renderer>();
                if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
                Label = go.transform;   // adding TextMeshPro swaps the Transform for a RectTransform; the old reference is dead
            }

            public void SetName(string name)
            {
                LabelName = name;
                if (tmp != null) tmp.text = name;
                if (legacy != null) legacy.text = name;
            }
        }
    }
}
