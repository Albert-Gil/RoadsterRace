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
            float4 _Scroll;
            float _Wave;
            half _Lit, _Range, _TwoSided;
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
            float _VenueTime;
            half4 _VenueSun, _VenueSky, _VenueGround;   // sun.w: how much sun a shadow lets through
            half4 _VenueSunShine, _VenueSkyShine;
            half4 _VenueFinish;                         // exposure, contrast
            half4 _VenueBright, _VenueMiddle, _VenueDark;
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
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv + _Scroll.xy * _VenueTime;
                return o;
            }
            // Display value in, display value out: Babylon's image processing at Medium, without its vignette.
            float3 Finish(float3 c)
            {
                c = pow(max(c,0), 2.2) * _VenueFinish.x;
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
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                // Not URP's macro: that one sharpens pictures when the scene is drawn small, and the web does not.
                half4 picture = _Map.Sample(sampler_Map, i.uv);
                half3 light = 0;
                float3 shine = 0;
                if (_Lit > 0)
                {
                    half3 n = SafeNormalize(i.normal);
                    if (_TwoSided > 0 && !front) n = -n;
                    // The scene's light sets its own shadow strength for the cars. Undo it, then use the web's.
                    half seen = saturate(1 - (1 - MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world))) / max(GetMainLightShadowStrength(), .001));
                    half sun = lerp(_VenueSun.w, 1, seen);
                    float3 toSun = GetMainLight().direction, toEye = normalize(_WorldSpaceCameraPos - i.world);
                    light = lerp(_VenueGround.rgb, _VenueSky.rgb, n.y * .5 + .5) + _VenueSun.rgb * saturate(dot(n, toSun)) * sun;
                    // The sky light shines from straight above.
                    float gloss = max(1, _Shine.w);
                    shine = _Shine.rgb * (_VenueSkyShine.rgb * pow(saturate(dot(n, normalize(toEye + float3(0,1,0)))), gloss)
                        + _VenueSunShine.rgb * pow(saturate(dot(n, normalize(toEye + toSun))), gloss) * sun);
                }
                float3 c = Finish(saturate(light * _Paint.rgb + _Glow.rgb) * picture.rgb * i.color.rgb * _Range + shine);
                // The web mixes display values; Unity mixes linear light. This gives the web's result over the colour the
                // bake found behind the surface, and over any colour when the surface is black or opaque.
                float a = saturate(picture.a * i.color.a * _Paint.a), through = pow(saturate(1 - a), 2.2);
                float3 over = SRGBToLinear(a * c + (1 - a) * _Behind.rgb) - through * SRGBToLinear(float3(_Behind.rgb));
                return half4(max(over,0), 1 - through);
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
