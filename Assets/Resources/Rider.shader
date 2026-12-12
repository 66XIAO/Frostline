Shader "Frostline/Rider" {
    Properties {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader {
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Color;
            float3 _AlpineTint, _AlpineKey;
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 lighting:COLOR; };
            Out vert(appdata_base v) {
                Out o; o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);
                o.lighting.rgb=_AlpineTint*(.71+.31*dot(UnityObjectToWorldNormal(v.normal),_AlpineKey));
                o.lighting.a=saturate(length(WorldSpaceViewDir(v.vertex))*unity_FogParams.z+unity_FogParams.w);
                return o;
            }
            fixed4 frag(Out i):SV_Target {
                return fixed4(lerp(unity_FogColor.rgb,tex2D(_MainTex,i.uv).rgb*_Color.rgb*i.lighting.rgb,i.lighting.a),1);
            }
            ENDCG
        }
    }
}
