// Where the water meets the land, for the sea and for the beach beside it: both must agree on every wave.
// Include it after VenueLight.hlsl.
#ifndef ROADSTER_VENUE_SHORE
#define ROADSTER_VENUE_SHORE

TEXTURE2D(_VenueShore); SAMPLER(sampler_VenueShore);
float4 _VenueShoreAt, _VenueShoreTall;                  // left, near edge, 1/width, 1/depth; and lowest, range (metres)

// Metres from the edge of the sand: out to sea above zero, on land below it.
float ShoreDistance(float2 at)
{
    float2 uv = (at - _VenueShoreAt.xy) * _VenueShoreAt.zw;
    float stored = SAMPLE_TEXTURE2D_LOD(_VenueShore, sampler_VenueShore, uv, 0).r;
    return stored * stored * _VenueShoreTall.y + _VenueShoreTall.x + length(max(abs(uv - .5) - .5, 0) / _VenueShoreAt.zw);
}

half4 Noise(float2 at) { return SAMPLE_TEXTURE2D(_VenueNoise, sampler_VenueNoise, at); }

// Light that the waves gather into a bright net on the bottom.
half Net(float2 at)
{
    return min(Noise(at / 13 + _VenueTime * float2(.021,.013)).g, Noise(at.yx / 16.5 - _VenueTime * float2(.017,.022)).g);
}
// Clear water over sand, linear: the last metres of the sea and the thin sheet on the beach are the same water.
static const half3 OverSand = half3(.40,.69,.57);

// How far the last thin sheet of water runs up the sand now: each part of the beach has its own rhythm.
float Reach(float2 at)
{
    half slow = Noise(at / 74).r, own = Noise(at / 23 + .37).r;
    float beat = _VenueTime * .55 + slow * 14;
    return -.7 - 1.5 * (.5 + .5 * sin(beat + .6 * sin(beat))) - (own - .5) * 1.6;
}
#endif
