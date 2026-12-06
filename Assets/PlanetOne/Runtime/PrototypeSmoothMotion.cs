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
            if(last>=0 && surfacePlanet!=null && approachDock)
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
                        point=DrawnApproach(b,cell,neighbor,point,dock,remaining/approach);
                    }
                }
            }
            var pos=new Vector3((float)point.X,0,(float)point.Y);
            pos.y=ReliefHeight(pos.x,pos.z)+(AtmosphereSurface?.55f:.055f);
            return pos;
        }

        private SimPoint DrawnApproach(BuildingState building,GridCell cell,GridCell neighbor,SimPoint route,SimPoint dock,float distance)
        {
            if(distance>=1)return route;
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
        private struct CourierFootprint { public Vector2 Center, Heading; public float Radius; }

        // Solve on the interpolated render positions. Clear simulation positions at the two
        // ends of a tick do not guarantee clear models halfway through the frame.
        private void SeparateCourierModels()
        {
            var planet=surfacePlanet;
            visibleCouriers.Sort((a,b)=>
            {
                int priority=(b.Phase==ShipmentPhase.Building).CompareTo(a.Phase==ShipmentPhase.Building);
                if(priority!=0)return priority;
                // Keep clearance ownership stable when an unloading trip resets its progress.
                return a.Id.CompareTo(b.Id);
            });
            drawnCouriers.Clear();
            foreach (var shipment in visibleCouriers)
            {
                var view=shipmentViews[shipment.Id];
                var size=view.GetComponent<VehicleModelSize>();
                var basePosition=new Vector2(view.position.x,view.position.z);
                var desired=shipment.Phase==ShipmentPhase.Building ? basePosition : basePosition+size.DisplayOffset*Mathf.Exp(-10*Time.unscaledDeltaTime);
                int edge=Mathf.Clamp((int)shipment.DistanceTravelled,0,shipment.Path.Count-2);
                Vector2 heading=Vector2.up;
                if (shipment.Path.Count>=2)
                {
                    var a=shipment.Path[edge]; var b=shipment.Path[edge+1];
                    var start=HexGrid.ToWorld(a.X,a.Y);var end=HexGrid.ToWorld(b.X,b.Y);
                    var at=new SimPoint(basePosition.x,basePosition.y);
                    start=PlanetGrid.SurfaceImage(planet.Width,planet.Height,at,start,out _);
                    end=PlanetGrid.SurfaceImage(planet.Width,planet.Height,at,end,out _);
                    heading=new Vector2((float)(end.X-start.X),(float)(end.Y-start.Y)).normalized;
                }
                var center=desired;
                foreach (var other in drawnCouriers)
                {
                    float gap=size.VisualRadius+other.Radius+.02f;
                    if ((center-NearbyCourier(center,other.Center)).sqrMagnitude>=gap*gap) continue;
                    // Queue behind a vehicle travelling in the same direction. At crossings
                    // and in counterflow, keep the route heading and separate sideways.
                    bool following=Vector2.Dot(heading,other.Heading)>.85f;
                    var axis=following ? -heading : new Vector2(heading.y,-heading.x);
                    if(following)desired=basePosition+heading*Vector2.Dot(desired-basePosition,heading);
                    float positive=ClearanceAlong(desired,axis,size.VisualRadius);
                    float negative=ClearanceAlong(desired,-axis,size.VisualRadius);
                    center=desired+(following || positive<=negative+.001f ? axis*positive : -axis*negative);
                    break;
                }
                size.DisplayOffset=center-basePosition;
                if(size.DisplayOffset.sqrMagnitude>.00000001f)
                    view.position=new Vector3(center.x,ReliefHeight(center.x,center.y)+(AtmosphereSurface?.55f:.055f),center.y);
                if(!AtmosphereSurface){SeatOnTerrain(view,false);LiftToBridgeDeck(view);}
                drawnCouriers.Add(new CourierFootprint{Center=center,Heading=heading,Radius=size.VisualRadius});
            }
        }

        private Vector2 NearbyCourier(Vector2 origin,Vector2 other)
        {
            var local=PlanetGrid.SurfaceImage(surfacePlanet.Width,surfacePlanet.Height,
                new SimPoint(origin.x,origin.y),new SimPoint(other.x,other.y),out _);
            return new Vector2((float)local.X,(float)local.Y);
        }

        private float ClearanceAlong(Vector2 origin,Vector2 axis,float radius)
        {
            // Move to the end of any overlapping model footprint on this ray. Each
            // move clears at least one circle permanently (at most four couriers).
            float offset=0;
            for(int pass=0;pass<drawnCouriers.Count;pass++)
            {
                float before=offset;
                foreach(var other in drawnCouriers)
                {
                    var delta=NearbyCourier(origin,other.Center)-origin;
                    float along=Vector2.Dot(delta,axis);
                    float gap=radius+other.Radius+.021f;
                    float square=gap*gap-(delta.sqrMagnitude-along*along);
                    if(square<=0) continue;
                    float half=Mathf.Sqrt(square);
                    if(offset>along-half && offset<along+half) offset=along+half;
                }
                if(offset==before) break;
            }
            return offset;
        }
        private void UpdateShipmentPose(Transform view,ShipmentState shipment)
        {
            var cargo=view.Find(AtmosphereSurface?"Frachtcontainer":"Ladebehälter");
            if(cargo!=null)
            {
                if(!cargo.TryGetComponent<CargoTransferPose>(out var load))load=cargo.gameObject.AddComponent<CargoTransferPose>();
                bool loading=shipment.Phase==ShipmentPhase.Loading && !shipment.ApproachingSource;
                bool unloading=shipment.Phase==ShipmentPhase.Unloading || shipment.Phase==ShipmentPhase.Recovering && GameSimulation.GroundCourierDocked(shipment);
                float progress=Mathf.Clamp01((float)(shipment.PhaseProgress/Definitions.TransferSeconds));
                load.Pose(loading?1-progress:unloading?progress:0);
                cargo.gameObject.SetActive(shipment.Amount>0 && !shipment.ApproachingSource);
            }
            Vector3 position=ShipmentRoadPosition(shipment);UpdateSurfaceMotion(view,position);
            if(GameSimulation.IsConstructionVehicle(shipment))
            {
                var arm=view.Find("Kranarm");
                if(arm!=null)
                {
                    var crane=arm.GetComponent<ConstructionArmPose>();
                    if(crane==null)crane=arm.gameObject.AddComponent<ConstructionArmPose>();
                    crane.SetWorking(shipment.Phase==ShipmentPhase.Building,(float)(simulation.State.Tick*Definitions.TickSeconds));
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
        private Quaternion restRotation;
        private void Awake(){restRotation=transform.localRotation;}
        internal void SetWorking(bool working,float time)
        {transform.localRotation=Quaternion.AngleAxis(working?Mathf.Sin(time*2)*22:0,Vector3.up)*restRotation;}
    }
    internal sealed class CargoTransferPose:MonoBehaviour
    {
        private Vector3 bed;private bool initialized;
        internal void Pose(float progress)
        {
            if(!initialized){bed=transform.localPosition;initialized=true;}
            float eased=Mathf.SmoothStep(0,1,progress);
            transform.localPosition=bed+Vector3.right*(eased*.55f)+Vector3.up*(Mathf.Sin(Mathf.PI*eased)*.39f-eased*.12f);
        }
    }

}
