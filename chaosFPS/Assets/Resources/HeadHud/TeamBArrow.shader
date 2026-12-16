Shader "Hidden/ChaosFPS/TeamBArrow"
{
    Properties
    {
        _MainTex("Arrow Atlas", 2D) = "white" {}
        _AccentColor("Screen-space Team Accent", Vector) = (1, 0.612, 0.318, 1)
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _AccentColor;

            fixed4 frag(v2f_img input) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, input.uv);
                half cyan = max(0, min(texel.g, texel.b) - texel.r);
                texel.rgb = lerp(texel.rgb, _AccentColor.rgb, smoothstep(0.04, 0.33, cyan));
                return texel;
            }
            ENDCG
        }
    }
}
