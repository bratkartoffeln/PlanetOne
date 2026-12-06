Shader "PlanetOne/TemperateClouds" {
 SubShader {Tags {"Queue"="Transparent-5" "RenderType"="Transparent"} Blend SrcAlpha OneMinusSrcAlpha Cull Back ZWrite Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
 #include "PlanetWeather.cginc"
 float _PlanetOneSeconds,_WeatherSeed,_CloudOpacity;float3 _ColonySunDirection;
 struct sky {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
 sky vert(appdata_base v){sky o;o.pos=UnityObjectToClipPos(v.vertex);o.dir=v.vertex.xyz;return o;}
 fixed4 frag(sky i):SV_Target {
    float3 n=normalize(i.dir);
    float daylight=smoothstep(-.13,.53,dot(n,_ColonySunDirection));
    float density=CloudDensity(n,_PlanetOneSeconds,_WeatherSeed);
    return fixed4(lerp(float3(.048,.065,.09),float3(.88,.93,.97),daylight),density*_CloudOpacity);
 }
 ENDCG
 }}
}
