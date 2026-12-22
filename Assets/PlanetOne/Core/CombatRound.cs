using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract, Serializable]
    public sealed class CombatRound
    {
        [DataMember] public long Fired, Target;
        [DataMember] public int FlightTicks, Owner, SourceWorld, World;
        [DataMember] public CombatVisualKind Kind;
        [DataMember] public UnitKind AttackKind;
        [DataMember] public SimPoint Start, Aim, PreviousTarget;
        [DataMember] public double Damage;
        // A presentation sequence is local to the current observer session.
        internal long LaunchSequence;
    }

    public sealed partial class GameState
    {
        [DataMember(EmitDefaultValue=false)] public List<CombatRound> Rounds;
    }

    public sealed partial class GameSimulation
    {
        private void FireRound(CombatVisualKind kind,int owner,int sourceWorld,long source,double sx,double sy,
            int world,long target,double x,double y,double damage,UnitKind attackKind=UnitKind.Artillery)
        {
            var start=new SimPoint(sx,sy,sourceWorld==0?ActiveShip(source)?.Altitude??0:0);
            var ship=world==0?ActiveShip(target):null;
            var aim=new SimPoint(x,y,ship?.Altitude??0);
            double distance=sourceWorld!=world?5:world==0?(aim-start).Length*SystemDisplayScale:
                PlanetGrid.Distance(FindPlanet(world),sx,sy,x,y);
            double seconds=kind==CombatVisualKind.SmallArms?.12:kind==CombatVisualKind.Artillery?.65:
                Math.Min(.8,Math.Max(.16,distance/(kind==CombatVisualKind.Missile?9:18)));
            if(sourceWorld==0 && world==0 && kind==CombatVisualKind.Cannon)
                seconds=Math.Max(Definitions.TickSeconds,distance/24);
            int ticks=(int)Math.Ceiling(seconds/Definitions.TickSeconds);
            int lead=ticks+(ship!=null && !spaceMoved.Contains(ship.Id)?1:0);
            var round=new CombatRound {Kind=kind,Owner=owner,SourceWorld=sourceWorld,World=world,Target=target,
                Fired=State.Tick,FlightTicks=ticks,Start=start,PreviousTarget=aim,Damage=damage,AttackKind=attackKind,
                Aim=ship==null?aim:aim+ship.FlightMotion*(lead*Definitions.TickSeconds)};
            if(State.Rounds==null)State.Rounds=new List<CombatRound>();
            State.Rounds.Add(round);
            var fact=RecordCombatShot(kind,sourceWorld,source,sx,sy,world,target,x,y,target==0 && owner==State.PlayerFactionId,
                kind==CombatVisualKind.Orbital && sourceWorld==0?2:1);
            if(fact==null)return;
            round.LaunchSequence=fact.Sequence;
            fact.FlightTicks=ticks;fact.HitObserved=false;fact.ImpactVisible=false;
            if(fact.TargetKnown){fact.TargetX=round.Aim.X;fact.TargetY=round.Aim.Y;fact.TargetAltitude=round.Aim.Z;}
        }

        private void AdvanceRounds()
        {
            var rounds=State.Rounds;
            if(rounds==null)return;
            // Resolve simultaneous shots in launch order, without depending on the camera or render rate.
            int keep=0;
            for(int i=0;i<rounds.Count;i++)
            {
                var round=rounds[i];
                var age=State.Tick-round.Fired;
                if(age==0 || !AdvanceRound(round,age))rounds[keep++]=round;
            }
            if(keep==0)State.Rounds=null;
            else if(keep<rounds.Count)rounds.RemoveRange(keep,rounds.Count-keep);
        }

        private bool AdvanceRound(CombatRound round,long age)
        {
            bool arrived=age>=round.FlightTicks;
            var planet=round.World==0?null:FindPlanet(round.World);
            if(round.Target==0)
            {
                if(arrived)ImpactArea(round,planet);
                return arrived;
            }
            var unit=planet?.Units.Find(u=>u.Id==round.Target && !u.Destroyed);
            var building=planet?.Buildings.Find(b=>b.Id==round.Target && !b.Destroyed);
            var head=planet==null?null:State.Beachheads.Find(h=>h.Id==round.Target && h.PlanetId==planet.Id && !h.Destroyed);
            var ship=unit==null && building==null && head==null?ActiveShip(round.Target):null;
            SimPoint position;int owner;double radius;
            if(unit!=null){position=new SimPoint(unit.X,unit.Y);owner=unit.OwnerId;radius=GroundUnitRadius(unit.Kind);}
            else if(building!=null){position=new SimPoint(building.X,building.Y);owner=BuildingOwner(planet,building);radius=.43;}
            else if(head!=null){position=new SimPoint(head.X,head.Y);owner=head.OwnerId;radius=.4;}
            else if(ship!=null && (planet==null?OccupiesSpace(ship):ship.TransportPhase!=TransportPhase.Space && ship.TargetPlanetId==planet.Id))
            {
                position=planet==null?ship.FlightPosition:new SimPoint(ship.LandingX,ship.LandingY);
                owner=ship.OwnerId;radius=planet==null?Definitions.ShipRadius(ship.Kind):.44;
            }
            else {if(arrived)RoundImpact(round,round.Aim,0);return arrived;}

            bool hit=TouchesTarget(round,planet,position,radius,age);
            round.PreviousTarget=position;
            if(!hit && !arrived)return false;
            if(!hit || !AtWar(round.Owner,owner) || unit!=null && ProtectedGuest(planet,round.Owner,unit.Id) ||
                ship!=null && ProtectedShip(round.Owner,ship))
            {if(arrived)RoundImpact(round,round.Aim,0);return arrived;}
            var impact=RoundImpact(round,position,round.Target);
            if(unit!=null)HurtUnit(planet,unit,round.Damage,round.AttackKind,impact);
            else if(building!=null)HurtBuilding(planet,building,round.Damage,impact);
            else if(ship!=null)HurtShip(ship,round.Damage,impact);
            else
            {
                head.Health=Math.Max(0,head.Health-round.Damage);
                if(head.Health==0){RecordCombatExplosion(planet.Id,head.Id,head.X,head.Y,impact);head.Destroyed=true;
                    planet.LostTotals[0]+=head.Food;planet.LostTotals[3]+=head.Parts;head.Food=head.Parts=0;}
            }
            return true;
        }

        private static bool TouchesTarget(CombatRound round,PlanetState planet,SimPoint at,double radius,long age)
        {
            if(round.SourceWorld!=round.World || round.Kind==CombatVisualKind.Artillery)
                return age>=round.FlightTicks && (planet==null?(at-round.Aim).Length:
                    PlanetGrid.Distance(planet,at.X,at.Y,round.Aim.X,round.Aim.Y))<=radius;
            var origin=planet==null?round.Start:HexGrid.ToWorld(round.Start.X,round.Start.Y);
            SimPoint Relative(SimPoint p) => (planet==null?p:PlanetGrid.Image(planet,origin,HexGrid.ToWorld(p.X,p.Y),out _))-origin;
            var step=Relative(round.Aim)*(1.0/round.FlightTicks);
            var before=step*(age-1)-Relative(round.PreviousTarget);
            var after=step*age-Relative(at);
            var travel=after-before;
            double t=Math.Max(0,Math.Min(1,-SimPoint.Dot(before,travel)/Math.Max(1e-14,travel.LengthSquared)));
            return (before+travel*t).LengthSquared<=radius*radius;
        }

        private CombatPresentationEvent RoundImpact(CombatRound round,SimPoint point,long target)
        {
            bool visible=round.World==0 && target==0?SpacePointVisible(State.PlayerFactionId,point):
                CombatPointVisible(round.World,target,point.X,point.Y);
            if(!visible)return null;
            var impact=new CombatPresentationEvent {Kind=round.Kind,IsImpact=true,TargetWorld=round.World,SourceWorld=-1,
                TargetId=target,TargetKnown=true,ImpactVisible=true,HitObserved=target!=0,
                TargetX=point.X,TargetY=point.Y,TargetAltitude=point.Z,ShotSequence=round.LaunchSequence};
            AddCombatPresentation(impact);
            return impact;
        }

        private void ImpactArea(CombatRound round,PlanetState p)
        {
            double x=round.Aim.X,y=round.Aim.Y;
            var impact=RoundImpact(round,round.Aim,0);
            bool orbital=round.Kind==CombatVisualKind.Orbital;
            if(orbital && Shielded(p,round.Owner,x,y))
            {if(impact!=null)impact.HitObserved=true;return;}
            ChangeTrailField(p,HexGrid.ToWorld(x,y),State.Tick,true);
            GroundScenery.Impact(p,x,y,round.Damage,orbital);
            foreach(var b in p.Buildings)
                if(!b.Destroyed && AtWar(round.Owner,BuildingOwner(p,b)) &&
                    (orbital?PlanetGrid.Distance(p,b.X,b.Y,x,y)<=1.2:b.X==x && b.Y==y))
                {ObserveAreaHit(impact,b.Id,b.X,b.Y);HurtBuilding(p,b,round.Damage,impact);}
            foreach(var u in p.Units)
                if(!u.Destroyed && (orbital || u.Layer==TargetLayer.Ground) && !ProtectedGuest(p,round.Owner,u.Id) &&
                    AtWar(round.Owner,u.OwnerId) && PlanetGrid.Distance(p,u.X,u.Y,x,y)<=(orbital?1.2:Definitions.AreaFireRadius))
                {ObserveAreaHit(impact,u.Id,u.X,u.Y);HurtUnit(p,u,round.Damage,round.AttackKind,impact);}
        }
    }
}
