using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        internal static bool JoinedFortification(PlanetState p,BuildingKind kind,int x,int y,SurfaceSite site,int owner,BuildingState other)
        {
            if(kind!=BuildingKind.Wall && kind!=BuildingKind.Gate && !Definitions.IsTower(kind))return false;
            return FortificationNeighbours(p,x,y,site,owner,true).Contains(other);
        }

        public static List<BuildingState> FortificationNeighbours(PlanetState p,int x,int y,SurfaceSite site,int owner,bool towers)
        {
            var result=new List<BuildingState>(6);
            bool snapped=site!=null && !site.AutomaticApproach;
            GeodesicGrid grid=null;int field=-1;
            foreach(var b in p.Buildings)
            {
                if(b.Destroyed || BuildingOwner(p,b)!=owner || b.Kind!=BuildingKind.Wall && b.Kind!=BuildingKind.Gate && !(towers && Definitions.IsTower(b.Kind)))continue;
                if(!snapped && (b.Site==null || b.Site.AutomaticApproach))
                {
                    for(int d=0;d<6;d++)if(PlanetGrid.Neighbor(p,x,y,d).Equals(new GridCell(b.X,b.Y))){result.Add(b);break;}
                    continue;
                }
                if(grid==null)
                {
                    grid=GeodesicGrid.ForPlacement(p);
                    var origin=SurfaceSite.Position(x,y,site);
                    field=grid.Nearest(PlanetGeography.Direction(p,origin.X,origin.Y/HexGrid.RowHeight));
                }
                var at=SurfaceSite.Position(b.X,b.Y,b.Site);
                int other=grid.Nearest(PlanetGeography.Direction(p,at.X,at.Y/HexGrid.RowHeight));
                for(int d=0;d<grid.Degree(field);d++)if(grid.Neighbor(field,d)==other){result.Add(b);break;}
            }
            return result;
        }

        public static int FortificationMask(PlanetState p,int x,int y,int owner,bool includeTowers=true,SurfaceSite site=null)
        {
            int mask=0;
            var origin=SurfaceSite.Position(x,y,site);
            foreach(var neighbour in FortificationNeighbours(p,x,y,site,owner,includeTowers))
            {
                if((site==null || site.AutomaticApproach) && (neighbour.Site==null || neighbour.Site.AutomaticApproach))
                {
                    for(int d=0;d<6;d++)if(PlanetGrid.Neighbor(p,x,y,d).Equals(new GridCell(neighbour.X,neighbour.Y)))mask|=1<<d;
                    continue;
                }
                var chart=SurfaceSite.Position(neighbour.X,neighbour.Y,neighbour.Site);
                var image=PlanetGrid.SurfaceImage(p.Width,p.Height,origin,chart,out _);
                double angle=Math.Atan2(image.Y-origin.Y,image.X-origin.X);
                int direction=((int)Math.Round(angle/(Math.PI/3))+6)%6;
                mask|=1<<direction;
            }
            return mask;
        }

        // Choose the opposing pair closest to the normal of the adjoining wall.
        // Prefer an unoccupied pair, including at bends and junctions.
        public static int GatePassage(int mask)
        {
            double best=double.MaxValue; int axis=1;
            for(int k=0;k<3;k++)
            {
                int d=(k+1)%3;
                var n=HexGrid.Neighbor(0,0,d); var along=HexGrid.ToWorld(n.X,n.Y);
                double cost=0;
                for(int j=0;j<6;j++) if((mask & (1<<j))!=0)
                {
                    var c=HexGrid.Neighbor(0,0,j);var arm=HexGrid.ToWorld(c.X,c.Y);
                    cost+=Math.Pow(along.X*arm.X+along.Y*arm.Y,2);
                    if(j%3==d)cost+=10;
                }
                if(cost<best-.000001){best=cost;axis=d;}
            }
            return axis;
        }
        public const double GatePostOffset=.37;
        public static GlobeDirection GateWallDirection(PlanetState p,int x,int y,SurfaceSite site,List<BuildingState> neighbours)
        {
            var frame=new SurfaceSite.Footprint(p,BuildingKind.Wall,x,y,site);
            var n=frame.Normal;
            GlobeDirection Tangent(GlobeDirection q)
            {
                double d=GeodesicGrid.Dot(n,q);
                return GeodesicGrid.Unit(q.X-d*n.X,q.Y-d*n.Y,q.Z-d*n.Z);
            }
            if(neighbours.Count==0)return Tangent(frame.Offset(1,0));
            var arms=new List<GlobeDirection>(neighbours.Count);
            foreach(var b in neighbours)arms.Add(Tangent(CourierCourse.Normal(p,SurfaceSite.Position(b.X,b.Y,b.Site))));
            var axis=arms[0];double best=2;
            for(int i=0;i<arms.Count;i++)for(int j=i+1;j<arms.Count;j++)
            {
                double dot=GeodesicGrid.Dot(arms[i],arms[j]);
                if(dot>=best)continue;
                best=dot;axis=GeodesicGrid.Unit(arms[i].X-arms[j].X,arms[i].Y-arms[j].Y,arms[i].Z-arms[j].Z);
            }
            return axis;
        }

        public static int GateAxis(PlanetState p,int x,int y,int owner,SurfaceSite site)
        {
            int mask=FortificationMask(p,x,y,owner,true,site);
            if(site!=null && !site.AutomaticApproach)
            {
                var wall=GateWallDirection(p,x,y,site,FortificationNeighbours(p,x,y,site,owner,true));
                var center=CourierCourse.Normal(p,HexGrid.ToWorld(x,y));
                int best=0;double score=double.PositiveInfinity;
                for(int d=0;d<3;d++)
                {
                    var c=PlanetGrid.Neighbor(p,x,y,d);var q=CourierCourse.Normal(p,HexGrid.ToWorld(c.X,c.Y));
                    double projection=GeodesicGrid.Dot(q,center);
                    var dir=GeodesicGrid.Unit(q.X-projection*center.X,q.Y-projection*center.Y,q.Z-projection*center.Z);
                    double cost=Math.Abs(GeodesicGrid.Dot(dir,wall))+((mask & (9<<d))!=0?2:0);
                    if(cost<score){score=cost;best=d;}
                }
                return best;
            }
            return (GatePassage(mask)-(mask==0?(int)((site?.Yaw??0)/60):0)+6)%3;
        }

        public static bool GateEdgeOpen(PlanetState p,GridCell a,GridCell b,bool afloat=false)
        {
            if(a.X==b.X && a.Y==b.Y)return true;
            foreach(var gate in p.Buildings)
            {
                bool bridge=gate.Kind==BuildingKind.Bridge && !afloat;
                if(gate.Destroyed || !bridge && (gate.Kind!=BuildingKind.Gate || !gate.Built || gate.Deconstructing))continue;
                bool from=a.X==gate.X && a.Y==gate.Y;
                if(!from && (b.X!=gate.X || b.Y!=gate.Y))continue;
                var other=from?b:a;
                int axis=bridge?Waterways.BridgeAxis(p,gate.X,gate.Y,gate.Site):GateAxis(p,gate.X,gate.Y,BuildingOwner(p,gate),gate.Site);
                if(axis<0)return false;
                var first=PlanetGrid.Neighbor(p,gate.X,gate.Y,axis);var second=PlanetGrid.Neighbor(p,gate.X,gate.Y,axis+3);
                if(!(first.X==other.X && first.Y==other.Y || second.X==other.X && second.Y==other.Y))return false;
            }
            return true;
        }
        private sealed class CargoRoutes
        {
            public long Topology=long.MinValue;
            public bool[] Blocked;
            public int[] Passage;
            public List<CourseNode> Waypoints;
            public CourierObstacles Footprints;
            public long TerrainHash,StructuralTopology=long.MinValue;
            public long VehicleTopology(UnitState unit)=>GroundScenery.CanCrushTrees(unit.Kind)?StructuralTopology:Topology;
            public readonly Dictionary<(long,bool),List<CourseBerth>> Berths=new Dictionary<(long,bool),List<CourseBerth>>();
            public FieldNetwork Fields;
            public int NextNode;
            public readonly Dictionary<long,(CourseBerth start,List<CourseNode> via)> Approaches=
                new Dictionary<long,(CourseBerth,List<CourseNode>)>();
            public readonly Dictionary<(int,int),bool> Visibility=new Dictionary<(int,int),bool>();
            public readonly List<CourseNode> GateWaypoints=new List<CourseNode>();
            public readonly List<(BuildingState building,SurfaceSite.Footprint shape)> Gates=new List<(BuildingState,SurfaceSite.Footprint)>();
            public readonly Dictionary<(long,long,bool,bool,long),CourierCourse> Courses=new Dictionary<(long,long,bool,bool,long),CourierCourse>();
            public readonly List<(BuildingState building,SurfaceSite.Footprint shape)> Obstacles=new List<(BuildingState,SurfaceSite.Footprint)>();
            public readonly Dictionary<((long,int,SimPoint,double,BuildingKind),(long,int,SimPoint,double,BuildingKind)),List<GridCell>> Paths=
                new Dictionary<((long,int,SimPoint,double,BuildingKind),(long,int,SimPoint,double,BuildingKind)),List<GridCell>>();
        }
        private static readonly ConditionalWeakTable<PlanetState,CargoRoutes> cargoRoutes=new ConditionalWeakTable<PlanetState,CargoRoutes>();
        private static long CourierBuildingHash(PlanetState p,long hash)
        {
            unchecked
            {
                hash=hash*31+p.OwnerId;
                foreach(var b in p.Buildings)if(!b.Destroyed)hash=(hash*31+b.Id)*31+b.X*103+b.Y*13+(int)b.Kind+(b.Built?1024:0)+(b.Deconstructing?2048:0)+BuildingOwner(p,b)*8192;
                foreach(var b in p.Buildings)if(!b.Destroyed && b.Site!=null)
                    hash=(hash*31+(b.Site.AutomaticApproach?1:0))*31+b.Site.OffsetX.GetHashCode()+b.Site.OffsetZ.GetHashCode()+b.Site.Yaw.GetHashCode();
            }
            return hash;
        }
        private static CargoRoutes CargoTopology(PlanetState p)
        {
            long hash=p.RouteTerrainHash??17;
            long structural=p.RouteStructuralTerrainHash??17;
            unchecked
            {
                if(!p.RouteTerrainHash.HasValue || !p.RouteStructuralTerrainHash.HasValue)
                {
                    hash=structural=17;
                    foreach(int terrain in p.Terrain)
                    {
                        hash=hash*31+terrain;
                        structural=structural*31+(terrain==PlanetEnvironment.Woodland?0:terrain);
                    }
                    if(p.InsideTick){p.RouteTerrainHash=hash;p.RouteStructuralTerrainHash=structural;}
                }
            }
            var cache=cargoRoutes.GetValue(p,_=>new CargoRoutes());
            if(p.SceneryTopology!=0)hash=unchecked(hash*31+p.SceneryTopology);
            cache.TerrainHash=structural;
            hash=CourierBuildingHash(p,hash);
            structural=CourierBuildingHash(p,structural);
            if(cache.Topology==hash && cache.StructuralTopology==structural)return cache;
            cache.Topology=hash;
            cache.Waypoints=null;cache.Visibility.Clear();cache.Berths.Clear();cache.Approaches.Clear();cache.Paths.Clear();cache.Courses.Clear();
            if(cache.StructuralTopology==structural)
            {
                // A fallen tree opens clearance for light traffic. It cannot change
                // the geometry of a tracked vehicle's already validated course.
                cache.Fields?.InvalidateWoodland();
                return cache;
            }
            cache.StructuralTopology=structural;
            cache.Fields=null;cache.Waypoints=null;cache.NextNode=0;
            cache.Obstacles.Clear();cache.Gates.Clear();cache.GateWaypoints.Clear();cache.Blocked=new bool[p.Terrain.Length];cache.Passage=new int[p.Terrain.Length];
            foreach(var g in p.Buildings)if(g.Kind==BuildingKind.Gate && g.Built && !g.Destroyed && !g.Deconstructing && (g.Site==null || g.Site.AutomaticApproach))
                cache.Passage[g.Y*p.Width+g.X]=1+GateAxis(p,g.X,g.Y,BuildingOwner(p,g),g.Site);
            for(int i=0;i<p.Terrain.Length;i++)cache.Blocked[i]=PlanetEnvironment.BlocksGround(p.Terrain[i]);
            foreach(var b in p.Buildings)
            {
                if(b.Destroyed)continue;
                int index=b.Y*p.Width+b.X;
                if(b.Kind==BuildingKind.Bridge)cache.Passage[index]=1;
                cache.Blocked[index]=!Waterways.OpenBridge(b) && !(b.Kind==BuildingKind.Gate && b.Built && !b.Deconstructing && BuildingOwner(p,b)==p.OwnerId);
                bool operatingGate=b.Kind==BuildingKind.Gate && b.Built && !b.Deconstructing;
                if(operatingGate)cache.Gates.Add((b,new SurfaceSite.Footprint(p,b.Kind,b.X,b.Y,b.Site)));
                if(operatingGate && b.Site!=null && !b.Site.AutomaticApproach)
                {
                    var center=CourierCourse.Normal(p,SurfaceSite.Position(b.X,b.Y,b.Site));
                    var neighbours=FortificationNeighbours(p,b.X,b.Y,b.Site,BuildingOwner(p,b),true);
                    var axis=GateWallDirection(p,b.X,b.Y,b.Site,neighbours);
                    var passage=new GlobeDirection(center.Y*axis.Z-center.Z*axis.Y,center.Z*axis.X-center.X*axis.Z,center.X*axis.Y-center.Y*axis.X);
                    double worldRadius=PlanetGrid.SurfaceRadius(p);
                    GlobeDirection Along(GlobeDirection dir,double meters)=>GeodesicGrid.Unit(center.X+dir.X*meters/worldRadius,center.Y+dir.Y*meters/worldRadius,center.Z+dir.Z*meters/worldRadius);
                    for(int step=-1;step<=1;step++)cache.GateWaypoints.Add(new CourseNode(p,PlanetGeography.SurfacePoint(p,Along(passage,step*.65)),cache.NextNode++));
                    for(int side=-1;side<=1;side+=2)
                        cache.Obstacles.Add((b,new SurfaceSite.Footprint(Along(axis,side*GatePostOffset),Along(axis,side*(GatePostOffset+.07)),worldRadius)));
                    foreach(var link in neighbours)
                    {
                        var other=CourierCourse.Normal(p,SurfaceSite.Position(link.X,link.Y,link.Site));
                        var shared=GeodesicGrid.Unit(center.X+other.X,center.Y+other.Y,center.Z+other.Z);
                        var hinge=Along(axis,GeodesicGrid.Dot(axis,other)>0?GatePostOffset:-GatePostOffset);
                        if(hinge.SquaredDistance(shared)>1e-14)cache.Obstacles.Add((b,new SurfaceSite.Footprint(hinge,shared,worldRadius)));
                    }
                    continue;
                }
                if(operatingGate || !cache.Blocked[index])continue;
                var shape=new SurfaceSite.Footprint(p,b.Kind,b.X,b.Y,b.Site);
                if(b.Kind!=BuildingKind.Wall || b.Site==null){cache.Obstacles.Add((b,shape));continue;}
                var links=FortificationNeighbours(p,b.X,b.Y,b.Site,BuildingOwner(p,b),true);
                double radius=PlanetGrid.SurfaceRadius(p);
                if(links.Count==0)cache.Obstacles.Add((b,new SurfaceSite.Footprint(shape.Offset(-.44,0),shape.Offset(.44,0),radius)));
                foreach(var link in links)
                {
                    var q=SurfaceSite.Position(link.X,link.Y,link.Site);
                    var other=CourierCourse.Normal(p,q);var n=shape.Normal;
                    var middle=GeodesicGrid.Unit(n.X+other.X,n.Y+other.Y,n.Z+other.Z);
                    cache.Obstacles.Add((b,new SurfaceSite.Footprint(n,middle,radius)));
                }
            }
            var freightShapes=new List<(BuildingState,SurfaceSite.Footprint)>(cache.Obstacles);
            foreach(var gate in cache.Gates)if(BuildingOwner(p,gate.building)!=p.OwnerId)freightShapes.Add(gate);
            cache.Footprints=new CourierObstacles(freightShapes.ToArray());
            return cache;
        }

        // Obstacle snapshots are replaced as a whole when the navigation topology changes.
        public sealed class CourierObstacles
        {
            private readonly (BuildingState building,SurfaceSite.Footprint shape)[] shapes;
            internal CourierObstacles((BuildingState,SurfaceSite.Footprint)[] shapes){this.shapes=shapes;}
            public bool Empty=>shapes.Length==0;
            internal bool ClearsDepartureMargin(GlobeDirection from,GlobeDirection to,double clearance,long departure,long berth)
            {
                foreach(var obstacle in shapes)
                {
                    var shape=obstacle.shape;
                    double margin=obstacle.building.Id==berth?Math.Min(.165,clearance):clearance;
                    if(!shape.Blocks(from,to,margin))continue;
                    if(obstacle.building.Id!=departure || !shape.LeavesLoadingMargin(from,to,clearance))return false;
                }
                return true;
            }
            public bool Clear(GlobeDirection from,GlobeDirection to,double clearance,long garage=0,long berth=0)
            {
                foreach(var obstacle in shapes)
                    if((garage==0 || obstacle.building.Id!=garage || obstacle.building.Kind==BuildingKind.Wall ||
                        obstacle.building.Kind==BuildingKind.Gate) && obstacle.shape.Blocks(from,to,
                        berth!=0 && obstacle.building.Id==berth?Math.Min(.165,clearance):clearance))return false;
                return true;
            }
        }
        public static CourierObstacles CourierFootprints(PlanetState planet)
        {
            if(cargoRoutes.TryGetValue(planet,out var routes) && routes.Footprints!=null &&
                routes.StructuralTopology==CourierBuildingHash(planet,routes.TerrainHash))return routes.Footprints;
            return CargoTopology(planet).Footprints;
        }

        public static IReadOnlyList<SimPoint> CourierWaypoints(ShipmentState shipment,out int reached)
        {
            var course=shipment.Course;
            if(course==null || shipment.World==null){reached=0;return null;}
            double fraction=shipment.DistanceTravelled/Math.Max(1,shipment.Path.Count-1);
            reached=Math.Min(course.Points.Length,course.NextVertex(shipment.World,fraction));
            return course.Points;
        }
        // The authoritative A* corridor retains doors, gates, ownership and replanning.
        // Straighten the driving lane across all traversable terrain between waypoints.
        // Work from a canonical direction so a return trip retraces the same lane.
        private static SimPoint[] CourierLane(PlanetState p,List<GridCell> path)
        {
            int last=path.Count-1;
            var samples=new SimPoint[last+1];
            bool reverse=path[0].Y*p.Width+path[0].X>path[last].Y*p.Width+path[last].X;
            GridCell At(int i) => path[reverse?last-i:i];
            void Put(int i,SimPoint point){samples[reverse?last-i:i]=point;}
            SimPoint Point(GridCell c) => HexGrid.ToWorld(c.X,c.Y);
            GlobeDirection Direction(SimPoint q) => PlanetGeography.Direction(p,q.X,q.Y/HexGrid.RowHeight);
            // The navigation mesh supplies a fallback around obstacles. Any open
            // ground between waypoints is available to the actual driving lane.
            bool Portal(GridCell cell) => p.Buildings.Exists(b=>!b.Destroyed && b.X==cell.X && b.Y==cell.Y &&
                b.Site!=null && !b.Site.AutomaticApproach && !SurfaceSite.TerrainAligned(b.Kind));
            bool firstPortal=Portal(At(0)),lastPortal=Portal(At(last));
            var terrain=CargoTopology(p);
            Put(0,Point(At(0)));
            int start=0;
            while(start<last)
            {
                int end=start==0 && firstPortal?1:lastPortal && start<last-1?last-1:last;
                for(;end>start+1;end--)
                {
                    var a=Direction(Point(At(start)));var b=Direction(Point(At(end)));
                    double omega=2*Math.Asin(Math.Min(1,Math.Sqrt(a.SquaredDistance(b))*.5));
                    if(omega>Math.PI*.95)continue;
                    var previous=At(start);
                    SimPoint Along(double t)
                    {
                        double u=Math.Sin((1-t)*omega),v=Math.Sin(t*omega);
                        return PlanetGeography.SurfacePoint(p,GeodesicGrid.Unit(a.X*u+b.X*v,a.Y*u+b.Y*v,a.Z*u+b.Z*v));
                    }
                    int steps=(end-start)*4;
                    bool clear=omega>1e-9;
                    for(int i=1;i<=steps && clear;i++)
                    {
                        var q=Along(i/(double)steps);var c=HexGrid.FromWorld(q.X,q.Y);
                        c.X=(c.X+p.Width)%p.Width;c.Y=Math.Max(0,Math.Min(p.Height-1,c.Y));
                        int index=c.Y*p.Width+c.X;
                        clear=(!terrain.Blocked[index] || c.Equals(At(0)) || c.Equals(At(last))) &&
                            (c.Equals(previous) || PlanetGrid.Adjacent(p,previous,c) && GateEdgeOpen(p,previous,c));
                        previous=c;
                    }
                    if(!clear)continue;
                    for(int i=start+1;i<end;i++)Put(i,Along((i-start)/(double)(end-start)));
                    break;
                }
                Put(end,Point(At(end)));start=end;
            }
            return samples;
        }

        private static bool CargoCellOpen(PlanetState p,int x,int y)
        {
            if(!Inside(p,x,y))return false;
            var b=p.Buildings.Find(v=>!v.Destroyed && v.X==x && v.Y==y);
            return b==null ? !PlanetEnvironment.BlocksGround(p.Terrain[y*p.Width+x]) :
                Waterways.OpenBridge(b) || b.Kind==BuildingKind.Gate && b.Built && !b.Deconstructing && BuildingOwner(p,b)==p.OwnerId;
        }
        private static bool HasSurfaceSite(BuildingState a,BuildingState b) => a?.Site!=null || b?.Site!=null;

        private static List<GridCell> FreeCargoPath(PlanetState p,BuildingState source,BuildingState target)
        {
            if(source==null||target==null||!Inside(p,source.X,source.Y)||!Inside(p,target.X,target.Y))return null;
            if(PlanetEnvironment.Airborne(p))return PlanetEnvironment.AirPath(p.Width,p.Height,new GridCell(source.X,source.Y),new GridCell(target.X,target.Y));
            var cache=CargoTopology(p);int start=source.Y*p.Width+source.X,finish=target.Y*p.Width+target.X;
            (long,int,SimPoint,double,BuildingKind) Endpoint(BuildingState b,int cell)=>
                (b.Id,cell,SurfaceSite.Position(b.X,b.Y,b.Site),b.Site?.Yaw??0,b.Kind);
            var key=(Endpoint(source,start),Endpoint(target,finish));
            List<GridCell> found;
            if(cache.Paths.TryGetValue(key,out found))return found==null?null:new List<GridCell>(found);
            bool courtyard=start==finish && source.Id>0 && source.Id!=target.Id && (source.Site!=null || target.Site!=null);
            found=SurfaceRoutes.For(p).Find(start,finish,cell=>cell==finish,(at,n,d)=>
            {
                int next=n.Y*p.Width+n.X;
                if(next!=finish && cache.Blocked[next])return false;
                return cache.Passage[at]==0 && cache.Passage[next]==0 || GateEdgeOpen(p,new GridCell(at%p.Width,at/p.Width),n);
            });
            // Two different placement fields can share one terrain sample. A two-leg
            // witness retains a nonzero progress interval for the continuous course.
            if(courtyard && found!=null && found.Count==1)
            {
                found.Add(PlanetGrid.Neighbor(p,source.X,source.Y,0));
                found.Add(new GridCell(target.X,target.Y));
            }
            bool needsCourse=source.Id!=0 && source!=target && HasSurfaceSite(source,target) &&
                (target.Id!=0 || target.Site!=null && !target.Site.AutomaticApproach);
            if(found!=null && needsCourse && PlanCourierCourse(p,found,source,target,false,false,reachabilityOnly:true)==null)found=null;
            if(found==null && (source.Site!=null || target.Site!=null))
            {
                // A building can cover just a small part of an atlas sample. Use the
                // terrain cells as a connectivity witness and test actual hull clearance.
                var witness=SurfaceRoutes.For(p).Find(start,finish,c=>c==finish,(at,n,d)=>
                {
                    int i=n.Y*p.Width+n.X;
                    if(PlanetEnvironment.BlocksGround(p.Terrain[i]) && cache.Passage[i]==0)return false;
                    return cache.Passage[at]==0 && cache.Passage[i]==0 || GateEdgeOpen(p,new GridCell(at%p.Width,at/p.Width),n);
                });
                if(courtyard && witness!=null && witness.Count==1)
                {
                    witness.Add(PlanetGrid.Neighbor(p,source.X,source.Y,0));
                    witness.Add(new GridCell(target.X,target.Y));
                }
                if(witness!=null && PlanCourierCourse(p,witness,source,target,false,false,reachabilityOnly:true)!=null)found=witness;
            }
            cache.Paths[key]=found;
            return found==null?null:new List<GridCell>(found);
        }
    }
}
