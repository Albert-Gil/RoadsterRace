Shader "RoadsterRace/Newport"
{
    Properties
    {
        _Paint ("Paint", Color) = (1,1,1,1)
        _Road ("Road detail", Float) = 0
        _Terrain ("Terrain detail", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Paint;
            half _Road, _Terrain;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 color : COLOR0;
            };
            Varyings Vert(float3 position : POSITION, half3 normal : NORMAL, half4 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 sun = GetMainLight().direction;
                half shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                half3 n = SafeNormalize(i.normal);
                half3 base = SRGBToLinear(i.color.rgb);
                // Vertex alpha marks paint on the shared car mesh.
                half3 rgb = base * lerp(half3(1,1,1), _Paint.rgb, i.color.a);
                half3 light = half3(.36,.40,.48) + half3(.88,.82,.72) * saturate(dot(n,sun)) * shade;
                rgb *= light;
                if (i.color.a > 0)
                {
                    half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                    half highlight = pow(saturate(dot(n,SafeNormalize(sun + view))), 18);
                    rgb += (.055 + .42 * highlight * shade) * i.color.a;
                }
                // World-space grain also follows the elevated packed snow. Keep
                // the water response off the cars, gate and live drawing.
                if (_Road + _Terrain > 0)
                {
                    float2 p = floor(i.world.xz * 4);
                    half grain = frac(52.982 * frac(dot(p,float2(.06711,.00584)))) - .5;
                    if (_Road > 0) rgb *= 1 + .21 * grain;
                    else if (i.world.y < -.20 && i.color.b > i.color.r)
                    {
                        float ripple = sin(i.world.z*1.6 + sin(i.world.x*.53 + i.world.z*.3));
                        rgb *= half3(.87,1.04,.94) * (1 + .04*ripple + .06*grain);
                    }
                    else rgb *= 1 + .055*grain;
                }
                return half4(rgb,1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Depth
            float3 _LightDirection;
            float4 Cast(float3 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(position);
                return TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(normal), _LightDirection));
            }
            half4 Depth() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
