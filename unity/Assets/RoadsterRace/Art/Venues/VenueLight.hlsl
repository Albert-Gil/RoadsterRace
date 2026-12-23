// The light every circuit surface and car shares: sun, sky light, reflected sky and the final colour grade. Set by
// VenueScene and VenueSky. Include it after URP's Lighting.hlsl.
#ifndef ROADSTER_VENUE_LIGHT
#define ROADSTER_VENUE_LIGHT

TEXTURE2D(_VenueNoise); SAMPLER(sampler_VenueNoise);    // VenueSky: cloud, crests, wave slope
float _VenueTime;
half4 _VenueSun, _VenueSky, _VenueGround;               // display values; sun.w: how much sun a shadow lets through
half4 _VenueSunShine, _VenueSkyShine;
half4 _VenueFinish;                                     // exposure, contrast
half4 _VenueBright, _VenueMiddle, _VenueDark;
half4 _VenueZenith, _VenueHorizon, _VenueLand;          // linear: what smooth metal, glass and water reflect
float4 _VenueTier;                                      // graphics tier (0 low, 1 medium, 2 high), one shadow-map pixel
half4 _VenueAir;                                        // cloud shade, vignette
half4 _VenueWarm, _VenueCool;                           // tint of sunlit and of shaded ground

// 1 in the sun, 0 in a shadow. The edge is soft from Medium up: several looks at the shadow map, each already smoothed by
// the graphics card. URP's own soft shadows would need another shader variant for the same result.
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
half Seen(float3 at, float2 off)
{
    return SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(at.xy + off * _VenueTier.y, at.z));
}
#endif
half SunSeen(float3 world)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float4 at = TransformWorldToShadowCoord(world);
    if (BEYOND_SHADOW_FAR(at)) return 1;
    if (_VenueTier.x < .5) return Seen(at.xyz, 0);
    half near = Seen(at.xyz, float2(-.5,1.3)) + Seen(at.xyz, float2(1.3,.5)) + Seen(at.xyz, float2(.5,-1.3)) + Seen(at.xyz, float2(-1.3,-.5));
    if (_VenueTier.x < 1.5) return near * .25;
    half wide = Seen(at.xyz, float2(2.6,1.1)) + Seen(at.xyz, float2(-1.1,2.6)) + Seen(at.xyz, float2(-2.6,-1.1)) + Seen(at.xyz, float2(1.1,-2.6));
    return near * .15 + wide * .1;
#else
    return 1;
#endif
}

// What stands between the light and the picture: the shade of drifting clouds (from Medium), and a quiet frame around the view.
// A factor for finished linear light, so it is right for solid and for blended surfaces.
half3 Air(float3 world, float2 pixel)
{
    half3 shade = 1;
    if (_VenueTier.x > .5)
    {
        half cloud = SAMPLE_TEXTURE2D_LOD(_VenueNoise, sampler_VenueNoise, (world.xz - _VenueTime * float2(1.8,.9)) / 420, 2.5).r;
        shade -= _VenueAir.x * smoothstep(.42, .66, cloud) * half3(1,.93,.82);
    }
    float wide = _ScaledScreenParams.x / _ScaledScreenParams.y;
    float2 off = (pixel / _ScaledScreenParams.xy * 2 - 1) * lerp(float2(wide,1), sqrt(wide), .25) * .2553;
    return shade * lerp(1, half3(.04,.06,.1), (1 - pow(1 + dot(off,off), -2.2)) * _VenueAir.y);
}

// Linear light in, display value out: the web's exposure, ACES curve, contrast and colour curves.
float3 Grade(float3 c)
{
    c = max(c,0) * _VenueFinish.x;
    c = float3(dot(c,float3(.59719,.35458,.04823)), dot(c,float3(.07600,.90834,.01566)), dot(c,float3(.02840,.13383,.83777)));
    c = (c * (c + .0245786) - .000090537) / (c * (.983729 * c + .4329510) + .238081);
    c = float3(dot(c,float3(1.60475,-.53108,-.07367)), dot(c,float3(-.10208,1.10813,-.00605)), dot(c,float3(-.00327,-.07276,1.07602)));
    c = pow(saturate(c), 1 / 2.2);
    c = lerp(c, c * c * (3 - 2 * c), _VenueFinish.y - 1);
    float luma = dot(c, float3(.2126,.7152,.0722));
    float2 ends = saturate(float2(luma * 3 - 1.5, 1.5 - luma * 3));
    float4 curve = _VenueMiddle + ends.x * _VenueBright - ends.y * _VenueDark;
    return saturate(lerp(luma, c * curve.rgb, curve.a));
}

// Display value in, display value out: Babylon's image processing at Medium, without its vignette.
float3 Finish(float3 c) { return Grade(pow(max(c,0), 2.2)); }

// The sky seen in a direction, softened for rough surfaces. Clouds drift with the place, so paint and glass change as a car drives.
half3 SkyIn(float3 d, float3 world, half rough)
{
    half soft = .03 + rough * .8, up = saturate(d.y);
    half3 sky = lerp(_VenueHorizon.rgb, _VenueZenith.rgb, pow(up, .55));
    float2 at = d.xz / (up + .4) * .16 + world.xz * .0021 + _VenueTime * float2(.0016,.0008);
    half cloud = SAMPLE_TEXTURE2D_LOD(_VenueNoise, sampler_VenueNoise, at, rough * 6).r;
    sky = lerp(sky, half3(1.25,1.22,1.16), smoothstep(.48, .78, cloud) * saturate(up * 5) * .85);
    return lerp(_VenueLand.rgb, sky, smoothstep(-soft, soft, d.y));
}
#endif
