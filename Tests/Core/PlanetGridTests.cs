using System;
using System.Collections.Generic;
using PlanetOne.Core;

internal static class PlanetGridTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("Geodesic surface cells connect at all twelve pentagons and round-trip across both atlas rims",Geodesic);
        run("Geodesic foundations snap to one field and retain their 60-degree rotation and dock",FreeSites);
        run("Tank and survey boat cross an open spherical seam on a single continuous leg",OpenSurfaceMovement);
        run("Vehicle bends follow safe surface arcs and a reversing tracked hull turns before travelling",DrivingTurns);
        run("Tanks and infantry navigate a wooded corridor without crossing intact trunks",WoodlandPassage);
        run("Heavy tank contacts fell trees and transport impulses move stones across a save",LandscapeContact);
        run("Tracked vehicle keeps its continuous route through felled trees and feels trunk relief",ContinuousTreeCrossing);
        run("Actual tank cannon impacts destroy a rocky obstacle and reopen the route",LandscapeBombardment);
        run("Freight follows door geometry and only detours for intersecting footprints",FreightFootprints);
        run("A tower or gate replaces one finished friendly wall and pays its regular costs",TowerConversion);
        run("Five hex expansion matches actual neighbours at the equator and both poles",Topology);
        run("Construction needs a completed friendly anchor at execution as well as in the preview",BuildRadius);
        run("Folded and periodic edges stay continuous in both travel directions",ContinuousEdges);
        run("Supply routes choose the shorter spherical arc between open corridors",WeightedRoutes);
        run("Loaded freight, builder and tank cross the atlas seam and resume after saving",SeamTransit);
    }

    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

    private static void WoodlandPassage()
    {
        foreach(var kind in new[]{UnitKind.Tank,UnitKind.Infantry})
        {
            var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);
            int y=p.Height/2,x=p.Width/3;
            Array.Clear(p.Terrain,0,p.Terrain.Length);
            for(int col=x;col<=x+3;col++)p.Terrain[y*p.Width+col]=PlanetEnvironment.Woodland;
            var u=new UnitState{Id=sim.State.NextEntityId++,OwnerId=1,Kind=kind,X=x-1,Y=y,Health=Definitions.Get(kind).Health,Food=2};
            p.Units.Add(u);
            var grid=GeodesicGrid.ForPlacement(p);
            int goal=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(x+2,y)));
            var commands=sim.PlanGroupMove(p,1,new[]{u.Id},goal);
            Check(commands.Count==1 && commands[0].GroundField==goal,"Forest destination rejected "+kind);
            foreach(var c in commands){c.Id=sim.NextCommandId();sim.Enqueue(c);}
            bool entered=false;
            for(int tick=0;tick<600;tick++)
            {
                var previous=GameSimulation.GroundUnitPosition(u);sim.Step();
                var next=GameSimulation.GroundUnitPosition(u);
                var a=CourierCourse.Normal(p,previous);var b=CourierCourse.Normal(p,next);
                for(int col=x;col<=x+3;col++)
                    Check(PlanetEnvironment.TreesClear(p,new GridCell(col,y),a,b,GameSimulation.GroundUnitRadius(kind)),"Crossed a trunk "+kind);
                entered|=p.Terrain[SurfaceSite.Cell(p,b).Y*p.Width+SurfaceSite.Cell(p,b).X]==PlanetEnvironment.Woodland;
                if(u.Order==UnitOrder.Hold && entered)break;
            }
            Check(entered && u.Order==UnitOrder.Hold && grid.Nearest(CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(u)))==goal,"Forest route failed "+kind);
        }
    }

    private static void LandscapeContact()
    {
        var game=GameSimulation.CreateDefault();
        var p=game.FindPlanet(1);
        int x=p.Width/3,y=p.Height/2,index=y*p.Width+x;
        p.Terrain[index]=PlanetEnvironment.Woodland;
        var tree=PlanetEnvironment.TreePosition(p,x,y,0);
        var normal=CourierCourse.Normal(p,tree);
        var tangent=GeodesicGrid.Unit(-normal.Z,0,normal.X);
        SimPoint Offset(GlobeDirection center,GlobeDirection along,double distance)
        {
            double ratio=distance/PlanetGrid.SurfaceRadius(p);
            return PlanetGeography.SurfacePoint(p,GeodesicGrid.Unit(center.X+along.X*ratio,center.Y+along.Y*ratio,center.Z+along.Z*ratio));
        }
        var from=Offset(normal,tangent,-.5);
        var to=Offset(normal,tangent,.5);
        GroundScenery.RollThrough(p,from,to,.25,false);
        Check(!GroundScenery.Fallen(p,index,0),"Light vehicle crushed an intact tree");
        GroundScenery.RollThrough(p,from,to,.25,true);
        Check(GroundScenery.Fallen(p,index,0),"Heavy vehicle did not fell the contacted tree");
        Check(PlanetEnvironment.TreesClear(p,new GridCell(x,y),CourierCourse.Normal(p,from),CourierCourse.Normal(p,to),.25),"Fallen trunk stayed in the navigation mesh");

        int stone=-1;
        for(int i=0;i<p.Terrain.Length;i++)if(GroundScenery.HasLooseStone(p,i)){stone=i;break;}
        Check(stone>=0,"No generated loose stones");
        var before=GroundScenery.LooseStone(p,stone);
        normal=CourierCourse.Normal(p,before);
        tangent=GeodesicGrid.Unit(-normal.Z,0,normal.X);
        GroundScenery.RollThrough(p,Offset(normal,tangent,-.25),Offset(normal,tangent,.12),.24,false);
        var after=GroundScenery.LooseStone(p,stone);
        Check(GroundScenery.Changed(p,stone)?.RockMoved==true && CourierCourse.Distance(p,before,after)>.12,
            "Transport contact did not shift the stored stone");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State))).FindPlanet(p.Id);
        Check(GroundScenery.Fallen(restored,index,0) && GroundScenery.LooseStone(restored,stone).Equals(after),
            "Landscape changed after reload");
    }

    private static void ContinuousTreeCrossing()
    {
        var game=GameSimulation.CreateDefault();
        var p=game.FindPlanet(1);
        Array.Clear(p.Terrain,0,p.Terrain.Length);
        p.Units.Clear();
        int y=p.Height/2,x=p.Width/3;
        for(int i=x;i<x+7;i++)p.Terrain[y*p.Width+i]=PlanetEnvironment.Woodland;
        // A placed fortification exercises the shared geodesic routing network.
        p.Buildings.Add(new BuildingState{Id=game.State.NextEntityId++,X=x,Y=y+4,Kind=BuildingKind.Wall,
            Built=true,Site=new SurfaceSite()});
        var tank=InvasionFixture.AddUnit(game,1,1,UnitKind.Tank,x-1,y);
        var grid=GeodesicGrid.ForPlacement(p);
        var goal=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(x+8,y)));
        var orders=game.PlanGroupMove(p,1,new[]{tank.Id},goal);
        Check(orders.Count==1 && orders[0].GroundField==goal,"Tank could not plan through the woodland");
        orders[0].Id=game.NextCommandId();
        Check(game.Enqueue(orders[0]),"Tank move rejected");
        int contacts=0;
        bool started=false;
        for(int tick=0;tick<1600 && (!started || tank.Order!=UnitOrder.Hold);tick++)
        {
            var before=GameSimulation.GroundUnitPosition(tank);
            int revision=p.SceneryTopology;
            var route=tank.FieldCourse;
            game.Step();
            var after=GameSimulation.GroundUnitPosition(tank);
            if(!before.Equals(after))started=true;
            if(p.SceneryTopology>revision)
            {
                contacts+=p.SceneryTopology-revision;
                Check(tank.FieldCourse==route && tank.FieldCourse!=null,"Felling a tree replaced the active route");
                var felled=p.Scenery;
                foreach(var entry in felled)if(entry.Value.FallenTrees!=0)
                {
                    for(int k=0;k<PlanetEnvironment.TreesPerCell;k++)if(GroundScenery.Fallen(p,entry.Key,k))
                    {
                        var root=PlanetEnvironment.TreePosition(p,entry.Key%p.Width,entry.Key/p.Width,k);
                        Check(GroundScenery.FallenTrunkHeight(p,CourierCourse.Normal(p,root))>.08,"Fallen trunk has no suspension contact");
                    }
                }
                var position=after;
                game.Step();
                Check(!position.Equals(GameSimulation.GroundUnitPosition(tank)),"Tank stopped after felling a tree");
            }
        }
        Check(contacts>=3 && tank.Order==UnitOrder.Hold && grid.Nearest(CourierCourse.Normal(p,GameSimulation.GroundUnitPosition(tank)))==goal,
            "Tank failed to complete the forest route, contacts="+contacts+" "+tank.Status);
    }

    private static void LandscapeBombardment()
    {
        var game=GameSimulation.CreateDefault();
        var p=game.FindPlanet(1);
        Array.Clear(p.Terrain,0,p.Terrain.Length);Array.Clear(p.OreRemaining,0,p.OreRemaining.Length);
        int x=10,y=6,index=y*p.Width+x;
        p.Terrain[index]=1;
        var tank=InvasionFixture.AddUnit(game,1,1,UnitKind.Tank,9,6);
        game.Step();
        Check(!game.CanTraverse(p,1,UnitKind.Tank,x,y),"Rock was initially passable");
        int ammo=tank.Ammunition;
        var command=new SimCommand{Id=game.NextCommandId(),Kind=CommandKind.AttackPosition,ActorId=tank.Id,PlanetId=1,X=x,Y=y};
        Check(game.Enqueue(command),"Cannot queue rock attack");
        game.Step();
        Check(p.Terrain[index]==1,"Rock disappeared before impact");
        for(int i=0;i<1000 && p.Terrain[index]==1;i++)game.Step();
        Check(tank.Ammunition<ammo && p.Terrain[index]==0 && game.CanTraverse(p,1,UnitKind.Tank,x,y),
            "Cannon did not clear the rock: "+tank.Status);
        Check(GroundScenery.Changed(p,index).RockDestroyed,"Replacement rock would respawn");
        var saved=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        Check(saved.FindPlanet(1).Terrain[index]==0 && GroundScenery.Changed(saved.FindPlanet(1),index).RockDestroyed,"Rock respawned on load");
    }

    private static void DrivingTurns()
    {
        var p=GameSimulation.CreateDefault().FindPlanet(1);
        var a=new SimPoint(9,12);var corner=new SimPoint(13,12);var b=new SimPoint(13,16);
        var path=new List<SimPoint>{a,corner,b};
        var turn=CourierCourse.DrivingTurns(p,path,(from,to)=>true);
        Check(turn.Count==9 && turn[0].Equals(a) && turn[8].Equals(b) && !turn.Contains(corner),"No rolling bend between fixed endpoints");
        var narrow=CourierCourse.DrivingTurns(p,path,(from,to)=>false);
        Check(narrow.Count==3 && narrow[1].Equals(corner),"Vehicle cut an obstructed corner");
        GroundSteering chassis=null;
        Check(GroundSteering.Face(ref chassis,p,a,corner,1),"Initial unobstructed departure");
        for(int tick=2;tick<21;tick++)
        {
            double before=chassis.Bearing;
            Check(!GroundSteering.Face(ref chassis,p,corner,a,tick),"Hull travelled sideways during reversal");
            Check(Math.Abs((chassis.Bearing-before+540)%360-180)<=9.00001,"Hull orientation jumped");
        }
        Check(GroundSteering.Face(ref chassis,p,corner,a,21) && Math.Abs(chassis.Bearing+90)<.00001,"Reversed hull failed to depart");
          var workshop=new SurfaceSite.Footprint(p,BuildingKind.Workshop,10,10,null);
          var shoulder=workshop.Offset(.575,0);
          Check(workshop.LeavesLoadingMargin(shoulder,workshop.Offset(.65,0),.24),"Returning convoy cannot leave its loading margin");
          Check(!workshop.LeavesLoadingMargin(shoulder,workshop.Offset(.54,0),.24),"Vehicle can move deeper into the loading margin");
          Check(!workshop.LeavesLoadingMargin(shoulder,workshop.Offset(-.65,0),.24),"Vehicle can drive through the workshop");
    }

    private static void Geodesic()
    {
        var p=GameSimulation.CreateDefault().FindPlanet(1);
        var grid=GeodesicGrid.For(p);
        int pentagons=0;
        for(int i=0;i<grid.Count;i++)
        {
            int degree=grid.Degree(i);
            Check(degree==5 || degree==6,"Bad valence");
            if(degree==5)pentagons++;
            var center=grid.Center(i);
            Check(grid.Nearest(center)==i,"Missing geodesic address");
            var point=PlanetGeography.SurfacePoint(p,center);
            Check(Direction(p,point).SquaredDistance(center)<1e-12,"Spherical inverse at cell "+i);
            for(int j=0;j<degree;j++)
            {
                int n=grid.Neighbor(i,j);bool back=false;
                for(int k=0;k<grid.Degree(n);k++)back|=grid.Neighbor(n,k)==i;
                Check(back,"One-way geodesic edge");
            }
        }
        Check(pentagons==12 && grid.Count==10*grid.Frequency*grid.Frequency+2,"Icosahedral topology");
    }

    private static void OpenSurfaceMovement()
    {
        foreach(var kind in new[]{UnitKind.Tank,UnitKind.SurveyBoat})
        {
            var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);
            for(int i=0;i<p.Terrain.Length;i++)p.Terrain[i]=kind==UnitKind.SurveyBoat?Waterways.Lake:0;
            int row=p.Height/2;var destination=new GridCell(6,row+3);
            var unit=new UnitState{Id=sim.State.NextEntityId++,OwnerId=1,Kind=kind,X=p.Width-6,Y=row,
                GoalX=p.Width-6,GoalY=row,Food=2,Health=Definitions.Get(kind).Health};
            p.Units.Add(unit);
            sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),ActorId=unit.Id,PlanetId=1,Kind=CommandKind.MoveUnit,X=destination.X,Y=destination.Y});
            sim.Step();
            Check(unit.Path.Count==2 && unit.DirectPath && unit.SurfacePath,"Open seam route still visits cell centers: "+kind);
            var from=Direction(p,HexGrid.ToWorld(p.Width-6,row));var to=Direction(p,HexGrid.ToWorld(destination.X,destination.Y));
            var normal=GeodesicGrid.Unit(from.Y*to.Z-from.Z*to.Y,from.Z*to.X-from.X*to.Z,from.X*to.Y-from.Y*to.X);
            for(int i=0;i<500 && unit.Order==UnitOrder.Move;i++)
            {
                var point=Direction(p,GameSimulation.GroundUnitPosition(unit));
                Check(Math.Abs(GeodesicGrid.Dot(point,normal))<1e-6,"Left the direct great circle: "+kind);
                sim.Step();
            }
            Check(unit.Order==UnitOrder.Hold && unit.X==destination.X && unit.Y==destination.Y,"Missed surface destination: "+kind);
        }
    }

    private static void FreightFootprints()
    {
        var g=GameSimulation.CreateDefault();var p=g.FindPlanet(1);
        Array.Clear(p.Terrain,0,p.Terrain.Length);p.Buildings.Clear();
        var a=new BuildingState{Id=11,X=6,Y=8,Kind=BuildingKind.Warehouse,Site=new SurfaceSite(),Built=true};
        var b=new BuildingState{Id=12,X=14,Y=8,Kind=BuildingKind.Warehouse,Site=new SurfaceSite(),Built=true};
        p.Buildings.Add(a);p.Buildings.Add(b);
        ShipmentState Trip()
        {
            var s=new ShipmentState(p){SourceId=a.Id,TargetId=b.Id,Phase=ShipmentPhase.InTransit};
            for(int x=a.X;x<=b.X;x++)s.Path.Add(new GridCell(x,a.Y));
            GameSimulation.CourierPathPosition(s,0,0);
            Check(s.Course!=null,"Missing continuous freight path");
            return s;
        }
        var open=Trip();var middle=open.Course.Position(p,.5);
        var cell=HexGrid.FromWorld(middle.X,middle.Y);var center=HexGrid.ToWorld(cell.X,cell.Y);
        var at=new SurfaceSite{OffsetX=middle.X-center.X,OffsetZ=middle.Y-center.Y};
        var shape=new SurfaceSite.Footprint(p,BuildingKind.Warehouse,cell.X,cell.Y,at);
        var clearPoint=PlanetGeography.SurfacePoint(p,shape.Offset(0,1.05));
        var clearCell=HexGrid.FromWorld(clearPoint.X,clearPoint.Y);var clearCenter=HexGrid.ToWorld(clearCell.X,clearCell.Y);
        var obstacle=new BuildingState{Id=13,X=clearCell.X,Y=clearCell.Y,Kind=BuildingKind.Warehouse,
            Site=new SurfaceSite{OffsetX=clearPoint.X-clearCenter.X,OffsetZ=clearPoint.Y-clearCenter.Y},Built=true};
        p.Buildings.Add(obstacle);var clear=Trip();
        Check(Math.Abs(open.Course.Length(p)-clear.Course.Length(p))<1e-8,"A building clear of the actual corridor caused a detour");
        obstacle.X=cell.X;obstacle.Y=cell.Y;obstacle.Site=at;var detour=Trip();
        Check(detour.Course.Points.Length>clear.Course.Points.Length,"Obstructed and clear routes used the same bends: "+detour.Course.Length(p)+" / "+clear.Course.Length(p));
        var midway=detour.Course.Position(p,.37);
        detour.ReverseDrivingPath(true);
        Check(CourierCourse.Distance(p,midway,detour.Course.Position(p,.63))<.00001,"Recall moved the courier off its driven path");
        for(int i=0;i<=100;i++)
        {
            var n=CourierCourse.Normal(p,detour.Course.Position(p,i/100.0));
            Check(!shape.Blocks(n,n,GameSimulation.GroundCourierRadius(detour)-.01),"Detour clips the physical footprint");
        }
    }

    private static void TowerConversion()
    {
        foreach(var fortification in new[]{BuildingKind.GunTower,BuildingKind.Gate})
        {
            var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);Array.Clear(p.Terrain,0,p.Terrain.Length);
            var site=SurfaceSite.Snap(p,PlanetGeography.Direction(p,9,7),60,out var cell);
            var wall=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=p.Id,Kind=BuildingKind.Wall,Site=site,X=cell.X,Y=cell.Y,
                Built=true,Health=Definitions.BuildingHealth(BuildingKind.Wall)};
            p.Buildings.Add(wall);
            string Reason(BuildingKind k)=>sim.ValidatePlacement(1,k,cell.X,cell.Y,1,site);
            Check(Reason(BuildingKind.Farm)!=null,"An ordinary building replaced a wall");
            wall.OwnerId=2;Check(Reason(fortification)!=null,"An enemy wall was replaced");wall.OwnerId=1;
            wall.Built=false;Check(Reason(fortification)!=null,"An unfinished wall was replaced");wall.Built=true;
            var costs=Definitions.Get(fortification).Cost;var hq=p.Buildings[0];
            int metal=hq.Inventory[(int)ResourceKind.Metal];int count=p.Buildings.Count;
            Check(Reason(fortification)==null,"Tower preview rejected the own wall");
            sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),Kind=CommandKind.PlaceBuilding,PlanetId=1,Building=fortification,X=cell.X,Y=cell.Y,Site=site});
            sim.Step();Check(wall.Kind==fortification && !wall.Built && p.Buildings.Count==count,"Conversion did not create exactly one building site");
            sim=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));p=sim.FindPlanet(1);wall=p.Buildings.Find(b=>b.Id==wall.Id);
            for(int ticks=0;ticks<1800 && !wall.Built;ticks++)sim.Step();
            Check(wall.Built && p.Buildings.Count==count && p.Buildings[0].Inventory[(int)ResourceKind.Metal]==metal-costs[(int)ResourceKind.Metal],
                "Construction lost the wall identity, finished for free, or failed to finish");
        }
    }

    private static void FreeSites()
    {
        var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);
        Array.Clear(p.Terrain,0,p.Terrain.Length);
        var site=SurfaceSite.Snap(p,PlanetGeography.Direction(p,9,7),60,out var cell);
        string reason=sim.ValidatePlacement(1,BuildingKind.Warehouse,cell.X,cell.Y,1,site);
        Check(reason==null,"Clear free foundation rejected: "+reason);
        sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),PlanetId=1,Kind=CommandKind.PlaceBuilding,
            Building=BuildingKind.Warehouse,X=cell.X,Y=cell.Y,Site=site});sim.Step();
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State))).FindPlanet(1);
        var building=restored.Buildings.Find(b=>b.Kind==BuildingKind.Warehouse);
        Check(building?.Site?.Yaw==60 && building.Site.OffsetX==site.OffsetX && building.Site.OnGrid(p,cell.X,cell.Y),"Placement moved on reload");
        var other=SurfaceSite.Snap(p,PlanetGeography.Direction(p,9.01,7),300,out var again);
        Check(again.Equals(cell) && other.OffsetX==site.OffsetX && other.OffsetZ==site.OffsetZ,"Pointer jitter moved the snapped site");
        reason=sim.ValidatePlacement(1,BuildingKind.Farm,again.X,again.Y,1,other);
        Check(reason!=null && reason.Contains("überlappt"),"Adjacent foundations overlap: "+reason);
        Check(sim.ValidatePlacement(1,BuildingKind.Farm,10,7,1,new SurfaceSite{Yaw=15})!=null,"Invalid rotation accepted");
        var siteBuilding=p.Buildings.Find(b=>b.Kind==BuildingKind.Warehouse);
        var grid=GeodesicGrid.ForPlacement(p);
        var route=sim.SupplyPath(1,p.Buildings[0].Id,siteBuilding.Id);
        Check(route!=null && route.Count>=2,"No supply corridor to the foundation");
        bool docked=false;
        for(int tick=0;tick<1200 && !siteBuilding.Built;tick++)
        {
            sim.Step();
            foreach(var trip in p.Shipments)
                if(trip.TargetId==siteBuilding.Id && trip.Phase==ShipmentPhase.Unloading)
                {
                    var q=GameSimulation.GroundCourierPosition(trip);
                    var shape=new SurfaceSite.Footprint(p,siteBuilding.Kind,siteBuilding.X,siteBuilding.Y,siteBuilding.Site);
                    int field=grid.Nearest(shape.Normal);bool onEdge=false;
                    for(int i=0;i<grid.Degree(field);i++)
                        onEdge|=Direction(p,q).SquaredDistance(shape.ClearEdge(SurfaceSite.EdgeBerth(grid,field,i,PlanetGrid.SurfaceRadius(p))))<1e-10;
                    for(int i=1;i<=16;i++)onEdge|=Direction(p,q).SquaredDistance(shape.ServiceSide(i,false))<1e-10;
                    Check(onEdge,"Delivery missed the building perimeter");
                    docked=true;
                }
        }
        Check(docked && siteBuilding.Built,"Freight or construction vehicle stuck at the rotated warehouse");
    }

    private static void Topology()
    {
        var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);
        Check(sim.FindPlanet(3).Terrain.Length<p.Terrain.Length && p.Terrain.Length<sim.FindPlanet(7).Terrain.Length,"Planet size ignored");
        foreach(int sx in new[]{0,3,p.Width/2,p.Width-1})
        foreach(int sy in new[]{0,2,7,p.Height-2,p.Height-1})
        {
            var cells=new Queue<GridCell>();var start=new GridCell(sx,sy);
            var depth=new Dictionary<GridCell,int>{{start,0}};cells.Enqueue(start);
            while(cells.Count>0)
            {
                var cell=cells.Dequeue();if(depth[cell]==5)continue;
                for(int d=0;d<6;d++)
                {
                    var n=PlanetGrid.Neighbor(p,cell.X,cell.Y,d);
                    Check(n.X>=0 && n.Y>=0 && n.X<p.Width && n.Y<p.Height && PlanetGrid.Adjacent(p,n,cell),"Open or one-way edge");
                    if(depth.ContainsKey(n))continue;
                    depth[n]=depth[cell]+1;cells.Enqueue(n);
                }
            }
            for(int y=0;y<p.Height;y++)for(int x=0;x<p.Width;x++)
                Check(PlanetGrid.Within(p.Width,p.Height,sx,sy,x,y,5)==depth.ContainsKey(new GridCell(x,y)),"Build reach disagrees with graph");
        }
    }

    private static GlobeDirection Direction(PlanetState p,SimPoint at)
    {return PlanetGeography.Direction(p,at.X,at.Y/HexGrid.RowHeight);}

    private static void ContinuousEdges()
    {
        var p=GameSimulation.CreateDefault().FindPlanet(1);
        for(int x=0;x<p.Width;x++)foreach(int y in new[]{0,1,p.Height-2,p.Height-1})
        for(int d=0;d<6;d++)
        {
            var a=new GridCell(x,y);var b=PlanetGrid.Neighbor(p,x,y,d);
            if(!PlanetGrid.IsCut(a,b))continue;
            var before=PlanetGrid.EdgePosition(p.Width,p.Height,a,b,.49999);
            var after=PlanetGrid.EdgePosition(p.Width,p.Height,a,b,.50001);
            Check(Direction(p,before).SquaredDistance(Direction(p,after))<1e-8,"Edge midpoint jumps "+x+","+y+" direction "+d);
            before=PlanetGrid.EdgePosition(p.Width,p.Height,a,b,.43);
            after=PlanetGrid.EdgePosition(p.Width,p.Height,a,b,.57);
            var previous=Direction(p,before);
            for(int i=1;i<=12;i++)
            {
                var current=Direction(p,PlanetGrid.SurfaceLerp(p,before,after,i/12.0));
                Check(previous.SquaredDistance(current)<.00015,"Tick interpolation left the physical edge");
                previous=current;
            }
        }
    }

    private static void WeightedRoutes()
    {
        var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);
        var source=p.Buildings[0];source.X=8;source.Y=7;
        var target=InvasionFixture.AddBuilding(sim,1,BuildingKind.Warehouse,0,0);
        double Length(GridCell a,GridCell b)
        {
            var u=Direction(p,HexGrid.ToWorld(a.X,a.Y));var v=Direction(p,HexGrid.ToWorld(b.X,b.Y));
            return 2*Math.Asin(Math.Sqrt(u.SquaredDistance(v))*.5);
        }
        var start=new GridCell(source.X,source.Y);
        bool challenged=false;
        for(int d=0;d<6;d++)
        {
            var a=PlanetGrid.Neighbor(p,start.X,start.Y,d);
            var b=PlanetGrid.Neighbor(p,start.X,start.Y,(d+1)%6);
            var end=PlanetGrid.Neighbor(p,a.X,a.Y,(d+1)%6);
            for(int i=0;i<p.Terrain.Length;i++)p.Terrain[i]=1;
            foreach(var cell in new[]{start,a,b,end})p.Terrain[cell.Y*p.Width+cell.X]=0;
            target.X=end.X;target.Y=end.Y;
            var path=sim.SupplyPath(1,source.Id,target.Id);
            double viaA=Length(start,a)+Length(a,end),viaB=Length(start,b)+Length(b,end);
            Check(path!=null && path.Count==3,"Missing two-edge route");
            Check(Length(start,path[1])+Length(path[1],end)<=Math.Min(viaA,viaB)+1e-10,"Wrong spherical corridor");
            challenged|=d<5 && viaA>viaB+1e-5;
        }
        Check(challenged,"Fixture must distinguish metric routing from neighbour order");
    }

    private static void BuildRadius()
    {
        var s=GameSimulation.CreateDefault();var p=s.FindPlanet(1);
        var hq=p.Buildings[0];hq.X=4;hq.Y=8;hq.Site=SurfaceSite.ForSample(p,hq.X,hq.Y);
        Array.Clear(p.Terrain,0,p.Terrain.Length);
        const BuildingKind kind=BuildingKind.SolarPlant;
        Check(s.ValidatePlacement(1,kind,9,8)==null && s.ValidatePlacement(1,kind,10,8)==GameSimulation.BuildRadiusMessage,"Five/six boundary");
        var anchor=InvasionFixture.AddBuilding(s,p.Id,BuildingKind.Wall,9,8);
        Check(s.ValidatePlacement(1,kind,14,8)==null,"Expansion from a second building");
        anchor.Built=false;Check(s.ValidatePlacement(1,kind,14,8)==GameSimulation.BuildRadiusMessage,"Blueprint extended reach");
        anchor.Built=true;anchor.OwnerId=2;Check(s.ValidatePlacement(1,kind,14,8)==GameSimulation.BuildRadiusMessage,"Enemy extended reach");
        anchor.OwnerId=1;anchor.Destroyed=true;Check(s.ValidatePlacement(1,kind,14,8)==GameSimulation.BuildRadiusMessage,"Ruin extended reach");
        anchor.Destroyed=false;
        long id=s.NextCommandId();
        s.Enqueue(new SimCommand{Id=id,IssuerId=1,PlanetId=1,Kind=CommandKind.PlaceBuilding,Building=kind,X=14,Y=8});
        anchor.Deconstructing=true;s.Step();
        Check(s.State.CommandResults.Find(r=>r.CommandId==id).Code=="OutsideBuildRadius" &&
            !p.Buildings.Exists(b=>b.X==14&&b.Y==8) && hq.ReservedOutgoing[2]==0,"Execution reserved goods after losing the anchor");
    }

    private static void SeamTransit()
    {
        foreach(bool polar in new[]{false,true})
        {
            var sim=GameSimulation.CreateDefault();var p=sim.FindPlanet(1);
            Array.Clear(p.Terrain,0,p.Terrain.Length);Array.Clear(p.OreRemaining,0,p.OreRemaining.Length);
            var hq=p.Buildings[0];hq.X=polar?6:1;hq.Y=polar?0:8;hq.Site=SurfaceSite.ForSample(p,hq.X,hq.Y);
            var goal=new GridCell(p.Width-1-hq.X,hq.Y);
            Check(sim.IsCellVisible(p,1,goal.X,goal.Y),"Sensor blind spot at chart cut");
            Check(sim.ValidatePlacement(1,BuildingKind.SolarPlant,goal.X,goal.Y)==null,"Paid site across seam rejected");
            sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),PlanetId=1,Kind=CommandKind.PlaceBuilding,Building=BuildingKind.SolarPlant,X=goal.X,Y=goal.Y});
            bool freight=false,builder=false;
            for(int i=0;i<1500;i++)
            {
                sim.Step();
                foreach(var trip in p.Shipments)
                    if(PlanetGrid.HasCut(trip.Path))
                    {
                        if(trip.Amount>0)freight=true;
                        if(GameSimulation.IsConstructionVehicle(trip))builder=true;
                    }
                if(p.Buildings.Count==2 && p.Buildings[1].Built && p.Shipments.Count==0)break;
            }
            Check(freight && builder && p.Buildings[1].Built && p.ConsumedTotals[2]==8,"Physical construction failed at chart edge");
            SaveCodec.Validate(sim.State);
            var start=new GridCell(polar?12:0,polar?0:12);
            var end=PlanetGrid.Neighbor(p,start.X,start.Y,polar?4:3);
            var tank=new UnitState{Id=sim.State.NextEntityId++,OwnerId=1,Kind=UnitKind.Tank,
                X=start.X,Y=start.Y,GoalX=start.X,GoalY=start.Y,Health=Definitions.Get(UnitKind.Tank).Health,Food=2};
            p.Units.Add(tank);
            sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),PlanetId=1,ActorId=tank.Id,Kind=CommandKind.MoveUnit,X=end.X,Y=end.Y});
            sim.Step(2);
            Check(tank.Path.Count==2 && tank.PathDistance>0 && tank.PathDistance<1,"Tank did not use the immediate neighbour");
            var copy=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
            sim.Step(40);copy.Step(40);
            Check(HexGrid.Distance(tank.X,tank.Y,end.X,end.Y)<.000001 && tank.Order==UnitOrder.Hold,
                "Tank did not arrive: "+polar+" "+tank.X+","+tank.Y+" "+tank.Status+" progress "+tank.PathDistance);
            Check(SaveCodec.ToJson(sim.State)==SaveCodec.ToJson(copy.State),"Movement across cut did not resume exactly, polar="+polar);
        }
    }
}
