// Vapour, dust, tire smoke, landing rings and nozzle jets of every car in one mesh. A puff is written once, when it is
// born; this shader moves, grows and fades it from the race clock, so a pause holds it still.
Shader "RoadsterRace/Puff"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_VenueNoise); SAMPLER(sampler_VenueNoise);
            float _EffectNow;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 at : TEXCOORD0;      // corner, and age from 0 to 1
                float2 kind : TEXCOORD1;     // 0 puff, 1 ring, 2 jet; and a number of its own
                half4 color : COLOR0;
            };
            // place: corner, birth, life. move: metres per second (a jet: its length and direction), kind.
            // look: size, growth per second, metres toward the camera, a number of its own.
            Varyings Vert(float3 origin : POSITION, half4 color : COLOR, float4 place : TEXCOORD0, float4 move : TEXCOORD1, float4 look : TEXCOORD2)
            {
                Varyings o = (Varyings)0;
                float age = _EffectNow - place.z, share = age / max(place.w, .001);
                if (place.w <= 0 || share < 0 || share >= 1) { o.position = float4(2,2,2,1); return o; }
                float2 corner = place.xy;
                float3 world = origin, eye;
                float toward = look.z;
                if (move.w > 1.5)
                {
                    // A jet turns about its own axis toward the camera.
                    eye = normalize(_WorldSpaceCameraPos - origin);
                    float3 across = normalize(cross(move.xyz, eye) + float3(0,0,1e-5));
                    world += move.xyz * (corner.y * .5 + .5) + across * corner.x * look.x * (1 + (corner.y * .5 + .5) * look.y);
                }
                else
                {
                    // Air slows a puff down.
                    world += move.xyz * (1 - exp(-2.4 * age)) / 2.4;
                    float size = look.x + look.y * (move.w > .5 ? age : sqrt(share) * place.w);
                    if (move.w > .5) world += float3(corner.x, 0, corner.y) * size;
                    else
                    {
                        toward = size * 1.1;
                        float turn = look.w * 6.283 + age * (look.w - .5) * 2, s, c;
                        sincos(turn, s, c);
                        float2 p = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c) * size;
                        world += UNITY_MATRIX_V[0].xyz * p.x + UNITY_MATRIX_V[1].xyz * p.y;
                    }
                }
                o.position = TransformWorldToHClip(world);
                // Soft enough where it meets the ground: only its depth moves toward the camera.
                float4 near = TransformWorldToHClip(world + normalize(_WorldSpaceCameraPos - world) * toward);
                o.position.z = near.z / near.w * o.position.w;
                o.at = float3(corner, share);
                o.kind = float2(move.w, look.w);
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.at.xy;                  // also a place in the picture, so not a half
                half share = i.at.z, d = length(p), a, light = 1;
                if (i.kind.x > 1.5)
                {
                    half along = p.y * .5 + .5;
                    a = exp(-p.x * p.x * lerp(9, 3.5, along)) * pow(saturate(1 - along), 1.4) * smoothstep(0, .04, along);
                    light = 1.15;
                }
                else if (i.kind.x > .5)
                {
                    half n = SAMPLE_TEXTURE2D(_VenueNoise, sampler_VenueNoise, p * .22 + i.kind.y).r;
                    half band = saturate(1 - abs(d - .82) * 6);
                    a = band * band * pow(saturate(1 - share), 1.3) * (.45 + n);
                }
                else
                {
                    // Smoke breaks up from the edge inward as it ages.
                    half n = SAMPLE_TEXTURE2D(_VenueNoise, sampler_VenueNoise, p * .16 + i.kind.y * 7).r;
                    half body = saturate(1 - d);
                    a = saturate((body * 2.1 - (1 - n) * (.6 + share * .9)) * 1.2) * pow(saturate(1 - share), 1.2) * saturate(share * 14 + .35);
                    // Lit from above: a soft underside gives it volume.
                    light = .84 + .22 * saturate(n * 1.3 - d * .35);
                }
                a = saturate(a * i.color.a);
                return half4(SRGBToLinear(saturate(i.color.rgb * light)) * a, a);
            }
            ENDHLSL
        }
    }
}
