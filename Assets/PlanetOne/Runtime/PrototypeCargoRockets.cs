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
            public int[] Manifest;
            public Transform Group, Body, Flame, LoadingArm;
            public Transform LeftDoor, RightDoor;
            public ParticleSystem Atmosphere;
            public ParticleSystem.Particle[] Puffs;
            public ParticleSystem Exhaust;
            public ColonyModelAnchor Anchor;
            public Vector3? SurfacePad;
            public float Emission;
            public float PreviousProgress=-1;
            public Transform[] Boxes;
            public Vector3[] Mounts;
        }

        private readonly Dictionary<long,RocketView> rocketViews=new Dictionary<long,RocketView>();
        private readonly Dictionary<long,Transform> cargoDocks=new Dictionary<long,Transform>();
        private readonly HashSet<long> visibleDocks=new HashSet<long>();
        private readonly List<long> retiredRockets=new List<long>();
        private static readonly Color[] crateColors={new Color(.49f,.65f,.29f),new Color(.65f,.43f,.27f),
            new Color(.56f,.67f,.72f),new Color(.96f,.55f,.15f),new Color(.62f,.36f,.81f),new Color(.17f,.69f,.70f),new Color(.54f,.75f,.91f)};

        private CargoRocket followedLaunch;
        private Vector3 launchCameraOffset;
        private const float OrbitalRocketScale=.64f*(float)Definitions.SpaceUnitScale;
        private static readonly Vector3 RocketHatch=new Vector3(.32f,.30f,0);
        private RocketView BuildRocket(Transform parent,CargoRocket flight)
        {
            var group=ColonyGroup(parent,"Warenflug",Vector3.zero);
            var body=ColonyGroup(group,"Transportrakete",Vector3.zero);
            int capacity=CargoRocket.CarrierCapacity(flight.Payload);
            int boosters=capacity==32?0:capacity==64?2:4;
            var hull=HullPart(body,new Vector3(0,.35f+.02f*boosters,0),new Vector3(.21f,.21f,.62f+.04f*boosters),Hull);
            hull.localRotation=Quaternion.Euler(-90,0,0);
            Part(body,"Frachtring",new Vector3(0,.30f,0),new Vector3(.28f,.045f,.28f),Trim,PrimitiveType.Cylinder);
            Part(body,"Frachtbrücke",RocketHatch-new Vector3(.095f,.07f,0),new Vector3(.19f,.024f,.16f),Steel);
            for(int side=-1;side<=1;side+=2)
                Part(body,"Kopplungsschiene",RocketHatch+new Vector3(-.085f,-.044f,side*.075f),new Vector3(.17f,.035f,.022f),Industrial);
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
            var flame=ColonyGroup(body,"Triebwerksflammen",Vector3.zero);
            Part(flame,"Abgasstrahl",Vector3.down*.075f,new Vector3(.085f,.27f,.085f),Cyan,PrimitiveType.Sphere);
            for(int i=0;i<boosters;i++)
            {
                float a=i*2*Mathf.PI/boosters+Mathf.PI*.25f;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.225f;
                var booster=HullPart(body,radial+Vector3.up*.29f,new Vector3(.105f,.105f,.46f),Industrial);
                booster.localRotation=Quaternion.Euler(-90,0,0);
                Rod(body,"Zusatzdüse",radial+Vector3.up*.03f,radial+Vector3.up*.12f,.09f,Steel);
                Part(flame,"Nebenstrahl",radial+Vector3.down*.09f,new Vector3(.07f,.25f,.07f),Cyan,PrimitiveType.Sphere);
            }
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
            if(parent==surfaceRoot)BindColonyModel(body,false,true,true);
            var exhaust=ModelParticles(body,"Triebwerksabgas",32);
            if(parent==surfaceRoot)
            {
                var nozzle=exhaust.main;nozzle.simulationSpace=ParticleSystemSimulationSpace.World;
                nozzle.scalingMode=ParticleSystemScalingMode.Shape;
            }
            var atmosphere=ModelParticles(group,"Startwolke und Kondensstreifen",160);
            var main=atmosphere.main;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var size=atmosphere.sizeOverLifetime;size.enabled=false;
            atmosphere.GetComponent<ParticleSystemRenderer>().sharedMaterial=SmokeBlendMaterial();
            return new RocketView{Flight=flight,Manifest=flight.Manifest,Group=group,Body=body,Flame=flame,Exhaust=exhaust,Atmosphere=atmosphere,Anchor=body.GetComponent<ColonyModelAnchor>(),
                Puffs=new ParticleSystem.Particle[160],Boxes=boxes.ToArray(),Mounts=mounts.ToArray()};
        }

        private Vector3 DockPosition(PlanetState planet,BuildingState port)
        {
            Transform planetView=planetViews[planet.Id];
            return planetView.position+SpacePosition(GameSimulation.PortDockOffset(planet,port));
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
                        dock.localScale=Vector3.one*(float)Definitions.SpaceUnitScale;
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

        private static void SetCargoDoors(RocketView view,float open)
        {
            if(view.LeftDoor==null || view.RightDoor==null)return;
            var offset=Vector3.forward*Mathf.Lerp(.062f,.16f,open);
            view.LeftDoor.localPosition=Vector3.left*.014f-offset;
            view.RightDoor.localPosition=Vector3.left*.014f+offset;
        }

        private bool PickCargoDock(Vector2 point)
        {
            foreach(var entry in cargoDocks)
            {
                var dock=entry.Value;
                if(dock==null || !dock.gameObject.activeInHierarchy)continue;
                var p=WorldScreen(dock.position);
                if(p.z<=0 || Vector2.Distance(point,p)>Mathf.Max(12f,sceneCamera.pixelHeight*.28f*(float)Definitions.SpaceUnitScale/sceneCamera.orthographicSize))continue;
                var port=simulation.FindBuilding(entry.Key);
                if(port==null || GameSimulation.BuildingOwner(simulation.FindPlanet(port.PlanetId),port)!=PlayerFactionId)continue;
                chosenPort=port.Id;SetSpaceWorkspace(2);return true;
            }
            return false;
        }

        private void UpdateCargoRockets()
        {
            UpdateCargoDocks();
            bool tracking=false;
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
                if(!rocketViews.TryGetValue(ship.Id,out view) || view.Body==null || view.Group.parent!=parent || view.Flight!=flight || view.Manifest!=flight.Manifest)
                {
                    if(view!=null && view.Group!=null){SetCargoDoors(view,0);Destroy(view.Group.gameObject);}
                    rocketViews[ship.Id]=view=BuildRocket(parent,flight);
                }
                retiredRockets.Remove(ship.Id);
                bool handlingPaused=!flight.Returning && !port.Operational && (!flight.Loaded || flight.Ticks>=flight.Duration-flight.HandlingTicks);
                double elapsed=handlingPaused?flight.Ticks:flight.RenderTicks(MovementInterpolation);
                float t=Mathf.Clamp01((float)flight.ProgressAt(elapsed));
                float height=RocketAltitude(t,flight.Descending);
                bool visible=surface?height<.999f:height>.22f;
                view.Body.gameObject.SetActive(visible);
                Vector3 pad=Vector3.zero;
                OrbitalApproach approach=default;
                bool atShip=!surface && (flight.Descending?t<=.2f:t>=.8f);
                float handling=t<.2f ? (flight.Returning?1:t/.2f) : t>.8f ? (1-t)/.2f : 1;
                var body=view.Body;
                if(surface)
                {
                    if(view.LoadingArm==null)view.LoadingArm=buildingViews[port.Id].Find("Verladearm");
                    if(view.LoadingArm!=null)
                    {
                        float service=t<.2f ? Mathf.Sin(t/.2f*Mathf.PI) : t>.8f ? Mathf.Sin((1-t)/.2f*Mathf.PI) : 0;
                        view.LoadingArm.localRotation=Quaternion.Euler(0,service*53,0);
                    }
                    if(!view.SurfacePad.HasValue)
                    {
                        var building=buildingViews[port.Id];
                        var deck=building.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(building.TransformPoint(new Vector3(0,.11f,.12f)));
                        var normal=deck.normalized;
                        var at=PlanetGeography.SurfacePoint(planet,new GlobeDirection(normal.x,normal.y,normal.z));
                        view.SurfacePad=new Vector3((float)at.X,(deck.magnitude-globeRadius)/ReliefScale,(float)at.Y);
                    }
                    pad=view.SurfacePad.Value;
                    var displacement=SurfaceLaunchOffset(height);
                    body.position=pad+displacement;
                    var tangent=SurfaceLaunchDirection(pad,height);
                    body.rotation=Quaternion.FromToRotation(Vector3.up,view.Anchor.Frame.inverse.MultiplyVector(tangent));
                    body.localScale=Vector3.one*Mathf.Lerp(1,.55f,height)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,1,height)));
                    if(followedLaunch==flight)
                    {
                        tracking=true;
                        float weight=flight.Descending?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.23f,t)):
                            1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,t));
                        launchCameraOffset=displacement*(.90f*weight);
                        UpdateCamera();
                    }
                }
                else
                {
                    var center=planetViews[planet.Id].position;
                    shipViews.TryGetValue(ship.Id,out var vessel);
                    var position=vessel!=null?vessel.position:SpacePosition(ship.FlightPosition);
                    var rotation=vessel!=null?vessel.rotation:Quaternion.identity;
                    var start=center+(position-center).normalized*(PlanetDiameter(planet)*.5f);
                    approach=new OrbitalApproach(start,position,rotation,ship.Kind);
                    float u=Mathf.InverseLerp(.22f,1,height);
                    body.position=approach.Point(u);
                    body.rotation=approach.Rotation(u,flight.Descending);
                    body.localScale=Vector3.one*OrbitalRocketScale;
                    if(view.LeftDoor==null && vessel!=null)
                    {
                        var hatch=vessel.Find("Frachtschleuse");
                        view.LeftDoor=hatch.Find("Schott links");view.RightDoor=hatch.Find("Schott rechts");
                    }
                    float service=flight.Descending?t/.2f:(t-.8f)/.2f;
                    bool transfer=atShip && !(flight.Descending && flight.Returning);
                    float open=transfer?Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(service,1-service)/.1f)):0;
                    SetCargoDoors(view,open);
                    if(transfer)
                    {
                        float moved=Mathf.InverseLerp(.10f,.90f,service);
                        handling=flight.Descending?moved:1-moved;
                    }
                }
                DrawLaunchAtmosphere(view,elapsed,surface,pad,approach);
                if(surface && !flight.Descending && view.PreviousProgress>=0 && view.PreviousProgress<.20f && t>=.20f && visible)
                    WorldCue(Cue.Rocket,view.Anchor.Frame.MultiplyPoint3x4(body.position),.56f);
                view.PreviousProgress=t;
                if(!visible)continue;
                bool thrust=t>.2f && t<.8f && (surface || height<.93f);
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
                        if(surface)
                        {
                            var frame=view.Anchor.Frame*body.localToWorldMatrix;
                            jet.position=frame.MultiplyPoint3x4(jet.position);
                            jet.velocity=frame.MultiplyVector(jet.velocity);
                            jet.startSize*=body.lossyScale.x;
                        }
                        view.Exhaust.Emit(jet,1);
                    }
                }
                for(int i=0;i<view.Boxes.Length;i++)
                {
                    float packed=Mathf.SmoothStep(0,1,Mathf.Clamp01(handling*view.Boxes.Length-i));
                    var mount=view.Mounts[i];
                    if(!surface)
                    {
                        view.Boxes[i].gameObject.SetActive(packed>0);
                        view.Boxes[i].localPosition=OrbitalContainerPosition(mount,packed);
                        continue;
                    }
                    var pallet=new Vector3(-.34f+(i%2)*.09f,.055f+(i/4)*.09f,-.08f+(i/2%2)*.10f);
                    view.Boxes[i].localPosition=Vector3.Lerp(pallet,mount,packed)+Vector3.up*(Mathf.Sin(packed*Mathf.PI)*.11f);
                }
            }
            if(!tracking && (followedLaunch!=null || launchCameraOffset!=Vector3.zero))
            { followedLaunch=null;launchCameraOffset=Vector3.zero;UpdateCamera(); }
            foreach(long id in retiredRockets)
            {
                if(rocketViews[id].LoadingArm!=null)rocketViews[id].LoadingArm.localRotation=Quaternion.identity;
                SetCargoDoors(rocketViews[id],0);
                if(rocketViews[id].Group!=null)Destroy(rocketViews[id].Group.gameObject);
                rocketViews.Remove(id);
            }
        }

        private static float RocketAltitude(float t,bool descending)
        {
            float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.8f,t));
            return descending?1-travel:travel;
        }

        private static Vector3 SurfaceLaunchOffset(float h) => new Vector3(4*h*h,h*(9+12*h),1.6f*h*h);
        private Vector3 SurfaceLaunchDirection(Vector3 pad,float height)
        {
            const float sample=.002f;
            return (ProjectSurface(pad+SurfaceLaunchOffset(Mathf.Min(1,height+sample)))-
                ProjectSurface(pad+SurfaceLaunchOffset(Mathf.Max(0,height-sample)))).normalized;
        }
        // The last metres are relative to the rendered hull, including its interpolated turn.
        // Pass around the hull on the way to its starboard hatch, even for an approach from port.
        private readonly struct OrbitalApproach
        {
            private readonly Vector3 center,outward,across,berth;
            private readonly Quaternion docked;
            private readonly float startRadius,dockRadius,angle;
            public OrbitalApproach(Vector3 start,Vector3 ship,Quaternion rotation,ShipKind kind)
            {
                outward=rotation*Vector3.right;
                docked=Quaternion.LookRotation(rotation*Vector3.up,rotation*Vector3.forward);
                var hatch=ship+rotation*(ShipCargoHatch(kind)*ShipModelScale);
                berth=hatch-docked*(RocketHatch*OrbitalRocketScale);
                dockRadius=Vector3.Dot(berth-ship,outward);
                center=berth-outward*dockRadius;
                var approach=start-center;
                startRadius=approach.magnitude;
                var lateral=Vector3.ProjectOnPlane(approach,outward);
                across=lateral.sqrMagnitude>1e-10f?lateral.normalized:rotation*Vector3.up;
                angle=Mathf.Atan2(lateral.magnitude,Vector3.Dot(approach,outward));
            }
            public Vector3 Point(float u)
            {
                if(u>=1)return berth;
                const float clearance=2.2f*ShipModelScale;
                float sweep=angle*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f,.89f,u)));
                float left=1-u;
                float radius=clearance+(startRadius-clearance)*left*left*left+
                    (dockRadius-clearance)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,u));
                return center+(outward*Mathf.Cos(sweep)+across*Mathf.Sin(sweep))*radius;
            }
            public Quaternion Rotation(float u,bool departing)
            {
                if(u>=.94f)return docked;
                var tangent=Point(Mathf.Min(1,u+.003f))-Point(Mathf.Max(0,u-.003f));
                if(tangent.sqrMagnitude<1e-14f)return docked;
                var flying=Quaternion.FromToRotation(Vector3.up,departing?-tangent:tangent);
                return Quaternion.Slerp(flying,docked,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f,.94f,u)));
            }
        }

        private static Vector3 OrbitalContainerPosition(Vector3 mount,float packed)
        {
            if(packed>=1)return mount;
            var rail=RocketHatch-Vector3.right*.12f;
            if(packed<.45f)return Vector3.Lerp(RocketHatch+Vector3.right*.09f,rail,packed/.45f);
            float t=(packed-.45f)/.55f;
            float angle=Mathf.Atan2(mount.z,mount.x)*t;
            float radius=Mathf.Lerp(rail.x,new Vector2(mount.x,mount.z).magnitude,t);
            return new Vector3(Mathf.Cos(angle)*radius,Mathf.Lerp(rail.y,mount.y,t),Mathf.Sin(angle)*radius);
        }

        // Sample recent exhaust positions in simulation time so pausing or opening the other view
        // shows the same plume, even if the player first sees a rocket halfway through its flight.
        private void DrawLaunchAtmosphere(RocketView view,double elapsed,bool surface,Vector3 pad,OrbitalApproach approach)
        {
            float secondsPerTick=(float)Definitions.TickSeconds/Definitions.SpaceFreightRate;
            float now=(float)elapsed*secondsPerTick;
            const int rate=48;
            int count=0;
            int last=Mathf.FloorToInt(now*rate);
            int first=Mathf.Max(0,Mathf.CeilToInt((now-2.2f)*rate));
            var padFrame=surface?ColonyModelFrame(pad,Quaternion.identity,false,true):Matrix4x4.identity;
            for(int i=first;i<=last;i++)
            {
                float born=(float)i/rate,phase=(float)view.Flight.ProgressAt(born/secondsPerTick),age=now-born;
                if(phase<.185f || phase>.81f)continue;
                float h=RocketAltitude(phase,view.Flight.Descending);
                float angle=i*2.39996f;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                if(surface && h<.065f && i%2==0)
                {
                    float life=age/2.2f;
                    var point=pad+radial*(.11f+age*(.52f+.22f*Mathf.Sin(i)))+Vector3.up*(.04f+age*.16f);
                    PutPuff(view,ref count,padFrame.MultiplyPoint3x4(point),.28f+age*.57f,new Color(.63f,.60f,.56f,.76f*(1-life)*(1-life)));
                }
                if(phase<.2f || phase>.8f || age>1.65f || (!surface && (h<.22f || h>.56f)))continue;
                float fade=1-age/1.65f;
                float u=Mathf.InverseLerp(.22f,1,h);
                var position=surface?pad+SurfaceLaunchOffset(h):approach.Point(u);
                float scale=surface?1:.24f;
                var drift=(radial*(age*.065f)+Vector3.up*(age*.15f))*scale;
                var axis=surface?SurfaceLaunchDirection(pad,h):approach.Rotation(u,view.Flight.Descending)*Vector3.up;
                position=(surface?ProjectSurface(position)+padFrame.MultiplyVector(drift):position+drift)
                    -axis*(.04f+age*.20f)*scale;
                float opacity=surface?.75f:.55f*(1-Mathf.InverseLerp(.33f,.56f,h));
                PutPuff(view,ref count,position,(.15f+age*.40f)*scale,new Color(.86f,.91f,.96f,opacity*fade));
            }
            view.Atmosphere.SetParticles(view.Puffs,count);
        }

        private static void PutPuff(RocketView view,ref int count,Vector3 point,float size,Color color)
        {
            view.Puffs[count++]=new ParticleSystem.Particle {position=point,startSize=size,startColor=color,
                startLifetime=1,remainingLifetime=1};
        }

        internal void FocusRocket(CargoRocket flight)
        {
            var port=simulation.FindBuilding(flight.PortId);
            if(port==null)return;
            if(openPlanetId==0)
            {
                var ship=simulation.State.Ships.Find(s=>s.Rocket==flight);
                if(ship!=null)
                {
                    var model=CargoRocketModel(ship.Id);
                    var receiver=shipViews.TryGetValue(ship.Id,out var view)?view.position:SpacePosition(ship.FlightPosition);
                    var rocket=model!=null && model.parent.parent==spaceRoot?model.position:receiver;
                    spaceZoom=model==null?4.8f:Mathf.Clamp(Vector3.Distance(rocket,receiver)*.75f+.25f,.25f,4.8f);
                    SetSpaceFocus((receiver+rocket)*.5f);
                }
            }
            else if(openPlanetId==flight.PlanetId)
            {
                globeMoving=false;carriedBasis=null;surfaceZoom=2.7f;
                SetSurfaceFocus(SurfacePosition(port.X,0,port.Y));
                followedLaunch=flight;
            }
        }

        private void DrawPadManifest(BuildingState port)
        {
            foreach(var ship in simulation.State.Ships)
            {
                var flight=ship.Rocket;
                if(flight==null || flight.PortId!=port.Id)continue;
                string phase=flight.Waiting?"Wartet auf die Rampe":flight.Progress<.2?"Beladung":flight.Progress>.8?"Entladung":flight.Descending?"Sinkflug":"Aufstieg";
                int packed=flight.Payload,capacity=CargoRocket.CarrierCapacity(packed);
                string carrier=capacity==32?"Leichter Träger":capacity==64?"Mittlerer Träger":"Schwerer Träger";
                GUILayout.Label(phase+" · "+(flight.Descending?"zur Startrampe":"zu "+Definitions.Ships[(int)ship.Kind].Name+" #"+ship.Id)+
                    " · "+carrier+" · "+packed+"/"+capacity+" · "+GoodsText(flight.Manifest),smallStyle);
                if(flight.RemainingJumpLoad>0)GUILayout.Label("Für den nächsten Flug reserviert: "+flight.RemainingJumpLoad,smallStyle);
                if(WorkspaceButton("Flug ansehen"))FocusRocket(flight);
            }
        }
    }
}
