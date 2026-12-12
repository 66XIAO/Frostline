Shader "Frostline/Alpine"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile_local _ RIDE_SNOW_SHADOWS
            #pragma target 3.0 RIDE_SNOW_SHADOWS
            #pragma multi_compile_local __ FROSTLINE_WRECK
            #include "UnityCG.cginc"
            #ifdef RIDE_SNOW_SHADOWS
            #include "RideShadowSampling.cginc"
            #endif
            half4 _AlpineTint;half3 _AlpineKey;float _HipOffset;
            half _WreckVisibility;
            struct Input { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output {
                float4 pos : SV_POSITION; fixed3 color : COLOR; UNITY_FOG_COORDS(0)
                #ifdef RIDE_SNOW_SHADOWS
                float3 lightSpace : TEXCOORD1;
                #endif
            };
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                // Shift the knees and hips into the turn while the boots stay planted.
                v.vertex.x += _HipOffset * smoothstep(.14, .88, v.vertex.y);
                o.pos = UnityObjectToClipPos(v.vertex);
                #ifdef RIDE_SNOW_SHADOWS
                float3 world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.lightSpace = float3(dot(world,_RideShadowU),dot(world,_RideShadowV),dot(world,_RideShadowL));
                #endif
                half light = saturate(dot(UnityObjectToWorldNormal(v.normal), _AlpineKey));
                o.color = v.color.rgb * _AlpineTint.rgb * lerp(half3(0.63,0.75,0.87), half3(1.02,1,0.95), light);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                #if defined(FROSTLINE_WRECK)
                // Ordered coverage preserves the original opaque lighting as the rubble clears.
                float threshold=frac(52.9829189*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                clip(_WreckVisibility-threshold);
                #endif
                fixed4 result = fixed4(i.color,1);
                #ifdef RIDE_SNOW_SHADOWS
                result.rgb *= SnowShadow(i.lightSpace);
                #endif
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
}
