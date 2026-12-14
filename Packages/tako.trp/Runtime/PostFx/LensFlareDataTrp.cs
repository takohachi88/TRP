// Unity SRP Core 17.7.0 より移植・改変。© 2020 Unity Technologies ApS (Unity Companion License)
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace Trp.PostFx
{
    [System.Serializable]
    public enum LensFlareType
    {
        Image,
        Circle,
        Polygon,
        Ring,
        LensFlareDataTrp,
        Custom
    }
    [System.Serializable]
    public sealed class LensFlareDataElementTrp
    {
        public Material customMaterial;
        // Component側の設定をそのまま通す倍率から開始する。
        public LensFlareFlicker flicker = new(1f);
        public LensFlarePolar polar = new();

        public LensFlareDataElementTrp()
        {
            lensFlareData = null;

            visible = true;

            localIntensity = 1.0f;
            position = 0.0f;
            positionOffset = new Vector2(0.0f, 0.0f);
            angularOffset = 0.0f;
            translationScale = new Vector2(1.0f, 1.0f);
            lensFlareTexture = null;
            uniformScale = 1.0f;
            sizeXY = Vector2.one;
            allowMultipleElement = false;
            count = 5;
            rotation = 0.0f;
            preserveAspectRatio = false;

            // Ring
            ringThickness = 0.25f;

            // Hoop
            hoopFactor = 1.0f;

            // Shimmer
            noiseAmplitude = 1.0f;
            noiseFrequency = 1;
            noiseSpeed = 0;

            shapeCutOffSpeed = 0.0f;
            shapeCutOffRadius = 10.0f;

            tintColorType = SRPLensFlareColorType.Constant;
            tint = new Color(1.0f, 1.0f, 1.0f, 0.5f);
            tintGradient = new TextureGradient(
                new GradientColorKey[] { new GradientColorKey(Color.black, 0.0f), new GradientColorKey(Color.white, 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) });
            blendMode = SRPLensFlareBlendMode.Additive;

            autoRotate = false;
            flareType = LensFlareType.Circle;

            distribution = SRPLensFlareDistribution.Uniform;

            lengthSpread = 1f;
            colorGradient = new Gradient();
            colorGradient.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(Color.white, 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) });
            positionCurve = new AnimationCurve(new Keyframe(0.0f, 0.0f, 1.0f, 1.0f), new Keyframe(1.0f, 1.0f, 1.0f, -1.0f));
            scaleCurve = new AnimationCurve(new Keyframe(0.0f, 1.0f), new Keyframe(1.0f, 1.0f));
            uniformAngle = 0.0f;
            uniformAngleCurve = new AnimationCurve(new Keyframe(0.0f, 0.0f), new Keyframe(1.0f, 0.0f));

            // Random
            seed = 0;
            intensityVariation = 0.75f;
            positionVariation = new Vector2(1.0f, 0.0f);
            scaleVariation = 1.0f;
            rotationVariation = 180.0f;

            // Distortion
            enableRadialDistortion = false;
            targetSizeDistortion = Vector2.one;
            distortionCurve = new AnimationCurve(new Keyframe(0.0f, 0.0f, 1.0f, 1.0f), new Keyframe(1.0f, 1.0f, 1.0f, -1.0f));
            distortionRelativeToCenter = false;

            // Parameters for Procedural
            fallOff = 1.0f;
            edgeOffset = 0.1f;
            sdfRoundness = 0.0f;
            sideCount = 6;
            inverseSDF = false;
        }

        public LensFlareDataTrp lensFlareData;

        public bool visible;

        public float position;

        public Vector2 positionOffset;

        public float angularOffset;

        public Vector2 translationScale;

        // For Hoop
        [Range(0.0f, 1.0f)]
        public float ringThickness;

        [Range(-1.0f, 1.0f)]
        public float hoopFactor;

        // For Ring
        public float noiseAmplitude;
        public int noiseFrequency;
        public float noiseSpeed;

        public float shapeCutOffSpeed;
        public float shapeCutOffRadius;

        [Min(0), SerializeField, FormerlySerializedAs("localIntensity")]
        float m_LocalIntensity;

        public float localIntensity
        {
            get => m_LocalIntensity;
            set => m_LocalIntensity = Mathf.Max(0, value);
        }

        public Texture lensFlareTexture;

        public float uniformScale;

        public Vector2 sizeXY;

        public bool allowMultipleElement;

        [Min(1), SerializeField, FormerlySerializedAs("count")]
        int m_Count;

        public int count
        {
            get => m_Count;
            set => m_Count = Mathf.Max(1, value);
        }

        public bool preserveAspectRatio;

        public float rotation;

        public SRPLensFlareColorType tintColorType;

        public Color tint;

        public TextureGradient tintGradient;

        public SRPLensFlareBlendMode blendMode;

        public bool autoRotate;

        public LensFlareType flareType;

        public bool modulateByLightColor;

        public SRPLensFlareDistribution distribution;

        public float lengthSpread;

        public AnimationCurve positionCurve;

        public AnimationCurve scaleCurve;

        public int seed;

        public Gradient colorGradient;

        [Range(0, 1), SerializeField, FormerlySerializedAs("intensityVariation")]
        float m_IntensityVariation;

        public float intensityVariation
        {
            get => m_IntensityVariation;
            set => m_IntensityVariation = Mathf.Max(0, value);
        }

        public Vector2 positionVariation;

        public float scaleVariation;

        public float rotationVariation;

        public bool enableRadialDistortion;

        public Vector2 targetSizeDistortion;

        public AnimationCurve distortionCurve;

        public bool distortionRelativeToCenter;

        [Range(0, 1), SerializeField, FormerlySerializedAs("fallOff")]
        float m_FallOff;

        public float fallOff
        {
            get => m_FallOff;
            set => m_FallOff = Mathf.Clamp01(value);
        }

        [Range(0, 1), SerializeField, FormerlySerializedAs("edgeOffset")]
        float m_EdgeOffset;

        public float edgeOffset
        {
            get => m_EdgeOffset;
            set => m_EdgeOffset = Mathf.Clamp01(value);
        }

        [Min(3), SerializeField, FormerlySerializedAs("sideCount")]
        int m_SideCount;

        public int sideCount
        {
            get => m_SideCount;
            set => m_SideCount = Mathf.Max(3, value);
        }

        [Range(0, 1), SerializeField, FormerlySerializedAs("sdfRoundness")]
        float m_SdfRoundness;

        public float sdfRoundness
        {
            get => m_SdfRoundness;
            set => m_SdfRoundness = Mathf.Clamp01(value);
        }

        public bool inverseSDF;

        public float uniformAngle;

        public AnimationCurve uniformAngleCurve;
    }

    [System.Serializable]
    public struct LensFlareFlicker
    {
        [Min(0)] public float intensity;
        public float speed;
        [Min(0), Tooltip("画面の高さを毎秒1回分移動するときに加える強さ。Element側はその倍率。")]
        public float movementIntensity;
        [Min(0), Tooltip("画面の高さを毎秒1回分移動するときに加える速さ。Element側はその倍率。")]
        public float movementSpeed;
        [InspectorName("Flicker Offset")] public float offset;
        [Range(0, 1)] public float smoothness;

        public LensFlareFlicker(float initialValue)
        {
            intensity = speed = movementIntensity = movementSpeed = initialValue;
            offset = 0f;
            smoothness = 1f;
        }

        // 親の値をコピーして倍率を適用し、他のElementや共有アセットには影響させない。
        internal LensFlareFlicker Combine(in LensFlareFlicker element)
        {
            return new LensFlareFlicker
            {
                intensity = intensity * element.intensity,
                speed = speed * element.speed,
                movementIntensity = movementIntensity * element.movementIntensity,
                movementSpeed = movementSpeed * element.movementSpeed,
                offset = offset + element.offset,
                smoothness = smoothness * element.smoothness
            };
        }

        internal float Evaluate(float distance, float velocity, float time)
        {
            float amplitude = intensity + velocity * movementIntensity;
            if (amplitude <= 0 || (speed == 0 && movementSpeed == 0))
                return 1f;

            // 速度の時間積分は累積移動距離。現在の速度を経過時間に掛けると加減速時に位相が飛ぶ。
            float phase = time * speed + distance * movementSpeed + offset;
            float start = Mathf.Floor(phase);
            float t = Mathf.SmoothStep(0, 1, (phase - start - 0.5f) / Mathf.Max(0.001f, smoothness) + 0.5f);
            float a = Mathf.PerlinNoise(start * 0.73f, 0.37f);
            float b = Mathf.PerlinNoise((start + 1) * 0.73f, 0.37f);
            return Mathf.Max(0, 1 + amplitude * (2 * Mathf.Lerp(a, b, t) - 1));
        }
    }

    [System.Serializable]
    public sealed class LensFlarePolar
    {
        [Tooltip("Xは角度、Yは半径。Rは明暗、Gは変位。基準値は0.5。Linear・Repeat推奨。")]
        public Texture2D polarLut;
        [Range(0, 1), Tooltip("0はElementの中心、1は光源の中心")]
        public float polarCenter;
        public float brightnessIntensity;
        public float distortionIntensity;
        public Vector2 tiling = Vector2.one;
        public float scrollSpeed;
        public float movementScrollSpeed;
        public float scrollOffset;
    }

    [CreateAssetMenu(menuName = TrpConstants.PATH_CREATE_MENU + "LensFlare", fileName = "LensFlareDataTrp")]
    public sealed class LensFlareDataTrp : ScriptableObject
    {
        public LensFlareDataElementTrp[] elements = { new() };

        void OnValidate()
        {
            foreach (var element in elements)
                element?.tintGradient?.SetDirty();
        }

        void OnDisable()
        {
            foreach (var element in elements)
                element?.tintGradient?.Release();
        }
    }
}
