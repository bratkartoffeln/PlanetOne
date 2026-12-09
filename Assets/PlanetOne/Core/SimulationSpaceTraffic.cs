using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public static partial class Definitions
    {
        public static double ShipRadius(ShipKind kind)
        {
            return SpaceUnitScale*(kind==ShipKind.OrbitalYard?.46:
                kind==ShipKind.ColonyShip || kind==ShipKind.LandingTransport || kind==ShipKind.EscortFrigate?.34:
                kind==ShipKind.TorpedoShip?.32:kind==ShipKind.Scout || kind==ShipKind.SurveyShip?.28:.30);
        }
        public const double SpaceTrafficGap=.035*SpaceUnitScale;
    }

    public sealed partial class GameSimulation
    {
        private readonly Dictionary<long,SimPoint> spaceTickStarts=new Dictionary<long,SimPoint>();
        private readonly HashSet<long> spaceMoved=new HashSet<long>();
        private long spaceTrafficTick=-1;
        private static bool OccupiesSpace(ShipState s)
        {return !s.Destroyed && !s.Consumed && s.TransportPhase==TransportPhase.Space;}
        private static double ShipSeparation(ShipState a,ShipState b)
        {return Definitions.ShipRadius(a.Kind)+Definitions.ShipRadius(b.Kind)+Definitions.SpaceTrafficGap;}
        private void ResetSpaceDestination(ShipState ship)
        {ship.StationPlanetId=0;ship.TrafficGoalSet=false;ship.TrafficWaitTicks=0;ship.TrafficYieldUntil=0;ship.TrafficYieldFor=0;}

        private void BeginSpaceTrafficTick()
        {
            gravityTick=-1;
            spaceTrafficTick=State.Tick;spaceTickStarts.Clear();spaceMoved.Clear();
            foreach(var s in State.Ships)if(OccupiesSpace(s))spaceTickStarts[s.Id]=s.FlightPosition;
            // Anchored stations retain a stable offset; orbital movement does not reassign their parking slot.
            foreach(var s in State.Ships)if(OccupiesSpace(s) && s.Kind==ShipKind.OrbitalYard)
                UpdateYardTrafficAnchor(s);
            foreach(var s in State.Ships)
            {
                if(!OccupiesSpace(s) || Definitions.Ships[(int)s.Kind].Speed<=0)continue;
                if(s.TrafficYieldUntil>State.Tick)
                {
                    if(!State.Ships.Exists(v=>v.Id==s.TrafficYieldFor && OccupiesSpace(v)))s.TrafficYieldUntil=0;
                    else {AdvanceSpaceTraffic(s,new SimPoint(s.TrafficYieldX,s.TrafficYieldY),false);continue;}
                }
                // Legacy saves may already contain overlapping ships. Separate by ordinary bounded movement,
                // never by relocating their saved positions or deleting their original mission.
                ShipState overlap=null;
                foreach(var other in State.Ships)if(other.Id!=s.Id && OccupiesSpace(other) && (s.FlightPosition-other.FlightPosition).Length<ShipSeparation(s,other)-.000001){overlap=other;break;}
                if(overlap!=null)
                {
                    double dx=s.X-overlap.X,dy=s.Y-overlap.Y,length=Math.Sqrt(dx*dx+dy*dy);
                    if(length<.00001){double angle=(s.Id%37)*2.399963229728653;dx=Math.Cos(angle);dy=Math.Sin(angle);length=1;}
                    AdvanceSpaceTraffic(s,new SimPoint(s.X+dx/length,s.Y+dy/length),false);
                }
            }
        }

        private void UpdateYardTrafficAnchor(ShipState yard)
        {
            var orbit=GetOrbitPosition(yard.TargetPlanetId);
            if(!yard.TrafficGoalSet){yard.TrafficGoalSet=true;yard.TrafficOffsetX=yard.X-orbit.X;yard.TrafficOffsetY=yard.Y-orbit.Y;}
            yard.TrafficAnchorX=orbit.X;yard.TrafficAnchorY=orbit.Y;
            if(spaceMoved.Contains(yard.Id))return;
            var target=ClearBodySurface(new SimPoint(orbit.X+yard.TrafficOffsetX,orbit.Y+yard.TrafficOffsetY),yard.Kind);
            double distance=(yard.FlightPosition-target).Length,step=Math.Min(distance,.15);
            if(distance<.000001)return;
            var next=yard.FlightPosition+(target-yard.FlightPosition)*(step/distance);ShipState blocker;
            if(SpaceSegmentFree(yard,next,out blocker)){yard.X=next.X;yard.Y=next.Y;yard.Altitude=next.Z;spaceMoved.Add(yard.Id);}
            else if(blocker!=null && blocker.OwnerId==yard.OwnerId)RequestSpaceYield(yard,blocker,target,new HashSet<long>(),0);
        }

        private bool SpacePointFree(ShipState ship,SimPoint point,bool reservations,bool allPhysical)
        {
            foreach(var other in State.Ships)
            {
                if(other.Id==ship.Id || !OccupiesSpace(other))continue;
                bool known=other.OwnerId==ship.OwnerId || IsShipVisible(ship.OwnerId,other);
                if(!known && !allPhysical)continue;
                double separation=ShipSeparation(ship,other);
                if((point-other.FlightPosition).Length<separation)return false;
                if(reservations && other.OwnerId==ship.OwnerId && other.TrafficGoalSet && other.Order!=ShipOrder.Hold && other.Order!=ShipOrder.Bombard && other.TrafficYieldUntil<=State.Tick &&
                    (point-new SimPoint(other.TrafficAnchorX+other.TrafficOffsetX,other.TrafficAnchorY+other.TrafficOffsetY,other.TrafficAnchorAltitude)).Length<separation)return false;
                if(reservations && other.OwnerId==ship.OwnerId && other.TrafficYieldUntil>State.Tick &&
                    (point-new SimPoint(other.TrafficYieldX,other.TrafficYieldY,other.Altitude)).Length<separation)return false;
            }
            return true;
        }

        private bool FindSpacePosition(ShipState ship,SimPoint anchor,double extent,bool reservations,bool allPhysical,out SimPoint result)
        {
            if(SpacePointFree(ship,anchor,reservations,allPhysical)){result=anchor;return true;}
            // Stable rings of candidates; choose the nearest approach on the first available ring.
            for(int ring=1;ring<=Math.Ceiling(extent/.22);ring++)
            {
                double radius=ring*.22*Definitions.SpaceUnitScale,best=double.MaxValue;bool found=false;SimPoint chosen=anchor;
                int samples=Math.Max(12,(int)Math.Ceiling(2*Math.PI*radius/(.32*Definitions.SpaceUnitScale)));
                for(int i=0;i<samples;i++)
                {
                    double a=i*Math.PI*2/samples;var candidate=new SimPoint(anchor.X+Math.Cos(a)*radius,anchor.Y+Math.Sin(a)*radius,anchor.Z);
                    if(anchor.X*anchor.X+anchor.Y*anchor.Y>=SafeStarRadius*SafeStarRadius-.000001 &&
                        candidate.X*candidate.X+candidate.Y*candidate.Y<SafeStarRadius*SafeStarRadius)continue;
                    if(!SpacePointFree(ship,candidate,reservations,allPhysical))continue;
                    double distance=Distance(ship.X,ship.Y,candidate);
                    if(distance<best){best=distance;chosen=candidate;found=true;}
                }
                if(found){result=chosen;return true;}
            }
            result=anchor;return false;
        }

        private bool SpaceArrivalPoint(ShipState ship,SimPoint anchor,out SimPoint target)
        {
            var reserved=new SimPoint(anchor.X+ship.TrafficOffsetX,anchor.Y+ship.TrafficOffsetY,anchor.Z);
            bool occupiedAfterReservation=ship.TrafficGoalSet && ship.TrafficWaitTicks>=12 && !SpacePointFree(ship,reserved,false,false);
            if(!ship.TrafficGoalSet || Distance(ship.TrafficAnchorX,ship.TrafficAnchorY,anchor)>2 || occupiedAfterReservation)
            {
                double extent=ship.Freight!=null && ship.Freight.WreckId!=0 ? 1.0 : State.Planets.Exists(p=>Distance(anchor.X,anchor.Y,GetOrbitPosition(p.Id))<.01)?2.4:4.4;
                if(!FindSpacePosition(ship,anchor,extent,true,false,out target))return false;
                ship.TrafficOffsetX=target.X-anchor.X;ship.TrafficOffsetY=target.Y-anchor.Y;ship.TrafficGoalSet=true;
                ship.TrafficWaitTicks=0;
            }
            ship.TrafficAnchorX=anchor.X;ship.TrafficAnchorY=anchor.Y;ship.TrafficAnchorAltitude=anchor.Z;
            target=new SimPoint(anchor.X+ship.TrafficOffsetX,anchor.Y+ship.TrafficOffsetY,anchor.Z);return true;
        }

        public bool AtPlanetDock(ShipState ship,int planetId)
        {
            var anchor=GetOrbitPosition(planetId);
            return AtSpaceDock(ship,anchor) || ship!=null && AtSpaceDock(ship,ClearBodySurface(anchor,ship.Kind));
        }
        public static bool AtSpaceDock(ShipState ship,SimPoint anchor)
        {
            if(ship==null || !OccupiesSpace(ship))return false;
            if((ship.FlightPosition-anchor).Length<=Definitions.DockDistance)return true;
            var reservation=new SimPoint(ship.TrafficAnchorX,ship.TrafficAnchorY,ship.TrafficAnchorAltitude);
            return ship.TrafficGoalSet && ship.TrafficOffsetX*ship.TrafficOffsetX+ship.TrafficOffsetY*ship.TrafficOffsetY<=2.65*2.65 && (reservation-anchor).Length<=.1 &&
                (ship.FlightPosition-new SimPoint(anchor.X+ship.TrafficOffsetX,anchor.Y+ship.TrafficOffsetY,ship.TrafficAnchorAltitude)).Length<=Definitions.DockDistance;
        }

        internal bool TrySpaceSpawn(ShipKind kind,int owner,SimPoint anchor,out SimPoint position)
        {
            anchor=ClearBodySurface(anchor,kind);
            var probe=new ShipState {Id=State.NextEntityId,Kind=kind,OwnerId=owner,X=anchor.X,Y=anchor.Y,Altitude=anchor.Z};
            return FindSpacePosition(probe,anchor,2.4,false,true,out position);
        }

        private bool SpaceTransitAllowed(ShipState ship,SimPoint next)
        {
            foreach(var p in State.Planets)if(p.OwnerId>0 && p.OwnerId!=ship.OwnerId && !AtWar(ship.OwnerId,p.OwnerId) && IsPlanetVisible(ship.OwnerId,p.Id))
            {
                var orbit=GetOrbitPosition(p.Id);double before=Distance(ship.X,ship.Y,orbit),after=Distance(next.X,next.Y,orbit);
                bool trade=ship.Freight!=null && ship.Freight.TreatyId>0 && TradePortValid(ship.Freight,FindBuilding(ship.Freight.TargetId),false) && FindBuilding(ship.Freight.TargetId).PlanetId==p.Id;
                bool operation=State.Treaties.Exists(t=>TreatyLive(t) && t.Terms.Kind==TreatyKind.JointOperation && t.Terms.PlanetId==p.Id && t.Pledges.Exists(a=>a.ShipId==ship.Id));
                var right=ship.Kind<=ShipKind.SurveyShip || ship.Kind==ShipKind.Salvager?AccessRight.CivilTransit:AccessRight.MilitaryTransit;
                // A moon's diplomatic exclusion zone must not encompass its parent port.
                // Weapon/landing range is a separate rule from peaceful transit protection.
                double protectedRadius=p.ParentId>=0?Math.Min(Definitions.OrbitalRadius,p.OrbitRadius*.4):Definitions.OrbitalRadius;
                if(after<protectedRadius && after<before-.000001 && !trade && !operation && !HasAccess(ship.OwnerId,p.OwnerId,p.Id,right) && !(ship.Order==ShipOrder.Repair && HasAccess(ship.OwnerId,p.OwnerId,p.Id,AccessRight.Repair)))return false;
            }
            return true;
        }

        private bool SpaceSegmentFree(ShipState ship,SimPoint next,out ShipState blocking)
        {
            blocking=null;SimPoint ownStart;
            if(!spaceTickStarts.TryGetValue(ship.Id,out ownStart))ownStart=ship.FlightPosition;
            var travel=next-ownStart;
            bool CrossesSphere(SimPoint relative,double radius)
            {
                double d2=relative.LengthSquared;
                // Ships from old saves can already be inside. Permit outward travel.
                if(d2<radius*radius)return SimPoint.Dot(relative,travel)<-1e-8;
                return (relative+travel*ClosestFraction(relative,travel)).LengthSquared<radius*radius-1e-8;
            }
            if(CrossesSphere(ownStart,CoronaRadius))return false;
            foreach(var body in CurrentGravityBodies())
                if(CrossesSphere(ownStart-body.At,body.Radius+Definitions.ShipRadius(ship.Kind)))return false;
            foreach(var other in State.Ships)
            {
                if(other.Id==ship.Id || !OccupiesSpace(other))continue;
                if(!spaceTickStarts.TryGetValue(other.Id,out var otherStart))otherStart=other.FlightPosition;
                var relative=ownStart-otherStart;
                var delta=travel-(other.FlightPosition-otherStart);
                double separation=ShipSeparation(ship,other),start2=relative.LengthSquared;
                double closest2=(relative+delta*ClosestFraction(relative,delta)).LengthSquared;
                if(start2<separation*separation-.000001)
                {
                    if((relative+delta).LengthSquared>start2+.00000001 && closest2>=start2-.00000001)continue;
                }
                else if(closest2>=separation*separation-.000001)continue;
                blocking=other;return false;
            }
            return true;
        }

        private bool AdvanceSpaceTraffic(ShipState ship,SimPoint target,bool cooperate)
        {
            if(spaceMoved.Contains(ship.Id))return (ship.FlightPosition-target).Length<.015;
            double speed=Definitions.Ships[(int)ship.Kind].Speed;
            if(speed<=0)return false;
            var at=ship.FlightPosition;
            var v=ship.FlightMotion;
            var course=FlightWaypoint(ship,target);
            double distance=(course-at).Length;
            var gravity=FlightGravity(at,CurrentGravityBodies());
            double dt=Definitions.TickSeconds;
            var velocity=FlightVelocity(at,v,course,speed,gravity,dt);
            var direct=at+velocity*dt;
            bool arrived=ArrivalStep(at,v,target,speed,dt);
            if(arrived)direct=target;
            ShipState blocker=null;
            double look=Math.Min(distance,Math.Max(.35*Definitions.SpaceUnitScale,v.Length*.42));
            double dx=(course.X-at.X)/Math.Max(.000001,distance),dy=(course.Y-at.Y)/Math.Max(.000001,distance);
            double dz=(course.Z-at.Z)/Math.Max(.000001,distance);
            var ahead=at+new SimPoint(dx,dy,dz)*look;
            bool directAllowed=SpaceTransitAllowed(ship,ahead);
            if(directAllowed && SpaceSegmentFree(ship,ahead,out blocker) && SpaceTransitAllowed(ship,direct) && SpaceSegmentFree(ship,direct,out blocker))
            {
                CommitFlightStep(ship,direct,velocity,arrived);ship.TrafficWaitTicks=0;return arrived;
            }
            ship.TrafficWaitTicks++;
            foreach(double angle in FlightAvoidanceAngles)
            {
                double cos=Math.Cos(angle),sin=Math.Sin(angle),ax=dx*cos-dy*sin,ay=dx*sin+dy*cos;
                double margin=Math.Max(.8*Definitions.SpaceUnitScale,look);
                var clearance=at+new SimPoint(ax,ay,dz)*margin;
                ShipState ignored;
                if(!SpaceTransitAllowed(ship,clearance) || !SpaceSegmentFree(ship,clearance,out ignored))continue;
                var steer=at+new SimPoint(ax,ay,dz)*Math.Min(distance,2);
                var turn=FlightVelocity(at,v,steer,speed,gravity,dt);
                var candidate=at+turn*dt;
                if(!SpaceTransitAllowed(ship,candidate) || !SpaceSegmentFree(ship,candidate,out ignored))continue;
                CommitFlightStep(ship,candidate,turn,false);
                ship.Status=directAllowed?"Weicht im Flugkorridor aus":"Geschützter Orbit: Transitrecht fehlt; umfliegt Grenze";return false;
            }
            BrakeFlight(ship);
            if(cooperate && blocker!=null && blocker.OwnerId==ship.OwnerId && blocker.Kind!=ShipKind.OrbitalYard)
                RequestSpaceYield(ship,blocker,target,new HashSet<long>(),0);
            ship.Status=!directAllowed?"Geschützter Orbit: Transitrecht fehlt; sucht erlaubten Flugkorridor":ship.TrafficYieldUntil>State.Tick?"Macht Durchfahrt frei; Ausweichweg noch belegt":"Flugkorridor belegt; wartet auf Durchfahrt";return false;
        }

        private void RequestSpaceYield(ShipState requester,ShipState blocker,SimPoint destination,HashSet<long> visited,int depth)
        {
            if(depth>5 || !visited.Add(blocker.Id) || blocker.OwnerId!=requester.OwnerId || !OccupiesSpace(blocker) || blocker.Kind==ShipKind.OrbitalYard || blocker.TrafficYieldUntil>State.Tick)return;
            bool stationary=blocker.Order==ShipOrder.Hold || blocker.Order==ShipOrder.Guard;
            if(!stationary && requester.Id>blocker.Id)return;
            double dx=destination.X-requester.X,dy=destination.Y-requester.Y,length=Math.Sqrt(dx*dx+dy*dy);
            if(length<.001){dx=1;dy=0;length=1;}dx/=length;dy/=length;
            for(int ring=0;ring<3;ring++)for(int i=0;i<12;i++)
            {
                double angle=(i%2==0?1:-1)*(Math.PI*.5+(i/2)*Math.PI/6),r=(1+ring*.55)*Definitions.SpaceUnitScale;
                var candidate=new SimPoint(blocker.X+(dx*Math.Cos(angle)-dy*Math.Sin(angle))*r,blocker.Y+(dx*Math.Sin(angle)+dy*Math.Cos(angle))*r);
                if(!SpacePointFree(blocker,candidate,true,false) || !SpaceTransitAllowed(blocker,candidate))continue;
                blocker.StationPlanetId=0;blocker.TrafficYieldX=candidate.X;blocker.TrafficYieldY=candidate.Y;blocker.TrafficYieldFor=requester.Id;blocker.TrafficYieldUntil=State.Tick+60;
                blocker.Status="Macht einem eigenen Schiff Platz";
                // A neighbouring stationary ship may need to open the path to the free pocket first.
                double d=Distance(blocker.X,blocker.Y,candidate),step=Math.Min(d,Definitions.Ships[(int)blocker.Kind].Speed*Definitions.TickSeconds);
                var next=new SimPoint(blocker.X+(candidate.X-blocker.X)/d*step,blocker.Y+(candidate.Y-blocker.Y)/d*step);ShipState nextBlocker;
                if(!SpaceSegmentFree(blocker,next,out nextBlocker) && nextBlocker!=null && nextBlocker.Id!=requester.Id)
                    RequestSpaceYield(blocker,nextBlocker,candidate,visited,depth+1);
                return;
            }
        }

        private bool MoveShipWithTraffic(ShipState ship,SimPoint anchor)
        {
            if(spaceTrafficTick!=State.Tick)BeginSpaceTrafficTick();
            if(ship.TrafficYieldUntil>State.Tick)return false;
            ship.StationPlanetId=0;
            anchor=SafeFlightDestination(ship.X,ship.Y,anchor);
            anchor=ClearBodySurface(anchor,ship.Kind);
            SimPoint target;
            if(!SpaceArrivalPoint(ship,anchor,out target)){ship.Status="Ankunftsbereich belegt; wartet auf freien Platz";return false;}
            return AdvanceSpaceTraffic(ship,target,true);
        }

        private SimPoint ClearBodySurface(SimPoint anchor,ShipKind kind)
        {
            // Match ports at the centre of a map icon to an exterior orbital berth.
            foreach(var body in CurrentGravityBodies())
            {
                var offset=anchor-body.At;
                double clearance=DockClearance(body.Radius,kind);
                if(offset.LengthSquared<clearance*clearance)
                    anchor.Z=(anchor.Z<0?-1:1)*Math.Sqrt(clearance*clearance-offset.X*offset.X-offset.Y*offset.Y);
            }
            return anchor;
        }
        internal static double DockClearance(double radius,ShipKind kind) => radius+Definitions.ShipRadius(kind)+.10;
    }
}
