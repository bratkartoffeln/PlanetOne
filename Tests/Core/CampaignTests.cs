using System;
using System.IO;
using PlanetOne.Core;
using PlanetOne.Platform;

internal static class CampaignTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("Solar test map has finite stocks of every resource and no campaign deadline",SolarTestMap);
        run("Solar campaign starts with the eight planets, the ten large moons and matching landscapes",SolarSystem);
        run("M14 harvest pays for construction, survives load and unlocks the convoy",Harvest);
        run("M14 convoy wins only on the physical receipt in Vesper",Convoy);
        run("M14 standalone recovery, deadline, restart and permanent chapter access",Recovery);
    }

    private static void SolarTestMap()
    {
        var g=GameSimulation.CreateSolarTestMap(41);
        Check(g.State.SpaceTestFixture && g.State.Mission==MissionId.None && g.State.Planets.Count==18,"Wrong solar test scenario");
        var depot=g.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
        for(int i=0;i<Definitions.ResourceCount;i++)Check(depot.Inventory[i]==1000,"Wrong starting quantity for "+(ResourceKind)i);
        depot.Inventory[(int)ResourceKind.Parts]-=7;
        g.State.Tick=1000000;g.Step();g=Resume(g);
        Check(g.State.MissionResult==MissionResult.Active && g.State.Mission==MissionId.None && g.FindPlanet(1).Buildings[0].Inventory[(int)ResourceKind.Parts]==993,
            "Free play ended or replenished spent stock when reloaded");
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

    private static void SolarSystem()
    {
        var g=GameSimulation.CreateMission(MissionId.FirstHarvest,14001);
        string[] names={"Erde","Merkur","Venus","Mars","Jupiter","Saturn","Uranus","Neptun","Mond","Io","Europa",
            "Ganymed","Kallisto","Rhea","Titan","Titania","Oberon","Triton"};
        Check(g.State.Planets.Count==names.Length && g.SystemName=="Sol","Wrong world count or system name");
        int[] parents={1,5,5,5,5,6,6,7,7,8};
        for(int id=1;id<=names.Length;id++)
        {
            var p=g.FindPlanet(id);var body=p.Solar;
            Check(body!=null && p.Name==names[id-1] && p.ParentId==(id<=8?-1:parents[id-9]),"Wrong catalogue entry "+id);
            Check(g.IsPlanetKnown(1,p.Id) && p.OwnerId==(id==1?1:0),"Catalogue disclosed ownership or granted extra colonies");
            // Recover the 1.0.49 atlas independently for every catalogue body.
            int w=2*(int)Math.Round(16+8*Math.Log(1+PlanetEnvironment.RadiusEarths(p),2));
            int h=2*(int)Math.Round(w/(4*HexGrid.RowHeight));
            int previousWidth=2*(int)Math.Round(w*Math.Sqrt(3)/2);
            int previousHeight=2*(int)Math.Round(3.0*w*h/(2*previousWidth));
            Check(p.Width*p.Height==15*previousWidth*previousHeight &&
                Math.Abs(Math.Pow(PlanetGrid.SurfaceRadius(p)/(previousWidth*.25),2)-75)<1e-10,
                "Surface area or sample density differs on "+p.Name);
            if(p.ParentId>0)Check(body.RadiusKm*2>=1500 && OrbitalMotion.FitsSatelliteOrbit(p,g.FindPlanet(p.ParentId)),"Invalid satellite");
        }
        double lastYear=0;
        foreach(int id in new[]{2,3,1,4,5,6,7,8})
        {
            var planet=g.FindPlanet(id);
            Check(planet.OrbitPeriodSeconds>lastYear,"Inner planet does not overtake its outer neighbour: "+planet.Name);
            lastYear=planet.OrbitPeriodSeconds;
        }
        var earth=g.FindPlanet(1);
        Check(earth.Width*earth.Height==45*48*28,"Earth must have 60480 relief samples");
        // North-up, looking toward Greenwich: the Sahara is on the eastern (right) side, the Atlantic on the west.
        double Coverage(double degrees)
        {
            double angle=(degrees+45)*Math.PI/180,lat=20*Math.PI/180;
            return EarthCoasts.Coverage(new GlobeDirection(Math.Cos(lat)*Math.Sin(angle),Math.Sin(lat),-Math.Cos(lat)*Math.Cos(angle)));
        }
        Check(Coverage(15)>.95 && Coverage(-35)<.05,"Mirrored Earth coastlines");
        Check(Math.Abs(earth.OrbitPeriodSeconds-7200)<1 && Math.Abs(g.FindPlanet(9).OrbitPeriodSeconds*OrbitalMotion.ClockRate/86400-27.3)<.1,"Earth or Moon period");
        var hq=earth.Buildings[0];
        Check(earth.Terrain[hq.Y*earth.Width+hq.X]==0 && earth.Terrain[(hq.Y-1)*earth.Width+hq.X+2]==0,"HQ or farm on blocked ground");
        int water=Array.FindAll(earth.Terrain,Waterways.IsWater).Length;
        Check(water>earth.Terrain.Length*.55 && water<earth.Terrain.Length*.82,"Earth lacks oceans and continents");
        Check(g.State.AsteroidBelts.Count==1 && g.State.Asteroids.Count>0 && g.State.AsteroidBelts[0].InnerRadius>g.FindPlanet(4).OrbitRadius &&
            g.State.AsteroidBelts[0].OuterRadius<g.FindPlanet(5).OrbitRadius,"Main belt outside Mars-Jupiter gap");
        foreach(int id in new[]{5,6,7,8}){var p=g.FindPlanet(id);Check(PlanetEnvironment.Airborne(p) && p.AtmosphericHydrogen>0 &&
            Array.TrueForAll(p.Terrain,t=>t==0) && !PlanetEnvironment.AllowsBuilding(p.Kind,BuildingKind.Mine),"Giant has solid ground");}
        var triton=g.FindPlanet(18);var a=OrbitalMotion.Position(triton,0);var b=OrbitalMotion.Position(triton,1);
        Check(a.X*b.Y-a.Y*b.X<0,"Triton orbit must be retrograde");
        Check(!g.IsPlanetVisible(1,8) && !g.IsCellVisible(g.FindPlanet(8),1,8,6),"Catalogue revealed tactical intelligence");
        var probe=g.SpawnScenarioShip(1,1,ShipKind.Freighter);
        g.Enqueue(new SimCommand {Id=g.NextCommandId(),Kind=CommandKind.MoveShipPosition,ActorId=probe.Id,PlanetId=1,X=300,Y=4});
        g.Step();
        Check(probe.Order==ShipOrder.MovePosition && Resume(g).State.Ships[0].GoalX==300,"Outer system flight or save rejected");
        var other=GameSimulation.CreateMission(MissionId.LostFreighter,14003);
        Check(other.FindPlanet(1).Name=="Aster" && other.FindPlanet(1).Solar==null,"Standalone mission changed system");
    }

    private static void Harvest()
    {
        var g=GameSimulation.CreateMission(MissionId.FirstHarvest,14001);
        Check(g.MissionProgress==0 && g.FindPlanet(1).Buildings[0].Inventory[0]>12,"Starting rations counted as a harvest");
        g.Enqueue(new SimCommand { Id=g.NextCommandId(), PlanetId=1, Kind=CommandKind.PlaceBuilding, Building=BuildingKind.Farm,X=g.FindPlanet(1).Buildings[0].X+2,Y=g.FindPlanet(1).Buildings[0].Y-1 });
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
        for(int i=0;i<2000 && g.State.JumpFlights.Count==0;i++)g.Step();
        Check(g.State.JumpFlights.Count==1 && g.MissionProgress==0,"Departing freight counted early");
        g=Resume(g.OtherSystem);
        g.OtherSystem.Step(GameSimulation.JumpTravelTicks);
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
            first.Enqueue(new SimCommand { Id=first.NextCommandId(), PlanetId=1, Kind=CommandKind.PlaceBuilding, Building=BuildingKind.Farm,X=first.FindPlanet(1).Buildings[0].X+2,Y=first.FindPlanet(1).Buildings[0].Y-1 });
            Finish(first); profile.Observe(first.State);
            profile=new CampaignProgress(directory); profile.Observe(new GameSimulation(SaveCodec.FromJson(start)).State);
            Check(profile.Completed==1 && profile.CanStart(MissionId.VesperConvoy),"Older slot revoked earned access");
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory,true); }
    }
}
