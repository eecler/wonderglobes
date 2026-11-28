Shader "Wonder Globes/Grains"
{
    Properties { _GrainKind("Material", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half _GrainKind;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 axes = abs(input.uv);
                half hexagon = max(axes.x, dot(axes, half2(.5, .866)));
                half diamond = axes.x + axes.y;
                half core = 1 - smoothstep(.29, .65, hexagon);
                half thirdAxis = abs(dot(input.uv, half2(.5, -.866)));
                half branch = min(axes.x, min(thirdAxis, abs(dot(input.uv, half2(.5, .866)))));
                half frost = (1 - smoothstep(.06, .19, branch)) * (1 - smoothstep(.37, .91, hexagon));
                half shape = max(core * .75, frost);
                half gleam = core * .13;
                if (_GrainKind == 1)
                {
                    half facet = 1 - smoothstep(.32, .86, diamond);
                    half glint = (1 - smoothstep(.025, .17, min(axes.x, axes.y))) *
                        (1 - smoothstep(.28, .97, max(axes.x, axes.y)));
                    shape = max(facet, glint * .55);
                    gleam = facet * .35;
                }
                else if (_GrainKind == 2)
                    shape = 1 - smoothstep(.34, .77, hexagon);
                else if (_GrainKind == 3)
                {
                    shape = 1 - smoothstep(.23, .81, length(input.uv * half2(1.4, .8)));
                    gleam = shape * .23;
                }
                return half4(lerp(input.color.rgb, half3(1, .99, .93), gleam), input.color.a * shape);
            }
            ENDHLSL
        }
    }
}
