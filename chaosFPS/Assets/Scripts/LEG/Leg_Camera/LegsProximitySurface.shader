Shader "Custom/LegsProximitySurface"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            ZWrite On

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _LegsRevealOriginRadius;
            float _LegsRevealBrightness;

            struct Varyings
            {
                float4 clipPosition : SV_POSITION;
                float3 worldPosition : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.clipPosition = UnityObjectToClipPos(input.vertex);
                output.worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.worldNormal = UnityObjectToWorldNormal(input.normal);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 toPlayer = _LegsRevealOriginRadius.xyz - input.worldPosition;
                float distanceToPlayer = length(toPlayer);
                float radius = _LegsRevealOriginRadius.w;
                clip(radius - distanceToPlayer);
                float fade = 1.0 - smoothstep(radius * 0.18, radius, distanceToPlayer);
                float3 direction = toPlayer / max(distanceToPlayer, 0.001);
                float facing = saturate(dot(normalize(input.worldNormal), direction));
                float gray = _LegsRevealBrightness * fade * lerp(0.35, 1.0, facing);
                return fixed4(gray, gray, gray, 1.0);
            }
            ENDCG
        }
    }
}
