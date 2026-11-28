Shader "Wonder Globes/Glass"
{
    Properties
    {
        _BaseColor("Glass tint", Color) = (0.71, 0.85, 0.88, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = saturate(dot(n, v));
                half rim = pow(1 - facing, 4.4);
                half3 reflected = reflect(-v, n);
                half3 window = normalize(half3(-.69, .47, -.55));
                half paneU = dot(reflected, normalize(cross(half3(0, 1, 0), window)));
                half paneV = dot(reflected, normalize(cross(window, cross(half3(0, 1, 0), window))));
                half pane = smoothstep(.72, .96, dot(reflected, window));
                half paneLength = 1 - smoothstep(.29, .55, abs(paneV));
                half windowGlint = pane * paneLength * ((1 - smoothstep(.012, .085, abs(paneU))) * .68 +
                    (1 - smoothstep(.009, .047, abs(paneU - .13))) * .32);
                half lampGlint = pow(saturate(dot(reflected, normalize(half3(.66, .72, -.19)))), 122);
                half rimHighlight = rim * smoothstep(-.30, .81, n.y + n.x * .38);
                half3 tint = _BaseColor.rgb * .8 + rimHighlight * half3(.16, .22, .22) +
                    windowGlint * half3(.41, .44, .40) + lampGlint * half3(.48, .32, .16);
                half opacity = .021 + rim * .16 + rimHighlight * .13 + windowGlint * .23 + lampGlint * .21;
                return half4(tint, saturate(opacity));
            }
            ENDHLSL
        }
    }
}
