Shader "Cricket/AtmosphericSky"
{
    Properties
    {
        _SkyTopColor ("Sky Zenith Color", Color) = (0.14, 0.36, 0.72, 1)
        _SkyMidColor ("Sky Mid Color", Color) = (0.35, 0.60, 0.88, 1)
        _SkyHorizonColor ("Sky Horizon Color", Color) = (0.70, 0.82, 0.92, 1)
        _GroundColor ("Ground Bounce Color", Color) = (0.18, 0.22, 0.16, 1)
        _SunDiscColor ("Sun Disc Color", Color) = (1.0, 0.94, 0.80, 1)
        _SunHaloColor ("Sun Halo Color", Color) = (1.0, 0.82, 0.56, 1)
        _SunDirection ("Sun Direction", Vector) = (0.35, 0.65, -0.66, 0)
        _SunSize ("Sun Disc Size", Range(0.005, 0.08)) = 0.024
        _SunHaloPower ("Sun Halo Falloff", Range(2.0, 64.0)) = 14.0
        _CloudTint ("Cloud Shadow Tint", Color) = (0.68, 0.74, 0.82, 1)
        _CloudLightColor ("Cloud Lit Color", Color) = (1.0, 0.98, 0.94, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.36
        _CloudOpacity ("Cloud Opacity", Range(0.0, 1.0)) = 0.72
        _CloudSpeed ("Cloud Drift Speed", Range(0.0, 0.05)) = 0.004
        _StarIntensity ("Starfield Intensity", Range(0.0, 2.0)) = 0.0
        _CityGlowIntensity ("Horizon City Glow", Range(0.0, 1.0)) = 0.0
        _CityGlowColor ("City Glow Color", Color) = (0.95, 0.58, 0.28, 1)
        _Exposure ("Exposure", Range(0.1, 3.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "AtmosphericSky"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTopColor;
                half4 _SkyMidColor;
                half4 _SkyHorizonColor;
                half4 _GroundColor;
                half4 _SunDiscColor;
                half4 _SunHaloColor;
                float4 _SunDirection;
                float _SunSize;
                float _SunHaloPower;
                half4 _CloudTint;
                half4 _CloudLightColor;
                float _CloudCoverage;
                float _CloudOpacity;
                float _CloudSpeed;
                float _StarIntensity;
                float _CityGlowIntensity;
                half4 _CityGlowColor;
                float _Exposure;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float FbmClouds(float2 p)
            {
                float value = 0.0;
                float amp = 0.5;
                float2 shift = float2(17.3, 9.2);
                for (int i = 0; i < 5; i++)
                {
                    value += amp * Noise2D(p);
                    p = p * 2.03 + shift;
                    amp *= 0.5;
                }
                return value;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dirWS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dirWS);
                float3 sunDir = normalize(_SunDirection.xyz);
                float up = dir.y;

                // Smooth Rayleigh-inspired sky dome without harsh yellow-green band
                float skyH = saturate(up);
                half3 horizonToMid = lerp(_SkyHorizonColor.rgb, _SkyMidColor.rgb, pow(skyH, 0.42));
                half3 sky = lerp(horizonToMid, _SkyTopColor.rgb, pow(skyH, 1.25));

                // Below horizon ground reflection
                float groundBlend = saturate(-up * 4.0);
                sky = lerp(sky, _GroundColor.rgb, groundBlend);

                // Mie forward scattering halo + sun disc
                float sunDot = saturate(dot(dir, sunDir));
                float halo = pow(sunDot, _SunHaloPower) * 0.65 + pow(sunDot, 3.0) * 0.14;
                float sunVisibility = smoothstep(-0.08, 0.06, sunDir.y);
                sky += _SunHaloColor.rgb * halo * sunVisibility;

                float sunAngular = acos(clamp(dot(dir, sunDir), -1.0, 1.0));
                float sunDisc = 1.0 - smoothstep(_SunSize * 0.65, _SunSize, sunAngular);
                sky += _SunDiscColor.rgb * sunDisc * 4.5 * sunVisibility;

                // Night stars above horizon
                if (_StarIntensity > 0.001 && up > 0.04)
                {
                    float2 starUv = dir.xz / (up + 0.35) * 140.0;
                    float2 cell = floor(starUv);
                    float2 f = frac(starUv) - 0.5;
                    float rnd = Hash21(cell);
                    if (rnd > 0.968)
                    {
                        float dist = length(f);
                        float twinkle = 0.72 + 0.28 * sin(_Time.y * 2.5 + rnd * 62.8);
                        float star = smoothstep(0.18, 0.02, dist) * twinkle;
                        float horizonFade = smoothstep(0.04, 0.28, up);
                        sky += star * horizonFade * _StarIntensity;
                    }
                }

                // Distant city skyline horizon glow at dusk/night
                if (_CityGlowIntensity > 0.001)
                {
                    float glowBand = exp(-abs(up - 0.015) * 18.0) * smoothstep(-0.08, 0.02, up);
                    float skylineNoise = 0.75 + 0.25 * Noise2D(float2(atan2(dir.z, dir.x) * 6.0, 1.0));
                    sky += _CityGlowColor.rgb * glowBand * skylineNoise * _CityGlowIntensity;
                }

                // Layered atmospheric clouds
                if (_CloudCoverage > 0.01 && _CloudOpacity > 0.01 && up > 0.015)
                {
                    float2 cloudUv = dir.xz / (up + 0.18) * 1.45;
                    cloudUv += float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.45);
                    float density = FbmClouds(cloudUv);
                    float threshold = lerp(0.82, 0.28, _CloudCoverage);
                    float cloudMask = smoothstep(threshold, threshold + 0.24, density);

                    // Self-shadowing toward sun direction
                    float2 sunStep = sunDir.xz * 0.18;
                    float densityTowardSun = FbmClouds(cloudUv + sunStep);
                    float litFactor = saturate(1.0 - (densityTowardSun - density) * 2.4);
                    litFactor = lerp(0.25, 1.0, litFactor);
                    float silverLining = pow(sunDot, 8.0) * (1.0 - cloudMask * 0.5) * sunVisibility;

                    half3 cloudCol = lerp(_CloudTint.rgb, _CloudLightColor.rgb, litFactor) + _SunHaloColor.rgb * silverLining * 0.55;
                    float horizonFade = smoothstep(0.015, 0.18, up);
                    sky = lerp(sky, cloudCol, cloudMask * _CloudOpacity * horizonFade);
                }

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
