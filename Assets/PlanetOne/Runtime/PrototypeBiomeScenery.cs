using System.Collections;
using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private Transform biomeSceneryRoot;
        private Material biomeSceneryMaterial;
        private readonly Dictionary<int,Transform> sceneryChunks=new Dictionary<int,Transform>();
        private readonly SortedSet<int> dirtySceneryChunks=new SortedSet<int>();
        private int renderedSceneryRevision;
        private IEnumerator sceneryRebuild;
        private Transform replacementSceneryChunk;
        private int rebuildingSceneryStart;
        private readonly Dictionary<int,GroundSceneryMotion> movingScenery=new Dictionary<int,GroundSceneryMotion>();
        private readonly Dictionary<int,SimPoint> lastRockPositions=new Dictionary<int,SimPoint>();
        private readonly Dictionary<int,int> lastTreeMasks=new Dictionary<int,int>();
        private readonly HashSet<int> destroyedRockViews=new HashSet<int>();
        private readonly List<int> finishedScenery=new List<int>();

        private IEnumerator BuildBiomeScenery(PlanetState p)
        {
            ResetBiomeScenery();
            if(PlanetEnvironment.Airborne(p))yield break;
            biomeSceneryRoot=new GameObject("Landschaft · "+PlanetEnvironment.Name(p.Kind)).transform;
            biomeSceneryRoot.SetParent(surfaceRoot,false);
            biomeSceneryMaterial=new Material(Resources.Load<Shader>("BiomeScenery"));
            biomeSceneryRoot.gameObject.AddComponent<OwnedBiomeMaterial>().Material=biomeSceneryMaterial;
            renderedSceneryRevision=p.SceneryRevision;
            if(p.Scenery!=null)foreach(var entry in p.Scenery)
            {
                lastTreeMasks[entry.Key]=entry.Value.FallenTrees;
                if(entry.Value.RockMoved)lastRockPositions[entry.Key]=GroundScenery.LooseStone(p,entry.Key);
                if(entry.Value.RockDestroyed)destroyedRockViews.Add(entry.Key);
            }
            for(int y=0;y<p.Height;y+=4)
            {
                var chunk=NewSceneryChunk(y);
                sceneryChunks[y]=chunk;
                var fill=FillSceneryChunk(p,y,chunk);
                while(fill.MoveNext())yield return null;
            }
        }

        private Transform NewSceneryChunk(int start)
        {
            var root=new GameObject("Landschaftsabschnitt "+start).transform;
            root.SetParent(biomeSceneryRoot,false);
            return root;
        }

        private IEnumerator FillSceneryChunk(PlanetState p,int start,Transform root)
        {
            var batch=new SceneryBatch();
            for(int y=start;y<Mathf.Min(start+4,p.Height);y++)
            {
                for(int x=0;x<p.Width;x++)
                {
                    if(x>0 && (x&31)==0)yield return null;
                    int i=y*p.Width+x,terrain=p.Terrain[i];
                    if(Waterways.IsWater(terrain) || terrain==2 || terrain==3)continue;
                    var change=GroundScenery.Changed(p,i);
                    var random=new System.Random(unchecked((int)GroundScenery.Seed(p,i)));
                    float roll=(float)random.NextDouble();
                    bool woods=terrain==PlanetEnvironment.Woodland || (change?.FallenTrees??0)!=0;
                    if(GroundScenery.HasLooseStone(p,i) && !movingScenery.ContainsKey(i*4+3))
                    {
                        var stone=GroundScenery.LooseStone(p,i);
                        var chart=new Vector3((float)stone.X,ReliefHeight((float)stone.X,(float)stone.Y),(float)stone.Y);
                        batch.Place(ColonyModelFrame(chart,Quaternion.identity,false,false)*Matrix4x4.TRS(chart,Quaternion.Euler(0,roll*360,0),Vector3.one*.32f),new Vector2(chart.x,chart.z),roll);
                        batch.Stone(p.Kind,false,roll);
                    }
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
                        if(!woods && (cold>.94f || moisture<.24f)){if(!dense)continue;plants=false;}
                        scattered=forest*.57f;
                        conifer=cold>.64f;
                    }
                    if(!dense && (!plants || roll>scattered || p.Roads[i] || BuildingAt(p,x,y)!=null))continue;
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
                        bool fallen=woods && GroundScenery.Fallen(p,i,k);
                        if(fallen && movingScenery.ContainsKey(i*4+k))continue;
                        var rotation=Quaternion.Euler(0,fallen?(float)GroundScenery.TreeFallAngle(p,i,k):angle*Mathf.Rad2Deg,fallen?78:0);
                        if(fallen)at.y+=size*.08f;
                        batch.Place(frame*Matrix4x4.TRS(at,rotation,Vector3.one*size),new Vector2(wx,wz),roll);
                        if(plants)batch.Plant(dense,p.Kind==PlanetKind.Ocean,conifer,roll,!fallen);
                        else batch.Stone(p.Kind,dense,roll);
                    }
                }
            }
            batch.Flush(root,biomeSceneryMaterial);
        }

        private void UpdateBiomeScenery(PlanetState planet)
        {
            if(biomeSceneryRoot==null)return;
            finishedScenery.Clear();
            foreach(var pair in movingScenery)
                if(pair.Value==null || pair.Value.Finished){finishedScenery.Add(pair.Key);dirtySceneryChunks.Add((pair.Key/4/planet.Width)/4*4);}
            foreach(int key in finishedScenery)
            {
                var motion=movingScenery[key];
                if(motion!=null)Destroy(motion.gameObject);
                movingScenery.Remove(key);
            }
            if(renderedSceneryRevision!=planet.SceneryRevision)
            {
                if(planet.Scenery!=null)foreach(var entry in planet.Scenery)
                {
                    if(entry.Value.Revision<=renderedSceneryRevision)continue;
                    dirtySceneryChunks.Add((entry.Key/planet.Width)/4*4);
                    AnimateSceneryChange(planet,entry.Key,entry.Value);
                }
                renderedSceneryRevision=planet.SceneryRevision;
            }
            // Merge all contacts in a strip into a single mesh rebuild.
            if(sceneryRebuild==null)
            {
                if(dirtySceneryChunks.Count==0)return;
                rebuildingSceneryStart=dirtySceneryChunks.Min;dirtySceneryChunks.Remove(rebuildingSceneryStart);
                replacementSceneryChunk=NewSceneryChunk(rebuildingSceneryStart);
                replacementSceneryChunk.gameObject.SetActive(false);
                sceneryRebuild=FillSceneryChunk(planet,rebuildingSceneryStart,replacementSceneryChunk);
            }
            var timer=System.Diagnostics.Stopwatch.StartNew();
            do
            {
                if(sceneryRebuild.MoveNext())continue;
                if(sceneryChunks.TryGetValue(rebuildingSceneryStart,out var old) && old!=null)
                {old.gameObject.SetActive(false);Destroy(old.gameObject);}
                replacementSceneryChunk.gameObject.SetActive(true);
                sceneryChunks[rebuildingSceneryStart]=replacementSceneryChunk;
                sceneryRebuild=null;replacementSceneryChunk=null;break;
            }while(timer.Elapsed.TotalMilliseconds<2);
        }

        private void ResetBiomeScenery()
        {
            biomeSceneryRoot=null;sceneryChunks.Clear();dirtySceneryChunks.Clear();
            movingScenery.Clear();lastRockPositions.Clear();lastTreeMasks.Clear();destroyedRockViews.Clear();
            sceneryRebuild=null;replacementSceneryChunk=null;
        }

        private void AnimateSceneryChange(PlanetState p,int index,GroundSceneryState change)
        {
            int x=index%p.Width,y=index/p.Width;
            bool animate=movingScenery.Count<48 && LocalSuspensionActive &&
                SuspensionNear(MarkerAnchor(HexGrid.ToWorld(x,y))) && simulation.IsCellVisible(p,PlayerFactionId,x,y);
            lastTreeMasks.TryGetValue(index,out int previousMask);
            for(int tree=0;tree<PlanetEnvironment.TreesPerCell;tree++)
            {
                int bit=1<<tree;
                if(animate && (change.FallenTrees&bit)!=0 && (previousMask&bit)==0)
                {
                    var point=PlanetEnvironment.TreePosition(p,x,y,tree);
                    movingScenery[index*4+tree]=CreateSceneryMotion(p,point,true,false,index+tree,(float)GroundScenery.TreeFallAngle(p,index,tree));
                }
            }
            lastTreeMasks[index]=change.FallenTrees;
            int rockKey=index*4+3;
            var oldRock=lastRockPositions.TryGetValue(index,out var previous)?previous:GroundScenery.OriginalStone(p,index);
            if(change.RockDestroyed)
            {
                if(movingScenery.TryGetValue(rockKey,out var old) && old!=null)Destroy(old.gameObject);
                movingScenery.Remove(rockKey);
                if(destroyedRockViews.Add(index) && animate)
                {
                    var point=change.RockDamage>0?HexGrid.ToWorld(x,y):oldRock;
                    for(int i=0;i<3;i++)CreateSceneryMotion(p,point,false,true,index+i);
                }
            }
            else if(change.RockMoved && animate)
            {
                if(!movingScenery.TryGetValue(rockKey,out var motion) || motion==null)
                    movingScenery[rockKey]=motion=CreateSceneryMotion(p,oldRock,false,false,index);
                var anchor=MarkerAnchor(GroundScenery.LooseStone(p,index));
                motion.SetDestination(anchor+anchor.normalized*.10f);
            }
            if(change.RockMoved)lastRockPositions[index]=GroundScenery.LooseStone(p,index);
        }

        private GroundSceneryMotion CreateSceneryMotion(PlanetState p,SimPoint chart,bool tree,bool fragment,int salt,float treeAngle=0)
        {
            var physical=MarkerAnchor(chart);
            var radial=physical.normalized;
            var forward=Vector3.Cross(radial,Mathf.Abs(radial.y)>.9f?Vector3.right:Vector3.up).normalized;
            var pose=Quaternion.LookRotation(forward,radial)*Quaternion.Euler(0,(salt%360)*1f,0);
            if(tree)
            {
                var at=new Vector3((float)chart.X,ReliefHeight((float)chart.X,(float)chart.Y),(float)chart.Y);
                pose=ColonyModelFrame(at,Quaternion.identity,false,false).rotation*Quaternion.Euler(0,treeAngle,0);
            }
            float height=tree?.35f:fragment?.06f:.10f;
            var root=new GameObject(tree?"Fallender Baum":fragment?"Felstrümmer":"Rollender Stein").transform;
            root.SetParent(biomeSceneryRoot,false);
            root.SetPositionAndRotation(physical+radial*height,pose);
            var batch=new SceneryBatch();
            float size=tree?.82f:fragment?.16f:.32f;
            float tint=(GroundScenery.Seed(p,salt)%100)*.01f;
            batch.Place(Matrix4x4.TRS(Vector3.down*height,Quaternion.identity,Vector3.one*size),new Vector2((float)chart.X,(float)chart.Y),tint);
            if(tree)batch.Plant(true,p.Kind==PlanetKind.Ocean,false,tint,false);
            else batch.Stone(p.Kind,false,tint);
            batch.Flush(root,biomeSceneryMaterial);
            var motion=root.gameObject.AddComponent<GroundSceneryMotion>();
            motion.Initialize(this,!tree && !fragment,fragment,fragment?pose*new Vector3(.65f,1.8f,.3f):Vector3.zero,fragment?.05f:.10f);
            return motion;
        }
    }

    // Scenery is static. Bake each rigid plant or outcrop into a handful of
    // regional meshes so a forest does not incur one draw call per leaf or trunk.
    internal sealed class SceneryBatch
    {
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<int> indices=new List<int>();
        private readonly List<Color> colors=new List<Color>();
        private readonly List<Vector2> uv=new List<Vector2>(),wind=new List<Vector2>();
        private Matrix4x4 pose;
        private Vector2 chart;
        private float variation;
        internal void Place(Matrix4x4 frame,Vector2 coordinates,float seed){pose=frame;chart=coordinates;variation=seed;}
        internal void Plant(bool tall,bool coastal,bool conifer,float tint,bool moving=true)
        {
            Color green=Color.Lerp(new Color(.10f,.26f,.13f),new Color(.31f,.49f,.12f),tint);
            if(!tall){Crown(new Vector3(0,.18f,0),new Vector3(.66f,.49f,.55f),green,6,.24f,moving?.08f:0);return;}
            Crown(new Vector3(0,.34f,0),new Vector3(.10f,.82f,.12f),new Color(.30f,.19f,.095f),5,.72f);
            if(conifer)
            {
                for(int j=0;j<3;j++)
                    Crown(Vector3.up*(.44f+j*.22f),new Vector3(.82f-j*.19f,.62f,.78f-j*.17f),green*(.79f+.13f*j),7,.025f,moving?.055f*(j+1):0);
            }
            else
            {
                for(int j=0;j<4;j++)
                {
                    float a=j*2.4f+variation;
                    var shoulder=new Vector3(Mathf.Cos(a)*.17f,.70f+.08f*j,Mathf.Sin(a)*.17f);
                    Crown(shoulder,coastal?new Vector3(.60f,.34f,.52f):new Vector3(.53f,.56f,.54f),green*(.88f+.065f*j),7,.33f,moving?.09f:0);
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
        private void Crown(Vector3 center,Vector3 size,Color color,int sides,float cap,float sway=0)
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
                    colors.Add(color*(.76f+.115f*row+.035f*Mathf.Cos(a)));uv.Add(chart);wind.Add(new Vector2(sway*(row+1)/3,variation));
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
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetUVs(1,wind);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
            var chunk=new GameObject(mesh.name);chunk.transform.SetParent(parent,false);
            chunk.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;
            chunk.AddComponent<MeshFilter>().sharedMesh=mesh;chunk.AddComponent<MeshRenderer>().sharedMaterial=material;
            vertices.Clear();colors.Clear();uv.Clear();wind.Clear();indices.Clear();
        }
    }
}
