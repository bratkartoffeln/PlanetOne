Shader "PlanetOne/CelestialSurface" {
 Properties {_RingMap("Ring profile",2D)="white"{} _Rings("Ring bounds, catalogue and radius",Vector)=(0,0,0,0) _MainTex("Atlas",2D)="white"{} _WholeMap("Whole sphere map",Float)=0 _Row("Map row",Float)=3 _SunDirection("Sun",Vector)=(0,0,-1,0) _FlightExposure("Close approach exposure",Range(0,1))=0 _ColonySkyBody("Body in colony sky",Float)=0}
 SubShader {Tags {"RenderType"="Opaque"} Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
 sampler2D _MainTex;float _WholeMap,_Row,_FlightExposure,_ColonySkyBody,_SkyDaylight;float4 _SunDirection;
 struct v2f {float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 local:TEXCOORD1;float3 world:TEXCOORD2;};
 v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);o.local=v.normal;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
 #include "PlanetWeather.cginc"
 float _PlanetOneSeconds,_WeatherSeed;
 #include "PlanetAlbedo.cginc"
 #include "PlanetRings.cginc"
 sampler2D _RingMap;float4 _Rings;
 fixed4 frag(v2f i):SV_Target {
 float3 n=normalize(i.normal),local=normalize(i.local);
 float3 land=SamplePlanetMap(_MainTex,PlanetUV(local),_WholeMap,_Row);
 land=WeatherAlbedo(land,local,_PlanetOneSeconds,_WeatherSeed);
 float light=dot(n,normalize(_SunDirection.xyz));
 float3 localSun=normalize(mul((float3x3)unity_WorldToObject,_SunDirection.xyz));
 float transmission=RingTransmission(_RingMap,_Rings,local,localSun);
 if(_ColonySkyBody>.5){
   // Soft reflected skylight reveals surface detail on the night hemisphere.
   float facing=saturate(dot(n,normalize(_WorldSpaceCameraPos-i.world)));
   float3 reflected=(.035+.10*land)*float3(.72,.86,1)*(.72+.28*facing);
   float3 lit=reflected + land*1.35*saturate(light)*transmission;
   return fixed4(lerp(lit,float3(.068,.13,.21),.30*_SkyDaylight),1);
 }
 return fixed4(OrbitColor(land,light,dot(n,normalize(_WorldSpaceCameraPos-i.world)),_Row,_FlightExposure)*lerp(1,transmission,saturate(light*8)),1);
 }
 ENDCG
 }}
}
