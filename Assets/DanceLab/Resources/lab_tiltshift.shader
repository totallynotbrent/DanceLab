// lab-local tilt shift, rebuilt from the decoded TiltShiftHdrLensBlur passes
// (umadump/out/uv2_tiltshift_decoded.md secs 4-6).
// pass index = quality*2 + (mode != 1): quality 0 writes the CoC mask,
// quality 1 blurs, mode 1 is planar and any other mode is radial.
//
// decoded laws:
//   d      = uv*2 + params.offset - 1
//   planar sdist = dot(params.dir, d),  blurPx = min(|sdist|*area, maxBlur)
//   radial r2 = dot(d,d),               blurPx = clamp(r2*area, 0, maxBlur)
//   early out below 0.01 px returns the centre sample
//   blur: centre sample plus 28 disc taps at icb*blurPx*texel, summed and
//         divided by 29
//   quality 2 (57 taps, two samples per disc point) is gated in the decode and
//         is emitted as the quality 1 pass here.
//
// the 28 icb values below are transcribed from the decode table in
// umadump/out/uv2_tiltshift_decoded.md sec 5.
Shader "dancelab/lab_tiltshift"
{
    Properties
    {
        _MainTex ("Base", 2D) = "" {}
        _Area ("blur area", Float) = 1
        _MaxBlur ("max blur pixels", Float) = 5
        _Offset ("offset x, offset y", Vector) = (0,0,0,0)
        _Roll ("roll degrees", Float) = 0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass // 0: planar circle of confusion mask
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Area, _Roll; float2 _Offset;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float rr = _Roll * 0.017453292;
                float2 dir = float2(sin(rr), cos(rr));
                float2 d = i.uv * 2.0 + _Offset - 1.0;
                float s = abs(dot(dir, d)) * _Area * 0.5;
                return float4(s, s, s, 1);
            }
            ENDCG
        }

        Pass // 1: radial circle of confusion mask
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Area; float2 _Offset;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 d = i.uv * 2.0 + _Offset - 1.0;
                float s = dot(d, d) * _Area * 0.5;
                return float4(s, s, s, 1);
            }
            ENDCG
        }

        Pass // 2: planar blur, quality 1
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _Area, _MaxBlur, _Roll; float2 _Offset;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float rr = _Roll * 0.017453292;
                float2 dir = float2(sin(rr), cos(rr));
                float2 d = i.uv * 2.0 + _Offset - 1.0;
                float blurPx = min(abs(dot(dir, d)) * _Area, _MaxBlur);
                float4 center = tex2D(_MainTex, i.uv);
                if (blurPx < 0.01) return center;
                float2 ts = _MainTex_TexelSize.xy * blurPx;
                float2 icb[28] = {
                    float2( 0.624630,  0.543370),
                    float2(-0.134140, -0.944880),
                    float2( 0.387720, -0.434750),
                    float2( 0.121260, -0.192820),
                    float2(-0.203880,  0.111330),
                    float2( 0.831140, -0.292180),
                    float2( 0.107590, -0.578390),
                    float2( 0.282850,  0.790360),
                    float2(-0.366220,  0.395160),
                    float2( 0.755910,  0.219160),
                    float2(-0.526100,  0.023860),
                    float2(-0.882160, -0.244710),
                    float2(-0.488880, -0.293300),
                    float2( 0.440140, -0.085580),
                    float2( 0.211790,  0.513730),
                    float2( 0.054830,  0.957010),
                    float2(-0.590010, -0.705090),
                    float2(-0.800650,  0.246310),
                    float2(-0.194240, -0.184020),
                    float2(-0.436670,  0.767510),
                    float2( 0.216660,  0.116020),
                    float2( 0.156960, -0.856000),
                    float2(-0.758210,  0.583630),
                    float2( 0.992840, -0.029040),
                    float2(-0.222340, -0.579070),
                    float2( 0.550520, -0.669840),
                    float2( 0.464310,  0.281150),
                    float2(-0.072140,  0.605540)
                };
                float4 acc = center;
                for (int k = 0; k < 28; k++) acc += tex2D(_MainTex, i.uv + icb[k] * ts);
                return float4(acc.rgb / 29.0, center.a);
            }
            ENDCG
        }

        Pass // 3: radial blur, quality 1
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _Area, _MaxBlur; float2 _Offset;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 d = i.uv * 2.0 + _Offset - 1.0;
                float blurPx = clamp(dot(d, d) * _Area, 0.0, _MaxBlur);
                float4 center = tex2D(_MainTex, i.uv);
                if (blurPx < 0.01) return center;
                float2 ts = _MainTex_TexelSize.xy * blurPx;
                float2 icb[28] = {
                    float2( 0.624630,  0.543370),
                    float2(-0.134140, -0.944880),
                    float2( 0.387720, -0.434750),
                    float2( 0.121260, -0.192820),
                    float2(-0.203880,  0.111330),
                    float2( 0.831140, -0.292180),
                    float2( 0.107590, -0.578390),
                    float2( 0.282850,  0.790360),
                    float2(-0.366220,  0.395160),
                    float2( 0.755910,  0.219160),
                    float2(-0.526100,  0.023860),
                    float2(-0.882160, -0.244710),
                    float2(-0.488880, -0.293300),
                    float2( 0.440140, -0.085580),
                    float2( 0.211790,  0.513730),
                    float2( 0.054830,  0.957010),
                    float2(-0.590010, -0.705090),
                    float2(-0.800650,  0.246310),
                    float2(-0.194240, -0.184020),
                    float2(-0.436670,  0.767510),
                    float2( 0.216660,  0.116020),
                    float2( 0.156960, -0.856000),
                    float2(-0.758210,  0.583630),
                    float2( 0.992840, -0.029040),
                    float2(-0.222340, -0.579070),
                    float2( 0.550520, -0.669840),
                    float2( 0.464310,  0.281150),
                    float2(-0.072140,  0.605540)
                };
                float4 acc = center;
                for (int k = 0; k < 28; k++) acc += tex2D(_MainTex, i.uv + icb[k] * ts);
                return float4(acc.rgb / 29.0, center.a);
            }
            ENDCG
        }

        Pass // 4: planar blur, quality 2, 57 samples
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _Area, _MaxBlur, _Roll; float2 _Offset;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float rr = _Roll * 0.017453292;
                float2 dir = float2(sin(rr), cos(rr));
                float2 d = i.uv * 2.0 + _Offset - 1.0;
                float blurPx = min(abs(dot(dir, d)) * _Area, _MaxBlur);
                float4 center = tex2D(_MainTex, i.uv);
                if (blurPx < 0.01) return center;
                float2 ts = _MainTex_TexelSize.xy * blurPx;
                float2 icb[28] = {
                    float2( 0.624630,  0.543370),
                    float2(-0.134140, -0.944880),
                    float2( 0.387720, -0.434750),
                    float2( 0.121260, -0.192820),
                    float2(-0.203880,  0.111330),
                    float2( 0.831140, -0.292180),
                    float2( 0.107590, -0.578390),
                    float2( 0.282850,  0.790360),
                    float2(-0.366220,  0.395160),
                    float2( 0.755910,  0.219160),
                    float2(-0.526100,  0.023860),
                    float2(-0.882160, -0.244710),
                    float2(-0.488880, -0.293300),
                    float2( 0.440140, -0.085580),
                    float2( 0.211790,  0.513730),
                    float2( 0.054830,  0.957010),
                    float2(-0.590010, -0.705090),
                    float2(-0.800650,  0.246310),
                    float2(-0.194240, -0.184020),
                    float2(-0.436670,  0.767510),
                    float2( 0.216660,  0.116020),
                    float2( 0.156960, -0.856000),
                    float2(-0.758210,  0.583630),
                    float2( 0.992840, -0.029040),
                    float2(-0.222340, -0.579070),
                    float2( 0.550520, -0.669840),
                    float2( 0.464310,  0.281150),
                    float2(-0.072140,  0.605540)
                };
                // decoded quality 2: the accumulator holds 29 centres plus one
                // mirrored sample per disc point, normalised by 57
                float4 acc = center * 29.0;
                for (int k = 0; k < 28; k++) acc += tex2D(_MainTex, i.uv - icb[k] * ts);
                return float4(acc.rgb / 57.0, center.a);
            }
            ENDCG
        }

        Pass // 5: radial blur, quality 2, 57 samples
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _Area, _MaxBlur; float2 _Offset;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 d = i.uv * 2.0 + _Offset - 1.0;
                float blurPx = clamp(dot(d, d) * _Area, 0.0, _MaxBlur);
                float4 center = tex2D(_MainTex, i.uv);
                if (blurPx < 0.01) return center;
                float2 ts = _MainTex_TexelSize.xy * blurPx;
                float2 icb[28] = {
                    float2( 0.624630,  0.543370),
                    float2(-0.134140, -0.944880),
                    float2( 0.387720, -0.434750),
                    float2( 0.121260, -0.192820),
                    float2(-0.203880,  0.111330),
                    float2( 0.831140, -0.292180),
                    float2( 0.107590, -0.578390),
                    float2( 0.282850,  0.790360),
                    float2(-0.366220,  0.395160),
                    float2( 0.755910,  0.219160),
                    float2(-0.526100,  0.023860),
                    float2(-0.882160, -0.244710),
                    float2(-0.488880, -0.293300),
                    float2( 0.440140, -0.085580),
                    float2( 0.211790,  0.513730),
                    float2( 0.054830,  0.957010),
                    float2(-0.590010, -0.705090),
                    float2(-0.800650,  0.246310),
                    float2(-0.194240, -0.184020),
                    float2(-0.436670,  0.767510),
                    float2( 0.216660,  0.116020),
                    float2( 0.156960, -0.856000),
                    float2(-0.758210,  0.583630),
                    float2( 0.992840, -0.029040),
                    float2(-0.222340, -0.579070),
                    float2( 0.550520, -0.669840),
                    float2( 0.464310,  0.281150),
                    float2(-0.072140,  0.605540)
                };
                float4 acc = center * 29.0;
                for (int k = 0; k < 28; k++) acc += tex2D(_MainTex, i.uv - icb[k] * ts);
                return float4(acc.rgb / 57.0, center.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
