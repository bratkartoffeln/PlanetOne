using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private readonly Dictionary<int,Transform> trailViews=new Dictionary<int,Transform>();
        private readonly Dictionary<int,int> trailShapes=new Dictionary<int,int>();
        private readonly Dictionary<int,long> trailDocks=new Dictionary<int,long>();
        internal Mesh TrailMeshAt(PlanetState p,int x,int y)
        {return trailViews.TryGetValue(y*p.Width+x,out var view)?view.GetComponent<MeshFilter>().sharedMesh:null;}
        private PlanetState trailPlanet;
        private Transform trailRoot;
        private long trailTick=-1;
        private Material trailMaterial;
        internal int RenderedTrailCount {get{return trailViews.Count;}}
        private void UpdateGroundTrails(PlanetState planet)
        {
            if(trailPlanet!=planet||trailRoot!=surfaceRoot)
            {foreach(var view in trailViews.Values)if(view!=null)Destroy(view.gameObject);trailViews.Clear();trailShapes.Clear();trailDocks.Clear();trailPlanet=planet;trailRoot=surfaceRoot;trailTick=-1;}
            if(AtmosphereSurface)return;
            if(trailTick==simulation.State.Tick)return;trailTick=simulation.State.Tick;
            var shapes=new Dictionary<int,int>();var strengths=new Dictionary<int,float>();
            foreach(var trail in planet.Trails)
            {
                float strength=(float)trail.Strength(simulation.State.Tick);if(strength<.025f)continue;
                AddTrailEnd(planet,trail.From,trail.To,strength,shapes,strengths);AddTrailEnd(planet,trail.To,trail.From,strength,shapes,strengths);
            }
            var removed=new List<int>();foreach(var entry in trailViews)if(!shapes.ContainsKey(entry.Key))removed.Add(entry.Key);
            foreach(int key in removed){if(trailViews[key]!=null)Destroy(trailViews[key].gameObject);trailViews.Remove(key);trailShapes.Remove(key);trailDocks.Remove(key);}
            if(trailMaterial==null)trailMaterial=new Material(Resources.Load<Shader>("GroundTrail"));
            foreach(var entry in shapes)
            {
                int x=entry.Key%planet.Width,y=entry.Key/planet.Width;
                long dockId=0;
                foreach(var b in planet.Buildings)
                    if(!b.Destroyed && b.X==x && b.Y==y && b.Kind!=BuildingKind.Gate && BuildingInSight(planet,b) && buildingViews.ContainsKey(b.Id))
                        dockId=unchecked(dockId*397+b.Id);
                Transform view;int old;
                if(!trailViews.TryGetValue(entry.Key,out view)||view==null||!trailShapes.TryGetValue(entry.Key,out old)||old!=entry.Value||trailDocks[entry.Key]!=dockId)
                {
                    if(view!=null)Destroy(view.gameObject);
                    view=BuildTrailMesh(planet,entry.Key,entry.Value);trailDocks[entry.Key]=dockId;trailViews[entry.Key]=view;trailShapes[entry.Key]=entry.Value;
                }
                var properties=new MaterialPropertyBlock();
                Color color=planet.Kind==PlanetKind.Ice?new Color(.38f,.43f,.45f):planet.Kind==PlanetKind.Desert?new Color(.35f,.24f,.13f):new Color(.19f,.14f,.08f);
                color.a=Mathf.Lerp(.06f,.48f,strengths[entry.Key]);properties.SetColor("_Color",color);view.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
            }
        }
        private static void AddTrailEnd(PlanetState p,int from,int to,float strength,Dictionary<int,int> shapes,Dictionary<int,float> strengths)
        {
            if(Waterways.IsWater(p.Terrain[from]))return;
            for(int d=0;d<6;d++)
            {
                var n=PlanetGrid.Neighbor(p,from%p.Width,from/p.Width,d);if(n.X!=to%p.Width||n.Y!=to/p.Width)continue;
                int shape;float prior;shapes.TryGetValue(from,out shape);strengths.TryGetValue(from,out prior);shapes[from]=shape|(1<<d);strengths[from]=Mathf.Max(prior,strength);break;
            }
        }
        private void AddDockTrail(List<Vector3> vertices,List<int> indices,GridCell cell,GridCell neighbor,SimPoint dock,bool freeSite)
        {
            var p=surfacePlanet;
            var center=HexGrid.ToWorld(cell.X,cell.Y);
            Vector3 Sample(float t)
            {
                float remaining=.5f*t;
                var road=PlanetGrid.EdgePosition(p.Width,p.Height,cell,neighbor,remaining);
                var turn=freeSite?PlanetGrid.SurfaceLerp(p,dock,road,Mathf.SmoothStep(0,1,remaining/.85f)):
                    ApproachServicePoint(cell,neighbor,road,dock,remaining/.85f);
                var near=PlanetGrid.SurfaceImage(p.Width,p.Height,center,turn,out _);
                road=PlanetGrid.SurfaceImage(p.Width,p.Height,center,road,out _);
                // Meet the adjacent ground ribbon on the shared edge with matching tangent.
                float join=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.50f,remaining));
                return new Vector3(Mathf.Lerp((float)near.X,(float)road.X,join),0,Mathf.Lerp((float)near.Y,(float)road.Y,join));
            }
            int first=vertices.Count;
            const int segments=18;
            for(int i=0;i<=segments;i++)
            {
                float t=i/(float)segments;
                var tangent=Sample(Mathf.Min(1,t+.015f))-Sample(Mathf.Max(0,t-.015f));
                AddRibbonSection(vertices,indices,Sample(t),tangent,.19f,.006f,first,i,segments);
            }
        }

        private Transform BuildTrailMesh(PlanetState p,int cell,int shape)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();var ends=new List<Vector3>();
            var center=SurfacePosition(cell%p.Width,0,cell/p.Width);
            var at=new GridCell(cell%p.Width,cell/p.Width);
            for(int d=0;d<6;d++)
            {
                if((shape&(1<<d))==0)continue;
                var neighbor=PlanetGrid.Neighbor(p,at.X,at.Y,d);
                bool docked=false;
                foreach(var b in p.Buildings)
                {
                    if(b.X!=at.X || b.Y!=at.Y || b.Destroyed || b.Kind==BuildingKind.Gate || !BuildingInSight(p,b) ||
                        !buildingViews.TryGetValue(b.Id,out var model))continue;
                    if(b.Site!=null && !b.Site.AutomaticApproach && !SurfaceSite.AccessCell(p,b).Equals(neighbor))continue;
                    AddDockTrail(vertices,triangles,at,neighbor,model.GetComponent<ColonyActivity>().LoadingPoint,b.Site!=null && !b.Site.AutomaticApproach);
                    docked=true;
                }
                if(!docked)
                {
                    var n=HexGrid.Neighbor(at.X,at.Y,d);
                    ends.Add(Vector3.Lerp(center,SurfacePosition(n.X,0,n.Y),.51f));
                }
            }
            if(ends.Count==1)AddCurvedRibbon(vertices,triangles,ends[0],center,center,.19f,.006f);
            else for(int a=0;a<ends.Count;a++)for(int b=a+1;b<ends.Count;b++)AddCurvedRibbon(vertices,triangles,ends[a],center,ends[b],.19f,.006f);
            var uv=new List<Vector2>();for(int i=0;i<vertices.Count;i++)uv.Add(new Vector2((i%38)/2f/18f,i%2));
            // Use the rendered terrain triangles for height, bounds and culling. A smooth
            // chart projection can otherwise bury a ribbon where the dock meets a slope.
            var chart=new List<Vector2>(vertices.Count);
            for(int i=0;i<vertices.Count;i++)
            {
                var v=vertices[i];chart.Add(new Vector2(v.x,v.z));
                var ground=TerrainPoint(v);
                vertices[i]=ground+ground.normalized*.012f;
            }
            var mesh=new Mesh{name="Befahrene Bodenspur"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);
            mesh.SetUVs(0,uv);mesh.SetUVs(1,chart);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var root=new GameObject("Nutzungsspur").transform;root.SetParent(surfaceRoot,false);root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=trailMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            root.gameObject.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;return root;
        }
    }
}
