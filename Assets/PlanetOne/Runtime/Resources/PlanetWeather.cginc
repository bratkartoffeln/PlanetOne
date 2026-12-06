#ifndef PLANETONE_WEATHER
#define PLANETONE_WEATHER
float WeatherHash(float3 p)
{
    p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);
}
float WeatherNoise(float3 p)
{
    float3 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
    float4 a=float4(WeatherHash(cell),WeatherHash(cell+float3(0,1,0)),WeatherHash(cell+float3(0,0,1)),WeatherHash(cell+float3(0,1,1)));
    float4 b=float4(WeatherHash(cell+float3(1,0,0)),WeatherHash(cell+float3(1,1,0)),WeatherHash(cell+float3(1,0,1)),WeatherHash(cell+1));
    float4 x=lerp(a,b,f.x);
    return lerp(lerp(x.x,x.y,f.y),lerp(x.z,x.w,f.y),f.z);
}
// Advect continuous spherical noise with easterly trades and midlatitude westerlies.
// Clock is simulation time, preserving the weather phase during pause and save/load.
float CloudDensity(float3 n,float seconds,float seed)
{
    float lat=abs(n.y);
    float wind=(-.43+1.18*smoothstep(.35,.68,lat)-.76*smoothstep(.83,.99,lat));
    // Trace backwards from the observed longitude to the source of the cloud parcel.
    float s,c;sincos(-seconds*.0075*wind,s,c);
    float3 p=float3(c*n.x-s*n.z,n.y,s*n.x+c*n.z)*4.7+seed;
    float bend=WeatherNoise(p*.72);
    p+=1.55*float3(bend,-.33*bend,WeatherNoise(p*.76+7));
    float vapor=.50*WeatherNoise(p)+.29*WeatherNoise(2.12*p+3)+.15*WeatherNoise(4.44*p)+.06*WeatherNoise(9.25*p+1);
    return smoothstep(.49,.70,vapor+.035*cos(lat*9));
}
float3 WeatherAlbedo(float3 baseColor,float3 n,float seconds,float seed)
{
    if(seed<=0)return baseColor;
    return lerp(baseColor,float3(.91,.945,.97),.76*CloudDensity(n,seconds,seed));
}
#endif
