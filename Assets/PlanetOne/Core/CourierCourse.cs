using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract,Serializable]
    internal sealed class CourierCourse
    {
        [DataMember] public SimPoint[] Points;
        [DataMember(EmitDefaultValue=false)] public bool EdgeBerths;
        [IgnoreDataMember] private double[] cumulative;
        [IgnoreDataMember] private SurfaceLeg[] legs;
        [DataMember(EmitDefaultValue=false)] public long? CheckedTopology;
        internal static GlobeDirection Normal(PlanetState p,SimPoint q) =>
            PlanetGeography.Direction(p,q.X,q.Y/HexGrid.RowHeight);
        internal static double Distance(PlanetState p,SimPoint a,SimPoint b) =>
            PlanetGrid.SurfaceRadius(p)*2*Math.Asin(Math.Min(1,Math.Sqrt(Normal(p,a).SquaredDistance(Normal(p,b)))*.5));
        internal double Length(PlanetState p)
        {
            if(cumulative==null)
            {
                cumulative=new double[Points.Length];
                legs=new SurfaceLeg[Points.Length-1];
                for(int i=1;i<Points.Length;i++)
                {
                    legs[i-1]=new SurfaceLeg(p,Points[i-1],Points[i],true);
                    cumulative[i]=cumulative[i-1]+legs[i-1].Length;
                }
            }
            return cumulative[cumulative.Length-1];
        }
        internal CourierCourse Reversed()
        {
            var points=(SimPoint[])Points.Clone();
            Array.Reverse(points);
            return new CourierCourse{Points=points,CheckedTopology=CheckedTopology,EdgeBerths=EdgeBerths};
        }
        internal int NextVertex(PlanetState p,double fraction)
        {
            double at=Length(p)*fraction;
            int index=Array.BinarySearch(cumulative,at);
            return index>=0?index+1:~index;
        }
        internal SimPoint Position(PlanetState p,double fraction)
        {
            if(fraction<=0)return Points[0];
            if(fraction>=1)return Points[Points.Length-1];
            double d=Length(p)*fraction;
            int i=Array.BinarySearch(cumulative,d);
            if(i>=0)return Points[i];
            i=~i;
            return legs[i-1].Point((d-cumulative[i-1])/(cumulative[i]-cumulative[i-1]));
        }
    }

    public sealed partial class GameSimulation
    {
        private static bool CourierLegClear(PlanetState p,CargoRoutes map,SimPoint from,SimPoint to,
            BuildingState origin,BuildingState destination)
        {
            var leg=new SurfaceLeg(p,from,to,true);
            if(leg.Ambiguous)return false;
            var a=CourierCourse.Normal(p,from);var b=CourierCourse.Normal(p,to);
            foreach(var obstacle in map.Obstacles)
                if(obstacle.building!=origin && obstacle.building!=destination &&
                    obstacle.shape.Blocks(a,b,GroundCourierRadius(null)))return false;
            int samples=Math.Max(1,(int)Math.Ceiling(leg.Length*6));
            var previous=SurfaceSite.Cell(p,a);
            for(int i=1;i<=samples;i++)
            {
                var cell=SurfaceSite.Cell(p,CourierCourse.Normal(p,leg.Point(i/(double)samples)));
                int index=cell.Y*p.Width+cell.X;
                if(PlanetEnvironment.BlocksGround(p.Terrain[index]) && !(Waterways.IsWater(p.Terrain[index]) && map.Passage[index]!=0))return false;
                if(!previous.Equals(cell) && (map.Passage[index]!=0 || map.Passage[previous.Y*p.Width+previous.X]!=0) &&
                    !GateEdgeOpen(p,previous,cell))return false;
                previous=cell;
            }
            return true;
        }

        // Open sites permit direct great-circle segments. Obstructed segments use actual
        // hull corners and traversable terrain waypoints as a visibility graph.
        private static CourierCourse PlanCourierCourse(PlanetState p,List<GridCell> corridor,BuildingState source,
            BuildingState target,bool sourceWork,bool targetWork,SimPoint? resume=null)
        {
            if(target==null || corridor.Count<2)return null;
            var map=CargoTopology(p);
            bool reusable=!resume.HasValue && source?.Id>0 && target.Id>0;
            long pathHash=17;
            if(reusable)unchecked{foreach(var cell in corridor)pathHash=pathHash*31+cell.Y*p.Width+cell.X;}
            var key=(source?.Id??0,target.Id,sourceWork,targetWork,pathHash);
            CourierCourse Copy(CourierCourse c)=>c==null?null:new CourierCourse{Points=c.Points,EdgeBerths=c.EdgeBerths,CheckedTopology=map.Topology};
            if(reusable && map.Courses.TryGetValue(key,out var stored))return Copy(stored);
            List<(SimPoint dock,SimPoint outside)> Berths(BuildingState building,bool work,bool departing)
            {
                var berths=new List<(SimPoint dock,SimPoint outside)>();
                if(building==null)
                {
                    var q=resume??HexGrid.ToWorld(corridor[0].X,corridor[0].Y);
                    berths.Add((q,q));return berths;
                }
                var shape=new SurfaceSite.Footprint(p,building.Kind,building.X,building.Y,building.Site);
                void Add(GlobeDirection edge,GlobeDirection outer)
                {
                    var dock=departing && resume.HasValue?resume.Value:PlanetGeography.SurfacePoint(p,edge);
                    var outside=PlanetGeography.SurfacePoint(p,outer);
                    if(CourierLegClear(p,map,dock,outside,building,null) && CourierLegClear(p,map,outside,outside,null,null))
                        berths.Add((dock,outside));
                }
                var grid=GeodesicGrid.ForPlacement(p);int field=grid.Nearest(shape.Normal);
                for(int side=0;side<grid.Degree(field);side++)
                {
                    var stop=shape.ClearEdge(SurfaceSite.EdgeBerth(grid,field,side,PlanetGrid.SurfaceRadius(p)));
                    Add(stop,stop);
                }
                // A construction crew can also work alongside an incomplete wall
                // where its neighbours already occupy the midpoint of a grid edge.
                if(work || !building.Built || building.Kind==BuildingKind.Wall || building.Kind==BuildingKind.Gate)
                    for(int side=1;side<=16;side++)Add(shape.ServiceSide(side,false),shape.ServiceSide(side,true));
                return berths;
            }
            var starts=Berths(source,sourceWork,true);var ends=Berths(target,targetWork,false);
            var choices=new List<(int a,int b,double estimate)>();
            for(int i=0;i<starts.Count;i++)for(int j=0;j<ends.Count;j++)
                choices.Add((i,j,CourierCourse.Distance(p,starts[i].outside,ends[j].outside)+
                    CourierCourse.Distance(p,starts[i].dock,starts[i].outside)+CourierCourse.Distance(p,ends[j].dock,ends[j].outside)));
            choices.Sort((a,b)=>a.estimate!=b.estimate?a.estimate.CompareTo(b.estimate):a.a!=b.a?a.a.CompareTo(b.a):a.b.CompareTo(b.b));
            CourierCourse best=null;double length=double.PositiveInfinity;
            foreach(var pair in choices)
            {
                if(pair.estimate>=length-.00001)break;
                var start=starts[pair.a];var end=ends[pair.b];
                var course=CourseBetweenBerths(p,map,corridor,start.dock,start.outside,end.outside,end.dock);
                if(course!=null && course.Length(p)<length){best=course;length=course.Length(p);}
            }
            if(reusable)map.Courses[key]=Copy(best);
            return best;
        }

        private static CourierCourse CourseBetweenBerths(PlanetState p,CargoRoutes map,List<GridCell> corridor,
            SimPoint start,SimPoint exit,SimPoint entrance,SimPoint finish)
        {
            bool Clear(SimPoint a,SimPoint b)=>CourierLegClear(p,map,a,b,null,null);
            var points=new List<SimPoint>{start};
            if(CourierCourse.Distance(p,start,exit)>.00001)points.Add(exit);
            if(!Clear(exit,entrance))
            {
                if(!Clear(exit,exit) || !Clear(entrance,entrance))return null;
                var nodes=new List<SimPoint>{exit,entrance};
                double corridorLength=0;
                for(int i=1;i<corridor.Count;i++)
                    corridorLength+=CourierCourse.Distance(p,HexGrid.ToWorld(corridor[i-1].X,corridor[i-1].Y),HexGrid.ToWorld(corridor[i].X,corridor[i].Y));
                double limit=Math.Max(corridorLength,CourierCourse.Distance(p,exit,entrance))+5;
                foreach(var gate in map.GateWaypoints)
                {
                    nodes.Add(gate);
                    limit=Math.Max(limit,CourierCourse.Distance(p,exit,gate)+CourierCourse.Distance(p,gate,entrance)+2);
                }
                foreach(var obstacle in map.Obstacles)
                {
                    var q=PlanetGeography.SurfacePoint(p,obstacle.shape.Normal);
                    if(CourierCourse.Distance(p,exit,q)+CourierCourse.Distance(p,q,entrance)>limit)continue;
                    for(int i=0;i<4;i++)nodes.Add(PlanetGeography.SurfacePoint(p,obstacle.shape.ClearanceCorner(i,.39)));
                }
                // The fallback terrain corridor provides bypasses for lakes, cliffs and gate openings.
                for(int i=1;i<corridor.Count-1;i++)nodes.Add(HexGrid.ToWorld(corridor[i].X,corridor[i].Y));
                int count=nodes.Count;
                var cost=new double[count];var prev=new int[count];var used=new bool[count];
                for(int i=1;i<count;i++)cost[i]=double.PositiveInfinity;
                while(true)
                {
                    int best=-1;double score=double.PositiveInfinity;
                    for(int i=0;i<count;i++)if(!used[i] && !double.IsInfinity(cost[i]))
                    {
                        double estimate=cost[i]+CourierCourse.Distance(p,nodes[i],entrance);
                        if(estimate<score){best=i;score=estimate;}
                    }
                    if(best<0)return null;
                    if(best==1)break;
                    used[best]=true;
                    for(int i=1;i<count;i++)
                    {
                        if(used[i])continue;
                        double candidate=cost[best]+CourierCourse.Distance(p,nodes[best],nodes[i]);
                        if(candidate+1e-8>=cost[i] || !Clear(nodes[best],nodes[i]))continue;
                        cost[i]=candidate;prev[i]=best;
                    }
                }
                var bypass=new List<SimPoint>();
                for(int i=prev[1];i!=0;i=prev[i])bypass.Add(nodes[i]);
                bypass.Reverse();points.AddRange(bypass);
            }
            points.Add(entrance);
            if(CourierCourse.Distance(p,entrance,finish)>.00001)points.Add(finish);
            // Round each bend inside its clearance allowance. All interpolated points
            // stay on the same local surface, including across a periodic map seam.
            var rounded=new List<SimPoint>{points[0]};
            for(int i=1;i<points.Count-1;i++)
            {
                var a=points[i-1];var b=points[i];var c=points[i+1];
                double l=CourierCourse.Distance(p,a,b),r=CourierCourse.Distance(p,b,c);
                double trim=Math.Min(.10,Math.Min(l,r)*.35);
                if(trim<=.00001)continue;
                var begin=new SurfaceLeg(p,b,a,true).Point(trim/l);var end=new SurfaceLeg(p,b,c,true).Point(trim/r);
                rounded.Add(begin);
                rounded.Add(PlanetGrid.SurfaceLerp(p,PlanetGrid.SurfaceLerp(p,begin,b,.5),PlanetGrid.SurfaceLerp(p,b,end,.5),.5));
                rounded.Add(end);
            }
            rounded.Add(finish);
            return new CourierCourse{Points=rounded.ToArray(),CheckedTopology=map.Topology,EdgeBerths=true};
        }
    }
}
