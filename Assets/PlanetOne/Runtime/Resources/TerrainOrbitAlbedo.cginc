#include "PlanetWeather.cginc"
float _GroundWeatherSeed;
#include "PlanetAlbedo.cginc"
#include "PlanetRings.cginc"
sampler2D _GroundOrbitMap,_GroundRingMap;
float4 _GroundRings;
float _GroundOrbitRow,_GroundOrbitWhole,_GroundOrbitBlend;
float3 _ColonySunDirection;
void BlendOrbitAlbedo(float3 position,inout SurfaceOutputStandard o) {
 float3 n=normalize(position);
 float transmission=lerp(1,RingTransmission(_GroundRingMap,_GroundRings,n,_ColonySunDirection),saturate(dot(n,_ColonySunDirection)*8));
 o.Albedo*=transmission;
 if(_GroundOrbitBlend<=0)return;
 float3 map=SamplePlanetMap(_GroundOrbitMap,PlanetUV(n),_GroundOrbitWhole,_GroundOrbitRow);
 map=WeatherAlbedo(map,n,_PlanetOneSeconds,_GroundWeatherSeed);
 float3 rgb=OrbitColor(map,dot(n,_ColonySunDirection),dot(n,normalize(_WorldSpaceCameraPos-position)),_GroundOrbitRow,1);
 o.Albedo*=1-_GroundOrbitBlend;
 o.Emission=lerp(o.Emission,rgb*transmission,_GroundOrbitBlend);
 o.Smoothness*=1-_GroundOrbitBlend;o.Metallic*=1-_GroundOrbitBlend;
}
