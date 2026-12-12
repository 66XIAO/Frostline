Shader "Frostline/WeatherSky" {
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Pass {
            ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float3 _SunDir, _Horizon;
            float _Storm,_Daylight;
            struct Out { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            Out vert(float4 vertex:POSITION) {
                Out o; o.pos=UnityObjectToClipPos(vertex); o.ray=vertex.xyz; return o;
            }
            fixed4 frag(Out i):SV_Target {
                float3 ray=normalize(i.ray);
                half3 zenith=lerp(half3(.033,.065,.17),half3(.18,.56,.81),_Daylight);
                half3 top=lerp(zenith,_Horizon*.91,_Storm);
                float h=saturate(ray.y);
                half3 sky=lerp(_Horizon,top,smoothstep(0,.79,sqrt(h)));
                float dotSun=dot(ray,normalize(_SunDir));
                float disc=smoothstep(.9984,.9988,abs(dotSun))+.3*pow(abs(dotSun),45);
                sky+=disc*(1-_Storm)*lerp(half3(.6,.77,1),half3(1,.83,.54),_Daylight);
                float2 p=ray.xz/max(.1,h+.15)*143;
                float seed=frac(sin(dot(floor(p),float2(41.34,79.23)))*4951.3);
                sky+=step(.993,seed)*(1-smoothstep(.035,.19,length(frac(p)-.5)))*(1-_Daylight)*(1-_Storm);
                return fixed4(sky,1);
            }
            ENDCG
        }
    }
}
