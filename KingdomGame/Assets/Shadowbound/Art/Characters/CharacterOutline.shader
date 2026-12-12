// Karakter çizimini olduğu gibi çizer, saydam kenarının dışına düz renkli bir kontur ekler.
// Kontur rengi sprite rengiyle çarpılır: vuruşta kırmızılaşır, erirken kararır.
// Çizimin normal haritası (sprite'ın _NormalMap ikincil dokusu) sahnedeki ışıkları alır:
// meşale hangi yandaysa karakterin o yanı onun rengiyle parlar, uzaklaşınca söner.
// URP'nin sprite shader'ıyla aynı girişleri kullanır: Unity sprite'ları toplu çizerken doku,
// renk ve aynalama her karakter için ayrı gelir; yoksa bir karakter ötekinin çizimiyle görünür.
Shader "Shadowbound/Character Outline"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _OutlineColor ("Kontur rengi", Color) = (1, 1, 1, 1)
        _OutlineWidth ("Kontur kalınlığı (ekran pikseli)", Float) = 1.6
        [NoScaleOffset] _NormalMap ("Normal haritası", 2D) = "bump" {}
        _Base ("Ortam ışığının payı", Range(0, 3)) = 1.15
        _SunGain ("Güneşin payı", Range(0, 1)) = .32
        _LampGain ("Meşalelerin payı", Range(0, 6)) = 3.4
        _FootShade ("Ayak kararması", Range(0, 1)) = 0
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS_SHARED
                half4 color : COLOR;
                float3 positionWS : TEXCOORD1;
            };

            // LIGHT_LOOP_BEGIN bu adla bu iki alanı arar.
            struct LoopInput
            {
                float2 normalizedScreenSpaceUV;
                float3 positionWS;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _OutlineColor;
                float _OutlineWidth;
                half _Base;
                half _SunGain;
                half _LampGain;
                half _FootShade;
            CBUFFER_END
            // Odanın ortam rengi; RoomView her karede yazar. Karakterler odanın havasını alır.
            half4 _RoomAmbient;

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.uv = v.uv;
                o.color = v.color * _Color * unity_SpriteColor;
                return o;
            }

            half3 Lighting(Varyings i)
            {
                // Çizim düzlemini ekrandaki türevlerden bulur: Unity sprite'ları toplu çizerken nesne
                // matrisini sıfırlar ve aynalamayı köşelere işler; böylesi ikisinde de doğru kalır.
                float3 dp1 = ddx(i.positionWS), dp2 = ddy(i.positionWS);
                float2 du1 = ddx(i.uv), du2 = ddy(i.uv);
                float3 face = normalize(cross(dp1, dp2));
                if (dot(face, UNITY_MATRIX_V[2].xyz) < 0) face = -face;
                float3 p2 = cross(dp2, face), p1 = cross(face, dp1);
                float3 tangent = p2 * du1.x + p1 * du2.x, bitangent = p2 * du1.y + p1 * du2.y;
                float scale = rsqrt(max(max(dot(tangent, tangent), dot(bitangent, bitangent)), 1e-12));
                half3 t = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).xyz * 2 - 1;
                half3 n = normalize(t.x * tangent * scale + t.y * bitangent * scale + t.z * face);
                Light sun = GetMainLight();
                // Yumuşak sarma: ışığın arkasında kalan yan da tamamen kararmasın.
                half3 ambient = dot(_RoomAmbient.rgb, 1) > .01 ? _RoomAmbient.rgb : half3(.5, .5, .5);
                half3 lit = ambient * _Base + sun.color * _SunGain * saturate(dot(n, sun.direction) * .5 + .5);
                LoopInput inputData;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.positionWS = i.positionWS;
            #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    // Işığa bakan yan parlar, öbür yan karanlıkta kalır: meşalenin yönü belli olsun.
                    half wrap = saturate(dot(n, l.direction));
                    lit += l.color * l.distanceAttenuation * wrap * _LampGain;
                LIGHT_LOOP_END
            #endif
                // Ayaklar zemine yakın: gövdenin alt kısmı biraz kararır, karakter yere basar.
                // Çizimin pivotu ayak tabanında (dokunun alttan sekizde biri).
                lit *= lerp(1, lerp(.4, 1, smoothstep(.125, .3, i.uv.y)), _FootShade);
                return min(lit, 2.6);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                // Kalınlık ekran pikseliyle ölçülür: uzaktan da yakından da aynı ince çizgi kalır.
                float2 step = fwidth(i.uv) * _OutlineWidth;
                half around = 0;
                [unroll] for (int k = 0; k < 16; k++)
                {
                    float a = k * 0.3926991;
                    around = max(around, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(cos(a), sin(a)) * step).a);
                }
                half4 outline = half4(_OutlineColor.rgb * i.color.rgb, _OutlineColor.a * i.color.a * smoothstep(0.15, 0.55, around));
                half4 o = lerp(outline, c, saturate(c.a * 1.5));
                o.rgb *= Lighting(i);
                return o;
            }
            ENDHLSL
        }
    }
}
