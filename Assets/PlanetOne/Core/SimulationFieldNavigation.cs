using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        private static bool FieldVehicle(UnitState unit)=>Definitions.Producer(unit.Kind)==BuildingKind.VehicleFactory;
        private static bool HasPlacedDefenses(PlanetState p)=>p.Buildings.Exists(b=>!b.Destroyed && b.Site!=null && !b.Site.AutomaticApproach &&
            (b.Kind==BuildingKind.Wall || b.Kind==BuildingKind.Gate));

        private bool VehicleLegClear(PlanetState p,CargoRoutes map,UnitState u,GlobeDirection a,GlobeDirection b)
        {
            return CourierLegClear(p,map,a,b,null,null,GroundUnitRadius(u.Kind),gate=>MayUseGroundGate(p,gate,u.OwnerId,u.Id),
                cell=>!LandingBlocksGround(p,cell.X,cell.Y) && (!Waterways.IsWater(p.Terrain[cell.Y*p.Width+cell.X]) ||
                    p.Buildings.Exists(building=>building.X==cell.X && building.Y==cell.Y && Waterways.OpenBridge(building))));
        }

        // Shared geodesic nodes and gate approaches. Only visited fields are materialized.
        // CargoTopology discards the network when terrain or fortifications change.
        private sealed class FieldNetwork
        {
            private readonly PlanetState planet;
            private readonly GeodesicGrid grid;
            private readonly Dictionary<int,CourseNode> nodes=new Dictionary<int,CourseNode>();
            internal readonly HashSet<(SimPoint start,int goal,double radius)> Sealed=new HashSet<(SimPoint,int,double)>();
            internal readonly Dictionary<int,List<int>> GateLinks=new Dictionary<int,List<int>>();
            internal readonly Dictionary<(int from,int to,double radius),bool> Clearance=new Dictionary<(int,int,double),bool>();
            internal FieldNetwork(PlanetState p,CargoRoutes map,GeodesicGrid grid)
            {
                planet=p;this.grid=grid;
                void Link(int from,int to)
                {
                    if(!GateLinks.TryGetValue(from,out var list))GateLinks[from]=list=new List<int>();
                    if(!list.Contains(to))list.Add(to);
                }
                void Join(int a,int b){Link(a,b);Link(b,a);}
                for(int i=0;i<map.GateWaypoints.Count;i++)
                {
                    int id=-2-i;var node=map.GateWaypoints[i];nodes.Add(id,node);
                    int field=grid.Nearest(node.Normal);Join(id,field);
                    for(int j=0;j<grid.Degree(field);j++)Join(id,grid.Neighbor(field,j));
                    if(i%3!=0)Join(id,id+1);
                }
            }
            internal CourseNode Node(int field)
            {
                if(!nodes.TryGetValue(field,out var n))
                {
                    n=new CourseNode(planet,PlanetGeography.SurfacePoint(planet,grid.Center(field)));
                    if(nodes.Count<32768)nodes.Add(field,n);
                }
                return n;
            }
        }

        // Interleave searches for the whole colony. A sealed enclosure and a group
        // order cannot force a complete flood fill in the input frame or one tick.
        private readonly Dictionary<int,Queue<FieldSearch>> fieldQueues=new Dictionary<int,Queue<FieldSearch>>();
        private readonly Dictionary<long,FieldSearch> fieldRequests=new Dictionary<long,FieldSearch>();
        private void AdvanceFieldSearches(PlanetState p)
        {
            if(!fieldQueues.TryGetValue(p.Id,out var queue) || queue.Count==0)return;
            var map=CargoTopology(p);
            for(int budget=0;budget<16 && queue.Count>0;budget++)
            {
                var job=queue.Dequeue();var u=job.Unit;
                if(!fieldRequests.TryGetValue(u.Id,out var active) || active!=job)continue;
                if(u.Destroyed || u.Layer!=TargetLayer.Ground || (u.Order!=UnitOrder.Move && u.Order!=UnitOrder.Retreat) || u.GroundField!=job.Goal ||
                    !p.Units.Contains(u) || job.Topology!=map.Topology ||
                    !(u.FieldCourse!=null && u.FieldCourse[0].Equals(job.Start) || job.Start.Equals(GroundUnitPosition(u))))
                {fieldRequests.Remove(u.Id);continue;}
                if(!job.Expand()){queue.Enqueue(job);continue;}
                fieldRequests.Remove(u.Id);
                if(job.Route!=null)
                {
                    if(u.FieldCourse!=null)job.Route.AddRange(u.FieldCourse);
                    u.FieldCourse=job.Route;
                }
                else
                {
                    if(job.OnlyStaticObstacles)
                    {
                        if(map.Fields.Sealed.Count>=1024)map.Fields.Sealed.Clear();
                        map.Fields.Sealed.Add((job.Start,job.Goal,GroundUnitRadius(u.Kind)));
                    }
                    else u.FieldRetryTick=State.Tick+40;
                    u.Status="Weg zum Zielfeld versperrt";
                }
            }
        }

        private void MoveThroughDefenses(PlanetState p,UnitState u)
        {
            u.Path.Clear();u.PathDistance=0;u.NextGroundField=null;
            var from=GroundUnitPosition(u);var map=CargoTopology(p);
            if(u.FieldCourse==null && State.Tick<u.FieldRetryTick)return;
            int destination=u.GroundField.Value;
            if(map.Fields!=null && map.Fields.Sealed.Contains((from,destination,GroundUnitRadius(u.Kind))))
            {u.Status="Weg zum Zielfeld versperrt";return;}
            var grid=GeodesicGrid.ForPlacement(p);
            var network=map.Fields??(map.Fields=new FieldNetwork(p,map,grid));
            var goal=network.Node(destination).Point;
            if(CourierCourse.Distance(p,from,goal)<.00001)
            {
                u.Order=UnitOrder.Hold;u.FieldCourse=null;u.FieldRetryTick=0;u.Status="Zielfeld erreicht";return;
            }
            bool pending=fieldRequests.TryGetValue(u.Id,out var existing) && existing.Goal==destination;
            // A saved partial course ends at the starting node of the remaining search.
            var searchStart=u.FieldCourse==null?from:u.FieldCourse[0];
            if(!pending && !searchStart.Equals(goal) && State.Tick>=u.FieldRetryTick &&
                !network.Sealed.Contains((searchStart,destination,GroundUnitRadius(u.Kind))))
            {
                var job=new FieldSearch(this,p,map,u,grid,network,searchStart);
                if(job.Direct())
                {
                    if(u.FieldCourse==null)u.FieldCourse=new List<SimPoint>();
                    u.FieldCourse.Insert(0,goal);
                }
                else
                {
                    if(u.FieldCourse==null && job.TryApproach())u.FieldCourse=new List<SimPoint>{job.Start};
                    if(!fieldQueues.TryGetValue(p.Id,out var queue))fieldQueues.Add(p.Id,queue=new Queue<FieldSearch>());
                    fieldRequests[u.Id]=job;queue.Enqueue(job);u.Status="Sucht Zufahrt zum Zielfeld";
                }
            }
            if(u.FieldCourse==null)return;
            var agent=UnitAgent(u);double budget=Definitions.GroundSpeed(u)*Definitions.TickSeconds;
            // Spend the remaining distance after short gate waypoints in the same tick.
            while(u.FieldCourse!=null && budget>1e-8)
            {
                int last=u.FieldCourse.Count-1;
                var leg=new SurfaceLeg(p,from,u.FieldCourse[last],true);
                var step=leg.Point(Math.Min(1,budget/Math.Max(1e-9,leg.Length)));
                agent.Position=from;
                if(!VehicleLegClear(p,map,u,CourierCourse.Normal(p,from),CourierCourse.Normal(p,step)))
                {fieldRequests.Remove(u.Id);u.FieldCourse=null;u.Status="Zufahrt hat sich geändert";return;}
                if(!GroundMoveFree(p,agent,step,out var blocker))
                {
                    fieldRequests.Remove(u.Id);u.FieldCourse=null;u.FieldRetryTick=State.Tick+3;u.Status="Wartet auf freie Durchfahrt";
                    if(blocker!=null && blocker.Unit?.Order!=UnitOrder.Hold)GroundWait(p,agent,blocker);
                    return;
                }
                RecordGroundMove(p,agent,step);SetGroundUnitPosition(u,step);from=step;
                if(leg.Length<=budget){u.FieldCourse.RemoveAt(last);if(last==0)u.FieldCourse=null;}
                budget-=leg.Length;u.Status="Unterwegs zum Zielfeld";
            }
        }

        // Search in both directions. The inside frontier of a closed wall runs out
        // of fields quickly, even when the outside terrain covers the whole planet.
        private sealed class FieldSearch
        {
            private sealed class Frontier
            {
                internal readonly SortedSet<(double estimate,int id)> Open=new SortedSet<(double,int)>();
                internal readonly Dictionary<int,int> Parent=new Dictionary<int,int>();
                internal readonly Dictionary<int,double> Cost=new Dictionary<int,double>();
                internal Frontier(int root){Open.Add((0,root));Parent.Add(root,root);Cost.Add(root,0);}
            }

            private const int Origin=-1;
            private readonly GameSimulation game;
            private readonly PlanetState planet;
            private readonly CargoRoutes map;
            private readonly GeodesicGrid grid;
            private readonly FieldNetwork network;
            private CourseNode origin;
            private readonly List<int> originLinks=new List<int>(7);
            private readonly double radius;
            private bool liveRestrictions;
            private readonly List<SimPoint> parked=new List<SimPoint>();
            private readonly Frontier forward,backward;
            private bool reverse;
            internal readonly int Goal;
            internal readonly UnitState Unit;
            internal SimPoint Start=>origin.Point;
            internal long Topology {get;}
            internal List<SimPoint> Route {get;private set;}

            internal bool OnlyStaticObstacles {get;private set;}=true;

            internal FieldSearch(GameSimulation game,PlanetState p,CargoRoutes map,UnitState u,GeodesicGrid grid,FieldNetwork network,SimPoint start)
            {
                this.game=game;planet=p;this.map=map;this.grid=grid;Unit=u;Goal=u.GroundField.Value;
                Topology=map.Topology;
                radius=GroundUnitRadius(u.Kind);
                this.network=network;
                SetStart(new CourseNode(p,start));
                forward=new Frontier(Origin);backward=new Frontier(Goal);
                foreach(var other in p.Units)
                    if(other!=u && !other.Destroyed && other.Layer==TargetLayer.Ground && other.Kind!=UnitKind.SurveyBoat &&
                        !FootSoldier(other) && other.Order==UnitOrder.Hold && (other.OwnerId==u.OwnerId || game.CanSeeEntity(p,u.OwnerId,other.Id)))
                        parked.Add(GroundUnitPosition(other));
            }
            private CourseNode Node(int field)=>field==Origin?origin:network.Node(field);

            private void SetStart(CourseNode start)
            {
                origin=start;
                originLinks.Clear();
                int field=grid.Nearest(start.Normal);originLinks.Add(field);
                for(int i=0;i<grid.Degree(field);i++)originLinks.Add(grid.Neighbor(field,i));
            }

            // Commit one traversable local leg. Both frontiers plan the continuation
            // from its endpoint, so movement never invalidates the search in progress.
            internal bool TryApproach()
            {
                bool entrance=false;
                for(int i=0;i<grid.Degree(Goal) && !entrance;i++)entrance=Clear(grid.Neighbor(Goal,i),Goal);
                if(!entrance && network.GateLinks.TryGetValue(Goal,out var gates))entrance=gates.Exists(n=>Clear(n,Goal));
                if(!entrance)return false;
                var goal=Node(Goal);
                double nearest=origin.Normal.SquaredDistance(goal.Normal);
                var towardGoal=new SurfaceLeg(planet,Start,goal.Point,true);
                if(!towardGoal.Ambiguous)
                {
                    for(double distance=Math.Min(3,towardGoal.Length*.5);distance>=.55;distance*=.5)
                    {
                        var point=towardGoal.Point(distance/towardGoal.Length);
                        if(game.VehicleLegClear(planet,map,Unit,origin.Normal,CourierCourse.Normal(planet,point)) &&
                            !parked.Exists(at=>EntersOccupiedField(planet,Start,point,at)))
                        {SetStart(new CourseNode(planet,point));return true;}
                    }
                }
                int best=Origin;
                foreach(int field in originLinks)
                {
                    var node=Node(field);
                    double distance=node.Normal.SquaredDistance(goal.Normal);
                    if(distance>=nearest || node.Normal.SquaredDistance(origin.Normal)<1e-14 || !Clear(Origin,field))continue;
                    best=field;nearest=distance;
                }
                if(best==Origin)return false;
                SetStart(Node(best));return true;
            }

            // Permissions and landing zones are live. Such searches bypass shared clearance.
            private void CheckRestrictions()
            {
                liveRestrictions=game.State.Ships.Exists(s=>!s.Destroyed && !s.Consumed && s.TargetPlanetId==planet.Id && s.TransportPhase!=TransportPhase.Space);
                if(!liveRestrictions)
                    foreach(var gate in map.Gates)
                        if(!game.MayUseGroundGate(planet,gate.building,Unit.OwnerId,Unit.Id)){liveRestrictions=true;break;}
            }
            private bool Clear(int a,int b)
            {
                var from=Node(a);var to=Node(b);
                var key=(a,b,radius);
                bool reusable=a!=Origin && b!=Origin && !liveRestrictions;
                if(!reusable || !network.Clearance.TryGetValue(key,out bool clear))
                {
                    clear=game.VehicleLegClear(planet,map,Unit,from.Normal,to.Normal);
                    if(reusable)
                    {
                        if(network.Clearance.Count>=32768)network.Clearance.Clear();
                        network.Clearance[key]=clear;
                    }
                }
                if(!clear)
                {
                    if(liveRestrictions)OnlyStaticObstacles=false;
                    return false;
                }
                foreach(var at in parked)
                    if(EntersOccupiedField(planet,from.Point,to.Point,at)){OnlyStaticObstacles=false;return false;}
                return true;
            }
            internal bool Direct(){CheckRestrictions();return Clear(Origin,Goal);}

            internal bool Expand()
            {
                CheckRestrictions();
                if(forward.Open.Count==0 || backward.Open.Count==0)return true;
                var here=reverse?backward:forward;var there=reverse?forward:backward;
                int end=reverse?Origin:Goal;
                var best=here.Open.Min;here.Open.Remove(best);int at=best.id;
                if(there.Parent.ContainsKey(at)){Finish(at);return true;}
                // Long sight tests across an entire planet are useful at departure.
                // During expansion, use a local shortcut near the other endpoint.
                if(Node(at).ArcTo(Node(end))*PlanetGrid.SurfaceRadius(planet)<=32 && Clear(at,end))
                {here.Parent[end]=at;Finish(end);return true;}
                void Visit(int id)
                {
                    double cost=here.Cost[at]+Node(at).ArcTo(Node(id));
                    bool seen=here.Cost.TryGetValue(id,out double old);
                    if((seen && old<=cost+1e-12) || !Clear(at,id))return;
                    double h=Node(id).ArcTo(Node(end));
                    if(seen)here.Open.Remove((old+h,id));
                    here.Cost[id]=cost;here.Parent[id]=at;here.Open.Add((cost+h,id));
                }
                if(at>=0)for(int i=0;i<grid.Degree(at);i++)Visit(grid.Neighbor(at,i));
                if(at==Origin)foreach(int n in originLinks)Visit(n);
                else
                {
                    if(originLinks.Contains(at))Visit(Origin);
                    if(network.GateLinks.TryGetValue(at,out var extra))foreach(int n in extra)Visit(n);
                }
                reverse=!reverse;return false;
            }
            private void Finish(int meet)
            {
                var path=new List<int>();int at=meet;
                while(at!=Origin){path.Add(at);at=forward.Parent[at];}
                path.Reverse();at=meet;
                while(at!=Goal){at=backward.Parent[at];path.Add(at);}
                // Remove unnecessary bends without cutting across posts, walls or parked vehicles.
                var points=new List<SimPoint>();at=Origin;
                for(int i=0;i<path.Count;)
                {
                    int next=i;
                    while(next+1<path.Count && Clear(at,path[next+1]))next++;
                    at=path[next];points.Add(Node(at).Point);i=next+1;
                }
                points.Reverse();Route=points;
            }
        }
    }
}
