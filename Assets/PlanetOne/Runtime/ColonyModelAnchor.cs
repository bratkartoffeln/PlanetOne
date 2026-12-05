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
        private readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        private static readonly int Rigid=Shader.PropertyToID("_ColonyRigid");
        private static readonly int ModelFrame=Shader.PropertyToID("_ColonyModelFrame");
        internal void Initialize(PrototypeController owner,bool groundMotion,bool radial,bool moves)
        {
            controller=owner;mobileGround=groundMotion;airborne=radial;enabled=moves;
            RefreshParts();
        }
        internal void RefreshParts()
        {
            parts=System.Array.FindAll(GetComponentsInChildren<Renderer>(true),r=>!(r is ParticleSystemRenderer) && r.GetComponentInParent<ColonyWallSpan>()==null);
            dirty=true;Apply();
        }
        internal Matrix4x4 Frame {get{Apply();return frame;}}
        private void LateUpdate(){Apply();}
        private void Apply()
        {
            var position=transform.position;var rotation=transform.rotation;
            if(!dirty && position.Equals(previousPosition) && rotation.Equals(previousRotation))return;
            frame=controller.ColonyModelFrame(position,rotation,mobileGround,airborne);
            foreach(var part in parts)
            {
                if(part==null)continue;
                part.GetPropertyBlock(block);block.SetFloat(Rigid,1);block.SetMatrix(ModelFrame,frame);part.SetPropertyBlock(block);
            }
            previousPosition=position;previousRotation=rotation;dirty=false;
        }
    }

    // Connecting spans meet the actual boundary shared with the neighbouring wall.
    internal sealed class ColonyWallSpan:MonoBehaviour {}
}
