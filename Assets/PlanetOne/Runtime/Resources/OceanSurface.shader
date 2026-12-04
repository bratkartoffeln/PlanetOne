Shader "PlanetOne/OceanSurface" {
 Properties {_Color("Water",Color)=(.018,.18,.29,1)}
 SubShader {Tags {"RenderType"="Opaque"}
 CGPROGRAM
 #pragma surface surf Standard finalcolor:ApplySurfaceEdgeFog fullforwardshadows vertex:TerrainInput
 #pragma target 3.0
 fixed4 _Color;float _PlanetOneSeconds;
 struct Input {float3 worldPos;float4 terrain;};
 void TerrainInput(inout appdata_full v,out Input o){UNITY_INITIALIZE_OUTPUT(Input,o);o.terrain=v.texcoord;}
 #include "SurfaceEdgeFog.cginc"
 void surf(Input i,inout SurfaceOutputStandard o) {
   float w=sin(dot(i.worldPos,float3(5,2,-3))+_PlanetOneSeconds*.4)*sin(dot(i.worldPos,float3(-3,4,8))+_PlanetOneSeconds*.25);
   float depth=i.terrain.w;
   float3 water=lerp(float3(.06,.68,.59),float3(.012,.19,.39),smoothstep(.0,1.35,depth));
   float foam=(1-smoothstep(.04,.28,depth))*(.4+.22*w);
   o.Albedo=lerp(water,float3(.68,.90,.82),foam)*(.92+w*.08);
   o.Emission=water*.12;o.Smoothness=.72;o.Metallic=.09;
 }
 ENDCG
 } Fallback "Diffuse"
}
