// The drawn line in its pace colours, with its outline, in one draw. The width is in screen points at any zoom.
Shader "RoadsterRace/Route"
{
    Properties
    {
        _Width ("Half line, half outline (points), points to clip height", Vector) = (5,7,.002,0)
        _Fade ("Opacity of line and outline, metres toward the camera", Vector) = (1,.7,0,0)
    }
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
            CBUFFER_START(UnityPerMaterial)
                float4 _Width, _Fade;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                noperspective float2 points : TEXCOORD0;
                half4 color : COLOR0;
            };
            float4 Clip(float3 p)
            {
                float3 world = TransformObjectToWorld(p);
                return TransformWorldToHClip(world + normalize(_WorldSpaceCameraPos - world) * _Fade.z);
            }
            // side: -1 or 1 across the line; end: -1 or 1 beyond the first or last point, where the round caps are.
            Varyings Vert(float3 position : POSITION, float3 before : NORMAL, half4 color : COLOR, float2 edge : TEXCOORD0, float3 after : TEXCOORD1)
            {
                Varyings o;
                float4 at = Clip(position), a = Clip(before), b = Clip(after);
                float2 wide = float2(_ScreenParams.x / _ScreenParams.y, 1);
                float2 p = at.xy / at.w * wide, into = p - a.xy / a.w * wide, out_ = b.xy / b.w * wide - p;
                into = dot(into,into) > 1e-12 ? normalize(into) : 0;
                out_ = dot(out_,out_) > 1e-12 ? normalize(out_) : 0;
                float2 along = into + out_;
                along = dot(along,along) > 1e-6 ? normalize(along) : (dot(into,into) > 0 ? into : float2(1,0));
                float2 across = float2(-along.y, along.x);
                float half_ = _Width.y + 1;
                float corner = dot(into,into) > 0 && dot(out_,out_) > 0 ? min(1.6, 1 / max(.3, dot(across, float2(-into.y, into.x)))) : 1;
                p += (across * edge.x * corner + along * edge.y) * half_ * _Width.z;
                o.position = float4(p / wide * at.w, at.zw);
                o.points = edge * half_;
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float d = length(i.points), blur = max(fwidth(d), .01);
                half line_ = saturate((_Width.x - d) / blur + .5) * _Fade.x, outline = saturate((_Width.y - d) / blur + .5) * _Fade.y;
                half3 c = SRGBToLinear(i.color.rgb), dark = SRGBToLinear(half3(.067,.094,.125));
                half under = outline * (1 - line_);
                return half4(c * line_ + dark * under, line_ + under) * i.color.a;
            }
            ENDHLSL
        }
    }
}
