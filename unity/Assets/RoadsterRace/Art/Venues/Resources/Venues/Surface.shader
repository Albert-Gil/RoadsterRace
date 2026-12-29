// Baked circuit scenery (unity/Tools/venue-bake.mjs). It repeats the web game's own arithmetic on the web game's own
// numbers: lighting on display values, then exposure, the ACES curve, contrast and colour curves. The cars, the snow
// circuit and the drawing overlays keep Newport/Surface.
Shader "RoadsterRace/Venue"
{
    Properties
    {
        [NoScaleOffset] _Map ("Picture", 2D) = "white" {}
        // Vectors, not colours: Unity would convert a colour to linear, and these are display values.
        _Paint ("Colour and opacity", Vector) = (1,1,1,1)
        _Glow ("Own light", Vector) = (0,0,0,0)
        _Shine ("Sheen, and how tight it is", Vector) = (0,0,0,1)
        _Behind ("What a blended surface covers", Vector) = (0,0,0,0)
        _Scroll ("Picture movement per second", Vector) = (0,0,0,0)
        _Lit ("Receives light", Float) = 1
        _Range ("Brightest vertex colour", Float) = 1
        _TwoSided ("Lit from both sides", Float) = 0
        _Wave ("Wave fronts per second", Float) = 0
        _Turn ("Turns about upright axes", Float) = 0
        _Shelter ("Darker beside tall things", Float) = 0
        _Beach ("Wet where the sea reaches it", Float) = 0
        _Mirror ("Mirrors the sky: how much, how rough; grain on walls", Vector) = (0,0,0,0)
        _Grain ("Grain: kind, tiles per metre, relief, tone", Vector) = (0,0,0,0)
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _Target ("Blend target", Float) = 0
        [HideInInspector] _Write ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Paint, _Glow, _Behind;
            float4 _Shine;
            float4 _Scroll, _Mirror, _Grain;
            float _Wave, _Turn;
            half _Lit, _Range, _TwoSided, _Shelter, _Beach;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            Blend One [_Target]
            ZWrite [_Write]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            #include "Assets/RoadsterRace/Art/Venues/VenueLight.hlsl"
            #include "Assets/RoadsterRace/Art/Venues/VenueShore.hlsl"
            TEXTURE2D(_VenueSkyline); SAMPLER(sampler_VenueSkyline);
            float4 _VenueSkylineAt, _VenueSkylineTall;  // left, near edge, 1/width, 1/depth; and lowest, range
            TEXTURE2D_ARRAY(_VenueGrain); SAMPLER(sampler_VenueGrain);
            half4 Grain(float2 at) { return SAMPLE_TEXTURE2D_ARRAY(_VenueGrain, sampler_VenueGrain, at, _Grain.x); }
            // Relief and tone laid over the ground from above, and over cliffs, plants and walls from the side, as on the web.
            // It turns the normal, and returns the change of colour: light patches lean warm and dark ones cool.
            half3 Weather(float3 world, inout half3 n)
            {
                float2 at = world.xz * _Grain.y;
                half4 above = Grain(at);
                half2 slope = above.rg * 2 - 1;
                half tone = above.a * .45 + Grain(at * .23 + .5).a * .55, up = smoothstep(.55, .92, abs(n.y));
                half3 turned = n + half3(slope.x, 0, slope.y) * _Grain.z;
                if (_Mirror.z > 0)
                {
                    bool x = abs(n.x) > abs(n.z);
                    half4 side = Grain((x ? world.zy : world.xy) * _Grain.y);
                    slope = side.rg * 2 - 1;
                    turned = lerp(n + ((x ? half3(0,0,1) : half3(1,0,0)) * slope.x + half3(0, slope.y, 0)) * _Grain.z, turned, up);
                    tone = lerp(side.a, tone, up);
                    up = 1;
                }
                n = normalize(lerp(n, turned, up));
                half shade = (tone - .5) * 2 * _Grain.w * up;
                return (1 + shade) * (1 + half3(.25,.05,-.2) * shade);
            }
            // sun: what a shadow lets through, up to 1.
            half SunShare(half sun) { return saturate((sun - _VenueSun.w) / max(1 - _VenueSun.w, .01)); }
            // How much of the sky the surroundings hide here, from the web's baked map of how high they stand.
            half Hidden(float3 world)
            {
                float2 at = (world.xz - _VenueSkylineAt.xy) * _VenueSkylineAt.zw, edge = min(at, 1 - at);
                half3 tall = SAMPLE_TEXTURE2D_LOD(_VenueSkyline, sampler_VenueSkyline, at, 0).rgb * _VenueSkylineTall.y + _VenueSkylineTall.x;
                return dot(saturate((tall - world.y - .7) / 7.5), 1.0 / 3) * smoothstep(0, .035, min(edge.x, edge.y));
            }
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR0;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR,
                float2 uv : TEXCOORD0, float3 travel : TEXCOORD1)
            {
                Varyings o;
                o.color = color;
                if (_Wave > 0)
                {
                    // Surf: every point slides along its own straight line, fading in and out.
                    float phase = frac(_VenueTime * _Wave + uv.x);
                    position += travel * phase;
                    o.color.a = sin(phase * PI) * uv.y;
                }
                if (_Turn > 0)
                {
                    // Radars and rotors: each corner knows its axis (x, z) and speed, which stand in the surf's place.
                    float s, c;
                    sincos(_VenueTime * travel.z, s, c);
                    position.xz = travel.xy + mul(float2x2(c, s, -s, c), position.xz - travel.xy);
                    normal.xz = mul(float2x2(c, s, -s, c), normal.xz);
                }
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv + _Scroll.xy * _VenueTime;
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                // Not URP's macro: that one sharpens pictures when the scene is drawn small, and the web does not.
                half4 picture = _Map.Sample(sampler_Map, i.uv);
                half3 light = 0, mirror = 0, tint = 1, tone = 1;
                float3 shine = 0;
                if (_Lit > 0)
                {
                    half3 n = SafeNormalize(i.normal);
                    if (_TwoSided > 0 && !front) n = -n;
                    if (_Grain.y > 0 && _VenueTier.x > .5) tone = Weather(i.world, n);
                    half sun = lerp(_VenueSun.w, 1, SunSeen(i.world));
                    float3 toSun = GetMainLight().direction, toEye = normalize(_WorldSpaceCameraPos - i.world);
                    light = lerp(_VenueGround.rgb, _VenueSky.rgb, n.y * .5 + .5) + _VenueSun.rgb * saturate(dot(n, toSun)) * sun;
                    // The sky light shines from straight above.
                    float gloss = max(1, _Shine.w);
                    shine = _Shine.rgb * (_VenueSkyShine.rgb * pow(saturate(dot(n, normalize(toEye + float3(0,1,0)))), gloss)
                        + _VenueSunShine.rgb * pow(saturate(dot(n, normalize(toEye + toSun))), gloss) * sun);
                    if (_VenueTier.x > .5)
                    {
                        // Sun is warm and shade is blue: more depth than one light colour gives.
                        tint = lerp(_VenueCool.rgb, _VenueWarm.rgb, saturate(dot(n, toSun) * 1.6) * SunShare(sun));
                        if (_Shelter > 0) light *= 1 - Hidden(i.world) * _Shelter * half3(1,.91,.76);
                        if (_Mirror.x > 0) mirror = SkyIn(reflect(-toEye, n), i.world, _Mirror.y) * _Mirror.x * lerp(.55, 1.5, pow(saturate(1 - dot(n, toEye)), 3));
                    }
                }
                float3 lit = pow(max(saturate(light * _Paint.rgb + _Glow.rgb) * tone * picture.rgb * i.color.rgb * _Range + shine, 0), 2.2) * tint + mirror;
                if (_Beach > 0 && _VenueTier.x > .5 && i.world.y < .3)
                {
                    float d = ShoreDistance(i.world.xz);
                    if (d > -7)
                    {
                        // Sand keeps the sea's mark: dark and smooth where a wave has just been, dry again farther up.
                        float reach = Reach(i.world.xz);
                        half lace = Noise(i.world.xz / 6.1).g * .75 + Noise(i.world.xz / 9.7).r * .75;
                        half wet = smoothstep(-5.2, -2.2, d + (lace - .5) * 1.2), film = smoothstep(reach - .1, reach + 1.1, d);
                        half3 toEye = normalize(_WorldSpaceCameraPos - i.world);
                        lit *= lerp(half3(1,1,1), half3(.60,.56,.52), wet);
                        half deep = smoothstep(reach, 0, d);
                        lit = lerp(lit, OverSand * lerp(.62, 1, SunSeen(i.world)) * (1 + Net(i.world.xz) * 1.45 * deep), film * lerp(.3, 1, deep));
                        lit += SkyIn(reflect(-toEye, half3(0,1,0)), i.world, .3) * (.02 + .5 * pow(saturate(1 - toEye.y), 5)) * wet;
                        half rim = smoothstep(reach - .15, reach + .1, d) * smoothstep(reach + 1.5, reach + .2, d) * smoothstep(.25, .75, lace + .1);
                        lit = lerp(lit, half3(.86,.93,.92) * lerp(.55, 1, SunSeen(i.world)), rim * .9);
                    }
                }
                float3 c = Grade(lit);
                // The web mixes display values; Unity mixes linear light. This gives the web's result over the colour the
                // bake found behind the surface, and over any colour when the surface is black or opaque.
                float a = saturate(picture.a * i.color.a * _Paint.a), through = pow(saturate(1 - a), 2.2);
                float3 over = SRGBToLinear(a * c + (1 - a) * _Behind.rgb) - through * SRGBToLinear(float3(_Behind.rgb));
                return half4(max(over,0) * Air(i.world, i.position.xy), 1 - through);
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
