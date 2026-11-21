// lab-local bloom pass set, rebuilt from the decoded game laws
// (umadump/out/uv2_hdr_rich_bloom_chain_decode.md sec 3 + postbloom_composite_pass0_math.md):
// base pyramid level = src/4; blits threshold -> neutral 9-tap -> blurH -> blurV;
// threshold = hard knee max(avg4-thr,0)*intensity per channel (no karis);
// blur taps at offsets (0,+-1,+-2,+-3,+-5) px with step blur*2^-9 (aspect-corrected),
// weights 0.225/0.15/0.11/0.075/0.0525 by distance (sum 1);
// composite = src + bloom (add) or screen(src,bloom) per blend mode; dimmer pinned 1.
Shader "dancelab/lab_bloom"
{
    Properties
    {
        _MainTex ("Base", 2D) = "" {}
        _BloomTex ("Bloom", 2D) = "" {}
        _Threshold ("threshold", Float) = 0.15
        _Intensity ("intensity", Float) = 0.7
        _BlurSize ("blur size", Float) = 4
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass // 0: threshold downsample src -> quarter res, hard knee on 4-tap avg
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _Threshold; float _Intensity;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 ts = _MainTex_TexelSize.xy * 0.5;
                float3 c = tex2D(_MainTex, i.uv + float2( ts.x,  ts.y)).rgb
                         + tex2D(_MainTex, i.uv + float2(-ts.x,  ts.y)).rgb
                         + tex2D(_MainTex, i.uv + float2( ts.x, -ts.y)).rgb
                         + tex2D(_MainTex, i.uv + float2(-ts.x, -ts.y)).rgb;
                c *= 0.25;
                c = max(c - _Threshold, 0.0) * _Intensity;
                return float4(c, 1);
            }
            ENDCG
        }
        Pass // 1: neutral 9-tap downsample at the pyramid level (decoded weights, sum 1)
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 c = tex2D(_MainTex, i.uv).rgb * 0.15;
                c += (tex2D(_MainTex, i.uv + float2( t.x, 0)).rgb + tex2D(_MainTex, i.uv - float2( t.x, 0)).rgb) * 0.225;
                c += (tex2D(_MainTex, i.uv + float2(0,  t.y)).rgb + tex2D(_MainTex, i.uv - float2(0,  t.y)).rgb) * 0.15;
                c += (tex2D(_MainTex, i.uv + float2( t.x,  t.y)).rgb + tex2D(_MainTex, i.uv - float2(-t.x, -t.y)).rgb) * 0.11;
                c += (tex2D(_MainTex, i.uv + float2(-t.x,  t.y)).rgb + tex2D(_MainTex, i.uv + float2( t.x, -t.y)).rgb) * 0.0525;
                return float4(c, 1);
            }
            ENDCG
        }
        Pass // 2: horizontal blur, taps at (0,+-1,+-2,+-3,+-5) px, step = blur*2^-9/aspect
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _BlurSize;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                // decoded: offsets (0,+-1,+-2,+-3,+-5) texels of the blurred level,
                // scaled by blur*2^-9 (horizontally aspect corrected)
                float2 o = float2(_MainTex_TexelSize.x, 0) * (_BlurSize * 0.001953125);
                float3 c = tex2D(_MainTex, i.uv).rgb * 0.225;
                c += (tex2D(_MainTex, i.uv + o*1).rgb + tex2D(_MainTex, i.uv - o*1).rgb) * 0.15;
                c += (tex2D(_MainTex, i.uv + o*2).rgb + tex2D(_MainTex, i.uv - o*2).rgb) * 0.11;
                c += (tex2D(_MainTex, i.uv + o*3).rgb + tex2D(_MainTex, i.uv - o*3).rgb) * 0.075;
                c += (tex2D(_MainTex, i.uv + o*5).rgb + tex2D(_MainTex, i.uv - o*5).rgb) * 0.0525;
                return float4(c, 1);
            }
            ENDCG
        }
        Pass // 3: vertical blur, same law on y
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _BlurSize;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 o = float2(0, _MainTex_TexelSize.y) * (_BlurSize * 0.001953125);
                float3 c = tex2D(_MainTex, i.uv).rgb * 0.225;
                c += (tex2D(_MainTex, i.uv + o*1).rgb + tex2D(_MainTex, i.uv - o*1).rgb) * 0.15;
                c += (tex2D(_MainTex, i.uv + o*2).rgb + tex2D(_MainTex, i.uv - o*2).rgb) * 0.11;
                c += (tex2D(_MainTex, i.uv + o*3).rgb + tex2D(_MainTex, i.uv - o*3).rgb) * 0.075;
                c += (tex2D(_MainTex, i.uv + o*5).rgb + tex2D(_MainTex, i.uv - o*5).rgb) * 0.0525;
                return float4(c, 1);
            }
            ENDCG
        }
        Pass // 4: composite add — decoded DofBloom ADD law out = base + bloom*coc, coc fitted to 1 on the static cam
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; sampler2D _BloomTex;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 src = tex2D(_MainTex, i.uv).rgb;
                float3 bloom = tex2D(_BloomTex, i.uv).rgb;
                return float4(src * (1.0 + bloom), 1);
            }
            ENDCG
        }
        Pass // 5: composite soft-add (bmode 1) — decoded law src*(1+bloom-k), k=0, dimmer=1
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; sampler2D _BloomTex;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 src = tex2D(_MainTex, i.uv).rgb;
                float3 bloom = tex2D(_BloomTex, i.uv).rgb;
                return float4(src * (1.0 + bloom), 1);
            }
            ENDCG
        }
        Pass // 6: diffusion composite — decoded PostDiffusionBloom_Rich pass-0 core.
                 // A = src + diff*filmPower; C = screen(B^2, bloom); clamp vs B; dimmer pinned 1.
                 // gated on attr bit 0x20000 (IsEnableDiffusion); replaces the plain soft-add composite.
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; sampler2D _BloomTex; sampler2D _DiffuseTex;
            float _FilmPower;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 src = tex2D(_MainTex, i.uv).rgb;
                float3 diff = tex2D(_DiffuseTex, i.uv).rgb;
                float3 bloom = tex2D(_BloomTex, i.uv).rgb;
                float3 A = src + diff * _FilmPower;
                float3 B = A;
                float3 C = B * B * (2.0 - bloom) + bloom;
                C = max(C, 0.0);
                C = max(C, B);
                return float4(C, 1);
            }
            ENDCG
        }
    }
}
