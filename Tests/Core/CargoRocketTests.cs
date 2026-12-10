using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using PlanetOne.Core;

internal static class CargoRocketTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("Orbital rocket bundles mixed yard demand and transfers once after reload", Yard);
        run("One rocket loads complete kits in queue order and the yard resupplies during production",QueuedYard);
        run("Cargo carrier sizes follow the manifest and older orbital flights keep their progress",CarrierTiming);
        run("A nearby port repairs hull damage in paid pulses",PortRepairs);
        run("Cargo rocket reverses a loaded export and keeps the pad reserved", Recall);
        run("Descending lander survives carrier loss and delivers its real cargo", Lander);
        run("Manual rocket loads queue for one ramp without double spending", Queue);
    }

    private static void Check(bool condition,string message) { if(!condition)throw new Exception(message); }
    private static void CarrierTiming()
    {
        foreach(var load in new[]{1,32,33,64,65,100})
        {
            int capacity=load<=32?32:load<=64?64:100;
            double seconds=capacity==32?6:capacity==64?5.5:5;
            var rocket=new CargoRocket{Manifest=new[]{load}};
            rocket.SetLoadTime(load);
            Check(CargoRocket.CarrierCapacity(rocket.Payload)==capacity &&
                (rocket.Duration-2*rocket.HandlingTicks)*Definitions.TickSeconds/Definitions.SpaceFreightRate==seconds,
                "Carrier or travel time incorrect for "+load);
        }
        var old="{\"Duration\":320,\"Ticks\":144,\"OrbitalSubtick\":2,\"Manifest\":[4,0,20,8,0,0,0],\"Loaded\":true}";
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(old)))
        {
            var rocket=(CargoRocket)new DataContractJsonSerializer(typeof(CargoRocket)).ReadObject(stream);
            Check(Math.Abs(rocket.Progress-144.2/320)<.003 && rocket.Loaded && rocket.Payload==32,
                "Migration changed the position or manifest of a rocket already in orbit");
        }
    }
    private static void Wait(GameSimulation game,Func<bool> condition,int limit=1000)
    {
        for(int i=0;i<limit && !condition();i++)game.Step();
        Check(condition(),"Flight did not reach the required state");
    }
    private static GameSimulation World(out BuildingState port)
    {
        var game=GameSimulation.CreateDefault();
        port=InvasionFixture.AddBuilding(game,1,BuildingKind.Spaceport,9,5);
        InvasionFixture.AddBuilding(game,1,BuildingKind.SolarPlant,7,5);
        game.State.Factions[0].Research.Completed.Add(Technology.Transport);game.Step();return game;
    }
    private static void Yard()
    {
        BuildingState port;var game=World(out port);
        var yard=InvasionFixture.AddShip(game,1,1,ShipKind.OrbitalYard);
        port.Inventory=(int[])Definitions.Ships[(int)ShipKind.Corvette].Cost.Clone();
        game.Enqueue(new SimCommand {Id=game.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.BuildWarship,ActorId=yard.Id,IntValue=(int)ShipKind.Corvette});
        Wait(game,()=>yard.Rocket!=null);
        var rocket=yard.Rocket;
        Check(!rocket.Loaded && rocket.Manifest[0]==4 && rocket.Manifest[2]==20 && port.ReservedOutgoing[2]==20 &&
            rocket.Manifest[3]==8 && port.Inventory[2]==20 && yard.Cargo[2]==0,"Launch manifest not tied to real demand and stock");
        Wait(game,()=>rocket.Loaded);
        Check(rocket==yard.Rocket && port.Inventory[2]==0 && port.ReservedReturnSpace==32 && yard.Cargo[2]==0,"Cargo exists at two ends or teleported");
        Wait(game,()=>rocket.Progress>=.45);
        var reload=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        int ticks=rocket.Ticks;
        game.Step(5);reload.Step(5);
        Check(rocket.Ticks==ticks+5*Definitions.SpaceFreightRate,"Wrong orbital cargo service rate");
        for(int i=0;i<2000 && yard.Rocket==rocket;i++){game.Step();reload.Step();}
        Check(yard.Cargo[2]==20 && port.ReservedReturnSpace==0 && SaveCodec.ToJson(game.State)==SaveCodec.ToJson(reload.State),"Arrival depends on reload");
    }
    private static void PortRepairs()
    {
        BuildingState port;var game=World(out port);
        var planet=game.FindPlanet(1);
        var ship=InvasionFixture.AddShip(game,1,1,ShipKind.Corvette);
        var dock=game.GetOrbitPosition(planet.Id)+GameSimulation.PortDockOffset(planet,port);
        ship.X=dock.X;ship.Y=dock.Y;ship.Altitude=dock.Z;ship.Order=ShipOrder.Hold;
        ship.Health=20;port.Inventory[(int)ResourceKind.Parts]=1;
        game.Step(Definitions.PortRepairTicks);
        Check(ship.Health==20+Definitions.PortRepairPoints && port.Inventory[(int)ResourceKind.Parts]==0,"Port pulse did not use one local part to repair the hull");
        game.Step(Definitions.PortRepairTicks);
        Check(ship.Health==20+Definitions.PortRepairPoints,"Port repaired without parts");
    }
    private static void QueuedYard()
    {
        BuildingState port;var game=World(out port);
        var yard=InvasionFixture.AddShip(game,1,1,ShipKind.OrbitalYard);
        port.Inventory=new[]{14,0,80,34,0,0,0};
        foreach(var kind in new[]{ShipKind.Corvette,ShipKind.EscortFrigate,ShipKind.TorpedoShip})
        {
            game.Enqueue(new SimCommand{Id=game.NextCommandId(),IssuerId=1,PlanetId=1,
                Kind=CommandKind.BuildWarship,ActorId=yard.Id,IntValue=(int)kind});
            game.Step(2);
        }
        Wait(game,()=>yard.Rocket!=null);
        var first=yard.Rocket;
        Check(first.Manifest[0]==14 && first.Manifest[2]==64 && first.Manifest[3]==22,
            "100-unit rocket did not pack two complete builds before partial third");
        Wait(game,()=>first.Loaded);
        long start=game.State.Tick;
        Wait(game,()=>first.Progress>=.8);
        Check(CargoRocket.CarrierCapacity(first.Payload)==100 && Math.Abs((game.State.Tick-start)*Definitions.TickSeconds-5)<=Definitions.TickSeconds,
            "A full rocket took longer to fly than a light rocket");
        Wait(game,()=>yard.ProductionPaid && yard.Rocket!=null && yard.Rocket!=first,3500);
        Check(yard.Rocket.Manifest[2]==16 && yard.Rocket.Manifest[3]==12,"Remainder not sent during first build");
        var resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        yard=resumed.State.Ships.Find(s=>s.Id==yard.Id);
        foreach(var kind in new[]{ShipKind.Corvette,ShipKind.EscortFrigate,ShipKind.TorpedoShip})
        {
            Wait(resumed,()=>yard.ProductionKind!=(int)kind);resumed.Step();
            Check(yard.ProductionKind<0 || yard.ProductionPaid,"Following ship waited for another delivery");
        }
        Check(resumed.State.Ships.FindAll(s=>s.OwnerId==1 && Definitions.SpaceWeapons[(int)s.Kind].Damage>0).Count==3,
            "Wrong number of completed warships");
        SaveCodec.Validate(resumed.State);
    }
    private static void Recall()
    {
        BuildingState port;var game=World(out port);
        var ship=InvasionFixture.AddShip(game,1,1,ShipKind.LandingTransport);
        port.Inventory[4]=11;
        game.Enqueue(new SimCommand{Id=game.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.LoadShipSupplies,ActorId=ship.Id,TargetId=port.Id,IntValue=4,Amount=11});
        Wait(game,()=>ship.Rocket!=null && ship.Rocket.Loaded);
        game.Enqueue(new SimCommand{Id=game.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.CancelFreight,ActorId=ship.Id});
        game.Step();Check(ship.Rocket.Mission==RocketMission.ReturnToPad && port.Inventory[4]==0 && ship.Cargo[4]==0,"Instant remote refund");
        var invalid=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        invalid.State.Ships.Find(s=>s.Id==ship.Id).Rocket.Manifest[4]++;
        bool rejected=false;try { SaveCodec.Validate(invalid.State); } catch(InvalidDataException) { rejected=true; }
        Check(rejected,"Corrupt in-flight manifest accepted");
        Wait(game,()=>ship.Rocket==null);Check(port.Inventory[4]==11 && port.ReservedReturnSpace==0 && ship.Cargo[4]==0,"Recall duplicated or lost the cargo");
    }
    private static void Lander()
    {
        BuildingState port;var game=World(out port);
        var ship=InvasionFixture.AddShip(game,1,1,ShipKind.Freighter);ship.Cargo[4]=10;
        Wait(game,()=>ship.Rocket!=null && ship.Rocket.Loaded);
        Check(ship.Rocket.Descending && ship.Cargo[4]==0 && port.Inventory[4]==0 && port.ReservedIncoming[4]==10,"Lander skipped descent");
        game.DestroyShip(ship.Id);
        Check(ship.WreckCargo==null && ship.Rocket!=null && port.Inventory[4]==0,"Carrier loss took the departed lander with it");
        var reload=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        Wait(reload,()=>reload.FindBuilding(port.Id).Inventory[4]==10);
        Check(reload.State.SpaceLostTotals[4]==0 && reload.FindBuilding(port.Id).ReservedReturnSpace==0,"Descending inventory counted twice");
        SaveCodec.Validate(reload.State);
    }

    private static void Queue()
    {
        BuildingState port;var game=World(out port);
        port.Inventory[4]=13;
        var first=InvasionFixture.AddShip(game,1,1,ShipKind.LandingTransport);
        var second=InvasionFixture.AddShip(game,1,1,ShipKind.LandingTransport);
        foreach(var ship in new[]{first,second})
            game.Enqueue(new SimCommand {Id=game.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.LoadShipSupplies,
                ActorId=ship.Id,TargetId=port.Id,IntValue=4,Amount=6});
        game.Step();
        Check(first.Rocket!=null && !first.Rocket.Waiting && second.Rocket!=null && second.Rocket.Waiting &&
            port.ReservedOutgoing[4]==12 && port.Inventory[4]==13,"Request failed or two rockets occupied the ramp");
        var resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        Wait(game,()=>second.Cargo[4]==6);Wait(resumed,()=>resumed.State.Ships.Find(s=>s.Id==second.Id).Cargo[4]==6);
        Check(first.Cargo[4]==6 && port.Inventory[4]==1 && port.ReservedOutgoing[4]==0 && port.ReservedReturnSpace==0 &&
            SaveCodec.ToJson(game.State)==SaveCodec.ToJson(resumed.State),"Queue lost its cargo or loading order");
    }
}
