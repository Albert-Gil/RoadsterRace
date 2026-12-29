// The roadster: paint, glass, chrome, rubber and lamps from one mesh (Runtime/Vehicles/CarMesh.cs). Real reflections of a
// drawn sky, then the same exposure and grade as the circuit.
Shader "RoadsterRace/Car"
{
    Properties
    {
        // Vectors, not colours: linear light.
        _Paint ("Paint", Vector) = (.42,.45,.48,1)
        _Finish ("Paint: metal, roughness, clear coat", Vector) = (.5,.23,1,0)
        _Spin ("Wheel angles", Vector) = (0,0,0,0)
        _Travel ("Wheel travel", Vector) = (0,0,0,0)
        _Lean ("Pitch, roll, dip, steering", Vector) = (0,0,0,0)
        _Brake ("Brake lamp", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Paint, _Finish, _Spin, _Travel, _Lean;
            float _Brake;
        CBUFFER_END
        float3 About(float3 v, float3 axis, float angle)
        {
            float s, c; sincos(angle, s, c);
            return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1 - c);
        }
        // Wheels turn, steer and follow the ground; brakes steer and never turn; the body leans on its springs.
        void Move(inout float3 position, inout float3 normal, float4 joint)
        {
            int part = (int)(joint.w + .5);
            if (part > 0)
            {
                int wheel = (int)((uint)(part - 1) % 4u);
                float3 p = position - joint.xyz;
                if (part < 5) { p = About(p, float3(1,0,0), _Spin[wheel]); normal = About(normal, float3(1,0,0), _Spin[wheel]); }
                if (wheel < 2) { p = About(p, float3(0,1,0), _Lean.w); normal = About(normal, float3(0,1,0), _Lean.w); }
                position = p + joint.xyz + float3(0,_Travel[wheel],0);
                return;
            }
            float3 pivot = float3(0,.35,0);
            position = About(About(position - pivot, float3(0,0,1), _Lean.y), float3(1,0,0), _Lean.x) + pivot - float3(0,_Lean.z,0);
            normal = About(About(normal, float3(0,0,1), _Lean.y), float3(1,0,0), _Lean.x);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            // The ghost car (Ghost.shader) is never drawn over a real car.
            Stencil { Ref 8 WriteMask 8 Comp Always Pass Replace }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Assets/RoadsterRace/Art/Venues/VenueLight.hlsl"
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                half4 look : TEXCOORD2;
                half4 color : COLOR0;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float4 look : TEXCOORD0, float4 joint : TEXCOORD1)
            {
                Varyings o;
                Move(position, normal, joint);
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.look = look;
                o.color = color;
                return o;
            }
            // most: bare metal in full sun would lose its shape in one white area. Full precision: an iPhone rounds a half
            // so coarsely near 1 that a sharp highlight would break up.
            half Highlight(float3 n, float3 h, half toHalf, half rough, half most)
            {
                float r2 = max(rough * rough, .002), r4 = r2 * r2, nh = saturate(dot(n,h));
                float d = nh * nh * (r4 - 1) + 1.00001;
                return min(r4 / (d * d * max(.1, toHalf * toHalf) * (r2 * 4 + 2)), most);
            }
            // How much a surface mirrors at this angle (Karis' fit).
            half3 Mirror(half3 front, half rough, half facing)
            {
                half4 r = rough * half4(-1,-.0275,-.572,.022) + half4(1,.0425,1.04,-.04);
                half a = min(r.x * r.x, exp2(-9.28 * facing)) * r.x + r.y;
                return front * (-1.04 * a + r.z) + 1.04 * a + r.w;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal), eye = normalize(_WorldSpaceCameraPos - i.world), sun = GetMainLight().direction;
                half isPaint = i.color.a;
                half3 base = i.color.rgb * lerp(half3(1,1,1), _Paint.rgb, isPaint);
                half metal = lerp(i.look.x, _Finish.x, isPaint), rough = lerp(i.look.y, _Finish.y, isPaint), coat = lerp(i.look.z, _Finish.z, isPaint);
                // Only glass is this smooth. Light goes through it, so little comes back from inside.
                base *= lerp(smoothstep(.065, .12, i.look.y) * .7 + .3, 1, isPaint);
                // Small sharp highlights would flicker at this resolution: widen them where the surface turns quickly.
                float3 dx = ddx(n), dy = ddy(n);
                half spread = min(.18, .5 * (dot(dx,dx) + dot(dy,dy)));
                rough = sqrt(saturate(rough * rough + spread));
                half coatRough = sqrt(.012 + spread);

                half seen = SunSeen(i.world);
                // The circuit is lit in display values. These are the same levels in linear light.
                half3 above = pow(abs(_VenueSky.rgb), 2.2), below = pow(abs(_VenueGround.rgb), 2.2);
                half3 sunlight = (pow(abs(_VenueSky.rgb + _VenueSun.rgb), 2.2) - above) * lerp(_VenueSun.w * _VenueSun.w, 1, seen);
                half3 ambient = lerp(below, above, n.y * .5 + .5) * 1.45;
                float3 h = normalize(sun + eye), r = reflect(-eye, n);
                half nl = saturate(dot(n,sun)), nv = saturate(dot(n,eye)), lh = saturate(dot(sun,h));
                // Low on the car the sky is hidden by the car itself and by the road.
                half open = saturate(.28 + n.y * .42 + .45 * saturate(r.y + .4));

                // Rough trim scatters its sheen: at full strength the black vents look beige in the sun.
                half sheen = .04 * (1 - rough) * (1 - rough);
                half3 mirror = lerp(half3(sheen,sheen,sheen), base, metal);
                half3 c = base * (1 - metal) * (ambient + sunlight * nl)
                    + sunlight * nl * mirror * Highlight(n, h, lh, rough, lerp(6, .45, metal))
                    + SkyIn(r, i.world, rough) * Mirror(mirror, rough, nv) * open;
                if (coat > 0)
                {
                    half bend = pow(saturate(1 - nv), 5), over = (.04 + .96 * bend) * coat;
                    // From above, the camera itself stands where the coat would mirror the brightest sky.
                    c = c * (1 - over) + SkyIn(r, i.world, coatRough) * over * open * lerp(1, .45, smoothstep(.75, .98, r.y)) + sunlight * nl * coat * .04 * Highlight(n, h, lh, coatRough, 14);
                }
                half lamp = i.look.w >= 0 ? i.look.w : lerp(-i.look.w, 3.4, _Brake);
                c += i.color.rgb * lamp * (1 - isPaint);
                return half4(SRGBToLinear(Grade(c)) * Air(i.world, i.position.xy), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Depth
            float3 _LightDirection;
            float4 Cast(float3 position : POSITION, float3 normal : NORMAL, float4 joint : TEXCOORD1) : SV_POSITION
            {
                Move(position, normal, joint);
                return TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(position), TransformObjectToWorldNormal(normal), _LightDirection));
            }
            half4 Depth() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
