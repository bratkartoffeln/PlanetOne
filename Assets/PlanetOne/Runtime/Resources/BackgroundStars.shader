Shader "PlanetOne/BackgroundStars" {
 SubShader {Tags {"Queue"="Background+1" "RenderType"="Transparent"} Cull Off ZWrite Off Blend SrcAlpha One
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float _SkyDaylight;
 struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 size:TEXCOORD1;fixed4 color:COLOR;};
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
 v2f vert(appdata v) {
     v2f o;
     o.pos=UnityObjectToClipPos(v.vertex);
     float radiusPx=v.size.x*abs(UNITY_MATRIX_P._m11)*_ScreenParams.y/(2*max(o.pos.w,0.001));
     // Spread unresolved stars over several samples while conserving their integrated light.
     float variance=radiusPx*radiusPx/6;
     float filteredVariance=variance+0.65*0.65;
     o.uv=(v.uv*2-1)*3.5;
     o.pos.xy+=o.uv*sqrt(filteredVariance)*(2/_ScreenParams.xy)*o.pos.w;
     o.color=v.color;
     o.color.a=variance/filteredVariance;
     return o;
 }
 fixed4 frag(v2f i):SV_Target {
     float intensity=exp(-0.5*dot(i.uv,i.uv))*i.color.a;
     return fixed4(i.color.rgb,intensity*(1-.97*_SkyDaylight));
 }
 ENDCG
 }}
}
