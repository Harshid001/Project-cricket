Shader "Cricket/CharacterCloth"
{
    Properties
    {
        [MainTexture] _BaseMap("Cloth Pattern / Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Cloth Color", Color) = (0.10, 0.42, 0.45, 1)
        [Normal] _BumpMap("Fabric Weave Normal", 2D) = "bump" {}
        _BumpScale("Weave Normal Scale", Range(0.0, 2.0)) = 0.65
        _WeaveTiling("Weave Micro-Tiling", Float) = 24.0
        _Smoothness("Cloth Smoothness", Range(0.02, 0.35)) = 0.12
        _SheenTint("Velvet Grazing Sheen", Color) = (0.35, 0.38, 0.40, 1)
        _SheenStrength("Sheen Strength", Range(0.0, 0.35)) = 0.14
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

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                float _WeaveTiling;
                half _Smoothness;
                half4 _SheenTint;
                half _SheenStrength;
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

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs vpi = GetVertexPositionInputs(i.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(i.normalOS);
                float tLenSq = dot(i.tangentOS.xyz, i.tangentOS.xyz);
                float3 tanWS = tLenSq > 1e-6 ? TransformObjectToWorldDir(i.tangentOS.xyz) : cross(nrmWS, abs(nrmWS.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0));
                real sign = (tLenSq > 1e-6 ? i.tangentOS.w : 1.0) * GetOddNegativeScale();

                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = nrmWS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.tangentWS = half4(SafeNormalize(tanWS), sign);
                o.vertexSH = SampleProbeSHVertex(vpi.positionWS, nrmWS, GetWorldSpaceNormalizeViewDir(vpi.positionWS));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 pattern = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 albedo = pattern * _BaseColor.rgb;
                // Preserve crisp shadow fold contrast; avoid blowing out cream/white uniforms in floodlights
                albedo = min(albedo, half3(0.86h, 0.86h, 0.86h));
                albedo *= (1.0h - _CricketRainWetness * 0.18h);

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv * _WeaveTiling), _BumpScale);
                half3 safeBaseNrm = SafeNormalize(input.normalWS);
                half3 safeTan = length(input.tangentWS.xyz) > 0.001h ? normalize(input.tangentWS.xyz) : half3(1.0h, 0.0h, 0.0h);
                float3 bitangent = input.tangentWS.w * cross(safeBaseNrm, safeTan);
                half3x3 tbn = half3x3(safeTan, bitangent, safeBaseNrm);
                half3 normalWS = length(bitangent) > 0.001h ? SafeNormalize(TransformTangentToWorld(normalTS, tbn)) : safeBaseNrm;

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
                surfaceData.smoothness = lerp(_Smoothness, 0.28h, _CricketRainWetness);
                surfaceData.normalTS = normalTS;
                surfaceData.occlusion = 0.90h;
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(
                    inputData, surfaceData,
                    false, true, false, false, true, false, _CricketRainWetness > 0.2);

                // Micro-fiber cloth sheen rim (clamped base prevents negative pow -> NaN)
                half fres = pow(max(0.0001h, 1.0h - saturate(dot(normalWS, inputData.viewDirectionWS))), 3.2h);
                color.rgb += (albedo * 0.65h + _SheenTint.rgb * 0.35h) * fres * _SheenStrength * (0.4h + inputData.bakedGI);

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
            #pragma vertex SV
            #pragma fragment SF
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V SV(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); float3 ws = TransformObjectToWorld(i.pos.xyz); float3 wn = TransformObjectToWorldNormal(i.nrm); o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, wn, _LightDirection))); return o; }
            half4 SF(V i) : SV_TARGET { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DV
            #pragma fragment DF
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 nrm : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V DV(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.pos = TransformObjectToHClip(i.pos.xyz); o.nrm = TransformObjectToWorldNormal(i.nrm); return o; }
            half4 DF(V i) : SV_Target { return half4(PackNormalWSToTexture(normalize(i.nrm)), 0.0h); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
