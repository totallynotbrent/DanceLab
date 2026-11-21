// lab-local chromatic aberration pass, matching the game's decoded shader law:
// d = dot(centeredUv, centeredUv); r = max(d*0.5 - Parameter.w, 0) * -Parameter.z;
// per-channel sample uv += offsetXY(=packed redOffset.xy*0.01 etc) * r.
Shader "dancelab/lab_chroma"
{
    Properties
    {
        _MainTex ("Base", 2D) = "" {}
        _OffsetColorX ("R,G,B x offsets", Vector) = (0,0,0,0)
        _OffsetColorY ("R,G,B y offsets", Vector) = (0,0,0,0)
        _Parameter ("x=w threshold, z=-amount, w=clip", Vector) = (0,0,0,0)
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
            float4 _OffsetColorX;
            float4 _OffsetColorY;
            float4 _Parameter;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 duv = i.uv - 0.5;
                float d = dot(duv, duv);
                float r = max(d * 0.5 - _Parameter.x, 0.0) * -_Parameter.z;
                float2 orb = float2(_OffsetColorX.x, _OffsetColorY.x) * r;
                float2 ogb = float2(_OffsetColorX.y, _OffsetColorY.y) * r;
                float2 obb = float2(_OffsetColorX.z, _OffsetColorY.z) * r;
                float cr = tex2D(_MainTex, i.uv + orb).r;
                float cg = tex2D(_MainTex, i.uv + ogb).g;
                float cb = tex2D(_MainTex, i.uv + obb).b;
                float a = tex2D(_MainTex, i.uv).a;
                return float4(cr, cg, cb, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
