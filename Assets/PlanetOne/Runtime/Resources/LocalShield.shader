Shader "PlanetOne/LocalShield" {
 Properties { _Color ("Feldfarbe",Color)=(.2,.9,1,1) }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  CGPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  fixed4 _Color;
  struct v2f { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float rim:TEXCOORD2; };
  v2f vert(appdata_base v) {
    v2f o; o.position=UnityObjectToClipPos(v.vertex);
    o.world=mul(unity_ObjectToWorld,v.vertex).xyz; o.normal=UnityObjectToWorldNormal(v.normal);
    o.rim=v.texcoord.x; return o;
  }
  fixed4 frag(v2f i):SV_Target {
    float edge=pow(1-saturate(abs(dot(normalize(i.normal),normalize(_WorldSpaceCameraPos-i.world)))),2.5);
    return fixed4(lerp(_Color.rgb,1,.22*max(edge,i.rim)),lerp(.075+.24*edge,.76,i.rim));
  }
  ENDCG
 }
 }
}
