Shader "Hidden/PlanetOne/GeodesicSurveyBake" {
 SubShader { Cull Off ZWrite Off ZTest Always
 Pass {
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
float4 _SurveyNormals[20];

 float2 frag(v2f_img i):SV_Target {
    float2 p=i.uv*2-1;
    float3 n=float3(p.x,p.y,1-abs(p.x)-abs(p.y));
    float t=saturate(-n.z);
    n.xy+=float2(n.x>=0?-t:t,n.y>=0?-t:t);
    n=normalize(n);
    float best=-2,second=-2;int face=0;
    [unroll] for(int f=0;f<20;f++)
    {
        float s=dot(n,_SurveyNormals[f].xyz);
        if(s>best){second=best;best=s;face=f;}else second=max(second,s);
    }
    return float2(face,best-second);
 }
 ENDCG
 }}
}
