#ifndef PLANETONE_COLONY_SIGHT
#define PLANETONE_COLONY_SIGHT
sampler2D _ColonySight;
float4 _ColonySize;
float2 ColonyCoverage(float2 uv)
{
    float2 primary=tex2D(_ColonySight,uv).rg;
    float2 cell=uv*_ColonySize.xy-.5;
    float edge=cell.y<0?0:_ColonySize.y-1;
    float distanceOutside=max(-cell.y,cell.y-(_ColonySize.y-1));
    float parity=fmod(edge,2),col=cell.x-parity*.5;
    float weight=.5*smoothstep(0,.66666667*(1-abs(col-round(col))),distanceOutside);
    float2 reflected=float2(1-uv.x+parity*_ColonySize.z,uv.y);
    return lerp(primary,tex2D(_ColonySight,reflected).rg,weight);
}
#endif
