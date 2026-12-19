Shader "Cricket/CrowdInstanced"
{
    Properties
    {
        _Smoothness("Fabric Smoothness", Range(0.0, 0.4)) = 0.14
        _SwayAmplitude("Idle Sway Amplitude", Range(0.0, 0.08)) = 0.025
        _CheerJumpHeight("Max Cheer Jump Height", Range(0.0, 0.4)) = 0.19
        _NightBoost("Night Illumination Boost", Range(0.8, 2.0)) = 1.15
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

            float _CricketCrowdExcitement;
            float _CricketNightFactor;

            CBUFFER_START(UnityPerMaterial)
                half _Smoothness;
                float _SwayAmplitude;
                float _CheerJumpHeight;
                half _NightBoost;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(CrowdProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceShirtColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceSkinColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTrouserColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceAnimParams) // x:phase, y:speed, z:cheerBias, w:armFlag
            UNITY_INSTANCING_BUFFER_END(CrowdProps)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR; // R=shirt, G=skin, B=trousers, A=normalized upper-body height
                float2 uv : TEXCOORD0; // x=arm side/weight (-1..+1), y=vertical torso ratio
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half3 albedo : TEXCOORD2;
                half ao : TEXCOORD3;
                half3 vertexSH : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 AnimateSpectatorOS(Attributes input)
            {
                float4 anim = UNITY_ACCESS_INSTANCED_PROP(CrowdProps, _InstanceAnimParams);
                float t = _Time.y * (1.35 + anim.y * 0.55) + anim.x;
                float excite = saturate(_CricketCrowdExcitement + anim.z * 0.25);

                float3 pos = input.positionOS.xyz;
                float hWeight = saturate(input.color.a);

                // Non-synchronized breathing / leaning sway
                float swayX = sin(t * 1.15) * _SwayAmplitude * (0.4 + hWeight);
                float swayZ = cos(t * 0.87 + 1.3) * _SwayAmplitude * 0.65 * hWeight;
                pos.x += swayX;
                pos.z += swayZ;

                // Raise/wave arms & bounce up when match excitement peaks (boundaries, wickets)
                float armMask = saturate(abs(input.uv.x));
                float cheerWave = abs(sin(t * 3.8 + anim.w * 2.1));
                float standRise = saturate((excite - 0.25) * 1.33);
                pos.y += standRise * cheerWave * _CheerJumpHeight * saturate(hWeight + 0.25);
                pos.y += armMask * saturate(0.15 + excite * 0.95) * (0.06 + 0.16 * cheerWave);
                pos.x += input.uv.x * armMask * sin(t * 5.2 + anim.w) * 0.045 * (0.2 + excite);

                return pos;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 animPosOS = AnimateSpectatorOS(input);
                VertexPositionInputs vpi = GetVertexPositionInputs(animPosOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                half4 shirt = UNITY_ACCESS_INSTANCED_PROP(CrowdProps, _InstanceShirtColor);
                half4 skin = UNITY_ACCESS_INSTANCED_PROP(CrowdProps, _InstanceSkinColor);
                half4 trouser = UNITY_ACCESS_INSTANCED_PROP(CrowdProps, _InstanceTrouserColor);

                half sumW = max(0.001h, input.color.r + input.color.g + input.color.b);
                half3 albedo = (shirt.rgb * input.color.r + skin.rgb * input.color.g + trouser.rgb * input.color.b) / sumW;

                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = normalWS;
                o.albedo = albedo;
                o.ao = lerp(0.68h, 1.0h, input.color.a);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(vpi.positionWS);
                o.vertexSH = SampleProbeSHVertex(vpi.positionWS, normalWS, viewDirWS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 nrmWS = NormalizeNormalPerPixel(input.normalWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = nrmWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                inputData.bakedGI = SampleSHPixel(input.vertexSH, nrmWS) * lerp(1.0h, _NightBoost, saturate(_CricketNightFactor));
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = input.albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.smoothness = _Smoothness;
                surfaceData.occlusion = input.ao;
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(
                    inputData, surfaceData,
                    false, false, false, false, true, false, false);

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
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                o.positionCS = ApplyShadowClamping(posCS);
                return o;
            }

            half4 ShadowFrag(Varyings input) : SV_TARGET { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
