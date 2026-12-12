Shader "Frostline/RideShadowMask" {
    SubShader {
        Pass {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float3 _RideShadowU, _RideShadowV;
            float4 _RideCasterBox;
            float4 vert(float4 vertex:POSITION):SV_POSITION {
                float3 p=mul(unity_ObjectToWorld,vertex).xyz;
                float2 uv=float2(dot(p,_RideShadowU),dot(p,_RideShadowV));
                return float4((uv-_RideCasterBox.xy)*(2*_RideCasterBox.w),.5,1);
            }
            fixed4 frag():SV_Target { return 1; }
            ENDCG
        }
    }
}
