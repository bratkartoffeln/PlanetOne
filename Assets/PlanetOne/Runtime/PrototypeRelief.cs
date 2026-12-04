using System.Collections;
using UnityEngine;
using PlanetOne.Core;
namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private Mesh reliefMesh;
        private MeshCollider reliefCollider;
        private Texture2D reliefMap;
        private const float ReliefStep=0.25f;
        private const int ReliefPadding=10;
        private float[] reliefHeightSamples;
        private PlanetState reliefSamplePlanet;
        private PlanetKind reliefSampleKind;
        private int reliefSamplePlanetId,reliefSampleWidth,reliefSampleHeight,reliefSampleColumns,reliefSampleRows;
        // Presentation-only relief, deterministic from the stable world identity and dimensions.
        // The existing impassable terrain still controls movement; height does not add hidden combat bonuses.
        private float ReliefSample(float x,float z)
        {
            var p=simulation.FindPlanet(openPlanetId);if(p==null)return 0;
            if(PlanetEnvironment.Airborne(p))return 3;
            if(p.Kind==PlanetKind.Ocean)return OceanRelief(p,x,z);
            float warp=(Mathf.PerlinNoise(x*.035f+p.Id,z*.038f+21)-.5f)*5;
            float broad=Mathf.PerlinNoise((x+warp)*.046f+p.Id*13,(z-warp)*.043f+7);
            float detail=Mathf.PerlinNoise(x*.13f+17,z*.12f+p.Id);
            float folded=(Mathf.Sin((x+warp)*.36f+z*.13f)+1)*.5f;
            float ridge=Mathf.SmoothStep(0,1,Mathf.PerlinNoise(x*.034f+37+p.Id,z*.04f+19));
            ridge=ridge*ridge*2.6f;
            if(p.Kind==PlanetKind.Desert)
            {
                float row=z/(float)HexGrid.RowHeight;
                float outer=Mathf.SmoothStep(0,1,Mathf.Max(x-16,row-12)*.5f);
                float fromBed=Mathf.Abs((float)PlanetEnvironment.RockBelt(p,simulation.State.Seed,x,row));
                float canyon=outer*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.32f,fromBed)));
                return .30f+broad*.42f+folded*.35f+ridge*.73f+detail*.08f-2.25f*canyon;
            }
            if(p.Kind==PlanetKind.Ice)return .2f+broad*.5f+ridge*1.45f+detail*.08f;
            if(p.Kind==PlanetKind.Temperate)return .08f+broad*.7f+ridge*.75f+detail*.07f;
            return .1f+broad*.3f+ridge*1.35f+detail*.13f;
        }
        private float[] islandHeights;
        private float OceanRelief(PlanetState planet,float x,float z)
        {
            // Interpolate heights of the actual saved land/water cells. A historic sea
            // stays navigationally consistent even when a new map has more islands.
            if(islandHeights==null || planet!=surfacePlanet)return (float)PlanetEnvironment.OceanHeight(planet,x,z);
            float row=z/RowHeight;int y=Mathf.FloorToInt(row);
            float v=row-y,shift=x-(y&1)*.5f;int a=Mathf.FloorToInt(shift);float u=shift-a;
            float Height(int xx,int yy)=>islandHeights[Mathf.Clamp(yy,0,planet.Height-1)*planet.Width+((xx%planet.Width)+planet.Width)%planet.Width];
            int top=a+(y&1);
            if(u<v*.5f)return (1-v)*Height(a,y)+(v*.5f-u)*Height(top-1,y+1)+(v*.5f+u)*Height(top,y+1);
            if(u>1-v*.5f)return (1-v)*Height(a+1,y)+(u-1+v*.5f)*Height(top+1,y+1)+(1-u+v*.5f)*Height(top,y+1);
            return (1-u-v*.5f)*Height(a,y)+(u-v*.5f)*Height(a+1,y)+v*Height(top,y+1);
        }

        private float ReliefHeight(float x,float z)
        {
            float height=ChartReliefHeight(x,z);
            var p=surfacePlanet;
            if(p==null || PlanetEnvironment.Airborne(p) || x>.99f && x<p.Width-1 && z>RowHeight && z<(p.Height-2)*RowHeight)return height;
            // Keep the cell centers (and the ocean islands used by navigation)
            // intact. Only the half-cell leading to a joined edge shares its height.
            var cell=HexGrid.FromWorld(x,z);
            float seam=p.Kind==PlanetKind.Ocean?-.4f:p.Kind==PlanetKind.Ice?.85f:.6f;
            if(cell.X<0 || cell.Y<0 || cell.X>=p.Width || cell.Y>=p.Height)return seam;
            var center=HexGrid.ToWorld(cell.X,cell.Y);
            float dist=.5f;
            for(int d=0;d<6;d++)
            {
                var other=HexGrid.Neighbor(cell.X,cell.Y,d);
                if(other.X>=0 && other.Y>=0 && other.X<p.Width && other.Y<p.Height)continue;
                var next=HexGrid.ToWorld(other.X,other.Y);
                dist=Mathf.Min(dist,.5f-(float)((x-center.X)*(next.X-center.X)+(z-center.Y)*(next.Y-center.Y)));
            }
            return Mathf.Lerp(seam,height,Mathf.SmoothStep(0,1,Mathf.Clamp01(dist/.45f)));
        }
        // Probe the corners of the undistorted platform in physical space. At a chart
        // seam these contacts can land on triangles from the neighbouring hemisphere.
        private void SeatBuilding(Transform root,BuildingKind kind,int x,int y,bool buildPiers)
        {
            Vector3 at=SurfacePosition(x,0,y);
            root.localPosition=at;
            if(IsFortification(kind) || AtmosphereSurface)return;
            var frame=ColonyModelFrame(at,Quaternion.identity,false,false);
            Vector3 up=frame.MultiplyVector(Vector3.up),radial=GlobeNormal(surfacePlanet,at.x,at.z/RowHeight);
            float slope=Vector3.Dot(radial,up);
            float Contact(Vector3 foot)
            {
                const float reach=3;
                var ray=new Ray(foot+up*reach,-up);
                return SurfaceHit(ray,out var hit) && hit.distance<2*reach?reach-hit.distance:0;
            }
            float rise=0;
            for(int i=0;i<6;i++)rise=Mathf.Max(rise,Contact(frame.MultiplyPoint3x4(at+HexCorner(i,.89f))));
            float lift=(rise+.015f)/slope;
            root.localPosition=at+Vector3.up*lift;
            if(!buildPiers)return;
            for(int i=0;i<6;i++)
            {
                var foot=HexCorner(i,.79f);
                float depth=-Contact(frame.MultiplyPoint3x4(at+foot)+radial*lift);
                if(depth>.05f)Rod(root,"Fundamentstütze",foot-Vector3.up*depth,foot+Vector3.up*.04f,.10f,Steel);
            }
        }

        private float ChartReliefHeight(float x,float z)
        {
            float sx=Mathf.Floor(x/ReliefStep)*ReliefStep,sz=Mathf.Floor(z/ReliefStep)*ReliefStep;
            float u=(x-sx)/ReliefStep,v=(z-sz)/ReliefStep;
            var planet=simulation.FindPlanet(openPlanetId);
            if(reliefHeightSamples!=null && planet==reliefSamplePlanet && planet.Id==reliefSamplePlanetId && planet.Kind==reliefSampleKind && planet.Width==reliefSampleWidth && planet.Height==reliefSampleHeight)
            {
                int ix=Mathf.RoundToInt((sx+ReliefPadding)/ReliefStep),iz=Mathf.RoundToInt((sz+ReliefPadding)/ReliefStep);
                if(ix>=0&&iz>=0&&ix<reliefSampleColumns&&iz<reliefSampleRows)
                {
                    int index=iz*(reliefSampleColumns+1)+ix;
                    float cachedA=reliefHeightSamples[index],cachedB=reliefHeightSamples[index+1],cachedC=reliefHeightSamples[index+reliefSampleColumns+1],cachedD=reliefHeightSamples[index+reliefSampleColumns+2];
                    return u+v<=1?cachedA+(cachedB-cachedA)*u+(cachedC-cachedA)*v:cachedD+(cachedC-cachedD)*(1-u)+(cachedB-cachedD)*(1-v);
                }
            }
            float a=ReliefSample(sx,sz),b=ReliefSample(sx+ReliefStep,sz),c=ReliefSample(sx,sz+ReliefStep),d=ReliefSample(sx+ReliefStep,sz+ReliefStep);
            return u+v<=1?a+(b-a)*u+(c-a)*v:d+(c-d)*(1-u)+(b-d)*(1-v);
        }
        private void BuildRelief(PlanetState planet)
        {
            var steps=BuildReliefSteps(planet);while(steps.MoveNext()){}
        }
        private IEnumerator BuildReliefSteps(PlanetState planet)
        {
            reliefSamplePlanet=null;reliefHeightSamples=null;
            surfacePlanet=planet;globeRadius=planet.Width*.25f;
            islandHeights=null;
            if(planet.Kind==PlanetKind.Ocean)
            {
                islandHeights=new float[planet.Width*planet.Height];
                for(int i=0;i<islandHeights.Length;i++)
                {
                    int y=i/planet.Width;
                    float h=(float)PlanetEnvironment.OceanHeight(planet,i%planet.Width+(y&1)*.5f,y*RowHeight);
                    islandHeights[i]=planet.Terrain[i]==4?Mathf.Min(-.18f,h):Mathf.Max(.20f,h);
                }
            }
            int columns=(planet.Width+ReliefPadding*2)*4,rows=(planet.Height+ReliefPadding*2)*4;
            var samples=new float[(columns+1)*(rows+1)];
            for(int z=0;z<=rows;z++)
            {
                for(int x=0;x<=columns;x++)samples[z*(columns+1)+x]=ReliefSample(x*ReliefStep-ReliefPadding,z*ReliefStep-ReliefPadding);
                if((z+1)%8==0)yield return null;
            }
            reliefHeightSamples=samples;reliefSamplePlanet=planet;reliefSampleKind=planet.Kind;reliefSamplePlanetId=planet.Id;
            reliefSampleWidth=planet.Width;reliefSampleHeight=planet.Height;reliefSampleColumns=columns;reliefSampleRows=rows;
            var surface=BuildPlanetTerrain(planet);while(surface.MoveNext())yield return null;
            CreateSurfaceAtmosphere(planet);
            UpdateCamera();
            if(reliefMap!=null)Destroy(reliefMap);
            reliefMap=new Texture2D(96,80,TextureFormat.RGB24,false){name="Kolonieradar",filterMode=FilterMode.Bilinear};
            for(int y=0;y<80;y++)
            {
                for(int x=0;x<96;x++)
                {
                    float wx=x/95f*planet.Width,wz=y/79f*planet.Height*0.866f;
                    float h=ReliefHeight(wx,wz),slope=ReliefHeight(wx+0.2f,wz)-h;
                    reliefMap.SetPixel(x,y,BiomeRadarColor(planet.Kind,h,slope));
                }
                if((y+1)%16==0)yield return null;
            }
            reliefMap.Apply();
            yield return null;
            Physics.SyncTransforms();
        }
        private void ConformMarker(Transform marker,double x,double y)
        {
            marker.localPosition=Vector3.zero;var line=marker.GetComponent<LineRenderer>();line.positionCount=24;
            Vector3 center=SurfacePosition(x,0,y);
            for(int i=0;i<24;i++)
            {var point=center+Vector3.Lerp(HexCorner(i/4,0.96f),HexCorner((i/4+1)%6,0.96f),(i%4)/4f);point.y=ReliefHeight(point.x,point.z)+0.06f;line.SetPosition(i,point);}
        }
        private Transform BuildRoad(int x,int y,PlanetState p)
        {
            var root=new GameObject("Straßenverbindung").transform;root.SetParent(surfaceRoot,false);
            Vector3 center=SurfacePosition(x,0.035f,y);
            var vertices=new System.Collections.Generic.List<Vector3>();var indices=new System.Collections.Generic.List<int>();
            for(int d=0;d<6;d++)
            {
                var next=HexGrid.Neighbor(x,y,d);
                if(next.X<0||next.Y<0||next.X>=p.Width||next.Y>=p.Height||!p.Roads[next.Y*p.Width+next.X])continue;
                Vector3 end=SurfacePosition(next.X,0.035f,next.Y);
                AddRoadRibbon(vertices,indices,center,Vector3.Lerp(center,end,0.51f),0.09f,0.035f);
            }
            if(vertices.Count==0)AddRoadRibbon(vertices,indices,center-Vector3.right*0.12f,center+Vector3.right*0.12f,0.09f,0.035f);
            var mesh=new Mesh{name="Geländestraße"};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            MeshPart("Straße",root,mesh,Vector3.zero,Vector3.one,new Color(0.34f,0.35f,0.34f));root.gameObject.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;
            return root;
        }
        private void AddRoadRibbon(System.Collections.Generic.List<Vector3> vertices,System.Collections.Generic.List<int> indices,Vector3 a,Vector3 b,float width,float height)
        {
            Vector3 side=Vector3.Cross(Vector3.up,(b-a).normalized)*width;int start=vertices.Count;
            for(int i=0;i<=8;i++)
            {
                Vector3 point=Vector3.Lerp(a,b,i/8f),left=point-side,right=point+side;
                left.y=ReliefHeight(left.x,left.z)+height;right.y=ReliefHeight(right.x,right.z)+height;vertices.Add(left);vertices.Add(right);
                if(i<8){int n=start+i*2;indices.AddRange(new[]{n,n+2,n+1,n+1,n+2,n+3});}
            }
        }
    }
    public sealed class OwnedSurfaceMesh:MonoBehaviour
    {
        public Mesh Mesh;
        private void OnDestroy(){if(Mesh!=null)Destroy(Mesh);}
    }
}
