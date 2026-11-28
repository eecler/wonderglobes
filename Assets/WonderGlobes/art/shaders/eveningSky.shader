Shader "Wonder Globes/Evening Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };
            Varyings Vert(float4 position : POSITION)
            {
                Varyings result;
                result.position = TransformObjectToHClip(position.xyz);
                result.direction = position.xyz;
                return result;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float y = direction.y;
                half3 color = lerp(half3(.56,.28,.23), half3(.28,.20,.33), smoothstep(-.11,.11,y));
                color = lerp(color, half3(.036,.075,.18), smoothstep(-.01,.25,y));
                float glow = pow(saturate(dot(direction, normalize(float3(-.48,.00,.87)))),14);
                color += half3(.25,.12,.065) * glow * exp(-18 * abs(y + .025));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
