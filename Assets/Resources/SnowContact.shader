Shader "Frostline/SnowContact" {
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _TrackSeconds, _Aurora;
            float3 _AlpineTint;
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 style:TEXCOORD1; };
            Out vert(appdata_full v) {
                Out o; o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy*2-1; o.style=v.texcoord1.xy; return o;
            }
            fixed4 frag(Out i):SV_Target {
                float powder=step(3.5,i.style.x);
                float r=i.style.x>2.5?length(i.uv):abs(i.uv.x);
                half alpha=(1-smoothstep(.48,1,r))*(1-smoothstep(6,16,_TrackSeconds-i.style.y));
                half3 ink=lerp(half3(.28,.54,.72),half3(1,1,1),powder)*_AlpineTint;
                half pulse=_Aurora*(1-smoothstep(.16,1.18,_TrackSeconds-i.style.y));
                half3 glow=lerp(half3(.04,.73,.73),half3(.49,.26,.87),r);
                return fixed4(lerp(ink,glow,pulse),alpha*saturate(.38+.5*powder+.51*pulse));
            }
            ENDCG
        }
    }
}
