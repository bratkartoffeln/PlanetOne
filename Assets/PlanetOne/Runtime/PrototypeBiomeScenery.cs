using System.Collections;
using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private IEnumerator BuildBiomeScenery(PlanetState p)
        {
            if(PlanetEnvironment.Airborne(p))yield break;
            var random=new System.Random(unchecked(simulation.State.Seed*397+p.Id));
            var root=new GameObject("Landschaft · "+PlanetEnvironment.Name(p.Kind)).transform;
            root.SetParent(surfaceRoot,false);
            var material=new Material(Resources.Load<Shader>("BiomeScenery"));
            root.gameObject.AddComponent<OwnedBiomeMaterial>().Material=material;
            var batch=new SceneryBatch();
            for(int y=0;y<p.Height;y++)
            {
                for(int x=0;x<p.Width;x++)
                {
                    if(x>0 && (x&31)==0)yield return null;
                    int i=y*p.Width+x,terrain=p.Terrain[i];
                    if(Waterways.IsWater(terrain) || terrain==2 || terrain==3)continue;
                    float roll=(float)random.NextDouble();
                    bool woods=terrain==PlanetEnvironment.Woodland;
                    bool dense=terrain==1 || woods;
                    bool plants=woods || terrain!=1 && (p.Kind==PlanetKind.Temperate || p.Kind==PlanetKind.Ocean);
                    float scattered=p.Kind==PlanetKind.Ocean?.29f:.13f;
                    bool conifer=false;
                    if(plants)
                    {
                        var normal=PlanetGeography.Direction(p,x+(y&1)*.5,y);
                        float forest=(float)geography.Woodland(normal);
                        float cold=(float)System.Math.Abs(normal.Y);
                        float moisture=(float)geography.Moisture(normal);
                        if(cold>.94f || moisture<.24f){if(!dense)continue;plants=false;}
                        scattered=forest*.57f;
                        conifer=cold>.64f;
                    }
                    if(!dense && (roll>scattered || p.Roads[i] || BuildingAt(p,x,y)!=null))continue;
                    if(dense && p.Kind==PlanetKind.Desert && geography.Terrain(PlanetGeography.Direction(p,x+(y&1)*.5,y))==1)continue;
                    int count=woods?PlanetEnvironment.TreesPerCell:dense?4:1;
                    for(int k=0;k<count;k++)
                    {
                        float angle=(float)random.NextDouble()*Mathf.PI*2;
                        float dist=dense?(float)random.NextDouble()*.38f:.37f;
                        float wx=x+(y&1)*.5f+Mathf.Cos(angle)*dist,wz=y*RowHeight+Mathf.Sin(angle)*dist;
                        if(woods){var tree=PlanetEnvironment.TreePosition(p,x,y,k);wx=(float)tree.X;wz=(float)tree.Y;}
                        var at=new Vector3(wx,ReliefHeight(wx,wz),wz);
                        if(Waterways.WetWorld(p.Kind) && at.y<.10f)continue;
                        var frame=ColonyModelFrame(at,Quaternion.identity,false,false);
                        float size=(dense?.64f:.16f)*(1+(float)random.NextDouble()*.65f);
                        batch.Place(frame*Matrix4x4.TRS(at,Quaternion.Euler(0,angle*Mathf.Rad2Deg,0),Vector3.one*size),new Vector2(wx,wz),roll);
                        if(plants)batch.Plant(dense,p.Kind==PlanetKind.Ocean,conifer,roll);
                        else batch.Stone(p.Kind,dense,roll);
                    }
                }
                if((y&3)==3 || y==p.Height-1)batch.Flush(root,material);
                yield return null;
            }
        }
    }

    // Scenery is static. Bake each rigid plant or outcrop into a handful of
    // regional meshes so a forest does not incur one draw call per leaf or trunk.
    internal sealed class SceneryBatch
    {
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<int> indices=new List<int>();
        private readonly List<Color> colors=new List<Color>();
        private readonly List<Vector2> uv=new List<Vector2>();
        private Matrix4x4 pose;
        private Vector2 chart;
        private float variation;
        internal void Place(Matrix4x4 frame,Vector2 coordinates,float seed){pose=frame;chart=coordinates;variation=seed;}
        internal void Plant(bool tall,bool coastal,bool conifer,float tint)
        {
            Color green=Color.Lerp(new Color(.10f,.26f,.13f),new Color(.31f,.49f,.12f),tint);
            if(!tall){Crown(new Vector3(0,.18f,0),new Vector3(.66f,.49f,.55f),green,6,.24f);return;}
            Crown(new Vector3(0,.34f,0),new Vector3(.10f,.82f,.12f),new Color(.30f,.19f,.095f),5,.72f);
            if(conifer)
            {
                for(int j=0;j<3;j++)
                    Crown(Vector3.up*(.44f+j*.22f),new Vector3(.82f-j*.19f,.62f,.78f-j*.17f),green*(.79f+.13f*j),7,.025f);
            }
            else
            {
                for(int j=0;j<4;j++)
                {
                    float a=j*2.4f+variation;
                    var shoulder=new Vector3(Mathf.Cos(a)*.17f,.70f+.08f*j,Mathf.Sin(a)*.17f);
                    Crown(shoulder,coastal?new Vector3(.60f,.34f,.52f):new Vector3(.53f,.56f,.54f),green*(.88f+.065f*j),7,.33f);
                }
            }
        }
        internal void Stone(PlanetKind kind,bool large,float tint)
        {
            bool ice=kind==PlanetKind.Ice || kind==PlanetKind.FracturedIce;
            var color=ice?Color.Lerp(new Color(.30f,.63f,.78f),new Color(.79f,.91f,.95f),tint):
                kind==PlanetKind.Desert?new Color(.62f,.32f,.145f):Color.Lerp(new Color(.30f,.30f,.33f),new Color(.54f,.45f,.37f),tint);
            if(kind==PlanetKind.Volcanic)color=Color.Lerp(new Color(.29f,.22f,.13f),new Color(.72f,.55f,.15f),tint);
            if(kind==PlanetKind.Hothouse || kind==PlanetKind.ColdDesert || kind==PlanetKind.HazyMoon)
                color=Color.Lerp(new Color(.35f,.20f,.13f),new Color(.62f,.37f,.19f),tint);
            var size=ice?new Vector3(.64f,large?.88f:.37f,.51f):new Vector3(.78f,.53f,.59f);
            Crown(Vector3.up*size.y*.33f,size,color,ice?5:7,ice?.64f:.41f);
        }

        // Three irregular rings give angular ice faces, broken rock and layered tree crowns.
        private void Crown(Vector3 center,Vector3 size,Color color,int sides,float cap)
        {
            int start=vertices.Count;
            for(int row=0;row<3;row++)
            {
                float radius=row==0?.73f:row==1?1:cap;
                for(int s=0;s<sides;s++)
                {
                    float a=s*Mathf.PI*2/sides+.20f*row;
                    float r=radius*(.90f+.13f*Mathf.Sin(3.1f*s+variation*8));
                    var v=new Vector3(r*Mathf.Cos(a)*.5f,row==0?-.51f:row==1?-.10f:.50f+.07f*Mathf.Cos(a),r*Mathf.Sin(a)*.5f);
                    vertices.Add(pose.MultiplyPoint3x4(center+Vector3.Scale(size,v)));
                    colors.Add(color*(.76f+.115f*row+.035f*Mathf.Cos(a)));uv.Add(chart);
                }
            }
            for(int s=0;s<sides;s++)
            {
                int next=(s+1)%sides;
                for(int r=0;r<2;r++)
                {
                    int a=start+r*sides+s,b=start+r*sides+next;
                    indices.Add(a);indices.Add(a+sides);indices.Add(b);
                    indices.Add(b);indices.Add(a+sides);indices.Add(b+sides);
                }
                if(s>0 && s<sides-1){indices.Add(start+2*sides);indices.Add(start+2*sides+next);indices.Add(start+2*sides+s);}
            }
        }
        internal void Flush(Transform parent,Material material)
        {
            if(vertices.Count==0)return;
            var mesh=new Mesh{name="Biomdetails",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
            var chunk=new GameObject(mesh.name);chunk.transform.SetParent(parent,false);
            chunk.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;
            chunk.AddComponent<MeshFilter>().sharedMesh=mesh;chunk.AddComponent<MeshRenderer>().sharedMaterial=material;
            vertices.Clear();colors.Clear();uv.Clear();indices.Clear();
        }
    }
}
