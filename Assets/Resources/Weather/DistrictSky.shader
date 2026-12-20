Shader "Shadow of Justice/District Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _SunDir, _Weather, _Bolt;
            float _Clock;
            struct Sky { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Sky vert(float4 vertex : POSITION)
            {
                Sky o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ray = vertex.xyz;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx + 33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 frag(Sky i) : SV_Target
            {
                float3 d=normalize(i.ray);
                float day=_Weather.x, rain=_Weather.y, flash=_Weather.z, dusk=_Weather.w;
                float h=saturate(d.y);
                float3 top=lerp(float3(.005,.012,.045),float3(.07,.32,.78),day);
                float3 horizon=lerp(float3(.048,.085,.16),float3(.78,.89,1),day);
                float sun=dot(d,_SunDir.xyz);
                horizon=lerp(horizon,float3(1,.32,.095),dusk*(.48+.51*sun));
                float3 sky=lerp(horizon,top,sqrt(saturate(h*1.55)));
                float2 star=d.xz/(1.05+h)*420;
                float stars=step(.995,hash(floor(star)))*(1-smoothstep(.03,.23,length(frac(star)-.5)));
                sky+=stars*(1-day)*smoothstep(.03,.35,h);
                sky+=float3(1,.74,.38)*(pow(saturate(sun),52)*.55+smoothstep(.99935,.99965,sun)*3);
                sky+=float3(.55,.72,1)*(pow(saturate(-sun),110)*.16+smoothstep(.99945,.9997,-sun));
                float2 uv=d.xz/(h+.14)*2.2+float2(_Clock*.014,0);
                float n=.56*noise(uv)+.28*noise(uv*2.13)+.12*noise(uv*4.37)+.04*noise(uv*9.19);
                float cloud=smoothstep(.53-rain*.54,.79-rain*.56,n);
                float3 overcast=lerp(float3(.016,.025,.058),float3(.25,.32,.41),day);
                sky=lerp(sky,overcast,rain*.88);
                sky=lerp(sky,lerp(float3(.05,.085,.16),float3(.94,.97,1),day)*
                    (.64+.42*n)*(1-.65*rain),cloud*smoothstep(0,.13,h));
                if (flash>0)
                {
                    float2 side=float2(_Bolt.y,-_Bolt.x);
                    float shift=noise(float2(h*25,_Bolt.z))*.052+noise(float2(h*103,_Bolt.z))*.015;
                    float lateral=abs(dot(d.xz,side)+shift-.034+.09*h);
                    float bolt=(1-smoothstep(.0006,.003,lateral))*step(.1,dot(d.xz,_Bolt.xy))*
                        smoothstep(0,.12,h)*(1-smoothstep(.47,.77,h));
                    sky+=float3(.55,.68,1)*flash*(.13+.85*n*n+3*bolt);
                }
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
