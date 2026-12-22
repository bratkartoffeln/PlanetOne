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
        // Sample each turn in physical space. A rejected fillet shrinks to fit the
        // available swept-hull clearance (e.g. at gateposts and loading berths).
        internal static List<SimPoint> DrivingTurns(PlanetState p,List<SimPoint> route,Func<SimPoint,SimPoint,bool> clear)
        {
            for(int i=route.Count-2;i>0;i--)
                if(route[i].Equals(route[i+1]) || route[i].Equals(route[i-1]))route.RemoveAt(i);
            if(route.Count<3)return route;
            var result=new List<SimPoint>{route[0]};
            var samples=new SimPoint[7];
            for(int i=1;i<route.Count-1;i++)
            {
                var corner=route[i];var incoming=new SurfaceLeg(p,corner,route[i-1],true);
                var outgoing=new SurfaceLeg(p,corner,route[i+1],true);
                if(incoming.Length<.00001 || outgoing.Length<.00001)continue;
                double trim=Math.Min(.65,Math.Min(incoming.Length,outgoing.Length)*.42);
                bool rounded=false;
                for(int attempt=0;attempt<3 && trim>.015;attempt++,trim*=.5)
                {
                    var entry=incoming.Point(trim/incoming.Length);var exit=outgoing.Point(trim/outgoing.Length);
                    var a=Normal(p,entry);var b=Normal(p,corner);var c=Normal(p,exit);
                    // Preserve straight segments and an actual reversing point.
                    double span=a.SquaredDistance(c)/Math.Max(1e-14,a.SquaredDistance(b));
                    if(span>3.99 || span<.04)break;
                    samples[0]=entry;samples[6]=exit;
                    for(int j=1;j<6;j++)
                    {
                        double t=j/6.0,u=1-t;
                        var n=GeodesicGrid.Unit(u*u*a.X+2*t*u*b.X+t*t*c.X,u*u*a.Y+2*t*u*b.Y+t*t*c.Y,u*u*a.Z+2*t*u*b.Z+t*t*c.Z);
                        samples[j]=PlanetGeography.SurfacePoint(p,n);
                    }
                    rounded=true;
                    for(int j=1;j<samples.Length;j++)
                        if(!clear(samples[j-1],samples[j])){rounded=false;break;}
                    if(rounded){result.AddRange(samples);break;}
                }
                if(!rounded)result.Add(corner);
            }
            result.Add(route[route.Count-1]);
            return result;
        }
        internal CourierCourse Reversed()
        {
            var points=(SimPoint[])Points.Clone();
            Array.Reverse(points);
            return new CourierCourse{Points=points,CheckedTopology=CheckedTopology,EdgeBerths=EdgeBerths};
        }
        internal double VertexFraction(PlanetState p,int i){double length=Length(p);return cumulative[i]/Math.Max(1e-10,length);}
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
            return CourierLegClear(p,map,CourierCourse.Normal(p,from),CourierCourse.Normal(p,to),origin,destination);
        }

        private static bool CourierLegClear(PlanetState p,CargoRoutes map,GlobeDirection a,GlobeDirection b,
            BuildingState origin,BuildingState destination,double clearance=CourierHullRadius,Predicate<BuildingState> gateAccess=null,
            Predicate<GridCell> cellAccess=null,bool crushTrees=false)
        {
            foreach(var gate in map.Gates)
                if(!(gateAccess?.Invoke(gate.building)??(BuildingOwner(p,gate.building)==p.OwnerId)) && gate.shape.Blocks(a,b,clearance))return false;
            double angle=2*Math.Asin(Math.Min(1,Math.Sqrt(a.SquaredDistance(b))*.5));
            if(angle>Math.PI-.00001)return false;
            foreach(var obstacle in map.Obstacles)
                if(obstacle.building!=origin && obstacle.building!=destination &&
                    obstacle.shape.Blocks(a,b,clearance))return false;
            int samples=Math.Max(1,(int)Math.Ceiling(PlanetGrid.SurfaceRadius(p)*angle*6));
            var previous=SurfaceSite.Cell(p,a);
            var previousPoint=a;
            for(int i=1;i<=samples;i++)
            {
                var point=b;
                if(i<samples)
                {
                    double t=i/(double)samples,u=Math.Sin((1-t)*angle),v=Math.Sin(t*angle);
                    point=GeodesicGrid.Unit(a.X*u+b.X*v,a.Y*u+b.Y*v,a.Z*u+b.Z*v);
                }
                var cell=SurfaceSite.Cell(p,point);
                bool entered=previous.X!=cell.X || previous.Y!=cell.Y;
                if(!crushTrees && (!PlanetEnvironment.TreesClear(p,cell,previousPoint,point,clearance) ||
                    entered && !PlanetEnvironment.TreesClear(p,previous,previousPoint,point,clearance)))return false;
                previousPoint=point;
                if(i>1 && !entered)continue;
                int index=cell.Y*p.Width+cell.X;
                if(cellAccess!=null && !cellAccess(cell))return false;
                if(PlanetEnvironment.BlocksGround(p.Terrain[index]) && !(Waterways.IsWater(p.Terrain[index]) && map.Passage[index]!=0))return false;
                if(entered && (map.Passage[index]!=0 || map.Passage[previous.Y*p.Width+previous.X]!=0) &&
                    !GateEdgeOpen(p,previous,cell))return false;
                previous=cell;
            }
            return true;
        }

        private readonly struct CourseNode
        {
            public readonly SimPoint Point;
            public readonly GlobeDirection Normal;
            public readonly int Index;
            public CourseNode(PlanetState p,SimPoint point,int index=-1)
            {Point=point;Normal=CourierCourse.Normal(p,point);Index=index;}

            public double ArcTo(CourseNode other) =>
                2*Math.Asin(Math.Min(1,Math.Sqrt(Normal.SquaredDistance(other.Normal))*.5));
        }

        private readonly struct CourseBerth
        {
            public readonly SimPoint Dock;
            public readonly CourseNode Outside;
            public readonly double Approach;
            public CourseBerth(PlanetState p,SimPoint dock,CourseNode outside)
            {Dock=dock;Outside=outside;Approach=CourierCourse.Distance(p,dock,outside.Point);}
        }

        // Only permanent waypoints have an index. Hover positions and live vehicle
        // positions never accumulate in the inter-waypoint visibility cache.
        private static bool Visible(PlanetState p,CargoRoutes map,CourseNode a,CourseNode b)
        {
            if(a.Index<0 || b.Index<0)return CourierLegClear(p,map,a.Normal,b.Normal,null,null);
            var pair=(Math.Min(a.Index,b.Index),Math.Max(a.Index,b.Index));
            if(!map.Visibility.TryGetValue(pair,out bool clear))
                map.Visibility[pair]=clear=CourierLegClear(p,map,a.Normal,b.Normal,null,null);
            return clear;
        }

        private static List<CourseNode> CourseWaypoints(PlanetState p,CargoRoutes map)
        {
            if(map.Waypoints!=null)return map.Waypoints;
            var nodes=new List<CourseNode>();
            void Add(SimPoint q)
            {
                var node=new CourseNode(p,q,map.NextNode++);
                if(CourierLegClear(p,map,node.Normal,node.Normal,null,null))nodes.Add(node);
            }
            nodes.AddRange(map.GateWaypoints);
            foreach(var obstacle in map.Obstacles)
                for(int i=0;i<4;i++)Add(PlanetGeography.SurfacePoint(p,obstacle.shape.ClearanceCorner(i,.39)));
            return map.Waypoints=nodes;
        }

        // Open sites permit direct great-circle segments. Obstructed segments use actual
        // hull corners and traversable terrain waypoints as a visibility graph.
        private static CourierCourse PlanCourierCourse(PlanetState p,List<GridCell> corridor,BuildingState source,
            BuildingState target,bool sourceWork,bool targetWork,SimPoint? resume=null,bool reachabilityOnly=false,List<GroundAgent> traffic=null)
        {
            if(target==null || corridor.Count<2)return null;
            var map=CargoTopology(p);
            bool reusable=!resume.HasValue && source?.Id>0 && target.Id>0;
            long pathHash=17;
            if(reusable)unchecked{foreach(var cell in corridor)pathHash=pathHash*31+cell.Y*p.Width+cell.X;}
            var key=(source?.Id??0,target.Id,sourceWork,targetWork,pathHash);
            CourierCourse Copy(CourierCourse c)=>c==null?null:new CourierCourse{Points=c.Points,EdgeBerths=c.EdgeBerths,CheckedTopology=map.Topology};
            if(reusable && map.Courses.TryGetValue(key,out var stored))return Copy(stored);
            List<CourseBerth> Berths(BuildingState building,bool work,bool departing)
            {
                bool fixedBerth=building?.Id>0 && !(departing && resume.HasValue);
                if(fixedBerth && map.Berths.TryGetValue((building.Id,work),out var saved))return saved;
                var berths=new List<CourseBerth>();
                if(building==null)
                {
                    var q=resume??HexGrid.ToWorld(corridor[0].X,corridor[0].Y);
                    berths.Add(new CourseBerth(p,q,new CourseNode(p,q)));return berths;
                }
                var shape=new SurfaceSite.Footprint(p,building.Kind,building.X,building.Y,building.Site);
                void Add(GlobeDirection edge,GlobeDirection outer)
                {
                    var dock=departing && resume.HasValue?resume.Value:PlanetGeography.SurfacePoint(p,edge);
                    var outside=PlanetGeography.SurfacePoint(p,outer);
                    if((dock.X==outside.X && dock.Y==outside.Y || CourierLegClear(p,map,dock,outside,building,null)) &&
                        CourierLegClear(p,map,outside,outside,null,null))
                        berths.Add(new CourseBerth(p,dock,new CourseNode(p,outside,fixedBerth?map.NextNode++:-1)));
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
                if(fixedBerth)map.Berths[(building.Id,work)]=berths;
                return berths;
            }
            var starts=Berths(source,sourceWork,true);var ends=Berths(target,targetWork,false);
            var best=FindBerthCourse(p,map,corridor,starts,ends,reachabilityOnly?source?.Id??0:0,traffic);
            if(reusable && !reachabilityOnly)map.Courses[key]=Copy(best);
            return best;
        }

        // One A* search connects all legal departure and arrival berths via the
        // same gate portals and hull corners. Dock approach distances count too.
        private static CourierCourse FindBerthCourse(PlanetState p,CargoRoutes map,List<GridCell> corridor,
            List<CourseBerth> starts,List<CourseBerth> ends,long accessSource,List<GroundAgent> traffic)
        {
            if(starts.Count==0 || ends.Count==0)return null;
            var nodes=new List<CourseNode>();
            foreach(var start in starts)nodes.Add(start.Outside);
            foreach(var end in ends)nodes.Add(end.Outside);
            int endOffset=starts.Count,transitOffset=nodes.Count;
            double radius=PlanetGrid.SurfaceRadius(p);
            int first=0,last=0;
            double lower=double.PositiveInfinity;
            for(int a=0;a<starts.Count;a++)for(int b=0;b<ends.Count;b++)
            {
                double d=starts[a].Approach+radius*nodes[a].ArcTo(nodes[endOffset+b])+ends[b].Approach;
                if(d<lower){first=a;last=b;lower=d;}
            }
            bool Open(CourseNode a,CourseNode b)
            {
                if(!Visible(p,map,a,b))return false;
                if(traffic!=null)
                    foreach(var agent in traffic)
                    {
                        if(agent.Unit!=null && EntersOccupiedField(p,a.Point,b.Point,agent.Position))return false;
                        double limit=CourierHullRadius+agent.Radius-GroundTrafficTolerance;
                        double gap=PhysicalSweepGap(p,a.Point,b.Point,agent.Position,agent.Position);
                        if(gap>=limit)continue;
                        // Two vehicles can inherit overlapping berths from an older
                        // route. The first segment may only gain separation.
                        double initial=CourierCourse.Distance(p,a.Point,agent.Position);
                        double final=CourierCourse.Distance(p,b.Point,agent.Position);
                        if(initial<limit && final>initial+GroundTrafficTolerance && gap+.001>=initial)continue;
                        return false;
                    }
                return true;
            }
            bool direct=Open(nodes[first],nodes[endOffset+last]);
            // Nearby buildings often share the approach through the same gate.
            // Reuse a proven prefix and validate the final leg to the new site.
            if(!direct && accessSource>0 && map.Approaches.TryGetValue(accessSource,out var approach))
                for(int i=approach.via.Count-1;i>=0;i--)
                {
                    int end=ends.FindIndex(e=>Visible(p,map,approach.via[i],e.Outside));
                    if(end<0)continue;
                    var prefix=new List<SimPoint>(i+1);
                    for(int j=0;j<=i;j++)prefix.Add(approach.via[j].Point);
                    return FinishCourse(p,map,approach.start,ends[end],prefix);
                }
            if(!direct && accessSource>0)
                for(int a=0;a<starts.Count && !direct;a++)
                    for(int b=0;b<ends.Count;b++)
                        if(Visible(p,map,nodes[a],nodes[endOffset+b]))
                        {first=a;last=b;direct=true;break;}
            var points=new List<SimPoint>();
            if(!direct)
            {
                var from=nodes[first];var to=nodes[endOffset+last];
                double corridorLength=0,slack=0;
                for(int i=1;i<corridor.Count;i++)
                    corridorLength+=CourierCourse.Distance(p,HexGrid.ToWorld(corridor[i-1].X,corridor[i-1].Y),HexGrid.ToWorld(corridor[i].X,corridor[i].Y));
                foreach(var start in starts)slack=Math.Max(slack,radius*from.ArcTo(start.Outside));
                double tail=0;
                foreach(var end in ends)tail=Math.Max(tail,radius*to.ArcTo(end.Outside));
                double limit=Math.Max(corridorLength,lower)+5;
                foreach(var gate in map.GateWaypoints)
                    limit=Math.Max(limit,radius*(from.ArcTo(gate)+to.ArcTo(gate))+2);
                limit=(limit+2*(slack+tail))/radius;
                foreach(var node in CourseWaypoints(p,map))
                    if(from.ArcTo(node)+to.ArcTo(node)<=limit)nodes.Add(node);
                for(int i=1;i<corridor.Count-1;i++)
                    nodes.Add(new CourseNode(p,HexGrid.ToWorld(corridor[i].X,corridor[i].Y)));
                if(traffic!=null)
                {
                    var grid=GeodesicGrid.ForPlacement(p);var fields=new HashSet<int>();
                    foreach(var agent in traffic)
                    {
                        int field=grid.Nearest(CourierCourse.Normal(p,agent.Position));
                        for(int j=0;j<grid.Degree(field);j++)
                        {
                            int side=grid.Neighbor(field,j);
                            if(fields.Add(side))nodes.Add(new CourseNode(p,PlanetGeography.SurfacePoint(p,grid.Center(side))));
                        }
                    }
                }

                if(accessSource>0)
                    return ReachableBerth(p,map,nodes,starts,ends,to,accessSource);

                var cost=new double[nodes.Count];var parent=new int[nodes.Count];var heuristic=new double[nodes.Count];
                var pending=new SortedSet<(double estimate,int index)>();
                for(int i=0;i<nodes.Count;i++)
                {
                    cost[i]=double.PositiveInfinity;
                    if(i>=endOffset && i<transitOffset){heuristic[i]=ends[i-endOffset].Approach;continue;}
                    double h=double.PositiveInfinity;
                    for(int j=0;j<ends.Count;j++)
                        h=Math.Min(h,radius*nodes[i].ArcTo(nodes[endOffset+j])+ends[j].Approach);
                    heuristic[i]=h;
                    if(i<endOffset){cost[i]=starts[i].Approach;pending.Add((cost[i]+h,i));}
                }
                while(true)
                {
                    if(pending.Count==0)return null;
                    var head=pending.Min;pending.Remove(head);
                    int at=head.index;
                    if(at>=endOffset && at<transitOffset)
                    {
                        last=at-endOffset;
                        for(at=parent[at];at>=transitOffset;at=parent[at])points.Add(nodes[at].Point);
                        first=at;points.Reverse();break;
                    }
                    for(int i=endOffset;i<nodes.Count;i++)
                    {
                        if(i==at)continue;
                        double candidate=cost[at]+radius*nodes[at].ArcTo(nodes[i]);
                        if(candidate+1e-8>=cost[i] || !Open(nodes[at],nodes[i]))continue;
                        if(!double.IsPositiveInfinity(cost[i]))pending.Remove((cost[i]+heuristic[i],i));
                        parent[i]=at;cost[i]=candidate;pending.Add((candidate+heuristic[i],i));
                    }
                }
            }
            return FinishCourse(p,map,starts[first],ends[last],points);
        }

        // A reachability query only needs one path. Explore one visible neighbour at a
        // time, with gate portals first; exhaust every reachable waypoint before rejecting.
        private static CourierCourse ReachableBerth(PlanetState p,CargoRoutes map,List<CourseNode> nodes,
            List<CourseBerth> starts,List<CourseBerth> ends,CourseNode target,long source)
        {
            int endOffset=starts.Count,transitOffset=endOffset+ends.Count;
            var order=new List<int>();
            for(int i=endOffset;i<nodes.Count;i++)order.Add(i);
            int Priority(int i)=>i<transitOffset?0:map.GateWaypoints.Exists(g=>g.Index==nodes[i].Index)?1:2;
            var priorities=new int[nodes.Count];var distances=new double[nodes.Count];
            foreach(int i in order){priorities[i]=Priority(i);distances[i]=nodes[i].Normal.SquaredDistance(target.Normal);}
            order.Sort((a,b)=>priorities[a]!=priorities[b]?priorities[a].CompareTo(priorities[b]):
                distances[a]!=distances[b]?distances[a].CompareTo(distances[b]):a.CompareTo(b));
            var parent=new int[nodes.Count];var visited=new bool[nodes.Count];var next=new int[nodes.Count];
            for(int start=0;start<endOffset;start++)
            {
                int at=start;parent[at]=-1;
                while(at>=0)
                {
                    if(next[at]==order.Count){at=parent[at];continue;}
                    int candidate=order[next[at]++];
                    if(visited[candidate] || !Visible(p,map,nodes[at],nodes[candidate]))continue;
                    if(candidate<transitOffset)
                    {
                        var via=new List<CourseNode>();
                        for(int i=at;i>=transitOffset;i=parent[i])via.Add(nodes[i]);
                        via.Reverse();
                        var bends=via.ConvertAll(n=>n.Point);
                        via.Add(nodes[candidate]);map.Approaches[source]=(starts[start],via);
                        return FinishCourse(p,map,starts[start],ends[candidate-endOffset],bends);
                    }
                    visited[candidate]=true;parent[candidate]=at;at=candidate;
                }
            }
            return null;
        }

        private static CourierCourse FinishCourse(PlanetState p,CargoRoutes map,CourseBerth startBerth,CourseBerth endBerth,List<SimPoint> points)
        {
            points.Insert(0,startBerth.Dock);
            if(startBerth.Approach>.00001)points.Insert(1,startBerth.Outside.Point);
            points.Add(endBerth.Outside.Point);
            var finish=endBerth.Dock;
            if(endBerth.Approach>.00001)points.Add(finish);
            // Round each bend inside its clearance allowance. All interpolated points
            // stay on the same local surface, including across a periodic map seam.
            var rounded=CourierCourse.DrivingTurns(p,points,(a,b)=>CourierLegClear(p,map,a,b,null,null));
            return new CourierCourse{Points=rounded.ToArray(),CheckedTopology=map.Topology,EdgeBerths=true};
        }
    }
}
