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
        private float[] surfaceHeights;

        private float ReliefHeight(float x,float z)
        {
            if(surfacePlanet==null)return 0;
            if(surfaceHeights!=null && TerrainTriangle(x,z,out int a,out int b,out int c,out var w))
                return surfaceHeights[a]*w.x+surfaceHeights[b]*w.y+surfaceHeights[c]*w.z;
            return (float)geography.Elevation(PlanetGeography.Direction(surfacePlanet,x,z/RowHeight));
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
                return;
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
            var feet=FoundationCorners(root);
            foreach(var foot in feet)rise=Mathf.Max(rise,Contact(frame.MultiplyPoint3x4(at+root.localRotation*foot)));
            float lift=(rise+.015f)/slope;
            root.localPosition=at+Vector3.up*lift;
            if(!buildPiers)return;
            for(int i=0;i<feet.Length;i++)
            {
                var foot=feet[i]*.90f;
                float depth=-Contact(frame.MultiplyPoint3x4(at+root.localRotation*foot)+radial*lift);
                if(depth>.05f)Rod(root,"Fundamentstütze",foot-Vector3.up*depth,foot+Vector3.up*.04f,.10f,Steel);
            }
        }

        private RenderTexture surveyDistance;
        private void SetSurveyGrid(PlanetState planet)
        {
            int frequency=GeodesicGrid.ForPlacement(planet).Frequency;
            if(surveyDistance!=null && surveyDistance.IsCreated())
            {
                Shader.SetGlobalTexture("_SurveyDistance",surveyDistance);
                Shader.SetGlobalFloat("_SurveyFrequency",frequency);return;
            }
            if(surveyDistance!=null){surveyDistance.Release();Destroy(surveyDistance);}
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
            surveyDistance=new RenderTexture(128,128,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear)
                {name="Ikosaederflächen",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point};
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

        private static Vector3[] FieldCorners(PlanetState p,int field,Vector3 anchor)
        {
            var grid=GeodesicGrid.ForPlacement(p);
            Vector3 V(int id){var v=grid.Center(id);return new Vector3((float)v.X,(float)v.Y,(float)v.Z);}
            var n=V(field);int sides=grid.Degree(field);
            var east=Vector3.ProjectOnPlane(V(grid.Neighbor(field,0))-n,n).normalized;
            var north=Vector3.Cross(n,east);
            var neighbours=new Vector3[sides];var angles=new float[sides];
            for(int i=0;i<sides;i++)
            {
                neighbours[i]=(V(grid.Neighbor(field,i))-n).normalized;
                angles[i]=Mathf.Atan2(Vector3.Dot(neighbours[i],north),Vector3.Dot(neighbours[i],east));
            }
            System.Array.Sort(angles,neighbours);
            var corners=new Vector3[sides];
            var middle=Vector3.zero;
            for(int i=0;i<sides;i++)
            {
                var vertex=Vector3.Cross(neighbours[i],neighbours[(i+1)%sides]).normalized;
                if(Vector3.Dot(vertex,n)<0)vertex=-vertex;
                corners[i]=vertex;
                middle+=vertex;
            }
            // Cross/dot form preserves small sub-field rotations on large planets.
            var from=middle.normalized;var to=anchor.normalized;
            var axis=Vector3.Cross(from,to);
            var turn=new Quaternion(axis.x,axis.y,axis.z,1+Vector3.Dot(from,to)).normalized;
            for(int i=0;i<corners.Length;i++)corners[i]=turn*corners[i];
            return corners;
        }

        // Intersect each surveyed corner ray with the rigid foundation plane. Its rim
        // follows the field even when the building turns or sits on sloping terrain.
        private Vector3[] FoundationCorners(Transform root)
        {
            Vector3 at=root.position;
            var grid=GeodesicGrid.ForPlacement(surfacePlanet);
            int field=grid.Nearest(PlanetGeography.Direction(surfacePlanet,at.x,at.z/RowHeight));
            var frame=ColonyModelFrame(at,Quaternion.identity,false,AtmosphereSurface);
            var model=frame*root.localToWorldMatrix;
            var normal=model.MultiplyVector(Vector3.up).normalized;
            var anchor=model.MultiplyPoint3x4(Vector3.zero);
            var corners=FieldCorners(surfacePlanet,field,anchor);
            float plane=Vector3.Dot(normal,anchor);
            var inverse=model.inverse;
            for(int i=0;i<corners.Length;i++)
            {
                float projection=Vector3.Dot(normal,corners[i]);
                corners[i]=Mathf.Abs(projection)>.0001f && Mathf.Abs(model.determinant)>.0001f
                    ?inverse.MultiplyPoint3x4(corners[i]*(plane/projection)):HexCorner(i,.92f);
            }
            return corners;
        }

        private void FitFieldFoundation(Transform root)
        {
            var plate=root.Find("Fundament");
            if(plate==null)return;
            var corners=FoundationCorners(root);
            int sides=corners.Length;
            var vertices=new Vector3[2*sides+2];
            var indices=new int[sides*12];
            Vector3 center=Vector3.zero;
            foreach(var p in corners)center+=p/sides;
            vertices[0]=new Vector3(center.x,.05f,center.z);
            vertices[sides+1]=new Vector3(center.x,0,center.z);
            for(int i=0;i<sides;i++)
            {
                vertices[i+1]=new Vector3(corners[i].x,.05f,corners[i].z);
                vertices[i+sides+2]=new Vector3(corners[i].x,0,corners[i].z);
            }
            bool clockwise=Vector3.Cross(vertices[1]-vertices[0],vertices[2]-vertices[0]).y>0;
            for(int i=0;i<sides;i++)
            {
                int a=1+i,b=1+(i+1)%sides;
                if(!clockwise){int swap=a;a=b;b=swap;}
                int lo=a+sides+1,hi=b+sides+1;
                int[] face={0,a,b,sides+1,hi,lo,a,lo,hi,a,hi,b};
                System.Array.Copy(face,0,indices,12*i,12);
            }
            var owner=plate.GetComponent<OwnedSurfaceMesh>();
            if(owner==null){owner=plate.gameObject.AddComponent<OwnedSurfaceMesh>();owner.Mesh=new Mesh{name="Geodätische Grundplatte"};}
            var mesh=owner.Mesh;mesh.Clear();mesh.vertices=vertices;mesh.triangles=indices;
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            plate.localPosition=Vector3.zero;plate.localScale=Vector3.one;
            plate.GetComponent<MeshFilter>().sharedMesh=mesh;
        }

        private void DrawFieldOutline(LineRenderer line,PlanetState p,int field,Vector3 anchor,float lift=.045f)
        {
            var corners=FieldCorners(p,field,anchor);int sides=corners.Length;
            line.positionCount=4*sides;
            for(int i=0;i<line.positionCount;i++)
            {
                var dir=Vector3.Lerp(corners[i/4],corners[(i/4+1)%sides],(i%4)*.25f).normalized;
                var ray=new Ray(dir*(maximumSurfaceRadius+8),-dir);
                var point=SurfaceNavigationHit(ray,out var hit)?hit.point:dir*anchor.magnitude;
                line.SetPosition(i,point+dir*lift);
            }
            if(markerFrame==null)
            {
                markerFrame=new MaterialPropertyBlock();markerFrame.SetFloat("_ColonyRigid",1);
                markerFrame.SetMatrix("_ColonyModelFrame",Matrix4x4.identity);
            }
            line.SetPropertyBlock(markerFrame);
        }

        private void RemoveAccessOutline(long id)
        {
            if(!accessOutlines.TryGetValue(id,out var line))return;
            line.enabled=false;Destroy(line.gameObject);accessOutlines.Remove(id);
        }

        private void UpdateAccessOutline(PlanetState p,BuildingState building)
        {
            if(!building.AccessBlocked || building.Destroyed || GameSimulation.BuildingOwner(p,building)!=PlayerFactionId)
            {RemoveAccessOutline(building.Id);return;}
            if(!accessOutlines.TryGetValue(building.Id,out var line))
            {
                if(accessOutlineMaterial==null)accessOutlineMaterial=new Material(Resources.Load<Shader>("PlacementPreview"));
                line=MakeLine("Gesperrte Zufahrt "+building.Id,surfaceRoot,Danger,.04f,true);
                line.sharedMaterial=accessOutlineMaterial;line.numCornerVertices=2;
                var at=SurfaceSite.Position(building.X,building.Y,building.Site);
                int field=GeodesicGrid.ForPlacement(p).Nearest(PlanetGeography.Direction(p,at.X,at.Y/HexGrid.RowHeight));
                DrawFieldOutline(line,p,field,MarkerAnchor(at),.105f);accessOutlines.Add(building.Id,line);
            }
            line.widthMultiplier=Mathf.Max(.035f,3.2f*sceneCamera.orthographicSize/Mathf.Max(1,sceneCamera.pixelHeight));
        }

        private Vector3 MarkerAnchor(SimPoint at)
        {
            var chart=new Vector3((float)at.X,ReliefHeight((float)at.X,(float)at.Y),(float)at.Y);
            return AtmosphereSurface?ProjectSurface(chart):TerrainPoint(chart);
        }

        private SimPoint previewCenter,selectedCenter;
        private void ConformMarker(Transform marker,double x,double y,SurfaceSite site=null)
        {
            marker.localPosition=Vector3.zero;
            var at=SurfaceSite.Position((int)x,(int)y,site);
            bool preview=marker==ghost;
            if((preview?previewField:selectedField)>=0 && (at-(preview?previewCenter:selectedCenter)).LengthSquared<1e-14)return;
            int field=GeodesicGrid.ForPlacement(surfacePlanet).Nearest(PlanetGeography.Direction(surfacePlanet,at.X,at.Y/HexGrid.RowHeight));
            DrawFieldOutline(marker.GetComponent<LineRenderer>(),surfacePlanet,field,MarkerAnchor(at));
            if(preview){previewField=field;previewCenter=at;}else{selectedField=field;selectedCenter=at;}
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
