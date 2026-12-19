Shader "Cricket/SlotHide"
{
    Properties
    {
        [MainColor] _BaseColor("Unused", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Name "Discard"
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            float4 V(float4 p : POSITION) : SV_POSITION { return float4(0, 0, -2, 1); }
            half4 F() : SV_Target { clip(-1); return 0; }
            ENDHLSL
        }
    }
}
