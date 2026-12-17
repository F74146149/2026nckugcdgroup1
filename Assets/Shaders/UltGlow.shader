// 發光特效用的 Shader（組員 E）：大招、Boss 招式。
// 用「加亮」的方式疊上去，圖片越實心的地方越接近白色，看起來就像光。
// 寫法照 URP 內建的 Sprite-Unlit-Default（不照它寫，不同的圖畫在一起時會拿錯圖）。
Shader "E/UltGlow"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Intensity ("Intensity", Float) = 1.25
        _Core ("White Core", Range(0, 1)) = 0.85
        _Scroll ("Scroll", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex GlowVertex
            #pragma fragment GlowFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing

            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
                half _Core;
                float _Scroll;   // 圖片往前流動多少（光束用）
            CBUFFER_END

            Varyings GlowVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.uv = input.uv + float2(_Scroll, 0);
                o.color = input.color * unity_SpriteColor;
                return o;
            }

            half4 GlowFragment(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                half core = smoothstep(0.55, 1.0, a);
                half3 rgb = lerp(i.color.rgb, half3(1, 1, 1), core * _Core);
                return half4(rgb * a * i.color.a * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
