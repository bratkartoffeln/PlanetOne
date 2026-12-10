using System;
using System.IO;
using PlanetOne.Core;

internal static class JumpConnectionTests
{
    public static void Register(Action<string,Action> run)
    {
        run("M12 seeded systems, lockstep clocks and independent sensors",Systems);
        run("M12 paid round trip, in-flight snapshot and actual unloading",Journey);
        run("A 120-unit jump load reserves once and launches in batches of 100 and 20",SplitLoad);
        run("M12 rejects remote, duplicate, unavailable and overbooked departures",Rejections);
    }

    private static void Check(bool success,string detail) { if(!success)throw new Exception(detail); }
    private static BuildingState Port(GameSimulation game) =>
        game.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
    private static SimCommand Order(GameSimulation game,long ship,int amount=0) =>
        new SimCommand { Id=game.NextCommandId(), Kind=CommandKind.JumpSystem, ActorId=ship, PlanetId=1,
            IntValue=(int)ResourceKind.Metal,Amount=amount };

    private static void Systems()
    {
        var a=GameSimulation.CreateJumpScenario(42); var b=GameSimulation.CreateJumpScenario(42);
        Check(SaveCodec.ToJson(a.State)==SaveCodec.ToJson(b.State),"Generation depends on external state");
        Check(a.GetOrbitPosition(1).X!=a.OtherSystem.GetOrbitPosition(1).X &&
            a.GetOrbitPosition(1).X!=GameSimulation.CreateJumpScenario(43).GetOrbitPosition(1).X,"Orbits ignore seed or system");
        Check(!a.OtherSystem.IsShipVisible(1,a.State.Ships[0]) && !a.OtherSystem.IsPlanetKnown(1,2),"Remote sensor leak");
        a.Advance(2.07); b.OtherSystem.Advance(2.07);
        Check(a.State.Tick>0 && a.State.Tick==a.OtherSystem.State.Tick &&
            SaveCodec.ToJson(a.State)==SaveCodec.ToJson(b.State),"View controls clock or economy");
        b.OtherSystem.Enqueue(new SimCommand {Id=b.OtherSystem.NextCommandId(),Kind=CommandKind.SetPaused,BoolValue=true});
        long tick=b.State.Tick;b.Advance(5);Check(b.State.Tick==tick && b.OtherSystem.State.Paused,"Split pause");
        Check(GameSimulation.CreateReferenceScenario().OtherSystem==null,"Single-system scenario changed");
    }

