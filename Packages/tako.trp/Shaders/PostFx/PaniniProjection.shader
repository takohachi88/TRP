Shader "Hidden/Trp/PostFx/PaniniProjection"
{
    SubShader
    {
        Pass
        {
            Name "PaniniProjection"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment FragPanini
            #include "Packages/tako.trp/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _PaniniParams; // 水平半画角のtan、距離d、クロップ倍率 / (1 + d)

            half4 FragPanini(Varyings input) : SV_Target
            {
                // 円筒面から元画像への逆投影。XとYに同じ倍率を掛けて縦線を保つ。
                float2 p = (input.texcoord * 2.0 - 1.0) * _PaniniParams.z;
                float x = p.x * _PaniniParams.x;
                float d = _PaniniParams.y;
                float denominator = 1.0 - d * d * x * x;
                float factor = (1.0 + d * sqrt(1.0 + (1.0 - d * d) * x * x)) * rcp(max(denominator, 1e-6));
                float2 source = p * factor;
                // HDRPと同様、投影元の範囲外は透明な黒にする。
                if (denominator <= 0.0 || any(abs(source) > 1.0))
                    return 0.0h;
                return SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, source * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
}
