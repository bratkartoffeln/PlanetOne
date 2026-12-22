using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        private static bool FieldVehicle(UnitState unit)=>Definitions.Producer(unit.Kind)==BuildingKind.VehicleFactory;
        private static bool LandFieldUnit(UnitState unit)=>FieldVehicle(unit) || FootSoldier(unit);
        private static bool HasPlacedDefenses(PlanetState p)=>p.Buildings.Exists(b=>!b.Destroyed && b.Site!=null && !b.Site.AutomaticApproach &&
            (b.Kind==BuildingKind.Wall || b.Kind==BuildingKind.Gate));

        private bool VehicleLegClear(PlanetState p,CargoRoutes map,UnitState u,GlobeDirection a,GlobeDirection b)
        {
            return CourierLegClear(p,map,a,b,null,null,GroundUnitRadius(u.Kind),gate=>MayUseGroundGate(p,gate,u.OwnerId,u.Id),
                cell=>!LandingBlocksGround(p,cell.X,cell.Y) && (!Waterways.IsWater(p.Terrain[cell.Y*p.Width+cell.X]) ||
                    p.Buildings.Exists(building=>building.X==cell.X && building.Y==cell.Y && Waterways.OpenBridge(building))),GroundScenery.CanCrushTrees(u.Kind));
        }

        // Shared geodesic nodes and gate approaches. Only visited fields are materialized.
        // CargoTopology discards the network when terrain or fortifications change.
        private sealed class FieldNetwork
        {
            private readonly PlanetState planet;
            private readonly GeodesicGrid grid;
            private readonly Dictionary<int,CourseNode> nodes=new Dictionary<int,CourseNode>();
            internal readonly HashSet<(SimPoint start,int goal,int slot,double radius,bool crush)> Sealed=new HashSet<(SimPoint,int,int,double,bool)>();
            internal readonly Dictionary<int,List<int>> GateLinks=new Dictionary<int,List<int>>();
            internal readonly Dictionary<(int from,int to,double radius,bool crush),bool> Clearance=new Dictionary<(int,int,double,bool),bool>();
            internal void InvalidateWoodland()
            {
                Sealed.RemoveWhere(key=>!key.crush);
                var stale=new List<(int from,int to,double radius,bool crush)>();
                foreach(var key in Clearance.Keys)if(!key.crush)stale.Add(key);
                foreach(var key in stale)Clearance.Remove(key);
            }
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
            // Six optional visibility nodes skirt the bounding rectangle of this
            // connected fortification in the gate's tangent plane. The rectangle
            // only supplies candidates; each connection must pass the real hull test.
            private Dictionary<int,GlobeDirection> defenses;
            private readonly Dictionary<int,List<int>> skirts=new Dictionary<int,List<int>>();
            internal List<int> GateSkirt(int center)
            {
                if(skirts.TryGetValue(center,out var ring))return ring;
                skirts[center]=ring=new List<int>(6);
                if(defenses==null)
                {
                    defenses=new Dictionary<int,GlobeDirection>();
                    foreach(var b in planet.Buildings)
                    {
                        if(b.Destroyed || b.Kind!=BuildingKind.Wall && b.Kind!=BuildingKind.Gate && !Definitions.IsTower(b.Kind))continue;
                        var n=CourierCourse.Normal(planet,SurfaceSite.Position(b.X,b.Y,b.Site));
                        defenses[grid.Nearest(n)]=n;
                    }
                }
                var normal=Node(center).Normal;var end=Node(center-1).Normal;
                double dot=GeodesicGrid.Dot(normal,end);
                var along=GeodesicGrid.Unit(end.X-dot*normal.X,end.Y-dot*normal.Y,end.Z-dot*normal.Z);
                var across=new GlobeDirection(normal.Y*along.Z-normal.Z*along.Y,normal.Z*along.X-normal.X*along.Z,normal.X*along.Y-normal.Y*along.X);
                double radius=PlanetGrid.SurfaceRadius(planet),x0=0,x1=0,y0=0,y1=0;
                int root=grid.Nearest(normal);
                var cells=new List<int>{root};var seen=new HashSet<int>{root};
                for(int i=0;i<cells.Count;i++)
                {
                    int field=cells[i];
                    if(!defenses.TryGetValue(field,out var n))continue;
                    double projection=GeodesicGrid.Dot(n,normal);
                    if(projection<.98 || cells.Count>256)return ring;
                    double x=GeodesicGrid.Dot(n,across)*radius/projection,y=GeodesicGrid.Dot(n,along)*radius/projection;
                    x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);
                    for(int j=0;j<grid.Degree(field);j++)
                    {
                        int next=grid.Neighbor(field,j);
                        if(defenses.ContainsKey(next) && seen.Add(next))cells.Add(next);
                    }
                }
                const double margin=1.1;
                x0-=margin;x1+=margin;y0-=margin;y1+=margin;
                void Add(double x,double y)
                {
                    var n=GeodesicGrid.Unit(normal.X*radius+across.X*x+along.X*y,normal.Y*radius+across.Y*x+along.Y*y,normal.Z*radius+across.Z*x+along.Z*y);
                    int id=int.MinValue+6*(skirts.Count-1)+ring.Count;
                    nodes.Add(id,new CourseNode(planet,PlanetGeography.SurfacePoint(planet,n)));ring.Add(id);
                }
                Add(x0,y0);Add(0,y0);Add(x1,y0);Add(x1,y1);Add(0,y1);Add(x0,y1);
                return ring;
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
            int budgetLimit=queue.Peek().LongHaul?48:16;
            for(int budget=0;budget<budgetLimit && queue.Count>0;budget++)
            {
                var job=queue.Dequeue();var u=job.Unit;
                if(!fieldRequests.TryGetValue(u.Id,out var active) || active!=job)continue;
                if(u.Destroyed || u.Layer!=TargetLayer.Ground || u.Order==UnitOrder.Hold || u.GroundField!=job.Goal ||
                    !p.Units.Contains(u) || job.Topology!=map.VehicleTopology(u) || !job.Start.Equals(GroundUnitPosition(u)))
                {fieldRequests.Remove(u.Id);continue;}
                if(!job.Expand()){queue.Enqueue(job);continue;}
                fieldRequests.Remove(u.Id);
                if(job.Route!=null)
                {
                    u.FieldCourse=job.DrivingRoute();
                    u.FieldCourseTopology=map.VehicleTopology(u);
                    RememberGroupFieldCourse(u,map);
                }
                else
                {
                    if(job.OnlyStaticObstacles)
                    {
                        if(map.Fields.Sealed.Count>=1024)map.Fields.Sealed.Clear();
                        map.Fields.Sealed.Add((job.Start,job.Goal,u.InfantrySlot,GroundUnitRadius(u.Kind),GroundScenery.CanCrushTrees(u.Kind)));
                    }
                    else if(job.SawParkedAlly && !job.AllowYield)
                    {
                        var grid=GeodesicGrid.ForPlacement(p);
                        var retry=new FieldSearch(this,p,map,u,grid,map.Fields,job.Start,true);
                        if(retry.TryCorridor()){u.FieldCourse=retry.DrivingRoute();u.FieldCourseTopology=map.VehicleTopology(u);}
                        else {fieldRequests[u.Id]=retry;queue.Enqueue(retry);}
                        continue;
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
            if(map.Fields!=null && map.Fields.Sealed.Contains((from,destination,u.InfantrySlot,GroundUnitRadius(u.Kind),GroundScenery.CanCrushTrees(u.Kind))))
            {u.Status="Weg zum Zielfeld versperrt";return;}
            var grid=GeodesicGrid.ForPlacement(p);
            var network=map.Fields??(map.Fields=new FieldNetwork(p,map,grid));
            var goal=PlanetGeography.SurfacePoint(p,FieldStand(p,grid,destination,u.InfantrySlot));
            if(CourierCourse.Distance(p,from,goal)<.00001)
            {
                u.Order=UnitOrder.Hold;u.FieldCourse=null;u.FieldRetryTick=0;u.Status="Zielfeld erreicht";return;
            }
            // A route from an older save may contain only an exploratory prefix.
            // Start from the actual position whenever its topology is unknown or stale.
            if(u.FieldCourse!=null && u.FieldCourseTopology!=map.VehicleTopology(u))u.FieldCourse=null;
            bool congested=u.Traffic!=null && u.Traffic.WaitTicks>=8;
            if(u.FieldCourse==null && (congested || !TryGroupFieldCourse(p,map,u,network,from)))
            {
                if(fieldRequests.TryGetValue(u.Id,out var pending) && pending.Goal==destination)return;
                var job=new FieldSearch(this,p,map,u,grid,network,from);
                if(job.TryCorridor())
                {
                    u.FieldCourse=job.DrivingRoute();u.FieldCourseTopology=map.VehicleTopology(u);
                    RememberGroupFieldCourse(u,map);
                }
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
                {fieldRequests.Remove(u.Id);u.FieldCourse=null;u.Status="Zufahrt hat sich geändert";return;}
                if(!GroundMoveFree(p,agent,step,out var blocker))
                {
                    fieldRequests.Remove(u.Id);u.FieldCourse=null;u.FieldRetryTick=State.Tick+3;u.Status="Wartet auf freie Durchfahrt";
                    if(FootSoldier(u) && FootSoldier(blocker?.Unit) && blocker.Owner==u.OwnerId &&
                        (blocker.Unit.Order==UnitOrder.Move || blocker.Unit.InfantrySlot!=0))
                    {
                        if(agent.Traffic==null)agent.Traffic=new GroundTrafficState();
                        agent.Traffic.WaitTicks=Math.Min(100,agent.Traffic.WaitTicks+1);
                        if(agent.Traffic.WaitTicks>=12 && blocker.Unit.Order==UnitOrder.Move)GroundWait(p,agent,blocker);
                    }
                    else if(blocker!=null)GroundWait(p,agent,blocker);
                    return;
                }
                if(!VehicleFacing(p,u,from,step))return;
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
            private readonly CourseNode origin;
            private readonly CourseNode destination;
            private readonly List<int> originLinks=new List<int>(7);
            private readonly double radius;
            private bool liveRestrictions;
            private readonly List<(SimPoint position,bool friendly)> parked=new List<(SimPoint,bool)>();
            private readonly List<GroundAgent> traffic=new List<GroundAgent>();
            private readonly Frontier forward,backward;
            private bool reverse;
            private int expansions;
            internal readonly bool LongHaul;
            internal readonly int Goal;
            internal readonly UnitState Unit;
            internal SimPoint Start=>origin.Point;
            internal long Topology {get;}
            internal List<SimPoint> Route {get;private set;}

            internal List<SimPoint> DrivingRoute()
            {
                if(Route.Count<2)return Route;
                var points=new List<SimPoint>(Route);points.Add(Start);points.Reverse();
                bool ClearTurn(SimPoint a,SimPoint b)
                {
                    if(!game.VehicleLegClear(planet,map,Unit,CourierCourse.Normal(planet,a),CourierCourse.Normal(planet,b)))return false;
                    foreach(var other in parked)if(EntersOccupiedField(planet,a,b,other.position))return false;
                    foreach(var agent in traffic)
                        if(PhysicalSweepGap(planet,a,b,agent.Position,agent.Position)<radius+agent.Radius-GroundTrafficTolerance)return false;
                    return true;
                }
                var rounded=CourierCourse.DrivingTurns(planet,points,ClearTurn);
                rounded.RemoveAt(0);rounded.Reverse();return rounded;
            }
            internal bool OnlyStaticObstacles {get;private set;}=true;
            internal bool AllowYield {get;}
            internal bool SawParkedAlly {get;private set;}

            internal FieldSearch(GameSimulation game,PlanetState p,CargoRoutes map,UnitState u,GeodesicGrid grid,FieldNetwork network,SimPoint start,bool allowYield=false)
            {
                AllowYield=allowYield;
                this.game=game;planet=p;this.map=map;this.grid=grid;Unit=u;Goal=u.GroundField.Value;
                Topology=map.VehicleTopology(u);
                radius=GroundUnitRadius(u.Kind);
                this.network=network;
                origin=new CourseNode(p,start);
                destination=new CourseNode(p,PlanetGeography.SurfacePoint(p,FieldStand(p,grid,Goal,u.InfantrySlot)));
                LongHaul=origin.ArcTo(Node(Goal))*PlanetGrid.SurfaceRadius(p)>32;
                int field=grid.Nearest(origin.Normal);originLinks.Add(field);
                for(int i=0;i<grid.Degree(field);i++)originLinks.Add(grid.Neighbor(field,i));
                forward=new Frontier(Origin);backward=new Frontier(Goal);
                foreach(var other in p.Units)
                    if(other!=u && !other.Destroyed && other.Layer==TargetLayer.Ground && other.Kind!=UnitKind.SurveyBoat &&
                        !FootSoldier(other) && other.Order==UnitOrder.Hold && (other.OwnerId==u.OwnerId || game.CanSeeEntity(p,u.OwnerId,other.Id)))
                    {
                        bool friendly=other.OwnerId==u.OwnerId;
                        if(allowYield && friendly)continue;
                        parked.Add((GroundUnitPosition(other),friendly));
                    }
                if(FootSoldier(u) || u.Traffic!=null && u.Traffic.WaitTicks>=8)
                    foreach(var agent in game.GroundAgents(p))
                    {
                        if(agent.Unit==u || agent.Afloat)continue;
                        if((u.Traffic==null || u.Traffic.WaitTicks<8) && (!FootSoldier(agent.Unit) || agent.Unit.Order!=UnitOrder.Hold))continue;
                        if(allowYield && agent.Owner==u.OwnerId && agent.Unit?.Order==UnitOrder.Hold)continue;
                        if(agent.Owner!=u.OwnerId)
                        {
                            var cell=HexGrid.FromWorld(agent.Position.X,agent.Position.Y);
                            if(agent.Unit==null?!game.IsCellVisible(p,u.OwnerId,cell.X,cell.Y):!game.CanSeeEntity(p,u.OwnerId,agent.Id))continue;
                        }
                        traffic.Add(agent);
                    }
            }
            private CourseNode Node(int field)=>field==Origin?origin:field==Goal?destination:network.Node(field);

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
                var key=(a,b,radius,GroundScenery.CanCrushTrees(Unit.Kind));
                bool reusable=a!=Origin && b!=Origin && !liveRestrictions && (Unit.InfantrySlot==0 || a!=Goal && b!=Goal);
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
                foreach(var other in parked)
                    if(EntersOccupiedField(planet,from.Point,to.Point,other.position))
                    {SawParkedAlly|=other.friendly;OnlyStaticObstacles=false;return false;}
                foreach(var agent in traffic)
                    if(PhysicalSweepGap(planet,from.Point,to.Point,agent.Position,agent.Position)<radius+agent.Radius-GroundTrafficTolerance)
                    {OnlyStaticObstacles=false;return false;}
                return true;
            }
            // The common case is a short corridor through a single opening. Try
            // the nearest useful portal; complex or nested enclosures use the
            // budgeted field search. No movement is published on a partial match.
            internal bool TryCorridor()
            {
                CheckRestrictions();
                if(Clear(Origin,Goal)){Route=new List<SimPoint>{Node(Goal).Point};return true;}
                var goal=Node(Goal).Normal;
                double radius=PlanetGrid.SurfaceRadius(planet),limit=32/radius,best=double.MaxValue;
                int center=Origin;
                for(int i=1;i<map.GateWaypoints.Count;i+=3)
                {
                    var gate=map.GateWaypoints[i].Normal;
                    double a=origin.Normal.SquaredDistance(gate),b=goal.SquaredDistance(gate);
                    if(a>limit*limit || b>limit*limit)continue;
                    double cost=Math.Sqrt(a)+Math.Sqrt(b);
                    if(cost<best){best=cost;center=-2-i;}
                }
                if(center==Origin)return false;
                // Treat the aperture as closed when joining/leaving the corridor.
                // Otherwise an approach coming from behind the wall could cross the
                // gate, turn back at the entrance and traverse it a second time.
                var n=Node(center).Normal;var mouth=Node(center+1).Normal;
                var side=GeodesicGrid.Unit(n.Y*mouth.Z-n.Z*mouth.Y,n.Z*mouth.X-n.X*mouth.Z,n.X*mouth.Y-n.Y*mouth.X);
                GlobeDirection Post(double offset)=>GeodesicGrid.Unit(n.X+side.X*offset/radius,n.Y+side.Y*offset/radius,n.Z+side.Z*offset/radius);
                var threshold=new SurfaceSite.Footprint(Post(-GatePostOffset),Post(GatePostOffset),radius);
                bool ConnectorClear(int a,int b)=>!threshold.Blocks(Node(a).Normal,Node(b).Normal,0) && Clear(a,b);
                best=double.MaxValue;
                for(int direction=-1;direction<=1;direction+=2)
                {
                    int entry=center-direction,exit=center+direction;
                    if(!Clear(entry,center) || !Clear(center,exit))continue;
                    var route=new List<int>{Origin,entry,center,exit,Goal};
                    bool Connect(int gap,int from,int to)
                    {
                        if(ConnectorClear(from,to))return true;
                        // The unit may have to round parked neighbours or a building
                        // before reaching the portal. Use the actual nearby fields.
                        if(Node(from).Normal.SquaredDistance(Node(to).Normal)<36/(radius*radius))
                        {
                            int portal=from==Origin?to:from;
                            var local=new List<int>(network.GateLinks[portal]);
                            void Add(int id){if(id!=center && !local.Contains(id))local.Add(id);}
                            if(from==Origin){foreach(int id in originLinks)Add(id);}
                            else for(int i=0;i<grid.Degree(Goal);i++)Add(grid.Neighbor(Goal,i));
                            if(JoinAroundWall(route,gap,local,ConnectorClear))return true;
                        }
                        return JoinAroundWall(route,gap,network.GateSkirt(center),ConnectorClear);
                    }
                    if(!Connect(3,exit,Goal) || !Connect(0,Origin,entry))continue;
                    double cost=0;
                    for(int i=1;i<route.Count;i++)cost+=Node(route[i-1]).ArcTo(Node(route[i]));
                    if(cost>=best)continue;
                    best=cost;Route=new List<SimPoint>();
                    for(int i=route.Count-1;i>0;i--)Route.Add(Node(route[i]).Point);
                }
                return Route!=null;
            }

            // Small visibility graph for a single connector. Parked vehicles remain live.
            private bool JoinAroundWall(List<int> route,int gap,List<int> rim,Func<int,int,bool> clear)
            {
                int start=route[gap],end=route[gap+1];
                var frontier=new Frontier(start);
                while(frontier.Open.Count>0)
                {
                    var best=frontier.Open.Min;frontier.Open.Remove(best);int at=best.id;
                    if(at!=start && clear(at,end))
                    {
                        do{route.Insert(gap+1,at);at=frontier.Parent[at];}while(at!=start);
                        return true;
                    }
                    foreach(int next in rim)
                    {
                        double cost=frontier.Cost[at]+Node(at).ArcTo(Node(next));
                        bool seen=frontier.Cost.TryGetValue(next,out double old);
                        if((seen && old<=cost+1e-12) || !clear(at,next))continue;
                        double h=Node(next).ArcTo(Node(end));
                        if(seen)frontier.Open.Remove((old+h,next));
                        frontier.Cost[next]=cost;frontier.Parent[next]=at;frontier.Open.Add((cost+h,next));
                    }
                }
                return false;
            }

            internal bool Expand()
            {
                CheckRestrictions();
                if(forward.Open.Count==0 || backward.Open.Count==0)return true;
                var here=reverse?backward:forward;var there=reverse?forward:backward;
                int end=reverse?Origin:Goal;
                var best=here.Open.Min;here.Open.Remove(best);int at=best.id;
                if(there.Parent.ContainsKey(at)){Finish(at);return true;}
                // Link proven route prefixes across open terrain. Every fifth
                // expansion alternates the probing side. A failed visibility
                // test leaves both frontiers intact.
                if(LongHaul && ++expansions%5==0)
                {
                    int join=there.Open.Min.id;
                    if(!here.Parent.ContainsKey(join) && Node(at).ArcTo(Node(join))*PlanetGrid.SurfaceRadius(planet)<=160 &&
                        (reverse?Clear(join,at):Clear(at,join)))
                    {here.Parent[join]=at;Finish(join);return true;}
                }
                // Long sight tests across an entire planet are useful at departure.
                // During expansion, use a local shortcut near the other endpoint.
                if(Node(at).ArcTo(Node(end))*PlanetGrid.SurfaceRadius(planet)<=32 && (reverse?Clear(end,at):Clear(at,end)))
                {here.Parent[end]=at;Finish(end);return true;}
                void Visit(int id)
                {
                    double cost=here.Cost[at]+Node(at).ArcTo(Node(id));
                    bool seen=here.Cost.TryGetValue(id,out double old);
                    if((seen && old<=cost+1e-12) || !(reverse?Clear(id,at):Clear(at,id)))return;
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
