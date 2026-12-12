Shader "Frostline/SnowColor" {
    Properties { _WreckVisibility("Visibility", Range(0,1)) = 1 }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local __ RIDE_SNOW_SHADOWS
            #pragma multi_compile_local __ FROSTLINE_WRECK
            #include "UnityCG.cginc"
            float3 _AlpineTint, _AlpineKey;
            float _WreckVisibility;
            float4 _RideShadowBoxes[4];
            float3 _RideShadowU, _RideShadowV, _RideShadowL;
            sampler2D _RideShadowAtlas;
            float _RideShadowStrength;
            struct In {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Out {
                float4 pos : SV_POSITION;
                float4 world : TEXCOORD0;
                half3 color : COLOR0;
            };
            Out vert(In v) {
                UNITY_SETUP_INSTANCE_ID(v);
                Out o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world.xyz=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.world.w=length(WorldSpaceViewDir(v.vertex));
                float3 n=UnityObjectToWorldNormal(v.normal);
                half light=saturate(dot(n,_AlpineKey)*.64+.36);
                half3 dusk=half3(.51,.64,.76)+.085*n.y;
                o.color=v.color.rgb*lerp(dusk,half3(1.06,1.03,.99),light)*_AlpineTint;
                return o;
            }
            fixed4 frag(Out i) : SV_Target {
                #if defined(FROSTLINE_WRECK)
                clip(_WreckVisibility-frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711,.00584)))));
                #endif
                half3 color=i.color;
                #if defined(RIDE_SNOW_SHADOWS)
                float3 w=i.world.xyz;
                float2 plane=float2(dot(w,_RideShadowU),dot(w,_RideShadowV));
                float light=dot(w,_RideShadowL);
                half shade=0;
                [unroll] for(int j=0;j<4;j++) {
                    float4 b=_RideShadowBoxes[j];
                    float2 uv=(plane-b.xy)*b.w+.5;
                    if(b.w>0 && all(uv>.003) && all(uv<.997) && light<b.z+.2) {
                        #if UNITY_UV_STARTS_AT_TOP
                        uv.y=1-uv.y;
                        #endif
                        shade=max(shade,tex2Dlod(_RideShadowAtlas,float4((j+uv.x)*.25,uv.y,0,0)).r);
                    }
                }
                color*=1-shade*_RideShadowStrength*half3(.98,.78,.56);
                #endif
                float fog=saturate(i.world.w*unity_FogParams.z+unity_FogParams.w);
                return fixed4(lerp(unity_FogColor.rgb,color,fog),1);
            }
            ENDCG
        }
    }
}
