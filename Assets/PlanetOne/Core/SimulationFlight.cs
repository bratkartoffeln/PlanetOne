using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        public const double CoronaRadius=2.65;
        private const double SafeStarRadius=3.55;
        private static readonly double[] FlightAvoidanceAngles={.35,-.35,.7,-.7,1.05,-1.05,1.4,-1.4,1.75,-1.75,2.1,-2.1};
        private struct GravityBody { public SimPoint At; public double Strength,Softening; }
        private GravityBody[] gravityBodies;
        private long gravityTick=-1;

        private GravityBody[] CurrentGravityBodies()
        {
            if(gravityTick==State.Tick)return gravityBodies;
            if(gravityBodies==null || gravityBodies.Length!=State.Planets.Count)gravityBodies=new GravityBody[State.Planets.Count];
            FillGravityBodies(gravityBodies,State.Tick*Definitions.TickSeconds);
            gravityTick=State.Tick;return gravityBodies;
        }
        private void FillGravityBodies(GravityBody[] bodies,double time)
        {
            for(int i=0;i<bodies.Length;i++)
            {
                var p=State.Planets[i];
                bodies[i]=new GravityBody{At=OrbitPositionAt(p.Id,CelestialSeconds(time)),Strength=p.ParentId>=0?.65:PlanetEnvironment.Airborne(p)?9:3,
                    Softening=p.ParentId>=0?.65:PlanetEnvironment.Airborne(p)?1.7:1.05};
            }
        }
        private static SimPoint FlightGravity(SimPoint at,GravityBody[] bodies)
        {
            var force=new SimPoint();
            AddGravity(ref force,-at.X,-at.Y,65,2.8);
            foreach(var b in bodies)AddGravity(ref force,b.At.X-at.X,b.At.Y-at.Y,b.Strength,b.Softening);
            // Navigation compensates stellar acceleration relative to the available cruise thrust.
            return new SimPoint(force.X*Definitions.SpaceUnitScale,force.Y*Definitions.SpaceUnitScale);
        }
        private static void AddGravity(ref SimPoint force,double dx,double dy,double strength,double softening)
        {
            double r2=dx*dx+dy*dy+softening*softening;
            double factor=strength/(r2*Math.Sqrt(r2));
            force.X+=dx*factor;force.Y+=dy*factor;
        }
        private static SimPoint LimitVector(double x,double y,double limit)
        {
            double magnitude2=x*x+y*y;
            double scale=magnitude2>limit*limit?limit/Math.Sqrt(magnitude2):1;
            return new SimPoint(x*scale,y*scale);
        }
        private static SimPoint SafeFlightDestination(double x,double y,SimPoint target)
        {
            double radius=Distance(0,0,target);
            if(radius>=SafeStarRadius)return target;
            if(radius<.000001){target=new SimPoint(x,y);radius=Distance(0,0,target);}
            return radius<.000001?new SimPoint(SafeStarRadius,0):new SimPoint(target.X*SafeStarRadius/radius,target.Y*SafeStarRadius/radius);
        }
        private static SimPoint StarWaypoint(SimPoint at,SimPoint goal)
        {
            double dx=goal.X-at.X,dy=goal.Y-at.Y,d2=dx*dx+dy*dy;
            if(d2<.000001)return goal;
            double t=Math.Min(1,Math.Max(0,-(at.X*dx+at.Y*dy)/d2));
            double x=at.X+t*dx,y=at.Y+t*dy;
            if(t<=0 || x*x+y*y>=SafeStarRadius*SafeStarRadius-.00001)return goal;
            double radius=Distance(0,0,at);
            if(radius<.001)return goal;
            double side=at.X*goal.Y-at.Y*goal.X>=0?1:-1;
            double angle=Math.Atan2(at.Y,at.X)+side*(Math.Acos(Math.Min(1,SafeStarRadius/radius))+.50);
            return new SimPoint((SafeStarRadius+.75)*Math.Cos(angle),(SafeStarRadius+.75)*Math.Sin(angle));
        }
        private static SimPoint FlightVelocity(SimPoint at,SimPoint velocity,SimPoint destination,double maxSpeed,SimPoint gravity,double dt)
        {
            double dx=destination.X-at.X,dy=destination.Y-at.Y,d=Math.Sqrt(dx*dx+dy*dy);
            double thrust=maxSpeed*1.6;
            double desiredSpeed=Math.Min(maxSpeed,Math.Sqrt(1.45*thrust*d));
            double k=desiredSpeed/Math.Max(d,.000001);
            // Gravity bends a cruising trajectory. In the docking envelope the autopilot
            // uses its thrusters to cancel gravity and match the destination's motion.
            double response=Math.Min(.85,Math.Max(dt,d/(3*maxSpeed)));
            double trim=Math.Max(0,1-d/(maxSpeed*1.5));
            var acceleration=LimitVector((dx*k-velocity.X)/response-trim*gravity.X,(dy*k-velocity.Y)/response-trim*gravity.Y,thrust);
            return LimitVector(velocity.X+(acceleration.X+gravity.X)*dt,velocity.Y+(acceleration.Y+gravity.Y)*dt,maxSpeed);
        }
        private static bool ArrivalStep(SimPoint at,SimPoint v,SimPoint target,double speed,double dt)
        {
            double brake=speed*1.6*dt;
            return Distance(at.X,at.Y,target)<=brake*dt && v.X*v.X+v.Y*v.Y<=4*brake*brake;
        }
        private void CommitFlightStep(ShipState ship,SimPoint point,SimPoint velocity,bool arrived)
        {
            ship.VelocityX=arrived?(point.X-ship.X)/Definitions.TickSeconds:velocity.X;
            ship.VelocityY=arrived?(point.Y-ship.Y)/Definitions.TickSeconds:velocity.Y;
            ship.X=point.X;ship.Y=point.Y;spaceMoved.Add(ship.Id);
        }
        private void BrakeFlight(ShipState ship)
        {
            double dt=Definitions.TickSeconds,speed=Definitions.Ships[(int)ship.Kind].Speed;
            var change=LimitVector(-ship.VelocityX,-ship.VelocityY,speed*1.6*dt);
            var v=new SimPoint(ship.VelocityX+change.X,ship.VelocityY+change.Y);
            var next=new SimPoint(ship.X+v.X*dt,ship.Y+v.Y*dt);
            ShipState blocked;
            if(SpaceTransitAllowed(ship,next) && SpaceSegmentFree(ship,next,out blocked))CommitFlightStep(ship,next,v,false);
            else {ship.VelocityX=ship.VelocityY=0;spaceMoved.Add(ship.Id);}
        }

        // Only kinematic fields on copied ships are advanced. Commands, cargo, combat,
        // visibility and the actual simulation clock remain owned by the live world.
        private GameSimulation(GameSimulation live,int observer)
        {
            State=new GameState{Tick=live.State.Tick,Factions=live.State.Factions,
                Relations=live.State.Relations,Treaties=live.State.Treaties,SpaceSightings=live.State.SpaceSightings};
            foreach(var body in live.State.Planets)
                if(live.IsPlanetKnown(observer,body.Id))
                {
                    if(body.ParentId>=0 && FindPlanet(body.ParentId)==null)State.Planets.Add(live.FindPlanet(body.ParentId));
                    if(FindPlanet(body.Id)==null)State.Planets.Add(body);
                }
            foreach(var contact in live.State.Ships)
                if(live.IsShipVisible(observer,contact))State.Ships.Add(contact.ForecastCopy());
        }

        public IEnumerable<SimPoint> PredictFlight(ShipState actor,SimCommand order,int observer)
        {
            if(actor==null || actor.OwnerId!=observer || !OccupiesSpace(actor) || actor.Kind==ShipKind.OrbitalYard)yield break;
            bool attack=order.Kind==CommandKind.AttackShip,planet=order.Kind==CommandKind.FlyShip || order.Kind==CommandKind.GuardPlanet;
            if(planet && !IsPlanetKnown(observer,order.PlanetId))yield break;
            var flight=new GameSimulation(this,observer);
            var ship=flight.State.Ships.Find(s=>s.Id==actor.Id);
            var enemy=attack?flight.State.Ships.Find(s=>s.Id==order.TargetId):null;
            if(attack && enemy==null)yield break;
            bool pending=State.PendingCommands.Exists(c=>c.Id==order.Id);
            if(pending)flight.ResetSpaceDestination(ship);
            yield return new SimPoint(ship.X,ship.Y);
            double range=attack?Definitions.SpaceWeapons[(int)ship.Kind].Range:0;
            var goal=planet?GetOrbitPosition(order.PlanetId):attack?new SimPoint(enemy.X,enemy.Y):new SimPoint(order.X,order.Y);
            if(order.Kind==CommandKind.PatrolShip && !pending && ship.Order==ShipOrder.Patrol)goal=ship.PatrolDestination;
            int horizon=Math.Min(3600,200+(int)(2*Distance(ship.X,ship.Y,goal)/(Definitions.TickSeconds*Definitions.Ships[(int)ship.Kind].Speed)));
            int stride=Math.Max(3,horizon/120);
            for(int i=0;i<horizon;i++,flight.State.Tick++)
            {
                flight.spaceTrafficTick=flight.State.Tick;flight.spaceMoved.Clear();flight.spaceTickStarts.Clear();
                foreach(var contact in flight.State.Ships)
                {
                    flight.spaceTickStarts[contact.Id]=new SimPoint(contact.X,contact.Y);
                    if(contact==ship)continue;
                    contact.X+=contact.VelocityX*Definitions.TickSeconds;contact.Y+=contact.VelocityY*Definitions.TickSeconds;
                }
                if(planet)goal=flight.GetOrbitPosition(order.PlanetId);
                if(attack)goal=new SimPoint(enemy.X,enemy.Y);
                bool arrived=attack && Distance(ship.X,ship.Y,goal)<=range;
                if(!arrived)arrived=flight.MoveShipWithTraffic(ship,goal);
                var next=new SimPoint(ship.X,ship.Y);
                if(i%stride==0 || arrived || i+1==horizon)
                    yield return next;
                if(arrived || ship.TrafficWaitTicks>60)break;
            }
        }

        private void FinishSpaceFlightTick()
        {
            foreach(var ship in State.Ships)
            {
                if(!OccupiesSpace(ship))continue;
                double stellarDistance=Math.Sqrt(ship.X*ship.X+ship.Y*ship.Y);
                if(stellarDistance<CoronaRadius)HurtShip(ship,(1-stellarDistance/CoronaRadius)*2*Definitions.TickSeconds);
                if(ship.Destroyed || ship.Kind==ShipKind.OrbitalYard || spaceMoved.Contains(ship.Id))continue;
                if(ship.Order==ShipOrder.Hold || ship.Order==ShipOrder.Bombard || ship.Order==ShipOrder.Attack)
                {
                    if(ship.StationPlanetId==0)
                    {
                        double closest=Definitions.OrbitalRadius;
                        var bodies=CurrentGravityBodies();
                        for(int i=0;i<bodies.Length;i++)
                        {
                            var at=bodies[i].At;double distance=Distance(ship.X,ship.Y,at);
                            if(distance>closest)continue;
                            closest=distance;ship.StationPlanetId=State.Planets[i].Id;
                            ship.StationOffsetX=ship.X-at.X;ship.StationOffsetY=ship.Y-at.Y;
                        }
                    }
                    if(ship.StationPlanetId!=0)
                    {
                        var orbit=OrbitPositionAt(ship.StationPlanetId,CelestialSeconds((State.Tick+1)*Definitions.TickSeconds));
                        AdvanceSpaceTraffic(ship,new SimPoint(orbit.X+ship.StationOffsetX,orbit.Y+ship.StationOffsetY),false);continue;
                    }
                }
                if(ship.VelocityX!=0 || ship.VelocityY!=0)BrakeFlight(ship);
            }
        }
    }
}
