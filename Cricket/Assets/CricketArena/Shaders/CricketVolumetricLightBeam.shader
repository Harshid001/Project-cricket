Shader "Cricket/VolumetricLightBeam"
{
    Properties
    {
        [HDR] _BeamColor ("Beam Color", Color) = (0.95, 0.97, 1.0, 0.16)
        _FadePower ("Edge Fresnel Fade", Range(0.5, 6.0)) = 2.4
        _VerticalFade ("Axial Fade Power", Range(0.5, 4.0)) = 1.6
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Back

        Pass
        {
            Name "VolumetricBeam"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                float _FadePower;
                float _VerticalFade;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(vpi.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = normalize(input.viewDirWS);
                float edgeFade = pow(saturate(abs(dot(n, v))), _FadePower);
                // uv.y = 0 at floodlight lamp face, 1 at far cone end
                float axial = pow(saturate(1.0 - input.uv.y), _VerticalFade) * smoothstep(0.0, 0.08, input.uv.y);
                half alpha = _BeamColor.a * edgeFade * axial;
                return half4(_BeamColor.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
