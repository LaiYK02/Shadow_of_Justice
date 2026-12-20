Shader "Shadow of Justice/Rain"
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
            struct Drop { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fade:TEXCOORD1; };
            Drop vert(float4 vertex:POSITION, float2 uv:TEXCOORD0)
            {
                Drop o;
                o.pos=UnityObjectToClipPos(vertex);
                o.uv=uv;
                o.fade=smoothstep(.85,3,o.pos.w)*(1-smoothstep(10,18,o.pos.w));
                return o;
            }
            half4 frag(Drop i):SV_Target
            {
                half2 edge=1-abs(i.uv*2-1);
                return half4(.64,.79,.96,.53*i.fade*edge.x*edge.y);
            }
            ENDHLSL
        }
    }
}
