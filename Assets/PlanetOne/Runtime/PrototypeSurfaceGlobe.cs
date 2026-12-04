using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private float globeRadius;
        private Material globeAir;
        private MeshCollider cloudCollider;
        private Transform atmosphereShell;
        private PlanetState surfacePlanet;
        private GameObject[] depositViews;
        private const float RowHeight=.866025404f;
        internal bool HasPlanetTerrain {get{return openPlanetId!=0 && reliefCollider!=null;}}
        private float ReliefScale {get{return PlanetEnvironment.Airborne(surfacePlanet)?.32f:.64f;}}
        // Two square charts meet on the equator. Each geographic pole lies
        // inside a chart, where its six local directions have equal scale.
        internal static Vector3 GlobeNormal(PlanetState p,float wx,float row)
        {
            float t=(row+.5f)/p.Height;
            float topOrigin=((p.Height-1)&1)*.5f-.5f;
            float origin=Mathf.Lerp(-.5f,topOrigin,t);
            float b=2*t-1;
            // Each pair of outer half-hex edges shares the same equatorial arc.
            if(row<0 || row>p.Height-1)
            {
                bool north=row>0;int edge=north?p.Height-1:0;
                float col=wx-(edge&1)*.5f;
                float halfRow=(2f/3)*(1-Mathf.Abs(col-Mathf.Round(col)));
                float cap=Mathf.Clamp01(Mathf.Abs(row-edge)/halfRow);
                float mid=(edge+.5f)/p.Height;
                origin=Mathf.Lerp(Mathf.Lerp(-.5f,topOrigin,mid),north?topOrigin:-.5f,cap);
                b=Mathf.Lerp(2*mid-1,north?1:-1,cap);
            }
            float strip=4*Mathf.Repeat((wx-origin)/p.Width,1);
            float side=strip<2?1:-1;
            float a=strip<2?strip-1:3-strip;

            // Concentric square-to-disk directions keep the corners open. The
            // elliptical inner disk preserves the nearly regular polar lattice.
            float r,angle;
            if(Mathf.Abs(a)>Mathf.Abs(b)){r=a;angle=(Mathf.PI/4)*b/a;}
            else if(b!=0){r=b;angle=Mathf.PI/2-(Mathf.PI/4)*a/b;}
            else return new Vector3(0,side,0);
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.90f,Mathf.Abs(r)));
            float u=Mathf.Lerp(a*Mathf.Sqrt(1-b*b*.5f),r*Mathf.Cos(angle),blend);
            float v=Mathf.Lerp(b*Mathf.Sqrt(1-a*a*.5f),r*Mathf.Sin(angle),blend);
            float radius=Mathf.Sqrt(u*u+v*v);
            float arc=1.2f*Mathf.Asin(radius/Mathf.Sqrt(2))+.8f*Mathf.Atan(radius);
            float lift=Mathf.Sin(arc)/radius;
            return new Vector3(-v*lift,side*Mathf.Cos(arc),u*lift);
        }

        private Quaternion cameraSurfaceBasis,grabBasis,grabCameraRotation;
        private Quaternion? carriedBasis;
        private Vector3 grabOrigin,grabDirection;
        private float grabRadius,grabPixelSize,grabSide,focusRadius;

        private void BeginGlobeGrab(Vector2 pointer)
        {
            surfaceWheelTarget=null;
            grabCameraRotation=sceneCamera.transform.rotation;
            grabPixelSize=sceneCamera.orthographicSize*2/sceneCamera.pixelHeight;
            var ray=sceneCamera.ScreenPointToRay(pointer);
            grabOrigin=ray.origin;
            // A gas colony's command plane is above the cloud deck that the player sees.
            bool touched=cloudCollider!=null?cloudCollider.Raycast(ray,out var contact,300):SurfaceHit(ray,out contact);
            grabRadius=touched?contact.point.magnitude:globeRadius;
            // The crest of a mountain can still be visible just beyond the mathematical limb.
            grabSide=touched && Vector3.Dot(contact.point,ray.direction)>0?1:-1;
            grabBasis=cameraSurfaceBasis;
            grabDirection=touched?contact.point.normalized:GrabDirection(Vector2.zero);
        }

        // Orthographic trackball at the radius of the actual feature that was grabbed.
        // Past the limb the virtual continuation lets a long stroke keep turning the globe.
        private Vector3 GrabDirection(Vector2 pixelDelta)
        {
            Vector3 direction=grabCameraRotation*Vector3.forward;
            Vector3 origin=grabOrigin+grabCameraRotation*new Vector3(pixelDelta.x*grabPixelSize,pixelDelta.y*grabPixelSize,0);
            Vector3 foot=Vector3.ProjectOnPlane(origin,direction);
            float distance=foot.magnitude;
            if(distance<=grabRadius)return (foot+direction*grabSide*Mathf.Sqrt(Mathf.Max(0,grabRadius*grabRadius-distance*distance)))/grabRadius;
            float angle=Mathf.Atan((distance-grabRadius)/grabRadius);
            return foot.normalized*Mathf.Cos(angle)-direction*grabSide*Mathf.Sin(angle);
        }

        private void DragGlobe(Vector2 pointer)
        {
            Quaternion turn=Quaternion.FromToRotation(GrabDirection(pointer-spacePanStart),grabDirection);
            carriedBasis=turn*grabBasis;
            var normal=carriedBasis.Value*Vector3.up;
            // Recover continuous chart coordinates for the radar, keyboard and subsequent zoom.
            var ray=new Ray(normal*(maximumSurfaceRadius+12),-normal);
            if(SurfaceHit(ray,out var hit))
            {
                var uv=hit.textureCoord;
                surfaceFocus=new Vector3(uv.x,ReliefHeight(uv.x,uv.y),uv.y);
            }
            followedLaunch=null;launchCameraOffset=Vector3.zero;
            UpdateCamera();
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
            Vector3 anchor=Surface(at)+radial*((at.y-ReliefHeight(at.x,at.z))*(airborne?ReliefScale:1f));
            return Matrix4x4.TRS(anchor-turn*at,turn,Vector3.one);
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
            if(Vector3.Dot(p,-sceneCamera.transform.forward)<-.02f*globeRadius)pixel.z=-1;
            return pixel;
        }

        private void BeginPlanetRender(Camera camera)
        {
            if(camera!=sceneCamera || surfacePlanet==null || openPlanetId==0)return;
            Shader.SetGlobalVector("_PlanetChart",new Vector4(surfacePlanet.Width,surfacePlanet.Height,globeRadius,ReliefScale));
        }

        private void EndPlanetRender(Camera camera)
        {
            if(camera==sceneCamera)Shader.SetGlobalVector("_PlanetChart",Vector4.zero);
        }

        private void CreateSurfaceAtmosphere(PlanetState p)
        {
            if(p.Kind!=PlanetKind.Rocky)
            {
                var shell=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(shell.GetComponent<Collider>());
                shell.name="Atmosphärensaum";shell.transform.SetParent(surfaceRoot,false);
                float depth=p.Kind==PlanetKind.GasGiant?.049f:p.Kind==PlanetKind.Ice?.019f:.032f;
                atmosphereShell=shell.transform;
                shell.transform.localScale=Vector3.one*(2*(maximumSurfaceRadius+globeRadius*depth)*1.01f);
                globeAir=new Material(Resources.Load<Shader>("AtmosphereGlow"));
                globeAir.SetFloat("_ColonyShell",1);
                globeAir.SetColor("_Color",p.Kind==PlanetKind.Desert || p.Kind==PlanetKind.GasGiant?
                    new Color(1,.65f,.35f,.83f):new Color(.31f,.70f,1,.92f));
                shell.GetComponent<Renderer>().sharedMaterial=globeAir;
            }
        }

        private void ClearSurfaceGlobe()
        {
            carriedBasis=null;surfaceWheelTarget=null;terrainVertices=null;seaVertices=null;seaCollider=null;cloudCollider=null;depositViews=null;surfacePlanet=null;atmosphereShell=null;
            if(globeAir!=null)Destroy(globeAir);globeAir=null;
            ClearSurfaceSight();
            if(sceneCamera!=null)sceneCamera.ResetCullingMatrix();
        }

        private void AimSurfaceCamera(PlanetState p)
        {
            var chart=surfaceFocus+launchCameraOffset;
            float row=Mathf.Clamp(chart.z/RowHeight,0,p.Height-1);
            Vector3 n=GlobeNormal(p,chart.x,row);
            const float span=.02f;
            Vector3 right=GlobeNormal(p,chart.x+RowHeight*span,row+.5f*span/RowHeight)
                -GlobeNormal(p,chart.x-RowHeight*span,row-.5f*span/RowHeight);
            cameraSurfaceBasis=carriedBasis??(Quaternion.LookRotation(Vector3.Cross(right,n),n)*Quaternion.AngleAxis(30,Vector3.up));
            float orbit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,23,surfaceZoom));
            var rotation=cameraSurfaceBasis*Quaternion.Euler(Mathf.Lerp(cameraPitch,90,orbit),WorldCameraYaw,0);
            float level=p.Kind==PlanetKind.Ocean?Mathf.Max(0,chart.y):chart.y;
            if(!carriedBasis.HasValue)focusRadius=globeRadius+level*ReliefScale;
            var target=cameraSurfaceBasis*Vector3.up*focusRadius;
            sceneCamera.transform.SetPositionAndRotation(target-rotation*Vector3.forward*(globeRadius+30),rotation);
            float farSize=globeRadius*1.30f;
            float t=Mathf.InverseLerp(3,24,surfaceZoom);
            float exponent=Mathf.Clamp(21/(farSize-2.7f),.8f,4);
            sceneCamera.orthographicSize=Mathf.Lerp(2.7f,farSize,1-Mathf.Pow(1-t,exponent));
            // Unity culls model bounds before their vertex shaders place them
            // on the sphere. Include both the authoring chart and the rendered body.
            float extent=p.Width+24;
            sceneCamera.cullingMatrix=Matrix4x4.Ortho(-extent,extent,-extent,extent,-extent,extent);
            if(atmosphereShell!=null)
                globeAir.SetFloat("_SurfaceOpacity",.25f+.75f*orbit);
        }

        internal void SetColonyZoom(float zoom){surfaceWheelTarget=null;surfaceZoom=Mathf.Clamp(zoom,3,24);UpdateCamera();}

        internal void ZoomColonyWheel(float steps)
        {
            surfaceWheelTarget=Mathf.Clamp((surfaceWheelTarget??surfaceZoom)*Mathf.Pow(.88f,steps),3,24);
        }

        private void UpdateSurfaceWheel()
        {
            if(!surfaceWheelTarget.HasValue)return;
            if(openPlanetId==0 || viewFlightActive || followedLaunch!=null){surfaceWheelTarget=null;return;}
            float target=surfaceWheelTarget.Value;
            surfaceZoom=Mathf.Lerp(surfaceZoom,target,1-Mathf.Exp(-14*Time.unscaledDeltaTime));
            if(Mathf.Abs(target-surfaceZoom)<.002f){surfaceZoom=target;surfaceWheelTarget=null;}
            UpdateCamera();
        }

        private bool SurfaceHit(Ray ray,out RaycastHit hit)
        {
            hit=default;
            bool found=reliefCollider!=null && reliefCollider.Raycast(ray,out hit,300);
            if(seaCollider!=null && seaCollider.Raycast(ray,out var sea,300) && (!found || sea.distance<hit.distance))
            {hit=sea;return true;}
            return found;
        }

        private GridCell GlobePick(Vector2 screen)
        {
            if(!SurfaceHit(sceneCamera.ScreenPointToRay(screen),out var hit))
                return new GridCell(-1,-1);
            int cell=hit.triangleIndex/TrianglesPerTerrainCell;
            return new GridCell(cell%surfacePlanet.Width,cell/surfacePlanet.Width);
        }
    }
}
