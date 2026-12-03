using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const float GlobeThreshold=10f;
        private Transform globeRoot;
        private Mesh globeMesh;
        private MeshCollider globeCollider;
        private Material globeMaterial,globeAir;
        private Texture2D surfaceSight;
        private Color32[] sightPixels;
        private float nextSightUpdate;
        private bool sightDirty=true;
        private long sightTick=-1;
        private int sightFaction;
        private float globeRadius;
        private GameObject[] depositViews;
        private RenderTexture previousSurface;
        private float surfaceBlendStart;
        private const float SurfaceBlendSeconds=.32f;

        private void BeginSurfaceBlend()
        {
            if(viewFlightActive || sceneCamera==null || sceneCamera.pixelHeight<1)return;
            ReleaseSurfaceBlend();
            int w=Mathf.Max(1,sceneCamera.pixelWidth),h=Mathf.Max(1,sceneCamera.pixelHeight);
            previousSurface=RenderTexture.GetTemporary(w,h,24);
            var target=sceneCamera.targetTexture;var rect=sceneCamera.rect;float aspect=sceneCamera.aspect;
            try
            {
                sceneCamera.targetTexture=previousSurface;sceneCamera.rect=new Rect(0,0,1,1);
                sceneCamera.aspect=w/(float)h;sceneCamera.Render();
            }
            finally{sceneCamera.targetTexture=target;sceneCamera.rect=rect;sceneCamera.aspect=aspect;}
            surfaceBlendStart=Time.unscaledTime;
        }

        private void ReleaseSurfaceBlend()
        {
            if(previousSurface!=null)RenderTexture.ReleaseTemporary(previousSurface);
            previousSurface=null;
        }

        private void DrawSurfaceBlend()
        {
            if(previousSurface==null)return;
            float age=(Time.unscaledTime-surfaceBlendStart)/SurfaceBlendSeconds;
            if(age>=1){ReleaseSurfaceBlend();return;}
            var rect=sceneCamera.pixelRect;
            var tint=GUI.color;GUI.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,age));
            GUI.DrawTexture(new Rect(rect.x,Screen.height-rect.yMax,rect.width,rect.height),previousSurface,ScaleMode.StretchToFill);
            GUI.color=tint;
        }

        private void PanColonyFocus(Vector3 delta)
        {
            var p=simulation.FindPlanet(openPlanetId);
            var at=surfaceFocus+delta;
            float row=at.z/(float)HexGrid.RowHeight;
            if(row<0 || row>p.Height-1)
            {
                bool north=row>0;
                row=north?2*(p.Height-1)-row:-row;
                at.x=p.Width-1+(north?(p.Height-1)&1:0)-at.x;
                surfaceYaw=Mathf.Repeat(surfaceYaw+180,360);
            }
            at.x=Mathf.Repeat(at.x,p.Width);
            at.z=row*(float)HexGrid.RowHeight;
            followedLaunch=null;launchCameraOffset=Vector3.zero;
            surfaceFocus=new Vector3(at.x,ReliefHeight(at.x,at.z),at.z);
            UpdateCamera();
        }

        internal bool GlobeVisible { get { return openPlanetId!=0 && surfaceZoom>=GlobeThreshold && globeRoot!=null; } }

        // Two square charts meet on the equator. Each geographic pole lies
        // inside a chart, where its six local directions have equal scale.
        internal static Vector3 GlobeNormal(PlanetState p,float wx,float row)
        {
            float t=(row+.5f)/p.Height;
            float topOrigin=((p.Height-1)&1)*.5f-.5f;
            float origin=Mathf.Lerp(-.5f,topOrigin,t);
            float b=2*t-1;
            // Each pair of outer half-hex edges shares the same equatorial arc.
            if(row<-.001f){origin=-.5f;b=-1;}
            if(row>p.Height-1+.001f){origin=topOrigin;b=1;}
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

        private void GlobeTangents(PlanetState p,out Vector3 alongX,out Vector3 alongZ)
        {
            const float half=.10f;
            float wx=surfaceFocus.x,row=Mathf.Clamp(surfaceFocus.z/(float)HexGrid.RowHeight,0,p.Height-1);
            alongX=(GlobeNormal(p,wx+half,row)-GlobeNormal(p,wx-half,row))*(globeRadius/(2*half));
            float low=Mathf.Max(0,row-half),high=Mathf.Min(p.Height-1,row+half);
            alongZ=(GlobeNormal(p,wx,high)-GlobeNormal(p,wx,low))*(globeRadius/((high-low)*(float)HexGrid.RowHeight));
        }

        private void PrepareSurfaceSight(PlanetState p)
        {
            if(surfaceSight!=null)return;
            surfaceSight=new Texture2D(p.Width,p.Height,TextureFormat.RGBA32,false,true)
                {name="Sensorabdeckung",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            sightPixels=new Color32[p.Width*p.Height];
            Shader.SetGlobalTexture("_ColonySight",surfaceSight);
            Shader.SetGlobalVector("_ColonySize",new Vector4(p.Width,p.Height,1f/p.Width,1f/p.Height));
            sightDirty=true;
        }

        private void RefreshSurfaceSight(PlanetState p)
        {
            PrepareSurfaceSight(p);
            if(!sightDirty && sightFaction==PlayerFactionId && (sightTick==simulation.State.Tick ||
                !simulation.State.Paused && Time.unscaledTime<nextSightUpdate))return;
            nextSightUpdate=Time.unscaledTime+.55f;sightDirty=false;
            sightTick=simulation.State.Tick;sightFaction=PlayerFactionId;
            for(int y=0;y<p.Height;y++)for(int x=0;x<p.Width;x++)
            {
                byte visible=(byte)(simulation.IsCellVisible(p,PlayerFactionId,x,y)?255:0);
                int i=y*p.Width+x;
                sightPixels[i]=new Color32(visible,visible,visible,(byte)(visible==0?145:0));
                if(depositViews!=null && depositViews[i]!=null)depositViews[i].SetActive(visible!=0);
            }
            surfaceSight.SetPixels32(sightPixels);surfaceSight.Apply(false);
        }

        private void BuildGlobe(PlanetState p)
        {
            RefreshSurfaceSight(p);
            globeRadius=p.Width/(2*Mathf.PI);
            globeRoot=new GameObject("Planetenglobus "+p.Name).transform;
            globeRoot.SetParent(transform,false);
            globeRoot.localPosition=new Vector3(0,-1500,0);
            int count=p.Width*p.Height;
            var vertices=new Vector3[count*7];var uv=new Vector2[vertices.Length];
            var cells=new Vector2[vertices.Length];var triangles=new int[count*18];
            for(int y=0;y<p.Height;y++)for(int x=0;x<p.Width;x++)
            {
                int cell=y*p.Width+x,first=cell*7;
                float wx=x+(y&1)*.5f;
                for(int k=0;k<7;k++)
                {
                    Vector3 corner=k==0?Vector3.zero:HexCorner(k-1,1);
                    Vector3 normal=GlobeNormal(p,wx+corner.x,y+corner.z/(float)HexGrid.RowHeight);
                    float ridge=Mathf.PerlinNoise(normal.x*6+normal.y*2+p.Id,normal.z*6+normal.y*5);
                    float relief=PlanetEnvironment.Airborne(p)?0:(ridge-.5f)*.018f;
                    vertices[first+k]=normal*globeRadius*(1+relief);
                    uv[first+k]=new Vector2(k==0?1:0,p.Terrain[cell]);
                    cells[first+k]=new Vector2((x+.5f)/p.Width,(y+.5f)/p.Height);
                    if(k==0)continue;
                    int at=cell*18+(k-1)*3;
                    triangles[at]=first;triangles[at+1]=first+1+k%6;triangles[at+2]=first+k;
                }
            }
            globeMesh=new Mesh{name="Geschlossene Wabenoberfläche",vertices=vertices,uv=uv,uv2=cells,triangles=triangles};
            globeMesh.RecalculateNormals();globeMesh.RecalculateBounds();
            globeRoot.gameObject.AddComponent<MeshFilter>().sharedMesh=globeMesh;
            globeCollider=globeRoot.gameObject.AddComponent<MeshCollider>();
            globeCollider.cookingOptions=UnityEngine.MeshColliderCookingOptions.None;
            globeCollider.sharedMesh=globeMesh;
            globeMaterial=new Material(Resources.Load<Shader>("SurfaceGlobe"));
            globeMaterial.SetFloat("_Biome",(int)p.Kind);globeMaterial.SetFloat("_Seed",p.Id+(simulation.State.Seed%99)*.27f);
            globeMaterial.SetTexture("_Visibility",surfaceSight);
            globeRoot.gameObject.AddComponent<MeshRenderer>().sharedMaterial=globeMaterial;
            if(p.Kind!=PlanetKind.Rocky)
            {
                var shell=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(shell.GetComponent<Collider>());
                shell.name="Atmosphärensaum";shell.transform.SetParent(globeRoot,false);
                float depth=p.Kind==PlanetKind.GasGiant?.049f:p.Kind==PlanetKind.Ice?.019f:.032f;
                shell.transform.localScale=Vector3.one*(2*globeRadius*(1+depth));
                globeAir=new Material(Resources.Load<Shader>("AtmosphereGlow"));
                globeAir.SetColor("_Color",p.Kind==PlanetKind.Desert || p.Kind==PlanetKind.GasGiant?
                    new Color(1,.65f,.35f,.83f):new Color(.31f,.70f,1,.92f));
                shell.GetComponent<Renderer>().sharedMaterial=globeAir;
            }
            Physics.SyncTransforms();
        }

        private void ClearSurfaceGlobe()
        {
            ReleaseSurfaceBlend();depositViews=null;
            if(globeRoot!=null){globeRoot.gameObject.SetActive(false);Destroy(globeRoot.gameObject);}
            if(globeMesh!=null)Destroy(globeMesh);
            if(globeAir!=null)Destroy(globeAir);
            if(globeMaterial!=null)Destroy(globeMaterial);
            if(surfaceSight!=null)Destroy(surfaceSight);
            globeRoot=null;globeCollider=null;globeMesh=null;globeAir=null;globeMaterial=null;surfaceSight=null;
        }

        private void AimGlobeCamera(PlanetState p)
        {
            float row=Mathf.Clamp(surfaceFocus.z/(float)HexGrid.RowHeight,0,p.Height-1);
            Vector3 normal=GlobeNormal(p,surfaceFocus.x,row);
            GlobeTangents(p,out var alongX,out _);
            Vector3 north=Vector3.Cross(alongX,normal).normalized;
            Vector3 up=Quaternion.AngleAxis(WorldCameraYaw,normal)*north;
            Vector3 focus=globeRoot.position;
            sceneCamera.transform.SetPositionAndRotation(focus+normal*(globeRadius+30),Quaternion.LookRotation(-normal,up));
            sceneCamera.orthographicSize=globeRadius*Mathf.Lerp(.54f,1.30f,Mathf.InverseLerp(GlobeThreshold,24,surfaceZoom));
        }

        internal void SetColonyZoom(float zoom)
        {
            surfaceZoom=Mathf.Clamp(zoom,3,24);UpdateCamera();
        }

        private GridCell GlobePick(Vector2 screen)
        {
            RaycastHit hit;
            if(!globeCollider.Raycast(sceneCamera.ScreenPointToRay(screen),out hit,150))return new GridCell(-1,-1);
            int cell=hit.triangleIndex/6;
            var p=simulation.FindPlanet(openPlanetId);
            return new GridCell(cell%p.Width,cell/p.Width);
        }

        private void InspectGlobeCell(GridCell cell)
        {
            if(cell.X<0)return;
            surfaceZoom=6.2f;
            SetSurfaceFocus(SurfacePosition(cell.X,0,cell.Y));
        }

        private void DrawGlobeContacts(float scale)
        {
            var p=simulation.FindPlanet(openPlanetId);
            foreach(var b in p.Buildings)
                if(!b.Destroyed && simulation.CanSeeEntity(p,PlayerFactionId,b.Id))
                    DrawGlobeContact(p,b.X,b.Y,GameSimulation.BuildingOwner(p,b),6,scale);
            foreach(var u in p.Units)
                if(!u.Destroyed && simulation.CanSeeEntity(p,PlayerFactionId,u.Id))
                    DrawGlobeContact(p,u.X,u.Y,u.OwnerId,4,scale);
        }

        private void DrawGlobeContact(PlanetState p,double x,double y,int owner,float size,float scale)
        {
            var local=HexGrid.ToWorld(x,y);
            var n=GlobeNormal(p,(float)local.X,(float)y);
            if(Vector3.Dot(n,-sceneCamera.transform.forward)<.08f)return;
            var at=sceneCamera.WorldToScreenPoint(globeRoot.position+n*globeRadius*1.012f);
            if(!sceneCamera.pixelRect.Contains(at))return;
            Fill(new Rect(at.x/scale-size*.5f,(Screen.height-at.y)/scale-size*.5f,size,size),DiplomaticColor(owner));
        }
    }
}
