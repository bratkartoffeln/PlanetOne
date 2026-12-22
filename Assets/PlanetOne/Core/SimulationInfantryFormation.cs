using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        private static bool FootSoldier(UnitState u)
        { return u!=null && Definitions.Producer(u.Kind)==BuildingKind.Barracks; }
        private static GlobeDirection FieldStand(PlanetState p,GeodesicGrid grid,int field,int slot)
        {
            var n=grid.Center(field);
            if(slot<1 || slot>3)return n;
            var neighbor=grid.Center(grid.Neighbor(field,0));
            double dot=GeodesicGrid.Dot(n,neighbor);
            var x=GeodesicGrid.Unit(neighbor.X-dot*n.X,neighbor.Y-dot*n.Y,neighbor.Z-dot*n.Z);
            var y=new GlobeDirection(n.Y*x.Z-n.Z*x.Y,n.Z*x.X-n.X*x.Z,n.X*x.Y-n.Y*x.X);
            double angle=(slot-1)*Math.PI*2/3,offset=.30/PlanetGrid.SurfaceRadius(p);
            double a=offset*Math.Cos(angle),b=offset*Math.Sin(angle);
            return GeodesicGrid.Unit(n.X+a*x.X+b*y.X,n.Y+a*x.Y+b*y.Y,n.Z+a*x.Z+b*y.Z);
        }
        private static SimPoint InfantryStand(int x,int y,int slot)
        {
            var center=HexGrid.ToWorld(x,y);double angle=(slot-1)*Math.PI*2/3;
            return new SimPoint(center.X+.34*Math.Cos(angle),center.Y+.34*Math.Sin(angle));
        }
        private int ClosestFieldStand(PlanetState p,GeodesicGrid grid,int field,UnitState unit,int used,CargoRoutes map)
        {
            double best=double.MaxValue;int choice=0;
            var from=CourierCourse.Normal(p,GroundUnitPosition(unit));
            for(int i=1;i<=3;i++)
            {
                if((used&(1<<i))!=0)continue;
                var at=FieldStand(p,grid,field,i);
                double cost=at.SquaredDistance(from);
                if(cost>=best || grid.Nearest(at)!=field || !VehicleLegClear(p,map,unit,at,at))continue;
                best=cost;choice=i;
            }
            return choice;
        }

        private void SeatUnassignedInfantry(PlanetState p,GeodesicGrid grid,int field,UnitState arriving,int slot)
        {
            int used=1<<slot;
            foreach(var peer in p.Units)
                if(peer!=arriving && !peer.Destroyed && peer.GroundField==field && peer.InfantrySlot>0)used|=1<<peer.InfantrySlot;
            foreach(var peer in p.Units)
            {
                if(peer==arriving || peer.Destroyed || peer.OwnerId!=arriving.OwnerId || !FootSoldier(peer) ||
                    peer.Order!=UnitOrder.Hold || peer.InfantrySlot>0 && peer.GroundField.HasValue || peer.Layer!=TargetLayer.Ground ||
                    grid.Nearest(CourierCourse.Normal(p,GroundUnitPosition(peer)))!=field)continue;
                int stand=ClosestFieldStand(p,grid,field,peer,used,CargoTopology(p));
                if(stand==0)continue;
                used|=1<<stand;
                var cell=SurfaceSite.Cell(p,grid.Center(field));peer.GoalX=cell.X;peer.GoalY=cell.Y;
                peer.GroundField=field;peer.InfantrySlot=stand;peer.RecenterToCell=false;peer.Path.Clear();peer.PathDistance=0;
                peer.FieldCourse=null;peer.FieldRetryTick=0;peer.Order=UnitOrder.Move;
            }
        }
        // The hall model opens to local +X. Use the same physical corridor for
        // reserving the exit and for drawing the recruit's first steps.
        public static GlobeDirection BarracksExitDirection(PlanetState p,BuildingState hall,double distance)
        {
            var foundation=new SurfaceSite.Footprint(p,hall.Kind,hall.X,hall.Y,hall.Site);
            return foundation.Offset(hall.X==p.Width-1?-distance:distance,0);
        }
        private static SimPoint BarracksDoor(PlanetState p,BuildingState hall)=>
            PlanetGeography.SurfacePoint(p,BarracksExitDirection(p,hall,.48));

        public static SimPoint BarracksDeparturePosition(PlanetState p,BuildingState hall,SimPoint end,double progress)
        {
            var start=SurfaceSite.Position(hall.X,hall.Y,hall.Site);var door=BarracksDoor(p,hall);
            var first=new SurfaceLeg(p,start,door,true);var second=new SurfaceLeg(p,door,end,true);
            double travelled=progress*(first.Length+second.Length);
            return travelled<first.Length?first.Point(travelled/first.Length):
                second.Point(Math.Min(1,(travelled-first.Length)/Math.Max(.000001,second.Length)));
        }

        private bool TryProductionExit(PlanetState p,BuildingState hall,UnitState recruit)
        {
            var grid=GeodesicGrid.ForPlacement(p);var map=CargoTopology(p);
            var origin=CourierCourse.Normal(p,SurfaceSite.Position(hall.X,hall.Y,hall.Site));
            int field=grid.Nearest(origin);
            var door=BarracksDoor(p,hall);var mouth=CourierCourse.Normal(p,door);
            double hull=GroundUnitRadius(recruit.Kind);
            bool Clear(GlobeDirection a,GlobeDirection b)=>CourierLegClear(p,map,a,b,hall,null,hull,
                gate=>MayUseGroundGate(p,gate,recruit.OwnerId,recruit.Id),cell=>!LandingBlocksGround(p,cell.X,cell.Y));
            if(!Clear(origin,mouth))return false;
            var probe=UnitAgent(recruit);probe.Position=door;
            double best=double.MaxValue;
            var fields=new List<int>{field};var visited=new HashSet<int>{field};
            int start=0,end=1;
            bool infantry=FootSoldier(recruit);
            // Reserve an actual geodesic stand, extending the search by two
            // rings if earlier recruits are parked on the first apron.
            for(int ring=0;ring<3 && best==double.MaxValue;ring++)
            {
                for(int i=start;i<end;i++)
                    for(int j=0;j<grid.Degree(fields[i]);j++)
                    {
                        int next=grid.Neighbor(fields[i],j);
                        if(visited.Add(next))fields.Add(next);
                    }
                start=end;end=fields.Count;
                for(int i=start;i<end;i++)
                {
                    int next=fields[i];
                    for(int slot=infantry?1:0;slot<=(infantry?3:0);slot++)
                    {
                        var stand=FieldStand(p,grid,next,slot);
                        double distance=mouth.SquaredDistance(stand);
                        if(distance>=best || distance+origin.SquaredDistance(mouth)>=origin.SquaredDistance(stand) ||
                            !Clear(mouth,stand) || !VehicleLegClear(p,map,recruit,stand,stand))continue;
                        var point=PlanetGeography.SurfacePoint(p,stand);
                        recruit.GroundField=next;
                        if(!GroundMoveFree(p,probe,point,out _) || !infantry && !YieldDestinationFree(p,probe,point))continue;
                        best=distance;recruit.InfantrySlot=slot;SetGroundUnitPosition(recruit,point);
                        var cell=SurfaceSite.Cell(p,grid.Center(next));recruit.GoalX=cell.X;recruit.GoalY=cell.Y;
                    }
                }
            }
            if(best==double.MaxValue)return false;
            recruit.GroundField=grid.Nearest(CourierCourse.Normal(p,GroundUnitPosition(recruit)));return true;
        }
        private GridCell? InfantryDestination(PlanetState p,UnitState u,int x,int y)
        {
            if(!FootSoldier(u) || !Inside(p,x,y) || !CanTraverse(p,u.OwnerId,u.Kind,x,y,u.Id))return null;
            // A unit on a service or combat assignment keeps its task and the ordinary
            // traffic controller negotiates passage. Only move/hold orders share stands.
            foreach(var worker in p.Units)
            {
                if(worker.OwnerId!=u.OwnerId || worker.Destroyed || worker.Order==UnitOrder.Move || worker.Order==UnitOrder.Hold)continue;
                var at=HexGrid.CellAt(worker.X,worker.Y);
                if(at.X==x && at.Y==y)return null;
            }
            var cells=new Queue<GridCell>();var seen=new HashSet<int>();
            cells.Enqueue(new GridCell(x,y));seen.Add(y*p.Width+x);
            while(cells.Count>0)
            {
                var cell=cells.Dequeue();
                if(CanTraverse(p,u.OwnerId,u.Kind,cell.X,cell.Y,u.Id) && AssignInfantryStand(p,u,cell))return cell;
                for(int i=0;i<6;i++)
                {
                    var n=PlanetGrid.Neighbor(p,cell.X,cell.Y,i);
                    if(Inside(p,n.X,n.Y) && GateEdgeOpen(p,cell,n) && CanTraverse(p,u.OwnerId,u.Kind,n.X,n.Y,u.Id) &&
                        seen.Add(n.Y*p.Width+n.X))cells.Enqueue(n);
                }
            }
            return null;
        }
        private bool AssignInfantryStand(PlanetState p,UnitState u,GridCell cell)
        {
            var peers=new List<UnitState>(2);
            foreach(var other in p.Units)
            {
                if(other==u || other.Destroyed || other.Layer!=TargetLayer.Ground)continue;
                var at=HexGrid.CellAt(other.X,other.Y);
                bool moving=other.Order==UnitOrder.Move || other.Order==UnitOrder.Hold && other.InfantrySlot!=0;
                if(!(moving?other.GoalX==cell.X && other.GoalY==cell.Y:at.X==cell.X && at.Y==cell.Y))continue;
                if(other.OwnerId!=u.OwnerId){if(CanSeeEntity(p,u.OwnerId,other.Id))return false;continue;}
                if(!FootSoldier(other) || peers.Count==2 || !moving && other.Order!=UnitOrder.Hold)return false;
                peers.Add(other);
            }
            if(peers.Count==0)return true;
            int used=0;
            foreach(var peer in peers)if(peer.InfantrySlot!=0)used|=1<<peer.InfantrySlot;
            peers.Add(u);
            foreach(var peer in peers)
            {
                if(peer.InfantrySlot!=0)continue;
                var here=GroundUnitPosition(peer);double best=double.MaxValue;int choice=0;
                for(int i=1;i<=3;i++)if((used&(1<<i))==0)
                {
                    var stand=InfantryStand(cell.X,cell.Y,i);
                    double length=Distance(here.X,here.Y,stand.X,stand.Y);
                    if(length<best){best=length;choice=i;}
                }
                peer.InfantrySlot=choice;used|=1<<choice;
                if(peer!=u && peer.Order==UnitOrder.Hold)
                {peer.GoalX=cell.X;peer.GoalY=cell.Y;peer.Order=UnitOrder.Move;peer.RecenterToCell=false;}
            }
            return true;
        }
        private GridCell InfantryExit(PlanetState p,UnitState u,GridCell cell,SimPoint from)
        {
            var center=HexGrid.ToWorld(cell.X,cell.Y);
            if(GroundSegmentClear(p,u,from,center,true))return cell;
            var best=cell;double shortest=double.MaxValue;
            for(int d=0;d<6;d++)
            {
                var n=HexGrid.Neighbor(cell.X,cell.Y,d);var to=HexGrid.ToWorld(n.X,n.Y);
                double cost=Distance(from.X,from.Y,to.X,to.Y)+HexGrid.Distance(n.X,n.Y,u.GoalX,u.GoalY);
                if(cost<shortest && GroundSegmentClear(p,u,from,to,true)){shortest=cost;best=n;}
            }
            return best;
        }
        private bool ApproachInfantrySlot(PlanetState p,UnitState u)
        {
            var here=GroundUnitPosition(u);var center=HexGrid.ToWorld(u.GoalX,u.GoalY);
            double Length(SimPoint a,SimPoint b)
            {
                var image=PlanetGrid.SurfaceImage(p.Width,p.Height,a,b,out _);
                return Distance(a.X,a.Y,image.X,image.Y);
            }
            if(Length(here,center)>1.65)return false;
            var goal=InfantryStand(u.GoalX,u.GoalY,u.InfantrySlot);var next=goal;
            if(!GroundSegmentClear(p,u,here,goal,true,true))
            {
                // Approach a free side of the formation. Search both sides instead of
                // displacing comrades who already occupy their assigned stands.
                double best=double.MaxValue;
                for(int i=0;i<12;i++)
                {
                    double angle=i*Math.PI/6;
                    var via=PlanetGrid.CanonicalPoint(p.Width,p.Height,new SimPoint(center.X+.95*Math.Cos(angle),center.Y+.95*Math.Sin(angle)));
                    double length=Length(here,via)+Length(via,goal);
                    if(length<best && GroundSegmentClear(p,u,here,via,true,true) && GroundSegmentClear(p,u,via,goal,true,true))
                    {best=length;next=via;}
                }
                if(best==double.MaxValue)return false;
            }
            u.Path.Clear();u.PathDistance=0;
            double distance=Length(here,next);
            var step=PlanetGrid.SurfaceLerp(p,here,next,Math.Min(1,Definitions.GroundSpeed(u)*Definitions.TickSeconds/Math.Max(.000001,distance)));
            var agent=UnitAgent(u);GroundAgent blocker;
            if(!GroundMoveFree(p,agent,step,out blocker))return true;
            RecordGroundMove(p,agent,step);SetGroundUnitPosition(u,step);
            if(Distance(step.X,step.Y,goal.X,goal.Y)<.000001){u.Order=UnitOrder.Hold;u.Status="Standplatz erreicht";}
            return true;
        }
    }
}
