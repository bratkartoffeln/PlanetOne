Shader "PlanetOne/BiomeScenery" {
 SubShader {Tags {"RenderType"="Opaque"}
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows vertex:vert
 #pragma target 3.0
 sampler2D _ColonySight;
 float4 _ColonySize;
 struct Input {float4 color:COLOR;float2 sight;float3 worldPos;};
 void vert(inout appdata_full v,out Input o){
   UNITY_INITIALIZE_OUTPUT(Input,o);o.color=v.color;
   o.sight=(v.texcoord.xy*float2(1,1/.8660254)+.5)*_ColonySize.zw;
 }
 void surf(Input i,inout SurfaceOutputStandard o){
   float sight=tex2D(_ColonySight,i.sight).r;
   float grain=.95+.05*sin(dot(i.worldPos,float3(41,58,79)));
   o.Albedo=i.color.rgb*grain*lerp(.30,1,sight);o.Smoothness=.16;
 }
 ENDCG
 } Fallback "Diffuse"
}
