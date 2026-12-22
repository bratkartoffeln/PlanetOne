using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private float globeRadius;
        private Material globeAir,weatherMaterial;
        private MeshCollider cloudCollider;
        private MeshRenderer terrainShadowRenderer;
        private Transform atmosphereShell;
        private PlanetState surfacePlanet;
        private GameObject[] depositViews;
        private const float RowHeight=.866025404f;
        internal bool HasPlanetTerrain {get{return openPlanetId!=0 && reliefCollider!=null;}}
        private float ReliefScale {get{return PlanetEnvironment.Airborne(surfacePlanet)?.32f:surfacePlanet.Solar!=null?.23f:.64f;}}
        // Two square charts meet on the equator. Each geographic pole lies
        // inside a chart, where its six local directions have equal scale.
        internal static Vector3 GlobeNormal(PlanetState p,float wx,float row)
        {
            var n=PlanetGeography.Direction(p,wx,row);
            return new Vector3((float)n.X,(float)n.Y,(float)n.Z);
        }

        private Quaternion cameraSurfaceBasis,grabBasis,grabCameraRotation;
        private Quaternion? carriedBasis;
        private Vector3 grabOrigin,grabDirection,grabRaySlope;
        private float grabSlopePerPixel;
        private float grabRadius,grabPixelSize,grabSide,focusRadius;

        private Vector2 globePointer,globeDrawn,globeVelocity,lastDragStep;
        private bool globeMoving;
        private float stationarySeconds;
        private bool pointerChanged,heldPointerStill;
        private bool flyingToHeadquarters;
        private Quaternion hqStartBasis,hqEndBasis;
        private Vector2 hqStartFraming;
        private Vector3 hqFocus;
        private float hqStartTime,hqStartZoom,hqStartRadius;
        private void FlyToHeadquarters(Vector3 focus)
        {
            globeMoving=false;surfaceWheelTarget=null;wheelLandmark=null;
            followedLaunch=null;launchCameraOffset=Vector3.zero;
            hqFocus=focus;hqStartBasis=cameraSurfaceBasis;hqEndBasis=SurfaceBasis(surfacePlanet,focus);
            hqStartFraming=wheelFraming;hqStartZoom=surfaceZoom;hqStartRadius=focusRadius;
            hqStartTime=Time.unscaledTime;flyingToHeadquarters=true;
        }
        private void UpdateHeadquartersFlight()
        {
            if(!flyingToHeadquarters)return;
            float t=Mathf.SmoothStep(0,1,(Time.unscaledTime-hqStartTime)/.8f);
            carriedBasis=Quaternion.Slerp(hqStartBasis,hqEndBasis,t);
            var n=carriedBasis.Value*Vector3.up;
            var at=PlanetGeography.SurfacePoint(surfacePlanet,new GlobeDirection(n.x,n.y,n.z));
            surfaceFocus=new Vector3((float)at.X,ReliefHeight((float)at.X,(float)at.Y),(float)at.Y);
            surfaceZoom=Mathf.Lerp(hqStartZoom,DefaultColonyZoom,t);
            wheelFraming=Vector2.Lerp(hqStartFraming,Vector2.zero,t);
            focusRadius=Mathf.Lerp(hqStartRadius,globeRadius+ReliefHeight(hqFocus.x,hqFocus.z)*ReliefScale,t);
            if(t>=1){SetSurfaceFocus(hqFocus);return;}
            UpdateCamera();
        }

        private void BeginGlobeGrab(Vector2 pointer)
        {
            flyingToHeadquarters=false;
            surfaceWheelTarget=null;
            globeMoving=false;
            globeDrawn=globePointer=pointer;
            globeVelocity=Vector2.zero;
            stationarySeconds=0;pointerChanged=false;heldPointerStill=false;
            grabCameraRotation=sceneCamera.transform.rotation;
            grabPixelSize=sceneCamera.orthographicSize*2/sceneCamera.pixelHeight;
            var ray=sceneCamera.ScreenPointToRay(pointer);
            grabOrigin=ray.origin;
            grabSlopePerPixel=sceneCamera.orthographic?0:2*Mathf.Tan(sceneCamera.fieldOfView*Mathf.Deg2Rad*.5f)/sceneCamera.pixelHeight;
            if(grabSlopePerPixel>0)
            {
                grabOrigin=sceneCamera.transform.position;
                grabRaySlope=ray.direction/Vector3.Dot(ray.direction,sceneCamera.transform.forward);
            }
            // A gas colony's command plane is above the cloud deck that the player sees.
            bool touched=SurfaceNavigationHit(ray,out var contact);
            grabRadius=touched?contact.point.magnitude:globeRadius;
            // The crest of a mountain can still be visible just beyond the mathematical limb.
            grabSide=touched && Vector3.Dot(contact.point,ray.direction)>0?1:-1;
            grabBasis=cameraSurfaceBasis;
            grabDirection=touched?contact.point.normalized:GrabDirection(Vector2.zero);
        }

        // Use the projection captured at mouse-down and the radius of the grabbed feature.
        // Past the limb the virtual continuation lets a long stroke keep turning the globe.
        private Vector3 GrabDirection(Vector2 pixelDelta)
        {
            Vector3 direction=grabCameraRotation*Vector3.forward;
            Vector3 origin=grabOrigin+grabCameraRotation*new Vector3(pixelDelta.x*grabPixelSize,pixelDelta.y*grabPixelSize,0);
            if(grabSlopePerPixel>0)
            {
                origin=grabOrigin;
                direction=(grabRaySlope+grabCameraRotation*new Vector3(pixelDelta.x,pixelDelta.y,0)*grabSlopePerPixel).normalized;
            }
            Vector3 foot=Vector3.ProjectOnPlane(origin,direction);
            float distance=foot.magnitude;
            if(distance<=grabRadius)return (foot+direction*grabSide*Mathf.Sqrt(Mathf.Max(0,grabRadius*grabRadius-distance*distance)))/grabRadius;
            float angle=Mathf.Atan((distance-grabRadius)/grabRadius);
            return foot.normalized*Mathf.Cos(angle)-direction*grabSide*Mathf.Sin(angle);
        }

        private void DragGlobe(Vector2 pointer)
        {
            heldPointerStill=pointer==globePointer;
            if(heldPointerStill)return;
            globeMoving=true;
            lastDragStep=pointer-globePointer;
            globePointer=pointer;
            stationarySeconds=0;pointerChanged=true;
        }

        private void ReleaseGlobeGrab(bool stopped)
        {
            if(!globeMoving)return;
            // A stationary release brakes at the pose actually on screen.
            float flick=Mathf.InverseLerp(.055f,.015f,stationarySeconds);
            if(stopped || flick<=0){globeMoving=false;return;}
            var direction=lastDragStep.normalized;
            float speed=Mathf.Max(0,Vector2.Dot(globeVelocity,direction));
            globePointer+=direction*Mathf.Min(5,speed*.027f)*flick;
        }

        internal void AdvanceGlobeGrab(float seconds)
        {
            if(!globeMoving || seconds<=0)return;
            if(!pointerChanged)stationarySeconds+=seconds;
            pointerChanged=false;
            globeDrawn=Vector2.SmoothDamp(globeDrawn,globePointer,ref globeVelocity,.075f,Mathf.Infinity,Mathf.Min(seconds,.08f));
            if((globeDrawn-globePointer).sqrMagnitude<.0004f && globeVelocity.sqrMagnitude<1)
            {globeDrawn=globePointer;globeVelocity=Vector2.zero;globeMoving=false;}
            Quaternion turn=Quaternion.FromToRotation(GrabDirection(globeDrawn-spacePanStart),grabDirection);
            SetCarriedBasis(turn*grabBasis);
            followedLaunch=null;launchCameraOffset=Vector3.zero;
            UpdateCamera();
        }

        private void SetCarriedBasis(Quaternion basis)
        {
            carriedBasis=basis;
            var normal=basis*Vector3.up;
            // Recover continuous chart coordinates for the radar, keyboard and subsequent zoom.
            var ray=new Ray(normal*(maximumSurfaceRadius+12),-normal);
            if(SurfaceHit(ray,out var hit))
            {
                var uv=hit.textureCoord;
                surfaceFocus=new Vector3(uv.x,ReliefHeight(uv.x,uv.y),uv.y);
            }
        }

        internal Vector3 ProjectSurface(Vector3 chart)
        {
            if(surfacePlanet==null)return chart;
            return GlobeNormal(surfacePlanet,chart.x,chart.z/RowHeight)*(globeRadius+chart.y*ReliefScale);
        }

        internal Matrix4x4 ColonyModelFrame(Vector3 at,Quaternion orientation,bool seated,bool airborne)
        {
            Vector3 radial=GlobeNormal(surfacePlanet,at.x,at.z/RowHeight);
            Vector3 forward=seated?Vector3.ProjectOnPlane(orientation*Vector3.forward,Vector3.up).normalized:Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            Vector3 Surface(Vector3 p)
            {
                p.y=ReliefHeight(p.x,p.z);
                return airborne?ProjectSurface(p):TerrainPoint(p);
            }
            const float span=.20f;
            Vector3 along=Surface(at+forward*span)-Surface(at-forward*span);
            Vector3 across=Surface(at+right*span)-Surface(at-right*span);
            Vector3 up=airborne?radial:Vector3.Cross(along,across).normalized;
            if(Vector3.Dot(up,radial)<.35f)up=radial;
            along=Vector3.ProjectOnPlane(along,up);
            if(along.sqrMagnitude<.000001f)along=Vector3.Cross(across,up);
            if(along.sqrMagnitude<.000001f)along=Vector3.Cross(Mathf.Abs(up.y)<.9f?Vector3.up:Vector3.right,up);
            Quaternion turn=Quaternion.LookRotation(along,up)*(seated?Quaternion.Inverse(orientation):Quaternion.identity);
            Vector3 basePoint=!seated && !airborne?SurveySurfacePoint(at,radial):Surface(at);
            Vector3 anchor=basePoint+radial*((at.y-ReliefHeight(at.x,at.z))*(airborne?ReliefScale:1f));
            return Matrix4x4.TRS(anchor-turn*at,turn,Vector3.one);
        }

        private Vector3 SurveySurfacePoint(Vector3 chart,Vector3 radial)
        {
            // The visible grid uses physical ray directions. Interpolating chart vertices
            // can shift a rigid building sideways, especially near a chart fold.
            var ray=new Ray(radial*(maximumSurfaceRadius+8),-radial);
            return SurfaceHit(ray,out var hit)?hit.point:radial*TerrainPoint(chart).magnitude;
        }

        private void BindColonyModel(Transform root,bool seated=false,bool mobile=false,bool radial=false)
        {
            root.gameObject.AddComponent<ColonyModelAnchor>().Initialize(this,seated&&!AtmosphereSurface,radial||AtmosphereSurface,mobile);
        }

        internal Vector3 ModelScreen(Transform model,Vector3 chartPoint)
        {
            return model.TryGetComponent<ColonyModelAnchor>(out var anchor)
                ?SurfacePixel(anchor.Frame.MultiplyPoint3x4(chartPoint)):WorldScreen(chartPoint);
        }

        // All coordinates passed by the colony simulation and animations are in
        // the odd-row chart. The mesh, picking, and model shaders use this projection.
        internal Vector3 WorldScreen(Vector3 chart)
        {
            if(openPlanetId==0 || surfacePlanet==null)return sceneCamera.WorldToScreenPoint(chart);
            return SurfacePixel(ProjectSurface(chart));
        }

        private Vector3 SurfacePixel(Vector3 p)
        {
            var pixel=sceneCamera.WorldToScreenPoint(p);
            Vector3 eye=sceneCamera.orthographic?-sceneCamera.transform.forward:(sceneCamera.transform.position-p).normalized;
            if(Vector3.Dot(p,eye)<-.02f*globeRadius)pixel.z=-1;
            return pixel;
        }

        private void BeginPlanetRender(Camera camera)
        {
            if(camera!=sceneCamera || renderingFlightSystem || surfacePlanet==null || openPlanetId==0)return;
            var orbit=celestialMaterials[surfacePlanet.Id];
            Shader.SetGlobalTexture("_GroundOrbitMap",orbit.mainTexture);
            Shader.SetGlobalTexture("_GroundRingMap",orbit.GetTexture("_RingMap"));
            Shader.SetGlobalVector("_GroundRings",orbit.GetVector("_Rings"));
            Shader.SetGlobalFloat("_GroundOrbitRow",orbit.GetFloat("_Row"));
            Shader.SetGlobalFloat("_GroundOrbitWhole",orbit.GetFloat("_WholeMap"));
            float farMap=.68f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,24,surfaceZoom));
            float orbitalBlend=Mathf.Lerp(1,farMap,GroundApproach);
            Shader.SetGlobalFloat("_GroundOrbitBlend",orbitalBlend);
            Shader.SetGlobalFloat("_GroundWeatherSeed",orbit.GetFloat("_WeatherSeed"));
            if(weatherMaterial!=null)
                weatherMaterial.SetFloat("_CloudOpacity",Mathf.Lerp(.12f,.78f,Mathf.InverseLerp(6,19,surfaceZoom))*(1-orbitalBlend));
            Shader.SetGlobalFloat("_SurveyDetail",1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,21,surfaceZoom)));
            Shader.SetGlobalFloat("_TerrainShadowOffset",Mathf.Clamp(sceneCamera.orthographicSize*.004f,.015f,.22f));
            Shader.SetGlobalVector("_PlanetChart",new Vector4(surfacePlanet.Width,surfacePlanet.Height,globeRadius,ReliefScale));
        }

        private void EndPlanetRender(Camera camera)
        {
            if(camera!=sceneCamera || renderingFlightSystem)return;
            Shader.SetGlobalVector("_PlanetChart",Vector4.zero);
            if(openPlanetId!=0 && surfacePlanet!=null)
            {
                UpdateFlareVisibility();
                if(ColonyFlareVisibility>0)DrawColonyFlare();
            }
        }

        private void CreateSurfaceAtmosphere(PlanetState p)
        {
            var rings=AddPlanetRings(p,surfaceRoot);
            if(rings!=null)rings.localScale=Vector3.one*(2*globeRadius);
            if(PlanetEnvironment.HasAtmosphere(p.Kind))
            {
                var shell=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(shell.GetComponent<Collider>());
                shell.name="Atmosphärensaum";shell.transform.SetParent(surfaceRoot,false);
                float depth=PlanetEnvironment.Airborne(p)?.049f:p.Kind==PlanetKind.Ice?.019f:.032f;
                atmosphereShell=shell.transform;
                shell.transform.localScale=Vector3.one*(2*(maximumSurfaceRadius+globeRadius*depth)*1.01f);
                globeAir=new Material(Resources.Load<Shader>("AtmosphereGlow"));
                globeAir.SetFloat("_ColonyShell",1);
                if(p.Kind==PlanetKind.Temperate)
                {
                    var clouds=new GameObject("Wolkenschicht");clouds.transform.SetParent(surfaceRoot,false);
                    clouds.transform.localScale=Vector3.one*(2*(maximumSurfaceRadius+globeRadius*.018f+.12f));
                    clouds.AddComponent<MeshFilter>().sharedMesh=shell.GetComponent<MeshFilter>().sharedMesh;
                    weatherMaterial=new Material(Resources.Load<Shader>("TemperateClouds"));
                    weatherMaterial.SetFloat("_WeatherSeed",celestialMaterials[p.Id].GetFloat("_WeatherSeed"));
                    var layer=clouds.AddComponent<MeshRenderer>();layer.sharedMaterial=weatherMaterial;
                    layer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    clouds.AddComponent<OwnedBiomeMaterial>().Material=weatherMaterial;
                }
                globeAir.SetColor("_Color",p.Solar!=null?SolarAirColor(p):p.Kind==PlanetKind.Desert || p.Kind==PlanetKind.GasGiant?
                    new Color(1,.65f,.35f,.83f):new Color(.31f,.70f,1,.92f));
                shell.GetComponent<Renderer>().sharedMaterial=globeAir;
            }
        }

        private void ClearSurfaceGlobe()
        {
            FinishTerrainColliderBake();
            ResetBiomeScenery();
            wheelFraming=Vector2.zero;
            globeMoving=false;carriedBasis=null;surfaceWheelTarget=null;geography=null;surfaceHeights=null;riverTriangles=null;riverVertexStart=null;seaTriangleSource=null;terrainVertices=null;seaVertices=null;seaCollider=null;cloudCollider=null;terrainShadowRenderer=null;depositViews=null;surfacePlanet=null;atmosphereShell=null;
            weatherMaterial=null;
            if(globeAir!=null)Destroy(globeAir);globeAir=null;
            ClearSurfaceSight();
            if(sceneCamera!=null)sceneCamera.ResetCullingMatrix();
        }

        private const float DefaultColonyZoom=6.2f;
        internal static float ColonyRadius(PlanetState planet){return (float)PlanetGrid.SurfaceRadius(planet);}

        private static float SurfaceOrthoSize(PlanetState planet,float zoom)
        {
            float radius=ColonyRadius(planet);
            float farSize=radius*1.30f;
            float t=Mathf.InverseLerp(3,24,zoom);
            float exponent=Mathf.Clamp(21/(farSize-2.7f),.8f,4);
            float size=Mathf.Lerp(2.7f,farSize,1-Mathf.Pow(1-t,exponent));
            if(planet.Solar!=null)
            {
                float extent=(float)(RingBoundsKm(planet.SolarCatalogueId).y/planet.Solar.RadiusKm)*radius;
                size+=Mathf.Max(0,extent*1.08f-farSize)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(14,24,zoom));
            }
            return size;
        }

        private static Quaternion SurfaceBasis(PlanetState p,Vector3 chart)
        {
            float row=Mathf.Clamp(chart.z/RowHeight,0,p.Height-1);
            Vector3 n=GlobeNormal(p,chart.x,row);
            const float span=.02f;
            Vector3 right=GlobeNormal(p,chart.x+RowHeight*span,row+.5f*span/RowHeight)
                -GlobeNormal(p,chart.x-RowHeight*span,row-.5f*span/RowHeight);
            return Quaternion.LookRotation(Vector3.Cross(right,n),n)*Quaternion.AngleAxis(30,Vector3.up);
        }

        private void AimSurfaceCamera(PlanetState p)
        {
            var chart=surfaceFocus+launchCameraOffset;
            cameraSurfaceBasis=carriedBasis??SurfaceBasis(p,chart);
            float orbit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,23,surfaceZoom));
            var rotation=cameraSurfaceBasis*Quaternion.Euler(Mathf.Lerp(cameraPitch,90,orbit),WorldCameraYaw,0);
            float level=seaVertices!=null?Mathf.Max(0,chart.y):chart.y;
            if(!carriedBasis.HasValue)focusRadius=globeRadius+level*ReliefScale;
            var target=cameraSurfaceBasis*Vector3.up*focusRadius;
            target+=rotation*new Vector3(wheelFraming.x,wheelFraming.y,0);
            if(viewFlightActive)
            {
                rotation=Quaternion.Inverse(planetViews[p.Id].rotation)*FlightBearing();
                float approach=GroundApproach;
                var tangent=Vector3.ProjectOnPlane(rotation*Vector3.up,target.normalized);
                target=target*approach+tangent*(globeRadius*.44f*approach*(1-approach));
            }
            float distance=globeRadius+30;
            if(p.Solar!=null)
                distance=Mathf.Max(distance,(float)(RingBoundsKm(p.SolarCatalogueId).y/p.Solar.RadiusKm)*globeRadius+10);
            sceneCamera.orthographicSize=viewFlightActive?flightSpan*globeRadius:SurfaceOrthoSize(p,surfaceZoom);
            // Same framing at the focus plane. A narrow perspective fades into the registered whole-globe view.
            float slope=.1051f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,20,surfaceZoom)));
            sceneCamera.orthographic=slope<.002f;
            if(!sceneCamera.orthographic)
            {
                distance=sceneCamera.orthographicSize/slope;
                sceneCamera.fieldOfView=2*Mathf.Atan(slope)*Mathf.Rad2Deg;
            }
            float near=Mathf.Max(.1f,distance-4*globeRadius-30);
            float reliefMargin=Mathf.Max(0,maximumSurfaceRadius-focusRadius)+4;
            float visibleDepth=Mathf.Max(12,sceneCamera.orthographicSize*3.2f+reliefMargin);
            // Keep the near cascades around the actual play area. A large empty
            // interval in front of the globe wastes shadow-map precision.
            float closeDetail=viewFlightActive?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,13,surfaceZoom));
            sceneCamera.nearClipPlane=Mathf.Lerp(near,Mathf.Max(near,distance-visibleDepth),closeDetail);
            sceneCamera.farClipPlane=Mathf.Max(Mathf.Max(1400,spaceExtent*5),distance+5*globeRadius+30);
            QualitySettings.shadowDistance=Mathf.Min(sceneCamera.farClipPlane,Mathf.Max(70,distance+visibleDepth));
            // Globe-wide terrain self-shadow maps lose precision when viewed
            // from far above. Keep the terrain receiving model shadows at all
            // zoom levels, but limit its own caster to the detailed ground view.
            if(terrainShadowRenderer!=null)
            {
                var mode=terrainShadowRenderer.shadowCastingMode;
                if(sceneCamera.orthographicSize>24 || viewFlightActive)mode=UnityEngine.Rendering.ShadowCastingMode.Off;
                else if(sceneCamera.orthographicSize<20)mode=UnityEngine.Rendering.ShadowCastingMode.On;
                if(terrainShadowRenderer.shadowCastingMode!=mode)terrainShadowRenderer.shadowCastingMode=mode;
            }
            sceneCamera.transform.SetPositionAndRotation(target-rotation*Vector3.forward*distance,rotation);
            // Unity culls model bounds before their vertex shaders place them
            // on the sphere. Include both the authoring chart and the rendered body.
            float extent=p.Width+24;
            sceneCamera.cullingMatrix=Matrix4x4.Ortho(-extent,extent,-extent,extent,-extent,extent);
            if(atmosphereShell!=null)
                globeAir.SetFloat("_SurfaceOpacity",.25f+.75f*orbit);
        }

        private Vector3? wheelLandmark;
        private Vector2 wheelPointer,wheelFraming;
        private float wheelSide;

        internal void SetColonyZoom(float zoom){globeMoving=false;surfaceWheelTarget=null;wheelFraming=Vector2.zero;surfaceZoom=Mathf.Clamp(zoom,3,24);UpdateCamera();}

        internal void ZoomColonyWheel(float steps,Vector2? pointer=null)
        {
            flyingToHeadquarters=false;
            globeMoving=false;
            wheelLandmark=null;
            if(pointer.HasValue)
            {
                var ray=sceneCamera.ScreenPointToRay(pointer.Value);
                if(SurfaceNavigationHit(ray,out var contact))
                {
                    wheelLandmark=contact.point;wheelPointer=pointer.Value;
                    wheelSide=Vector3.Dot(contact.point,ray.direction)>0?1:-1;
                }
            }
            AddWheelImpulse(ref surfaceWheelTarget,surfaceZoom,steps,steps>0?.92f:.88f,3,24);
        }

        private void UpdateSurfaceWheel()
        {
            if(!surfaceWheelTarget.HasValue)return;
            if(viewFlightActive || followedLaunch!=null || menuOpen || settingsOpen || ResearchTreeOpen){surfaceWheelTarget=null;return;}
            surfaceZoom=AdvanceWheelZoom(surfaceZoom,ref surfaceWheelTarget);
            if(wheelLandmark.HasValue)
            {
                wheelFraming=Vector2.zero;
                AimSurfaceCamera(surfacePlanet);
                var ray=sceneCamera.ScreenPointToRay(wheelPointer);
                var foot=Vector3.ProjectOnPlane(ray.origin,ray.direction);
                Vector3 anchor=wheelLandmark.Value;
                float depth=Mathf.Sqrt(Mathf.Max(0,anchor.sqrMagnitude-foot.sqrMagnitude));
                Vector3 underPointer=foot+wheelSide*depth*ray.direction;
                SetCarriedBasis(Quaternion.FromToRotation(underPointer,anchor)*cameraSurfaceBasis);
                AimSurfaceCamera(surfacePlanet);
                // At the limb the smaller projected globe can no longer reach the pointer
                // by rotation alone. Translate the framing by the residual screen distance.
                Vector2 error=(Vector2)sceneCamera.WorldToScreenPoint(anchor)-wheelPointer;
                float span=sceneCamera.orthographic?sceneCamera.orthographicSize:
                    sceneCamera.WorldToScreenPoint(anchor).z*Mathf.Tan(sceneCamera.fieldOfView*Mathf.Deg2Rad*.5f);
                wheelFraming=error*(2*span/sceneCamera.pixelHeight);
            }
            UpdateCamera();
        }

        internal bool SurfaceNavigationHit(Ray ray,out RaycastHit hit)
        {
            return cloudCollider!=null ? cloudCollider.Raycast(ray,out hit,sceneCamera.farClipPlane) : SurfaceHit(ray,out hit);
        }

        private bool SurfaceHit(Ray ray,out RaycastHit hit)
        {
            hit=default;
            bool found=reliefCollider!=null && reliefCollider.Raycast(ray,out hit,sceneCamera.farClipPlane);
            if(seaCollider!=null && seaCollider.Raycast(ray,out var sea,sceneCamera.farClipPlane) && (!found || sea.distance<hit.distance))
            {hit=sea;return true;}
            return found;
        }

        private GridCell GlobePick(Vector2 screen)
        {
            if(!SurfaceHit(sceneCamera.ScreenPointToRay(screen),out var hit))
                return new GridCell(-1,-1);
            int triangle=hit.collider==seaCollider?seaTriangleSource[hit.triangleIndex]:hit.triangleIndex;
            if(riverTriangles!=null)triangle=riverTriangles[triangle];
            int cell=triangle/TrianglesPerTerrainCell;
            return new GridCell(cell%surfacePlanet.Width,cell/surfacePlanet.Width);
        }
    }
}
