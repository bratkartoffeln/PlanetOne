#ifndef PLANETONE_SURFACE_FOG
#define PLANETONE_SURFACE_FOG
#include "ColonySight.cginc"
float _PlanetOneGrid,_SurveyDetail;
sampler2D _SurveyDistance;
float _SurveyFrequency;
float4 _SurveyFaceA[20],_SurveyEdgeB[20],_SurveyEdgeC[20],_SurveyNormals[20];
float SurveyEdge(float3 direction)
{
    float3 n=direction/(abs(direction.x)+abs(direction.y)+abs(direction.z));
    float2 uv=n.xy;
    if(n.z<0)uv=(1-abs(n.yx))*float2(n.x>=0?1:-1,n.y>=0?1:-1);
    float2 lookup=tex2D(_SurveyDistance,uv*.5+.5).rg;
    int face=(int)round(lookup.x);
    if(lookup.y<.025)
    {
        float best=dot(direction,_SurveyNormals[face].xyz);
        [unroll] for(int f=0;f<20;f++)
        {
            float s=dot(direction,_SurveyNormals[f].xyz);
            if(s>best){best=s;face=f;}
        }
    }
    float3 a=_SurveyFaceA[face].xyz,b=_SurveyEdgeB[face].xyz,c=_SurveyEdgeC[face].xyz;
    float3 normal=_SurveyNormals[face].xyz;
    float3 delta=direction*(dot(a,normal)/dot(direction,normal))-a;
    float2 proj=float2(dot(delta,b),dot(delta,c));
    float2 ij=(proj-.5*proj.yx)*(_SurveyFrequency/(.75*dot(b,b)));
    float2 base=floor(ij);float signStep=1;
    if(dot(frac(ij),float2(1,1))>1){base+=1;signStep=-1;}
    float3 origin=a+(b*base.x+c*base.y)/_SurveyFrequency;
    float3 u=normalize(origin),v=normalize(origin+b*(signStep/_SurveyFrequency)),w=normalize(origin+c*(signStep/_SurveyFrequency));
    float3 du=direction-u,dv=direction-v,dw=direction-w;
    float x=dot(du,du),y=dot(dv,dv),z=dot(dw,dw);
    if(x>y){float t=x;x=y;y=t;float3 tmp=u;u=v;v=tmp;}
    if(z<y){if(z<x){y=x;x=z;v=u;u=w;}else{y=z;v=w;}}
    return (y-x)/max(1e-8,2*length(v-u));
}

// Both survey boundaries are pigments on the surface. Sunlight, night lighting
// and shadows are applied afterwards by the same lighting pass as for known terrain.
float3 SurveyAlbedo(float3 radial,float2 chart,float3 detail,float3 broad,float gridWeight)
{
    float2 coverage=ColonyCoverage((float2(chart.x,chart.y/.8660254)+.5)*_ColonySize.zw);
    float grid=0;
    float pixel=max(1e-8,max(length(ddx(radial)),length(ddy(radial))));
    if(gridWeight>0 && _PlanetOneGrid>.5 && coverage.g>.55 && pixel*_SurveyFrequency<.27)
        grid=(1-smoothstep(.16,.88,SurveyEdge(radial)/pixel))*(1-smoothstep(.13,.27,pixel*_SurveyFrequency));
    float grey=dot(broad,float3(.2126,.7152,.0722));
    float3 paper=lerp(grey*float3(.97,1.00,1.05),broad,.35);
    float3 color=lerp(paper,detail,coverage.g);
    float surveyed=smoothstep(.55,.95,coverage.g);
    float gridOpacity=grid*gridWeight*surveyed*saturate(_PlanetOneGrid)*lerp(.45,.82,_SurveyDetail);
    color=lerp(color,color*.48+float3(.025,.045,.045),gridOpacity);
    float frontier=1-smoothstep(.08,.47,abs(coverage.g-.5));
    float sensor=(1-smoothstep(.09,.44,abs(coverage.r-.5)))*smoothstep(.64,.98,coverage.g);
    float dash=smoothstep(.23,.48,abs(sin(dot(chart,float2(5.3,4.7)))));
    color=lerp(color,color*.62+float3(.065,.19,.20),.77*frontier);
    return lerp(color,color*.62+float3(.10,.19,.19),.66*sensor*dash*_SurveyDetail);
}
float3 SurveyAlbedo(float3 radial,float2 chart,float3 detail,float3 broad)
{
    return SurveyAlbedo(radial,chart,detail,broad,1);
}
#endif
