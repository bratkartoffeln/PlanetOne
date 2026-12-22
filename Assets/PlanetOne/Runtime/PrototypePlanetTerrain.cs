using System.Collections;
using UnityEngine;
using PlanetOne.Core;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const int TrianglesPerTerrainCell=6;
        private const int VerticesPerTerrainCell=7;
        private MeshCollider seaCollider;
        private int[] seaTriangleSource;
        private float maximumSurfaceRadius;
        private Vector3[] terrainVertices,seaVertices;
        private readonly Vector2[] cellOffsets=new Vector2[VerticesPerTerrainCell];
        private readonly int[] cellIndices=new int[TrianglesPerTerrainCell*3];

        private bool TerrainTriangle(float x,float z,out int a,out int b,out int c,out Vector3 weights)
        {
            a=b=c=0;weights=Vector3.zero;
            double wx=x,row=z/RowHeight;
            PlanetGrid.FoldSurfaceSample(surfacePlanet,ref wx,ref row);
            x=(float)wx;z=(float)(row*RowHeight);
            var cell=HexGrid.FromWorld(x,z);
            if(cell.Y<0 || cell.Y>=surfacePlanet.Height)
            {
                cell.Y=Mathf.Clamp(cell.Y,0,surfacePlanet.Height-1);
                cell.X=Mathf.RoundToInt(x-(cell.Y&1)*.5f);
            }
            var local=new Vector2(x-cell.X-(cell.Y&1)*.5f,z-cell.Y*RowHeight);
            cell.X=(cell.X%surfacePlanet.Width+surfacePlanet.Width)%surfacePlanet.Width;
            int start=(cell.Y*surfacePlanet.Width+cell.X)*VerticesPerTerrainCell;
            for(int i=0;i<cellIndices.Length;i+=3)
            {
                a=cellIndices[i];b=cellIndices[i+1];c=cellIndices[i+2];
                var ab=cellOffsets[b]-cellOffsets[a];var ac=cellOffsets[c]-cellOffsets[a];var d=local-cellOffsets[a];
                float det=ab.x*ac.y-ab.y*ac.x;
                float u=(d.x*ac.y-d.y*ac.x)/det,v=(ab.x*d.y-ab.y*d.x)/det;
                if(u<-.00001f || v<-.00001f || u+v>1.00001f)continue;
                int triangle=(start/VerticesPerTerrainCell)*6+i/3;
                // The index buffer orders each fan as centre, next corner, current corner.
                a+=start;b+=start;c+=start;weights=new Vector3(1-u-v,u,v);
                if(riverVertexStart!=null && riverVertexStart[triangle]>=0)
                    RiverTriangle(riverVertexStart[triangle],u,v,out a,out b,out c,out weights);
                return true;
            }
            return false;
        }

        private Vector3 TerrainPoint(Vector3 chart)
        {
            if(terrainVertices==null || !TerrainTriangle(chart.x,chart.z,out int a,out int b,out int c,out var w))
                return ProjectSurface(chart);
            var point=terrainVertices[a]*w.x+terrainVertices[b]*w.y+terrainVertices[c]*w.z;
            if(seaVertices!=null)
            {
                var sea=seaVertices[a]*w.x+seaVertices[b]*w.y+seaVertices[c]*w.z;
                if(sea.sqrMagnitude>point.sqrMagnitude)return sea;
            }
            return point;
        }

        // All terrain samples lie on this exact integer lattice. UVs stay on their
        // own chart, while copies of a physical corner or edge midpoint share an owner.
        private static int TerrainVertexKey(PlanetState p,int quarterX,int sixthRow)
        {
            int period=4*p.Width;
            int x=(quarterX%period+period)%period;
            int end=sixthRow<0?0:p.Height-1;
            int offset=(x-2*(end&1)+4)%4;
            int edgeDepth=4-System.Math.Min(offset,4-offset);
            if(sixthRow==-edgeDepth || sixthRow==6*(p.Height-1)+edgeDepth)
            {
                int reflected=(4*(p.Width-1+(end&1))-x+period)%period;
                x=System.Math.Min(x,reflected);
            }
            return (sixthRow+4)*period+x;
        }
        // A centre fan resolves each of the smaller relief samples. At a chart cut the two
        // sides retain their texture coordinates and meet at the same 3D edge.
        private static bool ArrayHasWater(PlanetState p){return System.Array.Exists(p.Terrain,Waterways.IsWater);}
        private IEnumerator BuildPlanetTerrain(PlanetState p)
        {
            int cells=p.Width*p.Height;
            maximumSurfaceRadius=globeRadius;
            var positions=new Vector3[cells*VerticesPerTerrainCell];
            var chart=new Vector4[positions.Length];
            var triangles=new int[cells*TrianglesPerTerrainCell*3];
            bool ocean=p.Kind==PlanetKind.Ocean || p.Kind==PlanetKind.Temperate && ArrayHasWater(p),gas=PlanetEnvironment.Airborne(p);
            var layer=ocean || gas?new Vector3[positions.Length]:null;
            var layerChart=layer==null?null:new Vector4[positions.Length];
            var owners=new int[positions.Length];
            var firstVertex=new int[4*p.Width*(6*p.Height+4)];
            var heights=new float[positions.Length];
            var woodland=p.Kind==PlanetKind.Temperate?new Vector2[positions.Length]:null;
            var coastOffsets=ocean?new float[positions.Length]:null;
            var coastCounts=ocean?new int[positions.Length]:null;
            for(int cell=0;cell<cells;cell++)
            {
                int x=cell%p.Width,y=cell/p.Width,first=cell*VerticesPerTerrainCell;
                float cx=x+(y&1)*.5f,cz=y*RowHeight;
                for(int j=0;j<VerticesPerTerrainCell;j++)
                {
                    Vector3 offset=j==0?Vector3.zero:HexCorner(j-1,1);
                    if(cell==0)cellOffsets[j]=new Vector2(offset.x,offset.z);
                    float wx=cx+offset.x,wz=cz+offset.z;
                    int i=first+j,qx=Mathf.RoundToInt(wx*4),qy=Mathf.RoundToInt(wz/RowHeight*6);
                    int key=TerrainVertexKey(p,qx,qy);
                    int owner=firstVertex[key]-1;
                    if(owner<0)
                    {
                        owner=i;firstVertex[key]=i+1;
                        var direction=PlanetGeography.Direction(p,qx*.25,qy/6.0);
                        positions[i]=new Vector3((float)direction.X,(float)direction.Y,(float)direction.Z);
                        heights[i]=(float)geography.Elevation(direction);
                        if(woodland!=null)woodland[i]=new Vector2((float)geography.Woodland(direction),(float)geography.Moisture(direction));
                    }
                    owners[i]=owner;
                    if(woodland!=null)woodland[i]=woodland[owner];
                    chart[i]=new Vector4(wx,wz,0,0);
                    if(ocean)
                    {
                        // A loaded colony keeps its saved coast. Spread any adjustment to
                        // the surrounding mesh through the same shared vertices as the relief.
                        float baseHeight=heights[first];
                        float correction=Waterways.IsWater(p.Terrain[cell])?Mathf.Min(0,(p.Kind==PlanetKind.Temperate?-.85f:-.15f)-baseHeight):Mathf.Max(0,.15f-baseHeight);
                        coastOffsets[owner]+=correction;coastCounts[owner]++;
                    }
                }
                int at=cell*TrianglesPerTerrainCell*3;
                for(int k=0;k<6;k++)
                {
                    int a=first+1+k,b=first+1+(k+1)%6;
                    triangles[at++]=first;triangles[at++]=b;triangles[at++]=a;
                }
                if(cell%64==63){terrainPreparation=.25f+.45f*(cell+1)/cells;yield return null;}
            }
            var finishedHeights=new float[positions.Length];
            for(int i=positions.Length-1;i>=0;i--)
            {
                // In reverse order the owner's unscaled direction and base height are
                // still intact for every later duplicate, including the opposite chart.
                int owner=owners[i];
                Vector3 n=positions[owner];
                float h=heights[owner];
                if(ocean)
                {
                    float correction=coastOffsets[owner]/coastCounts[owner];
                    h+=correction;
                }
                finishedHeights[i]=h;
                chart[i].z=h;
                float radius=globeRadius+h*ReliefScale;
                positions[i]=n*radius;
                if(!gas)maximumSurfaceRadius=Mathf.Max(maximumSurfaceRadius,radius);
                if(layer!=null)
                {
                    float level=gas?-1.5f+.45f*Mathf.PerlinNoise(n.x*8+n.y*2,n.z*8+n.y*4):0;
                    layer[i]=n*(globeRadius+level*ReliefScale);
                    layerChart[i]=new Vector4(chart[i].x,chart[i].y,level,ocean?-h:0);
                }
                if(i%2048==0){terrainPreparation=.70f+.10f*(1-i/(float)positions.Length);yield return null;}
            }
            surfaceBuildStage="Geländemesh";
            System.Array.Copy(triangles,cellIndices,cellIndices.Length);
            if(ocean && System.Array.IndexOf(p.Terrain,Waterways.River)>=0)
            {
                var streams=new RiverMeshData { Ground=positions,Water=layer,Chart=chart,WaterChart=layerChart,
                    Indices=triangles,Owners=owners,Height=finishedHeights,Woodland=woodland };
                var refine=RefineRiverBanks(p,streams);
                while(refine.MoveNext())yield return null;
                positions=streams.Ground;layer=streams.Water;chart=streams.Chart;layerChart=streams.WaterChart;
                triangles=streams.Indices;owners=streams.Owners;finishedHeights=streams.Height;woodland=streams.Woodland;
            }
            terrainVertices=positions;seaVertices=ocean?layer:null;surfaceHeights=finishedHeights;
            reliefMesh=new Mesh{name="Kugeliges Kolonierelief"};
            var groundMesh=FillTerrainMesh(reliefMesh,positions,chart,triangles,owners,true);
            while(groundMesh.MoveNext())yield return null;
            if(woodland!=null)reliefMesh.uv2=woodland;
            var terrain=new GameObject("Durchgehendes Relief");terrain.transform.SetParent(surfaceRoot,false);
            // Configure before adding the MeshFilter so Unity never auto-cooks the globe
            // with the default fast midphase, which is limited to 2^21 triangles.
            reliefCollider=terrain.AddComponent<MeshCollider>();
            var reliefBake=AttachTerrainCollider(reliefCollider,reliefMesh);
            while(reliefBake.MoveNext())yield return null;
            terrain.AddComponent<MeshFilter>().sharedMesh=reliefMesh;
            var renderer=terrain.AddComponent<MeshRenderer>();renderer.sharedMaterial=BiomeMaterial(p);
            terrainShadowRenderer=renderer;
            renderer.enabled=!gas;
            yield return null;
            if(layer!=null)
            {
                var shell=new GameObject(gas?"Wolkendecke unter den Stationen":"Ozean");shell.transform.SetParent(surfaceRoot,false);
                var mesh=new Mesh{name=shell.name};
                var shellMesh=ocean?FillWaterMesh(mesh,layer,layerChart,triangles):FillTerrainMesh(mesh,layer,layerChart,triangles,owners,false);
                while(shellMesh.MoveNext())yield return null;
                shell.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;
                var mat=gas?BiomeMaterial(p):new Material(Resources.Load<Shader>("OceanSurface"));
                var surfaceCollider=shell.AddComponent<MeshCollider>();
                var layerBake=AttachTerrainCollider(surfaceCollider,mesh);
                while(layerBake.MoveNext())yield return null;
                shell.AddComponent<MeshFilter>().sharedMesh=mesh;
                if(ocean)
                {
                    shell.AddComponent<OwnedBiomeMaterial>().Material=mat;
                    seaCollider=surfaceCollider;
                }
                else cloudCollider=surfaceCollider;
                var layerRenderer=shell.AddComponent<MeshRenderer>();layerRenderer.sharedMaterial=mat;
                layerRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // The ocean shell and its collider only need triangles that can reach open
        // water. All three positive land heights put the entire face above sea level.
        private IEnumerator FillWaterMesh(Mesh mesh,Vector3[] water,Vector4[] coords,int[] triangles)
        {
            var points=new System.Collections.Generic.List<Vector3>();
            var normals=new System.Collections.Generic.List<Vector3>();
            var uv=new System.Collections.Generic.List<Vector4>();
            var indices=new System.Collections.Generic.List<int>();
            var source=new System.Collections.Generic.List<int>();
            var mapped=new int[water.Length];
            for(int i=0;i<triangles.Length;i+=3)
            {
                if(i%24576==0)yield return null;
                if(coords[triangles[i]].w<-.001f && coords[triangles[i+1]].w<-.001f && coords[triangles[i+2]].w<-.001f)continue;
                source.Add(i/3);
                for(int j=0;j<3;j++)
                {
                    int old=triangles[i+j];
                    if(mapped[old]==0)
                    {
                        points.Add(water[old]);normals.Add(water[old].normalized);uv.Add(coords[old]);
                        mapped[old]=points.Count;
                    }
                    indices.Add(mapped[old]-1);
                }
            }
            seaTriangleSource=source.ToArray();
            mesh.indexFormat=points.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetUVs(0,uv);yield return null;
            mesh.SetTriangles(indices,0);yield return null;
        }

        private System.Threading.Tasks.Task terrainColliderBake;

        private IEnumerator AttachTerrainCollider(MeshCollider collider,Mesh mesh)
        {
            const MeshColliderCookingOptions options=MeshColliderCookingOptions.None;
            collider.cookingOptions=options;
            if(viewFlightActive)
            {
                var id=mesh.GetEntityId();
                terrainColliderBake=System.Threading.Tasks.Task.Run(()=>Physics.BakeMesh(id,false,options));
                while(!terrainColliderBake.IsCompleted)yield return null;
                FinishTerrainColliderBake();
            }
            collider.sharedMesh=mesh;
            yield return null;
        }

        // Join before releasing the mesh, including when a flight is cancelled.
        private void FinishTerrainColliderBake()
        {
            if(terrainColliderBake==null)return;
            terrainColliderBake.GetAwaiter().GetResult();
            terrainColliderBake=null;
        }

        private IEnumerator FillTerrainMesh(Mesh mesh,Vector3[] points,Vector4[] coords,int[] triangles,int[] owners,bool terrain)
        {
            // Sum area-weighted face normals from both sides of each chart, including
            // the folded end rows. The same normal drives lighting and cliff textures.
            var normals=new Vector3[points.Length];
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                Vector3 normal=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
                normals[owners[a]]+=normal;normals[owners[b]]+=normal;normals[owners[c]]+=normal;
                if(i%24576==0)yield return null;
            }
            for(int i=0;i<points.Length;i++)
            {
                if(i%8192==0)yield return null;
                int owner=owners[i];
                Vector3 radial=points[i].normalized;
                normals[i]=owner==i?normals[i].normalized:normals[owner];
                if(normals[i].sqrMagnitude<.5f)normals[i]=radial;
                if(terrain)
                {
                    float cosine=Mathf.Clamp(Vector3.Dot(radial,normals[i]),.05f,1);
                    coords[i].w=Mathf.Sqrt(1-cosine*cosine)/(cosine*ReliefScale);
                }
            }
            mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices=points;yield return null;
            mesh.SetTriangles(triangles,0,false);yield return null;
            mesh.normals=normals;mesh.SetUVs(0,coords);mesh.RecalculateBounds();yield return null;
        }
    }
}
