Shader "Cricket/ArmSleeve"
{
    Properties
    {
        _SleeveColor("Sleeve Color (MPB-Immune)", Color) = (0.07, 0.17, 0.19, 1)
        _BumpMap("Micro Knit Normal", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0, 1.5)) = 0.45
        _WeaveTiling("Weave Tiling", Float) = 24.0
        _Smoothness("Fabric Smoothness", Range(0.02, 0.35)) = 0.08
        _SkinInset("Compression Fit Inset", Range(0, 0.012)) = 0.0045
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BumpMap_ST;
                half4 _SleeveColor;
                half _BumpScale;
                float _WeaveTiling;
                half _Smoothness;
                float _SkinInset;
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
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                half3 vertexSH : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float nLenSq = dot(i.normalOS, i.normalOS);
                float3 safeN = nLenSq > 1e-6 ? i.normalOS * rsqrt(nLenSq) : float3(0, 1, 0);
                float3 fittedPos = i.positionOS.xyz - safeN * _SkinInset;

                VertexPositionInputs vpi = GetVertexPositionInputs(fittedPos);
                VertexNormalInputs vni = GetVertexNormalInputs(i.normalOS, i.tangentOS);

                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = vni.normalWS;
                o.tangentWS = vni.tangentWS;
                o.bitangentWS = vni.bitangentWS;
                o.uv = i.uv * _WeaveTiling;
                o.vertexSH = SampleProbeSHVertex(vpi.positionWS, o.normalWS, GetWorldSpaceNormalizeViewDir(vpi.positionWS));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 weaveTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float tLenSq = dot(input.tangentWS, input.tangentWS);
                half3 nrmWS;
                if (tLenSq > 1e-5)
                {
                    half3x3 tbn = half3x3(normalize(input.tangentWS), normalize(input.bitangentWS), normalize(input.normalWS));
                    nrmWS = NormalizeNormalPerPixel(TransformTangentToWorld(weaveTS, tbn));
                }
                else
                {
                    nrmWS = NormalizeNormalPerPixel(input.normalWS);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = nrmWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                inputData.bakedGI = SampleSHPixel(input.vertexSH, nrmWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = _SleeveColor.rgb;
                surfaceData.metallic = 0.0h;
                surfaceData.smoothness = _Smoothness;
                surfaceData.occlusion = 0.92h;
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData, false, true, false, false, true, false, true);
                col.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(col.rgb, input.positionCS));
                return half4(col.rgb, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
