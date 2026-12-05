using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    // Colony models are bent onto the globe by their vertex shader. A Unity light
    // needs the same rigid frame explicitly so its beam lands on the visible ground.
    internal sealed class ColonyNightLamp : MonoBehaviour
    {
        private PrototypeController controller;
        private ColonyModelAnchor anchor;
        private Light lamp;
        private Transform socket;
        private BuildingState building;
        private float power;

        internal void Initialize(PrototypeController owner,Transform fitting,BuildingState structure,bool infantry)
        {
            controller=owner;socket=fitting;building=structure;
            anchor=GetComponent<ColonyModelAnchor>();
            var emitter=new GameObject(building!=null?"Vorplatzbeleuchtung":infantry?"Helmlicht":"Fahrlicht");
            emitter.transform.SetParent(transform,false);
            lamp=emitter.AddComponent<Light>();
            lamp.enabled=false;lamp.renderMode=LightRenderMode.ForcePixel;lamp.cullingMask=1;lamp.shadows=LightShadows.None;
            lamp.type=building!=null?LightType.Point:LightType.Spot;
            lamp.range=building!=null?1.65f:infantry?1.15f:2.20f;
            lamp.spotAngle=infantry?54:64;lamp.innerSpotAngle=infantry?26:34;
            lamp.color=building!=null?new Color(1,.73f,.43f):infantry?new Color(.75f,.86f,1):new Color(1,.92f,.74f);
            power=building!=null?2.3f:infantry?3.2f:4.2f;
        }

        private void LateUpdate()
        {
            var frame=anchor.Frame;
            var position=frame.MultiplyPoint3x4(socket.position);
            float solarHeight=Vector3.Dot(position.normalized,controller.ColonySunDirection);
            float night=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.18f,.12f,solarHeight));
            lamp.enabled=night>.015f && (building==null || building.Built && !building.Destroyed) &&
                controller.NightLampInView(position,lamp.range);
            if(!lamp.enabled)return;
            lamp.intensity=power*night;
            Vector3 direction=frame.MultiplyVector(socket.forward*.92f-socket.up*.40f);
            lamp.transform.SetPositionAndRotation(position,Quaternion.LookRotation(direction,position.normalized));
        }
    }

    public sealed partial class PrototypeController
    {
        internal bool NightLampInView(Vector3 position,float range)
        {
            if(Vector3.Dot(position,-sceneCamera.transform.forward)<-range)return false;
            var uv=sceneCamera.WorldToViewportPoint(position);
            float dy=range/(2*sceneCamera.orthographicSize),dx=dy/sceneCamera.aspect;
            return uv.z>0 && uv.x>-dx && uv.x<1+dx && uv.y>-dy && uv.y<1+dy;
        }

        private Transform BuildCourtyardLamp(Transform root)
        {
            var foot=new Vector3(.35f,.04f,-.27f);
            var top=foot+Vector3.up*.39f;
            Rod(root,"Laternenmast",foot,top,.018f,Steel);
            var head=top+Vector3.back*.05f;
            Rod(root,"Ausleger",top,head,.016f,Steel);
            return Part(root,"Hoflaterne",head,new Vector3(.066f,.032f,.070f),Amber);
        }

        private void FitHeadlight(Transform root,bool infantry)
        {
            var torso=infantry?root.Find("Oberkörper"):null;
            var holder=torso!=null?torso:root;
            var offset=torso!=null?new Vector3(.046f,.285f,.077f):new Vector3(0,.22f,.33f);
            var socket=ColonyGroup(holder,infantry?"Helmlampe":"Frontscheinwerfer",offset);
            root.gameObject.AddComponent<ColonyNightLamp>().Initialize(this,socket,null,infantry);
        }
    }
}