    private static void Journey()
    {
        var home=GameSimulation.CreateJumpScenario(17); var away=home.OtherSystem;
        var ship=home.State.Ships[0]; const int metal=(int)ResourceKind.Metal;
        int stock=Port(home).Inventory[metal], target=Port(away).Inventory[metal];
        var jump=Order(home,ship.Id,12);
        home.Enqueue(jump); home.Step();
        Check(ship.Rocket!=null && ship.Cargo[metal]==0 && home.State.JumpFlights.Count==0,"Jump skipped the loading rocket");
        for(int i=0;i<2000 && ship.Rocket!=null;i++)home.Step();
        home.Step(36);
        Check(home.State.Ships.Count==0 && away.State.Ships.Count==0 && home.State.JumpFlights.Count==1 &&
            ship.Cargo[metal]==12 && Port(home).Inventory[metal]==stock-12 &&
            !home.IsShipVisible(1,ship) && !away.IsShipVisible(1,ship),"Double presence, wrong inventory or sight during jump");
        var resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(home.State)));
        Check(SaveCodec.ToJson(away.State)==SaveCodec.ToJson(home.State),"Snapshot from destination discarded the departure system");
        home.Step(GameSimulation.JumpTravelTicks-38);resumed.OtherSystem.Step(GameSimulation.JumpTravelTicks-38);
        Check(away.State.Ships.Count==0,"Early arrival");
        home.Step();resumed.Step();
        Check(away.State.Ships.Count==1 && away.State.Ships[0]==ship && home.State.JumpFlights.Count==0 &&
            away.IsShipVisible(1,ship) && !home.IsShipVisible(1,ship) && ship.OwnerId==1 && ship.Crew==2 &&
            ship.Cargo[metal]==12 && ship.Id==resumed.OtherSystem.State.Ships[0].Id &&
            SaveCodec.ToJson(home.State)==SaveCodec.ToJson(resumed.State),"Arrival depends on snapshot or view");
        for(int i=0;i<2000 && Port(away).Inventory[metal]<target+12;i++)away.Step();
        foreach(var sector in new[]{home,away})
        {
            var gate=sector.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.JumpGate);
            Check(Array.TrueForAll(gate.Inventory,n=>n==0) && Array.TrueForAll(gate.ReservedIncoming,n=>n==0),
                "Established expedition gate drained colony supplies into a victory project");
        }
        Check(Port(away).Inventory[metal]==target+12 && ship.Cargo[metal]==0,"Destination port did not unload physical cargo");
        away.Enqueue(Order(away,ship.Id)); home.Step(GameSimulation.JumpTravelTicks);
        Check(home.State.Ships.Count==1 && home.State.Ships[0]==ship && away.State.Ships.Count==0,"Return trip failed");
        SaveCodec.Validate(home.State);
    }

    private static void SplitLoad()
    {
        var game=GameSimulation.CreateJumpScenario(17);var ship=game.State.Ships[0];
        ship.Kind=ShipKind.ColonyShip;ship.Crew=Definitions.Ships[(int)ship.Kind].Crew;
        const int metal=(int)ResourceKind.Metal;var port=Port(game);port.Inventory[metal]=120;
        game.Enqueue(Order(game,ship.Id,120));game.Step();
        Check(ship.Rocket.Manifest[metal]==100 && ship.Rocket.RemainingJumpLoad==20 && port.ReservedOutgoing[metal]==120,"Wrong first load or outstanding reservation");
        var resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        var recipient=resumed.State.Ships[0];
        for(int i=0;i<3500 && recipient.Cargo[metal]==0;i++)resumed.Step();
        Check(recipient.Cargo[metal]==100 && recipient.Rocket.Manifest[metal]==20 && resumed.State.JumpFlights.Count==0,"Departed before second load");
        for(int i=0;i<1200 && recipient.Rocket!=null;i++)resumed.Step();
        Check(recipient.Cargo[metal]==120 && resumed.State.JumpFlights.Count==1 && Port(resumed).Inventory[metal]==0 && Port(resumed).ReservedOutgoing[metal]==0,"Split flight lost or duplicated goods");
        SaveCodec.Validate(resumed.State);
        game.Enqueue(new SimCommand{Id=game.NextCommandId(),Kind=CommandKind.CancelFreight,PlanetId=1,ActorId=ship.Id});game.Step();
        Check(ship.Rocket==null && port.Inventory[metal]==120 && port.ReservedOutgoing[metal]==0,"Cancelled load retained a reservation");
    }

    private static void Rejections()
    {
        var g=GameSimulation.CreateJumpScenario(15); var ship=g.State.Ships[0];
        var port=Port(g);int metal=(int)ResourceKind.Metal,stock=port.Inventory[metal];
        Check(g.JumpError(2,ship.Id,metal,1)!=null && g.OtherSystem.JumpError(1,ship.Id,metal,1)!=null,"Ownership or location ignored");
        port.ReservedOutgoing[metal]=stock;Check(g.JumpError(1,ship.Id,metal,1)!=null,"Reserved stock available");port.ReservedOutgoing[metal]=0;
        var gate=g.OtherSystem.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.JumpGate);
        gate.Enabled=false;Check(g.JumpError(1,ship.Id,metal,1)!=null,"Disabled destination gate accepted");gate.Enabled=true;
        g.Enqueue(Order(g,ship.Id,1000));g.Step();Check(port.Inventory[metal]==stock && g.State.Ships.Count==1,"Invalid load changed state");
        var order=Order(g,ship.Id,5);g.Enqueue(order);g.Enqueue(Order(g,ship.Id,5));g.Step();
        Check(!g.Enqueue(order) && ship.Rocket!=null && port.ReservedOutgoing[metal]==5 && g.State.JumpFlights.Count==0,"Duplicate rocket reservation");
        for(int i=0;i<2000 && ship.Rocket!=null;i++)g.Step();
        Check(port.Inventory[metal]==stock-5 && g.State.JumpFlights.Count==1,"Duplicate departure");
        g.OtherSystem.State.Ships.Add(ship);
        try { SaveCodec.Validate(g.State); } catch(InvalidDataException) { return; }
        throw new Exception("Save allowed a ship in transit and at the destination");
    }
}
