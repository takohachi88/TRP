// Unity SRP Core 17.7.0 より移植・改変。© 2020 Unity Technologies ApS (Unity Companion License)
using UnityEngine;
using UnityEngine.Rendering;
using System;
using Random = UnityEngine.Random;
using System.Collections.Generic;
using UnityEngine.Experimental.Rendering;

namespace Trp.PostFx
{
    public sealed class LensFlareCommonTrp
    {
        private static LensFlareCommonTrp s_Instance = null;
        private static readonly object s_Padlock = new object();

        internal readonly struct LensFlareCompInfo
        {
            internal readonly int index;

            internal readonly LensFlareComponentTrp comp;

            internal LensFlareCompInfo(int idx, LensFlareComponentTrp cmp)
            {
                index = idx;
                comp = cmp;
            }
        }

        const int k_DefaultMaxLensFlareWithOcclusion = 128;
        const int k_DefaultMaxFlareWithOcclusionTemporalSample = 8;
        const int k_DefaultMergeNeeded = 1;

        public static int maxLensFlareWithOcclusion = k_DefaultMaxLensFlareWithOcclusion;

        public static int maxLensFlareWithOcclusionTemporalSample = k_DefaultMaxFlareWithOcclusionTemporalSample;

        public static int mergeNeeded = k_DefaultMergeNeeded;

        public static RTHandle occlusionRT => Instance.m_OcclusionRT;

        private RTHandle m_OcclusionRT;

        private List<LensFlareCompInfo> m_Data = new List<LensFlareCompInfo>();
        private List<int> m_AvailableIndicies = new List<int>();

        private int frameIdx = 0;

        internal static readonly int _FlareOcclusionPermutation = Shader.PropertyToID("_FlareOcclusionPermutation");
        internal static readonly int _FlareOcclusionRemapTex = Shader.PropertyToID("_FlareOcclusionRemapTex");
        internal static readonly int _FlareOcclusionTex = Shader.PropertyToID("_FlareOcclusionTex");
        internal static readonly int _FlareOcclusionIndex = Shader.PropertyToID("_FlareOcclusionIndex");
        internal static readonly int _FlareCloudOpacity = Shader.PropertyToID("_FlareCloudOpacity");
        internal static readonly int _FlareSunOcclusionTex = Shader.PropertyToID("_FlareSunOcclusionTex");
        internal static readonly int _FlareTex = Shader.PropertyToID("_FlareTex");
        internal static readonly int _FlareColorValue = Shader.PropertyToID("_FlareColorValue");
        internal static readonly int _FlareData0 = Shader.PropertyToID("_FlareData0");
        internal static readonly int _FlareData1 = Shader.PropertyToID("_FlareData1");
        internal static readonly int _FlareData2 = Shader.PropertyToID("_FlareData2");
        internal static readonly int _FlareData3 = Shader.PropertyToID("_FlareData3");
        internal static readonly int _FlareData4 = Shader.PropertyToID("_FlareData4");
        internal static readonly int _FlareData5 = Shader.PropertyToID("_FlareData5");
        internal static readonly int _FlareData6 = Shader.PropertyToID("_FlareData6");
        internal static readonly int _FlareRadialTint = Shader.PropertyToID("_FlareRadialTint");

        internal static readonly int _ViewId = Shader.PropertyToID("_ViewId");

        private LensFlareCommonTrp()
        {
        }

