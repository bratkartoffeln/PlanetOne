Shader "PlanetOne/BiomeScenery" {
 SubShader {Tags {"RenderType"="Opaque"}
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
 #pragma target 3.0
 #include "ColonySight.cginc"
 struct Input {float4 color:COLOR;float2 sight;float3 worldPos;};
 void vert(inout appdata_full v,out Input o){
   UNITY_INITIALIZE_OUTPUT(Input,o);o.color=v.color;
   o.sight=(v.texcoord.xy*float2(1,1/.8660254)+.5)*_ColonySize.zw;
 }
 void surf(Input i,inout SurfaceOutputStandard o){
   clip(ColonyCoverage(i.sight).g-.50);
   float grain=.95+.05*sin(dot(i.worldPos,float3(41,58,79)));
   o.Albedo=i.color.rgb*grain;o.Smoothness=.16;
 }
 ENDCG
 } Fallback "Diffuse"
}
