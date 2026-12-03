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
   o.Albedo=_Color.rgb*(.85+w*.14);o.Smoothness=.78;o.Metallic=.25;
 }
 ENDCG
 } Fallback "Diffuse"
}
