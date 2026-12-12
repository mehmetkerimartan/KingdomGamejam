// Karakter çizimini olduğu gibi çizer, saydam kenarının dışına düz renkli bir kontur ekler.
// Kontur rengi sprite rengiyle çarpılır: vuruşta kırmızılaşır, erirken kararır.
// URP'nin sprite shader'ıyla aynı girişleri kullanır: Unity sprite'ları toplu çizerken doku,
// renk ve aynalama her karakter için ayrı gelir; yoksa bir karakter ötekinin çizimiyle görünür.
Shader "Shadowbound/Character Outline"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _OutlineColor ("Kontur rengi", Color) = (1, 1, 1, 1)
        _OutlineWidth ("Kontur kalınlığı (ekran pikseli)", Float) = 1.6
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

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS_SHARED
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                o.color = v.color * _Color * unity_SpriteColor;
                return o;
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
                return lerp(outline, c, saturate(c.a * 1.5));
            }
            ENDHLSL
        }
    }
}
