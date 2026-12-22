Shader "PlanetOne/BiomeScenery" {
 SubShader {Tags {"RenderType"="Opaque"}
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
 #pragma target 3.0
 #include "ColonySight.cginc"
 struct Input {float4 color:COLOR;float2 sight;float3 worldPos;};
 void vert(inout appdata_full v,out Input o){
   UNITY_INITIALIZE_OUTPUT(Input,o);o.color=v.color;
   float3 radial=normalize(mul(unity_ObjectToWorld,v.vertex).xyz);
   float3 breeze=cross(radial,float3(.31,.78,.42));
   float wave=sin(_Time.y*1.35+v.texcoord1.y*6.28+dot(v.texcoord.xy,float2(.25,.23)));
   v.vertex.xyz+=mul((float3x3)unity_WorldToObject,breeze)*(wave*v.texcoord1.x);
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
