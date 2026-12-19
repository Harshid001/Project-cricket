Shader "Cricket/TurfOutfield"
{
    Properties
    {
        [MainTexture] _BaseMap("Turf Albedo", 2D) = "white" {}
        [Normal] _BumpMap("Turf Normal", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0.0, 2.0)) = 0.85
        _StripeWidth("Mowing Stripe Width (m)", Float) = 6.2
        _StripeContrast("Mowing Stripe Contrast", Range(0.0, 0.35)) = 0.145
        _CrossStripeStrength("Cross Mowing Strength", Range(0.0, 0.15)) = 0.032
        _LushColor("Lush Turf Tint", Color) = (0.86, 0.96, 0.80, 1)
        _DryPatchColor("Natural Warm Patch Tint", Color) = (0.98, 0.91, 0.64, 1)
        _BacklitColor("Sun Translucency Color", Color) = (0.42, 0.64, 0.18, 1)
        _BacklitStrength("Sun Translucency Strength", Range(0.0, 0.6)) = 0.18
        _DetailScale("Primary Tile Scale", Float) = 0.19
        _DetailScale2("Macro Tile Scale", Float) = 0.043
        _WearStrength("Crease & Circle Wear", Range(0.0, 0.5)) = 0.18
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

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            float _CricketRainWetness;
            float _CricketNightFactor;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _BumpScale;
                float _StripeWidth;
                half _StripeContrast;
                half _CrossStripeStrength;
                half4 _LushColor;
                half4 _DryPatchColor;
                half4 _BacklitColor;
                half _BacklitStrength;
                float _DetailScale;
                float _DetailScale2;
                half _WearStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                half3 vertexSH : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm2(float2 p)
            {
                float v = 0.0;
                v += ValueNoise(p) * 0.55;
                v += ValueNoise(p * 2.13 + 7.4) * 0.30;
                v += ValueNoise(p * 4.41 + 19.2) * 0.15;
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vni = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.normalWS = vni.normalWS;
                real sign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = half4(vni.tangentWS.xyz, sign);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(vpi.positionWS);
                output.vertexSH = SampleProbeSHVertex(vpi.positionWS, vni.normalWS, viewDirWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 xz = input.positionWS.xz;
                float2 uv1 = xz * _DetailScale;
                float2 uv2 = xz * _DetailScale2 + float2(0.37, 0.71);

                half3 c1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv1).rgb;
                half3 c2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv2).rgb;
                half3 baseTex = lerp(c1, c2, 0.36);

                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1), _BumpScale);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2 * 1.4), _BumpScale * 0.45h);
                half3 normalTS = normalize(half3(n1.xy + n2.xy, n1.z * n2.z));

                // Dual mowing patterns (sharp directional lawn stripes + soft concentric ring / cross cut)
                float stripePhase = (xz.x + _StripeWidth * 0.5) / max(0.5, _StripeWidth);
                float stripeWave = smoothstep(-0.18, 0.18, sin(stripePhase * PI));
                float crossWave = smoothstep(-0.25, 0.25, sin((xz.y / max(0.5, _StripeWidth * 1.35)) * PI));
                float stripeDelta = (stripeWave * 2.0 - 1.0) * _StripeContrast + (crossWave * 2.0 - 1.0) * _CrossStripeStrength;

                // Crisp subtle infield ring mowing bias inside 30-yard oval (27.43m circle)
                float distToOrigin = length(xz);
                float infieldMask = 1.0 - smoothstep(26.8, 28.0, distToOrigin);
                float ringFactor = smoothstep(-0.22, 0.22, sin(distToOrigin * 0.85));
                stripeDelta += (infieldMask * (ringFactor - 0.5)) * 0.045;

                // Macro organic turf hue variation
                float macroPatch = Fbm2(xz * 0.032 + float2(3.1, 8.7));
                float finePatch = Fbm2(xz * 0.16);
                half3 turfTint = lerp(_DryPatchColor.rgb, _LushColor.rgb, smoothstep(0.28, 0.72, macroPatch));
                turfTint *= lerp(0.91h, 1.08h, finePatch);

                // Subtle bowler run-up & pitch apron wear (outside actual pitch boundary)
                float runupWearX = exp(-pow(abs(xz.x) / 0.85, 2.0));
                float runupWearZ1 = exp(-pow((abs(xz.y) - 14.5) / 4.2, 2.0));
                float apronWear = exp(-pow(max(0.0, abs(xz.x) - 1.85) / 0.85, 2.0)) * step(abs(xz.y), 12.2);
                half wear = saturate((runupWearX * runupWearZ1 * 0.65 + apronWear * 0.35) * _WearStrength);

                half3 albedo = baseTex * turfTint;
                albedo *= (1.0h + stripeDelta);
                albedo = lerp(albedo, half3(0.32, 0.30, 0.18), wear * 0.42h);
                albedo *= (1.0h - _CricketRainWetness * 0.16h);

                float3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                half3x3 tbn = half3x3(input.tangentWS.xyz, bitangent, input.normalWS);
                half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tbn));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                inputData.bakedGI = SampleSHPixel(input.vertexSH, normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.0, 0.0, 0.0);
                surfaceData.smoothness = lerp(0.03h, 0.34h, saturate(_CricketRainWetness * (0.4 + finePatch * 0.6)));
                surfaceData.normalTS = normalTS;
                surfaceData.occlusion = lerp(0.84h, 1.0h, saturate(finePatch));
                surfaceData.alpha = 1.0h;

                // Strictly suppress specular glare & sky reflection when dry; permit damp sheen only in rain
                bool allowWetSpec = _CricketRainWetness > 0.18;
                half4 color = UniversalFragmentPBR(
                    inputData, surfaceData,
                    false, allowWetSpec, false, false, true, false, allowWetSpec);

                // Subtle backlit grass-tip warmth from main sun without creating grazing white sheet
                Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, half4(1, 1, 1, 1));
                half sunFacing = saturate(dot(-inputData.viewDirectionWS, mainLight.direction) * 0.5h + 0.35h);
                half fresnelUp = pow(1.0h - saturate(dot(normalWS, inputData.viewDirectionWS)), 2.0h);
                half backlit = fresnelUp * sunFacing * mainLight.shadowAttenuation * _BacklitStrength * (1.0h - _CricketRainWetness * 0.6h);
                color.rgb += _BacklitColor.rgb * mainLight.color * backlit;

                color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS));
                return half4(color.rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                output.positionCS = ApplyShadowClamping(posCS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DepthNormFrag(Varyings i) : SV_Target
            {
                return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
