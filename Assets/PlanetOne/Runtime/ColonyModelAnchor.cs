using UnityEngine;

namespace PlanetOne.Runtime
{
    // One rigid change of coordinates for the whole hierarchy, including animated children.
    internal sealed class ColonyModelAnchor : MonoBehaviour
    {
        private PrototypeController controller;
        private Renderer[] parts;
        private bool mobileGround, airborne, dirty=true;
        private Quaternion previousRotation;
        private Vector3 previousPosition;
        private Matrix4x4 frame;
        private float modelRadius;
        private GroundVehicleSuspension suspension;
        private int computedFrame=-1;
        private readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        private static readonly int Rigid=Shader.PropertyToID("_ColonyRigid");
        private static readonly int ModelFrame=Shader.PropertyToID("_ColonyModelFrame");
        internal void Initialize(PrototypeController owner,bool groundMotion,bool radial,bool moves)
        {
            controller=owner;mobileGround=groundMotion;airborne=radial;enabled=moves;
            suspension=GetComponent<GroundVehicleSuspension>();
            RefreshParts();
        }
        internal void RefreshParts()
        {
            parts=System.Array.FindAll(GetComponentsInChildren<Renderer>(true),r=>!(r is ParticleSystemRenderer) && r.GetComponentInParent<ColonyWallSpan>()==null);
            modelRadius=.1f;
            foreach(var part in parts)
            {
                var bounds=TransformBounds(part.localBounds,part.localToWorldMatrix);
                modelRadius=Mathf.Max(modelRadius,Vector3.Distance(bounds.center,transform.position)+bounds.extents.magnitude);
            }
            // Include the complete rotating turret, opening door and flag motion.
            modelRadius=modelRadius*1.12f+.2f;
            dirty=true;Apply();
        }
        internal Matrix4x4 Frame {get{Apply();return frame;}}
        internal static Bounds TransformBounds(Bounds local,Matrix4x4 matrix)
        {
            var x=matrix.MultiplyVector(Vector3.right*local.extents.x);
            var y=matrix.MultiplyVector(Vector3.up*local.extents.y);
            var z=matrix.MultiplyVector(Vector3.forward*local.extents.z);
            var extents=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),
                Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
            return new Bounds(matrix.MultiplyPoint3x4(local.center),extents*2);
        }
        private void LateUpdate(){Apply();}
        private void Apply()
        {
            var position=transform.position;var rotation=transform.rotation;
            if(!dirty && position.Equals(previousPosition) && rotation.Equals(previousRotation) &&
                (suspension==null || !suspension.WantsUpdates || computedFrame==Time.frameCount))return;
            computedFrame=Time.frameCount;
            frame=controller.ColonyModelFrame(position,rotation,mobileGround,airborne);
            if(suspension!=null)frame=suspension.SurfaceFrame(frame);
            var worldBounds=new Bounds(frame.MultiplyPoint3x4(position),Vector3.one*(2*modelRadius));
            foreach(var part in parts)
            {
                if(part==null)continue;
                // The GPU places these vertices on the globe, so Unity's CPU
                // shadow caster culling needs the corresponding world bounds.
                part.bounds=worldBounds;
                part.GetPropertyBlock(block);block.SetFloat(Rigid,1);block.SetMatrix(ModelFrame,frame);part.SetPropertyBlock(block);
            }
            previousPosition=position;previousRotation=rotation;dirty=false;
        }
    }

    // Connecting spans meet the actual boundary shared with the neighbouring wall.
    internal sealed class ColonyWallSpan:MonoBehaviour {}
}
