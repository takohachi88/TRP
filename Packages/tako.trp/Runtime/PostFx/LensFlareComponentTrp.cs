// Unity SRP Core 17.7.0 より移植・改変。© 2020 Unity Technologies ApS (Unity Companion License)
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

using System;
using System.Collections.Generic;
using UnityEngine.Serialization;

namespace Trp.PostFx
{
    [ExecuteAlways]
    [AddComponentMenu(TrpConstants.PATH_CREATE_MENU + "LensFlare (TRP)")]
    public sealed class LensFlareComponentTrp : MonoBehaviour
    {
        [SerializeField]
        private LensFlareDataTrp m_LensFlareData = null;

        public LensFlareDataTrp lensFlareData
        {
            get => m_LensFlareData;
            set
            {
                m_LensFlareData = value;
                OnValidate();
            }
        }

        [Min(0.0f)]
        public float intensity = 1.0f;
        [Min(1e-5f)]
        public float maxAttenuationDistance = 100.0f;
        [Min(1e-5f)]
        public float maxAttenuationScale = 100.0f;
        public AnimationCurve distanceAttenuationCurve = new AnimationCurve(new Keyframe(0.0f, 1.0f), new Keyframe(1.0f, 0.0f));
        public AnimationCurve scaleByDistanceCurve = new AnimationCurve(new Keyframe(0.0f, 1.0f), new Keyframe(1.0f, 0.0f));
        public bool attenuationByLightShape = true;
        public AnimationCurve radialScreenAttenuationCurve = new AnimationCurve(new Keyframe(0.0f, 1.0f), new Keyframe(1.0f, 1.0f));

        public bool useOcclusion = false;

        [FormerlySerializedAs("volumetricCloudOcclusion")]
        [FormerlySerializedAs("useFogOpacityOcclusion")]
        public bool environmentOcclusion = false;
        [Min(0.0f)]
        public float occlusionRadius = 0.1f;
        [Range(1, 64)]
        public uint sampleCount = 32;
        public float occlusionOffset = 0.05f;
        [Min(0.0f)]
        public float scale = 1.0f;
        public bool allowOffScreen = false;

        const float sCelestialAngularRadius = 3.3f * Mathf.PI / 180.0f;

        public TextureCurve occlusionRemapCurve = new TextureCurve(AnimationCurve.Linear(0.0f, 0.0f, 1.0f, 1.0f), 1.0f, false, new Vector2(0.0f, 1.0f));

        public Light lightOverride = null;

        public float celestialProjectedOcclusionRadius(Camera mainCam)
        {
            float projectedRadius = (float)Math.Tan(sCelestialAngularRadius) * mainCam.farClipPlane;
            return occlusionRadius * projectedRadius;
        }

        public LensFlareFlicker flicker = new(0f);

        // 同じ光源でもScene ViewとGame Viewでは移動経路が異なる。履歴はカメラ別に保持する。
        struct Motion
        {
            public Camera camera;
            public Vector2 position;
            public float distance;
            public double lastTime;
            public float velocity;
        }

        readonly List<Motion> motions = new(4);

        internal float UpdateDistance(Camera camera, Vector2 viewport, float aspect, out float velocity)
        {
            // カメラの描画間隔は一定とは限らないため、前回の描画からの経過時間を使う。
            double now = Application.isPlaying ? Time.timeAsDouble : Time.realtimeSinceStartupAsDouble;
            for (int i = motions.Count - 1; i >= 0; --i)
            {
                Motion motion = motions[i];
                if (!motion.camera)
                {
                    motions.RemoveAt(i);
                    continue;
                }
                if (motion.camera != camera)
                    continue;

                // 画面の高さを1とし、横方向も同一の単位で積算する。
                Vector2 delta = viewport - motion.position;
                delta.x *= aspect;
                float traveled = delta.magnitude;
                double elapsed = now - motion.lastTime;
                if (elapsed > 0)
                    motion.velocity = traveled / (float)elapsed;
                else if (elapsed < 0)
                    motion.velocity = 0f;

                velocity = motion.velocity;
                motion.lastTime = now;
                motion.distance += traveled;
                motion.position = viewport;
                motions[i] = motion;
                return motion.distance;
            }
            velocity = 0f;
            motions.Add(new Motion { camera = camera, position = viewport, lastTime = now });
            return 0;
        }

        void OnEnable()
        {
            if (lensFlareData)
                LensFlareCommonTrp.Instance.AddData(this);
            else
                LensFlareCommonTrp.Instance.RemoveData(this);
        }

        void OnDisable()
        {
            motions.Clear();
            LensFlareCommonTrp.Instance.RemoveData(this);
        }

        void OnValidate()
        {
            occlusionRemapCurve?.SetDirty();
            if (isActiveAndEnabled && lensFlareData != null)
            {
                LensFlareCommonTrp.Instance.AddData(this);
            }
            else
            {
                LensFlareCommonTrp.Instance.RemoveData(this);
            }
        }

        private void OnDestroy()
        {
            occlusionRemapCurve.Release();
        }

#if UNITY_EDITOR
        private const float k_DebugClippingSafePercentage = 0.9f; //for debug gizmo, only push 90% further so we avoid clipping of debug lines.
        void OnDrawGizmosSelected()
        {
            Camera mainCam = Camera.current;
            if (mainCam != null && useOcclusion)
            {
                Vector3 positionWS;
                float adjustedOcclusionRadius = occlusionRadius;
                Light light = GetComponent<Light>();
                if (light != null && light.type == LightType.Directional)
                {
                    positionWS = -transform.forward * (mainCam.farClipPlane * k_DebugClippingSafePercentage) + mainCam.transform.position;
                    adjustedOcclusionRadius = celestialProjectedOcclusionRadius(mainCam);
                }
                else
                {
                    positionWS = transform.position;
                }

                Color previousH = Handles.color;
                Color previousG = Gizmos.color;
                Handles.color = Color.red;
                Gizmos.color = Color.red;
                Vector3 dir = (mainCam.transform.position - positionWS).normalized;
                Handles.DrawWireDisc(positionWS + dir * occlusionOffset, dir, adjustedOcclusionRadius, 1.0f);
                Gizmos.DrawWireSphere(positionWS, occlusionOffset);
                Gizmos.color = previousG;
                Handles.color = previousH;
            }
        }
#endif
    }
}
