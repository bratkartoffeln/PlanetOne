Shader "PlanetOne/GroundTrail"
{
    Properties { _Color ("Fahrspur", Color) = (.2,.15,.08,.3) }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
   #include "../Runtime/Resources/PlanetChart.cginc"
            fixed4 _Color;
            struct input { float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 chart:TEXCOORD1;fixed4 color:COLOR; };
            struct output {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;fixed wear:TEXCOORD2;fixed asphalt:TEXCOORD3;};
            output vert(input v){output o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.wear=v.color.a;o.asphalt=v.color.r;o.world=float3(v.chart.x,0,v.chart.y);return o;}
            fixed4 frag(output i):SV_Target
            {
                clip(ColonyCoverage(ColonySightUV(i.world)).r-.5);
                float noise=frac(sin(dot(floor(i.world.xz*31),float2(12.9898,78.233)))*43758.5453);
                float edge=smoothstep(0,.55,1-abs(i.uv.y*2-1));
                fixed4 color=_Color;color.rgb*=.8+noise*.35;color.a*=i.wear*edge*(.65+noise*.35);
                float pavement=1-smoothstep(.88,1,abs(i.uv.y*2-1));
                return lerp(color,fixed4(fixed3(.16,.18,.20)*(.92+noise*.14),pavement*.96),i.asphalt);
            }
            ENDCG
        }
    }
}
