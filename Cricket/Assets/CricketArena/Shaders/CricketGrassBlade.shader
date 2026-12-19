Shader "Cricket/GrassBlade"
{
    Properties
    {
        _BaseColor("Blade Base Color", Color) = (0.125, 0.27, 0.072, 1)
        _TipColor("Blade Tip Color", Color) = (0.23, 0.43, 0.115, 1)
        _StripeWidth("Mowing Stripe Width (m)", Float) = 6.2
        _StripeContrast("Stripe Contrast", Range(0.0, 0.35)) = 0.145
        _WindBend("Wind Bend Amplitude", Range(0.0, 0.35)) = 0.13
        _WindSpeed("Wind Gust Speed", Range(0.2, 6.0)) = 2.4
        _FadeStart("Fade Start Distance", Float) = 20.0
        _FadeEnd("Fade End Distance", Float) = 34.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+1"
        }

        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            float4 _CricketWindDir;
            float _CricketWindStrength;
            float _CricketRainWetness;

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                float _StripeWidth;
                half _StripeContrast;
                float _WindBend;
                float _WindSpeed;
                float _FadeStart;
                float _FadeEnd;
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
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half2 bladeInfo : TEXCOORD2; // x: height01, y: distFade
                half3 vertexSH : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.17, 789.31));
                p += dot(p, p + 31.7);
                return frac(p.x * p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float height01 = saturate(input.uv.y);

                // Smooth distance shrink so tufts blend seamlessly into TurfOutfield at medium distance
                float camDist = distance(posWS.xz, _WorldSpaceCameraPos.xz);
                float distFade = 1.0 - smoothstep(_FadeStart, _FadeEnd, camDist);

                // Keep base anchored at terrain height (y=0.002), shrink blade above base smoothly at far edge
                float3 rootWS = TransformObjectToWorld(float3(input.positionOS.x, 0.0, input.positionOS.z));
                posWS.y = lerp(rootWS.y, posWS.y, max(0.05, distFade));

                // Organic directional wind gust waves across the oval
                float2 wDir = length(_CricketWindDir.xz) > 0.01 ? normalize(_CricketWindDir.xz) : float2(0.85, 0.52);
                float gust = sin(dot(posWS.xz, wDir) * 0.24 - _Time.y * _WindSpeed) * 0.65
                           + sin(dot(posWS.xz, float2(-wDir.y, wDir.x)) * 0.41 + _Time.y * (_WindSpeed * 1.45)) * 0.35;
                float strength = (0.28 + _CricketWindStrength * 0.95) * _WindBend * height01 * height01 * distFade;
                posWS.xz += wDir * (gust * strength + strength * 0.25);
                posWS.y -= abs(gust) * strength * 0.22;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.bladeInfo = half2(height01, distFade);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                output.vertexSH = SampleProbeSHVertex(posWS, output.normalWS, viewDirWS);
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 xz = input.positionWS.xz;
                float h01 = input.bladeInfo.x;

                // Match mowing stripes cleanly with TurfOutfield
                float stripePhase = (xz.x + _StripeWidth * 0.5) / max(0.5, _StripeWidth);
                float stripeWave = smoothstep(-0.18, 0.18, sin(stripePhase * PI));
                float stripeDelta = (stripeWave * 2.0 - 1.0) * _StripeContrast;

                float var = Hash21(floor(xz * 3.0));
                half3 bladeAlbedo = lerp(_BaseColor.rgb, _TipColor.rgb, smoothstep(0.1, 0.95, h01));
                bladeAlbedo *= lerp(0.86h, 1.14h, var);
                bladeAlbedo *= (1.0h + stripeDelta);
                bladeAlbedo *= lerp(0.82h, 1.04h, h01); // Gentle root AO so tufts blend smoothly into TurfOutfield
                bladeAlbedo *= (1.0h - _CricketRainWetness * 0.15h);

                half3 nrmWS = normalize(lerp(input.normalWS * facing, half3(0, 1, 0), 0.72h));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = nrmWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                inputData.bakedGI = SampleSHPixel(input.vertexSH, nrmWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = bladeAlbedo;
                surfaceData.metallic = 0.0h;
                surfaceData.smoothness = lerp(0.04h, 0.25h, _CricketRainWetness);
                surfaceData.occlusion = lerp(0.55h, 1.0h, h01);
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(
                    inputData, surfaceData,
                    false, false, false, false, true, false, false);

                // Subsurface leaf translucency toward sun
                Light mainLight = GetMainLight(inputData.shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                half trans = saturate(dot(-inputData.viewDirectionWS, mainLight.direction)) * h01 * mainLight.shadowAttenuation * 0.35h;
                color.rgb += _TipColor.rgb * mainLight.color * trans;

                color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS));
                return half4(color.rgb, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