        static readonly bool s_SupportsLensFlare16bitsFormat = SystemInfo.IsFormatSupported(GraphicsFormat.R16_SFloat, GraphicsFormatUsage.Render);
        static readonly bool s_SupportsLensFlare32bitsFormat = SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.Render);
        static readonly bool s_SupportsLensFlare16bitsFormatWithLoadStore = SystemInfo.IsFormatSupported(GraphicsFormat.R16_SFloat, GraphicsFormatUsage.LoadStore);
        static readonly bool s_SupportsLensFlare32bitsFormatWithLoadStore = SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.LoadStore);

        // UUM-91313: Some Android Vulkan devices (Adreno 540) don't support R16_SFloat with GraphicsFormatUsage.LoadStore,
        // which is required when creating a render texture with enableRandomWrite flag. Random writes are only needed by
        // the merge step (compute shader using the texture as UAV), so we enable the flag only if merging is enabled.
        static bool requireOcclusionRTRandomWrite => mergeNeeded > 0;

        static bool CheckOcclusionBasedOnDeviceType()
        {
#if UNITY_SERVER
            return false;
#else
            var graphicsDeviceType = SystemInfo.graphicsDeviceType;
            return graphicsDeviceType != GraphicsDeviceType.Null &&
                   graphicsDeviceType != GraphicsDeviceType.OpenGLES3 &&
                   graphicsDeviceType != GraphicsDeviceType.OpenGLCore &&
                   graphicsDeviceType != GraphicsDeviceType.WebGPU;
#endif
        }

        public static bool IsOcclusionRTCompatible()
        {
            if (requireOcclusionRTRandomWrite)
            {
                return CheckOcclusionBasedOnDeviceType() &&
                       (s_SupportsLensFlare16bitsFormatWithLoadStore || s_SupportsLensFlare32bitsFormatWithLoadStore);
            }
            return CheckOcclusionBasedOnDeviceType() &&
                    (s_SupportsLensFlare16bitsFormat || s_SupportsLensFlare32bitsFormat);
        }

        static GraphicsFormat GetOcclusionRTFormat()
        {
            // SystemInfo.graphicsDeviceType == {GraphicsDeviceType.Direct3D12, GraphicsDeviceType.GameCoreXboxSeries, GraphicsDeviceType.XboxOneD3D12, GraphicsDeviceType.PlayStation5, ...}
            if (requireOcclusionRTRandomWrite ? s_SupportsLensFlare16bitsFormatWithLoadStore : s_SupportsLensFlare16bitsFormat)
                return GraphicsFormat.R16_SFloat;
            else
                // Needed a R32_SFloat for Metal or/and DirectX < 11.3
                return GraphicsFormat.R32_SFloat;
        }

        public static void Initialize()
        {
            Instance.Init();
        }

        void Init()
        {
            frameIdx = 0;
            if (IsOcclusionRTCompatible())
            {
                // The height of occlusion texture is:
                //      - '1': when no temporal accumulation
                //      - 'maxLensFlareWithOcclusionTemporalSample + 1': for temporal accumulation, useful when TAA enabled
                if (m_OcclusionRT == null)
                {
                    m_OcclusionRT = RTHandles.Alloc(
                        width: maxLensFlareWithOcclusion,
                        height: Mathf.Max(mergeNeeded * (maxLensFlareWithOcclusionTemporalSample + 1), 1),
                        format: GetOcclusionRTFormat(),
                        slices: 1, // SRP Coreの共通HLSLは遮蔽結果をTexture2DArrayで読む。
                        enableRandomWrite: requireOcclusionRTRandomWrite,
                        dimension: TextureDimension.Tex2DArray);
                }
            }
        }

        public static void Dispose()
        {
            s_Instance?.Cleanup();
        }

        void Cleanup()
        {
            if (m_OcclusionRT != null)
            {
                RTHandles.Release(occlusionRT);
                m_OcclusionRT = null;
            }
        }

        public static LensFlareCommonTrp Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    lock (s_Padlock)
                    {
                        s_Instance ??= new LensFlareCommonTrp();
                    }
                }

                return s_Instance;
            }
        }

        public bool IsEmpty()
        {
            return m_Data.Count == 0;
        }

        // 遮蔽が必要な光源がないカメラでは、深度の読み取りと遮蔽RTのクリアを省く。
        internal bool NeedsOcclusion(Camera camera)
        {
            foreach (var info in m_Data)
            {
                var component = info.comp;
                if (component && component.useOcclusion && !IsHidden(camera, component, component.lensFlareData))
                    return true;
            }
            return false;
        }

        int GetNextAvailableIndex()
        {
            int nextIndex;

            if (m_AvailableIndicies.Count == 0)
            {
                nextIndex = m_Data.Count;
            }
            else
            {
                int end = m_AvailableIndicies.Count - 1;
                nextIndex = m_AvailableIndicies[end];
                m_AvailableIndicies.RemoveAt(end);
            }

            return nextIndex;
        }

        public void AddData(LensFlareComponentTrp newData)
        {
            Debug.Assert(s_Instance == this, "LensFlareCommonTrp can have only one instance");

            bool found = false;
            foreach (LensFlareCompInfo data in m_Data)
            {
                if (data.comp == newData)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                m_Data.Add(new LensFlareCompInfo(GetNextAvailableIndex(), newData));
            }
        }

        public void RemoveData(LensFlareComponentTrp data)
        {
            Debug.Assert(s_Instance == this, "LensFlareCommonTrp can have only one instance");

            int index = -1;
            for (int i = 0, imax = m_Data.Count; i < imax; ++i)
            {
                if (m_Data[i].comp == data)
                {
                    index = i;
                    break;
                }
            }

            if (index >= 0)
            {
                LensFlareCompInfo info = m_Data[index];
                m_AvailableIndicies.Add(info.index);

                int end = m_Data.Count - 1;
                if (index != end)
                {
                    m_Data[index] = m_Data[end];
                }

                m_Data.RemoveAt(end);

                if (m_Data.Count == 0)
                    m_AvailableIndicies.Clear();
            }
        }
        static bool IsHidden(Camera cam, LensFlareComponentTrp comp, LensFlareDataTrp data)
        {
            if (!comp.enabled ||
                !comp.gameObject.activeSelf ||
                !comp.gameObject.activeInHierarchy ||
                data == null ||
                data.elements == null ||
                data.elements.Length == 0 ||
                comp.intensity <= 0.0f ||
                ((cam.cullingMask & (1 << comp.gameObject.layer)) == 0))
                return true;

            return false;
        }

        static Vector4 InternalGetFlareData0(
            Vector2 screenPos,
            Vector2 translationScale,
            Vector2 rayOff0,
            Vector2 vLocalScreenRatio,
            float angleDeg,
            float position,
            float angularOffset,
            Vector2 positionOffset,
            bool autoRotate
        )
        {
            if (!SystemInfo.graphicsUVStartsAtTop)
            {
                angleDeg *= -1;
                positionOffset.y *= -1;
            }

            float globalCos0 = Mathf.Cos(-angularOffset * Mathf.Deg2Rad);
            float globalSin0 = Mathf.Sin(-angularOffset * Mathf.Deg2Rad);

            Vector2 rayOff = -translationScale * (screenPos + screenPos * (position - 1.0f));
            rayOff = new Vector2(globalCos0 * rayOff.x - globalSin0 * rayOff.y,
                globalSin0 * rayOff.x + globalCos0 * rayOff.y);

            float rotation = angleDeg;

            rotation += 180.0f;
            if (autoRotate)
            {
                Vector2 pos = (rayOff.normalized * vLocalScreenRatio) * translationScale;

                rotation += -Mathf.Rad2Deg * Mathf.Atan2(pos.y, pos.x);
            }
            rotation *= Mathf.Deg2Rad;
            float localCos0 = Mathf.Cos(-rotation);
            float localSin0 = Mathf.Sin(-rotation);

            return new Vector4(localCos0, localSin0, positionOffset.x + rayOff0.x * translationScale.x, -positionOffset.y + rayOff0.y * translationScale.y);
        }
        static Vector2 GetLensFlareRayOffset(Vector2 screenPos, float position, float globalCos0, float globalSin0)
        {
            Vector2 rayOff = -(screenPos + screenPos * (position - 1.0f));
            return new Vector2(globalCos0 * rayOff.x - globalSin0 * rayOff.y,
                               globalSin0 * rayOff.x + globalCos0 * rayOff.y);
        }

        static Vector3 WorldToViewport(Camera camera, bool isLocalLight, bool isCameraRelative, Matrix4x4 viewProjMatrix, Vector3 positionWS)
        {
            if (isLocalLight)
            {
                return WorldToViewportLocal(isCameraRelative, viewProjMatrix, camera.worldToCameraMatrix, camera.transform.position, positionWS, !camera.orthographic);
            }
            else
            {
                return WorldToViewportDistance(camera, positionWS, !camera.orthographic);
            }
        }

        static Vector3 WorldToViewportLocal(bool isCameraRelative, Matrix4x4 viewProjMatrix, Matrix4x4 worldToCameraMatrix, Vector3 cameraPosWS, Vector3 positionWS, bool isPerspective)
        {
            Vector3 localPositionWS = positionWS;
            if (isCameraRelative)
            {
                localPositionWS -= cameraPosWS;
            }
            Vector4 viewportPos4 = viewProjMatrix * new Vector4(localPositionWS.x, localPositionWS.y, localPositionWS.z, isCameraRelative ? 0.0f : 1.0f);
            Vector3 viewportPos;
            if (isPerspective)
            {
                float eyeDepth = viewportPos4.w;
                viewportPos = new Vector3(viewportPos4.x / eyeDepth, viewportPos4.y / eyeDepth, eyeDepth);
            }
            else
            {
                // An orthographic clip space w is always 1.
                // Take the eye depth from the view matrix instead.
                float eyeDepth = -worldToCameraMatrix.MultiplyPoint3x4(positionWS).z;
                viewportPos = new Vector3(viewportPos4.x, viewportPos4.y, eyeDepth);
            }
            viewportPos.x = viewportPos.x * 0.5f + 0.5f;
            viewportPos.y = viewportPos.y * 0.5f + 0.5f;
            viewportPos.y = 1.0f - viewportPos.y;
            return viewportPos;
        }

        static Vector3 WorldToViewportDistance(Camera cam, Vector3 positionWS, bool isPerspective)
        {
            // positionWS is a world point anchored at the camera, so transform as a point.
            Vector3 viewPos = cam.worldToCameraMatrix.MultiplyPoint3x4(positionWS);
            Vector3 viewportPos;
            if (isPerspective)
            {
                Vector4 viewportPos4 = cam.projectionMatrix * new Vector4(viewPos.x, viewPos.y, viewPos.z, 1.0f);
                float eyeDepth = viewportPos4.w;
                viewportPos = new Vector3(viewportPos4.x / eyeDepth, viewportPos4.y / eyeDepth, eyeDepth);
            }
            else
            {
                // A directional light under an orthographic camera has no screen position
                // because there is no vanishing point for the direction to converge on.
                //
                // Instead, we place the flare where the light source itself would be drawn in the skybox.
                // For example, the common case of the sun.
                // Unity draws the skybox of an orthographic camera with an identity projection that
                // passes w into z (See Skybox::SetupSkyboxMatrices).
                // ndc.xy = viewPos.xy / -viewPos.z.
                float eyeDepth = -viewPos.z;
                if (eyeDepth <= 0.0f)
                {
                    // The light is behind the camera or parallel to the image plane.
                    // Use negative depth to reject the flare.
                    return new Vector3(0.0f, 0.0f, -1.0f);
                }
                viewportPos = new Vector3(viewPos.x / eyeDepth, viewPos.y / eyeDepth, eyeDepth);
            }
            viewportPos.x = viewportPos.x * 0.5f + 0.5f;
            viewportPos.y = viewportPos.y * 0.5f + 0.5f;
            return viewportPos;
        }
