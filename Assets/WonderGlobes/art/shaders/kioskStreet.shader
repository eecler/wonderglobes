Shader "Wonder Globes/Kiosk Street"
{
    Properties
    {
        _Night ("Night", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Night;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 day : COLOR;
                half3 night : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 tint : TEXCOORD0;
                float3 surface : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.tint = lerp(input.day, input.night, _Night);
                output.surface = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 tile = floor(input.surface * 310.0);
                half tooth = frac(sin(dot(tile, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                half3 tint = input.tint * (0.982 + 0.032 * tooth);
                #ifndef UNITY_COLORSPACE_GAMMA
                    tint = SRGBToLinear(tint);
                #endif
                return half4(tint, 1);
            }
            ENDHLSL
        }
    }
}
