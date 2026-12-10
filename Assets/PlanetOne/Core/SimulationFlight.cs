using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        public const double CoronaRadius=2.65;
        private const double SafeStarRadius=3.55;
        private static readonly double[] FlightAvoidanceAngles={.35,-.35,.7,-.7,1.05,-1.05,1.4,-1.4,1.75,-1.75,2.1,-2.1};
        private struct GravityBody { public SimPoint At; public double Strength,Radius,CompensationDistance; }
        private GravityBody[] gravityBodies;
        private long gravityTick=-1;

        private GravityBody[] CurrentGravityBodies()
        {
            if(gravityTick==State.Tick && gravityBodies!=null && gravityBodies.Length==State.Planets.Count)return gravityBodies;
            if(gravityBodies==null || gravityBodies.Length!=State.Planets.Count)gravityBodies=new GravityBody[State.Planets.Count];
            FillGravityBodies(gravityBodies,State.Tick*Definitions.TickSeconds);
            gravityTick=State.Tick;return gravityBodies;
        }
        private void FillGravityBodies(GravityBody[] bodies,double time)
        {
            for(int i=0;i<bodies.Length;i++)
            {
                var p=State.Planets[i];
                bool moon=p.ParentId>=0,giant=PlanetEnvironment.Airborne(p);
                bodies[i]=new GravityBody{At=OrbitPositionAt(p.Id,CelestialSeconds(time)),Radius=NavigationBodyRadius(p),
                    Strength=moon?.65:giant?9:3,CompensationDistance=moon?.65:giant?1.7:1.05};
            }
        }
        // Navigation distances are in system coordinates. Rendering uses the same body radii.
        public const double SystemDisplayScale=2.2, StarDisplayDiameter=8.6;
        public static double NavigationBodyRadius(PlanetState body)
        {
            double diameter;
            if(body.Solar!=null)
            {
                double radius=PlanetEnvironment.RadiusEarths(body);
                diameter=body.ParentId>0?Math.Max(.18,radius):Math.Min(StarDisplayDiameter*.48,1.2*Math.Sqrt(radius));
            }
            else diameter=body.ParentId>0?.28:Math.Min(StarDisplayDiameter*.5,body.Kind==PlanetKind.GasGiant?4.1:1.2*PlanetEnvironment.RadiusEarths(body.Kind));
            return diameter/(2*SystemDisplayScale);
        }
        private static SimPoint FlightGravity(SimPoint at,GravityBody[] bodies)
        {
            // Close to a body, maneuvering thrusters compensate excess acceleration to keep the berth reachable.
            double margin=Math.Max(0,Math.Min(1,(at.Length-CoronaRadius)/(SafeStarRadius-CoronaRadius)));
            var force=GravityFrom(at*(-1),65,2.8)*(margin*margin*(3-2*margin));
            foreach(var body in bodies)force+=GravityFrom(body.At-at,body.Strength,body.CompensationDistance);
            return force*Definitions.SpaceUnitScale;
        }
        private static SimPoint GravityFrom(SimPoint delta,double strength,double softening)
        {
            double r2=Math.Max(delta.LengthSquared,softening*softening);
            return delta*(strength/(r2*Math.Sqrt(r2)));
        }
        private static SimPoint LimitFlightVector(SimPoint vector,double limit)
        {
            return vector.LengthSquared>limit*limit?vector*(limit/vector.Length):vector;
        }
        private static SimPoint SafeFlightDestination(double x,double y,SimPoint target)
        {
            double radius=target.Length;
            if(radius>=SafeStarRadius)return target;
            if(radius<.000001){target=new SimPoint(x,y);radius=Distance(0,0,target);}
            return radius<.000001?new SimPoint(SafeStarRadius,0):target*(SafeStarRadius/radius);
        }
        private static double ClosestFraction(SimPoint relative,SimPoint delta)
        {
            return delta.LengthSquared<1e-16?0:Math.Max(0,Math.Min(1,-SimPoint.Dot(relative,delta)/delta.LengthSquared));
        }
        private SimPoint FlightWaypoint(ShipState ship,SimPoint target)
        {
            var at=ship.FlightPosition;
            var leg=target-at;
            double length=leg.Length;
            if(length<1e-8)return target;
            var forward=leg*(1/length);
            double first=double.MaxValue;
            var waypoint=target;
            void Avoid(SimPoint centre,double clearance)
            {
                var relative=at-centre;
                double t=ClosestFraction(relative,leg);
                if(t<=0 || t>=first)return;
                var miss=relative+leg*t;
                if(miss.LengthSquared>=clearance*clearance)return;
                // Steer on the tangent cone. The correction goes continuously to zero at a grazing pass.
                double along=-SimPoint.Dot(relative,forward);
                var lateral=relative+forward*along;
                int side=ship.PassageSide!=0?ship.PassageSide:ship.Id%2==0?1:-1;
                var pole=new SimPoint(0,0,side);
                var up=pole-forward*SimPoint.Dot(pole,forward);
                if(up.LengthSquared<1e-8)up=new SimPoint(1,0,0)-forward*forward.X;
                var bend=lateral+up*Math.Max(0,clearance-lateral.Length);
                if(bend.LengthSquared<1e-12)bend=up;
                bend=bend*(1/bend.Length);
                double offset=SimPoint.Dot(lateral,bend);
                double across=Math.Sqrt(Math.Max(0,clearance*clearance-lateral.LengthSquared+offset*offset));
                double angle=Math.Asin(Math.Min(1,across/Math.Max(1e-8,Math.Sqrt(along*along+offset*offset))))-Math.Atan2(offset,along);
                var direction=forward*Math.Cos(angle)+bend*Math.Sin(angle);
                if(relative.Length<clearance && relative.Length>1e-8)
                {
                    var radial=relative*(1/relative.Length);
                    double exitSlope=Math.Min(.65,2*(1-relative.Length/clearance));
                    direction+=radial*Math.Max(0,exitSlope-SimPoint.Dot(direction,radial));
                }
                waypoint=at+direction*length;
                first=t;
            }
            Avoid(new SimPoint(),SafeStarRadius);
            foreach(var body in CurrentGravityBodies())Avoid(body.At,body.Radius+Definitions.ShipRadius(ship.Kind)+.05);
            return waypoint;
        }
        private static SimPoint FlightVelocity(SimPoint at,SimPoint velocity,SimPoint destination,double maxSpeed,SimPoint gravity,double dt)
        {
            var delta=destination-at;
            double d=delta.Length,thrust=maxSpeed*1.6;
            double desiredSpeed=Math.Min(maxSpeed,Math.Sqrt(1.45*thrust*d));
            double response=Math.Min(.85,Math.Max(dt,d/(3*maxSpeed)));
            double trim=Math.Max(0,1-d/(maxSpeed*1.5));
            var acceleration=LimitFlightVector((delta*(desiredSpeed/Math.Max(d,.000001))-velocity)*(1/response)-gravity*trim,thrust);
            return LimitFlightVector(velocity+(acceleration+gravity)*dt,maxSpeed);
        }
        private static bool ArrivalStep(SimPoint at,SimPoint v,SimPoint target,double speed,double dt)
        {
            double brake=speed*1.6*dt;
            return (target-at).Length<=brake*dt && v.LengthSquared<=4*brake*brake;
        }
        private void CommitFlightStep(ShipState ship,SimPoint point,SimPoint velocity,bool arrived)
        {
            ship.VelocityX=arrived?(point.X-ship.X)/Definitions.TickSeconds:velocity.X;
            ship.VelocityY=arrived?(point.Y-ship.Y)/Definitions.TickSeconds:velocity.Y;
            ship.VerticalVelocity=arrived?(point.Z-ship.Altitude)/Definitions.TickSeconds:velocity.Z;
            ship.X=point.X;ship.Y=point.Y;ship.Altitude=point.Z;spaceMoved.Add(ship.Id);
        }
        private void BrakeFlight(ShipState ship)
        {
            double dt=Definitions.TickSeconds,speed=ship.CruiseSpeed;
            var v=ship.FlightMotion+LimitFlightVector(ship.FlightMotion*(-1),speed*1.6*dt);
            var next=ship.FlightPosition+v*dt;
            ShipState blocked;
            if(SpaceTransitAllowed(ship,next) && SpaceSegmentFree(ship,next,out blocked))CommitFlightStep(ship,next,v,false);
            else {ship.VelocityX=ship.VelocityY=ship.VerticalVelocity=0;spaceMoved.Add(ship.Id);}
        }

        // Only kinematic fields on copied ships are advanced. Commands, cargo, combat,
        // visibility and the actual simulation clock remain owned by the live world.
        private GameSimulation(GameSimulation live,int observer)
        {
            State=new GameState{Tick=live.State.Tick,Factions=live.State.Factions,
                Relations=live.State.Relations,Treaties=live.State.Treaties,SpaceSightings=live.State.SpaceSightings,SpaceSurveys=live.State.SpaceSurveys};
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
            if(pending)
            {
                flight.ResetSpaceDestination(ship);
                ship.PassageSide=order.Kind==CommandKind.MoveShipPosition || order.Kind==CommandKind.PatrolShip?order.IntValue:0;
            }
            yield return ship.FlightPosition;
            double range=attack?Definitions.SpaceWeapons[(int)ship.Kind].Range:0;
            var goal=planet?GetOrbitPosition(order.PlanetId):attack?enemy.FlightPosition:new SimPoint(order.X,order.Y);
            if(order.Kind==CommandKind.PatrolShip && !pending && ship.Order==ShipOrder.Patrol)goal=ship.PatrolDestination;
            int horizon=Math.Min(3600,200+(int)(2*(ship.FlightPosition-goal).Length/(Definitions.TickSeconds*ship.CruiseSpeed)));
            int stride=Math.Max(3,horizon/120),stationaryTicks=0;
            for(int i=0;i<horizon;i++,flight.State.Tick++)
            {
                flight.spaceTrafficTick=flight.State.Tick;flight.spaceMoved.Clear();flight.spaceTickStarts.Clear();
                foreach(var contact in flight.State.Ships)
                {
                    flight.spaceTickStarts[contact.Id]=contact.FlightPosition;
                    if(contact==ship)continue;
                    contact.X+=contact.VelocityX*Definitions.TickSeconds;contact.Y+=contact.VelocityY*Definitions.TickSeconds;contact.Altitude+=contact.VerticalVelocity*Definitions.TickSeconds;
                }
                if(planet)goal=flight.GetOrbitPosition(order.PlanetId);
                if(attack)goal=enemy.FlightPosition;
                var before=ship.FlightPosition;
                bool arrived=attack && (ship.FlightPosition-goal).Length<=range;
                if(!arrived)arrived=flight.MoveShipWithTraffic(ship,goal);
                var next=ship.FlightPosition;
                if(i%stride==0 || arrived || i+1==horizon)
                    yield return next;
                stationaryTicks=(next-before).LengthSquared<1e-12?stationaryTicks+1:0;
                if(arrived || stationaryTicks>60)break;
            }
        }

        private void FinishSpaceFlightTick()
        {
            foreach(var ship in State.Ships)
            {
                if(!OccupiesSpace(ship))continue;
                double stellarDistance=ship.FlightPosition.Length;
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
                            var at=bodies[i].At;double distance=(ship.FlightPosition-at).Length;
                            if(distance>closest)continue;
                            closest=distance;ship.StationPlanetId=State.Planets[i].Id;
                            ship.StationOffsetX=ship.X-at.X;ship.StationOffsetY=ship.Y-at.Y;ship.StationAltitude=ship.Altitude;
                        }
                    }
                    if(ship.StationPlanetId!=0)
                    {
                        var orbit=OrbitPositionAt(ship.StationPlanetId,CelestialSeconds((State.Tick+1)*Definitions.TickSeconds));
                        AdvanceSpaceTraffic(ship,new SimPoint(orbit.X+ship.StationOffsetX,orbit.Y+ship.StationOffsetY,ship.StationAltitude),false);continue;
                    }
                }
                if(ship.FlightMotion.LengthSquared>0)BrakeFlight(ship);
            }
        }
    }
}
