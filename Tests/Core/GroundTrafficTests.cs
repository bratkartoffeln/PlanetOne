using System;
using System.Collections.Generic;
using System.Reflection;
using PlanetOne.Core;

internal static class GroundTrafficTests
{
    public static void Register(Action<string,Action> run)
    {
        run("Attack moves to firing range even when the enemy's adjacent cells are inaccessible",AttackApproach);
        run("Long free movement follows a world-space straight line at bounded speed",StraightMovement);
        run("A tank rounds a parked vehicle with continuous heading and resumes a saved bend",RoundedDetour);
        run("Changing destination and holding first center the unit and preserve saved continuation",RecenterOrders);
        run("Tanks pass a one-hex gap horizontally vertically and diagonally",GapDirections);
        run("A group reserves reachable visible fields before travelling and occupies those same fields",GroupFields);
        run("Movement orders and saves accept packed placement IDs on every icosahedral face",PackedFieldOrders);
        run("Tank orders traverse the real gate, wait behind a sealed wall and resume after opening",FortifiedField);
        run("Tank formations and four infantry use the gate both ways and occupy their assigned stands",GateExit);
        run("A sealed barracks retains its paid recruit until a wall opening clears the actual exit",BarracksExit);
        run("A free visible field remains drivable between two parked tanks along all three axes",FieldPassages);
        run("A delivery bypasses a parked tank and reaches a real building berth",()=>FreeCourseMeeting(0,true));
        run("Free-course freight passes with clear shoulders, a building and a one-lane wall opening",()=>{for(int sides=0;sides<=2;sides++)FreeCourseMeeting(sides);});
        run("Offset couriers recover a tight curved meeting without overlapping and release a waiting factory recruit",CurvedMeetingAndFactoryExit);
        run("Nine units settle on separate destination hexes",LargeGroup);
        run("Diagonal passage follows the shared edge between parked tanks",DiagonalPassage);
        run("Adjacent hexes accommodate two tanks without moving the parked tank",AdjacentTanks);
        run("An open detour leaves a stationary vehicle at its original position",StationaryDetour);
        run("A mid-edge mover returns to a free route instead of displacing a newly parked tank",MidEdgeDetour);
        run("Coincident deliveries advance independently and survive save and load",SharedCourierPath);
        run("Couriers clear a fork after an interrupted passing maneuver",ForkEncounter);
        run("Opposing road couriers use separate lanes without give-way maneuvers",TwoLanes);
        run("Ground crossing and opposing orders keep physical bodies and tick sweeps separate",Crossing);
        run("A surrounded friendly mover opens a cooperative gap without deleting orders",Surrounded);
        run("A sealed hostile bottleneck waits without moving the blocker",SealedEnemy);
        run("A completely full friendly corridor keeps orders and waits honestly",SealedFriendly);
        run("Intersecting active give-way intentions replan from actual positions",ActiveYieldCrossing);
        run("A newly blocked give-way destination replans without losing its order",ChangedYieldTerrain);
        run("A stationary service order makes room and retains its original target",ServicingBlocker);
        run("Docked couriers resume after loading an old mutual wait",DockedYieldCycle);
        run("A courier leaves its passing dock when the requester starts stationary service",DockedServiceRequester);
        run("Saving during a real give-way maneuver preserves exact continuation",YieldSave);
        run("A group reaches distinct legal places around one shared destination",GroupArrival);
        run("A curved courier reroute preserves its actual world position and saved continuation",CurveReroute);
        run("Couriers and construction vehicles share real collision-free surface traffic",Couriers);
        run("Occupied recruitment exits retain paid production until a legal place is free",Recruitment);
        run("Occupied transport exits retain the actual embarked troop until a legal place is free",Unloading);
    }
    private static void Check(bool value,string message){if(!value)throw new Exception(message);}
    internal static void BarracksExit()
    {
        var sim=Fixture();var p=sim.FindPlanet(1);var grid=GeodesicGrid.ForPlacement(p);
        int field=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(22,18)));
        BuildingState Place(int id,BuildingKind kind)
        {
            var site=SurfaceSite.Snap(p,grid.Center(id),0,out var cell);
            var b=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=p.Id,OwnerId=1,X=cell.X,Y=cell.Y,Site=site,
                Kind=kind,Built=true,Health=Definitions.BuildingHealth(kind)};
            p.Buildings.Add(b);return b;
        }
        var hall=Place(field,BuildingKind.Barracks);var walls=new List<BuildingState>();
        for(int i=0;i<grid.Degree(field);i++)walls.Add(Place(grid.Neighbor(field,i),BuildingKind.Wall));
        hall.RecruitKind=(int)UnitKind.Infantry;hall.RecruitPaid=true;hall.RecruitProgress=Definitions.Get(UnitKind.Infantry).Seconds;
        hall.Operational=true;
        var tick=typeof(GameSimulation).GetMethod("TickRecruitment",BindingFlags.NonPublic|BindingFlags.Instance);
        tick.Invoke(sim,new object[]{p,hall});
        Check(p.Units.Count==0 && hall.RecruitPaid && hall.Status.Contains("blockiert"),"A recruit walked through a sealed wall");
        var center=SurfaceSite.Position(hall.X,hall.Y,hall.Site);
        var aim=new SurfaceSite.Footprint(p,hall.Kind,hall.X,hall.Y,hall.Site).Offset(.48,0);
        walls.Sort((a,b)=>CourierCourse.Normal(p,SurfaceSite.Position(a.X,a.Y,a.Site)).SquaredDistance(aim)
            .CompareTo(CourierCourse.Normal(p,SurfaceSite.Position(b.X,b.Y,b.Site)).SquaredDistance(aim)));
        walls[0].Destroyed=true;walls[0].Health=0;
        tick.Invoke(sim,new object[]{p,hall});
        Check(p.Units.Count==1 && p.Units[0].DepartureBuilding==hall.Id && !hall.RecruitPaid,"Opening the exit did not release the paid recruit");
        var foot=p.Units[0];var end=GameSimulation.GroundUnitPosition(foot);
        p.Buildings.Remove(hall);var obstacles=GameSimulation.CourierFootprints(p);
        var previous=CourierCourse.Normal(p,center);
        for(int i=0;i<=24;i++)
        {
            var point=GameSimulation.BarracksDeparturePosition(p,hall,end,i/24.0);
            var n=CourierCourse.Normal(p,point);
            Check(obstacles.Clear(previous,n,GameSimulation.GroundUnitRadius(foot.Kind)),"Departure animation intersects a wall");
            previous=n;
        }
    }
    internal static void GroupFields()
    {
        var sim=Fixture();var p=sim.FindPlanet(1);
        var grid=GeodesicGrid.ForPlacement(p);
        int target=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(22,18)));
        var stationary=Add(sim,22,18);
        GameSimulation.SetGroundUnitPosition(stationary,PlanetGeography.SurfacePoint(p,grid.Center(target)));
        var ids=new List<long>();
        for(int i=0;i<6;i++)ids.Add(Add(sim,16+i%2,16+i/2*2).Id);
        var orders=sim.PlanGroupMove(p,1,ids,target);var fields=new HashSet<int>();
        Check(orders.Count==ids.Count,"Missing accessible group destinations");
        foreach(var c in orders)
        {
            Check(c.GroundField.HasValue && c.GroundField!=target && fields.Add(c.GroundField.Value),"Occupied or duplicate group destination");
            c.Id=sim.NextCommandId();Check(sim.Enqueue(c),"Rejected preplanned move");
        }
        sim.Step(10);
        sim=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));p=sim.FindPlanet(1);
        for(int i=0;i<650 && p.Units.Exists(u=>ids.Contains(u.Id) && u.Order!=UnitOrder.Hold);i++)sim.Step();
        foreach(var c in orders)
        {
            var u=p.Units.Find(v=>v.Id==c.ActorId);
            Check(u.GroundField==c.GroundField && u.Order==UnitOrder.Hold &&
                CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(u),PlanetGeography.SurfacePoint(p,grid.Center(c.GroundField.Value)))<.0001,
                "Unit "+u.Id+" missed reserved field "+c.GroundField+" at "+u.X+"/"+u.Y+" "+u.Status);
        }
        SaveCodec.Validate(sim.State);
    }

    private static void PackedFieldOrders()
    {
        var sim=MilitaryFixture.Create();var p=sim.FindPlanet(1);
        var grid=GeodesicGrid.ForPlacement(p);
        var unit=p.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Tank);
        int target=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(8,2)));
        Check(target>=grid.Count && grid.Contains(target) && !grid.Contains(-1) && !grid.Contains(int.MaxValue),"Sparse placement ID domain");
        var orders=sim.PlanGroupMove(p,1,new[]{unit.Id},target);
        Check(orders.Count==1 && orders[0].GroundField==target,"A reachable destination on a higher-numbered face was rejected");
        sim.State.Paused=false;orders[0].Id=sim.NextCommandId();sim.Enqueue(orders[0]);sim.Step();
        var copy=SaveCodec.FromJson(SaveCodec.ToJson(sim.State));
        Check(copy.Planets.Find(v=>v.Id==p.Id).Units.Find(u=>u.Id==unit.Id).GroundField==target,"Lost packed destination when saving");
        for(int face=0;face<20;face++)
        {
            int stride=grid.Frequency+1;
            int interior=(face*stride+1)*stride+1;
            Check(grid.Contains(interior) && !grid.Contains((face*stride+grid.Frequency)*stride+1),"Incorrect field domain on face "+face);
        }
    }

    internal static void FortifiedField()
    {
        var sim=Fixture();var p=sim.FindPlanet(1);
        var grid=GeodesicGrid.ForPlacement(p);
        int target=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(22,18)));
        SimPoint Point(int id)=>PlanetGeography.SurfacePoint(p,grid.Center(id));
        BuildingState gate=null;int gateField=grid.Neighbor(target,0);
        for(int i=0;i<grid.Degree(target);i++)
        {
            int id=grid.Neighbor(target,i);var site=SurfaceSite.Snap(p,grid.Center(id),0,out var cell);
            var wall=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=p.Id,OwnerId=1,X=cell.X,Y=cell.Y,Site=site,
                Kind=BuildingKind.Wall,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Wall)};
            p.Buildings.Add(wall);if(id==gateField)gate=wall;
        }
        var outward=grid.Center(gateField);var center=grid.Center(target);
        var outside=GeodesicGrid.Unit(4*outward.X-3*center.X,4*outward.Y-3*center.Y,4*outward.Z-3*center.Z);
        int start=grid.Nearest(outside);var where=SurfaceSite.Cell(p,grid.Center(start));
        var tank=Add(sim,where.X,where.Y);GameSimulation.SetGroundUnitPosition(tank,Point(start));
        var orders=sim.PlanGroupMove(p,1,new[]{tank.Id},target);
        Check(orders.Count==1 && orders[0].GroundField==target,"The interior formation field must remain the destination");
        orders[0].Id=sim.NextCommandId();sim.Enqueue(orders[0]);sim.Step(130);
        Check(tank.Order==UnitOrder.Move && CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(tank),Point(start))<.001,
            "The tank crossed a sealed wall");
        gate.Kind=BuildingKind.Gate;gate.Health=Definitions.BuildingHealth(gate.Kind);
        double radius=PlanetGrid.SurfaceRadius(p);bool crossed=false,saved=false;
        for(int tick=0;tick<240 && tank.Order==UnitOrder.Move;tick++)
        {
            var prior=CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(tank));sim.Step();
            var pos=CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(tank));
            Check(GameSimulation.CourierFootprints(p).Clear(prior,pos,GameSimulation.GroundUnitRadius(tank.Kind)-.0001),"Tank hull crossed a wall or post");
            crossed|=radius*Math.Sqrt(pos.SquaredDistance(grid.Center(gateField)))<.36;
            if(!saved && tank.FieldCourse!=null)
            {
                long id=tank.Id;sim=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
                p=sim.FindPlanet(1);tank=p.Units.Find(u=>u.Id==id);saved=true;
            }
        }
        Check(saved && crossed && tank.Order==UnitOrder.Hold && CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(tank),Point(target))<.001,
            "The reserved inner field was not reached through the reopened gate");

        // Reuse the gate network in the opposite direction. A parked tank can
        // close the only exit without changing the colony's building topology.
        var parked=Add(sim,gate.X,gate.Y);
        GameSimulation.SetGroundUnitPosition(parked,Point(gateField));
        var exit=sim.PlanGroupMove(p,1,new[]{tank.Id},start)[0];
        exit.Id=sim.NextCommandId();sim.Enqueue(exit);sim.Step(130);
        Check(tank.Order==UnitOrder.Move && grid.Nearest(CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(tank)))==target,
            "Cached gate connection allowed passage through a parked vehicle");
        p.Units.Remove(parked);sim.Step(240);
        Check(tank.Order==UnitOrder.Hold && CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(tank),Point(start))<.001,
            "Temporary occupancy permanently closed the cached gate connection");
    }

    internal static void GateExit()
    {
        var sim=Fixture();var p=sim.FindPlanet(1);var grid=GeodesicGrid.ForPlacement(p);
        int center=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(22,18)));
        var inner=new HashSet<int>{center};
        for(int i=0;i<grid.Degree(center);i++)inner.Add(grid.Neighbor(center,i));
        var perimeter=new SortedSet<int>();
        foreach(int id in inner)
            for(int i=0;i<grid.Degree(id);i++)if(!inner.Contains(grid.Neighbor(id,i)))perimeter.Add(grid.Neighbor(id,i));
        int opening=-1;BuildingState gate=null;
        foreach(int id in perimeter)
        {
            int inward=0;
            for(int i=0;i<grid.Degree(id);i++)if(inner.Contains(grid.Neighbor(id,i)))inward++;
            var site=SurfaceSite.Snap(p,grid.Center(id),0,out var cell);
            var wall=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=p.Id,OwnerId=1,X=cell.X,Y=cell.Y,Site=site,
                Kind=BuildingKind.Wall,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Wall)};
            p.Buildings.Add(wall);
            if(opening<0 && inward==2){opening=id;gate=wall;}
        }
        var start=grid.Center(center);var portal=grid.Center(opening);
        var behind=GeodesicGrid.Unit(4*start.X-3*portal.X,4*start.Y-3*portal.Y,4*start.Z-3*portal.Z);
        int outside=grid.Nearest(behind);var at=SurfaceSite.Cell(p,start);
        var unit=Add(sim,at.X,at.Y);GameSimulation.SetGroundUnitPosition(unit,PlanetGeography.SurfacePoint(p,start));
        GlobeDirection Position()=>CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(unit));
        void Order(int field)
        {
            var order=sim.PlanGroupMove(p,1,new[]{unit.Id},field)[0];
            order.Id=sim.NextCommandId();sim.Enqueue(order);
        }
        Order(outside);sim.Step();
        int innerField=grid.Neighbor(center,0);
        Order(innerField);sim.Step(60);
        Check(unit.Order==UnitOrder.Hold && unit.GroundField==innerField && Position().SquaredDistance(grid.Center(innerField))<1e-14,
            "The superseded exit search displaced a new indoor order");
        Order(center);sim.Step(60);
        Order(outside);
        sim.Step(200);
        Check(Position().SquaredDistance(start)<1e-14 && unit.Order==UnitOrder.Move,"Sealed interior released a speculative first leg");
        gate.Kind=BuildingKind.Gate;gate.Health=Definitions.BuildingHealth(gate.Kind);
        var walls=GameSimulation.CourierFootprints(p);double radius=PlanetGrid.SurfaceRadius(p);
        bool departed=false,crossed=false;
        for(int i=0;i<400 && unit.Order==UnitOrder.Move;i++)
        {
            var prior=Position();sim.Step();var next=Position();
            if(!departed && start.SquaredDistance(next)>1e-14)
            {
                Check(next.SquaredDistance(portal)<start.SquaredDistance(portal),"Tank started toward the far wall before finding its exit");
                departed=true;
            }
            Check(walls.Clear(prior,next,GameSimulation.GroundUnitRadius(unit.Kind)-.0001),"Outbound tank crossed wall or gate post");
            crossed|=radius*Math.Sqrt(next.SquaredDistance(portal))<.42;
        }
        Check(departed && crossed && unit.Order==UnitOrder.Hold && unit.GroundField==outside &&
            radius*Math.Sqrt(Position().SquaredDistance(grid.Center(outside)))<.001,"Tank did not leave through the gate and reach the exterior goal");

        // Stage a formation inside the same enclosure. Its guide can be lost
        // mid-move; the survivors still own their clearance and destination slots.
        var group=new List<UnitState>();
        foreach(int field in new[]{center,grid.Neighbor(center,0),grid.Neighbor(center,3)})
        {
            var n=grid.Center(field);var cell=SurfaceSite.Cell(p,n);
            var member=Add(sim,cell.X,cell.Y);
            GameSimulation.SetGroundUnitPosition(member,PlanetGeography.SurfacePoint(p,n));
            group.Add(member);
        }
        var orders=sim.PlanGroupMove(p,1,group.ConvertAll(u=>u.Id),outside);
        Check(orders.Count==group.Count,"Missing exterior formation destination");
        var slots=new Dictionary<long,int>();
        foreach(var c in orders){slots.Add(c.ActorId,c.GroundField.Value);c.Id=sim.NextCommandId();sim.Enqueue(c);}
        Check(new HashSet<int>(slots.Values).Count==group.Count,"Group members claimed the same field");
        for(int tick=0;tick<150 && !group.TrueForAll(u=>u.Formation?.Course!=null && u.FieldCourse!=null);tick++)sim.Step();
        var shared=group[0].Formation;
        Check(shared?.Course!=null && shared.Guide!=null && group.TrueForAll(u=>u.Formation==shared),
            "The group did not obtain a shared route");
        bool commonLeg=false;
        foreach(var member in group)
            if(member!=shared.Guide && member.FieldCourse!=null)
                for(int i=1;i<shared.Course.Count;i++)commonLeg|=member.FieldCourse.Contains(shared.Course[i]);
        Check(commonLeg,"Followers did not reuse a waypoint of the common corridor");
        shared.Guide.Destroyed=true;shared.Guide.Health=0;
        var survivors=group.FindAll(u=>!u.Destroyed);
        var usedGate=new HashSet<long>();
        for(int t=0;t<600 && !survivors.TrueForAll(u=>u.Order==UnitOrder.Hold);t++)
        {
            var prior=survivors.ConvertAll(u=>CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(u)));sim.Step();
            for(int i=0;i<survivors.Count;i++)
            {
                var member=survivors[i];var n=CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(member));
                Check(walls.Clear(prior[i],n,GameSimulation.GroundUnitRadius(member.Kind)-.0001),"A group member crossed the closed wall");
                if(radius*Math.Sqrt(n.SquaredDistance(portal))<.42)usedGate.Add(member.Id);
            }
        }
        Check(usedGate.Count==survivors.Count && survivors.TrueForAll(u=>u.Order==UnitOrder.Hold && u.GroundField==slots[u.Id] &&
            grid.Nearest(CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(u)))==slots[u.Id]),
            "Losing the guide stranded a follower or changed its destination");
        p.Units.Clear();
        var infantry=new List<UnitState>();
        foreach(int field in new[]{center,grid.Neighbor(center,0),grid.Neighbor(center,2),grid.Neighbor(center,4)})
        {
            var n=grid.Center(field);var cell=SurfaceSite.Cell(p,n);
            var foot=Add(sim,cell.X,cell.Y,1,infantry.Count%2==0?UnitKind.Infantry:UnitKind.AntiTank);
            GameSimulation.SetGroundUnitPosition(foot,PlanetGeography.SurfacePoint(p,n));infantry.Add(foot);
        }
        foreach(int field in new[]{outside,center})
        {
            var moves=sim.PlanGroupMove(p,1,infantry.ConvertAll(u=>u.Id),field);
            Check(moves.Count==4 && moves.FindAll(c=>c.GroundField==field).Count==3,"Infantry field capacity");
            usedGate.Clear();
            foreach(var c in moves){c.Id=sim.NextCommandId();sim.Enqueue(c);}
            for(int t=0;t<1000;t++)
            {
                var previous=infantry.ConvertAll(u=>CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(u)));sim.Step();
                for(int i=0;i<infantry.Count;i++)
                {
                    var member=infantry[i];var n=CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(member));
                    Check(walls.Clear(previous[i],n,GameSimulation.GroundUnitRadius(member.Kind)-.0001),"Infantry crossed a wall");
                    if(radius*Math.Sqrt(n.SquaredDistance(portal))<.42)usedGate.Add(member.Id);
                }
                if(infantry.TrueForAll(u=>u.Order==UnitOrder.Hold))break;
            }
            Check(usedGate.Count==4 && infantry.TrueForAll(u=>u.Order==UnitOrder.Hold &&
                grid.Nearest(CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(u)))==u.GroundField),
                "Infantry failed to clear the gate together / "+string.Join(", ",infantry.ConvertAll(u=>u.Id+" "+u.Status)));
            foreach(var a in infantry)foreach(var b in infantry)if(a.Id<b.Id)
                Check(CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(a),GameSimulation.GroundUnitPosition(b))>.43,"Infantry stands overlap");
        }
    }

    internal static void FieldPassages()
    {
        for(int axis=0;axis<3;axis++)
        {
            var sim=Fixture();var p=sim.FindPlanet(1);var grid=GeodesicGrid.ForPlacement(p);
            int center=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(22,18)));
            var remaining=new List<int>();
            for(int i=0;i<grid.Degree(center);i++)remaining.Add(grid.Neighbor(center,i));
            Check(remaining.Count==6,"Test passage requires a hexagonal field");
            var first=new List<int>();var second=new List<int>();
            while(remaining.Count>0)
            {
                int field=remaining[0];remaining.RemoveAt(0);first.Add(field);
                remaining.Sort((a,b)=>grid.Center(b).SquaredDistance(grid.Center(field)).CompareTo(grid.Center(a).SquaredDistance(grid.Center(field))));
                second.Add(remaining[0]);remaining.RemoveAt(0);
            }
            SimPoint Point(int field)=>PlanetGeography.SurfacePoint(p,grid.Center(field));
            UnitState Park(int field)
            {
                var cell=SurfaceSite.Cell(p,grid.Center(field));var unit=Add(sim,cell.X,cell.Y);
                GameSimulation.SetGroundUnitPosition(unit,Point(field));return unit;
            }
            var left=Park(first[axis]);var right=Park(second[axis]);
            int cross=(axis+1)%3,goal=second[cross];var mover=Park(first[cross]);
            var orders=sim.PlanGroupMove(p,1,new[]{mover.Id},goal);
            Check(orders.Count==1 && orders[0].GroundField==goal,"Free passage destination was displaced");
            orders[0].Id=sim.NextCommandId();sim.Enqueue(orders[0]);
            bool crossed=false;
            for(int tick=0;tick<90;tick++)
            {
                sim.Step();
                crossed|=grid.Nearest(CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(mover)))==center;
                if(mover.Order==UnitOrder.Hold)break;
            }
            Check(crossed && mover.Order==UnitOrder.Hold && CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(mover),Point(goal))<.0001 &&
                CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(left),Point(first[axis]))<.0001 &&
                CourierCourse.Distance(p,GameSimulation.GroundUnitPosition(right),Point(second[axis]))<.0001,"Blocked one-field passage on axis "+axis);
        }
    }

    internal static void FreeCourseMeeting(int shoulders,bool parkedTank=false)
    {
        var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);
        p.Buildings.Clear();p.Shipments.Clear();p.Units.Clear();
        var axis=new SurfaceSite.Footprint(p,BuildingKind.Warehouse,20,16,null);
        SimPoint Point(double along,double side)=>PlanetGeography.SurfacePoint(p,axis.Offset(along,side));
        BuildingState Place(BuildingKind kind,double along,double side)
        {
            var q=Point(along,side);var cell=HexGrid.FromWorld(q.X,q.Y);var c=HexGrid.ToWorld(cell.X,cell.Y);
            var building=new BuildingState{Id=sim.State.NextEntityId++,Kind=kind,Built=true,X=cell.X,Y=cell.Y,
                Site=new SurfaceSite{OffsetX=q.X-c.X,OffsetZ=q.Y-c.Y}};
            p.Buildings.Add(building);return building;
        }
        var left=Place(BuildingKind.Warehouse,-5,0);var right=Place(BuildingKind.Warehouse,5,0);
        if(shoulders>=1)Place(BuildingKind.Workshop,0,.70);
        if(shoulders>=2)Place(BuildingKind.Wall,0,-.47);
        ShipmentState Add(BuildingState source,BuildingState target,double sign)
        {
            var t=new ShipmentState(p){Id=sim.State.NextEntityId++,SourceId=source.Id,TargetId=target.Id,Phase=ShipmentPhase.InTransit,
                Traffic=new GroundTrafficState(),Path=new List<GridCell>{new GridCell(source.X,source.Y),new GridCell(target.X,target.Y)}};
            t.Course=new CourierCourse{EdgeBerths=true,Points=new[]{Point(-4*sign,0),Point(4*sign,0)}};
            t.SampledPath=t.Path;t.SampledStart=t.Path[0];p.Shipments.Add(t);return t;
        }
        var move=typeof(GameSimulation).GetMethod("MoveShipment",BindingFlags.NonPublic|BindingFlags.Instance);
        var walls=GameSimulation.CourierFootprints(p);
        var a=Add(left,right,1);
        if(parkedTank)
        {
            var grid=GeodesicGrid.ForPlacement(p);
            var start=Point(0,0);
            int field=grid.Nearest(CourierCourse.Normal(p,start));
            var tank=GroundTrafficTests.Add(sim,20,16);tank.GroundField=field;
            GameSimulation.SetGroundUnitPosition(tank,start);
            for(int i=0;i<200 && a.DistanceTravelled<GameSimulation.ShipmentArrivalDistance(a)-1e-8;i++)
            {
                var previous=GameSimulation.CourierDisplayPosition(a);
                sim.State.Tick++;move.Invoke(sim,new object[]{p,a});
                var current=GameSimulation.CourierDisplayPosition(a);
                Check(CourierCourse.Distance(p,previous,current)<=Definitions.CourierSpeed*Definitions.TickSeconds+.001,
                    "Courier jumped while switching to the detour");
                Check(CourierCourse.Distance(p,start,current)>=GameSimulation.GroundCourierRadius(a)+GameSimulation.GroundUnitRadius(tank.Kind)-.001,
                    "Courier crossed the parked hull");
                Check(tank.Traffic?.Yielding!=true,"Parked tank displaced despite an open detour");
            }
            Check(a.DistanceTravelled>=GameSimulation.ShipmentArrivalDistance(a)-1e-8 &&
                CourierCourse.Distance(p,GameSimulation.CourierDisplayPosition(a),Point(5,0))<1.2,"Courier failed to reach its building");
            return;
        }
        var b=Add(right,left,-1);
        var prevA=GameSimulation.CourierDisplayPosition(a);var prevB=GameSimulation.CourierDisplayPosition(b);
        double min=10,maxA=0,maxB=0;
        for(int tick=0;tick<150 && (a.DistanceTravelled<.99999 || b.DistanceTravelled<.99999);tick++)
        {
            sim.State.Tick++;move.Invoke(sim,new object[]{p,a});move.Invoke(sim,new object[]{p,b});
            var pa=GameSimulation.CourierDisplayPosition(a);var pb=GameSimulation.CourierDisplayPosition(b);
            var na=CourierCourse.Normal(p,pa);var nb=CourierCourse.Normal(p,pb);
            Check(walls.Clear(CourierCourse.Normal(p,prevA),na,.239) && walls.Clear(CourierCourse.Normal(p,prevB),nb,.239),"Passing hull intersects scenery");
            for(int j=0;j<=8;j++)
            {
                double t=j/8.0;
                var qa=PlanetGrid.SurfaceLerp(p,prevA,pa,t);var qb=PlanetGrid.SurfaceLerp(p,prevB,pb,t);
                min=Math.Min(min,CourierCourse.Distance(p,qa,qb));
            }
            maxA=Math.Max(maxA,a.PassingOffset);maxB=Math.Max(maxB,b.PassingOffset);
            prevA=pa;prevB=pb;
        }
        Check(a.DistanceTravelled>=.99999 && b.DistanceTravelled>=.99999 && a.PassingOffset<.00001 && b.PassingOffset<.00001 &&
            min>=.478 && (shoulders>0 || maxA>.20 && maxB>.20),"Passing scenario "+shoulders+" gap="+min+" arrivals="+a.DistanceTravelled+"/"+b.DistanceTravelled+" shoulders="+maxA+"/"+maxB);
    }

    private static void CurvedMeetingAndFactoryExit()
    {
        var sim=GameSimulation.CreateSolarTestMap(251126);var p=sim.FindPlanet(1);
        p.Buildings.Clear();p.Shipments.Clear();p.Units.Clear();
        Array.Clear(p.Terrain,0,p.Terrain.Length);
        BuildingState Place(BuildingKind kind,int x,int y,double dx,double dz,bool automatic=false)
        {
            var b=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=p.Id,OwnerId=1,Kind=kind,X=x,Y=y,Built=true,
                Health=Definitions.BuildingHealth(kind),Site=new SurfaceSite{OffsetX=dx,OffsetZ=dz,AutomaticApproach=automatic}};
            p.Buildings.Add(b);return b;
        }
        // A short, curved corridor between closely spaced foundations.
        var hq=Place(BuildingKind.Headquarters,19,13,-.017031758029407484,.45380229419977525,true);
        Place(BuildingKind.SolarPlant,19,14,-.27468052770127827,.32448579521235921);
        Place(BuildingKind.Farm,18,14,-.015265984766095642,-.24888625161068312);
        Place(BuildingKind.Housing,17,13,.31720161028854577,.15869805407288951);
        Place(BuildingKind.Workshop,19,15,.34054260988821383,-.33803645038917729);
        var lab=Place(BuildingKind.Laboratory,17,13,-.0733581387461868,.516546782288037);
        var points=new[]{
            new SimPoint(19.100843822110168,11.644501354865078),new SimPoint(18.506212214611274,11.72368929078177),
            new SimPoint(18.426752015930163,11.730562439144114),new SimPoint(18.342826012905302,11.730587464086703),
            new SimPoint(18.254410355926446,11.723758315067771),new SimPoint(18.161488434620352,11.710074844203007),
            new SimPoint(18.064050950646777,11.689542863980918),new SimPoint(17.962095953736988,11.662174173386392),
            new SimPoint(17.618920967751603,11.560923240599067),new SimPoint(17.592257110233451,11.554151581124103),
            new SimPoint(17.571486352994217,11.551288243910408),new SimPoint(17.556610664483088,11.552332933935013),
            new SimPoint(17.547633266885871,11.557286967893718),new SimPoint(17.544558643926266,11.566153281029587),
            new SimPoint(17.547392551437248,11.578936436331286),new SimPoint(17.571492174808682,11.64009857883422)};
        var outbound=new CourierCourse{Points=points,EdgeBerths=true};
        ShipmentState Trip(bool returning,CourierCourse course,double distance,double lane)
        {
            var t=new ShipmentState(p){Id=sim.State.NextEntityId++,SourceId=hq.Id,TargetId=lab.Id,HomeId=hq.Id,
                Phase=returning?ShipmentPhase.Returning:ShipmentPhase.InTransit,DistanceTravelled=distance,PassingOffset=lane,
                Traffic=new GroundTrafficState(),Path=new List<GridCell>{new GridCell(19,13),new GridCell(18,13),new GridCell(17,13)}};
            if(returning)t.Path.Reverse();
            t.Course=course;t.SampledPath=t.Path;t.SampledStart=t.Path[0];p.Shipments.Add(t);return t;
        }
        var inbound=Trip(true,outbound.Reversed(),.1802625392457668,.39);
        var delivering=Trip(false,outbound,1.0815752354745987,.23505990827297638);
        delivering.YieldingToCourier=inbound.Id;
        var factory=Place(BuildingKind.VehicleFactory,21,16,-.18123559552545387,-.10391446509200897);
        var parkedA=Add(sim,22,16,1,UnitKind.Artillery);var parkedB=Add(sim,21,17,1,UnitKind.AntiAir);
        factory.RecruitKind=(int)UnitKind.AntiAir;factory.RecruitPaid=true;
        factory.RecruitProgress=Definitions.Get(UnitKind.AntiAir).Seconds;factory.Operational=true;
        var recruit=typeof(GameSimulation).GetMethod("TickRecruitment",BindingFlags.NonPublic|BindingFlags.Instance);
        recruit.Invoke(sim,new object[]{p,factory});
        Check(p.Units.Count==3 && p.Units[2].GroundField.HasValue && p.Units[2].DepartureBuilding==factory.Id &&
            factory.RecruitKind==-1 && parkedA.X==22 && parkedB.Y==17,"Two nearby units blocked the free geodesic exit");
        var move=typeof(GameSimulation).GetMethod("MoveShipment",BindingFlags.NonPublic|BindingFlags.Instance);
        for(int tick=0;tick<200 && p.Shipments.Count>0;tick++)
        {
            sim.State.Tick++;
            foreach(var trip in p.Shipments.ToArray())
            {
                var previous=GameSimulation.CourierDisplayPosition(trip);
                move.Invoke(sim,new object[]{p,trip});
                var current=GameSimulation.CourierDisplayPosition(trip);
                Check(CourierCourse.Distance(p,previous,current)<=Definitions.CourierSpeed*Definitions.TickSeconds+.001,
                    "Recovery moved a courier beyond its physical speed");
                if(trip.DistanceTravelled>=GameSimulation.ShipmentArrivalDistance(trip)-1e-8 && trip.PassingOffset<.00001)
                    p.Shipments.Remove(trip);
                else foreach(var other in p.Shipments)
                    if(other!=trip)
                        Check(CourierCourse.Distance(p,current,GameSimulation.CourierDisplayPosition(other))>=.479,
                            "Passing couriers overlapped after recovery");
            }
        }
        Check(p.Shipments.Count==0,"Curved meeting left a vehicle waiting indefinitely");
    }

    private static void LargeGroup()
    {
        var sim=Fixture();
        var units=new List<UnitState>();
        for(int row=0;row<3;row++) for(int col=0;col<3;col++)
            units.Add(Add(sim,16+col*2,16+row*2));
        foreach(var unit in units) Move(sim,unit,24,22);
        for(int tick=0;tick<600;tick++)
        {
            StepSafe(sim);
            if(units.TrueForAll(u=>u.Order==UnitOrder.Hold)) break;
        }
        var slots=new HashSet<int>();
        foreach(var unit in units)
            Check(unit.Order==UnitOrder.Hold && unit.X==unit.GoalX && unit.Y==unit.GoalY &&
                HexGrid.Steps(unit.GoalX,unit.GoalY,24,22)<=2 && slots.Add(unit.GoalY*100+unit.GoalX),"Formation failed to settle: "+unit.Id+" at "+unit.X+","+unit.Y+" goal "+unit.GoalX+","+unit.GoalY+" "+unit.Order+" "+unit.Status);
    }

    private static void GapDirections()
    {
        foreach(var points in new[]{new[]{18,20,22,20,20,19,20,21},new[]{20,18,20,22,19,20,21,20},new[]{19,18,21,22,19,20,21,20}})
        {
            var sim=Fixture();
            var mover=Add(sim,points[0],points[1]);
            var left=Add(sim,points[4],points[5]);
            var right=Add(sim,points[6],points[7]);
            var start=GameSimulation.GroundUnitPosition(mover);
            var end=HexGrid.ToWorld(points[2],points[3]);
            Move(sim,mover,points[2],points[3]);
            for(int tick=0;tick<160;tick++)
            {
                StepSafe(sim);
                Check(GameSimulation.GroundPointSegmentDistance(GameSimulation.GroundUnitPosition(mover),start,end)<.000001,"Detour through one-hex gap");
                Check(left.X==points[4] && left.Y==points[5] && right.X==points[6] && right.Y==points[7],"Parked unit moved");
            }
            Check(mover.X==points[2] && mover.Y==points[3],"Did not pass the gap");
        }
    }
    private static void DiagonalPassage()
    {
        var sim = Fixture();
        var first = Add(sim,21,20);
        var second = Add(sim,21,21);
        var mover = Add(sim,20,21);
        var start = GameSimulation.GroundUnitPosition(mover);
        var end = HexGrid.ToWorld(22,20);
        Move(sim,mover,22,20);
        for (int tick=0; tick<160; tick++)
        {
            StepSafe(sim);
            Check(GameSimulation.GroundPointSegmentDistance(GameSimulation.GroundUnitPosition(mover),start,end)<.000001,"Detour at shared hex edge");
            Check(first.X==21 && first.Y==20 && second.X==21 && second.Y==21,"Parked tank displaced");
        }
        Check(mover.X==22 && mover.Y==20,"Diagonal passage did not finish");
    }
    private static void StraightMovement()
    {
        var sim=Fixture();var u=Add(sim,18,18);Move(sim,u,25,24);
        var start=GameSimulation.GroundUnitPosition(u);var end=HexGrid.ToWorld(25,24);var previous=start;
        for(int i=0;i<500;i++)
        {
            StepSafe(sim);var at=GameSimulation.GroundUnitPosition(u);
            Check(GameSimulation.GroundPointSegmentDistance(at,start,end)<.000001,"Free route zigzags between hex centers");
            Check(Separation(previous,at)<=Definitions.Get(u.Kind).Speed*Definitions.TickSeconds+.000001,"Shortcut changed speed or teleported");previous=at;
            if(i%20==0)SaveCodec.Validate(sim.State);
        }
        Check(u.Order==UnitOrder.Hold&&Separation(previous,end)<.000001,"Straight route did not finish");
    }
    private static void RecenterOrders()
    {
        foreach(bool hold in new[]{false,true})
        {
            var sim=Fixture();var u=Add(sim,18,18);Move(sim,u,25,24);StepSafe(sim);StepSafe(sim);
            var cell=HexGrid.CellAt(u.X,u.Y);var center=HexGrid.ToWorld(cell.X,cell.Y);var from=GameSimulation.GroundUnitPosition(u);
            sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),PlanetId=1,ActorId=u.Id,Kind=hold?CommandKind.HoldPosition:CommandKind.MoveUnit,X=26,Y=18});
            StepSafe(sim);Check(GameSimulation.GroundPointSegmentDistance(GameSimulation.GroundUnitPosition(u),from,center)<.000001,"New order skipped recentering");
            var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
            bool centered=Separation(GameSimulation.GroundUnitPosition(u),center)<.000001;
            for(int i=0;i<500;i++){StepSafe(sim);StepSafe(restored);centered|=Separation(GameSimulation.GroundUnitPosition(u),center)<.000001;}
            Check(centered&&!u.RecenterToCell&&u.Order==UnitOrder.Hold,"Recenter or final arrival did not finish");
            Check(hold?Separation(GameSimulation.GroundUnitPosition(u),center)<.000001:HexGrid.Distance(u.X,u.Y,26,18)<.000001,"Wrong final destination after recentering");
            Check(SaveCodec.ToJson(sim.State)==SaveCodec.ToJson(restored.State),"Saved recentering diverged");
        }
        var blocked=Fixture();var mover=Add(blocked,18,18);Move(blocked,mover,25,24);StepSafe(blocked);StepSafe(blocked);
        var current=HexGrid.CellAt(mover.X,mover.Y);blocked.FindPlanet(1).Terrain[24*blocked.FindPlanet(1).Width+25]=1;
        for(int i=0;i<40;i++)StepSafe(blocked);
        Check(mover.X==current.X&&mover.Y==current.Y,"A newly blocked waypoint left the vehicle between cells");
        blocked.FindPlanet(1).Terrain[24*blocked.FindPlanet(1).Width+25]=0;
        for(int i=0;i<500;i++)StepSafe(blocked);
        Check(mover.X==25&&mover.Y==24&&mover.Order==UnitOrder.Hold,"Reopened destination did not resume the retained order");
    }
    private static void AttackApproach()
    {
        var sim=Fixture();var p=sim.FindPlanet(1);var attacker=Add(sim,18,20);var enemy=Add(sim,26,20,2);
        sim.State.Relations.Find(r=>r.FirstId==1&&r.SecondId==2||r.FirstId==2&&r.SecondId==1).Relation=RelationKind.War;
        // Water blocks driving but not sight or shells. A spotter keeps the enemy visible.
        foreach(var n in HexGrid.LandingCells(26,20))if(n.X!=26||n.Y!=20)p.Terrain[n.Y*p.Width+n.X]=4;
        var scout=Add(sim,26,23,1,UnitKind.Engineer);enemy.Ammunition=0;
        Check(sim.CanSeeEntity(p,1,enemy.Id),"Approach target is not visible to the spotter");
        var cmd=new SimCommand{Id=sim.NextCommandId(),PlanetId=1,ActorId=attacker.Id,TargetId=enemy.Id,Kind=CommandKind.AttackTarget};
        Check(sim.Enqueue(cmd),"Attack intent rejected");int ammo=attacker.Ammunition;
        for(int i=0;i<800&&attacker.Ammunition==ammo;i++)StepSafe(sim);
        Check(sim.State.CommandResults.Find(r=>r.CommandId==cmd.Id).Success,"Visible attack rejected");
        Check(HexGrid.Distance(18,20,attacker.X,attacker.Y)>1,"Attacker queued the order without approaching");
        sim.Step(8);
        Check(attacker.Ammunition<ammo&&enemy.Health<Definitions.Get(enemy.Kind).Health,"Attacker never reached a firing position");
        Check(HexGrid.Distance(attacker.X,attacker.Y,enemy.X,enemy.Y)<=Definitions.Get(attacker.Kind).Range,"Attack fired outside range");
        Check(sim.HasLineOfSight(p,attacker.X,attacker.Y,enemy.X,enemy.Y),"Direct weapon fired without sight");
        SaveCodec.Validate(sim.State);
    }
    private static void AdjacentTanks()
    {
        var sim=Fixture();var parked=Add(sim,22,20);var moving=Add(sim,18,20);
        Move(sim,moving,21,20);
        for(int i=0;i<600;i++)StepSafe(sim);
        Check(moving.Order==UnitOrder.Hold&&HexGrid.Distance(moving.X,moving.Y,21,20)<.001,"Tank cannot occupy the neighbouring hex");
        Check(parked.X==22&&parked.Y==20,"Parked tank displaced for an adjacent goal");SaveCodec.Validate(sim.State);
    }
    private static void StationaryDetour()
    {
        var sim=Fixture();var parked=Add(sim,22,20);var moving=Add(sim,18,20);Move(sim,moving,26,20);
        for(int i=0;i<900;i++){StepSafe(sim);Check(parked.X==22&&parked.Y==20,"Stationary tank moved despite an open detour");}
        Check(moving.Order==UnitOrder.Hold&&HexGrid.Distance(moving.X,moving.Y,26,20)<.001,"Detour never reached its goal");
    }
    private static void RoundedDetour()
    {
        var sim=Fixture();Add(sim,22,20);var tank=Add(sim,18,20);Move(sim,tank,26,20);
        SimPoint previous=GameSimulation.GroundUnitPosition(tank),heading=new SimPoint();
        bool saved=false;GameSimulation resumed=null;UnitState copy=null;
        for(int tick=0;tick<400;tick++)
        {
            StepSafe(sim);var at=GameSimulation.GroundUnitPosition(tank);
            if(resumed!=null)
            {
                resumed.Step();
                Check(Separation(at,GameSimulation.GroundUnitPosition(copy))<.000001,"Loaded turn diverged");
            }
            double length=Separation(at,previous);
            if(length>.000001)
            {
                var direction=new SimPoint((at.X-previous.X)/length,(at.Y-previous.Y)/length);
                if(heading.X!=0||heading.Y!=0)
                {
                    double dot=heading.X*direction.X+heading.Y*direction.Y;
                    Check(dot>Math.Cos(Math.PI/8),"Vehicle snapped to the next heading");
                    if(!saved && dot<.99999)
                    {
                        resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
                        copy=resumed.FindPlanet(1).Units.Find(u=>u.Id==tank.Id);saved=true;
                    }
                }
                heading=direction;
            }
            previous=at;
            if(tank.Order==UnitOrder.Hold)break;
        }
        Check(saved && tank.X==26 && tank.Y==20,"Expected a rounded detour ending at the exact ordered destination");
    }
    private static void SharedCourierPath()
    {
        var sim=Fixture();var planet=sim.FindPlanet(1);var hq=planet.Buildings[0];
        var depot=new BuildingState{PlanetId=1,Id=sim.State.NextEntityId++,Kind=BuildingKind.Warehouse,X=4,Y=6,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Warehouse)};
        planet.Buildings.Add(depot);
        for(int i=0;i<2;i++)
        {
            var courier=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=depot.Id,TargetId=hq.Id,
                Phase=ShipmentPhase.Returning,Traffic=new GroundTrafficState{Docked=true}};
            for(int x=8;x>=4;x--)courier.Path.Add(new GridCell(x,6));
            planet.Shipments.Add(courier);
        }
        sim.Step();
        Check(planet.Shipments.FindAll(c=>c.DistanceTravelled>0).Count==1,"Departures from one depot must be staggered");
        sim=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
        sim.Step(5);
        var convoy=sim.FindPlanet(1).Shipments;
        Check(convoy.FindAll(c=>c.DistanceTravelled>0).Count==1,"Reload lost the depot departure interval");
        sim.Step();
        Check(convoy.TrueForAll(c=>c.DistanceTravelled>0),"A vehicle already on the road held the depot exit");
        double separation=CourierCourse.Distance(sim.FindPlanet(1),GameSimulation.GroundCourierPosition(convoy[0]),GameSimulation.GroundCourierPosition(convoy[1]));
        Check(separation>=GameSimulation.GroundCourierRadius(convoy[0])+GameSimulation.GroundCourierRadius(convoy[1]),"Departures lack physical vehicle clearance");
        sim.Step(120);
        Check(sim.FindPlanet(1).Shipments.Count==0,"Overlapping deliveries failed to finish");
    }
    private static void ForkEncounter()
    {
        var sim=Fixture();var planet=sim.FindPlanet(1);var hq=planet.Buildings[0];
        var west=new BuildingState{Id=sim.State.NextEntityId++,Kind=BuildingKind.Warehouse,X=6,Y=9,Built=true};
        var east=new BuildingState{Id=sim.State.NextEntityId++,Kind=BuildingKind.Warehouse,X=7,Y=9,Built=true};
        planet.Buildings.Add(west);planet.Buildings.Add(east);
        // A returning vehicle enters the fork while another leaves the shared trunk.
        var leaving=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=west.Id,TargetId=hq.Id,
            Phase=ShipmentPhase.Returning,DistanceTravelled=2.9999994,PassingOffset=.15,Traffic=new GroundTrafficState(),
            Path=new List<GridCell>{new GridCell(8,6),new GridCell(8,7),new GridCell(8,8),new GridCell(7,8),new GridCell(6,9)}};
        var entering=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=hq.Id,TargetId=east.Id,
            Phase=ShipmentPhase.Returning,DistanceTravelled=.2598072,PassingOffset=.15,Traffic=new GroundTrafficState(),
            Path=new List<GridCell>{new GridCell(7,9),new GridCell(8,8),new GridCell(8,7),new GridCell(8,6)}};
        planet.Shipments.Add(leaving);planet.Shipments.Add(entering);
        for(int i=0;i<160 && planet.Shipments.Count>0;i++)StepSafe(sim);
        Check(!planet.Shipments.Contains(leaving)&&!planet.Shipments.Contains(entering),"Couriers still waiting at fork");
    }
    private static void TwoLanes()
    {TwoLanes(false);TwoLanes(true);}
    private static void TwoLanes(bool curved)
    {
        var sim=Fixture();var p=sim.FindPlanet(1);var hq=p.Buildings[0];
        var depot=new BuildingState{Id=sim.State.NextEntityId++,Kind=BuildingKind.Warehouse,X=18,Y=curved?7:6,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Warehouse)};p.Buildings.Add(depot);
        var a=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=depot.Id,TargetId=hq.Id,Phase=ShipmentPhase.Returning,Traffic=new GroundTrafficState{Docked=true}};
        var b=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=hq.Id,TargetId=depot.Id,Phase=ShipmentPhase.Returning,Traffic=new GroundTrafficState{Docked=true}};
        Check(GameSimulation.GroundCourierRadius(a)>.2&&GameSimulation.GroundCourierRadius(a)<GameSimulation.RoadLaneOffset,"Large courier hull does not fit its directional corridor");
        for(int x=8;x<=18;x++)
        {
            int y=curved&&x>12?7:6;
            p.Roads[y*p.Width+x]=true;a.Path.Add(new GridCell(x,y));b.Path.Insert(0,new GridCell(x,y));
            if(curved&&x==12){p.Roads[7*p.Width+x]=true;a.Path.Add(new GridCell(x,7));b.Path.Insert(0,new GridCell(x,7));}
        }
        p.Shipments.Add(a);p.Shipments.Add(b);
        bool simultaneous=false,approachedCentered=false,passedApart=false,returnedToCenter=false;
        for(int i=0;i<600&&p.Shipments.Count>0;i++)
        {
            StepSafe(sim);
            if(!curved && !GameSimulation.GroundCourierDocked(a) && !GameSimulation.GroundCourierDocked(b))
            {
                var first=GameSimulation.CourierDisplayPosition(a);var second=GameSimulation.CourierDisplayPosition(b);
                double center=HexGrid.ToWorld(8,6).Y;
                bool centered=Math.Abs(first.Y-center)<.000001 && Math.Abs(second.Y-center)<.000001;
                approachedCentered|=second.X-first.X>4 && centered;
                var normal=PlanetGeography.Direction(p,first.X,first.Y/HexGrid.RowHeight);
                var other=PlanetGeography.Direction(p,first.X,second.Y/HexGrid.RowHeight);
                double lateral=PlanetGrid.SurfaceRadius(p)*Math.Sqrt(normal.SquaredDistance(other));
                passedApart|=Math.Abs(second.X-first.X)<.4 && second.Y>first.Y && lateral>.48;
                returnedToCenter|=first.X-second.X>4 && centered;
            }
            simultaneous|=p.Shipments.Count==2&&!GameSimulation.GroundCourierDocked(a)&&!GameSimulation.GroundCourierDocked(b);Check(!a.Traffic.Yielding&&!b.Traffic.Yielding,"Opposing lanes triggered an evasive maneuver");}
        if (!curved) Check(approachedCentered && passedApart && returnedToCenter,"Couriers must centre, pass on the right and centre again");
        Check(p.Shipments.Count==0&&simultaneous,"Opposing couriers did not depart concurrently and arrive");
    }
    private static void MidEdgeDetour()
    {
        var sim=Fixture();var moving=Add(sim,20,20);Move(sim,moving,26,20);
        while(moving.X<20.35)StepSafe(sim);
        var parked=Add(sim,22,20);parked.X=moving.X+1.02;double x=parked.X;
        SaveCodec.Validate(sim.State);
        for(int i=0;i<900;i++){StepSafe(sim);Check(parked.X==x&&parked.Y==20,"Newly parked tank displaced despite a free route behind the mover");}
        Check(moving.Order==UnitOrder.Hold&&HexGrid.Distance(moving.X,moving.Y,26,20)<.001,"Mid-edge detour failed to arrive");
    }
    private static void DockedServiceRequester()
    {
        var sim=Fixture();var p=sim.FindPlanet(1);var hq=p.Buildings[0];
        var source=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.Warehouse,X=4,Y=6,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Warehouse)};
        var depot=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.MilitaryDepot,X=9,Y=5,Built=true,Health=Definitions.BuildingHealth(BuildingKind.MilitaryDepot)};
        p.Buildings.Add(source);p.Buildings.Add(depot);for(int x=4;x<=8;x++)p.Roads[6*p.Width+x]=true;
        var worker=Add(sim,8,5,1,UnitKind.Infantry);worker.Order=UnitOrder.Resupply;worker.TargetId=depot.Id;worker.Ammunition=0;
        var request=GameSimulation.GroundUnitPosition(worker);var dock=HexGrid.ToWorld(8,6);
        var courier=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=source.Id,TargetId=hq.Id,Phase=ShipmentPhase.Returning,Traffic=new GroundTrafficState{Yielding=true,Docked=true,YieldForId=worker.Id,StartX=dock.X-.3,StartY=dock.Y,RequestX=request.X,RequestY=request.Y,GoalX=8,GoalY=6,Progress=1}};
        for(int x=8;x>=4;x--)courier.Path.Add(new GridCell(x,6));p.Shipments.Add(courier);sim.State.Tick=20;
        for(int i=0;i<200&&p.Shipments.Contains(courier);i++)StepSafe(sim);
        Check(!p.Shipments.Contains(courier)&&worker.Order==UnitOrder.Resupply&&worker.TargetId==depot.Id,"Stationary requester held a courier inside its passing dock forever");
        SaveCodec.Validate(sim.State);
    }
    private static void DockedYieldCycle()
    {
        var sim=Fixture();var planet=sim.FindPlanet(1);var headquarters=planet.Buildings[0];
        var depot=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.Warehouse,X=4,Y=6,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Warehouse)};
        planet.Buildings.Add(depot);for(int x=4;x<=8;x++)planet.Roads[6*planet.Width+x]=true;
        double y=6*HexGrid.RowHeight;
        var inside=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=depot.Id,TargetId=headquarters.Id,Phase=ShipmentPhase.Returning};
        var outside=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=headquarters.Id,TargetId=depot.Id,Phase=ShipmentPhase.Returning};
        for(int x=8;x>=4;x--)inside.Path.Add(new GridCell(x,6));
        for(int x=4;x<=8;x++)outside.Path.Add(new GridCell(x,6));
        inside.Traffic=new GroundTrafficState{Yielding=true,Docked=true,YieldForId=outside.Id,StartX=6.8,StartY=y,RequestX=6.2,RequestY=y,GoalX=8,GoalY=6,Progress=1};
        outside.Traffic=new GroundTrafficState{Yielding=true,YieldForId=inside.Id,StartX=6.2,StartY=y,RequestX=6.8,RequestY=y,GoalX=5,GoalY=6,Progress=1};
        planet.Shipments.Add(inside);planet.Shipments.Add(outside);sim.State.Tick=20;
        StepSafe(sim);Check(!inside.Traffic.Yielding,"Saved courier kept waiting for another courier");
        for(int i=0;i<500&&planet.Shipments.Exists(s=>s.Id==inside.Id||s.Id==outside.Id);i++)StepSafe(sim);
        Check(!planet.Shipments.Exists(s=>s.Id==inside.Id||s.Id==outside.Id),"Cyclic encounter repeated instead of completing both physical returns");
        SaveCodec.Validate(sim.State);
    }
    private static GameSimulation Fixture()
    {
        var sim=GameSimulation.CreateDefault(727);sim.State.MilitaryTestFixture=true;
        Array.Clear(sim.FindPlanet(1).Terrain,0,sim.FindPlanet(1).Terrain.Length);
        return sim;
    }
    private static UnitState Add(GameSimulation sim,int x,int y,int owner=1,UnitKind kind=UnitKind.Tank)
    {
        var definition=Definitions.Get(kind);var unit=new UnitState{Id=sim.State.NextEntityId++,OwnerId=owner,Kind=kind,X=x,Y=y,GoalX=x,GoalY=y,Health=definition.Health,Ammunition=definition.Ammo,Food=definition.Food};
        sim.FindPlanet(1).Units.Add(unit);return unit;
    }
    private static void Move(GameSimulation sim,UnitState unit,int x,int y)
    {Check(sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),IssuerId=unit.OwnerId,PlanetId=1,ActorId=unit.Id,Kind=CommandKind.MoveUnit,X=x,Y=y}),"Move intent rejected");}
    private sealed class Body {public bool Cargo;public long Id;public double Radius;public SimPoint Position;}
    private static List<Body> Bodies(GameSimulation sim)
    {
        var result=new List<Body>();var planet=sim.FindPlanet(1);
        foreach(var unit in planet.Units)if(!unit.Destroyed&&unit.Layer==TargetLayer.Ground)result.Add(new Body{Id=unit.Id,Radius=GameSimulation.GroundUnitRadius(unit.Kind),Position=GameSimulation.GroundUnitPosition(unit)});
        foreach(var shipment in planet.Shipments)if(!GameSimulation.GroundCourierDocked(shipment))result.Add(new Body{Cargo=true,Id=shipment.Id,Radius=GameSimulation.GroundCourierRadius(shipment),Position=GameSimulation.GroundCourierPosition(shipment)});
        return result;
    }
    private static double Separation(SimPoint a,SimPoint b){double x=a.X-b.X,y=a.Y-b.Y;return Math.Sqrt(x*x+y*y);}
    private static double Segments(SimPoint a,SimPoint b,SimPoint c,SimPoint d)
    {
        double x=b.X-a.X,y=b.Y-a.Y,u=d.X-c.X,v=d.Y-c.Y,den=x*v-y*u;
        if(Math.Abs(den)>1e-12){double t=((c.X-a.X)*v-(c.Y-a.Y)*u)/den,s=((c.X-a.X)*y-(c.Y-a.Y)*x)/den;if(t>=0&&t<=1&&s>=0&&s<=1)return 0;}
        return Math.Min(Math.Min(GameSimulation.GroundPointSegmentDistance(a,c,d),GameSimulation.GroundPointSegmentDistance(b,c,d)),Math.Min(GameSimulation.GroundPointSegmentDistance(c,a,b),GameSimulation.GroundPointSegmentDistance(d,a,b)));
    }
    private static void StepSafe(GameSimulation sim)
    {
        var before=Bodies(sim);sim.Step();var after=Bodies(sim);
        for(int i=0;i<after.Count;i++)for(int j=i+1;j<after.Count;j++)
        {
            if(after[i].Cargo && after[j].Cargo) continue;
            double limit=after[i].Radius+after[j].Radius-GameSimulation.GroundTrafficTolerance;
            Check(Separation(after[i].Position,after[j].Position)>=limit,"Bodies overlap at tick "+sim.State.Tick+": "+after[i].Id+" / "+after[j].Id);
            var a=before.Find(v=>v.Id==after[i].Id);var b=before.Find(v=>v.Id==after[j].Id);
            if(a!=null&&b!=null)Check(Segments(a.Position,after[i].Position,b.Position,after[j].Position)>=limit,"Tick capsules cross");
        }
    }
    private static void Crossing()
    {
        var sim=Fixture();var a=Add(sim,20,20);var b=Add(sim,22,18);Move(sim,a,24,20);Move(sim,b,22,23);
        for(int i=0;i<1000;i++)StepSafe(sim);
        Check(HexGrid.Distance(a.X,a.Y,24,20)<.01&&HexGrid.Distance(b.X,b.Y,22,23)<.01,"Crossing orders failed to reach their targets");
        Move(sim,a,20,20);Move(sim,b,24,20);
        for(int i=0;i<1000;i++)StepSafe(sim);
        Check(HexGrid.Distance(a.X,a.Y,20,20)<.01&&HexGrid.Distance(b.X,b.Y,24,20)<1.01,"Opposing movement failed to finish");
    }
    private static GameSimulation Ring(out UnitState mover)
    {
        var sim=Fixture();mover=Add(sim,22,22,1,UnitKind.Infantry);
        for(int y=19;y<=25;y++)for(int x=19;x<=25;x++)if(HexGrid.Steps(22,22,x,y)>0&&HexGrid.Steps(22,22,x,y)<=2)Add(sim,x,y,1,UnitKind.Infantry);
        Move(sim,mover,29,22);return sim;
    }
    private static void Surrounded()
    {
        UnitState mover;var sim=Ring(out mover);var yielded=new HashSet<long>();
        for(int i=0;i<1600;i++){StepSafe(sim);foreach(var unit in sim.FindPlanet(1).Units)if(unit.Traffic!=null&&unit.Traffic.Yielding)yielded.Add(unit.Id);}
        Check(yielded.Count>=2&&HexGrid.Distance(mover.X,mover.Y,29,22)<.01,"A friendly chain did not open a usable gap");
        foreach(var unit in sim.FindPlanet(1).Units)if(unit.Id!=mover.Id)Check(unit.Order==UnitOrder.Hold,"Temporary yielding erased the original hold order");
    }
    private static void SealedEnemy()
    {
        var sim=Fixture();var planet=sim.FindPlanet(1);for(int i=0;i<planet.Terrain.Length;i++)planet.Terrain[i]=1;
        for(int x=20;x<=24;x++)planet.Terrain[20*planet.Width+x]=0;
        var mover=Add(sim,20,20);var enemy=Add(sim,22,20,2);Move(sim,mover,24,20);
        for(int i=0;i<250;i++)StepSafe(sim);
        Check(enemy.X==22&&enemy.Y==20&&enemy.Traffic==null,"Foreign blocker was commanded to yield");
        Check(mover.Order==UnitOrder.Move&&mover.X<22,"A blocked route teleported or discarded its order");
    }
    private static void YieldSave()
    {
        UnitState mover;var sim=Ring(out mover);int ticks=0;
        while(!sim.FindPlanet(1).Units.Exists(u=>u.Traffic!=null&&u.Traffic.Yielding&&u.Traffic.Progress>0&&u.Traffic.Progress<1)&&ticks++<300)StepSafe(sim);
        Check(ticks<300,"No intermediate cooperative maneuver observed");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
        for(int i=0;i<400;i++){StepSafe(sim);StepSafe(restored);}
        Check(SaveCodec.ToJson(sim.State)==SaveCodec.ToJson(restored.State),"Traffic continuation diverged after save/load");
    }
    private static void SealedFriendly()
    {
        var sim=Fixture();var planet=sim.FindPlanet(1);for(int i=0;i<planet.Terrain.Length;i++)planet.Terrain[i]=1;
        for(int x=20;x<=24;x++)planet.Terrain[20*planet.Width+x]=0;
        var a=Add(sim,20,20,1,UnitKind.Infantry);var b=Add(sim,22,20,1,UnitKind.Infantry);var c=Add(sim,24,20,1,UnitKind.Infantry);
        // There is no passing bay: neither order can cross the other two physical bodies.
        Move(sim,a,24,20);Move(sim,c,20,20);
        for(int i=0;i<600;i++)StepSafe(sim);
        Check(a.Order==UnitOrder.Move&&c.Order==UnitOrder.Move&&b.Order==UnitOrder.Hold,"Sealed traffic discarded an order");
        Check(a.X<b.X&&b.X<c.X,"Units crossed in a corridor without space to pass");
    }
    private static void ActiveYieldCrossing()
    {
        var sim=Fixture();var a=Add(sim,20,20,1,UnitKind.Infantry);var b=Add(sim,22,20,1,UnitKind.Infantry);
        // Explicit saved-intention fixture: physical positions are legal, but both old maneuver
        // corridors cross after a route repair. Neither unit may teleport out of the dependency.
        a.Order=b.Order=UnitOrder.Move;a.GoalX=28;a.GoalY=20;b.GoalX=16;b.GoalY=20;
        foreach(var unit in new[]{a,b}){var at=GameSimulation.GroundUnitPosition(unit);var other=unit==a?b:a;unit.Traffic=new GroundTrafficState{Yielding=true,YieldForId=other.Id,StartX=at.X,StartY=at.Y,GoalX=(int)other.X,GoalY=(int)other.Y};}
        SaveCodec.Validate(sim.State);
        for(int i=0;i<1000;i++)StepSafe(sim);
        Check(HexGrid.Distance(a.X,a.Y,28,20)<.01&&HexGrid.Distance(b.X,b.Y,16,20)<.01,"Active maneuver dependency did not resolve");
    }
    private static void ChangedYieldTerrain()
    {
        var sim=Fixture();var unit=Add(sim,20,20,1,UnitKind.Tank);var requester=Add(sim,18,20,1,UnitKind.Infantry);
        unit.Order=UnitOrder.Move;unit.GoalX=27;unit.GoalY=20;var at=GameSimulation.GroundUnitPosition(unit);
        unit.Traffic=new GroundTrafficState{Yielding=true,YieldForId=requester.Id,StartX=at.X,StartY=at.Y,GoalX=21,GoalY=20};
        // A newly placed obstruction invalidates the temporary parking place, not the real order.
        sim.FindPlanet(1).Buildings.Add(new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.Wall,X=21,Y=20,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Wall)});
        for(int i=0;i<1000;i++)StepSafe(sim);
        Check(HexGrid.Distance(unit.X,unit.Y,27,20)<.01,"Invalidated temporary destination trapped a movable unit");
    }
    private static void ServicingBlocker()
    {
        var sim=Fixture();var mover=Add(sim,20,20,1,UnitKind.Infantry);var worker=Add(sim,22,20,1,UnitKind.Infantry);
        var depot=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.MilitaryDepot,X=22,Y=21,Built=true,Health=Definitions.BuildingHealth(BuildingKind.MilitaryDepot)};
        sim.FindPlanet(1).Buildings.Add(depot);worker.Order=UnitOrder.Resupply;worker.TargetId=depot.Id;worker.GoalX=depot.X;worker.GoalY=depot.Y;worker.Ammunition=0;
        Move(sim,mover,22,20);bool yielded=false,arrived=false;
        for(int i=0;i<600;i++){StepSafe(sim);yielded|=worker.Traffic!=null&&worker.Traffic.Yielding;arrived|=HexGrid.Distance(mover.X,mover.Y,22,20)<.01;}
        Check(yielded&&arrived&&worker.Order==UnitOrder.Resupply&&worker.TargetId==depot.Id,"Stationary service was treated as perpetual motion or lost its task");
    }
    private static void Couriers()
    {
        var sim=GameSimulation.CreateDefault(727);var planet=sim.FindPlanet(1);
        foreach(var cell in new[]{new GridCell(10,5),new GridCell(12,5),new GridCell(12,7)})
            Check(sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.PlaceBuilding,Building=BuildingKind.SolarPlant,X=cell.X,Y=cell.Y}),"Construction order rejected");
        bool builder=false,yield=false;
        for(int i=0;i<5000;i++)
        {
            StepSafe(sim);foreach(var shipment in planet.Shipments)
            {
                builder|=GameSimulation.IsConstructionVehicle(shipment);yield|=shipment.Traffic!=null&&shipment.Traffic.Yielding;
                Check(shipment.Traffic==null||!shipment.Traffic.Yielding||shipment.Traffic.YieldForId==shipment.Id,"Junction traffic left its lane to give way to another courier");
            }
            if(i%400==0)SaveCodec.Validate(sim.State);
            if(planet.Buildings.Count==4&&planet.Buildings.TrueForAll(b=>b.Built)&&planet.Shipments.Count==0)break;
        }
        Check(builder&&planet.Buildings.Count==4&&planet.Buildings.TrueForAll(b=>b.Built),"Road traffic prevented paid construction completion");
        Check(planet.ConsumedTotals[2]==24&&planet.ConsumedTotals[3]==6,"Traffic duplicated construction material");
        Check(yield||planet.Shipments.Count==0,"Traffic did not clear");
    }
    private static void GroupArrival()
    {
        var sim=Fixture();var units=new List<UnitState>();
        for(int i=0;i<4;i++){var unit=Add(sim,20,18+i*3);units.Add(unit);Move(sim,unit,27,23);}
        for(int i=0;i<1800;i++)StepSafe(sim);
        foreach(var unit in units)Check(unit.Order==UnitOrder.Hold&&HexGrid.Distance(unit.X,unit.Y,27,23)<=2.01,"Shared goal left an endless moving order");
        var positions=new List<SimPoint>();foreach(var unit in units)positions.Add(GameSimulation.GroundUnitPosition(unit));
        for(int i=0;i<100;i++)StepSafe(sim);
        for(int i=0;i<units.Count;i++)Check(Separation(positions[i],GameSimulation.GroundUnitPosition(units[i]))<.000001,"Arrived formation keeps displacing itself");
    }
    private static void CurveReroute()
    {
        var sim=GameSimulation.CreateDefault();var planet=sim.FindPlanet(1);
        sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),PlanetId=1,Kind=CommandKind.PlaceRoad,X=9,Y=5});
        sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),PlanetId=1,Kind=CommandKind.PlaceBuilding,Building=BuildingKind.SolarPlant,X=10,Y=5});
        ShipmentState courier=null;
        for(int i=0;i<1000&&courier==null;i++){StepSafe(sim);courier=planet.Shipments.Find(s=>s.Phase==ShipmentPhase.InTransit&&s.DistanceTravelled>.6&&s.DistanceTravelled<1);}
        Check(courier!=null,"No courier on a curved approach");var before=GameSimulation.GroundCourierPosition(courier);
        sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),PlanetId=1,Kind=CommandKind.RemoveRoad,X=10,Y=6});StepSafe(sim);
        Check(Separation(before,GameSimulation.GroundCourierPosition(courier))<=Definitions.CourierSpeed*Definitions.TickSeconds+.000001,"Changing the next curve teleported the real courier");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
        for(int i=0;i<600;i++){StepSafe(sim);StepSafe(restored);}
        Check(planet.Buildings.Exists(b=>b.Kind==BuildingKind.SolarPlant&&b.Built),"Rerouted freight never completed its paid construction");
        Check(SaveCodec.ToJson(sim.State)==SaveCodec.ToJson(restored.State),"Saved curve rejoin diverged");
    }
    private static void Recruitment()
    {
        var sim=Fixture();var planet=sim.FindPlanet(1);var definition=Definitions.Get(UnitKind.Infantry);
        // Explicit paid-production fixture; only the real final exit check is exercised here.
        var building=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.Barracks,X=22,Y=22,Built=true,Operational=true,RecruitKind=(int)UnitKind.Infantry,RecruitPaid=true,RecruitProgress=definition.Seconds};planet.Buildings.Add(building);
        foreach(var cell in HexGrid.LandingCells(22,22))if(cell.X!=22||cell.Y!=22)Add(sim,cell.X,cell.Y,1,UnitKind.Infantry);
        var tick=typeof(GameSimulation).GetMethod("TickRecruitment",BindingFlags.NonPublic|BindingFlags.Instance);int count=planet.Units.Count;long id=sim.State.NextEntityId;
        tick.Invoke(sim,new object[]{planet,building});Check(planet.Units.Count==count&&building.RecruitPaid&&sim.State.NextEntityId==id,"Blocked production lost payment or created a duplicate");
        var departing=planet.Units[0];Move(sim,departing,27,22);for(int i=0;i<200;i++)StepSafe(sim);
        if(building.RecruitKind>=0){building.Operational=true;tick.Invoke(sim,new object[]{planet,building});}Check(planet.Units.Count==count+1&&building.RecruitKind==-1,"Freed production exit did not release exactly one unit");
    }
    private static void Unloading()
    {
        var sim=Fixture();var planet=sim.FindPlanet(1);
        var troop=Add(sim,20,20,1,UnitKind.Infantry);planet.Units.Remove(troop);troop.X=troop.Y=troop.GoalX=troop.GoalY=0;
        var ship=new ShipState{Id=sim.State.NextEntityId++,OwnerId=1,Kind=ShipKind.LandingTransport,TargetPlanetId=1,TransportPhase=TransportPhase.Landed,LandingX=22,LandingY=22,Health=Definitions.SpaceWeapons[(int)ShipKind.LandingTransport].Health,Crew=Definitions.Ships[(int)ShipKind.LandingTransport].Crew};ship.Troops.Add(troop);sim.State.Ships.Add(ship);
        foreach(var cell in HexGrid.LandingCells(22,22))if(cell.X!=22||cell.Y!=22)Add(sim,cell.X,cell.Y,1,UnitKind.Infantry);
        Func<bool> unload=()=>sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),IssuerId=1,PlanetId=1,ActorId=ship.Id,TargetId=troop.Id,Kind=CommandKind.UnloadTroop});
        Check(unload(),"Unload intent rejected");StepSafe(sim);Check(ship.Troops.Count==1&&!planet.Units.Contains(troop),"Blocked unloading duplicated or discarded the troop");
        Move(sim,planet.Units[0],27,22);for(int i=0;i<200;i++)StepSafe(sim);
        Check(unload(),"Second unload intent rejected");StepSafe(sim);Check(ship.Troops.Count==0&&planet.Units.Contains(troop),"Freed landing exit did not transfer the original troop");
    }
}
