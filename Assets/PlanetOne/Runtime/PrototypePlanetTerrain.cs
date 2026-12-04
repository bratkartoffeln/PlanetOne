using System.Collections;
using UnityEngine;
using PlanetOne.Core;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const int TrianglesPerTerrainCell=24;
        private const int VerticesPerTerrainCell=19;
        private MeshCollider seaCollider;
        private float maximumSurfaceRadius;
        private Vector3[] terrainVertices,seaVertices;
        private readonly Vector2[] cellOffsets=new Vector2[VerticesPerTerrainCell];
        private readonly int[] cellIndices=new int[TrianglesPerTerrainCell*3];

        private Vector3 TerrainPoint(Vector3 chart)
        {
            if(terrainVertices==null)return ProjectSurface(chart);
            var cell=HexGrid.FromWorld(chart.x,chart.z);
            if(cell.X<0 || cell.Y<0 || cell.X>=surfacePlanet.Width || cell.Y>=surfacePlanet.Height)return ProjectSurface(chart);
            var local=new Vector2(chart.x-cell.X-(cell.Y&1)*.5f,chart.z-cell.Y*RowHeight);
            int start=(cell.Y*surfacePlanet.Width+cell.X)*VerticesPerTerrainCell;
            for(int i=0;i<cellIndices.Length;i+=3)
            {
                int a=cellIndices[i],b=cellIndices[i+1],c=cellIndices[i+2];
                var ab=cellOffsets[b]-cellOffsets[a];var ac=cellOffsets[c]-cellOffsets[a];var d=local-cellOffsets[a];
                float det=ab.x*ac.y-ab.y*ac.x;
                float u=(d.x*ac.y-d.y*ac.x)/det,v=(ab.x*d.y-ab.y*d.x)/det;
                if(u<-.00001f || v<-.00001f || u+v>1.00001f)continue;
                a+=start;b+=start;c+=start;
                var point=terrainVertices[a]*(1-u-v)+terrainVertices[b]*u+terrainVertices[c]*v;
                if(seaVertices!=null)
                {
                    var sea=seaVertices[a]*(1-u-v)+seaVertices[b]*u+seaVertices[c]*v;
                    if(sea.sqrMagnitude>point.sqrMagnitude)return sea;
                }
                return point;
            }
            return ProjectSurface(chart);
        }
        // Nested rings share vertices inside each cell. At a chart cut the two
        // sides retain their texture coordinates and meet at the same 3D edge.
        private IEnumerator BuildPlanetTerrain(PlanetState p)
        {
            int cells=p.Width*p.Height;
            maximumSurfaceRadius=globeRadius;
            var positions=new Vector3[cells*VerticesPerTerrainCell];
            var chart=new Vector4[positions.Length];
            var triangles=new int[cells*TrianglesPerTerrainCell*3];
            bool ocean=p.Kind==PlanetKind.Ocean,gas=PlanetEnvironment.Airborne(p);
            var layer=ocean || gas?new Vector3[positions.Length]:null;
            var layerChart=layer==null?null:new Vector4[positions.Length];
            for(int cell=0;cell<cells;cell++)
            {
                int x=cell%p.Width,y=cell/p.Width,first=cell*VerticesPerTerrainCell;
                float cx=x+(y&1)*.5f,cz=y*RowHeight;
                for(int j=0;j<VerticesPerTerrainCell;j++)
                {
                    Vector3 offset;
                    if(j==0)offset=Vector3.zero;
                    else if(j<=6)offset=HexCorner(j-1,.5f);
                    else
                    {
                        int k=(j-7)/2;
                        offset=(j&1)==1?HexCorner(k,1):.5f*(HexCorner(k,1)+HexCorner((k+1)%6,1));
                    }
                    if(cell==0)cellOffsets[j]=new Vector2(offset.x,offset.z);
                    float wx=cx+offset.x,wz=cz+offset.z,h=ReliefHeight(wx,wz);
                    Vector3 n=GlobeNormal(p,wx,wz/RowHeight);
                    float slope=Mathf.Abs(ReliefHeight(wx+.18f,wz)-h)+Mathf.Abs(ReliefHeight(wx,wz+.18f)-h);
                    int i=first+j;
                    float radius=globeRadius+h*ReliefScale;
                    positions[i]=n*radius;
                    if(!gas)maximumSurfaceRadius=Mathf.Max(maximumSurfaceRadius,radius);
                    chart[i]=new Vector4(wx,wz,h,slope/.18f);
                    if(layer!=null)
                    {
                        float level=gas?-1.5f+.45f*Mathf.PerlinNoise(n.x*8+n.y*2,n.z*8+n.y*4):0;
                        layer[i]=n*(globeRadius+level*ReliefScale);
                        layerChart[i]=new Vector4(wx,wz,level,ocean?Mathf.Max(0,-h):0);
                    }
                }
                int at=cell*TrianglesPerTerrainCell*3;
                for(int k=0;k<6;k++)
                {
                    int a=first+1+k,b=first+1+(k+1)%6;
                    int outer=first+7+2*k,mid=outer+1,last=first+7+2*((k+1)%6);
                    triangles[at++]=first;triangles[at++]=b;triangles[at++]=a;
                    triangles[at++]=a;triangles[at++]=b;triangles[at++]=mid;
                    triangles[at++]=a;triangles[at++]=mid;triangles[at++]=outer;
                    triangles[at++]=b;triangles[at++]=last;triangles[at++]=mid;
                }
                if(cell%64==63)yield return null;
            }
            terrainVertices=positions;seaVertices=ocean?layer:null;
            System.Array.Copy(triangles,cellIndices,cellIndices.Length);
            reliefMesh=TerrainMesh("Kugeliges Kolonierelief",positions,chart,triangles);
            var terrain=new GameObject("Durchgehendes Relief");terrain.transform.SetParent(surfaceRoot,false);
            terrain.AddComponent<MeshFilter>().sharedMesh=reliefMesh;
            var renderer=terrain.AddComponent<MeshRenderer>();renderer.sharedMaterial=BiomeMaterial(p.Kind);
            renderer.enabled=!gas;
            reliefCollider=terrain.AddComponent<MeshCollider>();
            reliefCollider.cookingOptions=UnityEngine.MeshColliderCookingOptions.None;
            reliefCollider.sharedMesh=reliefMesh;
            if(layer!=null)
            {
                var shell=new GameObject(gas?"Wolkendecke unter den Stationen":"Ozean");shell.transform.SetParent(surfaceRoot,false);
                var mesh=TerrainMesh(shell.name,layer,layerChart,triangles);
                shell.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;shell.AddComponent<MeshFilter>().sharedMesh=mesh;
                var mat=gas?BiomeMaterial(p.Kind):new Material(Resources.Load<Shader>("OceanSurface"));
                var surfaceCollider=shell.AddComponent<MeshCollider>();
                surfaceCollider.cookingOptions=UnityEngine.MeshColliderCookingOptions.None;
                surfaceCollider.sharedMesh=mesh;
                if(ocean)
                {
                    shell.AddComponent<OwnedBiomeMaterial>().Material=mat;
                    seaCollider=surfaceCollider;
                }
                else cloudCollider=surfaceCollider;
                shell.AddComponent<MeshRenderer>().sharedMaterial=mat;
            }
        }

        private static Mesh TerrainMesh(string label,Vector3[] points,Vector4[] coords,int[] triangles)
        {
            var mesh=new Mesh{name=label,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,vertices=points,triangles=triangles};
            mesh.SetUVs(0,coords);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }
}
