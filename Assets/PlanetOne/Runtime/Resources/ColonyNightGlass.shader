Shader "PlanetOne/ColonyNightGlass" {
 SubShader { Tags { "RenderType"="Opaque" }
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "PlanetChart.cginc"
 float3 _ColonySunDirection;
 struct lightVertex { float4 position:SV_POSITION; fixed3 color:COLOR; };
 lightVertex vert(appdata_base input)
 {
     lightVertex o;
     float3 world=ColonyPoint(mul(unity_ObjectToWorld,input.vertex).xyz);
     o.position=UnityWorldToClipPos(world);
     float dusk=1-smoothstep(-.18,.12,dot(normalize(world),_ColonySunDirection));
     o.color=lerp(float3(.13,.14,.13),float3(1,.79,.43),dusk);
     return o;
 }
 fixed4 frag(lightVertex i):SV_Target { return fixed4(i.color,1); }
 ENDCG
 }
 }
}