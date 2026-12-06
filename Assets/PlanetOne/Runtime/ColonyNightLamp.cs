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

        private Material nightGlass;
        private void BuildNightWindows(Transform root,BuildingKind kind)
        {
            // Sample the uppermost actual roof at each lamp position. Stacked armour
            // plates and cylindrical command decks can hide lights attached to a box beneath them.
            if(kind==BuildingKind.Wall)return;
            var parts=root.GetComponentsInChildren<MeshFilter>();
            var anchor=ColonyModelFrame(root.position,Quaternion.identity,false,AtmosphereSurface);
            var vertices=new Vector3[12];var triangles=new int[18];
            var tops=new float[]{float.MinValue,float.MinValue,float.MinValue};
            var nearest=new float[]{float.MaxValue,float.MaxValue,float.MaxValue};
            var contacts=new Vector3[3];var normals=new Vector3[3];
            var props=new MaterialPropertyBlock();
            var buffers=new System.Collections.Generic.Dictionary<Mesh,(Vector3[] points,int[] faces)>();
            var spots=new[]{new Vector2(-.21f,-.09f),new Vector2(.19f,-.12f),new Vector2(.03f,.20f)};
            if(kind==BuildingKind.Wall || kind==BuildingKind.Gate || kind==BuildingKind.Bridge)
                spots=new[]{new Vector2(-.24f,0),new Vector2(.06f,.08f),new Vector2(.24f,0)};
            if(kind==BuildingKind.SolarPlant)
            {
                var rim=FoundationCorners(root);
                for(int i=0;i<spots.Length;i++)
                {
                    int j=i*rim.Length/3;
                    var edge=(rim[j]+rim[(j+1)%rim.Length])*.46f;
                    spots[i]=new Vector2(edge.x,edge.z);
                }
            }
            foreach(var part in parts)
            {
                if(kind==BuildingKind.SolarPlant && part.name!="Fundament")continue;
                var surface=part.sharedMesh;
                if(surface==null || !surface.isReadable || part.GetComponentInParent<RollingDoor>()!=null)continue;
                var matrix=root.worldToLocalMatrix*part.transform.localToWorldMatrix;
                if(part.GetComponentInParent<ColonyWallSpan>()!=null)
                {
                    part.GetComponent<Renderer>().GetPropertyBlock(props);
                    matrix=root.worldToLocalMatrix*anchor.inverse*props.GetMatrix("_ColonyModelFrame")*part.transform.localToWorldMatrix;
                }
                if(!buffers.TryGetValue(surface,out var buffer))
                    buffers[surface]=buffer=(surface.vertices,surface.triangles);
                var points=new Vector3[buffer.points.Length];
                for(int v=0;v<points.Length;v++)points[v]=matrix.MultiplyPoint3x4(buffer.points[v]);
                for(int t=0;t<buffer.faces.Length;t+=3)
                {
                    var first=points[buffer.faces[t]];var e=points[buffer.faces[t+1]]-first;var f=points[buffer.faces[t+2]]-first;
                    var normal=Vector3.Cross(e,f);
                    if(normal.y<.000001f)continue;
                    float det=-normal.y;
                    for(int i=0;i<spots.Length;i++)
                    {
                        float x=spots[i].x-first.x,z=spots[i].y-first.z;
                        float u=(x*f.z-z*f.x)/det,v=(e.x*z-e.z*x)/det;
                        bool inside=u>=0 && v>=0 && u+v<=1;
                        var pos=inside?first+e*u+f*v:first+(e+f)/3;
                        float gap=inside?0:(new Vector2(pos.x,pos.z)-spots[i]).sqrMagnitude;
                        if(gap>nearest[i] || gap==nearest[i] && pos.y<=tops[i])continue;
                        nearest[i]=gap;tops[i]=pos.y;contacts[i]=pos;normals[i]=normal.normalized;
                    }
                }
            }
            var fitting=new GameObject("Nachtleuchten").transform;fitting.SetParent(root,false);
            for(int i=0;i<spots.Length;i++)
            {
                var n=normals[i].sqrMagnitude>.5f?normals[i]:Vector3.up;
                var center=contacts[i]+n*.008f;
                var across=Vector3.ProjectOnPlane(Vector3.right,n).normalized*.037f;
                var depth=Vector3.Cross(across.normalized,n)*.018f;
                int v=4*i;
                vertices[v]=center-across-depth;vertices[v+1]=center-across+depth;
                vertices[v+2]=center+across+depth;vertices[v+3]=center+across-depth;
                int[] face={v,v+1,v+2,v,v+2,v+3};System.Array.Copy(face,0,triangles,6*i,6);
            }
            var mesh=new Mesh{name="Drei Lichtleisten"};
            mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateBounds();
            fitting.gameObject.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;
            fitting.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            if(nightGlass==null)nightGlass=new Material(Resources.Load<Shader>("ColonyNightGlass"));
            var renderer=fitting.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=nightGlass;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;

        }

        private Transform BuildCourtyardLamp(Transform root,BuildingKind kind)
        {
            if(kind==BuildingKind.SolarPlant)
            {
                var rim=FoundationCorners(root);
                var edge=(rim[0]+rim[1])*.46f;
                return ColonyGroup(root,"Sockelleuchte",new Vector3(edge.x,.065f,edge.z));
            }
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
