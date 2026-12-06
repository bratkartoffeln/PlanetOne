using System;
using PlanetOne.Core;

internal static class SupplyNetworkTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("Depot parking, physical collection, independent onward delivery and return",HomeFleet);
        run("Ordinary producers receive an empty depot courier before loading",DepotPickup);
        run("Recruitment counts local, inbound and reachable free supplies exactly once",RecruitmentSupply);
        run("Free logistics builds a roadless site through real paid deliveries",Build);
        run("Terrain barriers reject construction without reserving unreachable goods",Reject);
        run("Actual transport wear saves exactly and fades without changing goods",Persistence);
        run("Ten recent passes form mud; the fifty-first paves the actual route until local removal",RoadLifecycle);
    }
    private static void Check(bool value,string message){if(!value)throw new Exception(message);}
    private static GameSimulation Fixture()
    {
        var s=GameSimulation.CreateDefault();var p=s.FindPlanet(1);
        Array.Clear(p.Roads,0,p.Roads.Length);Array.Clear(p.Terrain,0,p.Terrain.Length);return s;
    }
    private static BuildingState BuildSite(GameSimulation s)
    {
        s.Enqueue(new SimCommand{Id=s.NextCommandId(),PlanetId=1,Kind=CommandKind.PlaceBuilding,Building=BuildingKind.SolarPlant,X=11,Y=9});s.Step();
        var site=s.FindPlanet(1).Buildings.Find(b=>b.X==11&&b.Y==9);Check(site!=null,"Roadless paid site rejected");return site;
    }
    private static void Build()
    {
        var s=Fixture();var p=s.FindPlanet(1);p.Terrain[7*p.Width+10]=1;
        Check(s.ValidatePlacement(1,BuildingKind.SolarPlant,11,9)==null,"Reachable roadless site is not buildable");
        var site=BuildSite(s);bool physical=false;
        for(int i=0;i<4000&&!site.Built;i++){s.Step();physical|=p.Shipments.Exists(c=>c.Amount>0&&c.Phase==ShipmentPhase.InTransit);}
        Check(site.Built&&physical,"Real materials and builder did not reach the site");
        Check(Array.TrueForAll(p.Roads,r=>!r)&&p.ConsumedTotals[2]==8&&p.ConsumedTotals[3]==2,"Logistics painted roads or changed construction costs");
        Check(p.Trails.Count>0,"Real traffic left no usage trace");SaveCodec.Validate(s.State);
    }
    private static void Reject()
    {
        var s=Fixture();var p=s.FindPlanet(1);LogisticsBarrier.Column(p,10);
        Check(s.ValidatePlacement(1,BuildingKind.SolarPlant,11,9)!=null,"Barrier was ignored");
        s.Enqueue(new SimCommand{Id=s.NextCommandId(),PlanetId=1,Kind=CommandKind.PlaceBuilding,Building=BuildingKind.SolarPlant,X=11,Y=9});s.Step();
        Check(p.Buildings.Count==1&&p.Shipments.Count==0&&p.Deliveries.Count==0&&p.Trails.Count==0,"Rejected construction created traffic or traces");
        Check(p.Buildings[0].Inventory[2]==100&&p.Buildings[0].Inventory[3]==40&&Array.TrueForAll(p.Buildings[0].ReservedOutgoing,x=>x==0),"Unreachable construction consumed or reserved stock");
    }
    private static void HomeFleet()
    {
        var s=Fixture();var p=s.FindPlanet(1);var hq=p.Buildings[0];
        var warehouse=new BuildingState{Id=s.State.NextEntityId++,PlanetId=p.Id,Kind=BuildingKind.Warehouse,X=13,Y=8,Built=true};
        p.Buildings.Add(warehouse);s.Step();
        Check(hq.Couriers.Count==4 && warehouse.Couriers.Count==2,"Expected dedicated and reserve vehicles");
        for(int i=0;i<3;i++)
        {
            hq.ReservedOutgoing[2]+=2;warehouse.ReservedIncoming[2]+=2;
            p.Deliveries.Add(new DeliveryOrder{Id=s.State.NextEntityId++,SourceId=hq.Id,TargetId=warehouse.Id,Resource=ResourceKind.Metal,Amount=2});
        }
        s.Step();
        Check(p.Shipments.Count==1 && p.Shipments[0].CourierId==hq.Couriers[0] && p.Deliveries.Count==2,"Only one dispatch per source and receiving building");
        var third=new BuildingState{Id=s.State.NextEntityId++,PlanetId=p.Id,Kind=BuildingKind.Warehouse,X=11,Y=9,Built=true};
        p.Buildings.Add(third);
        var first=p.Shipments[0];
        for(int i=0;i<400 && first.Phase!=ShipmentPhase.Unloading;i++)s.Step();
        Check(first.Phase==ShipmentPhase.Unloading,"Courier never reached first dock");
        warehouse.Inventory[3]=3;warehouse.ReservedOutgoing[3]=3;third.ReservedIncoming[3]=3;
        p.Deliveries.Add(new DeliveryOrder{Id=s.State.NextEntityId++,SourceId=warehouse.Id,TargetId=third.Id,Resource=ResourceKind.Parts,Amount=3});
        for(int i=0;i<100 && first.Phase!=ShipmentPhase.Returning;i++)s.Step();
        Check(first.Phase==ShipmentPhase.Returning && GameSimulation.CourierDestination(first)==hq.Id &&
            p.Shipments.Exists(t=>t.TargetId==third.Id && t.HomeId==warehouse.Id && t.CourierId!=first.CourierId),"Courier skipped parking or warehouse failed to dispatch its own vehicle");
        SaveCodec.Validate(s.State);int metal=hq.Inventory[2]+warehouse.Inventory[2];var vehicle=warehouse.Couriers[0];
        var resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        bool bothDirections=false;
        for(int i=0;i<2000 && (p.Shipments.Count>0 || p.Deliveries.Count>0);i++)
        {
            s.Step();resumed.Step();
            int incoming=p.Shipments.FindAll(t=>t.Amount>0 && t.TargetId==warehouse.Id).Count;
            int outgoing=p.Shipments.FindAll(t=>t.Amount>0 && t.SourceId==warehouse.Id).Count;
            Check(incoming<=1 && outgoing<=1,"Two cargo orders occupied the same direction");
            bothDirections|=incoming==1 && outgoing==1;
        }
        Check(bothDirections && SaveCodec.ToJson(s.State)==SaveCodec.ToJson(resumed.State),"Opposite directions or saved depot return did not complete identically");
        Check(third.Inventory[3]==3 && third.ReservedIncoming[3]==0 && warehouse.ReservedOutgoing[3]==0 && warehouse.Inventory[2]==6,"Follow-on load or queued deliveries lost cargo");
        Check(p.Shipments.Count==0 && hq.Inventory[2]+warehouse.Inventory[2]==metal,"Transfer failed to dock or changed stocks");
        s.Enqueue(new SimCommand{Id=s.NextCommandId(),PlanetId=1,Kind=CommandKind.DemolishBuilding,TargetId=warehouse.Id});
        s.Step();
        Check(hq.Couriers.Contains(vehicle) && p.Shipments.Exists(t=>t.CourierId==vehicle && t.HomeId==hq.Id),"Demolished garage lost or teleported its vehicle");
        for(int i=0;i<1000 && p.Buildings.Contains(warehouse);i++)
        {s.Step();Check(!p.Shipments.Exists(t=>t.Phase==ShipmentPhase.Returning && GameSimulation.CourierDestination(t)==warehouse.Id),"Empty return to removed garage");}
        Check(!p.Buildings.Contains(warehouse) && hq.Couriers.Count==6,"Salvage did not finish with transferred fleet");
        SaveCodec.Validate(s.State);
    }
    private static void DepotPickup()
    {
        var g=Fixture();var p=g.FindPlanet(1);var hq=p.Buildings[0];
        var mine=InvasionFixture.AddBuilding(g,1,BuildingKind.Mine,15,8);
        var works=InvasionFixture.AddBuilding(g,1,BuildingKind.Smelter,19,8);
        mine.Enabled=false;works.Enabled=false;
        mine.Inventory[1]=mine.ReservedOutgoing[1]=works.ReservedIncoming[1]=3;
        p.Deliveries.Add(new DeliveryOrder{Id=g.State.NextEntityId++,SourceId=mine.Id,TargetId=works.Id,Resource=ResourceKind.Ore,Amount=3});
        g.Step();
        var trip=p.Shipments[0];
        Check(mine.Couriers==null && works.Couriers==null && trip.ApproachingSource && trip.HomeId==hq.Id &&
            trip.Path[0].Equals(new GridCell(hq.X,hq.Y)) && mine.Inventory[1]==3,"Collection skipped the trip from the parking depot");
        var loaded=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(g.State)));
        bool returning=false;
        for(int i=0;i<2000 && p.Shipments.Count>0;i++)
        {
            g.Step();loaded.Step();
            returning|=trip.Phase==ShipmentPhase.Returning && GameSimulation.CourierDestination(trip)==hq.Id;
        }
        Check(returning && p.Shipments.Count==0 && works.Inventory[1]==3 && SaveCodec.ToJson(g.State)==SaveCodec.ToJson(loaded.State),"Return or saved pickup diverged");
    }
    private static void RecruitmentSupply()
    {
        var sim=Fixture();var p=sim.FindPlanet(1);var depot=p.Buildings[0];
        var factory=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=p.Id,Kind=BuildingKind.VehicleFactory,X=14,Y=8,Built=true};
        p.Buildings.Add(factory);
        int parts=(int)ResourceKind.Parts;
        depot.Inventory[parts]=19;depot.ReservedOutgoing[parts]=7;
        factory.Inventory[parts]=2;factory.ReservedIncoming[parts]=4;
        Check(GameSimulation.RecruitmentSupply(p,factory)[parts]==18,"Reachable supplies or reservations double counted");
        LogisticsBarrier.Column(p,12);
        Check(GameSimulation.RecruitmentSupply(p,factory)[parts]==6,"Unreachable free stock shown as available");
    }
    private static void RoadLifecycle()
    {
        var g=Fixture();var p=g.FindPlanet(1);var a=new GridCell(12,9);var b=PlanetGrid.Neighbor(p,a.X,a.Y,0);
        void Pass(int number)
        {
            var s=new ShipmentState();
            s.Path.Add(number%2==1?a:b);s.Path.Add(number%2==1?b:a);
            for(int i=1;i<=16;i++)
            {
                g.State.Tick++;
                g.RecordGroundTrail(p,s,i/16.0,.0625);s.DistanceTravelled=i/16.0;
            }
        }
        for(int i=1;i<=9;i++)Pass(i);
        var strips=p.Trails[0].Strokes;
        Check(strips.Count==2 && strips.TrueForAll(s=>s.Passes==9 && s.RoadStrength(g.State.Tick)==0),"Early mud, duplicate counts or independent reverse lanes");
        Pass(10);
        Check(strips.TrueForAll(s=>s.Mud && !s.Asphalt && s.RoadStrength(g.State.Tick)>0),"Tenth passage did not expose mud");
        for(int i=11;i<=50;i++)Pass(i);
        Check(strips.TrueForAll(s=>s.Passes==50 && !s.Asphalt),"Asphalt appeared before the fifty-first traversal");
        Pass(51);
        g=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(g.State)));p=g.FindPlanet(1);strips=p.Trails[0].Strokes;
        Check(strips.TrueForAll(s=>s.Asphalt && s.RoadStrength(g.State.Tick+10000000)==1),"Pavement faded or was lost in the snapshot");
        var at=strips[0].Middle;var site=SurfaceSite.Snap(p,CourierCourse.Normal(p,at),0,out var cell);
        Check(GameSimulation.RoadAtField(p,cell.X,cell.Y,site,g.State.Tick),"Paved field could not be picked");
        string pavedSave=SaveCodec.ToJson(g.State);
        var over=new GameSimulation(SaveCodec.FromJson(pavedSave));var colony=over.FindPlanet(1);
        var grid=GeodesicGrid.ForPlacement(colony);
        int targetField=grid.Nearest(CourierCourse.Normal(colony,at));
        int neighbour=grid.Neighbor(targetField,0);
        int anchorField=grid.Neighbor(neighbour,0);
        if(anchorField==targetField)anchorField=grid.Neighbor(neighbour,1);
        var anchor=SurfaceSite.Snap(colony,grid.Center(anchorField),0,out var nearCell);
        InvasionFixture.AddBuilding(over,1,BuildingKind.Warehouse,nearCell.X,nearCell.Y).Site=anchor;
        over.Enqueue(new SimCommand{Id=over.NextCommandId(),PlanetId=1,IssuerId=1,Kind=CommandKind.PlaceBuilding,
            Building=BuildingKind.SolarPlant,X=cell.X,Y=cell.Y,Site=site});over.Step();
        Check(over.State.CommandResults[over.State.CommandResults.Count-1].Success && !GameSimulation.RoadAtField(colony,cell.X,cell.Y,site,over.State.Tick),
            "An accepted building order failed to clear pavement under its field: "+over.State.CommandResults[over.State.CommandResults.Count-1].Message);
        var bombard=new GameSimulation(SaveCodec.FromJson(pavedSave));var underFire=bombard.FindPlanet(1);
        var gun=InvasionFixture.AddUnit(bombard,1,1,UnitKind.Artillery,a.X-2,a.Y);
        bombard.Step();
        Check(GameSimulation.RoadAtField(underFire,a.X,a.Y,null,bombard.State.Tick),"Missing paved bombardment target");
        bombard.Enqueue(new SimCommand{Id=bombard.NextCommandId(),PlanetId=1,IssuerId=1,ActorId=gun.Id,Kind=CommandKind.AttackPosition,X=a.X,Y=a.Y});
        bombard.Step(20);
        Check(bombard.State.CommandResults[bombard.State.CommandResults.Count-1].Success && !GameSimulation.RoadAtField(underFire,a.X,a.Y,null,bombard.State.Tick),
            "Artillery left the directly hit pavement intact");
        g.Enqueue(new SimCommand{Id=g.NextCommandId(),PlanetId=1,IssuerId=1,Kind=CommandKind.RemoveRoad,X=cell.X,Y=cell.Y,Site=site});g.Step();
        Check(g.State.CommandResults[g.State.CommandResults.Count-1].Success && !GameSimulation.RoadAtField(p,cell.X,cell.Y,site,g.State.Tick),
            "Explicit field demolition retained pavement: "+g.State.CommandResults[g.State.CommandResults.Count-1].Message+" pieces="+strips.Count);
        SaveCodec.Validate(g.State);
        var sporadic=new TrailStroke{Wear=.5};
        for(int i=0;i<60;i++)sporadic.Cross(i*((long)(TrailStroke.TrafficWindowSeconds/Definitions.TickSeconds)+1));
        Check(!sporadic.Mud && !sporadic.Asphalt,"Infrequent traffic formed a road");
    }

    private static void Persistence()
    {
        var s=Fixture();var p=s.FindPlanet(1);BuildSite(s);
        for(int i=0;i<1000&&p.Trails.Count==0;i++)s.Step();
        Check(p.Trails.Count>0,"No moving courier was observed");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));s.Step(600);restored.Step(600);
        Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(restored.State),"Traffic or wear diverged after save/load");
        var trail=p.Trails[0];Check(trail.Strength(trail.LastTick)>0&&trail.Strength(trail.LastTick+(long)Math.Ceiling(1800/Definitions.TickSeconds))==0,"Unused traces do not fade");
        string before=SaveCodec.ToJson(s.State);foreach(var trace in p.Trails)trace.Strength(s.State.Tick+100000);
        Check(before==SaveCodec.ToJson(s.State),"Reading visual wear mutated goods or simulation");
    }
}
