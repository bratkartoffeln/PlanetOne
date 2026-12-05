Shader "PlanetOne/UnexploredOrbit" {
 SubShader {
   Tags {"Queue"="Transparent" "RenderType"="Transparent"}
   Blend SrcAlpha OneMinusSrcAlpha Cull Off ZWrite Off
   Pass {
     CGPROGRAM
     #pragma vertex vert
     #pragma fragment frag
     #include "UnityCG.cginc"
     struct Output { float4 position:SV_POSITION; float distance:TEXCOORD0; };
     Output vert(appdata_base vertex) {
       Output o;o.position=UnityObjectToClipPos(vertex.vertex);o.distance=vertex.texcoord.x;return o;
     }
     fixed4 frag(Output i):SV_Target {
       float t=abs(frac(i.distance)-.5);
       float feather=max(fwidth(i.distance),.005);
       return fixed4(.34,.48,.56,1-smoothstep(.29-feather,.29+feather,t));
     }
     ENDCG
   }
 }
}
