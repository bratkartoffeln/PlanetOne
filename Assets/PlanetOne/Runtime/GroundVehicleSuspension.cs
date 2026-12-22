using UnityEngine;
using PlanetOne.Core;

namespace PlanetOne.Runtime
{
    // PhysX integrates a chassis suspended at four contact points. Horizontal travel
    // remains constrained by the simulation's validated route and vehicle footprint.
    internal sealed class GroundVehicleSuspension : MonoBehaviour
    {
        private PrototypeController controller;
        private Rigidbody chassis;
        private Vector3 target,physicalTarget;
        private Quaternion heading,physicalHeading;
        private bool ready;
        private float width,length;
        private float scale;

        internal bool WantsUpdates=>ready || controller.SuspensionNear(target);
        internal Rigidbody PhysicalBody=>chassis;

        internal void Initialize(PrototypeController owner)
        {
            controller=owner;
            scale=transform.lossyScale.x;
            width=Mathf.Max(.035f,scale*.23f);
            length=Mathf.Max(.045f,scale*.27f);
        }

        private void CreateChassis()
        {
            var proxy=new GameObject("PhysX · gefederter Fahrzeugkörper");
            proxy.transform.SetParent(transform.parent,false);
            chassis=proxy.AddComponent<Rigidbody>();
            chassis.useGravity=false;
            chassis.detectCollisions=false;
            chassis.mass=1;
            chassis.inertiaTensor=new Vector3(.045f,.06f,.045f);
            chassis.inertiaTensorRotation=Quaternion.identity;
            chassis.maxAngularVelocity=4;
            chassis.linearDamping=1;
            chassis.angularDamping=3;
            chassis.isKinematic=true;
        }

        internal Matrix4x4 SurfaceFrame(Matrix4x4 rigid)
        {
            target=rigid.MultiplyPoint3x4(transform.position);
            heading=rigid.rotation*transform.rotation;
            if(!isActiveAndEnabled || !controller.SuspensionNear(target) || target.sqrMagnitude<1)
            {
                if(chassis!=null && !chassis.isKinematic)chassis.isKinematic=true;
                ready=false;
                return rigid;
            }
            if(chassis==null)CreateChassis();
            if(!ready || Vector3.Distance(target,physicalTarget)>1.5f)
            {
                chassis.isKinematic=true;
                chassis.position=physicalTarget=target;
                chassis.rotation=physicalHeading=heading;
                chassis.isKinematic=false;
                chassis.linearVelocity=Vector3.zero;chassis.angularVelocity=Vector3.zero;
                ready=true;
            }
            var up=target.normalized;
            float heave=Mathf.Clamp(Vector3.Dot(chassis.position-physicalTarget,up),-.025f*scale,.16f*scale);
            var tilt=chassis.rotation*Quaternion.Inverse(physicalHeading);
            tilt=Quaternion.RotateTowards(Quaternion.identity,tilt,12);
            return Matrix4x4.TRS(target+up*heave,tilt,Vector3.one)*Matrix4x4.Translate(-target)*rigid;
        }

        private void FixedUpdate()
        {
            if(!ready || chassis==null || chassis.isKinematic || !controller.SuspensionNear(target))return;
            var radial=target.normalized;
            float heave=Mathf.Clamp(Vector3.Dot(chassis.position-physicalTarget,physicalTarget.normalized),-.025f*scale,.16f*scale);
            var relative=chassis.rotation*Quaternion.Inverse(physicalHeading);
            chassis.position=target+radial*heave;
            chassis.rotation=Quaternion.RotateTowards(Quaternion.identity,relative,12)*heading;
            chassis.linearVelocity=radial*Vector3.Dot(chassis.linearVelocity,radial);
            chassis.angularVelocity=Vector3.ProjectOnPlane(chassis.angularVelocity,radial);
            physicalTarget=target;physicalHeading=heading;

            // Probe the terrain collider at the four track/wheel corners. Existing
            // bridge and garage height constraints are the lower bound for the chassis.
            const float gravity=9.81f, stiffness=100, damping=12;
            chassis.AddForce(-radial*gravity,ForceMode.Acceleration);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
            {
                var corner=new Vector3(x*width,0,z*length);
                var desired=target+heading*corner;
                var point=chassis.position+chassis.rotation*corner;
                float correction=0;
                var ray=new Ray(desired+radial*.5f,-radial);
                if(controller.SurfaceNavigationHit(ray,out var contact))
                {
                    float height=Vector3.Dot(contact.point-desired,radial);
                    // Ignore the sea bed below a bridge while keeping modest relief.
                    if(height>-.10f*scale)correction=Mathf.Clamp(height,-.025f*scale,.06f*scale);
                }
                // Fallen stems remain traversable. Their rounded local cross-section
                // raises each contact independently, so the hull rocks as the tracks pass.
                correction+=controller.FallenTrunkSupport(desired);
                float error=correction-Vector3.Dot(point-desired,radial);
                float speed=Vector3.Dot(chassis.GetPointVelocity(point),radial);
                float force=Mathf.Clamp(gravity+stiffness*error-damping*speed,0,25)*.25f;
                chassis.AddForceAtPosition(radial*force,point,ForceMode.Force);
            }
        }

        private void OnDisable()
        {
            ready=false;
            if(chassis!=null)chassis.isKinematic=true;
        }

        private void OnDestroy()
        {
            if(chassis!=null)Destroy(chassis.gameObject);
        }
    }

    public sealed partial class PrototypeController
    {
        internal bool GroundPhysicsPaused=>simulation.State.Paused;
        internal bool LocalSuspensionActive => surfacePlanet!=null && openPlanetId!=0 &&
            !AtmosphereSurface && !StrategicZoom && !GroundPhysicsPaused;

        internal float FallenTrunkSupport(Vector3 worldPoint)
        {
            if(surfacePlanet==null)return 0;
            var normal=worldPoint.normalized;
            return (float)GroundScenery.FallenTrunkHeight(surfacePlanet,new GlobeDirection(normal.x,normal.y,normal.z));
        }

        internal bool SuspensionNear(Vector3 worldPoint)
        {
            if(!LocalSuspensionActive)return false;
            Vector3 pixel=sceneCamera.WorldToViewportPoint(worldPoint);
            return pixel.z>0 && pixel.x>-.15f && pixel.x<1.15f && pixel.y>-.15f && pixel.y<1.15f &&
                Vector3.Dot(sceneCamera.transform.position-worldPoint,worldPoint)>0;
        }
    }
}