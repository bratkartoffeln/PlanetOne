Shader "PlanetOne/SaturnRing" {
 Properties { _MainTex("Ring profile",2D)="white"{} _PlanetId("Catalogue",Float)=699
              _BandKm("Inner and outer radius",Vector)=(67900,136800,0,0) _LocalSun("Sun in equatorial coordinates",Vector)=(1,.4,0,0) }
 SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Pass { Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;float _PlanetId;float4 _BandKm,_LocalSun;
   struct v2f {float4 pos:SV_POSITION;float3 local:TEXCOORD0;float2 uv:TEXCOORD1;};
   v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.local=v.vertex.xyz;o.uv=v.texcoord.xy;return o;}
   #include "PlanetRings.cginc"
   fixed4 frag(v2f i):SV_Target {
     fixed4 c=RingProfile(_MainTex,i.uv,_BandKm,_PlanetId);
     float3 sun=normalize(_LocalSun.xyz);
     float along=dot(i.local,sun);
     float shadow=along<0?1-smoothstep(.486,.514,length(i.local-along*sun)):0;
     c.rgb*=lerp(.66+abs(sun.y)*.45,.17,shadow);
     return c;
   }
   ENDCG
  }
 }
}
