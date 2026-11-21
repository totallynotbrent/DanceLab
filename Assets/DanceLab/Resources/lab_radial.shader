// lab-local radial blur, rebuilt from the decoded RadialBlur composite
// (umadump/out/uv2_radialblur_decoded.md).
// decoded weight table: centre .19, pairs .17 .15 .13 .11 .09 .07 .05 .03 .01
// (pair members carry half the pair weight, so the total sums to 1).
// the game computes the step from power and an area mask; the depth and rect
// mask variants depend on textures the static camera does not provide, so the
// rect mask is evaluated analytically from the authored areas.
//
// pair assignment inside one pair weight is an INTERPRETATION of the decode:
// the registration proves the nine pair weights and the centre weight, not which
// side of the pair carries which half.
Shader "dancelab/lab_radial"
{
    Properties
    {
        _MainTex ("Base", 2D) = "" {}
        _Center ("centre offset", Vector) = (0,0,0,0)
        _Dir ("ellipse direction", Vector) = (1,1,0,0)
        _RollDeg ("roll degrees", Float) = 0
        _StartArea ("start area", Float) = 0
        _EndArea ("end area", Float) = 1
        _Power ("power", Float) = 1
        _Iter ("iteration", Int) = 1
        _MoveType ("move type", Int) = 0
        _Aspect ("aspect", Float) = 1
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

            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float2 _Center, _Dir; float _RollDeg, _StartArea, _EndArea, _Power, _Aspect;
            int _Iter, _MoveType;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 d = (i.uv - 0.5 - _Center) * float2(_Aspect, 1.0);
                float dist = length(d);
                float2 dir = _MoveType == 1
                    ? (dist > 1e-5 ? d / dist : float2(1.0, 0.0))
                    : normalize(_Dir + float2(1e-8, 1e-8));
                float rr = _RollDeg * 0.017453292;
                dir = float2(dir.x * cos(rr) - dir.y * sin(rr),
                             dir.x * sin(rr) + dir.y * cos(rr));

                float area_diff = max(_EndArea - _StartArea, 1e-4);
                float mask = saturate((dist - _StartArea) / area_diff);

                // decoded per-pair weights, halves assigned to each side
                float w[9];
                w[0] = 0.17; w[1] = 0.15; w[2] = 0.13; w[3] = 0.11; w[4] = 0.09;
                w[5] = 0.07; w[6] = 0.05; w[7] = 0.03; w[8] = 0.01;

                float step_len = abs(_Power) * 0.005859375 * _MainTex_TexelSize.z;
                float2 step = dir * step_len * mask;
                float4 center = tex2D(_MainTex, i.uv);
                float3 acc = center.rgb * 0.19;
                for (int k = 0; k < 9; k++)
                {
                    float2 o = step * (float)(k + 1);
                    float3 tap = tex2D(_MainTex, i.uv + o).rgb * 0.5
                              + tex2D(_MainTex, i.uv - o).rgb * 0.5;
                    acc += w[k] * tap;
                }
                return float4(acc, center.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
