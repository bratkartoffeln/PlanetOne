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
        private PlanetGeography geography;
        private float[] coastAdjustments;

        private float ReliefHeight(float x,float z)
        {
            if(surfacePlanet==null)return 0;
            var direction=PlanetGeography.Direction(surfacePlanet,x,z/RowHeight);
            float level=(float)geography.Elevation(direction);
            if(coastAdjustments!=null && TerrainTriangle(x,z,out int a,out int b,out int c,out var weights))
                level+=coastAdjustments[a]*weights.x+coastAdjustments[b]*weights.y+coastAdjustments[c]*weights.z;
            return level;
        }

        // Probe the corners of the undistorted platform in physical space. At a chart
        // seam these contacts can land on triangles from the neighbouring hemisphere.
        private void SeatBuilding(Transform root,BuildingKind kind,int x,int y,bool buildPiers,SurfaceSite site=null)
        {
            var point=SurfaceSite.Position(x,y,site);
            Vector3 at=new Vector3((float)point.X,ReliefHeight((float)point.X,(float)point.Y),(float)point.Y);
            root.localRotation=Quaternion.Euler(0,(float)(site?.Yaw??0),0);
            root.localPosition=at;
            if(kind==BuildingKind.Bridge || kind==BuildingKind.Shipyard)
            {
                int d=kind==BuildingKind.Bridge?Waterways.BridgeAxis(surfacePlanet,x,y):Waterways.ShoreDirection(surfacePlanet,x,y);
                root.localRotation=Quaternion.Euler(0,90-60*Mathf.Max(0,d)+(float)(site?.Yaw??0),0);
                if(kind==BuildingKind.Bridge)return;
            }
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
            for(int i=0;i<6;i++)rise=Mathf.Max(rise,Contact(frame.MultiplyPoint3x4(at+root.localRotation*HexCorner(i,.89f))));
            float lift=(rise+.015f)/slope;
            root.localPosition=at+Vector3.up*lift;
            if(!buildPiers)return;
            for(int i=0;i<6;i++)
            {
                var foot=HexCorner(i,.79f);
                float depth=-Contact(frame.MultiplyPoint3x4(at+root.localRotation*foot)+radial*lift);
                if(depth>.05f)Rod(root,"Fundamentstütze",foot-Vector3.up*depth,foot+Vector3.up*.04f,.10f,Steel);
            }
        }

        private RenderTexture surveyDistance;
        private int bakedFrequency;
        private void SetSurveyGrid(PlanetState planet)
        {
            int frequency=GeodesicGrid.For(planet).Frequency;
            if(surveyDistance!=null && bakedFrequency==frequency && surveyDistance.IsCreated())
            {
                Shader.SetGlobalTexture("_SurveyDistance",surveyDistance);
                Shader.SetGlobalFloat("_SurveyFrequency",frequency);return;
            }
            if(surveyDistance!=null){surveyDistance.Release();Destroy(surveyDistance);}
            bakedFrequency=frequency;
            var a=new Vector4[20];var b=new Vector4[20];var c=new Vector4[20];var normals=new Vector4[20];
            Vector3 V(int face,int index)
            {
                var d=GeodesicGrid.Corner(face,index);
                return new Vector3((float)d.X,(float)d.Y,(float)d.Z);
            }
            for(int i=0;i<20;i++)
            {
                var start=V(i,0);var end=V(i,1);var last=V(i,2);
                a[i]=start;b[i]=end-start;c[i]=last-start;normals[i]=(start+end+last).normalized;
            }
            Shader.SetGlobalVectorArray("_SurveyFaceA",a);Shader.SetGlobalVectorArray("_SurveyEdgeB",b);
            Shader.SetGlobalVectorArray("_SurveyEdgeC",c);Shader.SetGlobalVectorArray("_SurveyNormals",normals);
            Shader.SetGlobalFloat("_SurveyFrequency",frequency);
            int size=Mathf.Clamp(frequency*40,512,3072);
            surveyDistance=new RenderTexture(size,size,0,RenderTextureFormat.RHalf,RenderTextureReadWrite.Linear)
                {name="Geodätische Zellgrenzen",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var bake=new Material(Resources.Load<Shader>("GeodesicSurveyBake"));
            var old=RenderTexture.active;
            try{Graphics.Blit(null,surveyDistance,bake);}
            finally{RenderTexture.active=old;Destroy(bake);}
            Shader.SetGlobalTexture("_SurveyDistance",surveyDistance);
        }

        private IEnumerator BuildReliefSteps(PlanetState planet)
        {
            surfacePlanet=planet;globeRadius=ColonyRadius(planet);
            surfaceBuildStage="Gelände und Raster";
            SetSurveyGrid(planet);
            geography=new PlanetGeography(planet,simulation.State.Seed);
            var surface=BuildPlanetTerrain(planet);while(surface.MoveNext())yield return null;
            surfaceFocus.y=ReliefHeight(surfaceFocus.x,surfaceFocus.z);
            CreateSurfaceAtmosphere(planet);
            UpdateCamera();
            if(reliefMap!=null)Destroy(reliefMap);
            surfaceBuildStage="Radar";
            reliefMap=new Texture2D(96,80,TextureFormat.RGB24,false){name="Kolonieradar",filterMode=FilterMode.Bilinear};
            for(int y=0;y<80;y++)
            {
                for(int x=0;x<96;x++)
                {
                    float wx=x/95f*planet.Width,wz=y/79f*planet.Height*0.866f;
                    float h=ReliefHeight(wx,wz),slope=ReliefHeight(wx+0.2f,wz)-h;
                    reliefMap.SetPixel(x,y,BiomeRadarColor(planet.Kind,h,slope));
                }
                if((y&1)==1)yield return null;
            }
            reliefMap.Apply();
            yield return null;
            Physics.SyncTransforms();terrainPreparation=1;
        }
        private int previewField=-1,selectedField=-1;
        private MaterialPropertyBlock markerFrame;

        private void DrawFieldOutline(LineRenderer line,PlanetState p,int field)
        {
            var grid=GeodesicGrid.For(p);
            Vector3 V(int id){var v=grid.Center(id);return new Vector3((float)v.X,(float)v.Y,(float)v.Z);}
            var n=V(field);int sides=grid.Degree(field);
            var east=Vector3.ProjectOnPlane(V(grid.Neighbor(field,0)),n).normalized;
            var north=Vector3.Cross(n,east);
            var neighbours=new Vector3[sides];var angles=new float[sides];
            for(int i=0;i<sides;i++)
            {
                neighbours[i]=V(grid.Neighbor(field,i))-n;
                angles[i]=Mathf.Atan2(Vector3.Dot(neighbours[i],north),Vector3.Dot(neighbours[i],east));
            }
            System.Array.Sort(angles,neighbours);
            var corners=new Vector3[sides];
            for(int i=0;i<sides;i++)
            {
                var vertex=Vector3.Cross(neighbours[i],neighbours[(i+1)%sides]).normalized;
                if(Vector3.Dot(vertex,n)<0)vertex=-vertex;
                corners[i]=Vector3.Lerp(n,vertex,.96f).normalized;
            }
            line.positionCount=4*sides;
            for(int i=0;i<line.positionCount;i++)
            {
                var dir=Vector3.Lerp(corners[i/4],corners[(i/4+1)%sides],(i%4)*.25f).normalized;
                var at=PlanetGeography.SurfacePoint(p,new GlobeDirection(dir.x,dir.y,dir.z));
                var point=TerrainPoint(new Vector3((float)at.X,0,(float)at.Y));
                line.SetPosition(i,point+dir*.045f);
            }
            if(markerFrame==null)
            {
                markerFrame=new MaterialPropertyBlock();markerFrame.SetFloat("_ColonyRigid",1);
                markerFrame.SetMatrix("_ColonyModelFrame",Matrix4x4.identity);
            }
            line.SetPropertyBlock(markerFrame);
        }

        private void ConformMarker(Transform marker,double x,double y,SurfaceSite site=null)
        {
            marker.localPosition=Vector3.zero;var line=marker.GetComponent<LineRenderer>();
            if(site!=null)
            {
                var point=SurfaceSite.Position((int)x,(int)y,site);
                int field=GeodesicGrid.For(surfacePlanet).Nearest(PlanetGeography.Direction(surfacePlanet,point.X,point.Y/HexGrid.RowHeight));
                if(field!=(marker==ghost?previewField:selectedField))DrawFieldOutline(line,surfacePlanet,field);
                if(marker==ghost)previewField=field;else selectedField=field;
                return;
            }
            if(marker==ghost)previewField=-1;else selectedField=-1;
            line.SetPropertyBlock(null);line.positionCount=24;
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
