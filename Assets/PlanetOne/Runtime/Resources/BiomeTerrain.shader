Shader "PlanetOne/BiomeTerrain" {
 Properties {_MainTex("Biome atlas",2D)="white"{} _RockTex("Rock atlas",2D)="white"{} _WorldMap("Global albedo",2D)="white"{} _Solar("Mapped world",Float)=0 _Biome("Biome",Float)=0}
 SubShader {Tags {"RenderType"="Opaque"}
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows addshadow vertex:TerrainInput
 #pragma target 3.0
 sampler2D _MainTex,_RockTex,_WorldMap;float _Solar,_Biome,_PlanetOneSeconds,_TerrainShadowOffset;
 struct Input {float3 worldPos;float3 worldNormal;float4 terrain;float2 habitat;};
 void TerrainInput(inout appdata_full v,out Input o){
   UNITY_INITIALIZE_OUTPUT(Input,o);o.terrain=v.texcoord;o.habitat=v.texcoord1.xy;
   // Bias the large, curved terrain only in the shadow caster. At wide
   // zoom levels this suppresses surface self-shadow striping without
   // increasing the offset on small buildings and vehicles.
   #if defined(UNITY_PASS_SHADOWCASTER)
   v.vertex.xyz-=normalize(v.vertex.xyz)*_TerrainShadowOffset;
   #endif
 }
 float2 tile(float2 uv){return .012+(1-abs(frac(uv*.5)*2-1))*.976;}
 float3 sampleBiome(float2 uv,float2 cell){return tex2D(_MainTex,(cell+tile(uv))*.5).rgb;}
 float3 sphereBiome(float3 p,float3 weights,float2 cell){
   return sampleBiome(p.yz,cell)*weights.x+sampleBiome(p.zx,cell)*weights.y+sampleBiome(p.xy,cell)*weights.z;
 }
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float noise(float2 p){float2 q=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);}
 #include "SurfaceEdgeFog.cginc"
 #include "TerrainOrbitAlbedo.cginc"
 void localSurface(Input i,inout SurfaceOutputStandard o) {
   float3 wp=i.worldPos,radial=normalize(wp);
   float slope=i.terrain.w,height=i.terrain.z;
   float3 weights=pow(abs(radial),4);weights/=max(.001,weights.x+weights.y+weights.z);
   float2 uv=float2(dot(wp,float3(.91,.18,-.36)),dot(wp,float3(.08,.81,.58)));
   float3 rock=tex2D(_RockTex,(float2(0,1)+tile(wp.yz*.26))*.5).rgb*weights.x
              +tex2D(_RockTex,(float2(0,1)+tile(wp.zx*.26))*.5).rgb*weights.y
              +tex2D(_RockTex,(float2(0,1)+tile(wp.xy*.26))*.5).rgb*weights.z;
   float2 cell=_Biome<1.5?float2(0,1):_Biome<3.5?float2(1,1):_Biome<4.5?float2(0,0):float2(1,0);
   float macro=noise(uv*.09+17),patch=noise(uv*.2+noise(uv*.065)*3);
   float3 fine=sphereBiome(wp*.34,weights,cell),broad=sphereBiome(wp*.073+3.1,weights,cell);
   float3 col=lerp(fine,broad,.25+macro*.3)*lerp(.82,1.08,macro);
   float cliff=smoothstep(.12,.60,slope);
   float grain=saturate(dot(fine,float3(.25,.55,.20)));
   if(_Biome<.5)col=rock*lerp(.60,.99,macro);
   else if(_Biome<1.5){
     float3 sand=lerp(float3(.54,.26,.092),float3(.90,.65,.31),grain*.70+macro*.30);
     float strata=.5+.5*sin(height*21+patch*3);
     col=lerp(sand,float3(.36,.14,.07)*(.72+.38*strata),saturate(cliff*.84+1-smoothstep(-.8,-.25,height)));
   }else if(_Biome<3.5){
     float3 meadow=lerp(float3(.105,.24,.085),float3(.40,.54,.19),saturate(.58*grain+.42*macro));
     col=lerp(meadow,fine*float3(.76,.87,.58),.24);
     if(_Biome<2.5){
        float arid=1-smoothstep(.23,.48,i.habitat.y);
        float cold=smoothstep(.79,.98,abs(radial.y)+.018*height+.045*(patch-.5));
        col=lerp(col,float3(.53,.43,.22)*(.76+.35*grain),arid);
        col=lerp(col,col*float3(.58,.78,.63),smoothstep(.19,.62,i.habitat.x));
        col=lerp(col,lerp(rock*.8,float3(.82,.87,.88),grain),cold);
     }
     col=lerp(col,rock*.85,cliff*.58);
     if(_Biome>2.5)col=lerp(float3(.85,.76,.49)*(.86+.20*grain),col,smoothstep(.04,.57,height));
   }else if(_Biome<4.5){
     float3 snow=lerp(float3(.50,.73,.83),float3(.93,.97,1),grain*.6+macro*.4);
     col=lerp(snow,float3(.30,.53,.64)*(.8+.25*patch),cliff*.72);
   }
   if(_Solar>.5){
     float3 mapped=SamplePlanetMap(_WorldMap,PlanetUV(radial),1,0);
     bool clouds=abs(_Biome-5)<.2 || abs(_Biome-12)<.2;
     float relief=clouds?(.92+.09*noise(uv*.12+_PlanetOneSeconds*.004)):(.80+.20*grain+.14*patch);
     float3 local=mapped*relief;
     if(abs(_Biome-2)<.2)local=lerp(local,col,.17);
     if(!clouds)local=lerp(local,rock*max(.24,dot(mapped,float3(.3,.55,.15)))*1.5,cliff*.22);
     o.Albedo=SurveyAlbedo(normalize(i.worldPos),i.terrain.xy,local,mapped*.90);
     o.Smoothness=abs(_Biome-10)<.2?.24:.06;return;
   }
   if(_Biome>4.5){float drift=_PlanetOneSeconds*.0007;
     float curl=noise(uv*.19+drift)*.13+noise(uv*.44-drift)*.045;
     float latitude=radial.y+curl*.38;
     float band=.5+.5*sin(latitude*36+sin(latitude*13));
     float3 clouds=sampleBiome(float2(radial.x*.31+radial.z*.19+drift,latitude*1.65),float2(1,0));
     col=lerp(float3(.39,.21,.13),float3(.88,.71,.50),smoothstep(.2,.8,band))*(.7+.4*clouds);
     col=SurveyAlbedo(normalize(i.worldPos),i.terrain.xy,col,lerp(float3(.45,.28,.18),float3(.75,.59,.42),band));
     o.Albedo=col*.94;o.Emission=col*.055;o.Smoothness=0;return;}
   float3 coarse=_Biome<.5?float3(.40,.39,.36):_Biome<1.5?float3(.67,.47,.29):
       _Biome<3.5?float3(.35,.43,.27):float3(.71,.81,.86);
   o.Albedo=SurveyAlbedo(normalize(i.worldPos),i.terrain.xy,col,coarse*(.87+.22*macro));o.Smoothness=_Biome>3.5 && _Biome<4.5?.26:.07;o.Metallic=0;
 }
 void surf(Input i,inout SurfaceOutputStandard o){localSurface(i,o);BlendOrbitAlbedo(i.worldPos,o);}
 ENDCG
 } Fallback "Diffuse"
}
