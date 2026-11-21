// lab-local lens distortion, rebuilt from the divergence-audit's screen-space
// warp recipe: r2 = dot(uv-center, uv-center), uv += uv * r2 * intensity,
// with the authored scale compensation applied to the sampled coordinate.
Shader "dancelab/lab_lensd"
{
    Properties
    {
        _MainTex ("Base", 2D) = "" {}
        _Intensity ("Intensity", Float) = 0
        _Center ("Center", Vector) = (0.5, 0.5, 0, 0)
        _Scale ("Scale", Vector) = (1, 1, 0, 0)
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
            float _K;
            float4 _Center;
            float4 _Scale;
            float4 _Axis;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 d = i.uv - _Center.xy;
                float r2 = dot(d, d);
                // the game's pass publishes the tangent of the half angle, so the
                // warp strength is that tangent rather than the raw authored value.
                float2 uv = _Center.xy + d * (1.0 + _K * r2) * _Axis.xy;
                uv = _Center.xy + (uv - _Center.xy) * _Scale.xy;
                return tex2D(_MainTex, uv);
            }
            ENDCG
        }
    }
    Fallback Off
}