#if UNITY_EDITOR
        static bool IsPrefabStageEnabled()
        {
            return UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null;
        }

#endif
        static bool ForceSingleElement(LensFlareDataElementTrp element)
        {
            return !element.allowMultipleElement
                || element.count == 1
                || element.flareType == LensFlareType.Ring;
        }

        // Do the once-per-frame setup before we loop over the lens flare
        // components to render them. This involves querying whether we're
        // editing a prefab, checking if lens flares are disabled in scene view,
        // setting the render target, and potentially clearing it.
        // If this returns false, we can early out before rendering anything.
        static bool PreDrawSetup(
            bool clearRenderTarget,
            RenderTargetIdentifier rt,
            Camera cam,
            CommandBuffer cmd
#if UNITY_EDITOR
            , out bool inPrefabStage,
            out GameObject prefabGameObject
#endif
        )
        {
            // Get prefab information if we're in prefab staging mode
#if UNITY_EDITOR
            inPrefabStage = IsPrefabStageEnabled();
            UnityEditor.SceneManagement.PrefabStage prefabStage =UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
            prefabGameObject = null;
            if (prefabStage != null)
            {
                if (prefabStage.prefabContentsRoot == null)
                    return false;

                prefabGameObject = prefabStage.prefabContentsRoot;

            }
#endif

            if (Instance.IsEmpty())
                return false;

            // Early out if we're in the scene view and if flares are disabled
            // there.
#if UNITY_EDITOR
            if (cam.cameraType == CameraType.SceneView)
            {
                // Determine whether the "Animated Materials" checkbox is
                // checked for the current view.
                for (int i = 0; i < UnityEditor.SceneView.sceneViews.Count; i++)
                {
                    var sv = UnityEditor.SceneView.sceneViews[i] as UnityEditor.SceneView;
                    if (sv.camera == cam && !sv.sceneViewState.flaresEnabled)
                    {
                        return false;
                    }
                }
            }
#endif

            CoreUtils.SetRenderTarget(cmd, rt);
            // 共通HLSLには通常の2D深度と遮蔽配列の先頭スライスを指定する。
            cmd.SetGlobalInt(_ViewId, -1);
            if (clearRenderTarget) {
                cmd.ClearRenderTarget(false, true, Color.black);
            }

            return true;
        }

        static bool DoComponent(
            bool occlusionOnly,
            in LensFlareCompInfo info,
            Camera cam,
            Vector3 cameraPositionWS,
            float actualWidth,
            float actualHeight,
            in PaniniParameters panini, bool isCameraRelative,
            Matrix4x4 viewProjMatrix,
            CommandBuffer cmd,
#if UNITY_EDITOR
            bool inPrefabStage,
            GameObject prefabGameObject,
#endif
            out Vector3 flarePosWS,
            out Vector3 flarePosViewport,
            out Vector2 flarePosScreen,
            out Vector3 camToFlare,
            out Light light,
            out bool isDirLight,
            out float flareIntensity,
            out float distanceAttenuation
        )
        {
            // Init out values in case we early out
            flarePosWS = Vector3.zero;
            flarePosViewport = Vector3.zero;
            flarePosScreen = Vector2.zero;
            camToFlare = Vector3.zero;
            isDirLight = false;
            light = null;
            flareIntensity = 0f;
            distanceAttenuation = 1f;

            if (info.comp == null)
                return false;

            LensFlareComponentTrp comp = info.comp;
            LensFlareDataTrp data = comp.lensFlareData;

            if (IsHidden(cam, comp, data))
                return false;

            // If we're in occlusion-only mode, and occlusion isn't used, we can
            // early out. If we're in color mode, this component
            // will be drawn, so we do not early out.
            if (occlusionOnly && !comp.useOcclusion)
                return false;

#if UNITY_EDITOR
            // If we're editing a prefab, but we're not editing this component,
            // we don't want to render it. Early out.
            if (inPrefabStage && !comp.transform.IsChildOf(prefabGameObject.transform))
            {
                return false;
            }
#endif

            // Get the light and some related variables
            {
                if (!comp.TryGetComponent<Light>(out light))
                    light = null;

                if (light != null && light.type == LightType.Directional)
                {
                    // Anchor at the camera, so flarePosWS - cameraPositionWS is the direction to the light.
                    flarePosWS = cameraPositionWS - light.transform.forward * cam.farClipPlane;
                    isDirLight = true;
                }
                else
                {
                    flarePosWS = comp.transform.position;
                }
            }

            // Users can specify a light override. If set, it specifices the light
            // component where color and shape values are fetched from for this
            // component. This only matters in the color pass, and not in the
            // occlusion-only pass.
            if (!occlusionOnly && comp.lightOverride != null)
            {
                light = comp.lightOverride;
            }

            flarePosViewport = WorldToViewport(cam, !isDirLight, isCameraRelative, viewProjMatrix, flarePosWS);

            if (flarePosViewport.z <= 0.0f)
                return false;

            // 深度は投影前の座標で読み、画面外判定・減衰・移動量には投影後の位置を使う。
            Vector3 depthViewport = flarePosViewport;
            flarePosViewport = panini.Project(depthViewport);

            if (!comp.allowOffScreen)
            {
                // Early out if the component is outside the screen
                if (flarePosViewport.x < 0.0f || flarePosViewport.x > 1.0f ||
                    flarePosViewport.y < 0.0f || flarePosViewport.y > 1.0f)
                    return false;
            }

            camToFlare = flarePosWS - cameraPositionWS;
            if (Vector3.Dot(cam.transform.forward, camToFlare) < 0.0f)
                return false;

            float distToObject = camToFlare.magnitude; // TOD: return;
            float coefDistSample = distToObject / comp.maxAttenuationDistance;
            distanceAttenuation = !isDirLight && comp.distanceAttenuationCurve.length > 0 ? comp.distanceAttenuationCurve.Evaluate(coefDistSample) : 1.0f;

            Vector3 viewport = occlusionOnly ? depthViewport : flarePosViewport;
            flarePosScreen = new Vector2(2f * viewport.x - 1f, 1f - 2f * viewport.y);
            if (!SystemInfo.graphicsUVStartsAtTop && isDirLight)
                // Y-flip for OpenGL
                flarePosScreen.y = -flarePosScreen.y;

            float radius = Mathf.Max(Mathf.Abs(2f * flarePosViewport.x - 1f), Mathf.Abs(2f * flarePosViewport.y - 1f));
            float radialsScaleRadius = comp.radialScreenAttenuationCurve.length > 0 ?
                comp.radialScreenAttenuationCurve.Evaluate(radius) : 1.0f;

            // Early out if the component's intensity is zero or negative
            flareIntensity = comp.intensity * radialsScaleRadius * distanceAttenuation;
            if (flareIntensity <= 0.0f)
                return false;

            // 遮蔽RTを使う場合、色パスでは深度比較用の座標を再計算しない。
            if (occlusionOnly || (comp.useOcclusion && !IsOcclusionRTCompatible()))
            {
                cmd.SetGlobalTexture(_FlareOcclusionRemapTex, comp.occlusionRemapCurve.GetTexture());
                float adjustedOcclusionRadius =
                    isDirLight ? comp.celestialProjectedOcclusionRadius(cam) : comp.occlusionRadius;
                Vector2 occlusionRadiusEdgeScreenPos0 = depthViewport;
                Vector2 occlusionRadiusEdgeScreenPos1 = (Vector2)WorldToViewport(cam, !isDirLight, isCameraRelative,
                    viewProjMatrix, flarePosWS + cam.transform.up * adjustedOcclusionRadius);
                float occlusionRadius = (occlusionRadiusEdgeScreenPos1 - occlusionRadiusEdgeScreenPos0).magnitude;

                Vector3 dir = (cam.transform.position - comp.transform.position).normalized;
                Vector3 screenPosZ = WorldToViewport(cam, !isDirLight, isCameraRelative, viewProjMatrix,
                    flarePosWS + dir * comp.occlusionOffset);

                cmd.SetGlobalVector(_FlareData1,
                    new Vector4(occlusionRadius, comp.sampleCount, screenPosZ.z, actualHeight / actualWidth));
            }

            return true;
        }

        internal static void ComputeOcclusion(Material lensFlareShader, Camera cam,
            float actualWidth, float actualHeight,
            in PaniniParameters panini, bool isCameraRelative,
            Vector3 cameraPositionWS,
            Matrix4x4 viewProjMatrix,
            CommandBuffer cmd,
            bool taaEnabled, bool hasCloudLayer, Texture cloudOpacityTexture, Texture sunOcclusionTexture)
        {
            if (!IsOcclusionRTCompatible())
                return;

            // Once-per frame setup
            bool clearRenderTarget = !taaEnabled;
            bool ok = PreDrawSetup(
                clearRenderTarget,
                occlusionRT,
                cam,
                cmd
#if UNITY_EDITOR
                , out bool inPrefabStage,
                out GameObject prefabGameObject
#endif
            );

            if (!ok)
                return;

            float aspect = actualWidth / actualHeight;

            int shaderPassLensFlareOcclusion = lensFlareShader.FindPass("LensFlareOcclusion");
            var instance = Instance;
            foreach (LensFlareCompInfo info in instance.m_Data)
            {
                bool okComp = DoComponent(
                    true,
                    in info,
                    cam,
                    cameraPositionWS,
                    actualWidth,
                    actualHeight,
                    panini, isCameraRelative,
                    viewProjMatrix,
                    cmd,
#if UNITY_EDITOR
                    inPrefabStage,
                    prefabGameObject,
#endif
                    out Vector3 flarePosWS,
                    out Vector3 flarePosViewport,
                    out Vector2 flarePosScreen,
                    out Vector3 camToFlare,
                    out Light light,
                    out bool isDirLight,
                    out float flareIntensity,
                    out float distanceAttenuation
                );
                if (!okComp)
                    continue;

                LensFlareComponentTrp comp = info.comp;

                // Set the occlusion keyword and bind occlusion shader constants
                {
                    cmd.EnableShaderKeyword("FLARE_COMPUTE_OCCLUSION");
                    uint occlusionPermutation = (uint)(1);

                    if (comp.environmentOcclusion && sunOcclusionTexture != null)
                    {
                        occlusionPermutation |= (uint)(4);
                        cmd.SetGlobalTexture(_FlareSunOcclusionTex, sunOcclusionTexture);
                    }

                    int convInt = unchecked((int)occlusionPermutation);
                    cmd.SetGlobalInt(_FlareOcclusionPermutation, convInt);
                }

                const float globalCos0 = 1f; //Mathf.Cos(0.0f);
                const float globalSin0 = 0f; //Mathf.Sin(0.0f);

                float position = 0.0f;

                float usedGradientPosition = Mathf.Clamp01(1.0f - 1e-6f);

                cmd.SetGlobalVector(_FlareData3, new Vector4(comp.allowOffScreen ? 1.0f : -1.0f, usedGradientPosition, Mathf.Exp(Mathf.Lerp(0.0f, 4.0f, 1.0f)), 1.0f / 3.0f));

                Vector2 rayOff = GetLensFlareRayOffset(flarePosScreen, position, globalCos0, globalSin0);
                Vector2 vScreenRatio = new Vector2(aspect, 1f);
                Vector4 flareData0 = InternalGetFlareData0(flarePosScreen, Vector2.one, rayOff, vScreenRatio, 0.0f, position, 0.0f, Vector2.zero, false);

                cmd.SetGlobalVector(_FlareData0, flareData0);
                cmd.SetGlobalVector(_FlareData2, new Vector4(flarePosScreen.x, flarePosScreen.y, 0.0f, 0.0f));

                Rect rect;
                if (taaEnabled)
                    rect = new Rect() { x = info.index, y = instance.frameIdx + mergeNeeded, width = 1, height = 1 };
                else
                    rect = new Rect() { x = info.index, y = 0, width = 1, height = 1 };
                cmd.SetViewport(rect);

                cmd.DrawProcedural(Matrix4x4.identity, lensFlareShader, shaderPassLensFlareOcclusion, MeshTopology.Quads, 4, 1);
            }

            // Clear the remaining buffer if not TAA the whole OcclusionRT is already cleared
            if (taaEnabled)
            {
                CoreUtils.SetRenderTarget(cmd, occlusionRT);
                cmd.SetViewport(new Rect() { x = instance.m_Data.Count, y = 0, width = (maxLensFlareWithOcclusion - instance.m_Data.Count), height = (maxLensFlareWithOcclusionTemporalSample + mergeNeeded) });
                cmd.ClearRenderTarget(false, true, Color.black);
            }

            ++instance.frameIdx;
            instance.frameIdx %= maxLensFlareWithOcclusionTemporalSample;

        }

        static readonly int PolarMap = Shader.PropertyToID("_TrpFlarePolarMap");
        static readonly int PolarParams = Shader.PropertyToID("_TrpFlarePolarParams");
        static readonly int PolarTransform = Shader.PropertyToID("_TrpFlarePolarTransform");

        static void SetPolar(CommandBuffer cmd, LensFlarePolar polar, float distance, float time)
        {
            if (!polar.polarLut || (polar.brightnessIntensity == 0 && polar.distortionIntensity == 0))
            {
                cmd.SetGlobalVector(PolarParams, Vector4.zero);
                return;
            }

            float scroll = polar.scrollOffset + time * polar.scrollSpeed + distance * polar.movementScrollSpeed;
            cmd.SetGlobalTexture(PolarMap, polar.polarLut);
            cmd.SetGlobalVector(PolarParams, new Vector4(polar.polarCenter, polar.brightnessIntensity, polar.distortionIntensity, 1));
            cmd.SetGlobalVector(PolarTransform, new Vector4(polar.tiling.x, polar.tiling.y, scroll, 0));
        }

        static void DrawElementsSingle(LensFlareDataElementTrp element, CommandBuffer cmd, Color globalColorModulation, Light light,
            float compIntensity, float scale, Material lensFlareShader, Vector2 screenPos, bool compAllowOffScreen, Vector2 vScreenRatio, float distance, float velocity, float time, in LensFlareFlicker parentFlicker, int depth, int overdrawPass)
        {
            if (element == null ||
                element.visible == false ||
                (element.lensFlareTexture == null && element.flareType == LensFlareType.Image) ||
                element.localIntensity <= 0.0f ||
                element.count <= 0 ||
                (element.flareType == LensFlareType.LensFlareDataTrp && element.lensFlareData == null))
                return;

            var flicker = parentFlicker.Combine(element.flicker);
            if (element.flareType == LensFlareType.LensFlareDataTrp && element.lensFlareData != null)
            {
                DrawElements(ref element.lensFlareData.elements, cmd, globalColorModulation, light, compIntensity, scale, lensFlareShader, screenPos, compAllowOffScreen, vScreenRatio.x, distance, velocity, time, flicker, depth + 1, overdrawPass);
                return;
            }

            Color colorModulation = globalColorModulation;
            if (light != null && element.modulateByLightColor)
            {
                if (light.useColorTemperature)
                    colorModulation *= light.color * Mathf.CorrelatedColorTemperatureToRGB(light.colorTemperature);
                else
                    colorModulation *= light.color;
            }

            Color curColor = colorModulation;

            // 入れ子を含むすべての倍率を合成してから、描画するElementごとに一度だけ評価する。
            float currentIntensity = element.localIntensity * compIntensity * flicker.Evaluate(distance, velocity, time);

            if (currentIntensity <= 0.0f)
                return;

            Texture texture = element.lensFlareTexture;
            float usedAspectRatio;
            if (element.flareType == LensFlareType.Image)
                usedAspectRatio = element.preserveAspectRatio ? ((((float)texture.height) / (float)texture.width)) : 1.0f;
            else
                usedAspectRatio = 1.0f;

            float rotation = element.rotation;

            Vector2 elemSizeXY;
            if (element.preserveAspectRatio)
            {
                if (usedAspectRatio >= 1.0f)
                {
                    elemSizeXY = new Vector2(element.sizeXY.x / usedAspectRatio, element.sizeXY.y);
                }
                else
                {
                    elemSizeXY = new Vector2(element.sizeXY.x, element.sizeXY.y * usedAspectRatio);
                }
            }
            else
            {
                elemSizeXY = new Vector2(element.sizeXY.x, element.sizeXY.y);
            }
            float scaleSize = 0.1f; // Arbitrary value
            Vector2 size = new Vector2(elemSizeXY.x, elemSizeXY.y);
            float combinedScale = scaleSize * element.uniformScale * scale;
            size *= combinedScale;

            curColor *= element.tint;

            float angularOffset = SystemInfo.graphicsUVStartsAtTop ? element.angularOffset : -element.angularOffset;
            float globalCos0 = Mathf.Cos(-angularOffset * Mathf.Deg2Rad);
            float globalSin0 = Mathf.Sin(-angularOffset * Mathf.Deg2Rad);

            float position = 2.0f * element.position;

            SRPLensFlareBlendMode blendMode = element.blendMode;
            int materialPass = overdrawPass;
            bool custom = element.flareType == LensFlareType.Custom;
            if (custom)
            {
                if (!element.customMaterial)
                    return;

                int customPass = element.customMaterial.FindPass("TrpLensFlare");
                if (customPass < 0)
                    return;

                // デバッグ時は有効なCustomも共通の矩形描画に切り替える。
                if (overdrawPass < 0)
                {
                    lensFlareShader = element.customMaterial;
                    materialPass = customPass;
                }
            }
            else if (overdrawPass < 0)
            {
                if (blendMode == SRPLensFlareBlendMode.Additive)
                    materialPass = lensFlareShader.FindPass("LensFlareAdditive");
                else if (blendMode == SRPLensFlareBlendMode.Screen)
                    materialPass = lensFlareShader.FindPass("LensFlareScreen");
                else if (blendMode == SRPLensFlareBlendMode.Premultiply)
                    materialPass = lensFlareShader.FindPass("LensFlarePremultiply");
                else if (blendMode == SRPLensFlareBlendMode.Lerp)
                    materialPass = lensFlareShader.FindPass("LensFlareLerp");
                else
                    materialPass = lensFlareShader.FindPass("LensFlareOcclusion");
            }

            // Customは白いImageとして共通のTintとIntensityを取得し、シェーダー側で形状を描く。
            SetPolar(cmd, element.polar, distance, time);

            var flareData6 = new Vector4(custom ? (float)LensFlareType.Image : (float)element.flareType, 0, 0, 0);
            if (ForceSingleElement(element))
                cmd.SetGlobalVector(_FlareData6, flareData6);

            if (element.flareType == LensFlareType.Circle ||
                element.flareType == LensFlareType.Polygon ||
                element.flareType == LensFlareType.Ring)
            {
                if (element.inverseSDF)
                {
                    cmd.EnableShaderKeyword("FLARE_INVERSE_SDF");
                }
                else
                {
                    cmd.DisableShaderKeyword("FLARE_INVERSE_SDF");
                }
            }
            else
            {
                cmd.DisableShaderKeyword("FLARE_INVERSE_SDF");
            }

            if (custom)
                cmd.SetGlobalTexture(_FlareTex, Texture2D.whiteTexture);
            else if (element.lensFlareTexture != null)
                cmd.SetGlobalTexture(_FlareTex, element.lensFlareTexture);

            if (element.tintColorType != SRPLensFlareColorType.Constant)
                cmd.SetGlobalTexture(_FlareRadialTint, element.tintGradient.GetTexture());

            float usedGradientPosition = Mathf.Clamp01((1.0f - element.edgeOffset) - 1e-6f);
            if (element.flareType == LensFlareType.Polygon)
                usedGradientPosition = Mathf.Pow(usedGradientPosition + 1.0f, 5);

            Vector2 ComputeLocalSize(Vector2 rayOff, Vector2 rayOff0, Vector2 curSize, AnimationCurve distortionCurve)
            {
                Vector2 rayOffZ = GetLensFlareRayOffset(screenPos, position, globalCos0, globalSin0);
                Vector2 localRadPos;
                float localRadius;
                if (!element.distortionRelativeToCenter)
                {
                    localRadPos = (rayOff - rayOff0) * 0.5f;
                    localRadius = Mathf.Clamp01(Mathf.Max(Mathf.Abs(localRadPos.x), Mathf.Abs(localRadPos.y))); // l1 norm (instead of l2 norm)
                }
                else
                {
                    localRadPos = screenPos + (rayOff + new Vector2(element.positionOffset.x, -element.positionOffset.y)) * element.translationScale;
                    localRadius = Mathf.Clamp01(localRadPos.magnitude); // l2 norm (instead of l1 norm)
                }

                float localLerpValue = Mathf.Clamp01(distortionCurve.Evaluate(localRadius));
                return new Vector2(Mathf.Lerp(curSize.x, element.targetSizeDistortion.x * combinedScale / usedAspectRatio, localLerpValue),
                    Mathf.Lerp(curSize.y, element.targetSizeDistortion.y * combinedScale, localLerpValue));
            }

            float usedSDFRoundness = element.sdfRoundness;

            Vector4 data3 =
                new Vector4(compAllowOffScreen ? 1.0f : -1.0f,
                            usedGradientPosition,
                            Mathf.Exp(Mathf.Lerp(0.0f, 4.0f, Mathf.Clamp01(1.0f - element.fallOff))),
                            element.flareType == LensFlareType.Ring ? element.ringThickness : 1.0f / (float)element.sideCount);
            cmd.SetGlobalVector(_FlareData3, data3);
            if (element.flareType == LensFlareType.Polygon)
            {
                float invSide = 1.0f / (float)element.sideCount;
                float rCos = Mathf.Cos(Mathf.PI * invSide);
                float roundValue = rCos * usedSDFRoundness;
                float r = rCos - roundValue;
                float an = 2.0f * Mathf.PI * invSide;
                float he = r * Mathf.Tan(0.5f * an);
                cmd.SetGlobalVector(_FlareData4, new Vector4(usedSDFRoundness, r, an, he));
            }
            else if (element.flareType == LensFlareType.Ring)
            {
                cmd.SetGlobalVector(_FlareData4, new Vector4(element.noiseAmplitude, element.noiseFrequency, element.noiseSpeed, 0.0f));
            }
            else
            {
                cmd.SetGlobalVector(_FlareData4, new Vector4(usedSDFRoundness, 0.0f, 0.0f, 0.0f));
            }

            cmd.SetGlobalVector(_FlareData5, new Vector4((float)(element.tintColorType), currentIntensity, element.shapeCutOffSpeed, element.shapeCutOffRadius));
            if (ForceSingleElement(element))
            {
                Vector2 localSize = size;
                Vector2 rayOff = GetLensFlareRayOffset(screenPos, position, globalCos0, globalSin0);
                if (element.enableRadialDistortion)
                {
                    Vector2 rayOff0 = GetLensFlareRayOffset(screenPos, 0.0f, globalCos0, globalSin0);
                    localSize = ComputeLocalSize(rayOff, rayOff0, localSize, element.distortionCurve);
                }
                Vector4 flareData0 = InternalGetFlareData0(screenPos, element.translationScale, rayOff, vScreenRatio, rotation, position, angularOffset, element.positionOffset, element.autoRotate);

                cmd.SetGlobalVector(_FlareData0, flareData0);
                cmd.SetGlobalVector(_FlareData2, new Vector4(screenPos.x, screenPos.y, localSize.x, localSize.y));
                cmd.SetGlobalVector(_FlareColorValue, curColor);

                cmd.DrawProcedural(Matrix4x4.identity, lensFlareShader, materialPass, MeshTopology.Quads, 4, 1);
            }
            else
            {
                float dLength = 2.0f * element.lengthSpread / ((float)(element.count - 1));

                if (element.distribution == SRPLensFlareDistribution.Uniform)
                {
                    float uniformAngle = 0.0f;
                    for (int elemIdx = 0; elemIdx < element.count; ++elemIdx)
                    {
                        Vector2 localSize = size;
                        Vector2 rayOff = GetLensFlareRayOffset(screenPos, position, globalCos0, globalSin0);
                        if (element.enableRadialDistortion)
                        {
                            Vector2 rayOff0 = GetLensFlareRayOffset(screenPos, 0.0f, globalCos0, globalSin0);
                            localSize = ComputeLocalSize(rayOff, rayOff0, localSize, element.distortionCurve);
                        }

                        float timeScale = element.count >= 2 ? ((float)elemIdx) / ((float)(element.count - 1)) : 0.5f;

                        Color col = element.colorGradient.Evaluate(timeScale);

                        Vector4 flareData0 = InternalGetFlareData0(screenPos, element.translationScale, rayOff, vScreenRatio, rotation + uniformAngle, position, angularOffset, element.positionOffset, element.autoRotate);
                        cmd.SetGlobalVector(_FlareData0, flareData0);

                        flareData6.y = (float)elemIdx;
                        cmd.SetGlobalVector(_FlareData6, flareData6);
                        cmd.SetGlobalVector(_FlareData2, new Vector4(screenPos.x, screenPos.y, localSize.x, localSize.y));
                        cmd.SetGlobalVector(_FlareColorValue, curColor * col);

                        cmd.DrawProcedural(Matrix4x4.identity, lensFlareShader, materialPass, MeshTopology.Quads, 4, 1);
                        position += dLength;
                        uniformAngle += element.uniformAngle;
                    }
                }
                else if (element.distribution == SRPLensFlareDistribution.Random)
                {
                    Random.State backupRandState = UnityEngine.Random.state;
                    Random.InitState(element.seed);
                    Vector2 side = new Vector2(globalSin0, globalCos0);
                    side *= element.positionVariation.y;
                    float RandomRange(float min, float max)
                    {
                        return Random.Range(min, max);
                    }

                    for (int elemIdx = 0; elemIdx < element.count; ++elemIdx)
                    {
                        float localIntensity = RandomRange(-1.0f, 1.0f) * element.intensityVariation + 1.0f;

                        Vector2 rayOff = GetLensFlareRayOffset(screenPos, position, globalCos0, globalSin0);
                        Vector2 localSize = size;
                        if (element.enableRadialDistortion)
                        {
                            Vector2 rayOff0 = GetLensFlareRayOffset(screenPos, 0.0f, globalCos0, globalSin0);
                            localSize = ComputeLocalSize(rayOff, rayOff0, localSize, element.distortionCurve);
                        }

                        localSize += localSize * (element.scaleVariation * RandomRange(-1.0f, 1.0f));

                        Color randCol = element.colorGradient.Evaluate(RandomRange(0.0f, 1.0f));

                        Vector2 localPositionOffset = element.positionOffset + RandomRange(-1.0f, 1.0f) * side;

                        float localRotation = rotation + RandomRange(-Mathf.PI, Mathf.PI) * element.rotationVariation;

                        if (localIntensity > 0.0f)
                        {
                            Vector4 flareData0 = InternalGetFlareData0(screenPos, element.translationScale, rayOff, vScreenRatio, localRotation, position, angularOffset, localPositionOffset, element.autoRotate);
                            cmd.SetGlobalVector(_FlareData0, flareData0);
                            flareData6.y = (float)elemIdx;
                            cmd.SetGlobalVector(_FlareData6, flareData6);
                            cmd.SetGlobalVector(_FlareData2, new Vector4(screenPos.x, screenPos.y, localSize.x, localSize.y));
                            cmd.SetGlobalVector(_FlareColorValue, curColor * randCol * localIntensity);

                            cmd.DrawProcedural(Matrix4x4.identity, lensFlareShader, materialPass, MeshTopology.Quads, 4, 1);
                        }

                        position += dLength;
                        position += 0.5f * dLength * RandomRange(-1.0f, 1.0f) * element.positionVariation.x;
                    }
                    Random.state = backupRandState;
                }
                else if (element.distribution == SRPLensFlareDistribution.Curve)
                {
                    for (int elemIdx = 0; elemIdx < element.count; ++elemIdx)
                    {
                        float timeScale = element.count >= 2 ? ((float)elemIdx) / ((float)(element.count - 1)) : 0.5f;

                        Color col = element.colorGradient.Evaluate(timeScale);

                        float positionSpacing = element.positionCurve.length > 0 ? element.positionCurve.Evaluate(timeScale) : 1.0f;

                        float localPos = position + 2.0f * element.lengthSpread * positionSpacing;
                        Vector2 rayOff = GetLensFlareRayOffset(screenPos, localPos, globalCos0, globalSin0);
                        Vector2 localSize = size;
                        if (element.enableRadialDistortion)
                        {
                            Vector2 rayOff0 = GetLensFlareRayOffset(screenPos, 0.0f, globalCos0, globalSin0);
                            localSize = ComputeLocalSize(rayOff, rayOff0, localSize, element.distortionCurve);
                        }
                        float sizeCurveValue = element.scaleCurve.length > 0 ? element.scaleCurve.Evaluate(timeScale) : 1.0f;
                        localSize *= sizeCurveValue;

                        float angleFromCurve = element.uniformAngleCurve.Evaluate(timeScale) * (180.0f - (180.0f / (float)element.count));

                        Vector4 flareData0 = InternalGetFlareData0(screenPos, element.translationScale, rayOff, vScreenRatio, rotation + angleFromCurve, localPos, angularOffset, element.positionOffset, element.autoRotate);
                        cmd.SetGlobalVector(_FlareData0, flareData0);
                        flareData6.y = (float)elemIdx;
                        cmd.SetGlobalVector(_FlareData6, flareData6);
                        cmd.SetGlobalVector(_FlareData2, new Vector4(screenPos.x, screenPos.y, localSize.x, localSize.y));
                        cmd.SetGlobalVector(_FlareColorValue, curColor * col);

                        cmd.DrawProcedural(Matrix4x4.identity, lensFlareShader, materialPass, MeshTopology.Quads, 4, 1);
                    }
                }
            }
        }

