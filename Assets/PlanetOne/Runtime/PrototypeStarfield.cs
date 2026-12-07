using PlanetOne.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const float SkyUnitsPerAu=(float)PlanetOne.Core.PlanetEnvironment.UnitsPerAu*SpaceDistanceScale;
        private const float SkyDistancePerAu=500;
        private const float SkyUnitsPerKm=SkyDistancePerAu/(float)OrbitalMotion.AuKm;
        private const float ColonySkyRadiusScale=2;
        private Transform colonySun;
        private Material colonySunMaterial;
        private readonly System.Collections.Generic.Dictionary<int,Vector3> skyPositions=new System.Collections.Generic.Dictionary<int,Vector3>();
        internal static Vector3 SkyPosition(PlanetOne.Core.SimPoint km)
        {
            double scale=SkyUnitsPerAu/PlanetOne.Core.OrbitalMotion.AuKm;
            return new Vector3((float)(km.X*scale),0,(float)(km.Y*scale));
        }
        private Transform skyRoot,planetPointRoot;
        private readonly System.Collections.Generic.Dictionary<int,Renderer> planetSkyPoints=new System.Collections.Generic.Dictionary<int,Renderer>();
        private readonly MaterialPropertyBlock skyPointStyle=new MaterialPropertyBlock();
        private Camera spaceBackdropCamera;
        private Mesh starfieldMesh;
        private Material starfieldMaterial;
        private Vector3[] backgroundStarPositions;
        internal Camera SpaceBackdropCamera {get{return spaceBackdropCamera;}}
        internal Vector3[] BackgroundStarPositions {get{return backgroundStarPositions;}}

        private void BuildSpaceBackdrop()
        {
            // The universe stays fixed in world space. Only the observer moves and turns.
            skyRoot=new GameObject("Systemhimmel").transform;
            skyRoot.SetParent(transform,false);
            planetPointRoot=new GameObject("Wandelsterne").transform;
            planetPointRoot.SetParent(skyRoot,false);
            planetPointRoot.gameObject.SetActive(false);
            planetSkyPoints.Clear();
            if(colonySunMaterial==null)colonySunMaterial=new Material(Resources.Load<Shader>("ColonySun"));
            colonySun=MakePrimitive(PrimitiveType.Sphere,"Sonnenscheibe",planetPointRoot,Vector3.zero,
                Vector3.one*(2*StellarReference.RadiusKm*SkyUnitsPerKm*ColonySkyRadiusScale),Color.white);
            colonySun.gameObject.layer=29;
            colonySun.GetComponent<Renderer>().sharedMaterial=colonySunMaterial;
            nebulaView=MakePrimitive(PrimitiveType.Sphere,"Sternennebel",skyRoot,Vector3.zero,Vector3.one*44000,Color.white);
            nebulaView.gameObject.layer=29;
            var skyRenderer=nebulaView.GetComponent<Renderer>();skyRenderer.shadowCastingMode=ShadowCastingMode.Off;skyRenderer.receiveShadows=false;
            if(starfieldMesh==null)CreateStarfieldMesh();
            var stars=new GameObject("Sterne in unterschiedlichen Entfernungen");stars.transform.SetParent(skyRoot,false);stars.layer=29;
            stars.AddComponent<MeshFilter>().sharedMesh=starfieldMesh;
            var renderer=stars.AddComponent<MeshRenderer>();renderer.sharedMaterial=starfieldMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            var cameraObject=new GameObject("Perspektivische Hintergrundkamera");cameraObject.transform.SetParent(skyRoot,false);
            spaceBackdropCamera=cameraObject.AddComponent<Camera>();spaceBackdropCamera.depth=sceneCamera.depth-1;
            spaceBackdropCamera.cullingMask=1<<29;spaceBackdropCamera.clearFlags=CameraClearFlags.SolidColor;
            spaceBackdropCamera.backgroundColor=new Color(0.002f,0.004f,0.009f);
            spaceBackdropCamera.nearClipPlane=1;spaceBackdropCamera.farClipPlane=50000;
            spaceBackdropCamera.fieldOfView=55;spaceBackdropCamera.allowHDR=false;spaceBackdropCamera.allowMSAA=true;
        }

        private void CreateStarfieldMesh()
        {
            const int count=12000;
            var random=new System.Random(831);
            backgroundStarPositions=new Vector3[count];
            var vertices=new Vector3[count*4];var uv=new Vector2[count*4];var sizes=new Vector2[count*4];var colors=new Color[count*4];var indices=new int[count*6];
            for(int i=0;i<count;i++)
            {
                float height=(float)random.NextDouble()*2-1,azimuth=(float)random.NextDouble()*Mathf.PI*2;
                float radius=900+17100*(i+(float)random.NextDouble())/count;
                float flat=Mathf.Sqrt(1-height*height);
                var position=new Vector3(flat*Mathf.Cos(azimuth),height,flat*Mathf.Sin(azimuth))*radius;
                backgroundStarPositions[i]=position;
                float size=radius*Mathf.Lerp(0.00045f,0.0015f,Mathf.Pow((float)random.NextDouble(),3));
                float temperature=(float)random.NextDouble();
                Color color=Color.Lerp(new Color(0.6f,0.77f,1),new Color(1,0.87f,0.67f),temperature);
                color*=Mathf.Lerp(0.6f,1.5f,(float)random.NextDouble());color.a=1;
                for(int corner=0;corner<4;corner++)
                {int index=i*4+corner;vertices[index]=position;uv[index]=new Vector2(corner==1 || corner==2?1:0,corner>=2?1:0);sizes[index]=new Vector2(size,0);colors[index]=color;}
                int v=i*4,t=i*6;indices[t]=v;indices[t+1]=v+1;indices[t+2]=v+2;indices[t+3]=v;indices[t+4]=v+2;indices[t+5]=v+3;
            }
            starfieldMesh=new Mesh{name="Tiefengestaffelter Sternenhimmel"};starfieldMesh.vertices=vertices;starfieldMesh.uv=uv;starfieldMesh.uv2=sizes;starfieldMesh.colors=colors;starfieldMesh.triangles=indices;
            starfieldMesh.bounds=new Bounds(Vector3.zero,Vector3.one*37000);
            starfieldMaterial=new Material(Resources.Load<Shader>("BackgroundStars"));
        }

        private void CreatePlanetSkyPoint(PlanetOne.Core.PlanetState planet)
        {
            var point=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            point.name=planet.Name;point.layer=29;point.transform.SetParent(planetPointRoot,false);
            var collider=point.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            var renderer=point.GetComponent<Renderer>();renderer.sharedMaterial=celestialMaterials[planet.Id];
            skyPointStyle.SetFloat("_ColonySkyBody",1);
            renderer.SetPropertyBlock(skyPointStyle);
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            AddPlanetRings(planet,point.transform);
            planetSkyPoints.Add(planet.Id,renderer);
        }

        private Material colonyFlare;
        private Vector2 flarePosition;
        private float unobscuredSun;

        private void DrawColonyFlare()
        {
            if(colonyFlare==null)colonyFlare=new Material(Resources.Load<Shader>("ColonyLensFlare"));
            colonyFlare.SetVector("_ColonyFlare",new Vector4(flarePosition.x,flarePosition.y,ColonyFlareVisibility,sceneCamera.aspect));
            if(!colonyFlare.SetPass(0))return;
            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0,0);GL.Vertex3(0,0,0);
            GL.TexCoord2(1,0);GL.Vertex3(1,0,0);
            GL.TexCoord2(1,1);GL.Vertex3(1,1,0);
            GL.TexCoord2(0,1);GL.Vertex3(0,1,0);
            GL.End();
            GL.PopMatrix();
        }

        internal Vector3 ColonySunDirection {get;private set;}
        internal float ColonyFlareVisibility {get;private set;}

        private void UpdateSpaceBackdropCamera()
        {
            if(spaceBackdropCamera==null)return;
            sceneCamera.clearFlags=CameraClearFlags.Depth;
            spaceBackdropCamera.pixelRect=sceneCamera.pixelRect;
            bool colony=openPlanetId!=0 && surfacePlanet!=null;
            if(planetPointRoot.gameObject.activeSelf!=colony)planetPointRoot.gameObject.SetActive(colony);
            spaceBackdropCamera.nearClipPlane=colony?.025f:1;
            if(!colony)
            {
                // Keep foreground-to-star parallax subtle even when the map frames the outer orbits.
                var skyPosition=sceneCamera.transform.position-spaceFocus*.6f;
                spaceBackdropCamera.transform.SetPositionAndRotation(skyPosition,sceneCamera.transform.rotation);
                systemSun.transform.rotation=Quaternion.Euler(48,-35,0);
                Shader.SetGlobalVector("_ColonySkySun",Vector4.zero);
                Shader.SetGlobalFloat("_SkyDaylight",0);
                ColonyFlareVisibility=0;
                return;
            }

            var body=planetViews[openPlanetId];
            var normal=body.rotation*(cameraSurfaceBasis*Vector3.up);
            var observer=skyPositions[openPlanetId]+normal*(float)(PlanetEnvironment.RadiusEarths(surfacePlanet)*
                OrbitalMotion.EarthRadiusKm*SkyUnitsPerAu/OrbitalMotion.AuKm);
            var toStar=centralStar.position-observer;
            var sunward=toStar.normalized;
            ColonySunDirection=body.InverseTransformDirection(sunward);
            systemSun.transform.rotation=Quaternion.LookRotation(-ColonySunDirection);
            Shader.SetGlobalVector("_ColonySunDirection",ColonySunDirection);
            spaceBackdropCamera.transform.SetPositionAndRotation(observer,body.rotation*sceneCamera.transform.rotation);
            float elevation=Vector3.Dot(cameraSurfaceBasis*Vector3.up,ColonySunDirection);
            float daylight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.16f,.26f,elevation));
            Shader.SetGlobalFloat("_SkyDaylight",daylight*(!PlanetOne.Core.PlanetEnvironment.HasAtmosphere(surfacePlanet.Kind)?.24f:1));
            colonySun.position=observer+toStar*(SkyDistancePerAu/SkyUnitsPerAu);
            float sunRadius=colonySun.localScale.x*.5f/Vector3.Distance(colonySun.position,observer);
            Shader.SetGlobalVector("_ColonySkySun",new Vector4(sunward.x,sunward.y,sunward.z,sunRadius));
            UpdatePlanetSkyPoints(observer,toStar,sunRadius);
        }

        private void UpdateFlareVisibility()
        {
            var sunScreen=spaceBackdropCamera.WorldToViewportPoint(centralStar.position);
            // Off-screen captures can have a different aspect from the HUD viewport.
            sunScreen.x=.5f+(sunScreen.x-.5f)*spaceBackdropCamera.aspect/sceneCamera.aspect;
            flarePosition=sunScreen;
            ColonyFlareVisibility=0;
            if(sunScreen.z>0 && sunScreen.x>0 && sunScreen.x<1 && sunScreen.y>0 && sunScreen.y<1)
            {
                // Both cameras share a viewport. Test the actual terrain at the position of the stellar disc.
                var ray=sceneCamera.ViewportPointToRay(sunScreen);
                bool hidden=SurfaceHit(ray,out _) || cloudCollider!=null && cloudCollider.Raycast(ray,out _,sceneCamera.farClipPlane);
                float border=Mathf.Min(Mathf.Min(sunScreen.x,1-sunScreen.x),Mathf.Min(sunScreen.y,1-sunScreen.y));
                if(!hidden)ColonyFlareVisibility=unobscuredSun*Mathf.SmoothStep(0,1,Mathf.Clamp01(border*12));
            }
        }

        private void UpdatePlanetSkyPoints(Vector3 observer,Vector3 observerToStar,float sunRadius)
        {
            unobscuredSun=1;
            foreach(var p in simulation.State.Planets)
            {
                var point=planetSkyPoints[p.Id];
                // The sky shows natural bodies without creating a sensor contact or disclosing a colony.
                point.enabled=p.Id!=openPlanetId;
                if(point.transform.childCount>0)point.transform.GetChild(0).gameObject.SetActive(point.enabled);
                if(!point.enabled)continue;
                var position=skyPositions[p.Id];
                var offset=position-observer;
                point.transform.SetPositionAndRotation(observer+offset*(SkyDistancePerAu/SkyUnitsPerAu),planetViews[p.Id].rotation);
                float radius=(float)(PlanetEnvironment.RadiusEarths(p)*OrbitalMotion.EarthRadiusKm)*SkyUnitsPerKm*ColonySkyRadiusScale;
                point.transform.localScale=Vector3.one*(2*radius);
                if(offset.sqrMagnitude>=observerToStar.sqrMagnitude)continue;
                float angularRadius=radius/Vector3.Distance(observer,point.transform.position);
                float separation=(offset.normalized-observerToStar.normalized).magnitude;
                unobscuredSun=Mathf.Min(unobscuredSun,1-CoveredSunFraction(sunRadius,angularRadius,separation));
            }
        }

        // Intersection area of two apparent discs for the lens flare during a transit.
        private static float CoveredSunFraction(float sun,float body,float distance)
        {
            if(distance>=sun+body)return 0;
            if(distance<=Mathf.Abs(sun-body))return Mathf.Min(1,body*body/(sun*sun));
            float a=Mathf.Acos(Mathf.Clamp((distance*distance+sun*sun-body*body)/(2*distance*sun),-1,1));
            float b=Mathf.Acos(Mathf.Clamp((distance*distance+body*body-sun*sun)/(2*distance*body),-1,1));
            return Mathf.Clamp01((a*sun*sun+b*body*body-distance*sun*Mathf.Sin(a))/(Mathf.PI*sun*sun));
        }

        private static Quaternion MoonSkyPlane(SolarBody moon,SolarBody host)
        {
            // The Moon's reference is the ecliptic. For the giant planets the equator
            // approximates the local Laplace plane. Retrograde motion is already in the anomaly.
            float tilt=host.CatalogueId==399?0:(float)host.Tilt;
            if(tilt>90)tilt-=180;
            float inclination=(float)moon.OrbitInclination;
            if(inclination>90)inclination-=180;
            float node=(float)moon.AscendingNode*Mathf.Deg2Rad;
            var axis=new Vector3(Mathf.Cos(node),0,Mathf.Sin(node));
            return Quaternion.AngleAxis(tilt,Vector3.forward)*Quaternion.AngleAxis(-inclination,axis);
        }

        internal static Quaternion PlanetAxialRotation(PlanetOne.Core.PlanetState p,double seconds)
        {
            var body=p.Solar;
            if(body==null)return PlanetAxialRotation(p.Id,seconds,p.Kind);
            if(p.ParentId>0)
            {
                double mean=p.OrbitPhase+(seconds%p.OrbitPeriodSeconds)*PlanetOne.Core.OrbitalMotion.Tau/p.OrbitPeriodSeconds;
                double direction=p.OrbitPeriapsis+(body.RetrogradeOrbit?-mean:mean);
                if(body.CatalogueId==301)
                {
                    // PlanetUV maps selenographic zero (u=.5) to local azimuth 135 degrees.
                    // Aim that meridian toward mean Earth; the true anomaly produces libration.
                    float node=(float)body.AscendingNode*Mathf.Deg2Rad;
                    var lineOfNodes=new Vector3(Mathf.Cos(node),0,Mathf.Sin(node));
                    return Quaternion.AngleAxis(6.68f,lineOfNodes)*
                        Quaternion.AngleAxis(135-(float)(direction*Mathf.Rad2Deg),Vector3.up);
                }
                return Quaternion.Euler(0,-90-(float)(direction*Mathf.Rad2Deg),0);
            }
            double spin=body.SpinPeriodSeconds;
            return Quaternion.Euler(0,0,(float)body.Tilt)*Quaternion.Euler(0,-(float)(360*(seconds%spin)/spin),0);
        }

        internal static Quaternion PlanetAxialRotation(int id,double seconds,PlanetOne.Core.PlanetKind kind=PlanetOne.Core.PlanetKind.Temperate)
        {
            double period=PlanetOne.Core.PlanetEnvironment.RotationSeconds(kind);
            float angle=id*37+(float)((seconds%period)*360/period);
            return Quaternion.Euler(0,0,id==1?12:-8)*Quaternion.Euler(0,angle,0);
        }
    }
}
