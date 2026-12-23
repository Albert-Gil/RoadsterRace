// Soft dark marks on the ground: the shade below every car, and later its tire marks, in one mesh.
Shader "RoadsterRace/Ground"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Offset -1, -1
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 shape : TEXCOORD0;
                half4 color : COLOR0;
            };
            // shape: metres from the middle, then half the size without its soft border.
            Varyings Vert(float3 position : POSITION, half4 color : COLOR, float4 shape : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformWorldToHClip(position);
                o.shape = shape;
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 past = max(abs(i.shape.xy) - i.shape.zw, 0);
                half a = saturate(1 - length(past) / 1.1);
                return half4(i.color.rgb, 1) * (a * a * (3 - 2 * a) * i.color.a);
            }
            ENDHLSL
        }
    }
}
