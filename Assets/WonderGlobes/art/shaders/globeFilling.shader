Shader "Wonder Globes/Globe Filling"
{
    Properties
    {
        _BaseColor("Filling tint", Color) = (.75, .83, .88, 1)
        _GrainKind("Material", Float) = 0
        _FillAmount("Coverage", Range(0, 1)) = 1
        _CenterShadow("Center figurine", Vector) = (0, 0, 0, 0)
        _AccentShadow("Accent figurine", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+12" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _GrainKind;
            half _FillAmount;
            float4 _CenterShadow;
            float4 _AccentShadow;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 bed : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            float Hash(float2 coordinate)
            {
                float3 hash = frac(coordinate.xyx * .1031);
                hash += dot(hash, hash.yzx + 33.33);
                return frac((hash.x + hash.y) * hash.z);
            }

            float Noise(float2 coordinate)
            {
                float2 cell = floor(coordinate);
                float2 blend = frac(coordinate);
                blend *= blend * (3 - 2 * blend);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), blend.x), blend.y);
            }

            float Contact(float2 bed, float4 figurine)
            {
                float2 delta = (bed - figurine.xy) / max(figurine.z, .001);
                return exp2(-2.45 * dot(delta, delta)) * figurine.w;
            }

            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.bed = positionOS.xz;
                positionOS.y *= .27;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 bed = input.bed;
                float wrinkle = Noise(bed * 31 + 2);
                float fine = Noise(bed * 138 + 8);
                float grit = Hash(floor(bed * 540));
                float edge = lerp(.113, .138, sqrt(_FillAmount)) - length(bed);
                edge += (wrinkle - .5) * .012 + (fine - .5) * .004;
                float opacity = smoothstep(-.0005, .006, edge);
                clip(opacity - .02);

                float contact = max(Contact(bed, _CenterShadow), Contact(bed, _AccentShadow));
                float drift = saturate(.24 + wrinkle * .49 + fine * .27 - contact * .5);
                half3 tint = _BaseColor.rgb * lerp(half3(.58, .72, .82), half3(1.03, 1.01, .97), drift);
                tint *= lerp(.89, 1.06, grit);

                if (_GrainKind == 1)
                {
                    float shine = smoothstep(.92, .99, grit) * (.37 + .63 * sin(wrinkle * 13 + _Time.y * .9) * sin(wrinkle * 13 + _Time.y * .9));
                    tint += half3(.34, .20, .065) * shine;
                }
                else if (_GrainKind == 2)
                {
                    float ripples = sin(bed.x * 51 + bed.y * 77 + wrinkle * 2.8);
                    tint = _BaseColor.rgb * (.75 + drift * .25 + (ripples + grit - .5) * .10);
                }
                else if (_GrainKind == 3)
                {
                    float2 waves = bed * 67;
                    float ripples = sin(waves.x + wrinkle * 4 + _Time.y * .48) *
                        sin(waves.y - waves.x * .36 - _Time.y * .42);
                    tint += half3(.11, .24, .20) * smoothstep(.58, 1, ripples) * (.82 - contact * .48);
                }

                half3 normal = normalize(input.normalWS);
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half sheen = pow(1 - saturate(dot(normal, view)), 3);
                tint += half3(.064, .089, .095) * sheen * (.4 + fine * .6) * (1 - contact);
                return half4(tint, opacity);
            }
            ENDHLSL
        }
    }
}
