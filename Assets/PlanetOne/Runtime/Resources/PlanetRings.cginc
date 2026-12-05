#ifndef PLANET_ONE_RINGS
#define PLANET_ONE_RINGS
   float band(float r,float centre,float width,float pixel){
     float lo=max(r-.5*pixel,centre-.5*width),hi=min(r+.5*pixel,centre+.5*width);
     return saturate((hi-lo)/pixel);
   }
   fixed4 RingProfile(sampler2D profile,float2 uv,float4 bounds,float id) {
     float r=lerp(bounds.x,bounds.y,uv.x),px=max(1,fwidth(r));
     fixed4 c=tex2D(profile,uv);
     if(id<650){
       float dust=.012*band(r,163000,126000,px)+.12*band(r,125750,6700,px);
       c=fixed4(.65,.56,.47,dust);
     }else if(id>750 && id<850){
       float dust=.022*band(r,39600,3500,px)+.6*band(r,44718,8.5,px)+.6*band(r,45661,9.5,px)
                 +.6*band(r,48300,4.6,px)+.95*band(r,51149,58,px);
       c=fixed4(.53,.53,.52,dust);
     }else if(id>850){
       float dust=.017*band(r,42000,2000,px)+.016*band(r,55200,4000,px)
                 +.34*band(r,53200,100,px)+.52*band(r,62933,15,px);
       c=fixed4(.52,.48,.46,dust);
     }
     return c;
   }
   // Sample the illuminated ring plane along a ray from the surface to the star.
   float RingTransmission(sampler2D profile,float4 rings,float3 n,float3 sun) {
     if(rings.z==0 || abs(sun.y)<.00001)return 1;
     float travel=-n.y/sun.y;
     if(travel<=0)return 1;
     float distanceKm=length((n+sun*travel).xz)*rings.w;
     float u=(distanceKm-rings.x)/(rings.y-rings.x);
     if(u<=0 || u>=1)return 1;
     return 1-.82*RingProfile(profile,float2(u,.5),rings,rings.z).a;
   }
#endif
