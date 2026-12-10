using System;
using System.IO;
using PlanetOne.Core;

internal static class SpaceTests
{
    internal static void Register(Action<string, Action> run)
    {
        run("M4 ship construction uses couriers time crew and technology", Construction);
        run("M4 moving moon guard escort and faction knowledge remain physical", Navigation);
        run("M4 free flight discovers previously unknown worlds through sensors", Exploration);
        run("M4 colony consumes exactly one ship with its actual manifest", Colonization);
        run("M4 concurrent freight reserves partial amounts and protects exports", Reservations);
        run("M4 loading unloading berth and power constrain physical transfers", Transfers);
        run("M21 freight physically skirts visible weapons and delivers the reserved cargo", SafePassage);
        run("M21 escort and breakthrough policies preserve orders, cargo and faction knowledge", EscortPassage);
        run("M4 cancel before and after loading preserves actual cargo", Cancellation);
        run("M4 lost ships and captured ports never duplicate or deliver to enemies", Loss);
        run("M4 automatic demand counts promised cargo and fixed routes repeat", Automatic);
        run("M4 research prerequisites materials laboratory loss and unlocks", Research);
        run("M4 technology graph rejects missing references and cycles", Graph);
        run("M19 lab unlocks accelerated training for its faction and retains it on load", TrainingResearch);
        run("M19 cargo research accelerates a physical laboratory delivery", CargoHandling);
        run("M4 space saves migrate and preserve exact freight continuation", Persistence);
        run("M4 paid ship cancellation recovers crew and materials only once", CancelConstruction);
        run("M4 full destinations release capacity after real space becomes available", FullDestination);
        run("M4 regular economy finances colonization crystals electronics and sensors", FullEconomy);
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Wait(GameSimulation s, Func<bool> done, int ticks = 24000)
    { for (int i = 0; i < ticks && !done(); i++) s.Step(); if (!done()) { foreach(var p in s.State.Planets) foreach(var b in p.Buildings) Console.WriteLine(p.Name+" "+b.Kind+" "+b.Status+" inv="+string.Join(",",b.Inventory)+" in="+string.Join(",",b.ReservedIncoming)+" out="+string.Join(",",b.ReservedOutgoing)); Console.WriteLine("research="+s.State.Factions[0].Research.Status); } Check(done(), "Timeout: " + s.State.LastMessage); }
    private static bool Cmd(GameSimulation s, CommandKind kind, long actor = 0, long target = 0, int planet = 1, int value = 0, int amount = 0, int min = 0, int reserve = 0, int x = 0, bool flag = false)
    { s.Enqueue(new SimCommand { Id = s.NextCommandId(), Kind = kind, ActorId = actor, TargetId = target, PlanetId = planet, IntValue = value, Amount = amount, Minimum = min, Reserve = reserve, X = x, BoolValue = flag }); s.Step(); return s.State.CommandResults[s.State.CommandResults.Count - 1].Success; }
    private static BuildingState Add(GameSimulation s, int planet, BuildingKind kind, int x, int y)
    { var b = new BuildingState { Id = s.State.NextEntityId++, PlanetId = planet, Kind = kind, X = x, Y = y, Built = true, Health = Definitions.BuildingHealth(kind) }; s.FindPlanet(planet).Buildings.Add(b); return b; }
    private static GameSimulation Fixture(out BuildingState a, out BuildingState b)
    {
        var s = GameSimulation.CreateDefault(); s.State.SpaceTestFixture = true;
        a = Add(s, 1, BuildingKind.Spaceport, 9, 5); b = Add(s, 2, BuildingKind.Spaceport, 9, 5);
        a.Inventory[2] = 100; a.Supply.ExportReserve[2] = 20; s.Step(); return s;
    }
    private static ShipState Ship(GameSimulation s, ShipKind kind = ShipKind.Freighter)
    { SimPoint pt; Check(s.TrySpaceSpawn(kind,1,s.GetOrbitPosition(1),out pt),"No free test berth"); var d = Definitions.Ships[(int)kind]; var ship = new ShipState { Id = s.State.NextEntityId++, OwnerId = 1, Kind = kind, X = pt.X, Y = pt.Y, Altitude=pt.Z, Crew = d.Crew, Cargo = (int[])d.ColonyCargo.Clone() }; s.State.Ships.Add(ship); return ship; }
    private static GameSimulation ThreatenedDelivery(out ShipState ship, out ShipState enemy, out BuildingState port)
    {
        BuildingState source;
        var game=Fixture(out source,out port);
        var carrier=Ship(game);
        Check(Cmd(game,CommandKind.AssignFreight,carrier.Id,source.Id,2,2,12),"Dispatch failed");
        Wait(game,()=>carrier.Rocket!=null);
        var export=carrier.Rocket;
        Check(Cmd(game,CommandKind.SetFreightSafety,carrier.Id,value:(int)FreightSafety.WaitForEscort) && carrier.Rocket==export,"Changing safety interrupted loading");
        Check(Cmd(game,CommandKind.SetFreightSafety,carrier.Id,value:(int)FreightSafety.Detour),"Could not resume default policy");
        Wait(game,()=>carrier.Cargo[2]==12 && carrier.Rocket==null);
        var goal=game.GetOrbitPosition(port.PlanetId);
        double radius=Math.Sqrt(goal.X*goal.X+goal.Y*goal.Y);
        double dx=goal.X/radius,dy=goal.Y/radius;
        carrier.X=goal.X+9*dx; carrier.Y=goal.Y+9*dy;
        carrier.TrafficGoalSet=false; carrier.StationPlanetId=0;
        carrier.VelocityX=carrier.VelocityY=0;
        enemy=InvasionFixture.AddShip(game,2,2,ShipKind.Corvette);
        enemy.Order=ShipOrder.Hold; enemy.TrafficGoalSet=false;
        enemy.X=goal.X+4.5*dx; enemy.Y=goal.Y+4.5*dy;
        game.State.Relations[0].Relation=RelationKind.War;
        ship=carrier;
        return game;
    }

    private static void SafePassage()
    {
        ShipState ship,enemy; BuildingState port;
        var game=ThreatenedDelivery(out ship,out enemy,out port);
        double nearest=double.MaxValue;
        bool detoured=false;
        for(int i=0;i<3000 && ship.Freight!=null;i++)
        {
            game.Step();
            detoured|=ship.Status.Contains("Umfliegt");
            double x=ship.X-enemy.X,y=ship.Y-enemy.Y;
            nearest=Math.Min(nearest,Math.Sqrt(x*x+y*y));
        }
        Check(detoured && nearest>Definitions.SpaceWeapons[(int)enemy.Kind].Range,"Freighter entered known range: "+nearest);
        Check(ship.Freight==null && port.Inventory[2]==12 && port.ReservedIncoming[2]==0 && ship.Cargo[2]==0,"Safe detour did not deliver exactly once");
    }

    private static void EscortPassage()
    {
        ShipState ship,enemy; BuildingState port;
        var game=ThreatenedDelivery(out ship,out enemy,out port);
        var policy=CommandKind.SetFreightSafety;
        Check(!Cmd(game,policy,ship.Id,value:99) && !Cmd(game,policy,enemy.Id,value:2),"Invalid policy or foreign control accepted");
        Check(Cmd(game,policy,ship.Id,value:(int)FreightSafety.WaitForEscort),"Could not change active delivery");
        game.Step(20);
        double x=ship.X,y=ship.Y;
        game.Step(10);
        Check(ship.X==x && ship.Y==y && ship.Status.Contains("wartet") && ship.Cargo[2]==12 && port.ReservedIncoming[2]==12,"Waiting changed cargo or position");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        var saved=restored.State.Ships.Find(s=>s.Id==ship.Id);
        restored.Step();
        Check(saved.Safety==FreightSafety.WaitForEscort && saved.Cargo[2]==12 && saved.X==x && saved.Y==y,"Waiting policy did not survive load");
        var goal=restored.GetOrbitPosition(2);
        var observed=restored.State.Ships.Find(s=>s.Id==enemy.Id);
        observed.X=goal.X;observed.Y=goal.Y;
        Check(Cmd(restored,policy,saved.Id,value:(int)FreightSafety.Detour) && saved.Status.Contains("freie Passage") && saved.Rocket==null,"Threatened destination allowed an unsafe detour");
        Check(Cmd(restored,policy,saved.Id,value:(int)FreightSafety.WaitForEscort),"Could not restore waiting policy");
        var escort=InvasionFixture.AddShip(game,2,1,ShipKind.Corvette);
        escort.Order=ShipOrder.Hold; escort.X=x+.35; escort.Y=y;
        Check(!Cmd(game,policy,escort.Id,value:1) && ship.X==x && ship.Y==y,"Unassigned ship counted as escort");
        Check(Cmd(game,CommandKind.EscortShip,escort.Id,ship.Id) && (ship.X!=x || ship.Y!=y),"Assigned local escort did not release carrier");
        // A stale sighting must not hold the carrier after the actual contact leaves sensor range.
        double dx=saved.X-goal.X,dy=saved.Y-goal.Y;
        saved.X=goal.X+3*dx;saved.Y=goal.Y+3*dy;
        observed.X=goal.X+1.6*dx;observed.Y=goal.Y+1.6*dy;observed.StationPlanetId=0;
        Check(restored.IsShipVisible(1,observed),"Previously surveyed route lost its contact");
        double encounterX=observed.X,encounterY=observed.Y;
        observed.X=200;observed.Y=200;
        Check(!restored.IsShipVisible(1,observed),"Unexplored contact leaked");
        x=saved.X;y=saved.Y;restored.Step();
        Check(saved.X!=x || saved.Y!=y,"Hidden contact blocked shipping");
        Check(Cmd(restored,policy,saved.Id,value:(int)FreightSafety.Proceed),"Risk override rejected");
        observed.X=encounterX;observed.Y=encounterY;
        observed.Ammunition=1;
        Wait(restored,()=>saved.Freight==null);
        Check(restored.FindBuilding(port.Id).Inventory[2]==12 && saved.Health<100,"Risky run skipped combat or lost cargo");
    }
    private static void Construction()
    {
        var s = GameSimulation.CreateDefault(); s.State.Factions[0].Research.Completed.Add(Technology.Transport);
        s.Enqueue(new SimCommand { Id = s.NextCommandId(), PlanetId = 1, Kind = CommandKind.PlaceBuilding, Building = BuildingKind.Spaceport, X = 9, Y = 5 });
        Wait(s, () => s.FindPlanet(1).Buildings.Exists(b => b.Kind == BuildingKind.Spaceport && b.Built));
        var port = s.FindPlanet(1).Buildings.Find(b => b.Kind == BuildingKind.Spaceport);
        Check(!Cmd(s, CommandKind.BuildShip, target: port.Id, value: 1), "Locked colony ship allowed");
        int before = s.FindPlanet(1).Population;
        Check(Cmd(s, CommandKind.BuildShip, target: port.Id), "Freighter rejected"); Check(s.State.Ships.Count == 0 && !port.ShipBuildPaid, "Build skipped material delivery");
        Wait(s, () => s.State.Ships.Count == 1); Check(s.FindPlanet(1).Population == before - 2, "Crew not paid");
        s.Step(400); Check(s.State.Ships.Count == 1, "Ship duplicated"); SaveCodec.Validate(s.State);
    }
    private static void Navigation()
    {
        var s = GameSimulation.CreateDefault(); var ship = Ship(s); var follower = Ship(s);
        Check(Cmd(s, CommandKind.FlyShip, ship.Id, planet: 3), "Known moon inaccessible");
        Cmd(s, CommandKind.EscortShip, follower.Id, ship.Id);
        double x = ship.X, y = ship.Y; s.Step(); Check(Math.Abs(ship.X-x) + Math.Abs(ship.Y-y) < 0.5, "Movement teleported");
        s.Step(1200); var moon = s.GetOrbitPosition(3); Check(Math.Abs(ship.X-moon.X) < 0.2 && Math.Abs(ship.Y-moon.Y) < 0.2, "Missed moving moon");
        double escortDistance=Math.Sqrt((ship.X-follower.X)*(ship.X-follower.X)+(ship.Y-follower.Y)*(ship.Y-follower.Y));
        Check(escortDistance>=Definitions.ShipRadius(ship.Kind)+Definitions.ShipRadius(follower.Kind)+Definitions.SpaceTrafficGap-.000001 && escortDistance<1.5, "Escort failed to retain a nearby physically separate slot");
        Check(!Cmd(s, CommandKind.EscortShip, ship.Id, follower.Id), "Escort cycle accepted");
        var enemy = Ship(s); enemy.OwnerId = 2; enemy.X = 200; enemy.Y = 200;
        Check(!s.IsShipVisible(1, enemy), "Hidden enemy revealed"); enemy.X = ship.X; enemy.Y = ship.Y; s.Step();
        var sight = s.State.SpaceSightings.Find(v => v.ShipId == enemy.Id && v.FactionId == 1); Check(sight != null, "No legitimate sight");
        double old = sight.X; enemy.X = 200; s.Step(5); Check(sight.X == old, "Stale sight tracks hidden ship"); SaveCodec.Validate(s.State);
    }
    private static void Colonization()
    {
        var s = GameSimulation.CreateDefault(); var ship = Ship(s, ShipKind.ColonyShip); var moon = s.FindPlanet(3);
        Check(!Cmd(s, CommandKind.Colonize, ship.Id, planet: 3), "Distant colony teleported");
        Cmd(s, CommandKind.FlyShip, ship.Id, planet: 3); s.Step(1200);
        Check(Cmd(s, CommandKind.Colonize, ship.Id, planet: 3), "Colonization failed");
        Check(ship.Consumed && ship.Cargo[2] == 0 && moon.Population == 12 && moon.Buildings[0].Inventory[2] == 80, "Manifest duplicated or wrong population");
        var hq=moon.Buildings[0];
        Check(hq.Site!=null && hq.Site.OnGrid(moon,hq.X,hq.Y),"Colony founded between placement fields");
        var expected=SurfaceSite.Position(hq.X,hq.Y,hq.Site);
        hq.Site=null; // Before 1.0.74 the colony ship persisted only its survey cell.
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State))).FindPlanet(moon.Id);
        var saved=restored.Buildings[0];
        Check(saved.Id==hq.Id && saved.Site!=null && saved.Site.OnGrid(restored,saved.X,saved.Y) &&
            (SurfaceSite.Position(saved.X,saved.Y,saved.Site)-expected).LengthSquared<1e-14 &&
            saved.Inventory[2]==80,"Restored founding site differs from a newly founded colony");
        Check(!Cmd(s, CommandKind.Colonize, ship.Id, planet: 3) && moon.Buildings.Count == 1, "Repeated founding duplicated colony"); SaveCodec.Validate(s.State);
    }
    private static void Reservations()
    {
        BuildingState a,b; var s=Fixture(out a,out b); var first=Ship(s); var second=Ship(s); var third=Ship(s);
        Cmd(s,CommandKind.AssignFreight,first.Id,a.Id,2,2,40); Cmd(s,CommandKind.AssignFreight,second.Id,a.Id,2,2,40);
        Check(!Cmd(s,CommandKind.AssignFreight,third.Id,a.Id,2,2,40),"Export reserve consumed");
        Check(a.ReservedOutgoing[2]==80 && b.ReservedIncoming[2]==80 && first.Cargo[2]==0,"Reservation duplicated or preloaded"); SaveCodec.Validate(s.State);
        Cmd(s,CommandKind.CancelFreight,second.Id); a.Inventory[2]=70;
        Check(Cmd(s,CommandKind.AssignFreight,third.Id,a.Id,2,2,40) && third.Freight.Amount==10,"Partial order ignored reservation"); SaveCodec.Validate(s.State);
    }
    private static void Transfers()
    {
        BuildingState a,b; var s=Fixture(out a,out b); var ship=Ship(s); var other=Ship(s);
        Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,10); Cmd(s,CommandKind.AssignFreight,other.Id,a.Id,2,2,10);
        for(int i=0;i<40;i++)
        {
            double first=ship.Freight.Progress,second=other.Freight.Progress;s.Step();
            Check(!(ship.Freight.Progress>first && other.Freight.Progress>second),"Port processed two physical berth transfers in one tick");
        }
        Check(ship.Cargo[2]==0 && other.Cargo[2]==0 && ship.Freight.Progress+other.Freight.Progress>0,"Instant load or no physical loading");
        a.Enabled=false;
        // A launched rocket may finish its flight before it needs power for the handover.
        s.Step();var flight=ship.Rocket??other.Rocket;
        for(int i=0;i<2000 && flight!=null && flight.Loaded && flight.Progress<.8;i++)s.Step();
        Check(ship.Cargo[2]==0 && other.Cargo[2]==0,"Disabled port completed a handover");
        double progress=ship.Freight.Progress,otherProgress=other.Freight.Progress;s.Step(20);
        Check(ship.Freight.Progress==progress && other.Freight.Progress==otherProgress,"Unpowered port continued handling");a.Enabled=true;
        Wait(s,()=>ship.Freight==null && other.Freight==null); Check(b.Inventory[2]==20 && a.Inventory[2]==80,"Physical transfer totals wrong"); SaveCodec.Validate(s.State);
    }
    private static void Cancellation()
    {
        BuildingState a,b; var s=Fixture(out a,out b); var ship=Ship(s);
        Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,20); Cmd(s,CommandKind.CancelFreight,ship.Id);
        Check(a.Inventory[2]==100 && a.ReservedOutgoing[2]==0 && b.ReservedIncoming[2]==0,"Unloaded cancellation lost goods");
        Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,20); Wait(s,()=>ship.Cargo[2]==20);
        Cmd(s,CommandKind.CancelFreight,ship.Id); Check(ship.Cargo[2]==20 && a.Inventory[2]==80,"Loaded cargo remotely refunded");
        Wait(s,()=>ship.Cargo[2]==0 && ship.Rocket==null); Check(a.Inventory[2]+b.Inventory[2]==100,"Recovery changed total"); SaveCodec.Validate(s.State);
    }
    private static void Loss()
    {
        BuildingState a,b; var s=Fixture(out a,out b); var ship=Ship(s);
        Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,20); Wait(s,()=>ship.Cargo[2]==20);
        s.DestroyShip(ship.Id); s.DestroyShip(ship.Id); Check(s.State.SpaceLostTotals[2]==20 && a.Inventory[2]==80 && b.ReservedIncoming[2]==0,"Loss refunded or doubled"); SaveCodec.Validate(s.State);
        ship=Ship(s); Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,20); Wait(s,()=>ship.Cargo[2]==20); s.FindPlanet(2).OwnerId=2; s.Step();
        Check(b.ReservedIncoming[2]==0 && b.Inventory[2]==0 && ship.Cargo[2]==20,"Captured port received cargo"); Wait(s,()=>ship.Cargo[2]==0 && ship.Rocket==null); Check(a.Inventory[2]==80,"Return lost cargo"); SaveCodec.Validate(s.State);
    }
    private static void Automatic()
    {
        BuildingState a,b; var s=Fixture(out a,out b); var ship=Ship(s); var second=Ship(s);
        s.FindPlanet(2).Buildings[0].Inventory[2]=0;
        Cmd(s,CommandKind.SetSupplyPolicy,target:b.Id,planet:2,value:2,amount:60,min:20,reserve:0,x:1);
        // Isolated transport test: prevent local warehouses from satisfying the demand.
        s.FindPlanet(2).Buildings[0].Inventory[2]=0;
        Cmd(s,CommandKind.SetAutoSupply,ship.Id,flag:true); Cmd(s,CommandKind.SetAutoSupply,second.Id,flag:true);
        Check(b.ReservedIncoming[2]==60,"Repeated demand overordered"); Wait(s,()=>b.Inventory[2]==60); Check(a.Inventory[2]==40,"Automatic export wrong");
        Cmd(s,CommandKind.SetAutoSupply,ship.Id,flag:false); Cmd(s,CommandKind.SetAutoSupply,second.Id,flag:false);
        Cmd(s,CommandKind.SetTradeRoute,ship.Id,a.Id,2,2,8); Wait(s,()=>a.Inventory[2]==20 && ship.Freight==null);
        Check(b.Inventory[2]==80,"Fixed route failed repeat or export protection"); SaveCodec.Validate(s.State);
    }
    private static void Research()
    {
        var s=GameSimulation.CreateDefault(); var lab=Add(s,1,BuildingKind.Laboratory,9,5);
        Check(!Cmd(s,CommandKind.StartResearch,target:lab.Id,value:3),"Skipped technology prerequisites");
        Cmd(s,CommandKind.StartResearch,target:lab.Id); Wait(s,()=>s.State.Factions[0].Research.Progress>2);
        var r=s.State.Factions[0].Research; double progress=r.Progress; Cmd(s,CommandKind.DemolishBuilding,target:lab.Id); s.Step(100);
        Check(r.Progress==progress && r.Paid,"Laboratory loss reset research");
        var replacement=Add(s,1,BuildingKind.Laboratory,10,5); Cmd(s,CommandKind.StartResearch,target:replacement.Id); Wait(s,()=>s.HasTechnology(1,Technology.Transport));
        Check(s.State.Ships.Count==0 && s.BuildingTechnologyError(BuildingKind.ElectronicsFactory,1)!=null,"Research spawned assets or unlocked unrelated technology"); SaveCodec.Validate(s.State);
    }
    private static void Graph()
    {
        Definitions.ValidateTechnologies(Definitions.Technologies);
        foreach(ResearchBranch branch in Enum.GetValues(typeof(ResearchBranch)))
            Check(Array.FindAll(Definitions.Technologies,d=>d.Branch==branch).Length>=2,"Incomplete branch "+branch);
        foreach(var d in Definitions.Technologies)
            Check(Definitions.Technologies[(int)d.Id]==d && !string.IsNullOrWhiteSpace(d.Benefit),"Unaddressable blueprint or missing effect");
        bool rejected=false; try { Definitions.ValidateTechnologies(new[] { new TechnologyDefinition(Technology.Transport,ResearchBranch.Logistics,"cycle","test",1,new int[Definitions.ResourceCount],Technology.Transport) }); } catch(ArgumentException) { rejected=true; } Check(rejected,"Cycle accepted");
        rejected=false; try { Definitions.ValidateTechnologies(new[] { new TechnologyDefinition(Technology.Transport,ResearchBranch.Logistics,"missing","test",1,new int[Definitions.ResourceCount],Technology.Electronics) }); } catch(ArgumentException) { rejected=true; } Check(rejected,"Missing node accepted");
    }
    private static void TrainingResearch()
    {
        var s=GameSimulation.CreateDefault();var lab=Add(s,1,BuildingKind.Laboratory,9,5);
        Check(Cmd(s,CommandKind.StartResearch,target:lab.Id,value:(int)Technology.InfantryTraining),"Training research rejected");
        Wait(s,()=>s.HasTechnology(1,Technology.InfantryTraining));
        Check(!s.HasTechnology(2,Technology.InfantryTraining),"Shared private research with opponent");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        Check(restored.HasTechnology(1,Technology.InfantryTraining),"Lost training on load");
        var barracks=Add(s,1,BuildingKind.Barracks,10,5);lab.Enabled=false;
        barracks.RecruitPaid=true;barracks.RecruitKind=(int)UnitKind.Infantry;
        s.Step();double first=barracks.RecruitProgress;
        s.State.Factions[0].Research.Completed.Remove(Technology.InfantryTraining);
        s.Step();
        Check(first>0 && Math.Abs(first-(barracks.RecruitProgress-first)*1.25)<1e-8,"Training rate did not change");
    }
    private static void CargoHandling()
    {
        var s=GameSimulation.CreateDefault();var lab=Add(s,1,BuildingKind.Laboratory,9,5);
        var owner=s.State.Factions[0];owner.Research.Completed.Add(Technology.Transport);
        Check(Cmd(s,CommandKind.StartResearch,target:lab.Id,value:(int)Technology.CargoHandling),"Handling research rejected");
        Wait(s,()=>s.HasTechnology(1,Technology.CargoHandling));
        Cmd(s,CommandKind.StartResearch,target:lab.Id,value:(int)Technology.Colonization);
        var p=s.FindPlanet(1);
        Wait(s,()=>p.Shipments.Exists(j=>j.TargetId==lab.Id && j.Phase==ShipmentPhase.Unloading && j.PhaseProgress==0));
        var trip=p.Shipments.Find(j=>j.TargetId==lab.Id && j.Phase==ShipmentPhase.Unloading);
        int resource=(int)trip.Resource,stock=lab.Inventory[resource],amount=trip.Amount;
        s.Step(7);Check(trip.Amount==amount && lab.Inventory[resource]==stock,"Cargo unloaded early");
        s.Step();Check(trip.Amount==0 && lab.Inventory[resource]==stock+amount,"Expected delivery after eight ticks");
    }
    private static void Persistence()
    {
        BuildingState a,b; var s=Fixture(out a,out b); var ship=Ship(s); Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,20); Wait(s,()=>ship.Cargo[2]>0); s.Step(20);
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State))); s.Step(500); restored.Step(500); Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(restored.State),"Freight continuation differs");
        string old=SaveCodec.ToJson(GameSimulation.CreateDefault().State).Replace("\"Version\":"+SaveCodec.CurrentVersion,"\"Version\":3"); var migrated=SaveCodec.FromJson(old); Check(migrated.Version==SaveCodec.CurrentVersion && migrated.Ships.Count==0,"V3 migration failed");
        restored.State.Ships[0].Cargo[2]=200; bool rejected=false; try { SaveCodec.Validate(restored.State); } catch(InvalidDataException) { rejected=true; } Check(rejected,"Corrupt cargo accepted");
    }
    private static void FullEconomy()
    {
        var s = SpaceFixture.Create(); s.State.Paused = false;
        Check(s.State.Ships.Exists(v=>v.Kind==ShipKind.ColonyShip) && s.FindPlanet(1).ProducedTotals[2]>100 && s.FindPlanet(1).ProducedTotals[3]>20,"Economy did not finance colonization");
        var colony=s.State.Ships.Find(v=>v.Kind==ShipKind.ColonyShip); Cmd(s,CommandKind.FlyShip,colony.Id,planet:3); s.Step(1000); Check(Cmd(s,CommandKind.Colonize,colony.Id,planet:3),"Real colony failed");
        SpaceFixture.Build(s,3,BuildingKind.Farm,9,7); SpaceFixture.Build(s,3,BuildingKind.SolarPlant,10,5); SpaceFixture.Build(s,3,BuildingKind.Spaceport,11,5);
        for(int y=7;y<=8;y++) { s.Enqueue(new SimCommand {Id=s.NextCommandId(),PlanetId=3,Kind=CommandKind.PlaceRoad,X=13,Y=y}); s.Step(); }
        SpaceFixture.Build(s,3,BuildingKind.CrystalMine,13,9);
        var moon=s.FindPlanet(3); var source=moon.Buildings.Find(v=>v.Kind==BuildingKind.Spaceport); var target=s.FindPlanet(1).Buildings.Find(v=>v.Kind==BuildingKind.Spaceport);
        Cmd(s,CommandKind.SetSupplyPolicy,target:source.Id,planet:3,value:4,amount:20,min:4,reserve:0,x:1);
        Wait(s,()=>source.Inventory[4]>=12);
        var freight=s.State.Ships.Find(v=>v.Kind==ShipKind.Freighter); Check(Cmd(s,CommandKind.AssignFreight,freight.Id,source.Id,1,4,12),"Crystal shipment rejected"); Wait(s,()=>freight.Freight==null);
        var lab=s.FindPlanet(1).Buildings.Find(v=>v.Kind==BuildingKind.Laboratory); Cmd(s,CommandKind.StartResearch,target:lab.Id,value:3); Wait(s,()=>s.HasTechnology(1,Technology.Electronics));
        SpaceFixture.Build(s,1,BuildingKind.ElectronicsFactory,15,5); Wait(s,()=>s.FindPlanet(1).ProducedTotals[5]>=4);
        Cmd(s,CommandKind.StartResearch,target:lab.Id,value:4); Wait(s,()=>s.HasTechnology(1,Technology.Sensors));
        Cmd(s,CommandKind.BuildShip,target:target.Id,value:2); Wait(s,()=>s.State.Ships.Exists(v=>v.Kind==ShipKind.SurveyShip));
        SaveCodec.Validate(s.State); Console.WriteLine("  M4 economy proof: metal="+s.FindPlanet(1).ProducedTotals[2]+", parts="+s.FindPlanet(1).ProducedTotals[3]+", crystals="+moon.ProducedTotals[4]+", electronics="+s.FindPlanet(1).ProducedTotals[5]);
    }
    private static void CancelConstruction()
    {
        BuildingState a,b; var s=Fixture(out a,out b); s.State.Factions[0].Research.Completed.Add(Technology.Transport);
        a.Inventory[0]=4; a.Inventory[3]=6; int people=s.FindPlanet(1).Population;
        Cmd(s,CommandKind.BuildShip,target:a.Id); Check(a.ShipBuildPaid,"Build fixture did not pay");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        s.Step(20); restored.Step(20); Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(restored.State),"Paid build continuation differs");
        Cmd(s,CommandKind.DemolishBuilding,target:a.Id);
        Check(s.State.Ships.Count==0 && s.FindPlanet(1).Population==people && a.Inventory[2]>=100,"Cancellation lost crew/material or created ship");
        Check(!Cmd(s,CommandKind.DemolishBuilding,target:a.Id),"Repeated cancellation accepted"); SaveCodec.Validate(s.State);
    }
    private static void FullDestination()
    {
        BuildingState a,b; var s=Fixture(out a,out b); var ship=Ship(s); b.Inventory[1]=240;
        Check(!Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,20) && a.ReservedOutgoing[2]==0,"Full port overbooked");
        b.Inventory[1]-=10;
        Check(Cmd(s,CommandKind.AssignFreight,ship.Id,a.Id,2,2,20) && ship.Freight.Amount==10,"Freight did not respect partial capacity");
        s.Enqueue(new SimCommand {Id=s.NextCommandId(),IssuerId=2,Kind=CommandKind.CancelFreight,ActorId=ship.Id,PlanetId=2}); s.Step();
        Check(ship.Freight!=null,"Foreign faction controlled the ship"); SaveCodec.Validate(s.State);
    }
    private static void Exploration()
    {
        var s=GameSimulation.CreateDefault(); s.FindPlanet(2).OwnerId=2; s.State.SpaceSightings.Clear();s.State.SpaceSurveys=null; var ship=Ship(s);
        Check(!s.IsPlanetKnown(1,2) && !Cmd(s,CommandKind.FlyShip,ship.Id,planet:2),"Unknown target was exposed");
        var point=s.GetOrbitPosition(2);
        s.Enqueue(new SimCommand {Id=s.NextCommandId(),Kind=CommandKind.MoveShipPosition,ActorId=ship.Id,PlanetId=1,X=(int)Math.Round(point.X),Y=(int)Math.Round(point.Y)});
        for(int i=0;i<2400 && !s.IsPlanetKnown(1,2);i++)s.Step(); Check(s.IsPlanetKnown(1,2),"Physical sensor failed to discover world");
        var saved=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State))); s.Step(30); saved.Step(30);
        Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(saved.State),"Free flight did not persist");
    }
}
