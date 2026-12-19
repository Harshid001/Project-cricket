Shader "Cricket/LedBoard"
{
    Properties
    {
        [MainTexture] _BaseMap("LED Graphic", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _EmissionColor("Emissive Color", Color) = (1, 1, 1, 1)
        _DayEmission("Day Emission Scale", Range(0.5, 4.0)) = 1.35
        _NightEmission("Night Emission Scale", Range(0.5, 6.0)) = 2.6
        _ScrollSpeed("Horizontal Scroll Speed", Float) = 0.0
        _PanelIndex("Atlas Panel Offset V (0..3)", Float) = 0.0
        _PanelCount("Atlas Panel Rows", Float) = 1.0
        _PixelDensityU("LED Columns", Float) = 256.0
        _PixelDensityV("LED Rows", Float) = 64.0
        _PixelMaskStrength("LED Diode Mask", Range(0.0, 0.55)) = 0.28
        _FlashColor("Event Flash Color", Color) = (1, 0.85, 0.2, 1)
        _FlashWeight("Event Flash Weight", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            float _CricketNightFactor;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                half _DayEmission;
                half _NightEmission;
                float _ScrollSpeed;
                float _PanelIndex;
                float _PanelCount;
                float _PixelDensityU;
                float _PixelDensityV;
                half _PixelMaskStrength;
                half4 _FlashColor;
                half _FlashWeight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs vpi = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 sampleUv = input.uv;
                sampleUv.x = frac(sampleUv.x + _Time.y * _ScrollSpeed);
                if (_PanelCount > 1.01)
                {
                    float rowH = 1.0 / _PanelCount;
                    sampleUv.y = (_PanelIndex + saturate(sampleUv.y)) * rowH;
                }

                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sampleUv).rgb * _BaseColor.rgb;
                half pulse = 0.5h + 0.5h * sin(_Time.y * 8.5h - input.uv.x * 12.0h);
                tex = lerp(tex, _FlashColor.rgb * (0.75h + 0.45h * pulse), _FlashWeight);

                // Subtle physical LED diode grid that auto-attenuates with distance to eliminate moire
                float camDist = distance(input.positionWS, _WorldSpaceCameraPos);
                float maskFade = 1.0 - smoothstep(14.0, 52.0, camDist);
                float2 diode = abs(frac(input.uv * float2(_PixelDensityU, _PixelDensityV)) - 0.5) * 2.0;
                float diodeMask = 1.0 - smoothstep(0.68, 0.96, max(diode.x, diode.y)) * _PixelMaskStrength * maskFade;

                // Subtle viewing-angle glass cabinet reflection tint
                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndv = saturate(dot(normalize(input.normalWS), viewDir));
                half emissiveBoost = lerp(_DayEmission, _NightEmission, saturate(_CricketNightFactor));

                half3 col = tex * _EmissionColor.rgb * diodeMask * emissiveBoost * lerp(0.75h, 1.0h, ndv);
                col = ClampExposed(GetPreExposureMultiplier() * BlendDistanceFog(col, input.positionCS));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
