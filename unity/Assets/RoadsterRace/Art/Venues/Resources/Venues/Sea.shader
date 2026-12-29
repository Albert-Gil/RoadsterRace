// The sea around a circuit, in one surface: colour from the distance to the shore, moving swell, light on the bottom,
// glitter, surf that breaks toward the beach, and haze at the horizon. It takes the place of the baked water layers.
Shader "RoadsterRace/Sea"
{
    Properties
    {
        // Vectors, not colours: linear light, from the beach out to the deep.
        _Lagoon ("Lagoon", Vector) = (.095,.52,.50,0)
        _Shelf ("Shelf", Vector) = (.014,.285,.40,0)
        _Deep ("Deep", Vector) = (.005,.130,.262,0)
        _Ocean ("Ocean", Vector) = (.004,.078,.180,0)
        _Open ("No shore: metres of deep water everywhere", Float) = 0
        // Metres of clear air, glitter, soft veins, and the light left in a shadow.
        _Air ("Haze from, glitter, veins, shade", Vector) = (240,1,.30,.62)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/RoadsterRace/Art/Venues/VenueLight.hlsl"
            #include "Assets/RoadsterRace/Art/Venues/VenueShore.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Lagoon, _Shelf, _Deep, _Ocean;
                float4 _Air;
                float _Open;
            CBUFFER_END
            half4 _VenueHaze;                           // linear: the colour of the horizon
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                return o;
            }
            half2 Slope(float2 at) { return Noise(at).ba * 2 - 1; }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float t = _VenueTime, d = _Open > 0 ? _Open : ShoreDistance(p), away = distance(_WorldSpaceCameraPos, i.world);
                float3 eye = (_WorldSpaceCameraPos - i.world) / away, sun = GetMainLight().direction;
                bool rich = _VenueTier.x > .5;

                // Swell from the open sea, with smaller waves across it. The picture's own small copies calm it far away.
                half2 swell = Slope(p / 71 + t * float2(.0085,.0060)), chop = Slope(float2(p.y, -p.x) / 23 + t * float2(-.017,.012));
                chop = half2(-chop.y, chop.x);
                half2 small = rich ? Slope(p / 7.3 + swell * .05 + t * float2(.041,-.029)) : 0;
                half calm = smoothstep(0, 12, d);
                half2 slope = (swell * .5 * calm + chop * .4 + small * .35) * .2;
                float3 n = normalize(float3(-slope.x, 1, -slope.y));

                // Banks and hollows on the bottom, so that the colour does not follow the coast like a contour line.
                half bank = Noise(p / 163 + .21).r, patchy = Noise(p / 47).r;
                float depth = max(0, d - 1) * (.55 + bank * .9) + (patchy - .5) * min(d, 14) * .5;
                half3 c = lerp(OverSand, _Lagoon.rgb, smoothstep(0, 5.5, depth));
                c = lerp(c, _Shelf.rgb, smoothstep(4, 19, depth));
                c = lerp(c, _Deep.rgb, smoothstep(15, 46, depth));
                c = lerp(c, _Ocean.rgb, smoothstep(48, 260, d + bank * 40));

                half seen = SunSeen(i.world);
                half facing = dot(slope, -sun.xz);
                c *= lerp(_Air.w, 1, seen) * (1 + facing * 2.6);
                if (rich)
                {
                    // Light gathered by the waves: a bright net on the bottom, and wide soft veins farther out.
                    float2 bend = slope * 3;
                    half net = Net(p + bend);
                    half vein = Noise((p + bend * 4) / 58 + t * float2(.004,-.003)).g;
                    c += c * seen * (net * 1.45 * (1 - smoothstep(1.5, 15, depth)) + vein * _Air.z * smoothstep(5, 20, d));
                }

                // The mirror of the sky grows toward the horizon.
                half open = pow(saturate(1 - dot(n, eye)), 5);
                c = lerp(c, SkyIn(reflect(-eye, n), i.world, .3) * half3(.55,.84,1.02), saturate(.045 + .75 * open));
                float3 h = normalize(eye + sun);
                float3 glint = normalize(float3(-(swell.x + chop.x + small.x * 1.6) * .16, 1, -(swell.y + chop.y + small.y * 1.6) * .16));
                c += _VenueSun.rgb * seen * (pow(saturate(dot(glint, h)), 420) * 1.1 + pow(saturate(dot(n, h)), 60) * .05) * _Air.y;

                // Surf: lines that travel to the beach, rise where it gets shallow, break into lace and die out.
                float line_ = d + (bank - .5) * 11 + (patchy - .5) * 5, phase = line_ / 8.5 + t * .13;
                half behind = frac(phase), step_ = max(fwidth(line_) * 1.5 / 8.5, .05), front = saturate((1 - behind) / step_);
                half one = Noise(p / 88 + floor(phase) * .377).r, lace = Noise(p / 6.1 + slope).g * .75 + Noise(p / 9.7 - t * .006).r * .75;
                half strong = smoothstep(.36, .60, one) * smoothstep(19, 6, d) * smoothstep(.6, 2.4, d);
                half crest = pow(saturate(1 - behind), 7) * front, trail = pow(saturate(1 - behind), 2) * front;
                half foam = saturate(crest * 1.25 + trail * smoothstep(.50, .95, lace) * .9) * strong;
                // Before it breaks, a wave is only a brighter back and a darker face.
                half rise = smoothstep(26, 12, d) * smoothstep(2, 7, d);
                c *= 1 + rise * (pow(saturate(1 - behind), 3) * front * .22 - smoothstep(.60, .98, behind) * .14);

                // The edge: a thin moving sheet of water with a white rim. The beach draws the part above the water line.
                float reach = Reach(p);
                half rim = smoothstep(1.7, .2, d - reach * .5 - .4) * smoothstep(.30, .85, lace + .15);
                foam = saturate(max(foam, rim * .85));
                c = lerp(c, half3(.86,.93,.92) * lerp(.55, 1, seen), foam);

                // Across the water, not from the camera: seen from high above there is no horizon.
                half haze = 1 - exp(-max(0, distance(_WorldSpaceCameraPos.xz, p) - _Air.x) / 700);
                half3 over = lerp(SRGBToLinear(Grade(c)) * Air(i.world, i.position.xy), _VenueHaze.rgb, haze);
                return half4(over, 1);
            }
            ENDHLSL
        }
    }
}
