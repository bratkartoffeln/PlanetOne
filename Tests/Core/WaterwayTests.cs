using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetOne.Core;
using PlanetOne.Platform;

internal static class WaterwayTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("Temperate river connects its lakes and preserves the landing area across seeds",Geography);
        run("Paid coastal yard launches a boat and a completed bridge carries land traffic above it",Navigation);
    }

    private static void Check(bool value,string message){if(!value)throw new Exception(message);}

    private static void Geography()
    {
        foreach(int seed in new[]{1,17,8026,34982,-11})
        {
            var p=GameSimulation.CreateDefault(seed).FindPlanet(1);
            int start=Array.IndexOf(p.Terrain,Waterways.Lake);
            Check(start>=0 && Array.IndexOf(p.Terrain,Waterways.River)>=0,"Missing water on "+seed);
            var seen=new HashSet<int>{start};var pending=new Queue<int>();pending.Enqueue(start);
            while(pending.Count>0)
            {
                int i=pending.Dequeue();
                for(int d=0;d<6;d++)
                {
                    var n=PlanetGrid.Neighbor(p,i%p.Width,i/p.Width,d);int j=n.Y*p.Width+n.X;
                    if(Waterways.IsWater(p.Terrain[j]) && seen.Add(j))pending.Enqueue(j);
                }
            }
            Check(seen.Count==p.Terrain.Count(Waterways.IsWater) && p.Terrain[6*p.Width+8]==0,"Disconnected water or flooded headquarters");
            Check(!p.Roads.Where((road,i)=>road && Waterways.IsWater(p.Terrain[i])).Any(),"Starting road on water");
        }
    }

    private static void Wait(GameSimulation game,Func<bool> done,string reason)
    {
        for(int i=0;i<5000 && !done();i++)game.Step();
        Check(done(),reason+" at "+game.State.Tick+": "+game.State.LastMessage);
    }

    private static void Issue(GameSimulation game,SimCommand c,bool success=true)
    {
        c.Id=game.NextCommandId();c.PlanetId=1;Check(game.Enqueue(c),"Could not enqueue "+c.Kind);game.Step();
        var result=game.State.CommandResults.Find(r=>r.CommandId==c.Id);
        Check(result!=null && result.Success==success,c.Kind+": "+result?.Message);
    }

    private static BuildingState Build(GameSimulation game,BuildingKind kind,int x,int y)
    {
        Issue(game,new SimCommand{Kind=CommandKind.PlaceBuilding,Building=kind,X=x,Y=y});
        var building=game.FindPlanet(1).Buildings.Find(b=>b.Kind==kind && b.X==x && b.Y==y);
        Wait(game,()=>building.Built,"Unfinished "+kind+" "+building.Status);return building;
    }

    private static void Navigation()
    {
        var game=GameSimulation.CreateDefault(8026);var p=game.FindPlanet(1);
        Check(game.ValidatePlacement(1,BuildingKind.Shipyard,10,5)!=null &&
            game.ValidatePlacement(1,BuildingKind.Bridge,10,5)!=null,"Inland water infrastructure accepted");
        Build(game,BuildingKind.Warehouse,8,10);
        int span=Enumerable.Range(0,p.Terrain.Length).First(i=>p.Terrain[i]==Waterways.River &&
            game.ValidatePlacement(1,BuildingKind.Bridge,i%p.Width,i/p.Width)==null);
        int x=span%p.Width,y=span/p.Width,axis=Waterways.BridgeAxis(p,x,y);
        var bank=PlanetGrid.Neighbor(p,x,y,axis);var far=PlanetGrid.Neighbor(p,x,y,axis+3);
        // Keep both bridge ends open by putting the slip at a different riverside cell.
        int site=Enumerable.Range(0,p.Terrain.Length).First(i=>p.Terrain[i]==0 &&
            i!=bank.Y*p.Width+bank.X && i!=far.Y*p.Width+far.X &&
            game.ValidatePlacement(1,BuildingKind.Shipyard,i%p.Width,i/p.Width)==null);
        var yard=Build(game,BuildingKind.Shipyard,site%p.Width,site/p.Width);
        Check(!game.CanTraverse(p,1,UnitKind.Tank,x,y) && game.CanTraverse(p,1,UnitKind.SurveyBoat,x,y),"Open river domains");
        Issue(game,new SimCommand{Kind=CommandKind.PlaceBuilding,Building=BuildingKind.Bridge,X=x,Y=y});
        var bridge=p.Buildings.Single(b=>b.Kind==BuildingKind.Bridge);
        Check(!game.CanTraverse(p,1,UnitKind.Infantry,x,y),"Unbuilt bridge allows a crossing");
        Wait(game,()=>bridge.Built,"Bridge lacks material or builder");
        Check(game.CanTraverse(p,1,UnitKind.Tank,x,y) && GameSimulation.GateEdgeOpen(p,bank,new GridCell(x,y)) &&
            GameSimulation.GateEdgeOpen(p,new GridCell(x,y),far),"Bridge blocks its banks");
        var other=PlanetGrid.Neighbor(p,x,y,(axis+1)%6);
        Check(!GameSimulation.GateEdgeOpen(p,new GridCell(x,y),other) &&
            GameSimulation.GateEdgeOpen(p,new GridCell(x,y),other,true),"Bridge has no distinct deck and shipping channel");

        Issue(game,new SimCommand{Kind=CommandKind.RecruitUnit,TargetId=yard.Id,IntValue=(int)UnitKind.SurveyBoat});
        Wait(game,()=>p.Units.Exists(u=>u.Kind==UnitKind.SurveyBoat),"Boat failed to launch: "+yard.Status);
        var boat=p.Units.Single(u=>u.Kind==UnitKind.SurveyBoat);
        Check(Waterways.IsWater(p.Terrain[(int)boat.Y*p.Width+(int)boat.X]),"Boat launched on dry land");
        Wait(game,()=>boat.DepartureBuilding==0,"Slip not cleared");
        Issue(game,new SimCommand{Kind=CommandKind.MoveUnit,ActorId=boat.Id,X=8,Y=6},false);
        int lake=Array.IndexOf(p.Terrain,Waterways.Lake);
        Issue(game,new SimCommand{Kind=CommandKind.MoveUnit,ActorId=boat.Id,X=lake%p.Width,Y=lake/p.Width});
        game.Step(8);
        game=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));p=game.FindPlanet(1);boat=p.Units.Single(u=>u.Kind==UnitKind.SurveyBoat);
        Wait(game,()=>boat.Order==UnitOrder.Hold && HexGrid.CellAt(boat.X,boat.Y).Equals(new GridCell(lake%p.Width,lake/p.Width)),"Boat failed to reach lake after loading");
        Issue(game,new SimCommand{Kind=CommandKind.MoveUnit,ActorId=boat.Id,X=x,Y=y});
        Wait(game,()=>boat.Order==UnitOrder.Hold && HexGrid.CellAt(boat.X,boat.Y).Equals(new GridCell(x,y)),"Boat failed to pass beneath bridge");
        Check(game.GroundCellAvailable(p,1,UnitKind.Tank,x,y) && !game.GroundCellAvailable(p,1,UnitKind.SurveyBoat,x,y),"Incorrect crossing clearance");
        string path=Path.Combine("TestResults","Reference","waterways.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path));SnapshotStore.Save(path,game.State);
        var tank=InvasionFixture.AddUnit(game,1,1,UnitKind.Tank,bank.X,bank.Y);
        Issue(game,new SimCommand{Kind=CommandKind.MoveUnit,ActorId=tank.Id,X=far.X,Y=far.Y});
        bool usedDeck=false;
        Wait(game,()=>{
            usedDeck|=HexGrid.CellAt(tank.X,tank.Y).Equals(new GridCell(x,y));
            return tank.Order==UnitOrder.Hold && HexGrid.CellAt(tank.X,tank.Y).Equals(far);
        },"Tank failed to cross over stationary boat");
        Check(usedDeck && HexGrid.CellAt(boat.X,boat.Y).Equals(new GridCell(x,y)),"Tank bypassed the deck or displaced boat");
        var start=InvasionFixture.AddBuilding(game,1,BuildingKind.Warehouse,bank.X,bank.Y);
        var finish=InvasionFixture.AddBuilding(game,1,BuildingKind.Warehouse,far.X,far.Y);
        var crossing=game.SupplyPath(1,start.Id,finish.Id);
        Check(crossing!=null && crossing.Count==3 && crossing[1].Equals(new GridCell(x,y)),"Ground freight bypasses the completed deck");
        Issue(game,new SimCommand{Kind=CommandKind.DemolishBuilding,TargetId=p.Buildings.Single(b=>b.Kind==BuildingKind.Bridge).Id});
        Check(!game.CanTraverse(p,1,UnitKind.Tank,x,y) && game.CanTraverse(p,1,UnitKind.SurveyBoat,x,y),"Dismantling did not close the bridge");
    }
}
