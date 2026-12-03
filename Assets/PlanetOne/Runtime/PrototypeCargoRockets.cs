using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private sealed class RocketView
        {
            public CargoRocket Flight;
            public Transform Body, Flame, LoadingArm;
            public ParticleSystem Exhaust;
            public float Emission;
            public Transform[] Boxes;
            public Vector3[] Mounts;
        }

        private readonly Dictionary<long,RocketView> rocketViews=new Dictionary<long,RocketView>();
        private readonly Dictionary<long,Transform> cargoDocks=new Dictionary<long,Transform>();
        private readonly HashSet<long> visibleDocks=new HashSet<long>();
        private readonly List<long> retiredRockets=new List<long>();
        private static readonly Color[] crateColors={new Color(.49f,.65f,.29f),new Color(.65f,.43f,.27f),
            new Color(.56f,.67f,.72f),new Color(.96f,.55f,.15f),new Color(.62f,.36f,.81f),new Color(.17f,.69f,.70f),new Color(.54f,.75f,.91f)};

        private RocketView BuildRocket(Transform parent,CargoRocket flight)
        {
            var body=ColonyGroup(parent,"Transportrakete",Vector3.zero);
            var hull=HullPart(body,new Vector3(0,.35f,0),new Vector3(.21f,.21f,.62f),Hull);
            hull.localRotation=Quaternion.Euler(-90,0,0);
            Part(body,"Frachtring",new Vector3(0,.30f,0),new Vector3(.28f,.045f,.28f),Trim,PrimitiveType.Cylinder);
            for(int i=0;i<3;i++)
            {
                float a=i*Mathf.PI*2/3;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                Rod(body,"Landebein",radial*.07f+Vector3.up*.21f,radial*.19f,.032f,Steel);
                Part(body,"Landeteller",radial*.19f,new Vector3(.068f,.012f,.068f),Industrial);
            }
            if(flight.Descending)
                Part(body,"Hitzeschild",Vector3.up*.12f,new Vector3(.35f,.036f,.35f),Steel,PrimitiveType.Cylinder);
            Rod(body,"Düsenring",Vector3.up*.045f,Vector3.up*.12f,.15f,Steel);
            var flame=Part(body,"Abgasstrahl",Vector3.down*.075f,new Vector3(.085f,.27f,.085f),Cyan,PrimitiveType.Sphere);
            var boxes=new List<Transform>();var mounts=new List<Vector3>();
            for(int r=0;r<flight.Manifest.Length;r++)
            {
                int count=Mathf.Clamp((flight.Manifest[r]+5)/6,0,6);
                for(int i=0;i<count;i++)
                {
                    int slot=boxes.Count;
                    float a=slot%5*Mathf.PI*2/5;
                    var mount=new Vector3(Mathf.Cos(a)*.118f,.21f+slot/5*.105f,Mathf.Sin(a)*.118f);
                    mounts.Add(mount);
                    var box=Part(body,Definitions.ResourceName((ResourceKind)r),mount,new Vector3(.11f,.093f,.10f),crateColors[r]);
                    box.localRotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg,0);
                    boxes.Add(box);
                }
            }
            return new RocketView{Flight=flight,Body=body,Flame=flame,Exhaust=ModelParticles(body,"Triebwerksabgas",32),Boxes=boxes.ToArray(),Mounts=mounts.ToArray()};
        }

        private Vector3 DockPosition(PlanetState planet,BuildingState port)
        {
            Transform planetView=planetViews[planet.Id];
            float angle=(port.X*19+port.Y*13)*Mathf.Deg2Rad;
            var radial=new Vector3(Mathf.Cos(angle),.65f,Mathf.Sin(angle)).normalized;
            return planetView.position+radial*(PlanetDiameter(planet)*.5f+1.5f)+Vector3.up*.65f;
        }

        private void UpdateCargoDocks()
        {
            if(openPlanetId!=0)return;
            visibleDocks.Clear();
            foreach(var planet in simulation.State.Planets)
            {
                if(!simulation.IsPlanetVisible(PlayerFactionId,planet.Id))continue;
                foreach(var port in planet.Buildings)
                {
                    if(port.Kind!=BuildingKind.Spaceport || !port.Built || port.Destroyed || port.Deconstructing ||
                        (GameSimulation.BuildingOwner(planet,port)!=PlayerFactionId && !simulation.IsCellVisible(planet,PlayerFactionId,port.X,port.Y)))continue;
                    Transform dock;
                    if(!cargoDocks.TryGetValue(port.Id,out dock) || dock==null)
                    {
                        dock=ColonyGroup(spaceRoot,"Orbitaler Frachthafen",Vector3.zero);
                        HullPart(dock,Vector3.zero,new Vector3(.39f,.18f,.64f),Hull);
                        for(int side=-1;side<=1;side+=2)
                        {
                            Rod(dock,"Dockausleger",new Vector3(0,0,-.17f),new Vector3(side*.55f,0,-.17f),.055f,Steel);
                            for(int i=0;i<3;i++)Part(dock,"Solarfeld",new Vector3(side*(.29f+i*.105f),0,-.17f),new Vector3(.096f,.026f,.32f),Trim);
                            Rod(dock,"Anlegegabel",new Vector3(side*.15f,.04f,.12f),new Vector3(side*.15f,.04f,.43f),.052f,Industrial);
                        }
                        cargoDocks[port.Id]=dock;
                    }
                    visibleDocks.Add(port.Id);
                    dock.position=DockPosition(planet,port);
                    if(!dock.gameObject.activeSelf)dock.gameObject.SetActive(true);
                }
            }
            foreach(var pair in cargoDocks)
                if(!visibleDocks.Contains(pair.Key) && pair.Value!=null && pair.Value.gameObject.activeSelf)pair.Value.gameObject.SetActive(false);
        }

        internal Transform CargoRocketModel(long shipId)
        {
            RocketView view;
            return rocketViews.TryGetValue(shipId,out view) && view.Body!=null && view.Body.gameObject.activeInHierarchy ? view.Body : null;
        }

        private bool PickCargoDock(Vector2 point)
        {
            foreach(var entry in cargoDocks)
            {
                var dock=entry.Value;
                if(dock==null || !dock.gameObject.activeInHierarchy)continue;
                var p=sceneCamera.WorldToScreenPoint(dock.position);
                if(p.z<=0 || Vector2.Distance(point,p)>Mathf.Clamp(sceneCamera.pixelHeight*.22f/sceneCamera.orthographicSize,5,20))continue;
                var port=simulation.FindBuilding(entry.Key);
                if(port==null || GameSimulation.BuildingOwner(simulation.FindPlanet(port.PlanetId),port)!=PlayerFactionId)continue;
                chosenPort=port.Id;SetSpaceWorkspace(2);return true;
            }
            return false;
        }

        private void UpdateCargoRockets()
        {
            UpdateCargoDocks();
            retiredRockets.Clear();retiredRockets.AddRange(rocketViews.Keys);
            foreach(var ship in simulation.State.Ships)
            {
                var flight=ship.Rocket;
                if(flight==null || flight.Waiting)continue;
                var planet=simulation.FindPlanet(flight.PlanetId);
                var port=simulation.FindBuilding(flight.PortId);
                bool surface=openPlanetId!=0;
                if(port==null || (surface ? openPlanetId!=planet.Id || surfaceRoot==null || !buildingViews.ContainsKey(port.Id) :
                    !planetViews.ContainsKey(planet.Id)))continue;
                if(ship.OwnerId!=PlayerFactionId && (surface ? !simulation.IsCellVisible(planet,PlayerFactionId,port.X,port.Y) :
                    !simulation.IsShipVisible(PlayerFactionId,ship) || !simulation.IsPlanetVisible(PlayerFactionId,planet.Id)))continue;
                Transform parent=surface?surfaceRoot:spaceRoot;
                RocketView view;
                if(!rocketViews.TryGetValue(ship.Id,out view) || view.Body==null || view.Body.parent!=parent || view.Flight!=flight)
                {
                    if(view!=null && view.Body!=null)Destroy(view.Body.gameObject);
                    rocketViews[ship.Id]=view=BuildRocket(parent,flight);
                }
                retiredRockets.Remove(ship.Id);
                float t=Mathf.Clamp01((flight.Ticks-1+MovementInterpolation)/flight.Duration);
                float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.8f,t));
                float height=flight.Descending?1-travel:travel;
                bool visible=surface?height<.62f:height>.22f;
                view.Body.gameObject.SetActive(visible);
                if(!visible)continue;
                var body=view.Body;
                if(surface)
                {
                    if(view.LoadingArm==null)view.LoadingArm=buildingViews[port.Id].Find("Verladearm");
                    if(view.LoadingArm!=null)
                    {
                        float service=t<.2f ? Mathf.Sin(t/.2f*Mathf.PI) : t>.8f ? Mathf.Sin((1-t)/.2f*Mathf.PI) : 0;
                        view.LoadingArm.localRotation=Quaternion.Euler(0,service*53,0);
                    }
                    var pad=buildingViews[port.Id].TransformPoint(new Vector3(0,.11f,.12f));
                    float h=height/.62f;
                    body.position=pad+new Vector3(h*h*2.7f,h*7.5f,h*h*.9f);
                    body.rotation=Quaternion.AngleAxis(-h*25,Vector3.forward);
                    body.localScale=Vector3.one*Mathf.Lerp(1,.48f,h);
                }
                else
                {
                    var center=planetViews[planet.Id].position;
                    var dock=DockPosition(planet,port);
                    var start=center+(dock-center).normalized*(PlanetDiameter(planet)*.5f);
                    Transform vessel;
                    var end=(shipViews.TryGetValue(ship.Id,out vessel) && vessel!=null && vessel.gameObject.activeSelf ?
                        vessel.position : SpacePosition(ship.X,ship.Y,ShipDisplayHeight))+Vector3.up*.23f;
                    float u=Mathf.InverseLerp(.22f,1,height);
                    // A quadratic approach clears the planet and passes through the orbital dock at halfway.
                    var control=2*dock-(start+end)*.5f;
                    body.position=Vector3.Lerp(Vector3.Lerp(start,control,u),Vector3.Lerp(control,end,u),u);
                    var tangent=Vector3.Lerp(control-start,end-control,u);
                    body.rotation=tangent.sqrMagnitude>.0001f?Quaternion.FromToRotation(Vector3.up,tangent):Quaternion.identity;
                    body.localScale=Vector3.one*.64f;
                }
                bool thrust=t>.19f && t<.81f;
                view.Flame.gameObject.SetActive(thrust);
                float dt=AnimationDelta;
                if(dt>0)
                {
                    view.Exhaust.Simulate(dt,false,false,false);
                    if(thrust)view.Emission+=dt*28;
                    while(view.Emission>=1)
                    {
                        view.Emission--;
                        var jet=new ParticleSystem.EmitParams{position=Vector3.down*.04f,velocity=Vector3.down*1.6f,
                            startLifetime=.24f,startSize=.13f,startColor=new Color(.35f,.79f,1,.75f)};
                        view.Exhaust.Emit(jet,1);
                    }
                }
                float handling=t<.2f ? (flight.Returning?1:t/.2f) : t>.8f ? (1-t)/.2f : 1;
                for(int i=0;i<view.Boxes.Length;i++)
                {
                    float packed=Mathf.SmoothStep(0,1,Mathf.Clamp01(handling*view.Boxes.Length-i));
                    var mount=view.Mounts[i];
                    var pallet=new Vector3(-.34f+(i%2)*.09f,.055f+(i/4)*.09f,-.08f+(i/2%2)*.10f);
                    view.Boxes[i].localPosition=Vector3.Lerp(pallet,mount,packed)+Vector3.up*(Mathf.Sin(packed*Mathf.PI)*.11f);
                }
            }
            foreach(long id in retiredRockets)
            {
                if(rocketViews[id].LoadingArm!=null)rocketViews[id].LoadingArm.localRotation=Quaternion.identity;
                if(rocketViews[id].Body!=null)Destroy(rocketViews[id].Body.gameObject);
                rocketViews.Remove(id);
            }
        }

        internal void FocusRocket(CargoRocket flight)
        {
            var port=simulation.FindBuilding(flight.PortId);
            if(port==null)return;
            if(openPlanetId==0)
            {
                spaceZoom=4.8f;
                SetSpaceFocus(DockPosition(simulation.FindPlanet(flight.PlanetId),port));
            }
            else if(openPlanetId==flight.PlanetId)
            {
                surfaceZoom=2.7f;
                SetSurfaceFocus(SurfacePosition(port.X,0,port.Y));
            }
        }

        private void DrawPadManifest(BuildingState port)
        {
            foreach(var ship in simulation.State.Ships)
            {
                var flight=ship.Rocket;
                if(flight==null || flight.PortId!=port.Id)continue;
                string phase=flight.Waiting?"Wartet auf die Rampe":flight.Progress<.2?"Beladung":flight.Progress>.8?"Entladung":flight.Descending?"Sinkflug":"Aufstieg";
                GUILayout.Label(phase+" · "+(flight.Descending?"zur Startrampe":"zum Orbitaldock")+" · "+GoodsText(flight.Manifest),smallStyle);
                if(WorkspaceButton("Flug ansehen"))FocusRocket(flight);
            }
        }
    }
}
