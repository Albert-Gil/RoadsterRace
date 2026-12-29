// The best lap as a see-through car (Runtime/Vehicles/GhostCar.cs): the web's pale cyan, with a bright edge so that it is not
// taken for smoke or for the silver car.
Shader "RoadsterRace/Ghost"
{
    Properties
    {
        // Display values, as ghostAppearance in the web game's themes.ts.
        _Tint ("Colour", Vector) = (.651,.898,.929,1)
        // Blended in linear light: .21 looks like the web's .32, which blends display values.
        _Fade ("Opacity: middle, edge", Vector) = (.21,.8,0,0)
        _Travel ("Wheel travel", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        // At the start of a lap the ghost stands in the player's car, and often close to it later. Car.shader marks the pixels of
        // the real cars, and the ghost leaves those alone.
        Stencil { Ref 8 ReadMask 8 Comp NotEqual }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Tint, _Fade, _Travel;
        CBUFFER_END
        float3 Place(float3 position, float4 joint)
        {
            int part = (int)(joint.w + .5);
            if (part > 0) position.y += _Travel[(int)((uint)(part - 1) % 4u)];
            return TransformObjectToWorld(position);
        }
        ENDHLSL
        // The nearest surface only: without this the seats, the floor and the far side would shine through.
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float3 position : POSITION, float4 joint : TEXCOORD1) : SV_POSITION { return TransformWorldToHClip(Place(position, joint)); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                half body : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float4 joint : TEXCOORD1)
            {
                Varyings o;
                o.world = Place(position, joint);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.body = color.a;   // 1 on paint, 0 on glass, trim and wheels
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal), eye = normalize(_WorldSpaceCameraPos - i.world);
                float edge = 1 - abs(dot(n, eye));
                edge *= edge;
                float3 c = _Tint.rgb * (.72 + .28 * saturate(n.y));
                return half4(SRGBToLinear(lerp(c, float3(.88,1,1), edge)), lerp(_Fade.x * lerp(.3, 1.15, i.body), _Fade.y, edge));
            }
            ENDHLSL
        }
    }
}
