#ifndef PLANETONE_SURFACE_FOG
#define PLANETONE_SURFACE_FOG
#include "ColonySight.cginc"
float _PlanetOneGrid,_SurveyDetail;
float HexInterior(float2 samplePos,out float2 relative)
{
    float row=round(samplePos.y/.8660254);
    float2 a=float2(round(samplePos.x-frac(row*.5))+frac(row*.5),row*.8660254);
    float alt=row+(samplePos.y>=a.y?1:-1);
    float2 b=float2(round(samplePos.x-frac(alt*.5))+frac(alt*.5),alt*.8660254);
    relative=dot(samplePos-a,samplePos-a)<dot(samplePos-b,samplePos-b)?samplePos-a:samplePos-b;
    float2 d=abs(relative);
    return .5-max(d.x,dot(d,float2(.5,.8660254)));
}

// Both survey boundaries are pigments on the surface. Sunlight, night lighting
// and shadows are applied afterwards by the same lighting pass as for known terrain.
float3 SurveyAlbedo(float2 chart,float3 detail,float3 broad)
{
    float2 coverage=ColonyCoverage((float2(chart.x,chart.y/.8660254)+.5)*_ColonySize.zw);
    float2 relative;
    float edge=HexInterior(chart,relative);
    float grid=1-smoothstep(0,max(.012,fwidth(edge)),edge);
    float2 pattern;
    float fine=HexInterior(chart*2,pattern);
    float ink=(1-smoothstep(.018,max(.065,.018+fwidth(fine)),fine))
        *smoothstep(.10,.25,abs(pattern.x)+.48*abs(pattern.y));
    // Break the line at alternate ends of the three edge orientations.
    ink*=smoothstep(.055,.20,abs(pattern.x+pattern.y*.82));
    float grey=dot(broad,float3(.2126,.7152,.0722));
    float3 paper=lerp(grey*float3(.97,1.00,1.05),broad,.35);
    float3 color=lerp(paper*(1-.33*ink*_SurveyDetail),detail,coverage.g);
    color*=1-.17*grid*saturate(_PlanetOneGrid)*lerp(_SurveyDetail,1,coverage.g);
    float frontier=1-smoothstep(.08,.47,abs(coverage.g-.5));
    float sensor=(1-smoothstep(.09,.44,abs(coverage.r-.5)))*smoothstep(.64,.98,coverage.g);
    float dash=smoothstep(.23,.48,abs(sin(dot(chart,float2(5.3,4.7)))));
    color=lerp(color,color*.62+float3(.065,.19,.20),.77*frontier);
    return lerp(color,color*.62+float3(.10,.19,.19),.66*sensor*dash*_SurveyDetail);
}
#endif