#if UNITY_EDITOR
        // Projectウィンドウ用。シーンの光源や遮蔽には依存せず、実際のElement描画を再利用する。
        public static void DrawStaticPreview(LensFlareDataTrp data, Material material, CommandBuffer cmd, int width, int height)
        {
            var elements = data.elements;
            if (elements == null || elements.Length == 0)
                return;

            // 単独の形状は大きく見せ、複数のゴーストは斜めの光軸上に並べる。
            bool single = elements.Length == 1 && elements[0] != null && ForceSingleElement(elements[0])
                && elements[0].flareType != LensFlareType.LensFlareDataTrp && elements[0].position == 0f;
            Vector2 source = single ? Vector2.zero : new Vector2(-0.55f, 0.35f);
            float scale = single ? 6f : 2f;
            cmd.SetGlobalVector("_ScaledScreenParams", new Vector4(width, height, 1f + 1f / width, 1f + 1f / height));
            cmd.DisableShaderKeyword("FLARE_HAS_OCCLUSION");
            DrawElements(ref elements, cmd, Color.white, null, 1f, scale, material, source, true,
                (float)width / height, 0f, 0f, 0f, default, 0, -1);
        }
#endif

        static void DrawElements(ref LensFlareDataElementTrp[] elements, CommandBuffer cmd, Color globalColorModulation, Light light,
            float compIntensity, float scale, Material lensFlareShader, Vector2 screenPos, bool compAllowOffScreen, float aspect, float distance, float velocity, float time, in LensFlareFlicker parentFlicker, int depth, int overdrawPass)
        {
            if (elements == null) return;
            if (depth > 16)
            {
                Debug.LogWarning("LensFlareDataTrp contains too deep recursive asset (> 16). Be careful to not have recursive aggregation, A contains B, B contains A, ... which will produce an infinite loop.");
                return;
            }

            foreach (LensFlareDataElementTrp element in elements)
            {
                DrawElementsSingle(element, cmd, globalColorModulation, light, compIntensity, scale, lensFlareShader, screenPos, compAllowOffScreen, new Vector2(aspect, 1), distance, velocity, time, parentFlicker, depth, overdrawPass);
            }
        }
        internal static void DoLensFlareDataDrivenCommon(Material lensFlareShader, Camera cam, Rect viewport,
            float actualWidth, float actualHeight,
            in PaniniParameters panini, bool isCameraRelative,
            Vector3 cameraPositionWS,
            Matrix4x4 viewProjMatrix,
            CommandBuffer cmd,
            bool taaEnabled, bool hasCloudLayer, Texture cloudOpacityTexture, Texture sunOcclusionTexture,
            RenderTargetIdentifier colorBuffer,
            System.Func<Light, Camera, Vector3, float> GetLensFlareLightAttenuation,
            bool debugView, bool occlusionAvailable, int overdrawPass)
        {
            // Once-per frame setup
            bool clearRenderTarget = debugView;
            bool ok = PreDrawSetup(
                clearRenderTarget,
                colorBuffer,
                cam,
                cmd
#if UNITY_EDITOR
                , out bool inPrefabStage,
                out GameObject prefabGameObject
#endif
            );

            if (!ok)
                return;

            cmd.SetViewport(viewport);
            float aspect = actualWidth / actualHeight;
            bool useOcclusionRT = IsOcclusionRTCompatible();
            if (useOcclusionRT)
                cmd.DisableShaderKeyword("FLARE_OPENGL3_OR_OPENGLCORE");
            else
                cmd.EnableShaderKeyword("FLARE_OPENGL3_OR_OPENGLCORE");

            var instance = Instance;
            foreach (LensFlareCompInfo info in instance.m_Data)
            {
                // 深度がないカメラでも、遮蔽を要求しない光源は描画できる。
                if (!occlusionAvailable && info.comp && info.comp.useOcclusion)
                    continue;

                bool okComp = DoComponent(
                    false,
                    in info,
                    cam,
                    cameraPositionWS,
                    actualWidth,
                    actualHeight,
                    panini, isCameraRelative,
                    viewProjMatrix,
                    cmd,
#if UNITY_EDITOR
                    inPrefabStage,
                    prefabGameObject,
#endif
                    out Vector3 flarePosWS,
                    out Vector3 flarePosViewport,
                    out Vector2 flarePosScreen,
                    out Vector3 camToFlare,
                    out Light light,
                    out bool isDirLight,
                    out float flareIntensity,
                    out float distanceAttenuation
                );
                if (!okComp)
                    continue;

                LensFlareComponentTrp comp = info.comp;

                if (comp.useOcclusion)
                {
                    if (useOcclusionRT)
                    {
                        cmd.SetGlobalTexture(_FlareOcclusionTex, occlusionRT);
                        cmd.SetGlobalVector(_FlareOcclusionIndex, new Vector4(info.index, 0, 0, 0));
                    }
                    cmd.EnableShaderKeyword("FLARE_HAS_OCCLUSION");
                }
                else
                {
                    cmd.DisableShaderKeyword("FLARE_HAS_OCCLUSION");
                }

                // 移動履歴は色パスで一度だけ進め、子アセットにも同じ位相を渡す。
                float distance = comp.UpdateDistance(cam, flarePosViewport, aspect, out float velocity);
                float time = Time.time;
                float coefScaleSample = camToFlare.magnitude / comp.maxAttenuationScale;
                float scaleByDistance = !isDirLight && comp.scaleByDistanceCurve.length >= 1 ? comp.scaleByDistanceCurve.Evaluate(coefScaleSample) : 1.0f;

                Color globalColorModulation = Color.white;
                if (light != null)
                {
                    if (comp.attenuationByLightShape)
                        globalColorModulation *= GetLensFlareLightAttenuation(light, cam, -camToFlare.normalized);
                }

                globalColorModulation *= distanceAttenuation;
                DrawElements(ref comp.lensFlareData.elements, cmd, globalColorModulation, light,
                    flareIntensity, scaleByDistance * comp.scale, lensFlareShader,
                    flarePosScreen, comp.allowOffScreen, aspect, distance, velocity, time, comp.flicker, 0, overdrawPass);
            }

        }
    }
}
