Shader "Wonder Globes/Scale Checker"
{
    Properties { _Tint("Tint", Color) = (0.5,0.5,0.5,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Interpolators { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Interpolators Vert(Attributes input)
            {
                Interpolators output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 Frag(Interpolators input) : SV_Target
            {
                float3 axis = abs(input.normalWS);
                float3 coord = input.positionWS * 4;
                float2 uv = axis.y > .5 ? coord.xz : axis.x > .5 ? coord.zy : coord.xy;
                float square = frac((floor(uv.x) + floor(uv.y)) * .5) * 2;
                float2 border = abs(frac(uv) - .5);
                float gridLine = smoothstep(.46, .494, max(border.x, border.y));
                return half4(_Tint.rgb * lerp(.74, .94, square) * (1 - .38 * gridLine), 1);
            }
            ENDHLSL
        }
    }
}
