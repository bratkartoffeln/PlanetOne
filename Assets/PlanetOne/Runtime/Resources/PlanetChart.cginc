#ifndef PLANETONE_CHART
#define PLANETONE_CHART
#include "UnityCG.cginc"
float4 _PlanetChart;
#include "ColonySight.cginc"
float _ColonyRigid;
float4x4 _ColonyModelFrame;
float2 ColonySightUV(float3 world)
{
    return (float2(world.x,world.z/.866025404)+.5)/max(_PlanetChart.xy,1);
}
float ColonyObjectLight(float2 uv)
{
    if(_PlanetChart.x<1)return 1;
    return lerp(.28,1,ColonySight(uv));
}

// GPU counterpart to GlobeNormal. Source meshes, including moving parts,
// particles and wheel tracks, retain their chart coordinates for animation.
float3 ColonyNormal(float wx,float row)
{
    float w=_PlanetChart.x,h=_PlanetChart.y;
    if(row<0 || row>h-1){
        float edge=row<0?0:h-1,col=wx-fmod(edge,2)*.5;
        float outside=abs(row-edge)-(.66666667*(1-abs(col-round(col))));
        if(outside>0){wx=w-1+fmod(edge,2)-wx;row+=row<0?2*outside:-2*outside;}
    }
    float top=fmod(h-1,2)*.5-.5,t=(row+.5)/h;
    float origin=lerp(-.5,top,saturate(t)),b=2*t-1;
    if(row<0 || row>h-1)
    {
        float north=step(0,row),edge=north*(h-1),col=wx-fmod(edge,2)*.5;
        float cap=saturate(abs(row-edge)/(.66666667*(1-abs(col-round(col)))));
        float mid=(edge+.5)/h;
        origin=lerp(lerp(-.5,top,mid),lerp(-.5,top,north),cap);
        b=lerp(2*mid-1,2*north-1,cap);
    }
    float strip=4*frac((wx-origin)/w),side=strip<2?1:-1;
    float a=strip<2?strip-1:3-strip;
    float radius,angle;
    if(abs(a)>abs(b)){radius=a;angle=.785398163*b/a;}
    else if(abs(b)>1e-8){radius=b;angle=1.570796327-.785398163*a/b;}
    else return float3(0,side,0);
    float sine,cosine;sincos(angle,sine,cosine);
    float2 disc=lerp(float2(a,b)*sqrt(saturate(1-.5*float2(b*b,a*a))),
                     radius*float2(cosine,sine),smoothstep(.38,.90,abs(radius)));
    float rr=max(1e-7,length(disc));
    float arc=1.2*asin(rr*.707106781)+.8*atan(rr);
    sincos(arc,sine,cosine);
    return float3(-disc.y*sine/rr,side*cosine,disc.x*sine/rr);
}
float3 ColonyPoint(float3 world)
{
    if(_PlanetChart.x<1)return world;
    if(_ColonyRigid>.5)return mul(_ColonyModelFrame,float4(world,1)).xyz;
    return ColonyNormal(world.x,world.z/.866025404)*(_PlanetChart.z+world.y*_PlanetChart.w);
}
void ColonyVertex(inout appdata_full v)
{
    if(_PlanetChart.x<1)return;
    float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
    if(_ColonyRigid>.5)
    {
        float3 n=mul((float3x3)_ColonyModelFrame,UnityObjectToWorldNormal(v.normal));
        v.normal=normalize(mul(n,(float3x3)unity_ObjectToWorld));
        v.vertex=mul(unity_WorldToObject,mul(_ColonyModelFrame,float4(world,1)));
        return;
    }
    float row=world.z/.866025404;
    float3 up=ColonyNormal(world.x,row);
    float3 east=normalize(ColonyNormal(world.x+.02,row)-ColonyNormal(world.x-.02,row));
    float3 north=normalize(cross(east,up));
    float3 n=UnityObjectToWorldNormal(v.normal);
    v.normal=normalize(mul(east*n.x+up*n.y+north*n.z,(float3x3)unity_ObjectToWorld));
    v.vertex=mul(unity_WorldToObject,float4(up*(_PlanetChart.z+world.y*_PlanetChart.w),1));
}
#endif
