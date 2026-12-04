#ifndef PLANETONE_SURFACE_FOG
#define PLANETONE_SURFACE_FOG
sampler2D _ColonySight;
float4 _ColonySize;
float _PlanetOneGrid;
float HexInterior(float2 samplePos)
{
    float row=round(samplePos.y/.8660254);
    float2 a=float2(round(samplePos.x-frac(row*.5))+frac(row*.5),row*.8660254);
    float alt=row+(samplePos.y>=a.y?1:-1);
    float2 b=float2(round(samplePos.x-frac(alt*.5))+frac(alt*.5),alt*.8660254);
    float2 d=abs(dot(samplePos-a,samplePos-a)<dot(samplePos-b,samplePos-b)?samplePos-a:samplePos-b);
    return .5-max(d.x,dot(d,float2(.5,.8660254)));
}
void ApplySurfaceEdgeFog(Input i,SurfaceOutputStandard o,inout fixed4 color)
{
    float2 chart=i.terrain.xy;
    float sensor=tex2D(_ColonySight,(float2(chart.x,chart.y/.8660254)+.5)*_ColonySize.zw).r;
    float edge=HexInterior(chart);
    float grid=1-smoothstep(0,max(.008,fwidth(edge)*1.1),edge);
    float fine=HexInterior(chart*2.65);
    float motif=1-smoothstep(.018,max(.065,.018+fwidth(fine)),fine);
    float fringe=4*sensor*(1-sensor);
    float visibility=saturate(sensor-.105*fringe*motif);
    color.rgb*=1-.17*grid*saturate(_PlanetOneGrid);
    #ifdef UNITY_PASS_FORWARDADD
    color.rgb*=lerp(.24,1,visibility);
    #else
    color.rgb=lerp(color.rgb*.27+fixed3(.038,.054,.070),color.rgb,visibility);
    #endif
}
#endif
