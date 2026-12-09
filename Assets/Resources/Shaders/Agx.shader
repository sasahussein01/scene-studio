// AgX tone mapping (Troy Sobotka's curve, polynomial fit) with a punchy grade in front of it.
// Written as a full-screen pass so it runs in the built-in pipeline on the phone's GPU.
Shader "Hidden/SceneStudio/Agx"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Exposure;
            float _Punch;
            float _Vignette;
            float _Saturation;

            float3 AgxCurve(float3 x)
            {
                float3 x2 = x * x;
                float3 x4 = x2 * x2;
                return 15.5 * x4 * x2 - 40.14 * x4 * x + 31.96 * x4 - 6.868 * x2 * x + 0.4298 * x2 + 0.1191 * x - 0.00232;
            }

            float3 Agx(float3 v)
            {
                static const float3x3 to2020 = float3x3(
                    0.842479062253094, 0.0423282422610123, 0.0423756549057051,
                    0.0784335999999992, 0.878468636469772, 0.0784336,
                    0.0792237451477643, 0.0791661274605434, 0.879142973793104);
                static const float3x3 from2020 = float3x3(
                     1.19687900512017, -0.0528968517574562, -0.0529716355144438,
                    -0.0980208811401368, 1.15190312990417, -0.0980434501171241,
                    -0.0990297440797205, -0.0989611768448433, 1.15107367264116);
                static const float minEv = -12.47393;
                static const float maxEv = 4.026069;

                v = mul(to2020, v);
                v = clamp(log2(max(v, 1e-10)), minEv, maxEv);
                v = (v - minEv) / (maxEv - minEv);
                v = AgxCurve(v);
                v = mul(from2020, v);
                return max(v, 0.0);
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                // the project stays in gamma colour space so the shader cache stays warm; the frame is
                // linearised here, graded and tone mapped, then written back as display values
                float3 c = tex2D(_MainTex, i.uv).rgb;
                c = (c <= 0.04045) ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4);
                c *= _Exposure;

                // punchy: a little extra separation and colour before the curve, which is what makes
                // the default AgX look flat on a phone screen
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = lerp(l.xxx, c, 1.0 + 0.35 * _Punch * _Saturation);
                c *= 1.0 + 0.15 * _Punch;
                c = max(c, 0.0);

                c = Agx(c);

                float2 d = i.uv - 0.5;
                c *= saturate(1.0 - _Vignette * dot(d, d) * 2.2);

                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
