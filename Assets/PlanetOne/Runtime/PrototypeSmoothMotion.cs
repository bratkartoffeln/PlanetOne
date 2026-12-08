using System;
using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private static Vector3 RoadBend(Vector3 entry,Vector3 center,Vector3 exit,float t)
        {float u=1-t;return u*u*entry+2*u*t*center+t*t*exit;}
        private Transform BuildCurvedRoad(int x,int y,PlanetState planet)
        {
            var root=new GameObject("Straße · gerundete Verbindung").transform;root.SetParent(surfaceRoot,false);
            var vertices=new List<Vector3>();var indices=new List<int>();var directions=new List<Vector3>();
            Vector3 center=SurfacePosition(x,0,y);
            for(int i=0;i<6;i++)
            {
                var next=PlanetGrid.Neighbor(planet,x,y,i);
                var local=HexGrid.Neighbor(x,y,i);
                if(planet.Roads[next.Y*planet.Width+next.X] || planet.Buildings.Exists(b=>b.X==next.X && b.Y==next.Y && (GameSimulation.BuildingOwner(planet,b)==PlayerFactionId || simulation.IsCellVisible(planet,PlayerFactionId,b.X,b.Y))))
                    directions.Add(Vector3.Lerp(center,SurfacePosition(local.X,0,local.Y),.51f));
            }
            if(directions.Count==0){directions.Add(center-Vector3.right*.18f);directions.Add(center+Vector3.right*.18f);}
            if(directions.Count==1)AddCurvedRibbon(vertices,indices,directions[0],center,center,(float)GameSimulation.RoadHalfWidth);
            else for(int a=0;a<directions.Count;a++)for(int b=a+1;b<directions.Count;b++)AddCurvedRibbon(vertices,indices,directions[a],center,directions[b],(float)GameSimulation.RoadHalfWidth);
            var mesh=new Mesh{name="Runde Straßenkurven"};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            MeshPart("Fahrbahn",root,mesh,Vector3.zero,Vector3.one,new Color(.27f,.25f,.22f));root.gameObject.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;
            return root;
        }
        private void AddCurvedRibbon(List<Vector3> vertices,List<int> indices,Vector3 a,Vector3 center,Vector3 b,float width,float clearance=.045f)
        {
            int first=vertices.Count;const int segments=18;
            for(int i=0;i<=segments;i++)
            {
                float t=i/(float)segments;Vector3 point=RoadBend(a,center,b,t);
                Vector3 tangent=2*((1-t)*(center-a)+t*(b-center));if(tangent.sqrMagnitude<.00001f)tangent=b-a;
                AddRibbonSection(vertices,indices,point,tangent,width,clearance,first,i,segments);
            }
        }
        private void AddRibbonSection(List<Vector3> vertices,List<int> indices,Vector3 point,Vector3 tangent,
            float width,float clearance,int first,int index,int segments)
        {
            var side=Vector3.Cross(Vector3.up,tangent.normalized)*width;
            Vector3 left=point-side,right=point+side;
            left.y=ReliefHeight(left.x,left.z)+clearance;right.y=ReliefHeight(right.x,right.z)+clearance;
            vertices.Add(left);vertices.Add(right);
            if(index<segments){int n=first+index*2;indices.AddRange(new[]{n,n+2,n+1,n+1,n+2,n+3});}
        }
        private Transform BuildPreviewRoadMesh(int x,int y){return BuildCurvedRoad(x,y,simulation.FindPlanet(openPlanetId));}
        private void SetServicePoints(Transform building,ColonyActivity activity)
        {
            // Door geometry is rigid even where the atlas stretches. Project its
            // physical threshold back onto the same triangle mesh as the wheels.
            var door=activity.FreightDoor;
            Vector3 loading=door==null?building.position+Vector3.back*.22f:
                door.transform.position+door.transform.forward*(door.FacingSide*.13f);
            var frame=building.GetComponent<ColonyModelAnchor>().Frame;
            SimPoint Contact(Vector3 at)
            {
                at.y=building.position.y;
                Vector3 normal=frame.MultiplyPoint3x4(at).normalized;
                var ray=new Ray(normal*(maximumSurfaceRadius+8),-normal);
                if(SurfaceHit(ray,out var hit))return new SimPoint(hit.textureCoord.x,hit.textureCoord.y);
                return new SimPoint(at.x,at.z);
            }
            activity.LoadingPoint=Contact(loading);
            // The material stacks stand on the south side of the scaffold. Keep the
            // crane at the end of that row, including the first frame after completion.
            activity.WorkPoint=Contact(building.TransformPoint(new Vector3(.30f,0,-.34f)));
        }

        internal Vector3 ShipmentRoadPosition(ShipmentState shipment)
        {
            return ShipmentRoadPosition(shipment,shipment.DistanceTravelled,GameSimulation.CourierDisplayPosition(shipment),
                shipment.Traffic==null || !shipment.Traffic.Yielding);
        }

        private Vector3 ShipmentRoadPosition(ShipmentState shipment,double distance,SimPoint point,bool approachDock)
        {
            int last=shipment.Path.Count-1;
            if(last>=0 && surfacePlanet!=null && approachDock && !GameSimulation.UsesEdgeBerths(shipment))
            {
                double d=distance;
                bool start=d<=last*.5;
                float remaining=(float)Math.Max(0,start?d:last-d);
                float approach=last==1?.5f:.85f;
                if(remaining<approach && !(start && shipment.RoadEntryCentered))
                {
                    var cell=shipment.Path[start?0:last];
                    var b=GameSimulation.CourierEndpoint(surfacePlanet,shipment,start);
                    if(b!=null && buildingViews.TryGetValue(b.Id,out var model))
                    {
                        var rig=model.GetComponent<ColonyActivity>();
                        var dock=GameSimulation.IsConstructionVehicle(shipment) && b.Id==shipment.TargetId
                            ?rig.WorkPoint:rig.LoadingPoint;
                        var neighbor=shipment.Path[last==0?0:start?1:last-1];
                        point=DrawnApproach(b,cell,neighbor,point,dock,remaining/approach,GameSimulation.UsesFreeCourse(shipment),GameSimulation.IsConstructionVehicle(shipment) && b.Id==shipment.TargetId);
                    }
                }
            }
            var pos=new Vector3((float)point.X,0,(float)point.Y);
            pos.y=ReliefHeight(pos.x,pos.z)+(AtmosphereSurface?.55f:.055f);
            return pos;
        }

        private SimPoint DrawnApproach(BuildingState building,GridCell cell,GridCell neighbor,SimPoint route,SimPoint dock,float distance,bool freeCourse=false,bool work=false)
        {
            if(distance>=1)return route;
            if(freeCourse)
            {
                var expected=SurfaceSite.DockPoint(surfacePlanet,building,work);
                var door=PlanetGrid.SurfaceImage(surfacePlanet.Width,surfacePlanet.Height,expected,dock,out _);
                float blend=1-Mathf.SmoothStep(0,1,distance);
                return PlanetGrid.CanonicalPoint(surfacePlanet.Width,surfacePlanet.Height,new SimPoint(route.X+(door.X-expected.X)*blend,route.Y+(door.Y-expected.Y)*blend));
            }
            return building.Site==null || building.Site.AutomaticApproach?ApproachServicePoint(cell,neighbor,route,dock,distance):
                PlanetGrid.SurfaceLerp(surfacePlanet,dock,route,Mathf.SmoothStep(0,1,distance));
        }

        private SimPoint ApproachServicePoint(GridCell cell,GridCell neighbor,SimPoint route,SimPoint dock,float distance)
        {
            if(distance<=0)return dock;
            var center=HexGrid.ToWorld(cell.X,cell.Y);
            Vector2 Offset(SimPoint at)
            {
                var image=PlanetGrid.SurfaceImage(surfacePlanet.Width,surfacePlanet.Height,center,at,out _);
                return new Vector2((float)(image.X-center.X),(float)(image.Y-center.Y));
            }
            Vector2 bay=Offset(dock),lane=Offset(route);
            // Sweep around the footprint when the road approaches the back of the building.
            float t=Mathf.SmoothStep(0,1,distance);
            float angle=Mathf.Atan2(bay.y,bay.x)*Mathf.Rad2Deg;
            var edge=PlanetGrid.EdgePosition(surfacePlanet.Width,surfacePlanet.Height,cell,neighbor,.25);
            float bearing=Mathf.Atan2((float)(edge.Y-center.Y),(float)(edge.X-center.X))*Mathf.Rad2Deg;
            // Keep the side chosen by the road even if passing offsets oscillate about 180 degrees.
            float sweep=Mathf.DeltaAngle(angle,bearing)+Mathf.DeltaAngle(bearing,Mathf.Atan2(lane.y,lane.x)*Mathf.Rad2Deg);
            angle=(angle+sweep*t)*Mathf.Deg2Rad;
            float radius=Mathf.Lerp(bay.magnitude,lane.magnitude,lane.magnitude>=bay.magnitude?distance:distance*distance*distance*distance);
            return new SimPoint(center.X+Mathf.Cos(angle)*radius,center.Y+Mathf.Sin(angle)*radius);
        }
        private readonly List<ShipmentState> visibleCouriers=new List<ShipmentState>();
        private readonly List<CourierFootprint> drawnCouriers=new List<CourierFootprint>();
        private struct CourierFootprint { public long TripId; public Vector3 Center,Heading; public float Radius; }

        private Vector3 CourierGlobePoint(Vector3 chart,float radius) =>
            GlobeNormal(surfacePlanet,chart.x,chart.z/RowHeight)*radius;

        private static bool CourierStopped(ShipmentState courier) =>
            GameSimulation.GroundCourierDocked(courier) || courier.Phase==ShipmentPhase.Building || courier.RouteBlocked;

        private GameSimulation.CourierObstacles courierObstacles;
        private static GlobeDirection CourierNormal(Vector3 point)
        {
            // Double precision matters at the narrow gap between the gate posts.
            double length=Math.Sqrt((double)point.x*point.x+(double)point.y*point.y+(double)point.z*point.z);
            return new GlobeDirection(point.x/length,point.y/length,point.z/length);
        }
        private bool ClearCourierSweep(Vector3 from,Vector3 to) =>
            courierObstacles.Empty || courierObstacles.Clear(CourierNormal(from),CourierNormal(to),GameSimulation.GroundCourierRadius(null));

        private void RememberCourierTurns(VehicleModelSize size,ShipmentState trip,float radius)
        {
            var points=GameSimulation.CourierWaypoints(trip,out int reached);
            if(!ReferenceEquals(size.CoursePoints,points) || reached<size.PassedVertices)
            {
                size.CoursePoints=points;
                size.PassedVertices=size.CourierPoseValid?0:reached;
            }
            while(size.PassedVertices<reached)
            {
                var point=points[size.PassedVertices++];
                size.PendingTurns.Add(CourierGlobePoint(new Vector3((float)point.X,0,(float)point.Y),radius));
            }
        }

        // A lagging model may still be outside after the simulation has passed the gate.
        // Keep the bends it actually passed until the model has a clear sweep to the lane.
        private Vector3 ReachableCourierGoal(VehicleModelSize size,Vector3 goal,Vector3 lane)
        {
            var from=size.CourierCenter;
            // Retain a bend until a later one is reachable from the actual hull.
            // The desired lane can already have turned around a post.
            var fallback=from;
            for(int i=size.PendingTurns.Count-1;i>=0;i--)
            {
                var turn=size.PendingTurns[i];
                if(!ClearCourierSweep(from,turn))continue;
                if(i>0)size.PendingTurns.RemoveRange(0,i);
                fallback=turn;break;
            }
            if(ClearCourierSweep(lane,goal) && ClearCourierSweep(from,goal))return goal;
            return ClearCourierSweep(from,lane)?lane:fallback;
        }

        private void SeparateCourierModels()
        {
            float radius=(float)PlanetGrid.SurfaceRadius(surfacePlanet);
            double time=(simulation.State.Tick-1+ (double)MovementInterpolation)*Definitions.TickSeconds;
            // A parked or working vehicle keeps its place. A later departure yields to
            // the vehicle ahead; opposing deliveries are independent simulation orders.
            visibleCouriers.Sort((a,b)=>
            {
                int parked=CourierStopped(b).CompareTo(CourierStopped(a));
                return parked!=0?parked:a.Id.CompareTo(b.Id);
            });
            drawnCouriers.Clear();
            if(visibleCouriers.Count==0 && obsoleteShipments.Count==0)return;
            courierObstacles=GameSimulation.CourierFootprints(surfacePlanet);
            foreach(var trip in visibleCouriers)
            {
                var old=shipmentViews[trip.Id].GetComponent<VehicleModelSize>();
                if(old.CourierPoseValid)drawnCouriers.Add(new CourierFootprint{TripId=trip.Id,Center=old.CourierCenter,Heading=old.RouteHeading,Radius=old.VisualRadius});
            }
            foreach(var trip in visibleCouriers)
            {
                var view=shipmentViews[trip.Id];var size=view.GetComponent<VehicleModelSize>();
                // Until a vehicle has advanced its previous footprint is still occupied.
                for(int i=0;i<drawnCouriers.Count;i++)if(drawnCouriers[i].TripId==trip.Id){drawnCouriers.RemoveAt(i);break;}
                var route=CourierGlobePoint(view.position,radius);
                if(GameSimulation.CourierDriveSample(trip,simulation.State.Tick,MovementInterpolation,out var drive))
                    route=CourierGlobePoint(new Vector3((float)drive.X,0,(float)drive.Y),radius);
                var up=route.normalized;
                double before=Math.Max(0,trip.DistanceTravelled-.05),after=Math.Min(trip.Path.Count-1,trip.DistanceTravelled+.05);
                Vector3 At(double d)
                {
                    var q=GameSimulation.CourierPathPosition(trip,d,0);
                    return CourierGlobePoint(new Vector3((float)q.X,0,(float)q.Y),radius);
                }
                var heading=Vector3.ProjectOnPlane(At(after)-At(before),up).normalized;
                if(heading.sqrMagnitude<.5f)heading=Vector3.ProjectOnPlane(Vector3.up,up).normalized;
                var right=Vector3.Cross(up,heading).normalized;
                var goal=route;
                var centerPoint=GameSimulation.GroundCourierPosition(trip);
                var lane=CourierGlobePoint(new Vector3((float)centerPoint.X,0,(float)centerPoint.Y),radius);
                if(!GameSimulation.UsesEdgeBerths(trip) && !courierObstacles.Empty)RememberCourierTurns(size,trip,radius);
                bool stopped=CourierStopped(trip);
                bool onCourse=GameSimulation.UsesEdgeBerths(trip) && trip.Traffic?.Yielding!=true;
                if(onCourse)
                {
                    if(RenderSteering(trip.Steering,view.position,out float yaw))
                        size.DisplayYaw=yaw;
                    else if(size.CourierPoseValid && (goal-size.CourierCenter).sqrMagnitude>1e-8f)
                        size.DisplayYaw=CourierBearing(size.CourierCenter,goal);
                    else if(!size.CourierPoseValid)size.DisplayYaw=CourierBearing(goal,goal+heading*.1f);
                }
                else
                {
                    foreach(var other in drawnCouriers)
                    {
                        var delta=other.Center-goal;
                        float gap=size.VisualRadius+other.Radius+.025f;
                        if(delta.sqrMagnitude>9*gap*gap)continue;
                        float ahead=Vector3.Dot(heading,delta);
                        bool following=Vector3.Dot(heading,other.Heading)>.85f;
                        if(following)
                        {
                            if(ahead<-.02f || (delta-heading*ahead).sqrMagnitude>=gap*gap)continue;
                            goal-=heading*ClearanceAlong(goal,-heading,size.VisualRadius);
                        }
                        else if(!stopped)
                        {
                            float side=Vector3.Dot(right,delta);
                            if(Mathf.Abs(side)>=gap || ahead < -gap)continue;
                            // Turn in before hulls meet. Keep the chosen side until the rear clears.
                            float sign=size.CourierPoseValid && Mathf.Abs(Vector3.Dot(size.CourierCenter-route,right))>.05f ?
                                Mathf.Sign(Vector3.Dot(size.CourierCenter-route,right)) : side>.035f?-1:1;
                            float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(gap,2.8f*gap,Mathf.Abs(ahead)));
                            goal+=right*(sign*weight*Mathf.Max(0,gap+sign*side));
                        }
                    }
                    if(!size.CourierPoseValid)
                    {
                        // A loaded game may contain coincident freight. Establish their
                        // footprints once before the first frame becomes visible.
                        var axis=stopped?-heading:right;
                        goal+=axis*ClearanceAlong(goal,axis,size.VisualRadius);
                        if(!ClearCourierSweep(lane,goal))goal=lane;
                        size.DisplayYaw=CourierBearing(goal,goal+heading*.1f);
                    }
                    else
                    {
                        double elapsed=Math.Max(0,time-size.CourierPoseTime);
                        float step=(float)(elapsed*Definitions.CourierSpeed);
                        if(stopped && (route-size.CourierRoutePoint).sqrMagnitude<1e-10f)
                            goal=(size.CourierCenter-route).sqrMagnitude<.00001f?size.CourierCenter:route;
                        if(!courierObstacles.Empty)goal=ReachableCourierGoal(size,goal,lane);
                        var motion=SteeredCourierStep(size,goal,elapsed,step);
                        float distance=motion.magnitude;
                        if(distance>.000001f)
                        {
                            var axis=motion/distance;
                            foreach(var other in drawnCouriers)
                            {
                                var delta=other.Center-size.CourierCenter;
                                float along=Vector3.Dot(delta,axis),gap=size.VisualRadius+other.Radius+.012f;
                                float square=gap*gap-(delta.sqrMagnitude-along*along);
                                if(square>0 && along>0)distance=Mathf.Min(distance,Mathf.Max(0,along-Mathf.Sqrt(square)));
                            }
                            goal=size.CourierCenter+axis*distance;
                        }
                        else goal=size.CourierCenter;
                    }
                }
                goal=goal.normalized*radius;
                PlaceRenderedCourier(view,size,goal,time);
                size.CourierRoutePoint=route;
                long garage=trip.HomeId!=0?trip.HomeId:trip.SourceId;
                size.ArrivalGarage=GameSimulation.CourierDestination(trip)==garage?garage:0;
                if(size.ArrivalGarage!=0)
                    size.ArrivalBerth=At(trip.Path.Count-1);
                PoseCargo(view,trip);
                size.RouteHeading=heading;
                drawnCouriers.Add(new CourierFootprint{TripId=trip.Id,Center=goal,Heading=heading,Radius=size.VisualRadius});
            }
        }

        private float CourierBearing(Vector3 from,Vector3 to)
        {
            var a=from.normalized;var b=to.normalized;
            var at=PlanetGeography.SurfacePoint(surfacePlanet,new GlobeDirection(a.x,a.y,a.z));
            var end=PlanetGeography.SurfacePoint(surfacePlanet,new GlobeDirection(b.x,b.y,b.z));
            var local=PlanetGrid.SurfaceImage(surfacePlanet.Width,surfacePlanet.Height,at,end,out _);
            return Mathf.Atan2((float)(local.X-at.X),(float)(local.Y-at.Y))*Mathf.Rad2Deg;
        }

        // Turn towards the actual displacement, including the passing lane. Translation
        // only starts once both axles point along the resolved path.
        private Vector3 SteeredCourierStep(VehicleModelSize size,Vector3 goal,double elapsed,float budget)
        {
            var delta=goal-size.CourierCenter;
            if(delta.sqrMagnitude<1e-10f || elapsed<=0)return Vector3.zero;
            float bearing=CourierBearing(size.CourierCenter,goal);
            float turn=Mathf.Abs(Mathf.DeltaAngle(size.DisplayYaw,bearing));
            const float turnRate=300;
            size.DisplayYaw=Mathf.MoveTowardsAngle(size.DisplayYaw,bearing,(float)elapsed*turnRate);
            if(Mathf.Abs(Mathf.DeltaAngle(size.DisplayYaw,bearing))>1)return Vector3.zero;
            float travelTime=Mathf.Max(0,(float)elapsed-Mathf.Max(0,turn-3)/turnRate);
            return Vector3.ClampMagnitude(delta,Mathf.Min(budget,travelTime*(float)Definitions.CourierSpeed));
        }

        private void PlaceRenderedCourier(Transform view,VehicleModelSize size,Vector3 goal,double time)
        {
            var n=goal.normalized;
            var point=PlanetGeography.SurfacePoint(surfacePlanet,new GlobeDirection(n.x,n.y,n.z));
            view.rotation=Quaternion.Euler(0,size.DisplayYaw,0);
            view.position=new Vector3((float)point.X,ReliefHeight((float)point.X,(float)point.Y)+(AtmosphereSurface?.55f:.055f),(float)point.Y);
            if(!AtmosphereSurface){SeatOnTerrain(view,false);LiftToBridgeDeck(view);}
            size.CourierPoseValid=true;size.CourierCenter=goal;size.CourierPoseTime=time;
        }

        private bool FinishGarageApproach(Transform view)
        {
            var size=view.GetComponent<VehicleModelSize>();
            if(!size.CourierPoseValid || size.ArrivalGarage==0 || !buildingViews.TryGetValue(size.ArrivalGarage,out var garage))return false;
            double time=(simulation.State.Tick-1+(double)MovementInterpolation)*Definitions.TickSeconds;
            float radius=(float)PlanetGrid.SurfaceRadius(surfacePlanet);
            if((size.CourierCenter-size.ArrivalBerth).sqrMagnitude<.0004f)size.EnteringGarage=true;
            var target=size.EnteringGarage?CourierGlobePoint(garage.position,radius):size.ArrivalBerth;
            if(size.EnteringGarage)
            {
                if(!courierObstacles.Clear(CourierNormal(size.CourierCenter),CourierNormal(target),
                    GameSimulation.GroundCourierRadius(null),size.ArrivalGarage))return false;
            }
            else target=ReachableCourierGoal(size,target,target);
            float step=(float)(Math.Max(0,time-size.CourierPoseTime)*Definitions.CourierSpeed);
            var position=(size.CourierCenter+SteeredCourierStep(size,target,time-size.CourierPoseTime,step)).normalized*radius;
            PlaceRenderedCourier(view,size,position,time);
            return !size.EnteringGarage || (target-position).sqrMagnitude>.0004f;
        }

        private float ClearanceAlong(Vector3 origin,Vector3 axis,float radius)
        {
            float offset=0;
            for(int i=0;i<drawnCouriers.Count;i++)
            {
                float before=offset;
                foreach(var other in drawnCouriers)
                {
                    var delta=other.Center-origin;
                    float along=Vector3.Dot(delta,axis),gap=radius+other.Radius+.026f;
                    float square=gap*gap-(delta.sqrMagnitude-along*along);
                    if(square<=0)continue;
                    float half=Mathf.Sqrt(square);
                    if(offset>along-half && offset<along+half)offset=along+half;
                }
                if(offset==before)break;
            }
            return offset;
        }
        private bool AtRenderedBerth(ShipmentState shipment,Transform view)
        {
            if(view==null || shipment.Path.Count==0)return false;
            var stop=ShipmentRoadPosition(shipment,shipment.Path.Count-1,
                GameSimulation.CourierPathPosition(shipment,shipment.Path.Count-1,0),true);
            float radius=(float)PlanetGrid.SurfaceRadius(surfacePlanet);
            return (CourierGlobePoint(stop,radius)-CourierGlobePoint(view.position,radius)).sqrMagnitude<.0004f;
        }

        private void PoseCargo(Transform view,ShipmentState shipment)
        {
            var cargo=view.Find(AtmosphereSurface?"Frachtcontainer":"Ladebehälter");
            if(cargo!=null)
            {
                if(!cargo.TryGetComponent<CargoTransferPose>(out var load))load=cargo.gameObject.AddComponent<CargoTransferPose>();
                bool loading=shipment.Phase==ShipmentPhase.Loading && !shipment.ApproachingSource;
                bool unloading=shipment.Phase==ShipmentPhase.Unloading || shipment.Phase==ShipmentPhase.Recovering && GameSimulation.GroundCourierDocked(shipment);
                if(unloading)unloading=AtRenderedBerth(shipment,view);
                float progress=Mathf.Clamp01((float)(shipment.PhaseProgress/Definitions.TransferSeconds));
                long id=loading || shipment.Phase==ShipmentPhase.Recovering?shipment.SourceId:shipment.TargetId;
                Vector3? door=null;
                if((loading || unloading) && buildingViews.TryGetValue(id,out var building))
                {
                    var rig=building.GetComponent<ColonyActivity>();
                    var socket=rig.FreightDoor==null?building.position+Vector3.up*.12f:rig.FreightDoor.transform.position;
                    var surface=building.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(socket);
                    var chart=ColonyModelFrame(view.position,view.rotation,!AtmosphereSurface,AtmosphereSurface).inverse.MultiplyPoint3x4(surface);
                    door=view.InverseTransformPoint(chart);
                }
                load.Pose(loading?1-progress:unloading?progress:0,door);
                cargo.gameObject.SetActive(shipment.Amount>0 && !shipment.ApproachingSource);
            }
        }
        private void UpdateShipmentPose(Transform view,ShipmentState shipment)
        {
            Vector3 position=ShipmentRoadPosition(shipment);UpdateSurfaceMotion(view,position);
            if(GameSimulation.IsConstructionVehicle(shipment))
            {
                var arm=view.Find("Kranarm");
                if(arm!=null)
                {
                    var crane=arm.GetComponent<ConstructionArmPose>();
                    if(crane==null)crane=arm.gameObject.AddComponent<ConstructionArmPose>();
                    var site=surfacePlanet.Buildings.Find(b=>b.Id==shipment.TargetId);
                    bool working=shipment.Phase==ShipmentPhase.Building && site!=null && site.Enabled && !site.AccessBlocked && !site.Built;
                    crane.SetWorking(working,(float)(simulation.State.Tick*Definitions.TickSeconds+simulation.State.Accumulator));
                }
            }
        }
        private void UpdateSurfaceMotion(Transform view,Vector3 position)
        {
            var facing=view.GetComponent<MotionFacing>();if(facing==null)facing=view.gameObject.AddComponent<MotionFacing>();
            facing.MoveTick(position,0,Vector3.up,simulation.State.Tick,MovementInterpolation,surfacePlanet);
        }
        private void SeatOnTerrain(Transform view,bool onFoot)
        {
            var p=view.position;
            var forward=Vector3.ProjectOnPlane(view.forward,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,forward);
            float scale=view.lossyScale.x;
            var axle=forward*(scale*(onFoot?.065f:.25f));
            var track=right*(scale*(onFoot?.065f:.25f));
            float fl=GroundAt(p+axle-track),fr=GroundAt(p+axle+track);
            float rl=GroundAt(p-axle-track),rr=GroundAt(p-axle+track);
            var pitch=2*axle+Vector3.up*((fl+fr-rl-rr)*.5f);
            var roll=2*track+Vector3.up*((fr+rr-fl-rl)*.5f);
            var normal=Vector3.Cross(pitch,roll).normalized;
            view.rotation=Quaternion.LookRotation(pitch,normal);
            // The underside of the track is 0.031 model units above its origin.
            p.y=(fl+fr+rl+rr)*.25f-(onFoot?0:.031f)*scale*normal.y;
            view.position=p;
        }
        private float GroundAt(Vector3 p){return ReliefHeight(p.x,p.z);}
    }
    internal sealed class ConstructionArmPose:MonoBehaviour
    {
        private Transform boom,tool,arc;
        private void Awake()
        {boom=transform.Find("Hubarm");tool=boom?.Find("Werkzeugarm");arc=tool?.Find("Lichtbogen");}
        internal void SetWorking(bool working,float time)
        {
            float lift=working?.5f+.5f*Mathf.Sin(time*2.7f):0;
            transform.localRotation=Quaternion.Euler(0,working?Mathf.Sin(time*1.35f)*30:0,0);
            if(boom!=null)boom.localRotation=Quaternion.Euler(-lift*19,0,0);
            if(tool!=null)tool.localRotation=Quaternion.Euler(lift*32,0,0);
            if(arc!=null)arc.gameObject.SetActive(working && lift<.32f && Mathf.Sin(time*31)>.05f);
        }
    }
    internal sealed class CargoTransferPose:MonoBehaviour
    {
        private Vector3 bed;private bool initialized;
        internal float Progress {get;private set;}
        internal void Pose(float progress,Vector3? doorway)
        {
            if(!initialized){bed=transform.localPosition;initialized=true;}
            Progress=progress;
            float eased=Mathf.SmoothStep(0,1,progress);
            var door=doorway??bed+Vector3.right*.55f;
            var outside=Vector3.ProjectOnPlane(door-bed,Vector3.up).normalized;
            var ground=bed+outside*.38f;ground.y=.10f;
            transform.localPosition=eased<.35f?Vector3.Lerp(bed,ground,eased/.35f)+Vector3.up*(Mathf.Sin(Mathf.PI*eased/.35f)*.18f):
                Vector3.Lerp(ground,door,Mathf.SmoothStep(0,1,(eased-.35f)/.65f));
        }
    }

}
