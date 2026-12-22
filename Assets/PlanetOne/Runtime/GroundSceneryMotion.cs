using UnityEngine;

namespace PlanetOne.Runtime
{
    internal sealed class GroundSceneryMotion : MonoBehaviour
    {
        private PrototypeController controller;
        private Rigidbody body;
        private Vector3 destination;
        private float timeLeft;
        private bool stone,fragment,frozen;
        private Vector3 savedVelocity,savedSpin;
        internal bool Finished{get;private set;}

        internal void Initialize(PrototypeController owner,bool rolls,bool debris,Vector3 velocity,float radius)
        {
            controller=owner;stone=rolls;fragment=debris;
            gameObject.layer=2;
            if(rolls || debris)
            {
                var collider=gameObject.AddComponent<SphereCollider>();
                collider.radius=radius;
            }
            else
            {
                var collider=gameObject.AddComponent<CapsuleCollider>();
                collider.radius=.065f;collider.height=.70f;
            }
            body=gameObject.AddComponent<Rigidbody>();
            body.useGravity=false;body.mass=rolls?.4f:debris?.08f:1;
            body.linearDamping=rolls?2:.3f;body.angularDamping=1;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity=velocity;
            if(!rolls)body.angularVelocity=transform.forward*3.5f;
            destination=transform.position;timeLeft=rolls?1.1f:debris?1.5f:.85f;
        }

        internal void SetDestination(Vector3 point)
        {
            destination=point;timeLeft=1.1f;Finished=false;
        }

        private void FixedUpdate()
        {
            if(Finished)return;
            if(controller.GroundPhysicsPaused)
            {
                if(!frozen)
                {savedVelocity=body.linearVelocity;savedSpin=body.angularVelocity;body.isKinematic=true;frozen=true;}
                return;
            }
            if(!controller.SuspensionNear(body.position)){Finish();return;}
            if(frozen)
            {body.isKinematic=false;body.linearVelocity=savedVelocity;body.angularVelocity=savedSpin;frozen=false;}
            var radial=body.position.normalized;
            body.AddForce(-radial*9.81f,ForceMode.Acceleration);
            if(stone)
            {
                // Stored contact impulses decide where the stone belongs. PhysX
                // handles its visible acceleration, rolling and collision with relief.
                var offset=Vector3.ProjectOnPlane(destination-body.position,radial);
                var velocity=Vector3.ProjectOnPlane(body.linearVelocity,radial);
                body.AddForce(offset*65-velocity*12,ForceMode.Acceleration);
            }
            timeLeft-=Time.fixedDeltaTime;
            if(timeLeft<=0)Finish();
        }

        private void Finish()
        {
            Finished=true;
            if(fragment)Destroy(gameObject);
            else {body.isKinematic=true;gameObject.SetActive(false);}
        }
    }
}