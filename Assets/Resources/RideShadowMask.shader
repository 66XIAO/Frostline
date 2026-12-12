Shader "Frostline/Ride silhouette mask"
{
    SubShader {
        Pass {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            BlendOp Max
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float3 _RideShadowU, _RideShadowV, _RideShadowL;
            float4 _RideCasterBox;
            struct Output { float4 position : SV_POSITION; float depth : TEXCOORD0; };
            Output vert(float4 vertex : POSITION)
            {
                float3 world = mul(unity_ObjectToWorld, vertex).xyz;
                float3 projected = float3(dot(world,_RideShadowU),dot(world,_RideShadowV),dot(world,_RideShadowL));
                float3 relative = (projected - _RideCasterBox.xyz) * _RideCasterBox.w;
                Output o;
                o.position = float4(relative.xy * 2, .5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.position.y *= -1;
                #endif
                o.depth = relative.z + .5;
                return o;
            }
            fixed4 frag(Output i) : SV_Target { return fixed4(1, saturate(i.depth), 0, 1); }
            ENDCG
        }
    }
}
