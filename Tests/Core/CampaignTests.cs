using System;
using System.IO;
using PlanetOne.Core;
using PlanetOne.Platform;

internal static class CampaignTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("M14 harvest pays for construction, survives load and unlocks the convoy",Harvest);
        run("M14 convoy wins only on the physical receipt in Vesper",Convoy);
        run("M14 standalone recovery, deadline, restart and permanent chapter access",Recovery);
    }

    private static void Check(bool value,string text) { if (!value) throw new Exception(text); }
    private static GameSimulation Resume(GameSimulation g) => new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(g.State)));
    private static void Finish(GameSimulation g)
    {
        for (int i=0;i<3000 && g.State.MissionResult==MissionResult.Active;i++) g.Step();
        Check(g.State.MissionResult==MissionResult.Won,"Mission did not finish, count "+g.MissionProgress);
        long tick=g.State.Tick;
        g.Step(5);
        Check(g.State.Tick==tick && Resume(g).State.MissionResult==MissionResult.Won,"Result changed after victory");
    }

    private static void Harvest()
    {
        var g=GameSimulation.CreateMission(MissionId.FirstHarvest,14001);
        Check(g.MissionProgress==0 && g.FindPlanet(1).Buildings[0].Inventory[0]>12,"Starting rations counted as a harvest");
        g.Enqueue(new SimCommand { Id=g.NextCommandId(), PlanetId=1, Kind=CommandKind.PlaceBuilding, Building=BuildingKind.Farm,X=10,Y=5 });
        g.Step(50);
        var loaded=Resume(g);
        Finish(g); Finish(loaded);
        Check(SaveCodec.ToJson(g.State)==SaveCodec.ToJson(loaded.State),"Mid-build save diverged");
    }

    private static void Convoy()
    {
        var g=GameSimulation.CreateMission(MissionId.VesperConvoy,14002);
        var vessel=g.State.Ships[0];
        g.Enqueue(new SimCommand { Id=g.NextCommandId(), ActorId=vessel.Id, PlanetId=1, Kind=CommandKind.JumpSystem, IntValue=(int)ResourceKind.Crystals,Amount=12 });
        g.Step(200);
        Check(g.State.JumpFlights.Count==1 && g.MissionProgress==0,"Departing freight counted early");
        g=Resume(g.OtherSystem);
        g.OtherSystem.Step(160);
        Check(g.MissionProgress==0 && g.OtherSystem.State.Ships.Count==1,"Orbital arrival counted early");
        Finish(g);
        Check(g.OtherSystem.MissionProgress==12,"Wrong destination or replayed receipt");
    }

    private static void Recovery()
    {
        var g=GameSimulation.CreateMission(MissionId.LostFreighter,14003);
        var ship=g.State.Ships.Find(s=>s.Kind==ShipKind.Salvager);
        var wreck=g.State.Ships.Find(s=>s.Destroyed);
        var port=g.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
        g.Enqueue(new SimCommand { Id=g.NextCommandId(), Kind=CommandKind.SalvageCargo, ActorId=ship.Id, TargetId=wreck.Id,
            DestinationId=port.Id, PlanetId=1, IntValue=(int)ResourceKind.Crystals, Amount=8 });
        Finish(g);
        string directory=Path.Combine(Path.GetTempPath(),"PlanetOne-campaign-"+Guid.NewGuid().ToString("N"));
        try
        {
            var profile=new CampaignProgress(directory);
            profile.Observe(g.State);
            Check(!profile.CanStart(MissionId.VesperConvoy) && profile.CanStart(MissionId.LostFreighter),"Standalone unlocked campaign");
            var first=GameSimulation.CreateMission(MissionId.FirstHarvest,14001);
            string start=SaveCodec.ToJson(first.State);
            first.State.Tick=first.MissionTicksLeft-1;first.Step();
            profile.Observe(Resume(first).State);
            Check(first.State.MissionResult==MissionResult.Lost && profile.Completed==0,"Defeat unlocked a chapter");
            Check(start==SaveCodec.ToJson(GameSimulation.CreateMission(MissionId.FirstHarvest,14001).State),"Restart changed start conditions");
            first=new GameSimulation(SaveCodec.FromJson(start));
            first.Enqueue(new SimCommand { Id=first.NextCommandId(), PlanetId=1, Kind=CommandKind.PlaceBuilding, Building=BuildingKind.Farm,X=10,Y=5 });
            Finish(first); profile.Observe(first.State);
            profile=new CampaignProgress(directory); profile.Observe(new GameSimulation(SaveCodec.FromJson(start)).State);
            Check(profile.Completed==1 && profile.CanStart(MissionId.VesperConvoy),"Older slot revoked earned access");
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory,true); }
    }
}
