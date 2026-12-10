using System;
using System.Collections.Generic;
using PlanetOne.Core;

internal static class SpaceTrafficTests
{
    internal static void Register(Action<string,Action> run)
    {
        run("Ships retain momentum on retarget and preview their stellar detour",FlightCourse);
        run("Both selected stellar passage sides return to a free target on the system plane",PassageSides);
        run("Two offset approaches share a stellar destination without repeated steering reversals",GlancingPasses);
        run("A planet crossing clears the moving globe and returns to the clicked plane",PlanetPassage);
        run("All space unit cruise speeds use the smaller scale and existing saves retain heading",FleetScale);
        run("A fleet patrol repeats both legs, preserves its return on load and accepts a replacement order",Patrol);
        run("Off-axis celestial gravity bends cruise outside the solar exclusion zone",GravityCruise);
        run("Attack preview ends at first firing range and respects hidden contacts",AttackForecast);
        run("Corona radiation accumulates only inside the zone and a central order parks outside",Corona);
        run("Parked ships maintain a saved planet-relative offset until departure",StationKeeping);
        run("Space traffic counterflow stays separated throughout each swept tick",Counterflow);
        run("Space traffic mixed crossing fleets reach distinct occupied destinations",Crossing);
        run("Space traffic own enclosing formation makes room without losing orders",Enclosed);
        run("Space traffic foreign closed formation is not commanded or traversed",ForeignEnclosure);
        run("Space traffic routes around a known protected orbit without transit permission",ProtectedOrbit);
        run("A foreign moon cannot seal the owner's parent-world return port",ParentPortAccess);
        run("Space traffic blocked destination never reports a false arrival",BlockedDestination);
        run("Space traffic newly occupied arrival slot changes after a real stall",OccupiedAfterReservation);
        run("Space traffic production and orbital return find physically free positions",SpawnAndReturn);
        run("Space traffic blocked paid launch waits and completes once after clearing",BlockedSpawn);
        run("Space traffic separated docks transfer real cargo and guide observed AI colonies",DocksAndAi);
        run("Space traffic save load resumes yielding and cargo exactly",Persistence);
        run("Space traffic overlapping saves are rejected without relocating bodies",LegacyOverlap);
    }
    private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    private static void FleetScale()
    {
        double[] formerSpeeds={12,10,16,0,18,14,10,8,10,12};
        for(int i=0;i<Definitions.Ships.Length;i++)
            Check(Math.Abs(Definitions.Ships[i].Speed-formerSpeeds[i]/10)<1e-8,"Unexpected cruise speed for "+(ShipKind)i);
        var freight=new ShipState{Kind=ShipKind.Freighter,Freight=new FreightJob()};
        Check(Math.Abs(freight.CruiseSpeed-2.4)<1e-8,"Freight flight must use double cruise speed");
        var s=World();var ship=Add(s,80,80,ShipKind.Scout);ship.VelocityX=.75;
        var json=SaveCodec.ToJson(s.State).Replace("\"Version\":"+SaveCodec.CurrentVersion,"\"Version\":22")
            .Replace("\"VelocityX\":0.75","\"VelocityX\":7.5");
        var loaded=SaveCodec.FromJson(json).Ships.Find(v=>v.Id==ship.Id);
        Check(Math.Abs(loaded.VelocityX-.75)<1e-9 && loaded.X==80,"Legacy flight speed changed position or direction");
    }
    private static void Patrol()
    {
        var game=World();var first=Add(game,18.25,28,ShipKind.Scout);var second=Add(game,18,30,ShipKind.Corvette);
        long Order(ShipState ship,CommandKind kind,int x=32,int y=29,int faction=1)
        {
            long id=game.NextCommandId();
            Check(game.Enqueue(new SimCommand{Id=id,IssuerId=faction,Kind=kind,PlanetId=1,ActorId=ship.Id,X=x,Y=y}),"Intent not queued");
            return id;
        }
        bool Accepted(long id)=>game.State.CommandResults.Exists(r=>r.CommandId==id && r.Success);
        game.State.Paused=true;
        long start=Order(first,CommandKind.PatrolShip);Order(second,CommandKind.PatrolShip);
        game.Step(8);Check(first.Order==ShipOrder.Hold && first.X==18.25,"Patrol started in tactical pause");
        game.State.Paused=false;game.Step();
        Check(Accepted(start) && first.PatrolStartX==18.25 && second.PatrolStartY==30,"Formation lost individual origins");
        int turns=0, companionTurns=0;bool inbound=false, companionInbound=false;
        for(int i=0;i<1800 && (turns<4 || companionTurns<4);i++)
        {
            CheckedStep(game);
            if(second.PatrolReturning!=companionInbound){companionInbound=second.PatrolReturning;companionTurns++;}
            if(first.PatrolReturning==inbound)continue;
            inbound=first.PatrolReturning;turns++;
            var reached=inbound?new SimPoint(32,29):new SimPoint(18.25,28);
            Check(GameSimulation.AtSpaceDock(first,reached) || Math.Abs(first.X-reached.X)+Math.Abs(first.Y-reached.Y)<1.4,"Turned before arriving");
            if(turns!=1)continue;
            var forecast=new List<SimPoint>(game.PredictFlight(first,new SimCommand{Kind=CommandKind.PatrolShip,X=32,Y=29},1));
            Check(forecast.Count>1 && Math.Abs(forecast[forecast.Count-1].X-18.25)<1.4,"Return preview follows wrong leg");
            var restored=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
            restored.Step(8);game.Step(8);
            Check(SaveCodec.ToJson(game.State)==SaveCodec.ToJson(restored.State),"Saved return flight diverged");
        }
        Check(turns>=4 && companionTurns>=4 && second.Order==ShipOrder.Patrol,"Fleet stopped before both ships completed two circuits");
        long outside=Order(first,CommandKind.PatrolShip,int.MaxValue),foreign=Order(second,CommandKind.StopShipPatrol,faction:2);
        game.Step();Check(!Accepted(outside) && !Accepted(foreign) && first.Order==ShipOrder.Patrol && second.Order==ShipOrder.Patrol,"Invalid order replaced a patrol");
        long stop=Order(first,CommandKind.StopShipPatrol);Move(game,second,20,36);game.Step(320);
        Check(Accepted(stop) && first.Order==ShipOrder.Hold && second.Order==ShipOrder.Hold && Math.Abs(second.Y-36)<.1,"Stop or replacement did not persist");
        var carrier=Add(game,40,36);carrier.Cargo[(int)ResourceKind.Metal]=2;
        long busy=Order(carrier,CommandKind.PatrolShip);game.Step();
        Check(!Accepted(busy) && carrier.Cargo[(int)ResourceKind.Metal]==2,"A patrol commandeered a loaded freighter");
        var freighter=Add(game,45,38,ShipKind.Freighter);
        Order(freighter,CommandKind.PatrolShip);game.Step();Check(freighter.Order==ShipOrder.Patrol,"Idle freighter failed to patrol");
        game.Enqueue(new SimCommand{Id=game.NextCommandId(),IssuerId=1,PlanetId=1,ActorId=freighter.Id,Kind=CommandKind.SetAutoSupply,BoolValue=true});
        game.Step();Check(freighter.AutoSupply && freighter.Order!=ShipOrder.Patrol,"Automatic supply left the former patrol running");
    }
    private static void FlightCourse()
    {
        var s=World();var ship=Add(s,-14,0,ShipKind.Scout);
        foreach(var body in s.State.Planets)if(!s.IsPlanetKnown(1,body.Id))
            s.State.SpaceSightings.Add(new SpaceSighting{FactionId=1,PlanetId=body.Id});
        var command=new SimCommand{Id=s.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.MoveShipPosition,ActorId=ship.Id,X=14,Y=0};
        s.Enqueue(command);
        string saved=SaveCodec.ToJson(s.State);
        var forecast=new List<SimPoint>(s.PredictFlight(ship,command,1));
        Check(forecast.Count>6 && SaveCodec.ToJson(s.State)==saved,"Preview mutated state or failed to reach cruise");
        int sample=1;double excursion=0,minRadius=20;
        for(int i=0;i<600;i++)
        {
            s.Step();double r=ship.FlightPosition.Length;minRadius=Math.Min(minRadius,r);
            excursion=Math.Max(excursion,Math.Abs(ship.Altitude));
            if(sample<forecast.Count && (ship.FlightPosition-forecast[sample]).Length<.00001)sample++;
            if(ship.Order==ShipOrder.Hold)break;
        }
        Check(sample==forecast.Count && excursion>2.65 && Math.Abs(ship.Altitude)<.05 && minRadius>=GameSimulation.CoronaRadius && Math.Abs(ship.X-14)<.05,
            "Forecast or corona bypass diverged: samples="+sample+"/"+forecast.Count+" radius="+minRadius+" x="+ship.X);
        Move(s,ship,40,0);s.Step(35);double before=ship.VelocityX;Move(s,ship,-20,4);s.Step();
        Check(before>.4 && ship.VelocityX>0 && ship.VelocityX<before,"Retarget reversed the ship instantaneously");
        var loaded=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));s.Step(45);loaded.Step(45);
        Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(loaded.State),"Momentum changed on loading a turn");
    }

    private static void PassageSides()
    {
        foreach(int side in new[]{-1,1})
        {
            var game=World();var ship=Add(game,-14,0,ShipKind.Scout);
            var order=new SimCommand{Id=game.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.MoveShipPosition,ActorId=ship.Id,X=14,IntValue=side};
            game.Enqueue(order);
            double altitude=0;
            bool restored=false;
            for(int i=0;i<600;i++)
            {
                game.Step();
                altitude=Math.Max(altitude,side*ship.Altitude);
                Check(ship.FlightPosition.Length>=GameSimulation.CoronaRadius,"Flight crossed the corona");
                if(!restored && altitude>2)
                {
                    var copy=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
                    var saved=copy.State.Ships.Find(s=>s.Id==ship.Id);
                    Check(saved.Altitude==ship.Altitude && saved.VerticalVelocity==ship.VerticalVelocity && saved.PassageSide==side,"Passage lost height, momentum or side on load");
                    restored=true;
                }
                if(ship.Order==ShipOrder.Hold)break;
            }
            Check(restored && altitude>2.65 && (ship.FlightPosition-new SimPoint(14,0)).Length<.05,"Ship failed to use the chosen passage and return to the plane");
        }
    }

    private static void GlancingPasses()
    {
        var game=World();var ships=new[]{Add(game,-14,1,ShipKind.Scout),Add(game,-14,2,ShipKind.Scout)};
        var lastDirection=new int[2];var reversals=new int[2];var lastSpeed=new double[2];
        foreach(var ship in ships)Move(game,ship,14,0);
        for(int tick=0;tick<650;tick++)
        {
            game.Step();
            for(int i=0;i<ships.Length;i++)
            {
                var ship=ships[i];if(ship.X>4)continue;
                double acceleration=(ship.VerticalVelocity-lastSpeed[i])/Definitions.TickSeconds;
                lastSpeed[i]=ship.VerticalVelocity;
                if(Math.Abs(acceleration)<.08)continue;
                int direction=Math.Sign(acceleration);
                if(lastDirection[i]!=0 && direction!=lastDirection[i])reversals[i]++;
                lastDirection[i]=direction;
            }
        }
        for(int i=0;i<ships.Length;i++)Check(reversals[i]<=2 && (ships[i].FlightPosition-new SimPoint(14,0)).Length<.3,
            "Stellar flyby repeatedly reversed steering or missed the destination: "+reversals[i]);
    }

    private static void PlanetPassage()
    {
        var game=World();var planet=game.FindPlanet(1);
        planet.OrbitRadius=80;planet.OrbitPhase=0;planet.OrbitEccentricity=0;planet.OrbitPeriapsis=0;
        planet.OrbitPeriodSeconds=1000000000;
        var centre=game.GetOrbitPosition(planet.Id);
        var ship=Add(game,centre.X-3,centre.Y,ShipKind.Scout);
        int x=(int)Math.Round(centre.X+3),y=(int)Math.Round(centre.Y);
        Move(game,ship,x,y);
        double height=0;
        for(int i=0;i<400;i++)
        {
            game.Step();
            height=Math.Max(height,Math.Abs(ship.Altitude));
            double radius=GameSimulation.NavigationBodyRadius(planet)+Definitions.ShipRadius(ship.Kind);
            Check((game.GetOrbitPosition(planet.Id)-ship.FlightPosition).Length>=radius,"Ship entered the moving planet");
            if(ship.Order==ShipOrder.Hold)break;
        }
        Check(height>GameSimulation.NavigationBodyRadius(planet) && (ship.FlightPosition-new SimPoint(x,y)).Length<.05,"Missing planetary overflight or planar arrival");
    }

    private static void GravityCruise()
    {
        var s=World();var ship=Add(s,-12,6,ShipKind.Freighter);
        Move(s,ship,12,6);double deviation=0;
        for(int i=0;i<1200;i++)
        {
            s.Step();deviation=Math.Max(deviation,Math.Abs(ship.Y-6));
            if(ship.Order==ShipOrder.Hold)break;
        }
        Check(deviation>.025 && ship.Order==ShipOrder.Hold && Math.Abs(ship.Y-6)<.05,
            "Off-axis cruise had no measurable gravity or failed to brake");
    }
    private static void AttackForecast()
    {
        var s=World();s.State.Relations[0].Relation=RelationKind.War;
        var ship=Add(s,75,80,ShipKind.Corvette);var enemy=Add(s,81,80,ShipKind.Freighter,2);
        var order=new SimCommand{Id=s.NextCommandId(),IssuerId=1,PlanetId=1,ActorId=ship.Id,TargetId=enemy.Id,Kind=CommandKind.AttackShip};
        s.Enqueue(order);
        var preview=new List<SimPoint>(s.PredictFlight(ship,order,1));
        Check(preview.Count>1,"Visible target had no attack approach");
        var end=preview[preview.Count-1];int ammo=ship.Ammunition;
        for(int i=0;i<200 && ship.Ammunition==ammo;i++)s.Step();
        Check(ship.Ammunition<ammo && Math.Abs(ship.X-end.X)+Math.Abs(ship.Y-end.Y)<.05,"Red forecast missed first firing position");
        enemy.X+=80;
        Check(new List<SimPoint>(s.PredictFlight(ship,order,1)).Count==0,"Hidden enemy disclosed a path");
    }
    private static void Corona()
    {
        var s=World();var inner=Add(s,0,0);var outer=Add(s,0,2);var safe=Add(s,0,4);
        double health=inner.Health;s.Step(20);
        Check(inner.Health<outer.Health && outer.Health<health && safe.Health==health,"Radiation did not depend on exposure");
        Move(s,safe,0,0);s.Step(220);
        Check(safe.Order==ShipOrder.Hold && safe.Health==health && Math.Sqrt(safe.X*safe.X+safe.Y*safe.Y)>GameSimulation.CoronaRadius,
            "Clicking the star exposed an approaching ship");
    }

    private static void StationKeeping()
    {
        var s=World();var orbit=s.GetOrbitPosition(1);var ship=Add(s,orbit.X+1.4,orbit.Y+.3);
        s.Step(120);orbit=s.GetOrbitPosition(1);
        Check(ship.StationPlanetId==1 && Math.Abs(ship.X-orbit.X-1.4)<.002 && Math.Abs(ship.Y-orbit.Y-.3)<.002,"Parked ship lost its planet-relative offset");
        var copy=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));s.Step(30);copy.Step(30);
        Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(copy.State),"Orbital reference changed on load");
        Move(s,ship,50,50);s.Step(5);Check(ship.StationPlanetId==0 && ship.Order==ShipOrder.MovePosition,"Flight did not release orbital station");
    }
    private static void ProtectedOrbit()
    {
        var s=World();s.State.Relations[0].Relation=RelationKind.Peace;
        var world=s.FindPlanet(2);world.OwnerId=2;world.OrbitRadius=1;world.OrbitEccentricity=0;world.OrbitPhase=0;world.OrbitPeriapsis=0;world.OrbitPeriodSeconds=1000000000;
        var ship=Add(s,-8,0,ShipKind.Scout);Move(s,ship,10,0);bool detour=false;
        for(int i=0;i<600&&ship.Order!=ShipOrder.Hold||i==0;i++)
        {
            CheckedStep(s);var center=s.GetOrbitPosition(2);double x=ship.X-center.X,y=ship.Y-center.Y;
            Check(x*x+y*y>=Definitions.OrbitalRadius*Definitions.OrbitalRadius-.00001,"Detour entered the protected orbit without permission");
            detour|=Math.Abs(ship.Y)>1;
        }
        Check(detour&&ship.Order==ShipOrder.Hold&&Math.Abs(ship.X-10)<.1,"Ship stopped at a protected orbit instead of flying around it");
        Check(!s.HasAccess(1,2,2,AccessRight.CivilTransit),"Detour invented a transit agreement");
    }
    private static void ParentPortAccess()
    {
        var s=World();s.State.Relations[0].Relation=RelationKind.Peace;
        var moon=s.State.Planets.Find(p=>p.ParentId>=0);Check(moon!=null,"Missing moon fixture");moon.ParentId=1;
        moon.OwnerId=2;moon.OrbitRadius=2;moon.OrbitEccentricity=0;moon.OrbitPhase=0;moon.OrbitPeriapsis=0;moon.OrbitPeriodSeconds=1000000000;
        var home=s.GetOrbitPosition(1);var ship=Add(s,home.X+5,home.Y,ShipKind.LandingTransport);
        s.Enqueue(new SimCommand{Id=s.NextCommandId(),IssuerId=1,PlanetId=1,ActorId=ship.Id,Kind=CommandKind.RetreatShip});
        for(int i=0;i<1000;i++)
        {
            CheckedStep(s);var center=s.GetOrbitPosition(moon.Id);double dx=ship.X-center.X,dy=ship.Y-center.Y;
            Check(dx*dx+dy*dy>=.8*.8-.00001,"Return entered a foreign moon's protected local orbit");
            if(ship.Order==ShipOrder.Guard&&s.AtPlanetDock(ship,1))break;
        }
        Check(ship.Order==ShipOrder.Guard&&s.AtPlanetDock(ship,1),"Foreign moon blocked the actual parent port");
        Check(!s.HasAccess(1,2,moon.Id,AccessRight.MilitaryTransit),"Return invented access to the foreign moon");
    }
    private static GameSimulation World(){var s=GameSimulation.CreateDefault();s.State.SpaceTestFixture=true;return s;}
    private static ShipState Add(GameSimulation s,double x,double y,ShipKind kind=ShipKind.Freighter,int owner=1)
    {
        var d=Definitions.Ships[(int)kind];var w=Definitions.SpaceWeapons[(int)kind];
        var ship=new ShipState{Id=s.State.NextEntityId++,Kind=kind,OwnerId=owner,X=x,Y=y,Crew=d.Crew,Health=w.Health,Ammunition=w.Ammo};
        s.State.Ships.Add(ship);return ship;
    }
    private static void Move(GameSimulation s,ShipState ship,int x,int y)
    {s.Enqueue(new SimCommand{Id=s.NextCommandId(),IssuerId=ship.OwnerId,Kind=CommandKind.MoveShipPosition,ActorId=ship.Id,PlanetId=1,X=x,Y=y});}
    private static bool Active(ShipState s){return !s.Destroyed && !s.Consumed && s.TransportPhase==TransportPhase.Space;}
    private static double Dist(ShipState a,ShipState b){return (a.FlightPosition-b.FlightPosition).Length;}
    private static void CheckedStep(GameSimulation s)
    {
        var before=new Dictionary<long,SimPoint>();foreach(var ship in s.State.Ships)if(Active(ship))before[ship.Id]=ship.FlightPosition;
        s.Step();
        for(int i=0;i<s.State.Ships.Count;i++)
        {
            var a=s.State.Ships[i];if(!Active(a))continue;SimPoint pa;
            if(before.TryGetValue(a.Id,out pa))
            {double limit=a.Kind==ShipKind.OrbitalYard?.15:Definitions.Ships[(int)a.Kind].Speed*Definitions.TickSeconds;Check((a.FlightPosition-pa).LengthSquared<=limit*limit+1e-8,"Ship exceeded physical speed: "+a.Id);}
            else pa=a.FlightPosition;
            for(int j=i+1;j<s.State.Ships.Count;j++)
            {
                var b=s.State.Ships[j];if(!Active(b))continue;
                double radius=Definitions.ShipRadius(a.Kind)+Definitions.ShipRadius(b.Kind)+Definitions.SpaceTrafficGap;
                Check(Dist(a,b)>=radius-1e-6,"Ships overlap at tick "+s.State.Tick+": "+a.Id+" / "+b.Id);
                SimPoint pb;if(!before.TryGetValue(b.Id,out pb) || !before.ContainsKey(a.Id))continue;
                var relative=pa-pb;var velocity=(a.FlightPosition-pa)-(b.FlightPosition-pb);
                double speed=velocity.LengthSquared,t=speed<1e-16?0:Math.Max(0,Math.Min(1,-SimPoint.Dot(relative,velocity)/speed));
                Check((relative+velocity*t).LengthSquared>=radius*radius-1e-6,"Swept paths intersect between ticks");
            }
        }
    }
    private static void Counterflow()
    {
        var s=World();var a=Add(s,75,80);var b=Add(s,85,80,ShipKind.Scout);
        Move(s,a,85,80);Move(s,b,75,80);
        for(int i=0;i<600;i++)CheckedStep(s);
        Check(a.Order==ShipOrder.Hold && b.Order==ShipOrder.Hold && a.X>84 && b.X<76,"Counterflow failed to finish");
        // Repeat with the same participants to expose fixed-priority starvation or alternating sides.
        Move(s,a,75,80);Move(s,b,85,80);for(int i=0;i<600;i++)CheckedStep(s);
        Check(a.Order==ShipOrder.Hold && b.Order==ShipOrder.Hold && a.X<76 && b.X>84,"Repeated encounter starved a ship");
    }
    private static void Crossing()
    {
        var s=World();var ships=new List<ShipState>();
        for(int i=0;i<6;i++)
        {double angle=i*Math.PI/3;var ship=Add(s,80+Math.Cos(angle)*5,80+Math.Sin(angle)*5,(ShipKind)(i==0?6:i==1?7:i==2?4:0));ships.Add(ship);Move(s,ship,80,80);}
        for(int i=0;i<320;i++)CheckedStep(s);
        foreach(var ship in ships)Check(ship.Order==ShipOrder.Hold && Math.Abs(ship.X-80)<3 && Math.Abs(ship.Y-80)<3,"Shared destination never obtained a free arrival slot");
    }
    private static void Enclosed()
    {
        var s=World();var mover=Add(s,80,80);var blockers=new List<ShipState>();
        for(int i=0;i<6;i++){double angle=i*Math.PI/3;blockers.Add(Add(s,80+Math.Cos(angle)*.068,80+Math.Sin(angle)*.068));}
        Move(s,mover,85,80);bool yielded=false;
        for(int i=0;i<280;i++){CheckedStep(s);foreach(var blocker in blockers)yielded|=blocker.TrafficYieldUntil>s.State.Tick;}
        Check(yielded && mover.Order==ShipOrder.Hold && mover.X>84.8,"Enclosed own ship did not gain an exit");
        foreach(var blocker in blockers)Check(blocker.Order==ShipOrder.Hold && blocker.Cargo[2]==0,"Making room replaced an original order or cargo");
    }
    private static void ForeignEnclosure()
    {
        var s=World();var mover=Add(s,80,80);var blockers=new List<ShipState>();
        for(int i=0;i<6;i++){double angle=i*Math.PI/3;blockers.Add(Add(s,80+Math.Cos(angle)*.068,80+Math.Sin(angle)*.068,ShipKind.Freighter,2));}
        Move(s,mover,85,80);for(int i=0;i<80;i++)CheckedStep(s);
        Check(mover.Order==ShipOrder.MovePosition && Math.Abs(mover.X-80)<.1 && Math.Abs(mover.Y-80)<.1,"Ship tunneled through a sealed foreign ring");
        foreach(var blocker in blockers)Check(blocker.TrafficYieldUntil==0 && blocker.Order==ShipOrder.Hold,"Foreign owner received an automatic command");
    }
    private static void BlockedDestination()
    {
        var s=World();var mover=Add(s,76,80);
        for(int i=0;i<6;i++){double angle=i*Math.PI/3;Add(s,80+Math.Cos(angle)*.068,80+Math.Sin(angle)*.068,ShipKind.Freighter,2);}
        Move(s,mover,80,80);for(int i=0;i<600;i++)CheckedStep(s);
        Check(mover.Order==ShipOrder.MovePosition,"Inaccessible reserved center reported arrival");
    }
    private static void SpawnAndReturn()
    {
        var s=World();var planet=s.FindPlanet(1);var center=s.GetOrbitPosition(1);
        var port=InvasionFixture.AddBuilding(s,1,BuildingKind.Spaceport,9,5);port.Inventory=new[]{20,0,80,40,0,0,0};
        var yard=Add(s,center.X,center.Y,ShipKind.OrbitalYard);yard.TargetPlanetId=1;
        var carrier=Add(s,center.X,center.Y,ShipKind.LandingTransport);carrier.TargetPlanetId=1;carrier.TransportPhase=TransportPhase.Ascending;
        carrier.LandingX=20;carrier.LandingY=20;carrier.ActionProgress=Definitions.TransitionSeconds-.01;
        var def=Definitions.Ships[(int)ShipKind.Scout];yard.ProductionKind=(int)ShipKind.Scout;yard.ProductionPaid=true;yard.ProductionProgress=def.Seconds-.01;
        planet.Population-=def.Crew;for(int r=0;r<Definitions.ResourceCount;r++)planet.ConsumedTotals[r]+=def.Cost[r];
        CheckedStep(s);Check(s.State.Ships.Count==3 && carrier.TransportPhase==TransportPhase.Space,"Ready production or orbital return failed");
        for(int i=0;i<60;i++)CheckedStep(s);SaveCodec.Validate(s.State);
        Check(yard.ProductionKind==-1 && s.State.Ships.Count==3,"Paid ship was duplicated");
    }
    private static void OccupiedAfterReservation()
    {
        var s=World();var mover=Add(s,70,80);var other=Add(s,80,83,ShipKind.Freighter,2);
        Move(s,mover,80,80);CheckedStep(s);
        Check(mover.TrafficGoalSet && Math.Abs(mover.TrafficOffsetX)+Math.Abs(mover.TrafficOffsetY)<1e-8,"Fixture failed to reserve initially free center");
        Move(s,other,80,80);for(int i=0;i<650;i++)CheckedStep(s);
        Check(other.Order==ShipOrder.Hold && mover.Order==ShipOrder.Hold && Dist(mover,other)<1.5,"Later occupied slot permanently blocked a free adjacent arrival");
        Check(other.TrafficYieldUntil==0,"Foreign arriving ship was commanded to yield");
    }
    private static void Persistence()
    {
        var s=World();var mover=Add(s,80,80);var blocker=Add(s,80.068,80);
        // A transport carries actual supplies while its unmodified mission temporarily yields.
        blocker.Kind=ShipKind.LandingTransport;blocker.Crew=Definitions.Ships[(int)blocker.Kind].Crew;
        blocker.Health=Definitions.SpaceWeapons[(int)blocker.Kind].Health;blocker.Cargo[2]=7;blocker.X=80.072;
        // An enclosing formation genuinely requires cooperation; an isolated ship must
        // now stay parked while the mover flies around it.
        for(int i=1;i<6;i++){double a=i*Math.PI/3;Add(s,80+Math.Cos(a)*.072,80+Math.Sin(a)*.072);}
        Move(s,mover,85,80);
        for(int i=0;i<100&&blocker.TrafficYieldUntil<=s.State.Tick;i++)CheckedStep(s);
        Check(blocker.TrafficYieldUntil>s.State.Tick,"Persistence fixture never entered yielding");
        var copy=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(s.State)));
        for(int i=0;i<100;i++){CheckedStep(s);CheckedStep(copy);}
        Check(SaveCodec.ToJson(s.State)==SaveCodec.ToJson(copy.State),"Saved traffic continuation diverged");
        Check(blocker.Cargo[2]==7 && blocker.Order==ShipOrder.Hold,"Yielding lost physical cargo or mission");
    }
    private static void DocksAndAi()
    {
        var s=World();var center=s.GetOrbitPosition(1);
        var port=InvasionFixture.AddBuilding(s,1,BuildingKind.Spaceport,9,5);port.Inventory[2]=20;
        var yard=Add(s,center.X,center.Y,ShipKind.OrbitalYard);yard.TargetPlanetId=1;
        var carrier=Add(s,center.X+4,center.Y,ShipKind.LandingTransport);
        s.Enqueue(new SimCommand{Id=s.NextCommandId(),IssuerId=1,Kind=CommandKind.FlyShip,ActorId=carrier.Id,PlanetId=1});
        for(int i=0;i<300;i++)CheckedStep(s);
        Check(s.AtPlanetDock(carrier,1) && Dist(carrier,yard)>=Definitions.ShipRadius(carrier.Kind)+Definitions.ShipRadius(yard.Kind),"Separated ship never became docked");
        long command=s.NextCommandId();s.Enqueue(new SimCommand{Id=command,IssuerId=1,Kind=CommandKind.LoadShipSupplies,ActorId=carrier.Id,TargetId=port.Id,PlanetId=1,IntValue=2,Amount=3});
        CheckedStep(s);Check(s.State.CommandResults.Find(r=>r.CommandId==command).Success && carrier.Rocket!=null,"Rampe nahm die Ladung nicht an");
        for(int i=0;i<1200 && carrier.Rocket!=null;i++)CheckedStep(s);
        Check(carrier.Cargo[2]==3,"Valid offset dock could not load real cargo");
        var view=new AiObservation{FactionId=1,Tick=40,Research=new ResearchState()};view.Research.Completed.Add(Technology.Transport);
        var neutral=new AiWorld{Id=3,OwnerId=0,Current=true,X=80,Y=80};view.Worlds.Add(neutral);
        var colony=new ShipState{Id=999,OwnerId=1,Kind=ShipKind.ColonyShip,X=80.8,Y=80,TrafficGoalSet=true,TrafficAnchorX=80,TrafficAnchorY=80,TrafficOffsetX=.8};view.Ships.Add(colony);
        var plan=AiPlanner.Plan(view,new AiState{FactionId=1});
        Check(plan.Command!=null && plan.Command.Kind==CommandKind.Colonize,"AI failed to recognize its own offset docking position");
        neutral.Current=false;plan=AiPlanner.Plan(view,new AiState{FactionId=1});
        Check(plan.Command==null || plan.Command.Kind!=CommandKind.Colonize,"Stale world information authorized AI colonization");
    }
    private static void BlockedSpawn()
    {
        var s=World();var planet=s.FindPlanet(1);var center=s.GetOrbitPosition(1);
        var port=InvasionFixture.AddBuilding(s,1,BuildingKind.Spaceport,9,5);
        var def=Definitions.Ships[0];port.ShipBuildKind=0;port.ShipBuildPaid=true;port.ShipBuildProgress=def.Seconds-.001;
        planet.Population-=def.Crew;for(int r=0;r<Definitions.ResourceCount;r++)planet.ConsumedTotals[r]+=def.Cost[r];
        Check(s.TrySpaceSpawn(ShipKind.Scout,1,center,out var berth),"Fixture needs a clear orbital launch berth");
        for(int x=-4;x<=4;x++)for(int y=-4;y<=4;y++)Add(s,berth.X+x*.070,berth.Y+y*.070).Altitude=berth.Z;
        int count=s.State.Ships.Count,population=planet.Population;CheckedStep(s);
        Check(s.State.Ships.Count==count && port.ShipBuildPaid && port.ShipBuildKind==0 && port.ShipBuildProgress==def.Seconds,"Occupied launch created overlapping ship or discarded paid production");
        SaveCodec.Validate(s.State);
        foreach(var ship in s.State.Ships)s.DestroyShip(ship.Id);
        CheckedStep(s);Check(s.State.Ships.Count==count+1 && port.ShipBuildKind==-1 && planet.Population==population,"Clearing launch duplicated crew payment or lost ship");
        CheckedStep(s);Check(s.State.Ships.Count==count+1,"Completed launch repeated");
    }
    private static void LegacyOverlap()
    {
        var s=World();var a=Add(s,80,80);var b=Add(s,80,80);double previous=0;
        bool rejected=false;try{SaveCodec.ToJson(s.State);}catch(System.IO.InvalidDataException){rejected=true;}
        Check(rejected && a.X==80 && b.X==80,"Invalid overlapping save was accepted or silently relocated bodies");
        for(int i=0;i<20;i++)
        {
            double ax=a.X,ay=a.Y,bx=b.X,by=b.Y;s.Step();double limit=Definitions.Ships[0].Speed*Definitions.TickSeconds;
            Check((a.X-ax)*(a.X-ax)+(a.Y-ay)*(a.Y-ay)<=limit*limit+1e-8 && (b.X-bx)*(b.X-bx)+(b.Y-by)*(b.Y-by)<=limit*limit+1e-8,"Legacy separation teleported");
            Check(Dist(a,b)>=previous-1e-8,"Legacy overlap worsened");previous=Dist(a,b);
        }
        Check(previous>=Definitions.ShipRadius(a.Kind)+Definitions.ShipRadius(b.Kind),"Legacy overlap never cleared");
    }
}
