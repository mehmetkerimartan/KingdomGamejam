// Ortamın 3D parçalarının kenarlarına ince mürekkep çizgisi çeker ve rengi biraz bastırır;
// böylece taşlar ve duvarlar karakterlerin çizgi roman çizimine yaklaşır.
// Derinliğin ikinci türevine bakar: eğik düz zeminde sıfırdır, köşede ve silüette büyür.
// Çizgi düz siyah değil, altındaki rengin koyusu olabilir (_Tint): göz yormaz, kirli durmaz.
// Karakterlerden önce çizilir; karakterler bu çizgileri almaz, onların kendi konturu var.
Shader "Shadowbound/Ink Edges"
{
    Properties
    {
        _InkColor ("Mürekkep rengi", Color) = (0.06, 0.04, 0.06, 1)
        _Strength ("Çizginin gücü", Range(0, 1)) = 0.75
        _Thickness ("Kalınlık (piksel)", Range(0.5, 3)) = 1.1
        _DepthEdge ("Derinlik eşiği", Float) = 0.08
        _NormalEdge ("Kıvrım eşiği (4 = kapalı)", Range(0, 4)) = 0.45
        _Saturation ("Renk doygunluğu", Range(0, 1.5)) = 0.86
        _Tint ("Çizgi altındaki rengin koyusu olsun", Range(0, 1)) = 0
        _TintDarkness ("Renkli çizginin koyuluğu", Range(0, 1)) = 0.35
        _Bands ("Işık bantları (0 = kapalı)", Range(0, 8)) = 0
        _BandMix ("Bantların gücü", Range(0, 1)) = 0.8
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
            half _Tint, _TintDarkness, _Bands, _BandMix;

            half Luma(float2 uv) { return dot(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb, half3(.3, .59, .11)); }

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

                // Çizgi film ışığı: ışığın yumuşak geçişi birkaç düz banda bölünür. Dokunun ayrıntısı
                // bozulmasın diye bant, çevredeki bulanık parlaklığa göre seçilir; doku oranı korunur.
                if (_Bands > .5)
                {
                    float2 o = (_ScreenParams.zw - 1) * 7;
                    half blur = (Luma(uv) * 2 + Luma(uv + float2(o.x, 0)) + Luma(uv - float2(o.x, 0))
                               + Luma(uv + float2(0, o.y)) + Luma(uv - float2(0, o.y))) / 6;
                    blur = max(blur, 1e-3);
                    half step = blur * _Bands;
                    half band = (floor(step) + smoothstep(.42, .58, frac(step)) + .35) / _Bands;
                    c.rgb *= lerp(1, band / blur, _BandMix);
                    grey = dot(c.rgb, half3(.3, .59, .11));
                }
                c.rgb = lerp(grey.xxx, c.rgb, _Saturation);

                half3 ink = lerp(_InkColor.rgb, c.rgb * _TintDarkness, _Tint);
                c.rgb = lerp(c.rgb, ink, saturate(edge) * _Strength);
                return c;
            }
            ENDHLSL
        }
    }
}
