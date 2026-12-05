Shader "PlanetOne/SaturnRing" {
 Properties { _MainTex("Ring profile",2D)="white"{} }
 SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Pass { Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   fixed4 frag(v2f_img i):SV_Target { return tex2D(_MainTex,i.uv); }
   ENDCG
  }
 }
}
