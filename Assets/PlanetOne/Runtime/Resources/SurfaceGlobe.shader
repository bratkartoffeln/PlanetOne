Shader "PlanetOne/SurfaceGlobe"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Biome, _Seed;
            sampler2D _Visibility;
            struct vertex { float4 position:POSITION; float2 uv:TEXCOORD0; float2 cell:TEXCOORD1; };
            struct fragment { float4 position:SV_POSITION; float3 normal:TEXCOORD0; float2 uv:TEXCOORD1; float2 cell:TEXCOORD2; };
            fragment vert(vertex v)
            {
                fragment o;
                o.position=UnityObjectToClipPos(v.position);
                o.normal=normalize(v.position.xyz);
                o.uv=v.uv;o.cell=v.cell;return o;
            }
            float hash(float3 p) {p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
            float noise(float3 p)
            {
                float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),
                            lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),lerp(hash(i+float3(0,1,1)),hash(i+1),f.x),f.y),f.z);
            }
            fixed4 frag(fragment i):SV_Target
            {
                float3 n=normalize(i.normal),p=n*4+_Seed;
                float field=.55*noise(p)+.28*noise(p*2.7)+.13*noise(p*7.9)+.04*noise(p*25);
                float ridge=1-abs(2*noise(p*3.1+field)-1);
                float3 base;
                if(_Biome<.5)base=lerp(float3(.16,.15,.15),float3(.64,.59,.53),field*ridge);
                else if(_Biome<1.5)base=lerp(float3(.37,.16,.072),float3(.95,.71,.40),field+.10*sin(n.y*110+field*14));
                else if(_Biome<3.5)base=lerp(float3(.09,.22,.16),float3(.53,.58,.35),smoothstep(.26,.73,field));
                else if(_Biome<4.5)base=lerp(float3(.15,.33,.41),float3(.88,.96,1),smoothstep(.25,.68,field)*(.67+.33*ridge));
                else base=lerp(float3(.40,.23,.18),float3(.93,.79,.58),.5+.43*sin(n.y*36+field*5)+.07*sin(n.y*125+field*10));
                if(i.uv.y>3.5)base=lerp(float3(.03,.13,.23),float3(.12,.38,.49),field);
                else if(i.uv.y>.5 && i.uv.y<1.5)base*=.74;
                float sight=tex2D(_Visibility,i.cell).r;
                if(i.uv.y>1.5 && i.uv.y<3.5 && sight>.5)
                    base=lerp(base,i.uv.y>2.5?float3(.66,.36,.91):float3(.70,.40,.19),.5);
                float3 lit=base*(.55+.58*saturate(dot(n,normalize(float3(.42,.71,-.56)))));
                float3 fog=lerp(float3(.046,.070,.088),lit*.56,.65);
                float edge=1-smoothstep(0,max(.012,fwidth(i.uv.x)*1.25),i.uv.x);
                return fixed4(lerp(fog,lit,sight)*(1-edge*lerp(.12,.34,sight)),1);
            }
            ENDCG
        }
    }
}
