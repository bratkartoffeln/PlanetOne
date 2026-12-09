using UnityEngine;
using PlanetOne.Core;
namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const float DefaultSurfaceYaw=-60;
        // The pointy-top grid is authored with its first vertex at 30 degrees.
        private const float HexHeadingOffset=30;
        private float systemYaw,systemPitch=50,surfaceYaw=DefaultSurfaceYaw,surfacePitch=50;
        private float cameraYaw
        {
            get{return openPlanetId==0?systemYaw:surfaceYaw;}
            set{if(openPlanetId==0)systemYaw=value;else surfaceYaw=value;}
        }
        private float cameraPitch
        {
            get{return openPlanetId==0?systemPitch:surfacePitch;}
            set{if(openPlanetId==0)systemPitch=value;else surfacePitch=value;}
        }
        private Quaternion SystemCameraRotation {get{return Quaternion.Euler(Mathf.Clamp(systemPitch-15,25,70),systemYaw,0);}}
        private float WorldCameraYaw {get{return openPlanetId==0?systemYaw:surfaceYaw+HexHeadingOffset;}}
        private Vector3 spaceFocus;
        private float? systemWheelTarget;
        private Vector2 systemWheelPointer;
        private float wheelLogVelocity;
        private Vector2 spacePanStart, spacePanLast;
        private bool spacePanCaptured, spacePanDragged, spacePanCancelledTarget,spacePanContextMenu;
        public float CameraYaw {get{return cameraYaw;}}
        public Vector3 SpaceFocus {get{return spaceFocus;}}
        public Vector3 SurfaceFocus {get{return surfaceFocus;}}
        internal Transform UnitView(long id){return unitViews[id];}
        internal Transform ShipView(long id){return shipViews[id];}
        public void SetOrbitCamera(float yaw,float pitch)
        {globeMoving=false;systemWheelTarget=null;surfaceWheelTarget=null;CancelPlanetFocus();cameraYaw=Mathf.Repeat(yaw,360);cameraPitch=Mathf.Clamp(pitch,30,80);UpdateCamera();}
        private void HandleOrbitCamera()
        {
            float turn=Input.GetKey(KeyCode.Q)?-1:Input.GetKey(KeyCode.E)?1:0;
            if(turn!=0)SetOrbitCamera(cameraYaw+turn*65*Time.unscaledDeltaTime,cameraPitch);
            if(Input.GetMouseButton(2) && IsWorldPoint(Input.mousePosition))
                SetOrbitCamera(cameraYaw+Input.GetAxis("Mouse X")*3,cameraPitch-Input.GetAxis("Mouse Y")*2);
            if(Input.GetKeyDown(KeyCode.Home))ResetCameraView();
        }
        public void ResetCameraView()
        {if(openPlanetId==0)spaceFocus=Vector3.zero;else SetSurfaceFocus(SurfacePosition(8,0,6));CancelSpacePan();SetOrbitCamera(openPlanetId==0?0:DefaultSurfaceYaw,50);}
        public void SetSurfaceFocus(Vector3 focus)
        {
            flyingToHeadquarters=false;
            var p=simulation.FindPlanet(openPlanetId);if(p==null)return;
            globeMoving=false;carriedBasis=null;surfaceWheelTarget=null;wheelFraming=Vector2.zero;
            float x=Mathf.Repeat(focus.x,p.Width),z=Mathf.Clamp(focus.z,0,(p.Height-1)*.8660254f);
            followedLaunch=null;launchCameraOffset=Vector3.zero;
            surfaceFocus=new Vector3(x,ReliefHeight(x,z),z);UpdateCamera();
        }
        // Direct framing is used by fixtures. Wheel navigation carries its velocity between frames.
        internal void ZoomSystem(float steps)
        {
            systemWheelTarget=null;
            spaceZoom=Mathf.Clamp(spaceZoom*Mathf.Pow(.85f,steps),.25f,Mathf.Max(200f,spaceExtent*1.1f));
            SetSpaceFocus(spaceFocus);
        }

        private void AddWheelImpulse(ref float? target,float current,float steps,float ratio,float minimum,float maximum)
        {
            if(!target.HasValue || (target.Value-current)*steps>0)
            {
                target=current;
                wheelLogVelocity=0;
            }
            target=Mathf.Clamp(target.Value*Mathf.Pow(ratio,steps),minimum,maximum);
        }

        private float AdvanceWheelZoom(float current,ref float? target)
        {
            float goal=target.Value;
            // A critically damped spring in log scale gives each notch the same relative travel.
            float error=Mathf.Log(current/goal);
            float dt=Time.unscaledDeltaTime;
            const float damping=14f;
            float slope=wheelLogVelocity+damping*error;
            float decay=Mathf.Exp(-damping*dt);
            float nextError=(error+slope*dt)*decay;
            wheelLogVelocity=(wheelLogVelocity-damping*slope*dt)*decay;
            if(Mathf.Abs(nextError)<.00005f || nextError*error<=0)
            {
                target=null;
                wheelLogVelocity=0;
                return goal;
            }
            return goal*Mathf.Exp(nextError);
        }

        internal void ZoomSystemWheel(float steps,Vector2 pointer)
        {
            systemWheelPointer=pointer;
            AddWheelImpulse(ref systemWheelTarget,spaceZoom,steps,steps>0?.90f:.85f,.25f,Mathf.Max(200f,spaceExtent*1.1f));
            if(systemWheelTarget!=spaceZoom)CancelPlanetFocus();
        }

        private void UpdateSystemWheel()
        {
            if(!systemWheelTarget.HasValue)return;
            if(viewFlightActive || menuOpen || settingsOpen || ResearchTreeOpen){systemWheelTarget=null;return;}
            float previous=spaceZoom;
            spaceZoom=AdvanceWheelZoom(previous,ref systemWheelTarget);
            if(previous==spaceZoom)return;
            Vector3 focus=spaceFocus;
            var plane=new Plane(Vector3.up,focus);
            var ray=sceneCamera.ScreenPointToRay(systemWheelPointer);
            if(plane.Raycast(ray,out float distance))
                focus+=(ray.GetPoint(distance)-focus)*(1-spaceZoom/previous);
            ApplySpaceFocus(focus);
        }

        public void SetSpaceFocus(Vector3 focus)
        {
            systemWheelTarget=null;
            CancelPlanetFocus();
            ApplySpaceFocus(focus);
        }
        private void ApplySpaceFocus(Vector3 focus)
        {
            float reach=Mathf.Max(250,spaceExtent*1.15f);
            spaceFocus=new Vector3(Mathf.Clamp(focus.x,-reach,reach),Mathf.Clamp(focus.y,-8,8),Mathf.Clamp(focus.z,-reach,reach));
            UpdateCamera();
        }
        public bool BeginSpacePan(Vector2 screenPoint,bool contextMenu=false)
        {
            if(openPlanetId!=0 || !IsWorldPoint(screenPoint))return false;
            spacePanCaptured=true;spacePanDragged=false;spacePanStart=spacePanLast=screenPoint;
            spacePanContextMenu=contextMenu;
            spacePanCancelledTarget=spaceMoveTargetMode;spaceMoveTargetMode=false;
            return true;
        }
        public bool BeginSurfacePan(Vector2 screenPoint,bool contextMenu=false)
        {
            if(!HasPlanetTerrain || !IsWorldPoint(screenPoint))return false;
            BeginGlobeGrab(screenPoint);
            spacePanCaptured=true;spacePanDragged=false;spacePanStart=spacePanLast=screenPoint;
            spacePanContextMenu=contextMenu;
            spacePanCancelledTarget=placement.HasValue || placingRoad || removingRoad || planningSupply || militaryTargetMode.HasValue;
            return true;
        }
        public void ContinueSpacePan(Vector2 screenPoint)
        {
            if(settingsOpen || menuOpen){CancelSpacePan();return;}
            if(!spacePanCaptured)return;
            if(!spacePanDragged && Vector2.Distance(screenPoint,spacePanStart)<6)return;
            spacePanDragged=true;
            if(HasPlanetTerrain)
            {
                DragGlobe(screenPoint);
                spacePanLast=screenPoint;return;
            }
            if(openPlanetId!=0)return;
            var plane=new Plane(Vector3.up,Vector3.zero);
            var before=sceneCamera.ScreenPointToRay(spacePanLast);var after=sceneCamera.ScreenPointToRay(screenPoint);
            float beforeDistance,afterDistance;
            if(plane.Raycast(before,out beforeDistance) && plane.Raycast(after,out afterDistance))
            {
                Vector3 delta=before.GetPoint(beforeDistance)-after.GetPoint(afterDistance);
                SetSpaceFocus(spaceFocus+delta);
            }
            spacePanLast=screenPoint;
        }
        public bool EndSpacePan(Vector2 screenPoint)
        {
            if(!spacePanCaptured)return false;
            bool stopped=heldPointerStill && screenPoint==globePointer;
            ContinueSpacePan(screenPoint);
            bool click=!spacePanDragged && !spacePanCancelledTarget;
            bool contextMenu=spacePanContextMenu;
            if(openPlanetId!=0 && !spacePanDragged && spacePanCancelledTarget){CancelPlacement();militaryTargetMode=null;}
            bool release=HasPlanetTerrain && spacePanDragged;
            if(release)ReleaseGlobeGrab(stopped);
            CancelSpacePan(release);
            return click && (contextMenu?OpenContextMenuAtScreen(screenPoint):IssueDefaultOrderAtScreen(screenPoint));
        }
        private void CancelSpacePan(bool preserveCoast=false){if(!preserveCoast)globeMoving=false;spacePanCaptured=false;spacePanDragged=false;spacePanCancelledTarget=false;spacePanContextMenu=false;}
        private bool HandleSpacePanInput()
        {
            if(settingsOpen || menuOpen){CancelSpacePan();return false;}
            if(Input.GetMouseButtonDown(1))
            {bool contextMenu=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);return openPlanetId==0?BeginSpacePan(Input.mousePosition,contextMenu):BeginSurfacePan(Input.mousePosition,contextMenu);}
            if(!spacePanCaptured)return false;
            if(Input.GetMouseButtonUp(1)){EndSpacePan(Input.mousePosition);return true;}
            if(Input.GetMouseButton(1)){ContinueSpacePan(Input.mousePosition);return true;}
            CancelSpacePan();return false;
        }
        private void UpdateMotionPose(Transform view,Vector3 position,float modelHeading)
        {
            var facing=view.GetComponent<MotionFacing>();if(facing==null)facing=view.gameObject.AddComponent<MotionFacing>();
            facing.MoveTick(position,modelHeading,Vector3.up,simulation.State.Tick,MovementInterpolation);
        }
        private float MovementInterpolation {get{return simulation.State.Paused?1:Mathf.Clamp01((float)(simulation.State.Accumulator/PlanetOne.Core.Definitions.TickSeconds));}}
        private bool RenderSteering(GroundSteering state,Vector3 position,out float yaw)
        {
            yaw=0;
            if(state==null)return false;
            if(state.SampleTick==simulation.State.Tick)
                yaw=Mathf.LerpAngle((float)state.PreviousBearing,(float)state.Bearing,MovementInterpolation);
            else yaw=(float)state.Bearing;
            PlanetGrid.SurfaceImage(surfacePlanet.Width,surfacePlanet.Height,new SimPoint(state.SampleX,state.SampleY),
                new SimPoint(position.x,position.z),out bool reflected);
            if(reflected)yaw+=180;
            return true;
        }
        private void UpdateGroundPose(Transform view,PlanetOne.Core.UnitState unit)
        {
            var point=PlanetOne.Core.GameSimulation.GroundUnitPosition(unit);
            var destination=new Vector3((float)point.X,ReliefHeight((float)point.X,(float)point.Y)+(AtmosphereSurface?.55f:.035f),(float)point.Y);
            long hall=unit.DepartureBuilding!=0?unit.DepartureBuilding:unit.ServiceBay;
            float platformFloor=float.NegativeInfinity;
            if(hall!=0 && buildingViews.TryGetValue(hall,out var building))
            {
                bool service=unit.ServiceBay!=0;
                float age=(float)((simulation.State.Tick-unit.DepartureTick)*PlanetOne.Core.Definitions.TickSeconds);
                float travel=service?1-(float)unit.DockProgress:Mathf.InverseLerp(.23f,(float)PlanetOne.Core.Definitions.DepartureSeconds,age);
                var entrance=building.Find("Hallenzufahrt");
                var forward=entrance!=null?entrance.forward:Vector3.right;
                if(unit.Kind==UnitKind.SurveyBoat)
                {
                    var launch=PlanetGrid.SurfaceImage(surfacePlanet.Width,surfacePlanet.Height,
                        new SimPoint(destination.x,destination.z),new SimPoint(building.position.x,building.position.z),out _);
                    forward=new Vector3(destination.x-(float)launch.X,0,destination.z-(float)launch.Y).normalized;
                    // Approach the launch cell from its waterside slip even across the atlas cut.
                    var slip=destination-forward*.47f;
                    destination=Vector3.Lerp(slip,destination,Mathf.SmoothStep(0,1,travel));
                    UpdateSurfaceMotion(view,destination);return;
                }
                var inside=building.position-forward*.12f+Vector3.up*.06f;
                if(service && entrance!=null)inside-=entrance.right*.07f;
                var apron=inside+forward*.66f;
                float t=Mathf.SmoothStep(0,1,travel);
                if(!service && (unit.Kind==UnitKind.Infantry || unit.Kind==UnitKind.AntiTank) && unit.GroundField.HasValue)
                {
                    var source=surfacePlanet.Buildings.Find(b=>b.Id==hall);
                    if(source!=null)
                    {
                        var at=GameSimulation.BarracksDeparturePosition(surfacePlanet,source,point,t);
                        destination=new Vector3((float)at.X,ReliefHeight((float)at.X,(float)at.Y)+.035f,(float)at.Y);
                    }
                }
                else if(t<.45f)destination=Vector3.Lerp(inside,Vector3.Lerp(inside,apron,.78f),t/.45f);
                else
                {
                    float curve=(t-.45f)/.55f;
                    destination=Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(inside,apron,.78f),apron,curve),
                        Vector3.Lerp(apron,destination,curve),curve);
                }
                if(!AtmosphereSurface)platformFloor=destination.y-.035f*t;
                if(!view.TryGetComponent<MotionFacing>(out _))view.rotation=Quaternion.LookRotation(service?-forward:forward);
            }
            UpdateSurfaceMotion(view,destination);
            if(hall==0 && unit.Traffic?.Yielding!=true && RenderSteering(unit.Steering,view.position,out float yaw))
                view.rotation=Quaternion.Euler(0,yaw,0);
            if(!AtmosphereSurface)
            {
                bool onFoot=unit.Kind==PlanetOne.Core.UnitKind.Infantry || unit.Kind==PlanetOne.Core.UnitKind.AntiTank;
                if(unit.Kind!=UnitKind.SurveyBoat)
                {
                    SeatOnTerrain(view,onFoot);
                    LiftToBridgeDeck(view);
                }
                if(view.position.y<platformFloor)view.position+=Vector3.up*(platformFloor-view.position.y);
                if(onFoot)view.GetComponent<InfantryStride>().Pose(view.position,AnimationDelta);
            }
        }
    }
    public sealed class MotionFacing:MonoBehaviour
    {
        private bool initialized;
        private Vector3 heading=Vector3.forward,from,target;
        private Quaternion headingRotation;
        private long sampleTick=long.MinValue;
        public void MoveTick(Vector3 position,float modelHeading,Vector3 normal,long tick,float alpha,PlanetState surface=null)
        {
            if(!initialized||sampleTick==long.MinValue||tick<sampleTick||tick-sampleTick>1)
            {
                if(!initialized)
                {
                    headingRotation=transform.rotation;
                    heading=headingRotation*Quaternion.Euler(0,-modelHeading,0)*Vector3.forward;
                }
                var displacement=position-transform.position;if(surface!=null)displacement.y=0;
                if(initialized&&displacement.sqrMagnitude>.0000001f)heading=displacement.normalized;
                from=target=position;initialized=true;
            }
            else if(tick!=sampleTick){from=target;target=position;}
            else if((position-target).sqrMagnitude>.00000001f){from=target=position;}
            if(surface==null && (target-from).sqrMagnitude>4)from=target;
            sampleTick=tick;
            float t=Mathf.Clamp01(alpha);
            var positionNow=Vector3.Lerp(from,target,t);
            var direction=target-from;
            if(surface!=null && (Mathf.Abs(direction.x)>1 || Mathf.Abs(direction.z)>1))
            {
                var start=new SimPoint(from.x,from.z);var end=new SimPoint(target.x,target.z);
                var at=PlanetGrid.SurfaceLerp(surface,start,end,t);
                positionNow.x=(float)at.X;positionNow.z=(float)at.Y;
                var a=PlanetGrid.SurfaceImage(surface.Width,surface.Height,at,start,out _);
                var b=PlanetGrid.SurfaceImage(surface.Width,surface.Height,at,end,out _);
                direction=new Vector3((float)(b.X-a.X),0,(float)(b.Y-a.Y));
            }
            if(surface!=null)direction.y=0;
            if(direction.sqrMagnitude>.0000001f)heading=direction.normalized;
            transform.position=positionNow;
            ApplyRotation(modelHeading,normal,surface!=null);
        }
        private void ApplyRotation(float modelHeading,Vector3 normal,bool surfaceMotion)
        {
            Vector3 projected=surfaceMotion?Vector3.ProjectOnPlane(heading,normal):heading;if(projected.sqrMagnitude<.00001f)projected=Vector3.forward;
            if(Mathf.Abs(Vector3.Dot(projected.normalized,normal))>.999f)normal=headingRotation*Vector3.forward;
            Quaternion rotation=Quaternion.LookRotation(projected,normal)*Quaternion.Euler(0,modelHeading,0);
            headingRotation=surfaceMotion?rotation:Quaternion.Slerp(headingRotation,rotation,1-Mathf.Exp(-16*Time.unscaledDeltaTime));
            transform.rotation=headingRotation;
        }
    }
}
