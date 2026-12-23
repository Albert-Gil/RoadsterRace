// Soft dark marks on the ground, in one mesh for every car: the shade below it and the tire marks behind it.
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
            float _EffectNow;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 shape : TEXCOORD0;
                half4 color : COLOR0;
            };
            // shape: distance from the middle, then half the size without its border. The border is 1 wide.
            // born: a tire mark fades between its 9th and 15th second; below zero is a car's shade.
            Varyings Vert(float3 position : POSITION, half4 color : COLOR, float4 shape : TEXCOORD0, float born : TEXCOORD1)
            {
                Varyings o;
                o.position = TransformWorldToHClip(position);
                o.shape = shape;
                o.color = color;
                if (born >= 0) o.color.a *= 1 - smoothstep(9, 15, _EffectNow - born);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half a = saturate(1 - length(max(abs(i.shape.xy) - i.shape.zw, 0)));
                a = a * a * (3 - 2 * a) * i.color.a;
                return half4(i.color.rgb * i.color.rgb * a, a);
            }
            ENDHLSL
        }
    }
}
