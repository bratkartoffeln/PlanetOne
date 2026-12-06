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
                    !p.Units.Contains(u) || job.Topology!=map.Topology || !job.Start.Equals(GroundUnitPosition(u)))
                {fieldRequests.Remove(u.Id);continue;}
                if(!job.Expand()){queue.Enqueue(job);continue;}
                fieldRequests.Remove(u.Id);u.FieldCourse=job.Route;
                if(job.Route==null){u.FieldRetryTick=State.Tick+40;u.Status="Weg zum Zielfeld versperrt";}
            }
        }

        private void MoveThroughDefenses(PlanetState p,UnitState u)
        {
            u.Path.Clear();u.PathDistance=0;u.NextGroundField=null;
            var from=GroundUnitPosition(u);var map=CargoTopology(p);
            var grid=GeodesicGrid.ForPlacement(p);
            var goal=PlanetGeography.SurfacePoint(p,grid.Center(u.GroundField.Value));
            if(CourierCourse.Distance(p,from,goal)<.00001)
            {
                u.Order=UnitOrder.Hold;u.FieldCourse=null;u.FieldRetryTick=0;u.Status="Zielfeld erreicht";return;
            }
            if(State.Tick<u.FieldRetryTick)return;
            if(u.FieldCourse==null)
            {
                if(fieldRequests.TryGetValue(u.Id,out var existing) && existing.Goal==u.GroundField)return;
                var job=new FieldSearch(this,p,map,u,grid);
                if(job.Direct())u.FieldCourse=new List<SimPoint>{goal};
                else
                {
                    if(!fieldQueues.TryGetValue(p.Id,out var queue))fieldQueues.Add(p.Id,queue=new Queue<FieldSearch>());
                    fieldRequests[u.Id]=job;queue.Enqueue(job);u.Status="Sucht Zufahrt zum Zielfeld";return;
                }
            }
            var agent=UnitAgent(u);double budget=Definitions.GroundSpeed(u)*Definitions.TickSeconds;
            // Spend the remaining distance after short gate waypoints in the same tick.
            while(u.FieldCourse!=null && budget>1e-8)
            {
                int last=u.FieldCourse.Count-1;
                var leg=new SurfaceLeg(p,from,u.FieldCourse[last],true);
                var step=leg.Point(Math.Min(1,budget/Math.Max(1e-9,leg.Length)));
                agent.Position=from;
                if(!VehicleLegClear(p,map,u,CourierCourse.Normal(p,from),CourierCourse.Normal(p,step)))
                {u.FieldCourse=null;u.Status="Zufahrt hat sich geändert";return;}
                if(!GroundMoveFree(p,agent,step,out var blocker))
                {
                    u.FieldCourse=null;u.FieldRetryTick=State.Tick+3;u.Status="Wartet auf freie Durchfahrt";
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
            private readonly Dictionary<int,CourseNode> nodes=new Dictionary<int,CourseNode>();
            private readonly Dictionary<int,List<int>> links=new Dictionary<int,List<int>>();
            private readonly List<SimPoint> parked=new List<SimPoint>();
            private readonly Frontier forward,backward;
            private bool reverse;
            internal readonly int Goal;
            internal readonly UnitState Unit;
            internal readonly SimPoint Start;
            internal long Topology {get;}
            internal List<SimPoint> Route {get;private set;}

            internal FieldSearch(GameSimulation game,PlanetState p,CargoRoutes map,UnitState u,GeodesicGrid grid)
            {
                this.game=game;planet=p;this.map=map;this.grid=grid;Unit=u;Goal=u.GroundField.Value;
                Topology=map.Topology;Start=GroundUnitPosition(u);nodes.Add(Origin,new CourseNode(p,Start));
                forward=new Frontier(Origin);backward=new Frontier(Goal);
                foreach(var other in p.Units)
                    if(other!=u && !other.Destroyed && other.Layer==TargetLayer.Ground && other.Kind!=UnitKind.SurveyBoat &&
                        !FootSoldier(other) && other.Order==UnitOrder.Hold && (other.OwnerId==u.OwnerId || game.CanSeeEntity(p,u.OwnerId,other.Id)))
                        parked.Add(GroundUnitPosition(other));
                void Link(int a,int b)
                {
                    if(!links.TryGetValue(a,out var list))links[a]=list=new List<int>();
                    if(!list.Contains(b))list.Add(b);
                }
                void Join(int a,int b){Link(a,b);Link(b,a);}
                void JoinFields(int id)
                {
                    int field=grid.Nearest(Node(id).Normal);Join(id,field);
                    for(int i=0;i<grid.Degree(field);i++)Join(id,grid.Neighbor(field,i));
                }
                JoinFields(Origin);
                for(int i=0;i<map.GateWaypoints.Count;i++)
                {
                    int id=-2-i;nodes.Add(id,map.GateWaypoints[i]);JoinFields(id);
                    if(i%3!=0)Join(id,id+1);
                }
            }
            private CourseNode Node(int field)
            {
                if(!nodes.TryGetValue(field,out var n))
                    nodes.Add(field,n=new CourseNode(planet,PlanetGeography.SurfacePoint(planet,grid.Center(field))));
                return n;
            }
            private bool Clear(int a,int b)
            {
                var from=Node(a);var to=Node(b);
                if(!game.VehicleLegClear(planet,map,Unit,from.Normal,to.Normal))return false;
                foreach(var at in parked)
                    if(EntersOccupiedField(planet,from.Point,to.Point,at))return false;
                return true;
            }
            internal bool Direct()=>Clear(Origin,Goal);

            internal bool Expand()
            {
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
                if(links.TryGetValue(at,out var extra))foreach(int n in extra)Visit(n);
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
