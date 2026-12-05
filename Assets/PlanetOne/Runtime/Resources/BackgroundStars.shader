Shader "PlanetOne/BackgroundStars" {
 Properties {_BodyRadius("Disc radius",Float)=0 _BodyTint("Disc tint",Color)=(1,1,1,1)}
 SubShader {Tags {"Queue"="Transparent" "RenderType"="Transparent"} Cull Off ZWrite Off Blend SrcAlpha One
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float _BodyRadius,_SkyDaylight;fixed4 _BodyTint;
 struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 size:TEXCOORD1;fixed4 color:COLOR;};
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
 v2f vert(appdata v) {v2f o;bool body=_BodyRadius>0;float4 view=mul(UNITY_MATRIX_MV,body?float4(0,0,0,1):v.vertex);
 view.xy+=(v.uv*2-1)*(body?_BodyRadius:v.size.x);o.pos=mul(UNITY_MATRIX_P,view);o.uv=v.uv*2-1;o.color=body?_BodyTint:v.color;return o;}
 fixed4 frag(v2f i):SV_Target {float radius=dot(i.uv,i.uv);clip(1-radius);return fixed4(i.color.rgb,pow(saturate(1-radius),_BodyRadius>0?.8:2)*(1-.97*_SkyDaylight));}
 ENDCG
 }}
}
