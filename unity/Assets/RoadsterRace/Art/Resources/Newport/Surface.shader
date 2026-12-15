Shader "RoadsterRace/Newport"
{
    Properties { _Paint ("Paint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Paint;
            CBUFFER_END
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
                half3 sun = normalize(half3(-.5, 1, -.6));
                half3 n = SafeNormalize(i.normal);
                half3 base = SRGBToLinear(i.color.rgb);
                // Vertex alpha marks paint on the shared car mesh.
                half3 rgb = base * lerp(half3(1,1,1), _Paint.rgb, i.color.a);
                half3 light = half3(.43,.48,.55) + half3(.82,.77,.68) * saturate(dot(n,sun));
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half highlight = pow(saturate(dot(n,normalize(sun + view))), 18);
                rgb = rgb * light + (.07 + .45 * highlight) * i.color.a;
                // Low contrast flecks on sand, tarmac and sea.
                float2 p = floor(i.world.xz * 6);
                float grain = frac(52.982 * frac(dot(p,float2(.06711,.00584))));
                if (i.world.y < .10) rgb *= .94 + grain * .12;
                if (i.world.y < -.20) rgb += .004 * sin(i.world.z*1.6 + sin(i.world.x*.53)) + .006 * grain;
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
