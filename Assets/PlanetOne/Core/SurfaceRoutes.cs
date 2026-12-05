using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PlanetOne.Core
{
    internal sealed class SurfaceRoutes
    {
        private static readonly ConditionalWeakTable<PlanetState,SurfaceRoutes> maps =
            new ConditionalWeakTable<PlanetState,SurfaceRoutes>();
        private readonly GlobeDirection[] centers;
        private readonly double[] edgeCosts;
        private readonly int[] neighbors;
        private readonly int width, height;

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

        // A straight line on the flat chart can bow away from the shortest arc.
        // Only smooth a segment while it stays within a fraction of a cell of that arc.
        internal bool CanStraighten(PlanetState p,GridCell a,GridCell b)
        {
            if(PlanetGrid.MayShorten(width,height,a,b))return false;
            // In one local neighbourhood keep the established straight formation corridors.
            if(HexGrid.Steps(a.X,a.Y,b.X,b.Y)<=Math.Max(2,width/4))return true;
            var start=HexGrid.ToWorld(a.X,a.Y);var end=HexGrid.ToWorld(b.X,b.Y);
            var u=centers[a.Y*width+a.X];var v=centers[b.Y*width+b.X];
            double nx=u.Y*v.Z-u.Z*v.Y,ny=u.Z*v.X-u.X*v.Z,nz=u.X*v.Y-u.Y*v.X;
            double length=Math.Sqrt(nx*nx+ny*ny+nz*nz);
            if(length<.000001)return false;
            double tolerance=Math.Sin(.25*2*Math.PI/width)*length;
            for(int i=1;i<4;i++)
            {
                double t=i*.25;
                var n=PlanetGeography.Direction(p,start.X+(end.X-start.X)*t,(start.Y+(end.Y-start.Y)*t)/HexGrid.RowHeight);
                if(Math.Abs(nx*n.X+ny*n.Y+nz*n.Z)>tolerance)return false;
            }
            return true;
        }

        // Angular distance is an admissible A* bound for an exact destination.
        // For a firing position or another arrival area use Dijkstra's ordering.
        internal List<GridCell> Find(int start,int goal,Predicate<int> arrived,Func<int,GridCell,int,bool> passable)
        {
            var cost=new double[centers.Length]; var parent=new int[centers.Length];
            for(int i=0;i<cost.Length;i++)cost[i]=double.PositiveInfinity;
            var pending=new SortedSet<(double estimate,int cell)>();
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
                    if(candidate>=cost[next]-1e-12)continue;
                    if(!passable(at,new GridCell(next%width,next/width),d))continue;
                    double bound=Estimate(next);
                    if(!double.IsPositiveInfinity(cost[next]))pending.Remove((cost[next]+bound,next));
                    parent[next]=at;cost[next]=candidate;pending.Add((candidate+bound,next));
                }
            }
            return null;
        }
    }
}
