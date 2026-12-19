Shader "Cricket/PitchSurface"
{
    Properties
    {
        [MainTexture] _BaseMap("Pitch Albedo", 2D) = "white" {}
        [Normal] _BumpMap("Pitch Normal", 2D) = "bump" {}
        _MaskMap("Pitch Mask (R=Crack,G=Foot,B=Sheen)", 2D) = "black" {}
        _BaseColor("Tint", Color) = (0.96, 0.94, 0.90, 1)
        _BumpScale("Normal Strength", Range(0.0, 2.5)) = 1.35
        _CrackDarkening("Hairline Crack Darkening", Range(0.0, 0.5)) = 0.22
        _FootmarkDarkening("Crease Footmark Depth", Range(0.0, 0.5)) = 0.26
        _BaseSmoothness("Rolled Clay Smoothness", Range(0.0, 0.45)) = 0.14
        _EdgeGrassBlend("Edge Turf Apron Blend", Range(0.0, 1.0)) = 0.72
        _EdgeTurfColor("Edge Turf Color", Color) = (0.14, 0.28, 0.08, 1)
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
            TEXTURE2D(_MaskMap);
            SAMPLER(sampler_MaskMap);

            float _CricketRainWetness;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _CrackDarkening;
                half _FootmarkDarkening;
                half _BaseSmoothness;
                half _EdgeGrassBlend;
                half4 _EdgeTurfColor;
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
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half3 vertexSH : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(317.13, 193.77));
                p += dot(p, p + 43.1);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vni = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = vni.normalWS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                real sign = input.tangentOS.w * GetOddNegativeScale();
                o.tangentWS = half4(vni.tangentWS.xyz, sign);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(vpi.positionWS);
                o.vertexSH = SampleProbeSHVertex(vpi.positionWS, vni.normalWS, viewDirWS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv).rgb; // R=crack, G=footmark, B=sheen

                // Preserve crisp white chalk creases from Pitch_Albedo while adding clay micro-detail on soil
                half luma = dot(albedoSample, half3(0.299h, 0.587h, 0.114h));
                half isChalk = smoothstep(0.68h, 0.84h, luma);

                float2 xz = input.positionWS.xz;
                float microClay = Noise2(xz * 22.0) * 0.65 + Noise2(xz * 54.0) * 0.35;
                half3 albedo = albedoSample * _BaseColor.rgb;
                albedo *= lerp(1.0h - (mask.r * _CrackDarkening + mask.g * _FootmarkDarkening), 1.0h, isChalk);
                albedo *= lerp(0.92h, 1.06h, lerp(microClay, 0.5, isChalk));

                // Organic grass edge transition outside return-crease outer border without blurring chalk lines
                float edgeNoise = (Noise2(xz * 6.5) - 0.5) * 0.028;
                float edgeX = smoothstep(0.455, 0.498, abs(input.uv.x - 0.5) + edgeNoise);
                float edgeZ = smoothstep(0.478, 0.498, abs(input.uv.y - 0.5) + edgeNoise * 0.4);
                float apron = saturate(max(edgeX, edgeZ) * _EdgeGrassBlend * (1.0 - isChalk));
                albedo = lerp(albedo, _EdgeTurfColor.rgb * lerp(0.85h, 1.15h, microClay), apron);

                // Darken compacted clay when wet
                albedo *= (1.0h - _CricketRainWetness * (1.0h - apron) * 0.24h);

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
                half drySmooth = lerp(0.05h, _BaseSmoothness, mask.b) * (1.0h - mask.g * 0.7h) * (1.0h - apron);
                surfaceData.smoothness = saturate(drySmooth + _CricketRainWetness * lerp(0.32h, 0.14h, microClay));
                surfaceData.normalTS = normalTS;
                surfaceData.occlusion = lerp(0.76h, 1.0h, 1.0h - saturate(mask.r * 0.45h + mask.g * 0.55h));
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(
                    inputData, surfaceData,
                    false, true, false, false, true, false, _CricketRainWetness > 0.15);

                color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS));
                return half4(color.rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings DNVert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 DNFrag(Varyings i) : SV_Target { return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0.0h); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
