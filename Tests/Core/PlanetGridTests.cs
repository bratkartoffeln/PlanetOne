using System;
using System.Collections.Generic;
using PlanetOne.Core;

internal static class PlanetGridTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("Five hex expansion matches actual neighbours at the equator and both poles",Topology);
        run("Construction needs a completed friendly anchor at execution as well as in the preview",BuildRadius);
        run("Loaded freight, builder and tank cross the atlas seam and resume after saving",SeamTransit);
    }

    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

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

    private static void BuildRadius()
    {
        var s=GameSimulation.CreateDefault();var p=s.FindPlanet(1);
        var hq=p.Buildings[0];hq.X=4;hq.Y=8;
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
            var hq=p.Buildings[0];hq.X=polar?6:1;hq.Y=polar?0:8;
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
