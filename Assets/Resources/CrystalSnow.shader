Shader "Frostline/CrystalSnow" {
    SubShader {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _SnowMotion;
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half alpha:COLOR; };
            Out vert(appdata_full v) {
                Out o;
                float4 seed=v.texcoord1;
                float3 span=float3(40,22,40);
                float3 center=unity_ObjectToWorld._m03_m13_m23;
                float3 wind=float3(_SnowMotion.x+sin(_SnowMotion.z+seed.w),-_SnowMotion.y,0);
                float3 p=center+(frac(v.vertex.xyz+(wind-center)/span)-.5)*span;
                float3 eye=mul(UNITY_MATRIX_V,float4(p,1)).xyz;
                o.uv=v.texcoord.xy*2-1;
                eye.xy+=o.uv*seed.y*float2(.65,.88);
                o.pos=mul(UNITY_MATRIX_P,float4(eye,1));
                o.alpha=smoothstep(.8,2.8,-eye.z)*(1-smoothstep(12,23,-eye.z))*.84;
                return o;
            }
            fixed4 frag(Out i):SV_Target {
                return fixed4(.95,.985,1,i.alpha*(1-smoothstep(.23,1,length(i.uv))));
            }
            ENDCG
        }
    }
}
