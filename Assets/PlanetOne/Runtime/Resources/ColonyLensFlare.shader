Shader "PlanetOne/ColonyLensFlare" {
 SubShader { Pass {
   Blend One One Cull Off ZTest Always ZWrite Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float4 _ColonyFlare;
   struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
   v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;}
   fixed4 frag(v2f i):SV_Target {
     float2 aspect=float2(_ColonyFlare.w,1);
     float2 uv=(i.uv-.5)*aspect,source=(_ColonyFlare.xy-.5)*aspect;
     float inner=length(uv+source*.32),ring=length(uv+source*.68);
     float2 rays=abs(uv-source);
     float streak=exp(-rays.x*42-rays.y*880);
     float3 ghosts=float3(.12,.066,.028)*exp(-inner*inner*1900)
        +float3(.033,.077,.089)*(1-smoothstep(.001,.010,abs(ring-.027)));
     return fixed4(_ColonyFlare.z*(ghosts+float3(.31,.22,.12)*streak),0);
   }
   ENDCG
 }}
}
