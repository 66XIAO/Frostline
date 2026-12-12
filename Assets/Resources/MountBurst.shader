Shader "Frostline/MountBurst" {
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Crystal;
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            Out vert(appdata_full v) {
                Out o; o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy*2-1; o.color=v.color;return o;
            }
            fixed4 frag(Out i):SV_Target {
                float2 p=abs(i.uv);
                i.color.a*=1-smoothstep(lerp(.18,.81,_Crystal),1,lerp(length(p),p.x+p.y,_Crystal));
                return i.color;
            }
            ENDCG
        }
    }
}
