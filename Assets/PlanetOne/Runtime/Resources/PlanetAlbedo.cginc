#ifndef PLANET_ONE_ALBEDO
#define PLANET_ONE_ALBEDO
// East is to the right when viewed from outside with north up. EarthCoasts uses the same meridian.
float2 PlanetUV(float3 n) {
 return float2(frac(atan2(n.x,-n.z)/6.2831853+.375),asin(clamp(n.y,-1,1))/3.14159265+.5);
}
 float3 SamplePlanetMap(sampler2D source,float2 uv,float wholeMap,float row) {
 // The atlas artwork is not periodic. Two overlapping longitude charts hide each
 // chart's cut inside the continuous interior of the other, without changing assets.
 float2 dx=ddx(uv),dy=ddy(uv);
 // atan2 wraps at the meridian. Its derivative must represent the short angular
 // distance; otherwise that single pixel quad selects a blurred, wrong atlas mip.
 dx.x-=round(dx.x);dy.x-=round(dy.x);
 if(wholeMap>.5)return tex2Dgrad(source,uv,dx,dy).rgb;
 dx.y*=.248;dy.y*=.248;
 float v=(row+.004+uv.y*.992)*.25;
 float edgeDistance=min(uv.x,1-uv.x);
 float chartWeight=smoothstep(.035,.13,edgeDistance);
 float3 mainChart=tex2Dgrad(source,float2(uv.x,v),dx,dy).rgb;
 float3 overlapChart=tex2Dgrad(source,float2(frac(uv.x+.5),v),dx,dy).rgb;
 return lerp(overlapChart,mainChart,chartWeight);
 }
float3 OrbitColor(float3 land,float light,float facing,float air,float exposure) {
 float day=smoothstep(-.18,.7,light);
 float rim=pow(1-saturate(facing),3);
 return land*(.055+day*1.1+.36*exposure*(1-day))+(air>.5?rim*day*float3(.07,.23,.39):0);
}
#endif
