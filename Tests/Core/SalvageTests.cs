using System;
using System.IO;
using PlanetOne.Core;

internal static class SalvageTests
{
    private const int Crystals = (int)ResourceKind.Crystals;

    internal static void Register(Action<string, Action> run)
    {
        run("M13 competing salvage claims survive load and deliver exactly the lost cargo", Contention);
        run("M13 cancellation, loss of a salvager and port capacity conserve containers", Interrupted);
        run("M13 a closed target port reroutes loaded salvage and the corona destroys cargo", LostPort);
        run("M13 AI builds a paid salvager and recovers only sensor-visible losses", Computer);
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    private static GameSimulation World(out BuildingState port)
    {
        var sim = GameSimulation.CreateDefault();
        sim.State.Factions[0].Research.Completed.Add(Technology.Transport);
        port = InvasionFixture.AddBuilding(sim,1,BuildingKind.Spaceport,9,5);
        InvasionFixture.AddBuilding(sim,1,BuildingKind.SolarPlant,7,5);
        sim.Step();
        return sim;
    }

    private static ShipState Loss(GameSimulation sim, int amount)
    {
        var carrier = InvasionFixture.AddShip(sim,1,1,ShipKind.Freighter);
        carrier.Cargo[Crystals] = amount;
        sim.DestroyShip(carrier.Id);
        sim.DestroyShip(carrier.Id);
        return carrier;
    }

    private static SimCommand Claim(GameSimulation sim, ShipState ship, ShipState wreck, BuildingState port, int amount)
    {
        return new SimCommand { Id=sim.NextCommandId(), IssuerId=ship.OwnerId, Kind=CommandKind.SalvageCargo,
            ActorId=ship.Id, TargetId=wreck.Id, DestinationId=port.Id, PlanetId=port.PlanetId, IntValue=Crystals, Amount=amount };
    }

    private static void Until(GameSimulation sim, Func<bool> done, string reason)
    {
        for (int i=0; i<1800 && !done(); i++) sim.Step();
        Check(done(),reason);
    }

    private static void Contention()
    {
        BuildingState port;
        var sim=World(out port);
        var first=InvasionFixture.AddShip(sim,1,1,ShipKind.Salvager);
        var second=InvasionFixture.AddShip(sim,1,1,ShipKind.Salvager);
        var wreck=Loss(sim,30);
        sim.Enqueue(Claim(sim,first,wreck,port,24));
        sim.Enqueue(Claim(sim,second,wreck,port,24));
        sim.Step();
        Check(first.Freight.Amount==24 && second.Freight.Amount==6 && port.ReservedIncoming[Crystals]==30,"Parallel claims exceed real stock");
        Until(sim,()=>first.Freight.Phase==FreightPhase.Loading,"Never reached wreck");
        string snapshot=SaveCodec.ToJson(sim.State);
        var loaded=new GameSimulation(SaveCodec.FromJson(snapshot));
        var otherPort=loaded.FindBuilding(port.Id);
        Until(loaded,()=>otherPort.Inventory[Crystals]==30,"Two ships failed to deliver the split load");
        Until(sim,()=>port.Inventory[Crystals]==30,"Original run failed");
        Check(port.ReservedIncoming[Crystals]==0 && wreck.WreckCargo==null && sim.State.SpaceLostTotals[Crystals]==0 &&
            first.Cargo[Crystals]+second.Cargo[Crystals]==0 && SaveCodec.ToJson(sim.State)==SaveCodec.ToJson(loaded.State),"Cargo duplicated or save diverged");
        var invalid=new GameSimulation(SaveCodec.FromJson(snapshot));
        invalid.State.Ships.Find(s=>s.Id==wreck.Id).WreckCargo[Crystals]--;
        try { SaveCodec.Validate(invalid.State); } catch (InvalidDataException) { return; }
        throw new Exception("Save accepted duplicate claims");
    }

    private static void Interrupted()
    {
        BuildingState port;
        var sim=World(out port);
        var ship=InvasionFixture.AddShip(sim,1,1,ShipKind.Salvager);
        var wreck=Loss(sim,8);
        port.Inventory[(int)ResourceKind.Electronics]=GameSimulation.StorageCapacity(port)-3;
        sim.Enqueue(Claim(sim,ship,wreck,port,8));sim.Step();
        Check(ship.Freight.Amount==3,"Ignored destination capacity");
        sim.Enqueue(new SimCommand {Id=sim.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.CancelFreight,ActorId=ship.Id});sim.Step();
        Check(ship.Freight==null && port.ReservedIncoming[Crystals]==0 && sim.GetWreckContact(1,wreck).Available[Crystals]==8,"Cancel leaked a reservation");
        sim.Enqueue(Claim(sim,ship,wreck,port,8));
        Until(sim,()=>ship.Cargo[Crystals]==3,"No real pickup");
        sim=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));
        ship=sim.State.Ships.Find(s=>s.Id==ship.Id);
        sim.DestroyShip(ship.Id);
        Check(ship.WreckCargo[Crystals]==3 && sim.State.SpaceLostTotals[Crystals]==8 && sim.FindBuilding(port.Id).ReservedIncoming[Crystals]==0 &&
            sim.State.Ships.Find(s=>s.Id==wreck.Id).WreckCargo[Crystals]==5,"Second loss created cargo");
        Check(Loss(sim,0).WreckCargo==null,"Empty ship generated salvage");
        SaveCodec.Validate(sim.State);
    }

    private static void LostPort()
    {
        BuildingState port;
        var sim=World(out port);
        var alternate=InvasionFixture.AddBuilding(sim,1,BuildingKind.Spaceport,10,5);
        InvasionFixture.AddBuilding(sim,1,BuildingKind.SolarPlant,8,7);
        var ship=InvasionFixture.AddShip(sim,1,1,ShipKind.Salvager);
        var wreck=Loss(sim,4);
        sim.Enqueue(Claim(sim,ship,wreck,port,4));
        Until(sim,()=>ship.Cargo[Crystals]==4,"Pickup failed");
        port.Deconstructing=true;
        Until(sim,()=>alternate.Inventory[Crystals]==4,"Salvager did not bring the load to the remaining port");
        Check(port.ReservedIncoming[Crystals]==0 && sim.State.SpaceLostTotals[Crystals]==0,"Lost port left a claim");
        var burning=InvasionFixture.AddShip(sim,1,1,ShipKind.Freighter);
        burning.X=0;burning.Y=0;burning.Cargo[Crystals]=5;
        sim.DestroyShip(burning.Id);
        Check(burning.WreckCargo==null && sim.State.SpaceLostTotals[Crystals]==5,"Corona ejected recoverable cargo");
    }

    private static void Computer()
    {
        BuildingState port;
        var sim=World(out port);
        var yard=InvasionFixture.AddShip(sim,1,1,ShipKind.OrbitalYard);
        yard.Cargo=(int[])Definitions.Ships[(int)ShipKind.Salvager].Cost.Clone();
        var wreck=Loss(sim,7);
        var unseen=Loss(sim,2); unseen.X=150; unseen.Y=150;
        Check(sim.ObserveForAi(1).Wrecks.Count==1,"AI saw hidden cargo");
        var ai=new AiState {FactionId=1};
        var build=AiPlanner.Plan(sim.ObserveForAi(1),ai).Command;
        Check(build!=null && build.Kind==CommandKind.BuildWarship && build.IntValue==(int)ShipKind.Salvager,"No paid AI build order");
        build.IssuerId=1;build.Id=sim.NextCommandId();sim.Enqueue(build);
        Until(sim,()=>sim.State.Ships.Exists(s=>s.Kind==ShipKind.Salvager),"No completed AI ship");
        var ship=sim.State.Ships.Find(s=>s.Kind==ShipKind.Salvager);
        var illegal=Claim(sim,ship,unseen,port,2);
        sim.Enqueue(illegal);sim.Step();
        Check(!sim.State.CommandResults.Find(c=>c.CommandId==illegal.Id).Success && ship.Freight==null,"Blind recovery accepted");
        var order=AiPlanner.Plan(sim.ObserveForAi(1),ai).Command;
        Check(order!=null && order.Kind==CommandKind.SalvageCargo && order.TargetId==wreck.Id && order.DestinationId==port.Id,"No shared AI salvage command");
        order.IssuerId=1;order.Id=sim.NextCommandId();sim.Enqueue(order);
        Until(sim,()=>port.Inventory[Crystals]==7,"AI did not physically deliver");
        Check(sim.FindPlanet(1).ConsumedTotals[(int)ResourceKind.Metal]>=20 && unseen.WreckCargo[Crystals]==2,"Build unpaid or hidden cargo changed");
        SaveCodec.Validate(sim.State);
    }
}
