Shader "Shadow of Justice/Kick Sparks"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Spark { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Spark vert(float4 vertex:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR)
            {
                Spark o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv;
                o.color = color;
                return o;
            }

            half4 frag(Spark i):SV_Target
            {
                // Taper both ends of the stretched billboard around a bright core.
                half2 p = abs(i.uv * 2 - 1);
                half d = p.x + p.y;
                half core = 1 - smoothstep(.12, .45, d);
                half glow = 1 - smoothstep(.18, 1, d);
                half3 blue = half3(.03, .46, 1);
                return half4(lerp(blue, i.color.rgb, core), glow * i.color.a);
            }
            ENDHLSL
        }
    }
}
