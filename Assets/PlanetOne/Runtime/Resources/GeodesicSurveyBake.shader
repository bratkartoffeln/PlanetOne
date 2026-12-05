Shader "Hidden/PlanetOne/GeodesicSurveyBake" {
 SubShader { Cull Off ZWrite Off ZTest Always
 Pass {
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
float4 _SurveyFaceA[20],_SurveyEdgeB[20],_SurveyEdgeC[20],_SurveyNormals[20];
float _SurveyFrequency;

// Euclidean chord distance ranks sites exactly as angular distance does.
// All twenty faces share their boundary sites in globe space.
float SurveyEdge(float3 direction,float frequency)
{
    int face=0;
    float best=dot(direction,_SurveyNormals[0].xyz);
    [unroll] for(int i=1;i<20;i++)
    {
        float score=dot(direction,_SurveyNormals[i].xyz);
        if(score>best){best=score;face=i;}
    }
    float3 a=_SurveyFaceA[face].xyz,b=_SurveyEdgeB[face].xyz,c=_SurveyEdgeC[face].xyz;
    float3 delta=direction*(dot(a,_SurveyNormals[face].xyz)/best)-a;
    float2 proj=float2(dot(delta,b),dot(delta,c));
    float2 ij=(proj-.5*proj.yx)*(frequency/(.75*dot(b,b)));
    float2 base=floor(ij);
    float stepSign=1;
    if(dot(frac(ij),float2(1,1))>1){base+=1;stepSign=-1;}
    float3 origin=a+(b*base.x+c*base.y)/frequency;
    float3 u=normalize(origin),v=normalize(origin+b*(stepSign/frequency)),w=normalize(origin+c*(stepSign/frequency));
    float d0=length(direction-u),d1=length(direction-v),d2=length(direction-w);
    float first=min(d0,min(d1,d2)),second=max(min(d0,d1),min(max(d0,d1),d2));
    return (second-first)*frequency*.50;
}

 float frag(v2f_img i):SV_Target {
    float2 p=i.uv*2-1;
    float3 n=float3(p.x,p.y,1-abs(p.x)-abs(p.y));
    float t=saturate(-n.z);
    n.xy+=float2(n.x>=0?-t:t,n.y>=0?-t:t);
    return SurveyEdge(normalize(n),_SurveyFrequency);
 }
 ENDCG
 }}
}
