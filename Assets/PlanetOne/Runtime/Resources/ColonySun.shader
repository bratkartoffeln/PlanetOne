Shader "PlanetOne/ColonySun" {
 SubShader { Tags {"RenderType"="Opaque"}
  Pass { ZWrite On
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct v2f {float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 view:TEXCOORD1;};
   v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);
     o.view=WorldSpaceViewDir(v.vertex);return o;}
   fixed4 frag(v2f i):SV_Target {
     float mu=saturate(dot(normalize(i.normal),normalize(i.view)));
     return fixed4(1,.72+.26*mu,.40+.45*mu,1);
   }
   ENDCG
  }
 }
}
