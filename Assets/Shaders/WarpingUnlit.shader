Shader "Universal Render Pipeline/2D/WarpingUnlit"
{
    Properties
    {
        [ToggleUI] _Triplanar("Triplanar", Float) = 0
        _WarpAmount("Warp Amount (World Units)", Float) = 0.025
        _WarpFrequency("Warp Frequency", Float) = 3
        _WarpSpeed("Warp Speed", Float) = 2

        _MainTex("Diffuse", 2D) = "white" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        // Legacy properties. They're here so that materials using this shader can gracefully fallback to the legacy sprite shader.
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Triplanar;
            float _WarpAmount;
            float _WarpFrequency;
            float _WarpSpeed;
        CBUFFER_END

        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        int _UIVertexColorAlwaysGammaSpace;

        half4 ApplyVertexTint(half4 color)
        {
#if !defined(UNITY_COLORSPACE_GAMMA)
            if (_UIVertexColorAlwaysGammaSpace)
                color.rgb = SRGBToLinear(color.rgb);
#endif

            return color * _Color * unity_SpriteColor;
        }

        float2 WarpWave(float2 phase)
        {
            return float2(sin(phase.y), cos(phase.x));
        }

        float3 WarpPosition(float3 positionOS)
        {
            float3 positionWS = TransformObjectToWorld(positionOS);
            float3 phase = positionWS * _WarpFrequency + _Time.y * _WarpSpeed;
            float2 wave = WarpWave(phase.xy);

            positionWS.xy += wave * _WarpAmount * float2(1.0, 0.35);
            return TransformWorldToObject(positionWS);
        }
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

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

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                input.positionOS = WarpPosition(input.positionOS);
                if (_Triplanar > 0.5)
                    input.uv = TransformObjectToWorld(input.positionOS).xy;

                Varyings o = CommonUnlitVertex(input);
                o.color = ApplyVertexTint(input.color);
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                return CommonUnlitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
