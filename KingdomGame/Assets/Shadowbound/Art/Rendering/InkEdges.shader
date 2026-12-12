// Ortamın 3D parçalarının kenarlarına ince mürekkep çizgisi çeker ve rengi biraz bastırır;
// böylece taşlar ve duvarlar karakterlerin çizgi roman çizimine yaklaşır.
// Derinliğin ikinci türevine bakar: eğik düz zeminde sıfırdır, köşede ve silüette büyür.
// Sprite'lar derinlik yazmadığı için karakterler bu çizgiyi almaz; onların kendi konturu var.
Shader "Shadowbound/Ink Edges"
{
    Properties
    {
        _InkColor ("Mürekkep rengi", Color) = (0.06, 0.04, 0.06, 1)
        _Strength ("Çizginin gücü", Range(0, 1)) = 0.75
        _Thickness ("Kalınlık (piksel)", Range(0.5, 3)) = 1.1
        _DepthEdge ("Derinlik eşiği", Float) = 0.08
        _NormalEdge ("Kıvrım eşiği", Range(0, 2)) = 0.45
        _Saturation ("Renk doygunluğu", Range(0, 1.5)) = 0.86
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Ink"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            half4 _InkColor;
            half _Strength, _Thickness, _DepthEdge, _NormalEdge, _Saturation;

            // Ortografik kamerada derinlik doğrusaldır: dünya birimine çeviririz.
            float Depth(float2 uv)
            {
                float r = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                r = 1 - r;
            #endif
                return lerp(_ProjectionParams.y, _ProjectionParams.z, r);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float2 px = (_ScreenParams.zw - 1) * _Thickness;

                float d = Depth(uv);
                float l = Depth(uv - float2(px.x, 0)), r = Depth(uv + float2(px.x, 0));
                float b = Depth(uv - float2(0, px.y)), t = Depth(uv + float2(0, px.y));
                float bend = abs(l + r - 2 * d) + abs(b + t - 2 * d);

                float3 n = SampleSceneNormals(uv);
                float crease = (1 - dot(n, SampleSceneNormals(uv + float2(px.x, 0))))
                             + (1 - dot(n, SampleSceneNormals(uv + float2(0, px.y))));

                float edge = max(smoothstep(_DepthEdge * .5, _DepthEdge, bend),
                                 smoothstep(_NormalEdge * .5, _NormalEdge, crease));

                half grey = dot(c.rgb, half3(.3, .59, .11));
                c.rgb = lerp(grey.xxx, c.rgb, _Saturation);
                c.rgb = lerp(c.rgb, _InkColor.rgb, saturate(edge) * _Strength);
                return c;
            }
            ENDHLSL
        }
    }
}
