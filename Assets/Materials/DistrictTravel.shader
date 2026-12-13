Shader "UI/Seri Sentosa Travel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Map", 2D) = "white" {}
        _Portrait ("Player", 2D) = "white" {}
        _Locked ("Locked districts", Vector) = (0,0,0,0)
        _Focus ("Hovered district", Vector) = (0,0,0,0)
        _Pin ("Player location", Vector) = (0,0,0,0)
        _Clock ("Unscaled seconds", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Data { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex, _Portrait;
            float4 _Locked, _Focus, _Pin;
            float _Clock;
            Data vert(appdata_full v)
            {
                Data o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }

            // Soft edges follow the clusters of buildings, leaving the roads in colour.
            float patchWeight(float2 p, float2 centre, float2 halfSize)
            {
                float2 d = (p - centre) / halfSize;
                return 1 - smoothstep(.78, 1.22, dot(d,d));
            }

            fixed4 frag(Data i) : SV_Target
            {
                float2 p = float2(i.uv.x, 1-i.uv.y);
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float central = max(patchWeight(p, float2(.225,.31), float2(.214,.164)),
                                    patchWeight(p, float2(.282,.20), float2(.096,.15)));
                float old = max(patchWeight(p, float2(.442,.774), float2(.19,.175)),
                                patchWeight(p, float2(.485,.69), float2(.15,.137)));
                old = max(old,patchWeight(p,float2(.322,.80),float2(.069,.108)));
                old = max(old,patchWeight(p,float2(.524,.85),float2(.075,.085)));
                float port = max(patchWeight(p, float2(.748,.295), float2(.184,.155)),
                                 patchWeight(p, float2(.892,.42), float2(.102,.076)));
                port = max(port, patchWeight(p,float2(.857,.183),float2(.042,.115)));
                // Keep the turquoise water around the pier visible even when the port is locked.
                float sea = smoothstep(.02,.10,min(c.g,c.b)-c.r) * (1-smoothstep(.003,.025,c.r));
                port *= 1-sea;
                float3 weights = float3(central,old,port);
                float grey = dot(c, float3(.213,.715,.072));
                c = lerp(c, grey * float3(.72,.77,.82), saturate(dot(weights,_Locked.xyz)));
                float focus = saturate(dot(weights, _Focus.xyz));
                c *= 1 - .38 * saturate(_Focus.x+_Focus.y+_Focus.z) * (1-focus);
                c += focus * (.18*c + float3(.035,.06,.055));

                // Short, staggered ripples in open water.
                if (p.x > .84 && p.y > .54)
                {
                    float2 grid = p * float2(10,16);
                    float seed = dot(floor(grid), float2(7.73,4.24));
                    float t = _Clock * 1.7 + seed;
                    float2 q = frac(grid) - .5 - float2(.22*sin(t), .2*cos(seed));
                    float ripple = saturate(1-abs(q.y)*45) * saturate(1-abs(q.x)*5);
                    c += sea * ripple * pow(saturate(sin(t)), 3) * .5;
                }

                // Draw directly in map coordinates so the portrait never intercepts clicks.
                float2 pos = (p - _Pin.xy) * float2(1424,801);
                pos.y += 4*sin(_Clock*2.7);
                float radius = length(pos);
                float3 gold = float3(1,.7,.065);
                float3 navy = float3(.008,.017,.033);
                float arrow = max(abs(pos.x)*1.32 + pos.y - 65, 40-pos.y);
                c = lerp(c,navy,1-smoothstep(1,3,arrow));
                c = lerp(c,gold,1-smoothstep(-1,1,arrow));
                c = lerp(c,navy,1-smoothstep(43,45,radius));
                c = lerp(c,gold,1-smoothstep(40,42,radius));
                if (radius < 37)
                {
                    float3 avatar = tex2D(_Portrait, float2(.5,.54)+pos*float2(.01,-.01)).rgb;
                    c = lerp(c,avatar,1-smoothstep(35,37,radius));
                }
                return fixed4(c,1)*i.color;
            }
            ENDCG
        }
    }
}
