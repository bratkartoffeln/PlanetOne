using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private readonly Dictionary<long,int> wallShapes=new Dictionary<long,int>();
        private static bool IsFortification(BuildingKind kind)=>kind==BuildingKind.Wall || kind==BuildingKind.Gate;
        private static bool HasWallLinks(BuildingKind kind)=>IsFortification(kind) || Definitions.IsTower(kind);

        private int WallShape(PlanetState p,int x,int y,int owner,BuildingKind kind,SurfaceSite site)
        {
            int hash=unchecked((int)kind*31+(site?.Yaw.GetHashCode()??0));
            foreach(var b in GameSimulation.FortificationNeighbours(p,x,y,site,owner,!Definitions.IsTower(kind)))
                hash=unchecked(hash*31+b.Id.GetHashCode()+(int)b.Kind*17);
            return hash;
        }

        private int previousWallLayout;
        private static int WallLayout(PlanetState p)
        {
            int hash=p.Id;
            foreach(var b in p.Buildings)
                if(HasWallLinks(b.Kind) && !b.Destroyed)
                    hash=unchecked(hash*31+b.Id.GetHashCode()+b.X*31+b.Y*67+(int)b.Kind*17+
                        GameSimulation.BuildingOwner(p,b)+(b.Site?.OffsetX.GetHashCode()??0)+(b.Site?.OffsetZ.GetHashCode()??0)+(b.Site?.Yaw.GetHashCode()??0));
            return hash;
        }

        private void BuildConnectedWall(Transform root,BuildingKind kind,int x,int y,int owner,SurfaceSite site,bool preview=false)
        {
            var p=surfacePlanet;
            var at=SurfaceSite.Position(x,y,site);
            var center=TerrainPoint(new Vector3((float)at.X,0,(float)at.Y));
            var frame=ColonyModelFrame(root.position,Quaternion.identity,false,AtmosphereSurface)*root.localToWorldMatrix;
            var up=center.normalized;
            var axis=frame.MultiplyVector(Vector3.right).normalized;
            var neighbours=GameSimulation.FortificationNeighbours(p,x,y,site,owner,!Definitions.IsTower(kind));
            if(kind==BuildingKind.Gate)
            {
                if(neighbours.Count>0)
                {
                    var course=GameSimulation.GateWallDirection(p,x,y,site,neighbours);
                    axis=new Vector3((float)course.X,(float)course.Y,(float)course.Z);
                }
                var gate=ColonyGroup(root,"Ausgerichtetes Tor",Vector3.zero);
                var local=frame.inverse.MultiplyVector(axis);
                gate.localRotation=Quaternion.FromToRotation(Vector3.right,Vector3.ProjectOnPlane(local,Vector3.up).normalized);
                ColonyGate(gate);
            }
            if(neighbours.Count==0 && !Definitions.IsTower(kind))
            {
                for(int sign=-1;sign<=1;sign+=2)
                    WallArm(root,center+axis*(kind==BuildingKind.Gate?sign*(float)GameSimulation.GatePostOffset:0),center+axis*(sign*.44f));
            }
            foreach(var b in neighbours)
            {
                var point=SurfaceSite.Position(b.X,b.Y,b.Site);
                var other=TerrainPoint(new Vector3((float)point.X,0,(float)point.Y));
                var direction=Vector3.ProjectOnPlane(other-center,up).normalized;
                var start=kind==BuildingKind.Gate?center+axis*(Mathf.Sign(Vector3.Dot(direction,axis))*(float)GameSimulation.GatePostOffset):
                    Definitions.IsTower(kind)?center+direction*.23f:center;
                var shared=Vector3.Slerp(center,other,.5f);
                var end=preview?Vector3.MoveTowards(other,center,Definitions.IsTower(b.Kind)?.23f:b.Kind==BuildingKind.Gate?(float)GameSimulation.GatePostOffset:0):shared;
                WallArm(root,start,end);
            }
        }

        private void WallArm(Transform root,Vector3 start,Vector3 end)
        {
            float length=Vector3.Distance(start,end);
            if(length<.01f)return;
            var arm=ColonyGroup(root,"Verbundene Mauer",Vector3.zero);
            arm.gameObject.AddComponent<ColonyWallSpan>();
            var properties=new MaterialPropertyBlock();
            int sections=Mathf.Max(1,Mathf.CeilToInt(length/.48f));
            Vector3 Ground(float t)
            {
                var n=Vector3.Slerp(start,end,t).normalized;
                var at=PlanetGeography.SurfacePoint(surfacePlanet,new GlobeDirection(n.x,n.y,n.z));
                return TerrainPoint(new Vector3((float)at.X,0,(float)at.Y));
            }
            var first=Ground(0);
            for(int i=1;i<=sections;i++)
            {
                var last=Ground(i/(float)sections);var delta=last-first;
                if(delta.sqrMagnitude<.000001f)continue;
                var top=Vector3.ProjectOnPlane((first+last).normalized,delta).normalized;
                var rotation=Quaternion.LookRotation(delta,top);
                void Panel(string name,float width,float height,float level,Color color,bool lamp=false)
                {
                    var size=new Vector3(width,height,lamp?Mathf.Min(.17f,delta.magnitude*.55f):delta.magnitude+.012f);
                    var part=Part(arm,name,Vector3.up*level,size,color);
                    var renderer=part.GetComponent<Renderer>();
                    if(lamp)
                    {
                        if(nightGlass==null)nightGlass=new Material(Resources.Load<Shader>("ColonyNightGlass"));
                        renderer.sharedMaterial=nightGlass;
                    }
                    renderer.GetPropertyBlock(properties);
                    var pose=Matrix4x4.TRS((first+last)*.5f+top*level,rotation,size);
                    properties.SetFloat("_ColonyRigid",1);
                    properties.SetMatrix("_ColonyModelFrame",pose*part.worldToLocalMatrix);
                    renderer.SetPropertyBlock(properties);
                    var bounds=ColonyModelAnchor.TransformBounds(renderer.localBounds,pose);
                    bounds.Expand(.03f);renderer.bounds=bounds;
                }
                Panel("Mauerfeld",.11f,.52f,.18f,Hull);
                Panel("Mauerabschluss",.14f,.04f,.43f,Trim);
                Panel("Lichtleiste auf der Mauerkrone",.046f,.008f,.455f,Amber,true);
                first=last;
            }
        }
    }
}
