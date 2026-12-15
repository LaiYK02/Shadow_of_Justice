Shader "Shadow of Justice/Combat Fog"
{
    Properties
    {
        _Shadow ("Deep fog", Color) = (0.25,0.27,0.29,1)
        _Light ("Silver mist", Color) = (0.91,0.92,0.93,1)
        _Speed ("Flow speed", Range(0,2)) = 0.65
        [HideInInspector] _Density ("Density", Float) = 0.47
        [HideInInspector] _PlayerPosition ("Player", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Shadow, _Light;
            float4 _PlayerPosition;
            float _Speed, _Density;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 field : TEXCOORD0;
                float height : TEXCOORD1;
                float visibility : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS);
                float3 normal = TransformObjectToWorldDir(float3(0,0,1));
                o.positionCS = TransformWorldToHClip(world);
                o.field = float2(dot(world, TransformObjectToWorldDir(float3(1,0,0))), world.y);
                o.height = positionOS.y + 0.5;
                // Do not cover the player if the orbit camera crosses the wall.
                float side = sign(dot(_PlayerPosition.xyz - world, normal));
                o.visibility = smoothstep(0.05, 0.8, side * dot(_WorldSpaceCameraPos - world, normal));
                return o;
            }

            float hash21(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031,0.1030,0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float mist(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash21(i), hash21(i+float2(1,0)), f.x),
                            lerp(hash21(i+float2(0,1)), hash21(i+1), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 p = input.field * float2(1.17, 0.66);
                float2 haze = input.field * float2(2.7,2.1) - float2(0.41,1.27)*t;
                float2 drift = float2(mist(p + float2(t*0.24,-t*0.49)),
                                      mist(p*1.43 - float2(t*0.21,t*0.72))) - 0.5;
                // Small eddies break up the larger rising plumes.
                float curl = mist(p*3.7 + drift*1.8 - float2(0.13,1.8)*t) - 0.5;
                p += 1.15*drift + float2(curl,-curl)*0.32;
                p.y -= t;
                float cloud = mist(p)*0.50 + mist(p*2.13 + t*0.28)*0.27
                            + mist(p*4.6 - drift)*0.15 + mist(p*9.3)*0.08;
                haze += drift + curl;
                float detail = 0.48*mist(haze) + 0.32*mist(haze*2.21 + drift)
                             + 0.20*mist(haze*5.8 + t) - 0.5;
                float veins = 1-smoothstep(0,0.16,abs(cloud + detail*.34 - 0.55));
                float brightness = saturate(0.025 + 0.65*cloud + 0.13*veins + 0.17*drift.y + 0.43*detail + 0.12*curl);
                float top = 1-smoothstep(0.65,1,input.height + 0.20*(0.5-cloud));
                float alpha = saturate(_Density + (cloud-0.5)*0.37 + (veins-0.4)*0.12);
                return half4(lerp(_Shadow.rgb,_Light.rgb,brightness),alpha*top*input.visibility);
            }
            ENDHLSL
        }
    }
}
