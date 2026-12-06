using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PlanetOne.Core
{
    // A local straight segment or, over a chart boundary and longer distances,
    // a great-circle arc. Terrain sampling and actual motion use the same curve.
    internal readonly struct SurfaceLeg
    {
        private readonly PlanetState planet;
        private readonly SimPoint start,end;
        private readonly GlobeDirection a,b;
        private readonly double angle;
        public readonly double Length;
        public bool Curved => angle>0;

        public SurfaceLeg(PlanetState p,SimPoint from,SimPoint to,bool geodesic=false)
        {
            planet=p;start=from;end=to;a=default;b=default;angle=0;
            double dx=to.X-from.X,dy=to.Y-from.Y;
            Length=Math.Sqrt(dx*dx+dy*dy);
            if(!geodesic && Length<=16)
            {
                var image=PlanetGrid.SurfaceImage(p.Width,p.Height,from,to,out bool folded);
                if(!folded && Math.Abs(image.X-to.X)<1e-8)return;
            }
            a=PlanetGeography.Direction(p,from.X,from.Y/HexGrid.RowHeight);
            b=PlanetGeography.Direction(p,to.X,to.Y/HexGrid.RowHeight);
            angle=2*Math.Asin(Math.Min(1,Math.Sqrt(a.SquaredDistance(b))*.5));
            Length=angle*(geodesic?PlanetGrid.SurfaceRadius(p):PlanetGrid.NavigationRadius(p));
        }

        public bool Ambiguous => angle>Math.PI-.00001;
        public SimPoint Point(double t)
        {
            if(t<=0)return start;
            if(t>=1)return end;
            if(!Curved)return new SimPoint(start.X+(end.X-start.X)*t,start.Y+(end.Y-start.Y)*t);
            double u=Math.Sin((1-t)*angle),v=Math.Sin(t*angle);
            return PlanetGeography.SurfacePoint(planet,GeodesicGrid.Unit(a.X*u+b.X*v,a.Y*u+b.Y*v,a.Z*u+b.Z*v));
        }
    }

    internal sealed class SurfaceRoutes
    {
        private static readonly ConditionalWeakTable<PlanetState,SurfaceRoutes> maps =
            new ConditionalWeakTable<PlanetState,SurfaceRoutes>();
        private readonly GlobeDirection[] centers;
        private readonly double[] edgeCosts;
        private readonly int[] neighbors;
        private readonly int width, height;
        private SearchBuffer spareSearch;

        private sealed class SearchBuffer
        {
            internal readonly int[] Seen,Parent;
            internal readonly double[] Cost;
            internal readonly SortedSet<(double estimate,int cell)> Pending=new SortedSet<(double,int)>();
            internal int Generation;
            internal SearchBuffer(int count)
            {Seen=new int[count];Parent=new int[count];Cost=new double[count];}
            internal void Begin()
            {
                if(Generation==int.MaxValue){Array.Clear(Seen,0,Seen.Length);Generation=0;}
                Generation++;
            }
        }

        private SurfaceRoutes(PlanetState p)
        {
            width=p.Width; height=p.Height;
            centers=new GlobeDirection[width*height];
            neighbors=new int[centers.Length*6]; edgeCosts=new double[neighbors.Length];
            for(int i=0;i<centers.Length;i++)
                centers[i]=PlanetGeography.Direction(p,i%width+(i/width%2)*.5,i/width);
            var relief=new PlanetGeography(p,p.TerrainSeed);
            double radius=PlanetGrid.SurfaceRadius(p),verticalScale=p.Solar==null?.64:.23;
            var elevation=new double[centers.Length];
            if(!PlanetEnvironment.Airborne(p))for(int i=0;i<centers.Length;i++)
                elevation[i]=Waterways.IsWater(p.Terrain[i])?0:verticalScale*relief.Elevation(centers[i]);
            for(int i=0;i<centers.Length;i++) for(int d=0;d<6;d++)
            {
                var cell=PlanetGrid.Neighbor(p,i%width,i/width,d);
                int next=cell.Y*width+cell.X;
                neighbors[i*6+d]=next;
                double arc=Arc(centers[i],centers[next]);
                double grade=Math.Abs(elevation[i]-elevation[next])/Math.Max(.0001,arc*radius);
                edgeCosts[i*6+d]=arc*(1+2*Math.Max(0,grade-.28));
            }
        }

        private static double Arc(GlobeDirection a,GlobeDirection b)
        { return 2*Math.Asin(Math.Min(1,Math.Sqrt(a.SquaredDistance(b))*.5)); }

        internal static SurfaceRoutes For(PlanetState p)
        {
            var map=maps.GetValue(p,planet=>new SurfaceRoutes(planet));
            if(map.width==p.Width && map.height==p.Height)return map;
            maps.Remove(p);
            return maps.GetValue(p,planet=>new SurfaceRoutes(planet));
        }

        // Angular distance is an admissible A* bound for an exact destination.
        // For a firing position or another arrival area use Dijkstra's ordering.
        internal List<GridCell> Find(int start,int goal,Predicate<int> arrived,Func<int,GridCell,int,bool> passable)
        {
            // All movement profiles use this search. Only visited cells are written.
            // A nested query can rent its own buffer while the outer frontier is live.
            var search=spareSearch??new SearchBuffer(centers.Length);
            spareSearch=null;search.Begin();
            try{return Find(search,start,goal,arrived,passable);}
            finally{search.Pending.Clear();spareSearch=search;}
        }

        private List<GridCell> Find(SearchBuffer search,int start,int goal,Predicate<int> arrived,Func<int,GridCell,int,bool> passable)
        {
            var cost=search.Cost;var parent=search.Parent;var pending=search.Pending;
            var seen=search.Seen;int generation=search.Generation;
            seen[start]=generation;
            double Estimate(int cell)=>goal<0?0:Arc(centers[cell],centers[goal]);
            cost[start]=0;parent[start]=start;pending.Add((Estimate(start),start));
            while(pending.Count>0)
            {
                var head=pending.Min; pending.Remove(head);
                int at=head.cell;
                if(arrived(at))
                {
                    var path=new List<GridCell>();
                    for(int i=at;;i=parent[i])
                    {path.Add(new GridCell(i%width,i/width));if(i==start)break;}
                    path.Reverse();return path;
                }
                for(int d=0;d<6;d++)
                {
                    int edge=at*6+d,next=neighbors[edge];
                    double candidate=cost[at]+edgeCosts[edge];
                    if(seen[next]==generation && candidate>=cost[next]-1e-12)continue;
                    if(!passable(at,new GridCell(next%width,next/width),d))continue;
                    double bound=Estimate(next);
                    if(seen[next]==generation)pending.Remove((cost[next]+bound,next));
                    seen[next]=generation;
                    parent[next]=at;cost[next]=candidate;pending.Add((candidate+bound,next));
                }
            }
            return null;
        }
    }
}
