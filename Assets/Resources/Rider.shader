Shader "Frostline/Rider" {
 Properties { _Color ("Fabric tint",Color)=(1,1,1,1) _MainTex ("Base colour",2D)="white"{} }
 SubShader {
  Tags {"RenderType"="Opaque"}
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "UnityCG.cginc"
            half4 _AlpineTint;half3 _AlpineKey;
   sampler2D _MainTex;
   fixed4 _Color;
   struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 light:TEXCOORD1; UNITY_FOG_COORDS(2) };
   V vert(appdata_base v) {
    V o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy;
    half sun=saturate(dot(UnityObjectToWorldNormal(v.normal),_AlpineKey));
    o.light=_AlpineTint.rgb*lerp(half3(.63,.75,.87),half3(1.02,1,.95),sun);
    UNITY_TRANSFER_FOG(o,o.pos); return o;
   }
   fixed4 frag(V i):SV_Target {
    fixed4 c=fixed4(tex2D(_MainTex,i.uv).rgb*_Color.rgb*i.light,1);
    UNITY_APPLY_FOG(i.fogCoord,c); return c;
   }
   ENDCG
  }
 }
}
