// lab-local color-grade pass, following the decoded ColorCorrectionCurves
// contract used by the game's ColorCorrectionPass. _CurveTex packs the three
// channel luts into the rows of a 256x3 texture (row centers 0.166/0.5/0.833).
Shader "dancelab/lab_grade"
{
    Properties
    {
        _MainTex ("Base", 2D) = "" {}
        _CurveTex ("RGB Curves", 2D) = "white" {}
        _Saturation ("Saturation", Float) = 1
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
            sampler2D _CurveTex;
            float _Saturation;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 scene = tex2D(_MainTex, i.uv);
                float r = tex2D(_CurveTex, float2((scene.r * 255.0 + 0.5) / 256.0, 0.166667)).r;
                float g = tex2D(_CurveTex, float2((scene.g * 255.0 + 0.5) / 256.0, 0.5)).r;
                float b = tex2D(_CurveTex, float2((scene.b * 255.0 + 0.5) / 256.0, 0.833333)).r;
                float3 graded = float3(r, g, b);
                float luma = dot(graded, float3(0.212673, 0.715152, 0.072175));
                graded = luma + saturate(_Saturation) * (graded - luma);
                return float4(graded, scene.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
