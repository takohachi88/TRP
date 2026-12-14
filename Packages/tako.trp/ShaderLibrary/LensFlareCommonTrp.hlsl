#ifndef TRP_LENS_FLARE_INCLUDED
#define TRP_LENS_FLARE_INCLUDED

#include "Packages/tako.trp/ShaderLibrary/Common.hlsl"
#include "Packages/tako.trp/ShaderLibrary/UnityInput.hlsl"
#include "Packages/tako.trp/ShaderLibrary/DeclareDepthTexture.hlsl"
// 既存のCustomシェーダーも頂点エントリーポイントをvertのまま使えるようにする。
#define vert VertLensFlareCore
#include "Packages/com.unity.render-pipelines.core/Runtime/PostProcessing/Shaders/LensFlareCommon.hlsl"
#undef vert

TEXTURE2D(_TrpFlarePolarMap);
SAMPLER(sampler_TrpFlarePolarMap);
float4 _TrpFlarePolarParams;    // 中心補間、輝度、変位、有効フラグ
float4 _TrpFlarePolarTransform; // タイリングXY、半径方向のスクロール

VaryingsLensFlare vert(AttributesLensFlare input, uint instanceID : SV_InstanceID)
{
    VaryingsLensFlare output = VertLensFlareCore(input, instanceID);
    // Gの変位は最大で半径×強度。元の形状とLUTの縮尺を保つため、UVも同じ比率で広げる。
    float padding = abs(_TrpFlarePolarParams.z);
    float2 center = _ScreenPos + _PositionTranslate;
    output.positionCS.xy += (output.positionCS.xy - center) * padding;
    output.screenPos = output.positionCS.xy;
    output.texcoord += (output.texcoord - 0.5) * padding;
    return output;
}

half ApplyFlarePolar(inout VaryingsLensFlare input)
{
    // NDC上で中心を補間。光源基準では画面の高さの半分を半径1とする。
    float center = _TrpFlarePolarParams.x;
    float2 origin = _ScreenPos + _PositionTranslate * (1.0 - center);
    float2 delta = input.screenPos - origin;
    float2 screenSize = GetScaledScreenParams().xy;
    delta.x *= screenSize.x * rcp(screenSize.y);

    // Element基準では回転・縦横比を戻し、楕円でも輪郭が半径1になるようにする。
    float2 local;
    Rotate(local, delta, _LocalCos0, -_LocalSin0);
    float2 invSize = rcp(max(abs(_FlareSize), 1e-6));
    float2 scaledLocal = local * invSize;
    float localRadius = length(scaledLocal);
    float radius = lerp(localRadius, length(delta), center);
    float angle = dot(delta, delta) > 0.0 ? atan2(delta.y, delta.x) : 0.0;
    float2 polarUV = float2(angle * INV_TWO_PI + 0.5, radius);
    polarUV = polarUV * _TrpFlarePolarTransform.xy + float2(0, _TrpFlarePolarTransform.z);
    half2 lut = SAMPLE_TEXTURE2D_LOD(_TrpFlarePolarMap, sampler_TrpFlarePolarMap, polarUV, 0).rg * 2.0h - 1.0h;

    // 変位量はElementの半径単位。QuadのUV軸に合わせて符号を補正する。
    float2 direction = scaledLocal * rcp(max(localRadius, 1e-6));
    direction.x = -direction.x;
#if !UNITY_UV_STARTS_AT_TOP
    direction.y = -direction.y;
#endif
    input.texcoord += direction * (0.5 * lut.g * _TrpFlarePolarParams.z);
    return max(0.0h, 1.0h + lut.r * (half)_TrpFlarePolarParams.y);
}

// Custom用のPass名はTrpLensFlare。TRP_CUSTOM_FLAREを定義し、
// half4 CustomFlare(float2 uv)で色とアルファを返す。BlendはPass側で指定する。
#ifdef TRP_CUSTOM_FLARE
half4 CustomFlare(float2 uv);
#endif

half4 FragTrpFlare(VaryingsLensFlare input) : SV_Target
{
#if defined(FLARE_HAS_OCCLUSION)
    // 完全に隠れた場合は極座標変換、LUT読み取り、Customの評価をすべて省く。
    UNITY_BRANCH
    if (input.occlusion <= 0.0)
        return 0.0h;
#endif
    half brightness = 1.0h;
    UNITY_BRANCH
    if (_TrpFlarePolarParams.w != 0)
    {
        brightness = ApplyFlarePolar(input);
        // 変形後に元の画像外を参照する部分では、RepeatやClampによる縁の複製を防ぐ。
        if (any(abs(input.texcoord - 0.5) > 0.5))
            return 0.0h;
    }

    half4 color = frag(input);
#ifdef TRP_CUSTOM_FLARE
    color *= CustomFlare(input.texcoord);
#endif
    color.rgb *= brightness;
    return color;
}
#endif
