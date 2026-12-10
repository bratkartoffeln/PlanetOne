using System;
using System.Collections.Generic;
using System.IO;
using PlanetOne.Core;

internal static class InvasionTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("M5 yard transfers actual port goods and produces one paid warship", Yard);
        run("Shipbuilding queues preserve order, limit, ownership and paid cancellation", ShipQueues);
        run("M5 space weapons obey peace visibility ammunition and actual cargo loss", Combat);
        run("Several ships independently close and fire on one ordered target across a reload",SharedTarget);
        run("Two fleets acquire distinct enemies, pursue and fire without orders",AutomaticFleet);
        run("Space missiles track a moving ship across save/load and damage it once on arrival", GuidedFlight);
        run("Evaded and range-limited space missiles burst without damage",MissileMiss);
        run("A space cannon round survives reload and misses a ship that leaves its trajectory", CannonFlight);
        run("A laser engagement maneuvers in three dimensions and breaks on escape", CombatPass);
        run("M5 escort protects transport and retreat does not erase damage", Escort);
        run("M5 ship repair consumes yard parts and time", Repair);
        run("Ship shield refit spends real yard stock after docking and the shield recharges after combat", ShieldRefit);
        run("Fleet battle fixture builds paid AI reinforcements and fights after reload", FleetBattle);
        run("M5 troops retain identity through partial unloading and carrier loss", Troops);
        run("M5 landing rejects peace occupied areas and active shields", Landing);
        run("M5 flak attacks transitions but not distant space", Flak);
        run("M5 capture requires infantry time supply and leaves defenders alive", Capture);
        run("M5 orbital fire has warning delay ammunition and shield counterplay", Bombard);
        run("M5 transport saves resume exactly and reject duplicate troop identities", Persistence);
        run("M5 version four migrates healthy ships without changing stock", Migration);
        run("M5 invasion fixture has finite identifiable transported troops", Fixture);
        run("M5 complete approach landing beachhead and occupation uses normal commands", FullInvasion);
        run("M5 evacuation requires nearby troops and retains their damage", Evacuation);
        run("M5 contested occupation resets and foreign buildings resist control", Contested);
        run("M5 destroyed headquarters remain repairable with finite pioneer parts", Ruins);
    }
    private static void Check(bool v,string message) { if(!v) throw new Exception(message); }
    private static bool Cmd(GameSimulation s,CommandKind k,long actor=0,long target=0,int planet=1,int value=0,int x=0,int y=0,int amount=0)
    { long id=s.NextCommandId();s.Enqueue(new SimCommand {Id=id,IssuerId=1,Kind=k,ActorId=actor,TargetId=target,PlanetId=planet,IntValue=value,X=x,Y=y,Amount=amount});s.Step();return s.State.CommandResults.Find(r=>r.CommandId==id).Success; }
    private static GameSimulation World()
    { var s=GameSimulation.CreateDefault();s.State.InvasionTestFixture=true;s.FindPlanet(2).OwnerId=2;s.State.Relations[0].Relation=RelationKind.War;s.State.Factions[0].Research.Completed.Add(Technology.Transport);foreach(var p in s.State.Planets){Array.Clear(p.Terrain,0,p.Terrain.Length);Array.Clear(p.OreRemaining,0,p.OreRemaining.Length);}return s; }
    private static void Yard()
    {
        var s=World();var p=s.FindPlanet(1);var port=InvasionFixture.AddBuilding(s,1,BuildingKind.Spaceport,9,5);
        port.Inventory=new[]{20,0,80,40,0,0,0};var yard=InvasionFixture.AddShip(s,1,1,ShipKind.OrbitalYard);
        Check(!Cmd(s,CommandKind.BuildShip,target:port.Id,value:(int)ShipKind.Corvette),"Port bypassed yard");
        Check(Cmd(s,CommandKind.BuildWarship,yard.Id,value:(int)ShipKind.Corvette),"Yard rejected");
        Check(s.State.Ships.Count==1 && !yard.ProductionPaid,"Instant free ship");
        for(int i=0;i<6500 && s.State.Ships.Count==1;i++)s.Step();
        Check(s.State.Ships.Count==2,"Paid ship not produced");
        Check(p.ConsumedTotals[2]>=20 && p.ConsumedTotals[3]>=8 && yard.ProductionKind==-1,"Cost or completion wrong");SaveCodec.Validate(s.State);
    }
    private static void ShipQueues()
    {
        var s=World();var p=s.FindPlanet(1);
        var port=InvasionFixture.AddBuilding(s,1,BuildingKind.Spaceport,9,5);
        var yard=InvasionFixture.AddShip(s,1,1,ShipKind.OrbitalYard);
        int scout=(int)ShipKind.Scout, corvette=(int)ShipKind.Corvette;
        var cost=Definitions.Ships[scout].Cost;
        yard.Cargo=(int[])cost.Clone();
        int people=p.Population;
        Check(Cmd(s,CommandKind.BuildWarship,yard.Id,value:scout) && yard.ProductionPaid,"Scout not paid");
        Check(Cmd(s,CommandKind.BuildWarship,yard.Id,value:corvette) && Cmd(s,CommandKind.BuildWarship,yard.Id,value:scout),"Could not queue mixed ships");
        Check(Cmd(s,CommandKind.CancelShipBuild,yard.Id,value:scout) && yard.ProductionPaid && yard.ShipQueue.Count==1,"Removed active instead of waiting scout");
        Check(Cmd(s,CommandKind.CancelShipBuild,yard.Id,value:scout) && yard.ProductionKind==corvette && !yard.ProductionPaid &&
            p.Population==people && yard.Cargo[(int)ResourceKind.Metal]==cost[(int)ResourceKind.Metal],"Paid cancellation or promotion invalid");
        for(int i=0;i<GameSimulation.ShipBuildLimit;i++)Check(Cmd(s,CommandKind.BuildShip,target:port.Id),"Port refused legal queue entry");
        Check(!Cmd(s,CommandKind.BuildShip,target:port.Id),"Accepted 21st order");
        var other=InvasionFixture.AddBuilding(s,2,BuildingKind.Spaceport,9,5);
        Check(!Cmd(s,CommandKind.CancelShipBuild,target:other.Id),"Foreign port accepted cancellation");
        var loaded=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        var restored=loaded.FindBuilding(port.Id);
        Check(restored.ShipQueue.Count==19 && Cmd(loaded,CommandKind.CancelShipBuild,target:port.Id) && restored.ShipQueue.Count==18,"Lost queued order on restore");
        port.Inventory=(int[])Definitions.Ships[(int)ShipKind.Freighter].Cost.Clone();
        s.Step(600);
        Check(s.State.Ships.Exists(v=>v.Kind==ShipKind.Freighter) && port.ShipQueue.Count<19,"Completion failed to advance port queue");
    }

    private static void Combat()
    {
        var s=World();var a=InvasionFixture.AddShip(s,1,1,ShipKind.Corvette);var b=InvasionFixture.AddShip(s,1,2,ShipKind.Freighter);b.Order=ShipOrder.Hold;b.Cargo[2]=20;
        s.State.Relations[0].Relation=RelationKind.Peace;Check(!Cmd(s,CommandKind.AttackShip,a.Id,b.Id),"Peace ignored");
        s.State.Relations[0].Relation=RelationKind.War;b.X=200;b.Y=200;Check(!Cmd(s,CommandKind.AttackShip,a.Id,b.Id),"Hidden target allowed");
        a.X=b.X=30;a.Y=b.Y=30;b.Altitude=2;
        Check(Cmd(s,CommandKind.AttackShip,a.Id,b.Id),"Attack rejected");s.Step();
        Check(a.Ammunition==32 && b.Health==100,"Corvette fired outside its shortened spatial range");s.Step(250);
        Check(b.Health<100 && a.Ammunition<32,"No real damage/ammo");s.Step(200);Check(b.Destroyed && s.State.SpaceLostTotals[2]==20,"Cargo loss wrong");s.DestroyShip(b.Id);Check(s.State.SpaceLostTotals[2]==20,"Double loss");SaveCodec.Validate(s.State);
    }
    private static void SharedTarget()
    {
        var game=World();var near=InvasionFixture.AddShip(game,1,1,ShipKind.Corvette);
        var far=InvasionFixture.AddShip(game,1,1,ShipKind.EscortFrigate);
        var target=InvasionFixture.AddShip(game,1,2,ShipKind.Freighter);
        target.X=near.X=far.X=30;target.Y=30;near.Y=29;far.Y=25;
        target.Order=ShipOrder.Hold;near.Ammunition=far.Ammunition=1;
        foreach(var ship in new[]{near,far})
            game.Enqueue(new SimCommand{Id=game.NextCommandId(),IssuerId=1,PlanetId=0,
                Kind=CommandKind.AttackShip,ActorId=ship.Id,TargetId=target.Id});
        game.Step();
        Check(near.Ammunition==0 && far.Ammunition==1 && far.CombatTargetId==target.Id && near.CombatTargetId==target.Id,
            "First shot consumed the second ship's target or ammunition");
        var resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        var second=resumed.State.Ships.Find(s=>s.Id==far.Id);
        var first=resumed.State.Ships.Find(s=>s.Id==near.Id);
        for(int i=0;i<300 && second.Ammunition>0;i++)resumed.Step();
        Check(second.Ammunition==0 && second.CombatTargetId==target.Id && first.CombatTargetId==target.Id,
            "Second ship failed to close and fire after reload");
        resumed.DestroyShip(target.Id);resumed.Step();
        Check(first.Order==ShipOrder.Hold && second.Order==ShipOrder.Hold && first.CombatTargetId==0 && second.CombatTargetId==0,
            "Destroyed target retained an attacker");
    }

    private static void AutomaticFleet()
    {
        var game=World();var fleet=new List<ShipState>();
        for(int owner=1;owner<=2;owner++)
            for(int row=0;row<3;row++)
            {
                var ship=InvasionFixture.AddShip(game,1,owner,ShipKind.Corvette);
                ship.X=30+4*(owner-1);ship.Y=30+row*.7;ship.Order=ShipOrder.Hold;fleet.Add(ship);
            }
        game.State.Relations[0].Relation=RelationKind.Peace;game.Step();
        Check(fleet.TrueForAll(s=>s.AutoCombatTargetId==0),"Neutral contacts engaged");
        var home=fleet[1].FlightPosition;
        game.State.Relations[0].Relation=RelationKind.War;game.Step();
        var contacts=new HashSet<long>();
        foreach(var ship in fleet)
            Check(ship.Order==ShipOrder.Hold && ship.AutoCombatTargetId!=0 && contacts.Add(ship.AutoCombatTargetId),
                "Ship did not acquire its own hostile contact");
        var resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        for(int i=0;i<220 && fleet.Exists(s=>s.Ammunition==32);i++){game.Step();resumed.Step();}
        Check(fleet.TrueForAll(s=>s.Ammunition<32 && Math.Abs(s.X-(s.OwnerId==1?30:34))>.05),"Not every ship pursued and fired");
        Check(SaveCodec.ToJson(game.State)==SaveCodec.ToJson(resumed.State),"Resumed fleet diverged");
        Check(Cmd(game,CommandKind.AttackShip,fleet[0].Id,fleet[5].Id) && fleet[0].AutoCombatTargetId==0 &&
            fleet[0].CombatTargetId==fleet[5].Id,"Manual attack did not override local contact");
        game.State.Relations[0].Relation=RelationKind.Peace;game.Step();
        Check(fleet.TrueForAll(s=>s.AutoCombatTargetId==0 && s.Order!=ShipOrder.Attack),"Peace retained target locks");
        var defender=fleet[1];
        Check(defender.CombatOrigin.HasValue && fleet[0].CombatOrigin==null,"Return point lost or manual order retained it");
        resumed=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        defender=resumed.State.Ships.Find(s=>s.Id==defender.Id);
        for(int i=0;i<500 && defender.CombatOrigin.HasValue;i++)resumed.Step();
        Check(!defender.CombatOrigin.HasValue && (defender.FlightPosition-home).Length<.15,
            "Defender did not return after reload: "+defender.Status+" distance="+(defender.FlightPosition-home).Length+
            " position="+defender.X+"/"+defender.Y+" origin="+defender.CombatOrigin?.X+"/"+defender.CombatOrigin?.Y);
    }

    private static void GuidedFlight()
    {
        foreach(bool close in new[]{false,true})
        {
            var s=World();var launcher=InvasionFixture.AddShip(s,1,1,ShipKind.TorpedoShip);
            var target=InvasionFixture.AddShip(s,1,2,ShipKind.Freighter);
            launcher.X=30;launcher.Y=target.Y=30;target.X=close?30.18:32;launcher.Order=target.Order=ShipOrder.Hold;
            launcher.Ammunition=1;
            s.Step();Check(s.State.Missiles?.Count==1 && launcher.Ammunition==0 && target.Health==100,"Launch applied impact damage");
            if(!close)target.Altitude+=.4;
            var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
            s.Step();restored.Step();
            Check(target.Order==ShipOrder.Hold && target.Status.Contains("Rakete") && Math.Abs(target.VerticalVelocity)>.001 &&
                Math.Abs(target.VelocityY)>.001,"An unarmed ship did not bank on its first movement tick under missile lock");
            s.Step(79);restored.Step(79);
            double expected=close?100-1.5*Definitions.SpaceWeapons[(int)launcher.Kind].Damage:100;
            Check(target.Health==expected && s.State.Missiles==null,"Incorrect impact after evasion at "+(close?"short":"long")+" range: "+target.Health);
            Check(restored.State.Ships.Find(x=>x.Id==target.Id).Health==target.Health && restored.State.Missiles==null,"Missile lost or duplicated on load");
        }
    }

    private static void MissileMiss()
    {
        foreach(bool evade in new[]{false,true})
        {
            var game=World();var launcher=InvasionFixture.AddShip(game,1,1,ShipKind.TorpedoShip);
            var target=InvasionFixture.AddShip(game,1,2,ShipKind.Freighter);
            launcher.X=30;target.X=32;launcher.Y=target.Y=30;launcher.Order=target.Order=ShipOrder.Hold;
            launcher.Ammunition=1;game.Step();
            var missile=game.State.Missiles[0];var start=missile.Position;
            target.X=evade?29:36;
            game.Step(85);
            CombatPresentationEvent burst=null;
            foreach(var fact in game.CombatPresentationEvents)if(fact.Kind==CombatVisualKind.Airburst)burst=fact;
            Check(game.State.Missiles==null && target.Health==100 && burst!=null && burst.TargetId==0,"Missed missile needs a harmless airburst");
            Check((missile.Position-start).Length<=Definitions.MissileFlightRange+.0001,"Missile passed its range limit");
        }
    }

    private static void CannonFlight()
    {
        var s=World();var escort=InvasionFixture.AddShip(s,1,1,ShipKind.EscortFrigate);
        var target=InvasionFixture.AddShip(s,1,2,ShipKind.Freighter);
        escort.X=30;target.X=31;escort.Y=target.Y=30;escort.Order=target.Order=ShipOrder.Hold;
        escort.Ammunition=1;s.Step();
        Check(escort.Ammunition==0 && s.State.Rounds?.Count==1 && target.Health==100,"Cannon applied damage at launch");
        var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        target.Altitude+=1;s.Step(40);restored.Step(40);
        Check(target.Health==100 && s.State.Rounds==null,"Escaping ship took cannon damage");
        Check(restored.State.Ships.Find(ship=>ship.Id==target.Id).Health==100-Definitions.SpaceWeapons[(int)escort.Kind].Damage &&
            restored.State.Rounds==null,"Reload lost or duplicated a cannon hit");
    }

    private static void CombatPass()
    {
        var s=World();var a=InvasionFixture.AddShip(s,1,1,ShipKind.Corvette);
        var b=InvasionFixture.AddShip(s,1,2,ShipKind.Corvette);
        a.X=30;b.X=31;a.Y=b.Y=30;b.Order=ShipOrder.Hold;
        Check(Cmd(s,CommandKind.AttackShip,a.Id,b.Id),"Attack rejected");s.Step(20);
        Check(Math.Abs(a.Altitude)>.001 && Math.Abs(b.Altitude)>.001,"Combatants failed to bank");
        bool laser=false;foreach(var e in s.CombatPresentationEvents)laser|=e.Kind==CombatVisualKind.Laser;
        Check(laser,"Corvette laser did not fire");
        b.Order=ShipOrder.Retreat;b.X=a.X+2;s.Step();
        Check(a.Order==ShipOrder.Hold && a.CombatTargetId==0 && b.Order==ShipOrder.Retreat,"Pursuit continued after escape");
    }
    private static void Escort()
    {
        var s=World();var escort=InvasionFixture.AddShip(s,1,1,ShipKind.EscortFrigate);var cargo=InvasionFixture.AddShip(s,1,1,ShipKind.Freighter);var enemy=InvasionFixture.AddShip(s,1,2,ShipKind.Corvette);enemy.Order=ShipOrder.Hold;
        Cmd(s,CommandKind.EscortShip,escort.Id,cargo.Id);s.Step(40);Check(enemy.Health<140,"Escort did not respond");
        double health=escort.Health;Cmd(s,CommandKind.RetreatShip,escort.Id,planet:2);s.Step(5);Check(escort.Health<=health,"Retreat healed damage");
        enemy.X=200;enemy.Y=200;Check(!s.LocalOrbitThreat(1,1),"Distant ship blocks planet");
    }
    private static void Repair()
    {
        var s=World();var yard=InvasionFixture.AddShip(s,1,1,ShipKind.OrbitalYard);var ship=InvasionFixture.AddShip(s,1,1,ShipKind.Corvette);ship.Health=50;
        Cmd(s,CommandKind.RepairShip,ship.Id,yard.Id);s.Step(40);Check(ship.Health==50,"Free repair");yard.Cargo[3]=2;s.Step(50);Check(ship.Health==82 && yard.Cargo[3]==0,"Parts/time not consumed");
    }
    private static void ShieldRefit()
    {
        var s=World();var yard=InvasionFixture.AddShip(s,1,1,ShipKind.OrbitalYard);
        var ship=InvasionFixture.AddShip(s,1,1,ShipKind.Corvette);
        Check(Cmd(s,CommandKind.InstallShipShield,ship.Id,yard.Id),"Refit order rejected");
        s.Step(220);Check(!ship.ShieldInstalled,"Unpaid refit completed");
        yard.Cargo[3]=Definitions.ShieldParts;yard.Cargo[5]=Definitions.ShieldElectronics;
        for(int i=0;i<200 && ship.ShieldWork==0;i++)s.Step();
        Check(ship.ShieldWork>0 && !ship.ShieldInstalled,"Refit skipped dock time");
        s=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        ship=s.State.Ships.Find(x=>x.Id==ship.Id);yard=s.State.Ships.Find(x=>x.Id==yard.Id);s.Step(190);
        Check(ship.ShieldInstalled && ship.ShieldCharge==ship.ShieldCapacity && yard.Cargo[3]==0 && yard.Cargo[5]==0,"Refit failed across save/load");
        Check(!Cmd(s,CommandKind.InstallShipShield,ship.Id,yard.Id),"Duplicate refit accepted");
        var attacker=InvasionFixture.AddShip(s,1,2,ShipKind.Corvette);
        ship.Order=attacker.Order=ShipOrder.Hold;ship.Ammunition=0;attacker.Ammunition=1;
        ship.X=30;ship.Y=30;attacker.X=31;attacker.Y=30;attacker.Altitude=ship.Altitude;
        double hp=ship.Health;s.Step(10);
        Check(ship.Health==hp && ship.ShieldCharge<ship.ShieldCapacity && ship.ShieldDelay>0,"Hit bypassed shield");
        s.Step(650);Check(ship.ShieldCharge==ship.ShieldCapacity,"Shield did not recharge");
    }

    private static void FleetBattle()
    {
        var s=GameSimulation.CreateFleetBattleFixture();
        foreach(var f in s.State.Factions)
        {
            var home=s.FindPlanet(f.Id);var hq=home.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            var port=home.Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            for(int r=0;r<Definitions.ResourceCount;r++)Check(hq.Inventory[r]+port.Inventory[r]==1000,"Missing battle supply");
            Check(s.State.Ships.FindAll(v=>v.OwnerId==f.Id).Count==4,"Missing starting fleet");
        }
        s=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        bool built=false,hit=false;
        for(int i=0;i<5000 && !(built&&hit);i++)
        {
            s.Step();
            built=s.State.Ships.FindAll(v=>v.OwnerId==2).Count>4 && s.FindPlanet(2).ConsumedTotals[2]>=20;
            hit=s.State.Ships.Exists(v=>v.OwnerId==1 && v.Health<Definitions.SpaceWeapons[(int)v.Kind].Health);
        }
        Check(built && hit,"Computer fleet failed paid build or combat: build="+built+" hit="+hit);
        SaveCodec.Validate(s.State);
    }

    private static void Troops()
    {
        var s=World();var port=InvasionFixture.AddBuilding(s,1,BuildingKind.Spaceport,9,5);var carrier=InvasionFixture.AddShip(s,1,1,ShipKind.LandingTransport);
        s.Step();var ids=new long[4];for(int i=0;i<4;i++){var u=InvasionFixture.AddUnit(s,1,1,UnitKind.Infantry,9,4);u.Health=40;u.Ammunition=3;ids[i]=u.Id;Check(Cmd(s,CommandKind.LoadTroop,carrier.Id,u.Id),"Load failed");}
        Check(s.FindPlanet(1).Units.Count==0 && carrier.Troops.Count==4,"Troops exist twice");
        var pos=s.GetOrbitPosition(2);carrier.X=pos.X;carrier.Y=pos.Y;carrier.Order=ShipOrder.Hold;
        Check(Cmd(s,CommandKind.LandTransport,carrier.Id,planet:2,x:3,y:9),"Land rejected");s.Step(165);Check(carrier.TransportPhase==TransportPhase.Landed,"Did not land");
        for(int i=0;i<2;i++) Check(Cmd(s,CommandKind.UnloadTroop,carrier.Id,ids[i],planet:2),"Unload failed");
        s.DestroyShip(carrier.Id);Check(s.FindPlanet(2).Units.Count==2 && carrier.Troops.TrueForAll(u=>u.Destroyed),"Loss duplicated/deleted landed troops");
        Check(s.FindPlanet(2).Units[0].Health==40 && s.FindPlanet(2).Units[0].Ammunition==3,"Transfer reset state");SaveCodec.Validate(s.State);
        Check(port!=null,"Port missing");
    }
    private static void Landing()
    {
        var s=World();var ship=InvasionFixture.AddShip(s,2,1,ShipKind.LandingTransport);
        s.State.Relations[0].Relation=RelationKind.Peace;Check(!Cmd(s,CommandKind.LandTransport,ship.Id,planet:2,x:3,y:9),"Peace landing");
        s.State.Relations[0].Relation=RelationKind.War;Check(!Cmd(s,CommandKind.LandTransport,ship.Id,planet:2,x:8,y:6),"Building landing");
        var shield=InvasionFixture.AddBuilding(s,2,BuildingKind.ShieldGenerator,3,7);shield.Operational=true;
        Check(s.LandingError(ship,s.FindPlanet(2),3,9)!=null,"Shield bypassed");shield.Operational=false;Check(s.LandingError(ship,s.FindPlanet(2),3,9)==null,"Inactive shield blocks");
        var world=s.FindPlanet(2);
        shield.X=0;shield.Y=world.Height/2;shield.Operational=true;
        var origin=PlanetGeography.Direction(world,HexGrid.ToWorld(shield.X,shield.Y).X,shield.Y);
        var east=GeodesicGrid.Unit(-origin.Z,0,origin.X);
        foreach(double factor in new[]{-.99,.99,-1.01,1.01})
        {
            double arc=GameSimulation.ShieldAngle(world)*factor;
            var dir=new GlobeDirection(origin.X*Math.Cos(arc)+east.X*Math.Sin(arc),origin.Y*Math.Cos(arc),origin.Z*Math.Cos(arc)+east.Z*Math.Sin(arc));
            var point=PlanetGeography.SurfacePoint(world,dir);double row=point.Y/HexGrid.RowHeight;
            Check(s.Shielded(world,1,point.X-HexGrid.ToWorld(0,row).X,row)==(Math.Abs(factor)<1),"Shield coverage at the chart seam");
        }
    }
    private static void Flak()
    {
        var s=World();var ship=InvasionFixture.AddShip(s,2,1,ShipKind.LandingTransport);var aa=InvasionFixture.AddUnit(s,2,2,UnitKind.AntiAir,4,7);
        s.Step(60);Check(ship.Health==180 && aa.Ammunition==16,"Ground flak hit space");
        Cmd(s,CommandKind.LandTransport,ship.Id,planet:2,x:3,y:9);s.Step(165);Check(ship.Health<180 && aa.Ammunition<16,"No transition damage");
    }
    private static void Capture()
    {
        var s=World();var p=s.FindPlanet(2);var hq=p.Buildings[0];var infantry=InvasionFixture.AddUnit(s,2,1,UnitKind.Infantry,hq.X-1,hq.Y);infantry.Ammunition=0;
        var survivor=InvasionFixture.AddUnit(s,2,2,UnitKind.Infantry,17,13);survivor.Ammunition=0;
        Check(Cmd(s,CommandKind.CaptureBuilding,infantry.Id,hq.Id,2),"Capture rejected");s.Step(180);Check(p.OwnerId==2,"Captured without supply");
        s.State.Beachheads.Add(new BeachheadState {Id=s.State.NextEntityId++,PlanetId=2,OwnerId=1,X=5,Y=6,Progress=Definitions.BeachheadSeconds,Food=8});
        var stock=(int[])hq.Inventory.Clone();s.Step(2);Check(p.OwnerId==1 && !survivor.Destroyed && survivor.OwnerId==2,"Capture deleted resistance");Check(hq.Inventory[2]==stock[2],"Stock changed on capture");SaveCodec.Validate(s.State);
    }
    private static void Bombard()
    {
        var s=World();var p=s.FindPlanet(2);var hq=p.Buildings[0];var ship=InvasionFixture.AddShip(s,2,1,ShipKind.TorpedoShip);var u=InvasionFixture.AddUnit(s,2,1,UnitKind.Infantry,hq.X-1,hq.Y);u.Ammunition=0;
        Check(Cmd(s,CommandKind.OrbitalBombard,ship.Id,planet:2,x:hq.X,y:hq.Y),"Bombard rejected");Check(hq.Health==160,"No warning window");s.Step(132);Check(hq.Health==90 && ship.Ammunition==14 && p.OwnerId==2,"Bombard wrong");
    }
    private static void Persistence()
    {
        var s=World();var ship=InvasionFixture.AddShip(s,2,1,ShipKind.LandingTransport);Cmd(s,CommandKind.LandTransport,ship.Id,planet:2,x:3,y:9);s.Step(30);
        var copy=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));s.Step(150);copy.Step(150);Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(copy.State),"Descent continuation diverges");
        var u=InvasionFixture.AddUnit(s,1,1,UnitKind.Infantry,2,2);ship.Troops.Add(u);
        bool rejected=false;try{SaveCodec.Validate(s.State);}catch(InvalidDataException){rejected=true;}Check(rejected,"Duplicate ID accepted");
    }
    private static void Migration()
    {
        var s=World();var ship=InvasionFixture.AddShip(s,1,1,ShipKind.Freighter);ship.Cargo[2]=12;
        string json=SaveCodec.ToJson(s.State).Replace("\"Version\":"+SaveCodec.CurrentVersion,"\"Version\":4");var restored=SaveCodec.FromJson(json);
        Check(restored.Version==SaveCodec.CurrentVersion && restored.Ships[0].Health==100 && restored.Ships[0].Cargo[2]==12,"V4 migration changed cargo");
    }
    private static void Fixture()
    {var s=InvasionFixture.Create();Check(s.State.InvasionTestFixture && s.State.Ships.Find(v=>v.Kind==ShipKind.LandingTransport).Troops.Count==4,"Fixture transport missing");SaveCodec.Validate(s.State);}
    private static void FullInvasion()
    {
        var s=InvasionFixture.Create();s.State.Paused=false;var carrier=s.State.Ships.Find(v=>v.Kind==ShipKind.LandingTransport);
        foreach(var ship in s.State.Ships) if(ship.OwnerId==1 && ship.Kind!=ShipKind.OrbitalYard) Check(Cmd(s,CommandKind.FlyShip,ship.Id,planet:2),"Approach rejected: "+s.State.LastMessage);
        for(int i=0;i<5000 && (!s.AtPlanetDock(carrier,2) || !s.State.Ships.Exists(v=>v.OwnerId==2 && v.Destroyed));i++)s.Step();Check(s.State.Ships.Exists(v=>v.OwnerId==2 && v.Destroyed),"Corvette survives");
        Check(!carrier.Destroyed && Cmd(s,CommandKind.LandTransport,carrier.Id,planet:2,x:4,y:9),"Landing failed");s.Step(170);
        var ids=carrier.Troops.ConvertAll(u=>u.Id);foreach(var id in ids) Check(Cmd(s,CommandKind.UnloadTroop,carrier.Id,id,2),"Unload failed");
        var p=s.FindPlanet(2);var e=p.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Engineer);
        Check(Cmd(s,CommandKind.EstablishBeachhead,e.Id,planet:2,x:(int)e.X,y:(int)e.Y),"Beachhead failed");s.Step(140);
        var infantry=p.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Infantry);Check(Cmd(s,CommandKind.MoveUnit,infantry.Id,planet:2,x:7,y:6),"Move rejected");s.Step(160);
        Check(Cmd(s,CommandKind.CaptureBuilding,infantry.Id,p.Buildings[0].Id,2),"Capture rejected at "+infantry.X+"/"+infantry.Y);s.Step(180);
        Check(p.OwnerId==1,"Occupation failed: "+p.Buildings[0].Status);SaveCodec.Validate(s.State);
    }
    private static void Evacuation()
    {
        var s=World();var carrier=InvasionFixture.AddShip(s,2,1,ShipKind.LandingTransport);
        Check(Cmd(s,CommandKind.LandTransport,carrier.Id,planet:2,x:3,y:9),"Evacuation carrier landing rejected");s.Step(165);
        Check(carrier.TransportPhase==TransportPhase.Landed,"Evacuation carrier never landed");
        var u=InvasionFixture.AddUnit(s,2,1,UnitKind.Infantry,1,1);u.Health=31;
        Check(!Cmd(s,CommandKind.LoadTroop,carrier.Id,u.Id,2),"Remote evacuation allowed");
        // The landed carrier occupies its center; boarding happens from a free adjacent hex.
        Check(Cmd(s,CommandKind.MoveUnit,u.Id,planet:2,x:3,y:8),"Evacuation move rejected");s.Step(150);
        Check(HexGrid.Distance(u.X,u.Y,carrier.LandingX,carrier.LandingY)<=1.5 && HexGrid.Distance(u.X,u.Y,carrier.LandingX,carrier.LandingY)>.5,"Evacuation approach must remain beside the physical carrier");
        Check(Cmd(s,CommandKind.LoadTroop,carrier.Id,u.Id,2),"Nearby evacuation failed");
        Cmd(s,CommandKind.LaunchTransport,carrier.Id,planet:2);s.Step(165);Check(carrier.TransportPhase==TransportPhase.Space && carrier.Troops[0].Health==31 && !s.FindPlanet(2).Units.Contains(u),"Evacuation lost identity/damage");SaveCodec.Validate(s.State);
    }
    private static void Contested()
    {
        var s=World();var p=s.FindPlanet(2);var b=InvasionFixture.AddBuilding(s,2,BuildingKind.Warehouse,5,5);b.Inventory[2]=17;
        var u=InvasionFixture.AddUnit(s,2,1,UnitKind.Infantry,4,5);u.Ammunition=0;
        Check(Cmd(s,CommandKind.CaptureBuilding,u.Id,b.Id,2),"Capture rejected");s.Step(50);Check(b.CaptureProgress>0,"No progress");
        var defender=InvasionFixture.AddUnit(s,2,2,UnitKind.Infantry,5,4);defender.Ammunition=0;s.Step();Check(b.CaptureProgress==0,"Contested progress not reset");
        defender.X=17;defender.Y=13;s.Step(165);Check(b.OwnerId==1 && b.Inventory[2]==17,"Capture changed actual stock");
        b.OwnerId=2;p.OwnerId=1;Check(!Cmd(s,CommandKind.SetBuildingEnabled,target:b.Id,planet:2),"Strategic owner controls foreign building");
    }
    private static void Ruins()
    {
        var s=World();var p=s.FindPlanet(2);var hq=p.Buildings[0];hq.Destroyed=true;hq.Health=0;hq.Deconstructing=true;hq.Enabled=false;Array.Clear(hq.Inventory,0,6);
        s.Step(5);Check(p.Buildings.Contains(hq),"Control ruin removed permanently");var e=InvasionFixture.AddUnit(s,2,1,UnitKind.Engineer,7,6);
        Check(!Cmd(s,CommandKind.RestoreHeadquarters,e.Id,hq.Id,2),"Free reconstruction");e.Parts=4;
        Check(Cmd(s,CommandKind.RestoreHeadquarters,e.Id,hq.Id,2) && e.Parts==0 && hq.Destroyed,"Reconstruction skipped time/cost");
        var copy=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));s.Step(125);copy.Step(125);
        Check(hq.Health==64 && !hq.Destroyed && SaveCodec.ToJson(s.State)==SaveCodec.ToJson(copy.State),"Reconstruction failed or save diverged");SaveCodec.Validate(s.State);
    }
}
