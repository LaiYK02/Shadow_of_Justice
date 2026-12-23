Shader "Shadow of Justice/Attack Warning"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Offset -1, -1
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings { float4 pos : SV_POSITION; half rim : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                float3 view = normalize(WorldSpaceViewDir(vertex));
                o.rim = 1 - saturate(dot(UnityObjectToWorldNormal(normal), view));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half intensity = .32 + .14 * sin(_Time.y * 24) + .65 * i.rim * i.rim;
                return half4(1, .018, .008, saturate(intensity));
            }
            ENDHLSL
        }
    }
}
