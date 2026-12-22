using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract,Serializable]
    public sealed class GroundTrafficState
    {
        [DataMember] public bool Docked,Yielding;
        [DataMember(EmitDefaultValue=false)] public bool CourseRecovery;
        [DataMember] public long YieldForId,YieldSinceTick;
        [DataMember] public int WaitTicks;
        [DataMember] public double StartX,StartY,Progress;
        [DataMember] public double RequestX,RequestY;
        [DataMember(EmitDefaultValue=false)] public double YieldFraction;
        [DataMember] public int GoalX,GoalY;
    }

    [DataContract,Serializable]
    public sealed class GroundSteering
    {
        [DataMember] public double Bearing;
        [DataMember] public bool Pivoting;
        [DataMember] public double SampleX,SampleY;
        [IgnoreDataMember] public double PreviousBearing;
        [IgnoreDataMember] public long SampleTick=-1;

        internal static bool Face(ref GroundSteering state,PlanetState p,SimPoint from,SimPoint to,long tick,bool canPivot=true)
        {
            var end=PlanetGrid.SurfaceImage(p.Width,p.Height,from,to,out _);
            double dx=end.X-from.X,dy=end.Y-from.Y;
            if(dx*dx+dy*dy<1e-12)return true;
            double wanted=Math.Atan2(dx,dy)*180/Math.PI;
            if(state==null)state=new GroundSteering{Bearing=wanted,SampleX=from.X,SampleY=from.Y};
            PlanetGrid.SurfaceImage(p.Width,p.Height,new SimPoint(state.SampleX,state.SampleY),from,out bool reflected);
            if(reflected)state.Bearing=(state.Bearing+360)%360-180;
            double delta=(wanted-state.Bearing+540)%360-180;
            if(state.SampleTick!=tick){state.PreviousBearing=state.Bearing;state.SampleTick=tick;}
            state.SampleX=from.X;state.SampleY=from.Y;
            // Tracked chassis follow ordinary curves while rolling. A tight reversal
            // outside their turning radius uses differential steering in place.
            const double degreesPerSecond=180;
            double turn=degreesPerSecond*Definitions.TickSeconds;
            state.Pivoting=canPivot && (state.Pivoting || Math.Abs(delta)>55) && Math.Abs(delta)>turn;
            state.Bearing=state.Pivoting?(state.Bearing+Math.Sign(delta)*turn+540)%360-180:wanted;
            return !state.Pivoting;
        }
    }

    public sealed partial class GameSimulation
    {
        public const double GroundTrafficTolerance=0.00001;
        private sealed class GroundAgent
        {
            public UnitState Unit;public ShipmentState Shipment;
            public long Id {get{return Unit!=null?Unit.Id:Shipment.Id;}}
            public bool Cargo {get{return Shipment!=null;}}
            public bool Afloat {get{return Unit!=null && Unit.Kind==UnitKind.SurveyBoat;}}
            public int Owner;public double Radius;public SimPoint Position;
            public GroundTrafficState Traffic
            {
                get{return Unit!=null?Unit.Traffic:Shipment.Traffic;}
                set{if(Unit!=null)Unit.Traffic=value;else Shipment.Traffic=value;}
            }
        }
        private struct GroundSweep {public bool Cargo,Afloat,UsesFields;public int Planet;public long Id;public double Radius;public SimPoint From,To;}
        private readonly List<GroundSweep> groundSweeps=new List<GroundSweep>();
        private long groundSweepTick=-1;
        public static double GroundUnitRadius(UnitKind kind)
        {return kind==UnitKind.Infantry?.20:kind==UnitKind.AntiTank?.22:.25;}
        public static bool UsesEdgeBerths(ShipmentState shipment)=>shipment.Course?.EdgeBerths==true;
        public static bool UsesFreeCourse(ShipmentState shipment)=>shipment.Course!=null;
        private const double CourierHullRadius=.24;
        public static double GroundCourierRadius(ShipmentState shipment){return CourierHullRadius;}
        public static SimPoint GroundUnitPosition(UnitState unit){return HexGrid.ToWorld(unit.X,unit.Y);}
        public static bool GroundCourierDocked(ShipmentState shipment)
        {return shipment.Phase==ShipmentPhase.Loading&&!shipment.ApproachingSource||shipment.Phase==ShipmentPhase.Unloading||shipment.Traffic!=null&&shipment.Traffic.Docked;}
        public static double ShipmentArrivalDistance(ShipmentState shipment)
        {return Math.Max(0,shipment.Path.Count-1);}
        public static SimPoint GroundCourierPosition(ShipmentState shipment)
        {
            if(shipment.Traffic!=null&&shipment.Traffic.Yielding)return YieldPosition(shipment.ChartWidth,shipment.ChartHeight,shipment.Traffic);
            return CourierPositionAt(shipment,shipment.DistanceTravelled);
        }
        private static SimPoint CourierPositionAt(ShipmentState shipment,double distance)
        {
            var route=CourierPathPosition(shipment,distance,0);
            if(shipment.World==null || shipment.Path.Count==0 || shipment.Course!=null)return route;
            int last=shipment.Path.Count-1;
            bool start=distance<=last*.5;
            double remaining=start?distance:last-distance;
            double approach=last==1?.5:.85;
            if(remaining>=approach || start && shipment.RoadEntryCentered)return route;
            var endpoint=CourierEndpoint(shipment.World,shipment,start);
            if(endpoint?.Site==null || endpoint.Site.AutomaticApproach)return route;
            var shape=new SurfaceSite.Footprint(shipment.World,endpoint.Kind,endpoint.X,endpoint.Y,endpoint.Site);
            bool work=IsConstructionVehicle(shipment) && endpoint.Id==shipment.TargetId;
            var dock=PlanetGeography.SurfacePoint(shipment.World,shape.Dock(endpoint.Kind,work));
            double t=remaining/approach;
            return PlanetGrid.SurfaceLerp(shipment.World,dock,route,t*t*(3-2*t));
        }
        public static SimPoint CourierDisplayPosition(ShipmentState shipment)
        {
            if (shipment.Traffic!=null && shipment.Traffic.Yielding)
                return GroundCourierPosition(shipment);
            return CourierPathPosition(shipment,shipment.DistanceTravelled,shipment.PassingOffset);
        }
        public static SimPoint CourierPathPosition(ShipmentState shipment,double distance,double lane)
        {
            var center=CourierCenterPosition(shipment,distance);
            if(lane!=0 && UsesEdgeBerths(shipment) && shipment.World!=null)return OnShoulder(shipment.World,shipment,distance,lane);
            if(shipment.Path.Count<2||shipment.Airborne || Math.Abs(lane)<1e-10)return center;
            double last=shipment.Path.Count-1;
            var a=CourierCenterPosition(shipment,Math.Max(0,distance-.001));
            var b=CourierCenterPosition(shipment,Math.Min(last,distance+.001));
            if(shipment.ChartWidth>0)
            {
                a=PlanetGrid.SurfaceImage(shipment.ChartWidth,shipment.ChartHeight,center,a,out _);
                b=PlanetGrid.SurfaceImage(shipment.ChartWidth,shipment.ChartHeight,center,b,out _);
            }
            double dx=b.X-a.X,dy=b.Y-a.Y,length=Math.Sqrt(dx*dx+dy*dy);
            // Separate depot entrances keep opposing lanes apart right into the building.
            // Only a physical route repair from a road-cell centre needs a short merge.
            double taper=shipment.RoadEntryCentered?Math.Min(1,distance/.5):1;
            double offset=lane*Math.Max(0,taper);
            if(length<1e-9)return center;
            double rightX=dy/length,rightY=-dx/length;
            if(shipment.World!=null)
            {
                var planet=shipment.World;
                var normal=PlanetGeography.Direction(planet,center.X,center.Y/HexGrid.RowHeight);
                var along=PlanetGeography.Direction(planet,center.X+.01*rightX,(center.Y+.01*rightY)/HexGrid.RowHeight);
                double meters=PlanetGrid.SurfaceRadius(planet)*Math.Sqrt(normal.SquaredDistance(along));
                if(meters>.00001)offset*=.01/meters;
            }
            return new SimPoint(center.X+rightX*offset,center.Y+rightY*offset);
        }
        // For free surface courses the side of the road is defined in the local
        // tangent plane. This stays consistent across both charts of the globe.
        private static GlobeDirection CourseRight(PlanetState p,ShipmentState trip,double distance)
        {
            double end=ShipmentArrivalDistance(trip);
            var a=CourierCourse.Normal(p,CourierCenterPosition(trip,Math.Max(0,distance-.01)));
            var b=CourierCourse.Normal(p,CourierCenterPosition(trip,Math.Min(end,distance+.01)));
            double x=a.Y*b.Z-a.Z*b.Y,y=a.Z*b.X-a.X*b.Z,z=a.X*b.Y-a.Y*b.X;
            if(x*x+y*y+z*z<1e-22)return Math.Abs(a.Y)<.9?GeodesicGrid.Unit(a.Z,0,-a.X):GeodesicGrid.Unit(0,a.Z,-a.Y);
            return GeodesicGrid.Unit(x,y,z);
        }
        private static GlobeDirection Shoulder(GlobeDirection center,GlobeDirection right,double offset,double radius) =>
            GeodesicGrid.Unit(center.X+right.X*offset/radius,center.Y+right.Y*offset/radius,center.Z+right.Z*offset/radius);

        // A lane is only as wide as the space available to the entire vehicle.
        private static double ShoulderRoom(CourierObstacles obstacles,GlobeDirection at,GlobeDirection right,double radius,double wanted)
        {
            bool Fits(double offset)=>obstacles.Clear(at,Shoulder(at,right,offset,radius),GroundCourierRadius(null));
            if(Fits(wanted))return wanted;
            double low=0,high=wanted;
            for(int i=0;i<6;i++){double middle=(low+high)*.5;if(Fits(middle))low=middle;else high=middle;}
            return low;
        }

        private const double PassingWidth=RoadLaneOffset*2;
        private static void PlanMeeting(PlanetState p,ShipmentState trip,CourierObstacles obstacles,
            out double offset,out bool wait,out double followingRoom)
        {
            offset=0;wait=false;followingRoom=double.MaxValue;
            var at=CourierCourse.Normal(p,CourierCenterPosition(trip,trip.DistanceTravelled));
            double radius=PlanetGrid.SurfaceRadius(p);
            var right=CourseRight(p,trip,trip.DistanceTravelled);
            var ahead=new GlobeDirection(right.Y*at.Z-right.Z*at.Y,right.Z*at.X-right.X*at.Z,right.X*at.Y-right.Y*at.X);
            long holdingFor=trip.YieldingToCourier;trip.YieldingToCourier=0;
            foreach(var other in p.Shipments)
            {
                if(other==trip || !UsesEdgeBerths(other) || other.Airborne || other.Phase==ShipmentPhase.Building)continue;
                var n=CourierCourse.Normal(p,CourierCenterPosition(other,other.DistanceTravelled));
                if(at.SquaredDistance(n)*radius*radius>9)continue;
                double along=GeodesicGrid.Dot(n,ahead)*radius,side=GeodesicGrid.Dot(n,right)*radius;
                if(along<-.65 || Math.Abs(side)>.82)continue;
                var otherRight=CourseRight(p,other,other.DistanceTravelled);
                double alignment=GeodesicGrid.Dot(right,otherRight);
                // Meter a convoy only when both vehicles are progressing along the
                // same route. Converging delivery berths and crossing routes have
                // independent stopping points and must never form a wait cycle.
                if(alignment>.80 && along>.001 && other.SourceId==trip.SourceId && other.TargetId==trip.TargetId &&
                    trip.Phase==other.Phase && trip.ApproachingSource==other.ApproachingSource &&
                    other.Path.Count==trip.Path.Count && other.DistanceTravelled>trip.DistanceTravelled)
                {
                    double across=side+other.PassingOffset-trip.PassingOffset;
                    double separation=GroundCourierRadius(trip)+GroundCourierRadius(other)+.035;
                    if(Math.Abs(across)<separation)
                        followingRoom=Math.Min(followingRoom,Math.Max(0,along-Math.Sqrt(separation*separation-across*across)));
                }
                if(alignment>-.65)continue;
                double travel=Math.Max(0,along*.5);
                double meetingDistance=Math.Min(ShipmentArrivalDistance(trip),trip.DistanceTravelled+
                    travel*ShipmentArrivalDistance(trip)/Math.Max(.001,trip.Course.Length(p)));
                var mid=CourierCourse.Normal(p,CourierCenterPosition(trip,meetingDistance));
                var direction=CourseRight(p,trip,meetingDistance);
                var otherMid=Shoulder(mid,direction,side,radius);
                var opposite=new GlobeDirection(-direction.X,-direction.Y,-direction.Z);
                double room=ShoulderRoom(obstacles,mid,direction,radius,PassingWidth);
                double theirs=ShoulderRoom(obstacles,otherMid,opposite,radius,PassingWidth);
                double need=Math.Max(0,GroundCourierRadius(trip)+GroundCourierRadius(other)+.065+side);
                double share=Math.Min(room,Math.Max(need*.5,need-theirs));
                if(holdingFor==other.Id && !GroundCourierDocked(other) && (other.YieldingToCourier!=trip.Id || trip.Id>other.Id))
                {
                    wait=true;share=Math.Max(trip.PassingOffset,need);trip.YieldingToCourier=other.Id;
                }
                else if(room+theirs+.005<need && along>0 && other.YieldingToCourier!=trip.Id)
                {
                    // There is only one lane here. The other vehicle can pass the
                    // waiting hull on the wider approach before the gate.
                    bool theirApproachIsNarrow=ShoulderRoom(obstacles,n,otherRight,radius,PassingWidth)<need-.01;
                    if((trip.Id>other.Id || theirApproachIsNarrow) && along<2.8 &&
                        ShoulderRoom(obstacles,at,right,radius,PassingWidth)>=need-.01)
                    {wait=true;share=need;trip.YieldingToCourier=other.Id;}
                }
                offset=Math.Max(offset,Math.Min(PassingWidth,share));
            }
        }

        public static bool CourierDriveSample(ShipmentState trip,long tick,double blend,out SimPoint point)
        {
            point=trip.CurrentDrivePoint;
            if(trip.DrivingSampleTick<0 || trip.World==null || trip.Airborne || trip.Traffic?.Yielding==true)return false;
            if(trip.DrivingSampleTick==tick && blend<1)
                point=PlanetGrid.SurfaceLerp(trip.World,trip.PreviousDrivePoint,point,Math.Max(0,blend));
            return true;
        }

        private static SimPoint OnShoulder(PlanetState p,ShipmentState trip,double distance,double offset)
        {
            var point=CourierCenterPosition(trip,distance);
            if(offset<1e-8)return point;
            return PlanetGeography.SurfacePoint(p,Shoulder(CourierCourse.Normal(p,point),CourseRight(p,trip,distance),offset,PlanetGrid.SurfaceRadius(p)));
        }

        private bool AdvanceCourseTraffic(PlanetState p,ShipmentState trip,double budget,ref double next,ref double lane,
            out SimPoint from,out SimPoint to,out bool plannedWait)
        {
            var obstacles=CargoTopology(p).Footprints;
            PlanMeeting(p,trip,obstacles,out double desired,out bool wait,out double followingRoom);
            plannedWait=wait || followingRoom<1e-6;
            double distance=trip.DistanceTravelled,end=ShipmentArrivalDistance(trip);
            if(wait)next=distance;
            // The final approach always straightens into its actual service berth.
            double metersPerUnit=trip.Course.Length(p)/Math.Max(1,end);
            next=Math.Min(next,distance+followingRoom/Math.Max(.000001,metersPerUnit));
            desired=Math.Min(desired,Math.Max(0,(end-next)*metersPerUnit*.65));
            from=OnShoulder(p,trip,distance,trip.PassingOffset);
            var origin=CourierCourse.Normal(p,from);
            long berth=0;
            // Earlier saves can have a loading lip 0.18 m outside the destination.
            // Only its own short service approach may use that clearance.
            if(distance*metersPerUnit<.65)berth=CourierEndpoint(p,trip,true)?.Id??0;
            if((end-next)*metersPerUnit<.65)berth=CourierEndpoint(p,trip,false)?.Id??0;
            bool Clear(GlobeDirection dest)
            {
                double hull=GroundCourierRadius(trip);
                if(obstacles.Clear(origin,dest,hull,berth:berth))return true;
                // While passing another hull the vehicle can still touch its own
                // loading margin after its centreline has cleared the departure.
                if(distance*metersPerUnit>.65+PassingWidth)return false;
                var departure=CourierEndpoint(p,trip,true);
                return departure!=null && obstacles.ClearsDepartureMargin(origin,dest,hull,departure.Id,berth);
            }
            lane=trip.PassingOffset+Math.Max(-budget*.65,Math.Min(budget*.65,desired-trip.PassingOffset));
            var center=CourierCenterPosition(trip,next);
            var normal=CourierCourse.Normal(p,center);
            if(lane>0)lane=ShoulderRoom(obstacles,normal,CourseRight(p,trip,next),PlanetGrid.SurfaceRadius(p),lane);
            to=OnShoulder(p,trip,next,lane);
            if(!Clear(CourierCourse.Normal(p,to)))
            {
                // Step back onto the proven centreline before rounding a tight corner.
                lane=0;to=center;
                if(!Clear(normal))
                {
                    int vertex=trip.Course.NextVertex(p,distance/end);
                    if(vertex<trip.Course.Points.Length)
                    {
                        next=Math.Min(next,trip.Course.VertexFraction(p,vertex)*end);
                        to=CourierCenterPosition(trip,next);
                    }
                    if(!Clear(CourierCourse.Normal(p,to)))
                    {
                        next=distance;to=CourierCenterPosition(trip,distance);
                        if(!Clear(CourierCourse.Normal(p,to)))return false;
                    }
                }
            }
            double length=CourierCourse.Distance(p,from,to);
            if(length>budget)
            {
                double fraction=budget/length;
                next=distance+(next-distance)*fraction;
                lane=trip.PassingOffset+(lane-trip.PassingOffset)*fraction;
                to=OnShoulder(p,trip,next,lane);
                // A bend rotates the shoulder normal. Scaling progress once can still
                // move an offset hull farther than one tick, especially at a waypoint.
                if(CourierCourse.Distance(p,from,to)>budget+.00001)
                {
                    double low=0,high=1;
                    for(int i=0;i<12;i++)
                    {
                        double t=(low+high)*.5;
                        var point=OnShoulder(p,trip,distance+(next-distance)*t,trip.PassingOffset+(lane-trip.PassingOffset)*t);
                        if(CourierCourse.Distance(p,from,point)<=budget)low=t;else high=t;
                    }
                    next=distance+(next-distance)*low;lane=trip.PassingOffset+(lane-trip.PassingOffset)*low;
                    to=OnShoulder(p,trip,next,lane);
                }
            }
            if(!Clear(CourierCourse.Normal(p,to)))trip.Traffic.CourseRecovery=true;
            var startPoint=from;
            var nearby=new List<(ShipmentState trip,SimPoint position)>();
            foreach(var other in p.Shipments)
            {
                if(other==trip || other.Airborne || !UsesEdgeBerths(other) || GroundCourierDocked(other) ||
                    !trip.Traffic.CourseRecovery && other.Traffic?.CourseRecovery!=true)continue;
                var position=CourierDisplayPosition(other);
                if(CourierCourse.Distance(p,from,position)<2*budget+1)nearby.Add((other,position));
            }
            bool SafeStep(SimPoint candidate)
            {
                if(!Clear(CourierCourse.Normal(p,candidate)))return false;
                foreach(var other in nearby)
                {
                    double minimum=GroundCourierRadius(trip)+GroundCourierRadius(other.trip)-GroundTrafficTolerance;
                    double initial=CourierCourse.Distance(p,startPoint,other.position);
                    double final=CourierCourse.Distance(p,candidate,other.position);
                    double gap=PhysicalSweepGap(p,startPoint,candidate,other.position,other.position);
                    if(gap>=minimum)continue;
                    if(initial<minimum && final>initial+GroundTrafficTolerance && gap+.001>=initial)continue;
                    return false;
                }
                return true;
            }
            if(!SafeStep(to))
            {
                // A shortened turn can touch a footprint or the other courier
                // even though the original endpoint cleared the obstacle.
                double requestedDistance=next,requestedLane=lane;
                double best=0;
                SimPoint bestPoint=from;
                double bestDistance=distance,bestLane=trip.PassingOffset;
                for(int i=0;i<=8;i++)
                {
                    double candidateDistance=distance+(requestedDistance-distance)*i/8;
                    for(int j=0;j<=8;j++)
                    {
                        double candidateLane=j<=4?trip.PassingOffset+(requestedLane-trip.PassingOffset)*j/4:
                            trip.PassingOffset+Math.Max(0,Math.Min(PassingWidth-trip.PassingOffset,budget*.65))*(j-4)/4;
                        var candidate=OnShoulder(p,trip,candidateDistance,candidateLane);
                        double candidateLength=CourierCourse.Distance(p,from,candidate);
                        if(candidateLength<=1e-6 || candidateLength>budget+.00001 || !SafeStep(candidate))continue;
                        double score=(candidateDistance-distance)*metersPerUnit+
                            .1*Math.Abs(candidateLane-trip.PassingOffset);
                        if(score<=best)continue;
                        best=score;bestPoint=candidate;bestDistance=candidateDistance;bestLane=candidateLane;
                    }
                }
                if(best<=0)return false;
                next=bestDistance;lane=bestLane;to=bestPoint;
            }
            if(nearby.Count==0 && CourierCourse.Distance(p,from,to)>1e-6)trip.Traffic.CourseRecovery=false;
            return true;
        }
        public const double RoadHalfWidth=.13;
        public const double RoadLaneOffset=.30;
        private static SimPoint CourierCenterPosition(ShipmentState shipment,double distance)
        {
            if(shipment.Path.Count==0)return new SimPoint(0,0);
            int last=shipment.Path.Count-1;double d=Math.Max(0,Math.Min(last,distance));
            Func<int,SimPoint> point=i=>HexGrid.ToWorld(shipment.Path[i].X,shipment.Path[i].Y);
            if(last==0)return point(0);
            if(shipment.World!=null && !shipment.Airborne)
            {
                if(shipment.SampledPath!=shipment.Path || !shipment.SampledStart.Equals(shipment.Path[0]))
                {
                    var p=shipment.World;
                    var source=shipment.RoadEntryCentered?null:CourierEndpoint(p,shipment,true);
                    var target=CourierEndpoint(p,shipment,false);
                    shipment.Course=(source?.Site!=null || target?.Site!=null) && target!=null
                        ?PlanCourierCourse(p,shipment.Path,source,target,IsConstructionVehicle(shipment) && source?.Id==shipment.TargetId,
                            IsConstructionVehicle(shipment) && target.Id==shipment.TargetId):null;
                    shipment.DrivingSampleTick=-1;shipment.YieldingToCourier=0;
                    shipment.Lane=null;shipment.SampledPath=shipment.Path;shipment.SampledStart=shipment.Path[0];
                }
                if(shipment.Course!=null)return shipment.Course.Position(shipment.World,d/last);
            }
            if(shipment.World!=null && !shipment.Airborne && last>=2)
            {
                if(shipment.SampledPath!=shipment.Path || !shipment.SampledStart.Equals(shipment.Path[0]) ||
                    shipment.Lane==null || shipment.Lane.Length!=last+1)
                {
                    shipment.Lane=CourierLane(shipment.World,shipment.Path);
                    shipment.SampledPath=shipment.Path;shipment.SampledStart=shipment.Path[0];
                }
                var lane=shipment.Lane;
                SimPoint Mix(SimPoint left,SimPoint right,double weight) =>
                    PlanetGrid.SurfaceLerp(shipment.ChartWidth,shipment.ChartHeight,left,right,weight);
                if(d<=.5)return Mix(lane[0],lane[1],d);
                if(d>=last-.5)return Mix(lane[last-1],lane[last],d-last+1);
                int bend=(int)Math.Floor(d+.5);double fraction=d-bend+.5;
                var entry=Mix(lane[bend-1],lane[bend],.5);var exit=Mix(lane[bend],lane[bend+1],.5);
                return Mix(Mix(entry,lane[bend],fraction),Mix(lane[bend],exit,fraction),fraction);
            }
            int segment=Math.Min((int)d,last-1);
            // Smoothing a chart cut in screen coordinates would send freight through the planet.
            for(int i=Math.Max(0,segment-1);i<=Math.Min(last-1,segment+1);i++)
                if(PlanetGrid.IsCut(shipment.Path[i],shipment.Path[i+1]))
                    return PlanetGrid.EdgePosition(shipment.ChartWidth,shipment.ChartHeight,shipment.Path[segment],shipment.Path[segment+1],d-segment);
            if(d<=.5)return GroundLerp(point(0),point(1),d);
            if(d>=last-.5)return GroundLerp(point(last-1),point(last),d-(last-1));
            int index=Math.Max(1,Math.Min(last-1,(int)Math.Floor(d+.5)));double t=d-index+.5;
            var center=point(index);var a=GroundLerp(point(index-1),center,.5);var b=GroundLerp(center,point(index+1),.5);
            return GroundLerp(GroundLerp(a,center,t),GroundLerp(center,b,t),t);
        }
        private static SimPoint GroundLerp(SimPoint a,SimPoint b,double t){return new SimPoint(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);}
        private static bool ReverseEdge(ShipmentState a,int i,ShipmentState b,int j)
        {
            return i>=0 && j>=0 && i+1<a.Path.Count && j+1<b.Path.Count &&
                a.Path[i].X==b.Path[j+1].X && a.Path[i].Y==b.Path[j+1].Y &&
                a.Path[i+1].X==b.Path[j].X && a.Path[i+1].Y==b.Path[j].Y;
        }
        private static double CourierStep(PlanetState planet,ShipmentState trip)
        {
            double distance=Definitions.CourierSpeed*Definitions.TickSeconds;
            return trip.Course==null?distance:distance*ShipmentArrivalDistance(trip)/Math.Max(.00001,trip.Course.Length(planet));
        }

        private static bool PassingTraffic(PlanetState planet,ShipmentState shipment)
        {
            // Include the edge just passed so both tails clear before merging.
            foreach (var other in planet.Shipments)
            {
                if (other == shipment || other.Airborne || other.Phase==ShipmentPhase.Building || GroundCourierDocked(other)) continue;

                var a=CourierCenterPosition(shipment,shipment.DistanceTravelled);
                var b=CourierCenterPosition(other,other.DistanceTravelled);
                b=PlanetGrid.SurfaceImage(planet.Width,planet.Height,a,b,out _);
                double separation=Distance(a.X,a.Y,b.X,b.Y);
                if (separation>2.5) continue;
                // Two rigid hulls need turning room for the next pair of simulation steps.
                // Express their clearance on the globe, so a larger map does not widen the manoeuvre.
                double PhysicalGap(SimPoint x,SimPoint y)
                {
                    var dx=PlanetGeography.Direction(planet,x.X,x.Y/HexGrid.RowHeight);
                    var dy=PlanetGeography.Direction(planet,y.X,y.Y/HexGrid.RowHeight);
                    return PlanetGrid.SurfaceRadius(planet)*Math.Sqrt(dx.SquaredDistance(dy));
                }
                double gap=PhysicalGap(a,b);
                var nextA=CourierCenterPosition(shipment,shipment.DistanceTravelled+CourierStep(planet,shipment));
                var nextB=CourierCenterPosition(other,other.DistanceTravelled+CourierStep(planet,other));
                double close=Math.Max(0,gap-PhysicalGap(nextA,nextB));
                if(gap>4*GroundCourierRadius(shipment)+2*close)continue;
                // At a fork the same two routes can approach on different branches.
                // Do not steer toward one another just because a nearby edge is shared.
                var right=CourierPathPosition(shipment,shipment.DistanceTravelled,RoadLaneOffset);
                var otherRight=CourierPathPosition(other,other.DistanceTravelled,RoadLaneOffset);
                otherRight=PlanetGrid.SurfaceImage(planet.Width,planet.Height,right,otherRight,out _);
                if (Distance(right.X,right.Y,otherRight.X,otherRight.Y)<separation) continue;
                if(shipment.Course!=null && other.Course!=null)
                {
                    var n=CourierCourse.Normal(planet,a);var m=CourierCourse.Normal(planet,b);
                    var x=CourierCourse.Normal(planet,nextA);var y=CourierCourse.Normal(planet,nextB);
                    var u=new GlobeDirection(x.X-n.X,x.Y-n.Y,x.Z-n.Z);
                    var v=new GlobeDirection(y.X-m.X,y.Y-m.Y,y.Z-m.Z);
                    if(GeodesicGrid.Dot(u,v)<-.5*Math.Sqrt(GeodesicGrid.Dot(u,u)*GeodesicGrid.Dot(v,v)))return true;
                    continue;
                }
                int first=Math.Max(0,(int)Math.Floor(shipment.DistanceTravelled)-1);
                int second=Math.Max(0,(int)Math.Floor(other.DistanceTravelled)-1);
                for(int i=first;i<shipment.Path.Count-1 && i<=shipment.DistanceTravelled+2;i++)
                    for(int j=second;j<other.Path.Count-1 && j<=other.DistanceTravelled+2;j++)
                        if(ReverseEdge(shipment,i,other,j)) return true;
            }
            return false;
        }
        internal static SimPoint YieldPosition(int width,int height,GroundTrafficState traffic)
        {return PlanetGrid.SurfaceLerp(width,height,new SimPoint(traffic.StartX,traffic.StartY),YieldEnd(width,height,traffic),traffic.Progress);}
        private static SimPoint YieldEnd(int width,int height,GroundTrafficState state)
        {
            var end=HexGrid.ToWorld(state.GoalX,state.GoalY);
            return state.YieldFraction<=0 || state.YieldFraction>=1?end:
                PlanetGrid.SurfaceLerp(width,height,new SimPoint(state.StartX,state.StartY),end,state.YieldFraction);
        }
        internal static void SetGroundUnitPosition(UnitState unit,SimPoint world)
        {
            double row=world.Y/HexGrid.RowHeight;int bottom=(int)Math.Floor(row);double t=row-bottom;
            unit.Y=row;unit.X=world.X-((bottom&1)*(1-t)+((bottom+1)&1)*t)*.5;
        }
        private GroundAgent UnitAgent(UnitState unit)
        {return new GroundAgent{Unit=unit,Owner=unit.OwnerId,Radius=GroundUnitRadius(unit.Kind),Position=GroundUnitPosition(unit)};}
        private GroundAgent CourierAgent(PlanetState planet,ShipmentState shipment)
        {var source=planet.Buildings.Find(b=>b.Id==shipment.SourceId);return new GroundAgent{Shipment=shipment,Owner=source==null?planet.OwnerId:BuildingOwner(planet,source),Radius=GroundCourierRadius(shipment),Position=UsesEdgeBerths(shipment)?CourierDisplayPosition(shipment):GroundCourierPosition(shipment)};}
        private IEnumerable<GroundAgent> GroundAgents(PlanetState planet)
        {
            foreach(var unit in planet.Units)if(!unit.Destroyed&&unit.Layer==TargetLayer.Ground)yield return UnitAgent(unit);
            foreach(var shipment in planet.Shipments)if(!GroundCourierDocked(shipment))yield return CourierAgent(planet,shipment);
        }
        private void PrepareGroundSweeps(){if(groundSweepTick!=State.Tick){groundSweepTick=State.Tick;groundSweeps.Clear();}}
        public static double GroundPointSegmentDistance(SimPoint point,SimPoint a,SimPoint b)
        {
            double dx=b.X-a.X,dy=b.Y-a.Y,length=dx*dx+dy*dy;
            double t=length<1e-16?0:Math.Max(0,Math.Min(1,((point.X-a.X)*dx+(point.Y-a.Y)*dy)/length));
            return Distance(point.X,point.Y,a.X+dx*t,a.Y+dy*t);
        }
        private static double GroundSegmentDistance(SimPoint a,SimPoint b,SimPoint c,SimPoint d)
        {
            double abx=b.X-a.X,aby=b.Y-a.Y,cdx=d.X-c.X,cdy=d.Y-c.Y,den=abx*cdy-aby*cdx;
            if(Math.Abs(den)>1e-12)
            {double t=((c.X-a.X)*cdy-(c.Y-a.Y)*cdx)/den,u=((c.X-a.X)*aby-(c.Y-a.Y)*abx)/den;if(t>=0&&t<=1&&u>=0&&u<=1)return 0;}
            return Math.Min(Math.Min(GroundPointSegmentDistance(a,c,d),GroundPointSegmentDistance(b,c,d)),Math.Min(GroundPointSegmentDistance(c,a,b),GroundPointSegmentDistance(d,a,b)));
        }
        // Clip the movement segment against the open interior of a pointy-top hex.
        // Its boundary stays passable, including the edge between two parked tanks.
        private static bool EntersParkedHex(SimPoint from, SimPoint to, SimPoint parked)
        {
            var cell = HexGrid.FromWorld(parked.X, parked.Y);
            var center = HexGrid.ToWorld(cell.X, cell.Y);
            double enter = 0, leave = 1;
            for (int direction = 0; direction < 6; direction++)
            {
                var neighbor = HexGrid.Neighbor(cell.X, cell.Y, direction);
                var adjacent = HexGrid.ToWorld(neighbor.X, neighbor.Y);
                double nx = adjacent.X - center.X, ny = adjacent.Y - center.Y;
                double margin = .5 - GroundTrafficTolerance - ((from.X-center.X)*nx + (from.Y-center.Y)*ny);
                double speed = (to.X-from.X)*nx + (to.Y-from.Y)*ny;
                if (Math.Abs(speed) < 1e-12) { if (margin <= 0) return false; continue; }
                if (speed > 0) leave = Math.Min(leave, margin/speed);
                else enter = Math.Max(enter, margin/speed);
                if (enter >= leave) return false;
            }
            return true;
        }
        private static double PhysicalSweepGap(PlanetState planet,SimPoint a,SimPoint b,SimPoint c,SimPoint d)
        {
            var n=CourierCourse.Normal(planet,a);double radius=PlanetGrid.SurfaceRadius(planet);
            var east=Math.Abs(n.Y)<.9?GeodesicGrid.Unit(n.Z,0,-n.X):GeodesicGrid.Unit(0,n.Z,-n.Y);
            var north=new GlobeDirection(n.Y*east.Z-n.Z*east.Y,n.Z*east.X-n.X*east.Z,n.X*east.Y-n.Y*east.X);
            SimPoint Local(GlobeDirection q)=>new SimPoint(GeodesicGrid.Dot(q,east)*radius,GeodesicGrid.Dot(q,north)*radius);
            var end=CourierCourse.Normal(planet,b);var near=CourierCourse.Normal(planet,c);var far=CourierCourse.Normal(planet,d);
            double distance=Math.Sqrt(n.SquaredDistance(near))*radius;
            if(distance>2+radius*(Math.Sqrt(n.SquaredDistance(end))+Math.Sqrt(near.SquaredDistance(far))))return distance;
            return GroundSegmentDistance(new SimPoint(),Local(end),Local(near),Local(far));
        }

        private static bool EntersOccupiedField(PlanetState p,SimPoint from,SimPoint to,SimPoint parked)
        {
            var grid=GeodesicGrid.ForPlacement(p);
            var a=CourierCourse.Normal(p,from);var b=CourierCourse.Normal(p,to);var n=CourierCourse.Normal(p,parked);
            if(Math.Sqrt(n.SquaredDistance(a))>Math.Sqrt(a.SquaredDistance(b))+2/PlanetGrid.SurfaceRadius(p))return false;
            int id=grid.Nearest(n);var center=grid.Center(id);
            if(grid.Nearest(a)==id && GeodesicGrid.Dot(new GlobeDirection(a.X-n.X,a.Y-n.Y,a.Z-n.Z),new GlobeDirection(b.X-a.X,b.Y-a.Y,b.Z-a.Z))>=0)return false;
            double enter=0,leave=1;
            for(int i=0;i<grid.Degree(id);i++)
            {
                var other=grid.Center(grid.Neighbor(id,i));
                var axis=GeodesicGrid.Unit(center.X-other.X,center.Y-other.Y,center.Z-other.Z);
                double start=GeodesicGrid.Dot(a,axis)-1e-8,end=GeodesicGrid.Dot(b,axis)-1e-8;
                if(start<=0 && end<=0)return false;
                if(start<=0)enter=Math.Max(enter,start/(start-end));
                else if(end<=0)leave=Math.Min(leave,start/(start-end));
                if(enter>=leave)return false;
            }
            return true;
        }

        private static bool BlocksGroundSegment(PlanetState planet,GroundAgent mover,SimPoint destination,GroundAgent other)
        {
            if (mover.Afloat!=other.Afloat || mover.Cargo && other.Cargo) return false;
            if(mover.Unit?.GroundField!=null || other.Unit?.GroundField!=null)
            {
                if(other.Unit!=null && other.Unit.Order==UnitOrder.Hold && !FootSoldier(other.Unit) && other.Traffic?.Yielding!=true)
                {
                    bool entersCell=EntersOccupiedField(planet,mover.Position,destination,other.Position);
                    if(entersCell || !mover.Cargo)return entersCell;
                }
                return PhysicalSweepGap(planet,mover.Position,destination,other.Position,other.Position)<
                    mover.Radius+other.Radius-GroundTrafficTolerance;
            }
            var occupied=PlanetGrid.SurfaceImage(planet.Width,planet.Height,mover.Position,other.Position,out _);
            double distance=GroundPointSegmentDistance(occupied,mover.Position,destination);
            if (distance < mover.Radius+other.Radius-GroundTrafficTolerance) return true;
            // Even an off-centre parked unit is at most two hex radii from any point in its cell.
            if (distance > 2*HexGrid.Radius || mover.Unit==null || other.Unit==null) return false;
            if(FootSoldier(mover.Unit) && FootSoldier(other.Unit))return false;
            return other.Unit.Order==UnitOrder.Hold && !other.Unit.RecenterToCell &&
                (other.Traffic==null || !other.Traffic.Yielding) && EntersParkedHex(mover.Position,destination,occupied);
        }
        private GroundAgent GroundBlocker(PlanetState planet,GroundAgent mover,SimPoint destination,bool knownOnly=false)
        {
            GroundAgent result=null;
            foreach(var other in GroundAgents(planet))
            {
                if(other.Id==mover.Id)continue;
                if(knownOnly&&other.Owner!=mover.Owner&&!IsCellVisible(planet,mover.Owner,other.Position.X,other.Position.Y/HexGrid.RowHeight))continue;
                if (!BlocksGroundSegment(planet,mover,destination,other)) continue;
                if(result==null||other.Id<result.Id)result=other;
            }
            return result;
        }
        private bool GroundMoveFree(PlanetState planet,GroundAgent mover,SimPoint destination,out GroundAgent blocker)
        {
            var local=PlanetGrid.SurfaceImage(planet.Width,planet.Height,mover.Position,destination,out _);
            PrepareGroundSweeps();blocker=GroundBlocker(planet,mover,local);
            if(blocker!=null)return false;
            if(FootSoldier(mover.Unit))
            {
                var grid=mover.Unit.GroundField.HasValue?GeodesicGrid.ForPlacement(planet):null;
                int Cell(SimPoint point)
                {
                    if(grid!=null)return grid.Nearest(CourierCourse.Normal(planet,point));
                    var cell=HexGrid.FromWorld(point.X,point.Y);
                    return cell.Y*planet.Width+cell.X;
                }
                int destinationCell=Cell(destination);
                if(Cell(mover.Position)!=destinationCell)
                {
                    int count=0;
                    foreach(var other in planet.Units)
                    {
                        if(other==mover.Unit || other.Destroyed || other.Layer!=TargetLayer.Ground || !FootSoldier(other))continue;
                        if(Cell(GroundUnitPosition(other))==destinationCell && ++count>=3)return false;
                    }
                }
            }
            destination=local;
            // Give a committed cooperative maneuver its complete remaining corridor. Without this,
            // another actor can enter halfway through and two individually safe maneuvers deadlock.
            foreach(var other in GroundAgents(planet))
                if(mover.Afloat==other.Afloat && !(mover.Cargo&&other.Cargo)&&other.Id!=mover.Id&&other.Traffic!=null&&other.Traffic.Yielding&&other.Traffic.Progress<1)
                {
                    var position=PlanetGrid.SurfaceImage(planet.Width,planet.Height,mover.Position,other.Position,out _);
                    var finish=PlanetGrid.SurfaceImage(planet.Width,planet.Height,position,YieldEnd(planet.Width,planet.Height,other.Traffic),out _);
                    double limit=mover.Radius+other.Radius-GroundTrafficTolerance;
                    bool physical=mover.Unit?.GroundField!=null || other.Unit?.GroundField!=null;
                    double Gap(SimPoint a,SimPoint b,SimPoint c,SimPoint d)=>physical?
                        PhysicalSweepGap(planet,a,b,c,d):GroundSegmentDistance(a,b,c,d);
                    double corridorDistance=Gap(mover.Position,destination,position,finish);
                    if(corridorDistance<limit)
                    {
                        double initial=Gap(mover.Position,mover.Position,position,finish);
                        // A route repair may inherit intersecting intentions. Permit a physical
                        // escape out of that corridor, never a move deeper into the reserved path.
                        bool leavesCorridor=Gap(destination,destination,position,finish)>initial+GroundTrafficTolerance;
                        bool opensAhead=Gap(destination,destination,position,position)>Gap(mover.Position,mover.Position,position,position)+GroundTrafficTolerance;
                        // Backing into a dock ahead of an approaching helper follows the same
                        // corridor, but opens space rather than entering the helper's body.
                        // Physical bodies and accepted tick sweeps still remain mandatory.
                        if(initial<limit&&(opensAhead||corridorDistance+GroundTrafficTolerance>=initial&&leavesCorridor))continue;
                        blocker=other;return false;
                    }
                }
            foreach(var sweep in groundSweeps)
            {
                if(mover.Afloat!=sweep.Afloat || mover.Cargo&&sweep.Cargo || sweep.Planet!=planet.Id || sweep.Id==mover.Id)continue;
                var a=PlanetGrid.SurfaceImage(planet.Width,planet.Height,mover.Position,sweep.From,out _);
                var b=PlanetGrid.SurfaceImage(planet.Width,planet.Height,a,sweep.To,out _);
                double gap=sweep.UsesFields || mover.Unit?.GroundField!=null?
                    PhysicalSweepGap(planet,mover.Position,destination,sweep.From,sweep.To):GroundSegmentDistance(mover.Position,destination,a,b);
                if(gap<mover.Radius+sweep.Radius-GroundTrafficTolerance)return false;
            }
            return true;
        }
        private void RecordGroundMove(PlanetState planet,GroundAgent mover,SimPoint destination)
        {
            PrepareGroundSweeps();groundSweeps.Add(new GroundSweep{UsesFields=mover.Unit?.GroundField!=null,Cargo=mover.Cargo,Afloat=mover.Afloat,Planet=planet.Id,Id=mover.Id,Radius=mover.Radius,From=mover.Position,To=destination});
            if(mover.Traffic!=null)mover.Traffic.WaitTicks=0;
            if(!mover.Afloat && (mover.Cargo || mover.Unit!=null && FieldVehicle(mover.Unit)))
                GroundScenery.RollThrough(planet,mover.Position,destination,mover.Radius,mover.Unit!=null && GroundScenery.CanCrushTrees(mover.Unit.Kind));
        }
        public bool GroundCellAvailable(PlanetState planet,int faction,UnitKind kind,int x,int y,long except=0)
        {
            if(!CanTraverse(planet,faction,kind,x,y,except))return false;
            var at=HexGrid.ToWorld(x,y);var probe=new GroundAgent{Unit=new UnitState{Id=except,OwnerId=faction,Kind=kind},Owner=faction,Radius=GroundUnitRadius(kind),Position=at};
            GroundAgent blocked;return GroundMoveFree(planet,probe,at,out blocked)&&YieldDestinationFree(planet,probe,at);
        }
        private bool YieldDestinationFree(PlanetState planet,GroundAgent mover,SimPoint target)
        {
            if(mover.Unit?.GroundField!=null || mover.Shipment?.Course?.EdgeBerths==true)
            {
                var grid=GeodesicGrid.ForPlacement(planet);
                int field=grid.Nearest(CourierCourse.Normal(planet,target));
                foreach(var unit in planet.Units)
                    if(unit!=mover.Unit && !unit.Destroyed && unit.OwnerId==mover.Owner && unit.GroundField==field)return false;
            }
            // Several couriers may use the interior of their actual endpoint depot. Its entrance
            // remains protected by physical sweeps; an intended later arrival must not prevent
            // a vehicle already at that entrance from backing fully inside to clear the way.
            if(mover.Shipment!=null&&planet.Buildings.Exists(b=>b.Built&&(b.Id==mover.Shipment.SourceId||b.Id==mover.Shipment.TargetId)&&Distance(target.X,target.Y,HexGrid.ToWorld(b.X,b.Y).X,HexGrid.ToWorld(b.X,b.Y).Y)<GroundTrafficTolerance))return true;
            foreach(var other in GroundAgents(planet))
                if(mover.Afloat==other.Afloat && !(mover.Cargo&&other.Cargo)&&other.Id!=mover.Id&&other.Traffic!=null&&other.Traffic.Yielding)
                {var goal=YieldEnd(planet.Width,planet.Height,other.Traffic);if(Distance(target.X,target.Y,goal.X,goal.Y)<mover.Radius+other.Radius-GroundTrafficTolerance)return false;}
            return true;
        }
        private bool GroundKnownCellFree(PlanetState planet,UnitState unit,int x,int y)
        {
            var probe=UnitAgent(unit);probe.Position=HexGrid.ToWorld(x,y);
            foreach(var other in GroundAgents(planet))
            {
                if(other.Id==unit.Id || other.Afloat!=probe.Afloat)continue;
                if(other.Owner!=unit.OwnerId && (other.Unit!=null?!CanSeeEntity(planet,unit.OwnerId,other.Id):!IsCellVisible(planet,unit.OwnerId,HexGrid.FromWorld(other.Position.X,other.Position.Y).X,HexGrid.FromWorld(other.Position.X,other.Position.Y).Y)))continue;
                var occupied=HexGrid.FromWorld(other.Position.X,other.Position.Y);
                if(occupied.X==x&&occupied.Y==y)return false;
            }
            return true;
        }
        private bool LandingBlocksGround(PlanetState planet,int x,int y)
        {
            return State.Ships.Exists(s=>!s.Destroyed&&!s.Consumed&&s.TargetPlanetId==planet.Id&&s.TransportPhase!=TransportPhase.Space&&
                HexGrid.Steps(x,y,s.LandingX,s.LandingY)<=(s.TransportPhase==TransportPhase.Landed?0:1));
        }
        private bool YieldCellLegal(PlanetState planet,GroundAgent agent,int x,int y)
        {
            if(agent.Unit!=null)return CanTraverse(planet,agent.Owner,agent.Unit.Kind,x,y,agent.Id);
            bool rejoining=agent.Traffic!=null&&agent.Traffic.Yielding&&agent.Traffic.YieldForId==agent.Id;
            return (CargoCellOpen(planet,x,y) || Inside(planet,x,y)&&!PlanetEnvironment.BlocksGround(planet.Terrain[y*planet.Width+x])&&!planet.Buildings.Exists(b=>!b.Destroyed&&b.X==x&&b.Y==y&&!((b.Built||rejoining)&&(b.Id==agent.Shipment.SourceId||b.Id==agent.Shipment.TargetId||b.Id==agent.Shipment.HomeId))))&&!LandingBlocksGround(planet,x,y);
        }
        private bool CourierYieldReachable(PlanetState planet,GroundAgent agent,GridCell cell)
        {
            if(agent.Shipment==null)return true;
            var shipment=agent.Shipment;
            var target=planet.Buildings.Find(b=>b.Id==CourierDestination(shipment));
            return FindPath(planet,new BuildingState{X=cell.X,Y=cell.Y},target)!=null;
        }
        private bool YieldSegmentLegal(PlanetState planet,GroundAgent agent,SimPoint to)
        {
            if(agent.Shipment?.Course?.EdgeBerths==true)
                return CourierLegClear(planet,CargoTopology(planet),agent.Position,to,null,null);
            if(agent.Unit!=null && LandFieldUnit(agent.Unit) && HasPlacedDefenses(planet))
                return VehicleLegClear(planet,CargoTopology(planet),agent.Unit,CourierCourse.Normal(planet,agent.Position),CourierCourse.Normal(planet,to));
            var local=PlanetGrid.SurfaceImage(planet.Width,planet.Height,agent.Position,to,out _);
            int samples=Math.Max(1,(int)Math.Ceiling(Distance(agent.Position.X,agent.Position.Y,local.X,local.Y)/.15));
            var start=HexGrid.FromWorld(agent.Position.X,agent.Position.Y);
            for(int i=1;i<=samples;i++)
            {var point=PlanetGrid.SurfaceLerp(planet,agent.Position,to,i/(double)samples);var cell=HexGrid.FromWorld(point.X,point.Y);if(cell.X==start.X&&cell.Y==start.Y)continue;if(!GateEdgeOpen(planet,start,cell,agent.Afloat) || !YieldCellLegal(planet,agent,cell.X,cell.Y))return false;start=cell;}
            return true;
        }
        private bool StartYield(PlanetState planet,GroundAgent requester,GroundAgent blocker,HashSet<long> visited,int depth)
        {
            // Working machinery is a stationary worksite, never a cooperative passing vehicle.
            if(blocker.Shipment!=null&&blocker.Shipment.Phase==ShipmentPhase.Building)return false;
            if(blocker.Unit!=null && (blocker.Unit.ServiceBay!=0 || blocker.Unit.DepartureBuilding!=0))return false;
            if(blocker.Owner!=requester.Owner||depth>planet.Units.Count+planet.Shipments.Count||!visited.Add(blocker.Id))return false;
            // An already parked helper may still obstruct a turning route. Move it onward legally
            // instead of waiting forever for the requester to pass through its occupied position.
            if(blocker.Traffic!=null&&blocker.Traffic.Yielding&&blocker.Traffic.Progress<1)
            {
                var finish=YieldEnd(planet.Width,planet.Height,blocker.Traffic);GroundAgent pending;
                if(YieldSegmentLegal(planet,blocker,finish)&&GroundMoveFree(planet,blocker,finish,out pending))return true;
                // A restored or rerouted maneuver may already have a dependency. Replan from its
                // actual position, preserving the underlying command, instead of claiming progress.
            }
            var center=HexGrid.FromWorld(blocker.Position.X,blocker.Position.Y);var candidates=new List<GridCell>();
            if(blocker.Shipment!=null&&planet.Buildings.Exists(b=>(b.Id==blocker.Shipment.SourceId||b.Id==blocker.Shipment.TargetId)&&b.Built&&b.X==center.X&&b.Y==center.Y)&&Distance(blocker.Position.X,blocker.Position.Y,HexGrid.ToWorld(center.X,center.Y).X,HexGrid.ToWorld(center.X,center.Y).Y)>GroundTrafficTolerance)candidates.Add(center);
            bool fieldVehicle=blocker.Unit?.GroundField!=null && LandFieldUnit(blocker.Unit) && HasPlacedDefenses(planet);
            for(int direction=0;direction<6;direction++)
            {
                var next=PlanetGrid.Neighbor(planet,center.X,center.Y,direction);
                if(fieldVehicle || YieldCellLegal(planet,blocker,next.X,next.Y) && CourierYieldReachable(planet,blocker,next))candidates.Add(next);
            }
            if(blocker.Radius+requester.Radius>1)
                for(int y=center.Y-2;y<=center.Y+2;y++)for(int x=center.X-2;x<=center.X+2;x++)
                    if(HexGrid.Steps(center.X,center.Y,x,y)==2&&YieldCellLegal(planet,blocker,x,y)&&CourierYieldReachable(planet,blocker,new GridCell(x,y)))candidates.Add(new GridCell(x,y));
            candidates.Sort((a,b)=>
            {
                var aw=HexGrid.ToWorld(a.X,a.Y);var bw=HexGrid.ToWorld(b.X,b.Y);
                double dx=blocker.Position.X-requester.Position.X,dy=blocker.Position.Y-requester.Position.Y;
                double da=Math.Abs((aw.X-blocker.Position.X)*dy-(aw.Y-blocker.Position.Y)*dx)*3+Distance(aw.X,aw.Y,requester.Position.X,requester.Position.Y)*.2;
                double db=Math.Abs((bw.X-blocker.Position.X)*dy-(bw.Y-blocker.Position.Y)*dx)*3+Distance(bw.X,bw.Y,requester.Position.X,requester.Position.Y)*.2;
                int comparison=db.CompareTo(da);return comparison!=0?comparison:(a.Y*planet.Width+a.X).CompareTo(b.Y*planet.Width+b.X);
            });
            foreach(var cell in candidates)
            {
                var target=HexGrid.ToWorld(cell.X,cell.Y);
                double fraction=1;
                if(blocker.Unit!=null)
                {
                    var from=blocker.Position;
                    var toward=PlanetGrid.SurfaceImage(planet.Width,planet.Height,from,requester.Position,out _);
                    var end=PlanetGrid.SurfaceImage(planet.Width,planet.Height,from,target,out _);
                    double dx=toward.X-from.X,dy=toward.Y-from.Y;
                    double range=Math.Max(.0001,Math.Sqrt(dx*dx+dy*dy));
                    double sideways=Math.Abs((end.X-from.X)*dy-(end.Y-from.Y)*dx)/range;
                    if(fieldVehicle)
                    {
                        // The normal to the approach plane measures lateral clearance in world units.
                        var n=CourierCourse.Normal(planet,from);var q=CourierCourse.Normal(planet,requester.Position);
                        var side=new GlobeDirection(n.Y*q.Z-n.Z*q.Y,n.Z*q.X-n.X*q.Z,n.X*q.Y-n.Y*q.X);
                        double norm=Math.Sqrt(GeodesicGrid.Dot(side,side));
                        sideways=norm<1e-10?CourierCourse.Distance(planet,from,target):
                            Math.Abs(GeodesicGrid.Dot(CourierCourse.Normal(planet,target),side))*PlanetGrid.SurfaceRadius(planet)/norm;
                    }
                    fraction=Math.Min(1,(requester.Radius+blocker.Radius+.045)/Math.Max(.0001,sideways));
                    target=PlanetGrid.SurfaceLerp(planet,from,target,fraction);
                }
                if(!YieldSegmentLegal(planet,blocker,target))continue;
                GroundAgent obstruction;
                if(YieldDestinationFree(planet,blocker,target)&&GroundMoveFree(planet,blocker,target,out obstruction))
                {
                    var state=blocker.Traffic??new GroundTrafficState();blocker.Traffic=state;
                    state.Yielding=true;state.Docked=false;state.YieldForId=requester.Id;state.YieldSinceTick=State.Tick;
                    state.RequestX=requester.Position.X;state.RequestY=requester.Position.Y;
                    state.YieldFraction=fraction;state.StartX=blocker.Position.X;state.StartY=blocker.Position.Y;state.GoalX=cell.X;state.GoalY=cell.Y;state.Progress=0;return true;
                }
            }
            foreach(var cell in candidates)
            {
                var target=HexGrid.ToWorld(cell.X,cell.Y);if(!YieldSegmentLegal(planet,blocker,target))continue;
                var obstruction=GroundBlocker(planet,blocker,target);
                if(obstruction!=null&&obstruction.Id!=requester.Id&&StartYield(planet,requester,obstruction,visited,depth+1))return true;
            }
            return false;
        }
        private void GroundWait(PlanetState planet,GroundAgent mover,GroundAgent blocker)
        {
            if(mover.Traffic==null)mover.Traffic=new GroundTrafficState();mover.Traffic.WaitTicks=Math.Min(int.MaxValue-1,mover.Traffic.WaitTicks)+1;
            if(blocker==null||blocker.Owner!=mover.Owner||mover.Traffic.Yielding)return;
            bool moving=GroundIntendsTravel(planet,blocker);
            int blockerWait=blocker.Traffic==null?0:blocker.Traffic.WaitTicks;
            if(moving&&blockerWait<8)
            {
                // A repair/resupply/attack order can be stationary for a long time. Count actual
                // blocked requests, while every successful movement resets this counter.
                if(blocker.Traffic==null)blocker.Traffic=new GroundTrafficState();blocker.Traffic.WaitTicks=blockerWait+1;return;
            }
            // Keep precedence stable throughout an encounter. Successful motion resets wait
            // counters; comparing those counters reverses precedence and creates a livelock.
            if(moving&&blocker.Id<mover.Id)
            {
                if(!StartYield(planet,blocker,mover,new HashSet<long>{blocker.Id},0))
                    StartYield(planet,mover,blocker,new HashSet<long>{mover.Id},0);
                return;
            }
            if(!StartYield(planet,mover,blocker,new HashSet<long>{mover.Id},0))
                // In a narrow approach the blocker may need the requester to back up before it
                // has turning clearance. Priority cannot manufacture that space: retreat legally.
                StartYield(planet,blocker,mover,new HashSet<long>{blocker.Id},0);
        }
        private bool TickGroundYield(PlanetState planet,GroundAgent agent)
        {
            var traffic=agent.Traffic;if(traffic==null||!traffic.Yielding)return false;
            if(traffic.Progress<1)
            {
                var start=new SimPoint(traffic.StartX,traffic.StartY);
                var finish=YieldEnd(planet.Width,planet.Height,traffic);
                var local=PlanetGrid.SurfaceImage(planet.Width,planet.Height,start,finish,out _);
                double length=agent.Unit?.GroundField!=null || agent.Shipment?.Course?.EdgeBerths==true?
                    CourierCourse.Distance(planet,start,finish):Distance(start.X,start.Y,local.X,local.Y);
                double speed=agent.Unit!=null?Definitions.GroundSpeed(agent.Unit):Definitions.CourierSpeed;
                double progress=Math.Min(1,traffic.Progress+speed*Definitions.TickSeconds/Math.Max(.001,length));
                var next=PlanetGrid.SurfaceLerp(planet,start,finish,progress);GroundAgent blocker;
                if(!YieldSegmentLegal(planet,agent,next))
                {StartYield(planet,agent,agent,new HashSet<long>(),0);return true;}
                if(!GroundMoveFree(planet,agent,next,out blocker))
                {if(blocker!=null&&blocker.Owner==agent.Owner)StartYield(planet,agent,blocker,new HashSet<long>{agent.Id},0);return true;}
                if(agent.Shipment!=null && !agent.Shipment.Airborne && agent.Shipment.Path.Count>1)
                {
                    var route=agent.Shipment.Path;
                    int i=Math.Min((int)agent.Shipment.DistanceTravelled,route.Count-2);
                    var strip=new TrailStroke{A=start,Middle=PlanetGrid.SurfaceLerp(planet,start,finish,.5),B=finish};
                    WearStroke(planet,route[i],route[i+1],strip,traffic.Progress,progress,(progress-traffic.Progress)*length,traffic.Progress<.5 && progress>=.5);
                }
                RecordGroundMove(planet,agent,next);traffic.Progress=progress;
                if(agent.Unit!=null){SetGroundUnitPosition(agent.Unit,next);agent.Unit.Status="Macht eigener Einheit Platz";}
                else if(progress>=1&&planet.Buildings.Exists(b=>(b.Id==agent.Shipment.SourceId||b.Id==agent.Shipment.TargetId||b.Id==agent.Shipment.HomeId)&&b.Built&&b.X==traffic.GoalX&&b.Y==traffic.GoalY))traffic.Docked=true;
                return true;
            }
            if(State.Tick-traffic.YieldSinceTick<12)return true;
            var requester=FindGroundAgent(planet,traffic.YieldForId);
            // A requester may be backing up specifically to give this parked helper turning
            // clearance. Reconsider that turn while the clearance opens; otherwise both
            // resume their original routes and repeat the identical blocked encounter.
            if(agent.Shipment!=null&&!traffic.Docked&&requester!=null&&requester.Traffic!=null&&requester.Traffic.Yielding&&
                requester.Traffic.YieldForId==agent.Id&&requester.Traffic.Progress<1&&
                StartYield(planet,requester,agent,new HashSet<long>{requester.Id},0))return true;
            if(requester!=null&&!(agent.Cargo&&requester.Cargo)&&requester.Id!=agent.Id&&GroundIntendsTravel(planet,requester))
            {
                double dx=traffic.StartX-traffic.RequestX,dy=traffic.StartY-traffic.RequestY,length=Math.Sqrt(dx*dx+dy*dy);
                double travel=length<GroundTrafficTolerance?double.MaxValue:((requester.Position.X-traffic.RequestX)*dx+(requester.Position.Y-traffic.RequestY)*dy)/length;
                bool passed=travel>=length+agent.Radius+requester.Radius||Distance(requester.Position.X,requester.Position.Y,traffic.RequestX,traffic.RequestY)>3;
                // Keep the passing bay until the requested actor has actually passed. Returning
                // after a fixed delay makes opposing couriers endlessly meet at the same junction.
                // A parked helper can still be requested to move farther by StartYield above.
                // An interior dock has already opened the physical corridor. Its helper
                // must stay inside while the outside requester resumes; breaking a logical
                // cycle here would send both vehicles straight back into the same encounter.
                // In a formation the requester may have stopped at a third vehicle.
                // Recheck the live route once the bay has been held for four seconds.
                bool reconsider=!traffic.Docked && (agent.Unit?.GroundField!=null || agent.Shipment?.Course?.EdgeBerths==true) &&
                    State.Tick-traffic.YieldSinceTick>=80;
                if(!passed && !reconsider && (traffic.Docked||!GroundYieldCycleLeader(planet,agent)))return true;
            }
            if(agent.Unit!=null)
            {
                agent.Unit.Path.Clear();agent.Unit.PathDistance=0;
                var unit=agent.Unit;
                if(unit.GroundField.HasValue)
                {
                    fieldRequests.Remove(unit.Id);unit.FieldCourse=null;unit.FieldRetryTick=0;
                }
                var assigned=new GridCell(unit.GoalX,unit.GoalY);
                if(unit.GroundField.HasValue && unit.Order==UnitOrder.Hold)unit.Order=UnitOrder.Move;
                if(unit.Order==UnitOrder.Hold && (HexGrid.FromWorld(traffic.StartX,traffic.StartY).Equals(assigned) ||
                    !planet.Units.Exists(other=>other!=unit && !other.Destroyed && other.GoalX==assigned.X && other.GoalY==assigned.Y)))
                {
                    bool standFree=GroundKnownCellFree(planet,unit,assigned.X,assigned.Y);
                    // A formation vehicle may already have yielded to a second vehicle crossing its saved stand.
                    bool passingVehicle=!standFree && !FootSoldier(unit) && planet.Units.Exists(other=>
                        other.OwnerId==unit.OwnerId && !other.Destroyed && other.Order==UnitOrder.Move &&
                        other.Traffic!=null && other.Traffic.Yielding && HexGrid.CellAt(other.X,other.Y).Equals(assigned) &&
                        (other.GoalX!=assigned.X || other.GoalY!=assigned.Y));
                    if(standFree || passingVehicle)unit.Order=UnitOrder.Move;
                }
                if(unit.Order==UnitOrder.Hold && unit.InfantrySlot>0)unit.Order=UnitOrder.Move;
                agent.Unit.Status="Setzt ursprünglichen Auftrag fort";
            }
            else
            {
                var shipment=agent.Shipment;
                var destination=planet.Buildings.Find(b=>b.Id==CourierDestination(shipment));
                if(UsesEdgeBerths(shipment))
                {
                    if(destination!=null && !ResumeGroundTrip(planet,shipment,destination,agent.Position,IsConstructionVehicle(shipment) && destination.Id==shipment.TargetId))
                        HandleBlockedTrip(planet,shipment,destination);
                    return true;
                }
                var path=FindPath(planet,new BuildingState{X=traffic.GoalX,Y=traffic.GoalY},destination);if(path==null)return true;
                shipment.Path=path;shipment.DistanceTravelled=0;
                shipment.PassingOffset=0;shipment.RoadEntryCentered=!traffic.Docked;
                if(shipment.Phase==ShipmentPhase.Building)shipment.Phase=ShipmentPhase.BuilderOutbound;
            }
            traffic.Yielding=false;traffic.YieldForId=0;traffic.Progress=0;return true;
        }
        private GroundAgent FindGroundAgent(PlanetState planet,long id)
        {foreach(var agent in GroundAgents(planet))if(agent.Id==id)return agent;return null;}
        private bool GroundIntendsTravel(PlanetState planet,GroundAgent agent)
        {
            if(agent.Traffic!=null&&agent.Traffic.Yielding&&agent.Traffic.Progress<1)return true;
            if(agent.Unit==null)return agent.Shipment.Phase!=ShipmentPhase.Building;
            var unit=agent.Unit;var definition=Definitions.Get(unit.Kind);
            if(unit.Order==UnitOrder.Hold)return false;
            if(unit.Order==UnitOrder.Move||unit.Order==UnitOrder.Retreat)return true;
            if(unit.Order==UnitOrder.Bombard)return HexGrid.Distance(unit.X,unit.Y,unit.GoalX,unit.GoalY)>definition.Range;
            double x,y;int owner;TargetLayer layer;
            if(!Target(planet,unit.TargetId,out x,out y,out owner,out layer))return false;
            if(unit.Order==UnitOrder.Attack)
                return CanSeeEntity(planet,unit.OwnerId,unit.TargetId)&&(PlanetGrid.Distance(planet,unit.X,unit.Y,x,y)>definition.Range||!definition.Indirect&&!HasLineOfSight(planet,unit.X,unit.Y,x,y));
            var target=planet.Units.Find(u=>u.Id==unit.TargetId&&!u.Destroyed);
            double range=target==null?1.1:Math.Max(1.1,GroundUnitRadius(unit.Kind)+GroundUnitRadius(target.Kind)+.15);
            return PlanetGrid.Distance(planet,unit.X,unit.Y,x,y)>range;
        }
        private bool GroundYieldCycleLeader(PlanetState planet,GroundAgent start)
        {
            var visited=new HashSet<long>();long minimum=start.Id;var current=start;
            while(current!=null&&current.Traffic!=null&&current.Traffic.Yielding&&visited.Add(current.Id))
            {
                minimum=Math.Min(minimum,current.Id);long next=current.Traffic.YieldForId;
                if(next==start.Id)return start.Id==minimum;
                current=FindGroundAgent(planet,next);
            }
            return false;
        }
        private bool VehicleFacing(PlanetState p,UnitState unit,SimPoint from,SimPoint to)
        {
            if(!FieldVehicle(unit) || PlanetEnvironment.Airborne(p) || GroundSteering.Face(ref unit.Steering,p,from,to,State.Tick+1))return true;
            unit.Status="Richtet Fahrwerk aus";return false;
        }
        private bool MoveGroundTraffic(PlanetState planet,UnitState unit,SimPoint destination)
        {
            var agent=UnitAgent(unit);GroundAgent blocker;
            if(!GroundMoveFree(planet,agent,destination,out blocker))
            {
                var cell=HexGrid.CellAt(unit.X,unit.Y);
                double offset=HexGrid.Distance(unit.X,unit.Y,cell.X,cell.Y);
                GroundAgent retreatBlocker;
                if(offset<.000001||GroundMoveFree(planet,agent,HexGrid.ToWorld(cell.X,cell.Y),out retreatBlocker))
                {
                    bool adjacent=unit.Order!=UnitOrder.Move&&unit.Order!=UnitOrder.Retreat;
                    var detour=GroundPath(planet,unit,unit.GoalX,unit.GoalY,adjacent,true,false);
                    if(detour!=null&&detour.Count>1)
                    {unit.Path=offset<.000001?StraightenGroundPath(planet,unit,detour):new List<GridCell>();unit.DirectPath=true;unit.RoundedPath=true;unit.SurfacePath=true;unit.PathDistance=0;unit.Status="Umfährt belegten Weg";return false;}
                }
                GroundWait(planet,agent,blocker);unit.Status="Wartet auf freien Weg";return false;
            }
            if(!VehicleFacing(planet,unit,agent.Position,destination))return false;
            RecordGroundMove(planet,agent,destination);return true;
        }
    }
}
