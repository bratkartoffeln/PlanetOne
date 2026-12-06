using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private Mesh trailMesh;
        private Material trailMaterial;
        private Transform trailRoot;
        private long trailTick;
        private float trailRefresh;
        private readonly Dictionary<TrailStroke,GroundRibbon> ribbonCache=new Dictionary<TrailStroke,GroundRibbon>();
        private readonly List<Vector3> trailVertices=new List<Vector3>();
        private readonly List<Vector2> trailCoords=new List<Vector2>(),trailUV=new List<Vector2>();
        private readonly List<Color32> trailColors=new List<Color32>();
        private readonly List<int> trailIndices=new List<int>();
        private const int TrailSections=5;
        private sealed class GroundRibbon
        {
            public double Min,Max;
            public SimPoint Dock;
            public readonly Vector3[] Vertices=new Vector3[(TrailSections+1)*2];
            public readonly Vector2[] Chart=new Vector2[TrailSections+1];
        }
        internal int RenderedTrailCount=>trailIndices.Count/(TrailSections*6);
        internal Mesh WornRoadMesh=>trailMesh;

        private void UpdateGroundTrails(PlanetState p)
        {
            if(AtmosphereSurface)return;
            if(trailRoot!=surfaceRoot || trailMesh==null)
            {
                trailRoot=surfaceRoot;trailTick=-1;trailRefresh=0;ribbonCache.Clear();
                var root=new GameObject("Befahrene Wege");root.transform.SetParent(surfaceRoot,false);
                trailMesh=new Mesh{name="Gefahrene Transportstrecken",indexFormat=IndexFormat.UInt32};trailMesh.MarkDynamic();
                root.AddComponent<MeshFilter>().sharedMesh=trailMesh;
                root.AddComponent<OwnedSurfaceMesh>().Mesh=trailMesh;
                if(trailMaterial==null)trailMaterial=new Material(Resources.Load<Shader>("GroundTrail"));
                var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=trailMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;
                trailMaterial.color=p.Kind==PlanetKind.Ice?new Color(.38f,.43f,.45f):p.Kind==PlanetKind.Desert?new Color(.35f,.24f,.13f):new Color(.19f,.14f,.08f);
            }
            if(trailTick==simulation.State.Tick || !simulation.State.Paused && Time.unscaledTime<trailRefresh)return;
            trailTick=simulation.State.Tick;trailRefresh=Time.unscaledTime+.25f;
            trailVertices.Clear();trailCoords.Clear();trailUV.Clear();trailColors.Clear();trailIndices.Clear();
            int strokes=0;
            foreach(var edge in p.Trails)
            {
                if(edge.Strokes==null)continue;
                strokes+=edge.Strokes.Count;
                foreach(var stroke in edge.Strokes)
                {
                    float strength=(float)stroke.RoadStrength(trailTick);
                    if(strength<.012f)continue;
                    var dock=new SimPoint();BuildingState building=null;
                    if(stroke.Dock!=0 && buildingViews.TryGetValue(stroke.Dock,out var model))
                    {
                        building=p.Buildings.Find(b=>b.Id==stroke.Dock);
                        var activity=model.GetComponent<ColonyActivity>();dock=stroke.Work?activity.WorkPoint:activity.LoadingPoint;
                    }
                    if(!ribbonCache.TryGetValue(stroke,out var ribbon))
                        ribbonCache[stroke]=ribbon=new GroundRibbon{Min=-1};
                    if(ribbon.Min!=stroke.Min || ribbon.Max!=stroke.Max || ribbon.Dock.X!=dock.X || ribbon.Dock.Y!=dock.Y)
                        SampleRibbon(p,stroke,ribbon,building,dock);
                    var ink=new Color32(stroke.Asphalt?(byte)255:(byte)0,255,255,(byte)(255*Mathf.Lerp(.20f,.75f,Mathf.Sqrt(strength))));
                    int first=trailVertices.Count;
                    trailVertices.AddRange(ribbon.Vertices);
                    for(int i=0;i<=TrailSections;i++)
                    {
                        trailCoords.Add(ribbon.Chart[i]);trailCoords.Add(ribbon.Chart[i]);
                        trailUV.Add(new Vector2(i,0));trailUV.Add(new Vector2(i,1));
                        trailColors.Add(ink);trailColors.Add(ink);
                        if(i==TrailSections)continue;
                        var chart=ribbon.Chart[i];var cell=HexGrid.FromWorld(chart.x,chart.y);
                        if(cell.X>=0 && cell.X<p.Width && cell.Y>=0 && cell.Y<p.Height && Waterways.IsWater(p.Terrain[cell.Y*p.Width+cell.X]))continue;
                        int n=first+2*i;
                        trailIndices.Add(n);trailIndices.Add(n+2);trailIndices.Add(n+1);
                        trailIndices.Add(n+1);trailIndices.Add(n+2);trailIndices.Add(n+3);
                    }
                }
            }
            if(ribbonCache.Count>strokes+64)ribbonCache.Clear();
            trailMesh.Clear();trailMesh.SetVertices(trailVertices);trailMesh.SetColors(trailColors);
            trailMesh.SetUVs(0,trailUV);trailMesh.SetUVs(1,trailCoords);trailMesh.SetTriangles(trailIndices,0);
        }

        private void SampleRibbon(PlanetState p,TrailStroke s,GroundRibbon ribbon,BuildingState building,SimPoint dock)
        {
            var a=PlanetGrid.SurfaceImage(p.Width,p.Height,s.Middle,s.A,out _);
            var b=PlanetGrid.SurfaceImage(p.Width,p.Height,s.Middle,s.B,out _);
            var neighbor=new GridCell(s.Neighbor%p.Width,s.Neighbor/p.Width);
            Vector3 Sample(float t,out Vector2 chart)
            {
                float u=1-t;
                var point=new SimPoint(u*(1-2*t)*a.X+4*u*t*s.Middle.X+t*(2*t-1)*b.X,
                                       u*(1-2*t)*a.Y+4*u*t*s.Middle.Y+t*(2*t-1)*b.Y);
                point=PlanetGrid.CanonicalPoint(p.Width,p.Height,point);
                if(building!=null)point=DrawnApproach(building,new GridCell(building.X,building.Y),neighbor,point,dock,Mathf.Lerp(s.ApproachA,s.ApproachB,t),s.FreeCourse,s.Work);
                chart=new Vector2((float)point.X,(float)point.Y);
                return TerrainPoint(new Vector3(chart.x,0,chart.y));
            }
            for(int i=0;i<=TrailSections;i++)
            {
                float t=Mathf.Lerp((float)s.Min,(float)s.Max,i/(float)TrailSections);
                var center=Sample(t,out ribbon.Chart[i]);
                var tangent=Sample(Mathf.Min(1,t+.012f),out _)-Sample(Mathf.Max(0,t-.012f),out _);
                var side=Vector3.Cross(center.normalized,tangent).normalized*.17f;
                ribbon.Vertices[2*i]=TrackContact(center-side);ribbon.Vertices[2*i+1]=TrackContact(center+side);
            }
            ribbon.Min=s.Min;ribbon.Max=s.Max;ribbon.Dock=dock;
        }
    }
}
