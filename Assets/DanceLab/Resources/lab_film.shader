// lab-local post-film overlay, rebuilt from the decoded Rich_PostBlit listings
// (umadump/out/uv2_film_all_modes_formulas.md, uv2_film_mode_bodies_decoded.md).
// the backdrop C is the incoming composited frame (bloom is already merged by
// the runtime before this pass); the game also folds depth texture and bloom
// into C, which the static camera cannot reproduce faithfully because the
// camera never focuses on the performers.
//
// decoded mode equations (DT = 1 on the static camera, dimmer = 1):
//   1 LERP           out = C + G.a*DP*(G - C)
//   2 ADD            out = C + sat(G.rgb*DP*G.a)
//   3 MUL            out = C + DP*(C*G - C)
//   4 VIGNETTE_LERP  out = C + mask*DP*(c0 - C)
//   5 VIGNETTE_ADD   out = C + sat(mask*DP*c0.rgb)
//   6 VIGNETTE_MUL   out = C*(1 + mask*DP*(c0 - 1))
//   7 MONOCHROME     out = C + c0.a*(lum*c0.rgb - C), lum = dot(C,1/3)*DP
//   8/9 screen-blend listings are garbled in the decrypt: emitted as passthrough.
//
// analytic vignette mask (decoded verbatim):
//   q      = warp rotated by roll with aspect correction, scaled, offset
//   d2     = saturate(dp2(q) * radius)
//   num    = soft > 0 ? (0.0001 - d2) : d2
//   denom  = d2 + soft - soft*d2
//   r      = num / denom
//   mask   = lerp(r, (1 - r) - r, inverse)
//
// the gradient layer G is the bilinear read of c0..c3 over the warped coordinate.
Shader "dancelab/lab_film"
{
    Properties
    {
        _MainTex ("Base", 2D) = "" {}
        _Mode ("mode", Int) = 0
        _FilmPower ("film power", Float) = 1
        _DepthPower ("depth power", Float) = 1
        _DepthClip ("depth clip", Float) = 1
        _Roll ("sin roll, cos roll, aspect, 1", Vector) = (0,1,1,1)
        _Scale ("inv scale x, inv scale y", Vector) = (1,1,0,0)
        _Offset ("offset x, offset y", Vector) = (0,0,0,0)
        _Color0 ("color0", Color) = (1,1,1,1)
        _Color1 ("color1", Color) = (1,1,1,1)
        _Color2 ("color2", Color) = (1,1,1,1)
        _Color3 ("color3", Color) = (1,1,1,1)
        _ColorBlendFactor ("colour blend factor", Float) = 0
        _Inverse ("inverse vignette", Int) = 0
        _Radius ("vignette radius", Float) = 1
        _Soft ("vignette softness", Float) = 0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            int _Mode; float _FilmPower, _DepthPower, _DepthClip, _ColorBlendFactor;
            float4 _Roll, _Scale, _Offset;
            float4 _Color0, _Color1, _Color2, _Color3;
            int _Inverse; float _Radius, _Soft;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o;
            }

            // decoded warp: centre, rotate by roll with aspect, unscale, recentre, offset
            float2 warp(float2 uv)
            {
                float2 c = uv - 0.5;
                float2 r = float2(c.x * _Roll.y - c.y * _Roll.x,
                                 c.x * _Roll.x + c.y * _Roll.y);
                r.x *= _Roll.z;
                r /= max(_Scale.xy, 1e-4);
                return r + 0.5 + _Offset.xy;
            }

            float4 gradient_color(float2 uv)
            {
                float4 g0 = lerp(_Color0, _Color1, uv.x);
                float4 g1 = lerp(_Color2, _Color3, uv.x);
                return lerp(g0, g1, uv.y);
            }

            float vignette_mask(float2 w)
            {
                float2 q = (w - 0.5) * float2(_Roll.z, 1.0);
                float d2 = saturate(dot(q, q) * _Radius);
                float num = _Soft > 0.0 ? (0.0001 - d2) : d2;
                float den = d2 + _Soft - _Soft * d2;
                float r = num / max(den, 1e-6);
                return _Inverse ? ((1.0 - r) - r) : r;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 C = tex2D(_MainTex, i.uv);
                if (_Mode == 0) return C;
                float2 w = warp(i.uv);
                float DP = _DepthPower;
                if (_Mode == 4 || _Mode == 5 || _Mode == 6)
                {
                    float mask = vignette_mask(w);
                    if (_Mode == 5) return float4(C.rgb + saturate(mask * DP * _Color0.rgb), C.a);
                    if (_Mode == 4) return float4(C.rgb + mask * DP * (_Color0.rgb - C.rgb), C.a);
                    return float4(C.rgb * (1.0 + mask * DP * (_Color0.rgb - 1.0)), C.a);
                }
                float4 G = gradient_color(saturate(w));
                if (_Mode == 1) return float4(C.rgb + G.a * DP * (G.rgb - C.rgb), C.a);
                if (_Mode == 2) return float4(C.rgb + saturate(G.rgb * DP * G.a), C.a);
                if (_Mode == 3) return float4(C.rgb + DP * (C.rgb * G.rgb - C.rgb), C.a);
                if (_Mode == 7)
                {
                    float lum = dot(C.rgb, 1.0 / 3.0) * DP;
                    return float4(C.rgb + _Color0.a * (lum * _Color0.rgb - C.rgb), C.a);
                }
                return C;
            }
            ENDCG
        }
    }
    Fallback Off
}
