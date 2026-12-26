Shader "Shadow of Justice/Portrait Floor"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Feet;
            struct Output { float4 position : SV_POSITION; float2 floorCoord : TEXCOORD0; };

            Output vert(float4 vertex : POSITION)
            {
                Output o;
                o.position = UnityObjectToClipPos(vertex);
                o.floorCoord = vertex.xy * 2;
                return o;
            }

            float contact(float2 p, float2 ankle)
            {
                float2 d = (p - ankle - float2(0, .06)) / float2(.115, .215);
                return 1 - smoothstep(.1, 1.4, length(d));
            }

            half4 frag(Output i) : SV_Target
            {
                float2 p = i.floorCoord;
                float r = length(p);
                float aa = max(fwidth(r), .002);
                float shadow = max(contact(p * .6, _Feet.xy), contact(p * .6, _Feet.zw));
                half3 graphite = lerp(half3(.009,.011,.017), half3(.031,.038,.052), r);
                graphite *= 1 - .92 * shadow;
                float band = 1 - smoothstep(.012, .012 + aa, abs(r - .89));
                half3 rim = half3(.115,.136,.18);
                return half4(lerp(graphite, rim, band), 1 - smoothstep(.915,1,r));
            }
            ENDHLSL
        }
    }
}
