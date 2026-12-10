using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private sealed class CombatFlight
        {
            public CombatPresentationEvent Fact;
            public Transform Head;
            public Transform HitShip;
            public LineRenderer Trail;
            public Vector3 Start, End;
            public bool Surface;
            public float Age, Duration, Arc;
            public Color Color;
        }
        private sealed class CombatBurst
        {
            public Transform Root, Core, HitShip;
            public LineRenderer[] Sparks;
            public Vector3[] Directions;
            public float Age, Duration, Size;
            public bool Explosion;
            public Vector3 Drift;
            public Transform[] Fragments;
            public ParticleSystem Particles;
        }
        private sealed class CombatAim
        {
            public int World;
            public long Target;
            public Vector3 Position;
            public double Until;
        }
        private readonly List<CombatFlight> combatFlights=new List<CombatFlight>();
        private readonly List<CombatBurst> combatBursts=new List<CombatBurst>();
        private readonly Dictionary<long,CombatAim> combatAims=new Dictionary<long,CombatAim>();
        private readonly List<long> expiredCombatAims=new List<long>();
        private GameSimulation combatObservedSimulation;
        private long combatSequence;
        private int combatWorld=-1;
        private Transform combatEffectsRoot;
        private Gradient coolingDebris;
        private ParticleSystem projectileWake;
        private MaterialPropertyBlock laserProperties;
        private readonly Dictionary<SpaceMissile,Vector3> missileSamples=new Dictionary<SpaceMissile,Vector3>();
        private readonly List<SpaceMissile> removedMissiles=new List<SpaceMissile>();
        public int ActiveCombatVisualCount {get{return combatFlights.Count+combatBursts.Count;}}
        public long LastPresentedCombatSequence {get{return combatSequence;}}
        public int ActiveCombatProjectileCount {get{return combatFlights.Count;}}

        private void ClearCombatVisuals()
        {
            if(combatEffectsRoot!=null){combatEffectsRoot.gameObject.SetActive(false);Destroy(combatEffectsRoot.gameObject);}
            combatEffectsRoot=null;combatFlights.Clear();combatBursts.Clear();combatAims.Clear();
            projectileWake=null;missileSamples.Clear();
            combatWorld=openPlanetId;combatObservedSimulation=simulation;
            combatSequence=simulation==null?0:simulation.CombatPresentationSequence;
        }

        private void UpdateCombatVisuals()
        {
            if(simulation==null || sceneCamera==null)return;
            if(combatObservedSimulation!=simulation || combatWorld!=openPlanetId)ClearCombatVisuals();
            float dt=AnimationDelta;
            if(projectileWake!=null && dt>0)projectileWake.Simulate(dt,false,false,false);
            if(openPlanetId==0)UpdateMissileViews(dt);
            UpdateCombatTurrets(dt);
            foreach(var fact in simulation.CombatPresentationEvents)
            {
                if(fact.Sequence<=combatSequence)continue;
                combatSequence=fact.Sequence;
                // Only current, observed facts are animated. Viewing an old battlefield never replays combat.
                if(simulation.State.Tick-fact.Tick<=4)PresentCombatFact(fact);
            }
            for(int i=combatFlights.Count-1;i>=0;i--)
            {
                var shot=combatFlights[i];
                if(shot.Fact.FlightTicks>0)
                    shot.Age=(float)((simulation.State.Tick-1-shot.Fact.Tick+(simulation.State.Paused?0:MovementInterpolation))*Definitions.TickSeconds);
                else shot.Age+=dt;
                if(shot.HitShip!=null && shot.HitShip.gameObject.activeInHierarchy)
                    shot.End=shot.HitShip.position;
                float t=Mathf.Clamp01(shot.Age/shot.Duration),previous=Mathf.Max(0,t-.16f);
                bool laser=shot.Fact.Kind==CombatVisualKind.Laser;
                if(!shot.Surface)
                {
                    bool torpedo=shot.Fact.Kind==CombatVisualKind.Missile;
                    float pixel=2*sceneCamera.orthographicSize/Mathf.Max(1,sceneCamera.pixelHeight);
                    float width=Mathf.Clamp((torpedo?.009f:.005f)/pixel,1f,torpedo?2.1f:1.55f)*pixel;
                    float length=Mathf.Clamp(torpedo?.12f:.065f,5*pixel,(torpedo?18:12)*pixel);
                    float distance=Vector3.Distance(shot.Start,shot.End);
                    previous=Mathf.Max(0,t-length/Mathf.Max(.00001f,distance));
                    shot.Head.localScale=new Vector3(width,width,width*(torpedo?2.6f:1.8f));
                    shot.Trail.widthMultiplier=width;
                    if(laser)
                    {
                        previous=0;
                        var actor=CombatActor(shot.Fact.SourceId,0);
                        if(actor!=null)
                        {
                            var muzzle=actor.Find("Turret/MuzzlePosition")??actor.Find("MuzzlePosition");
                            shot.Start=muzzle!=null?muzzle.position:actor.position;
                        }
                        shot.Trail.widthMultiplier=width*1.65f*(1-.6f*t);
                    }
                }
                var previousHead=shot.Head.position;
                shot.Head.position=laser?shot.End:FlightPoint(shot,t);
                if(!shot.Surface && !laser && dt>0)
                    EmitProjectileWake(previousHead,shot.Head.position,shot.Trail.widthMultiplier,shot.Color);
                Vector3 direction=shot.Head.position-FlightPoint(shot,previous);
                if(direction.sqrMagnitude>1e-10f)shot.Head.rotation=Quaternion.LookRotation(direction);
                shot.Trail.SetPosition(0,FlightPoint(shot,previous));shot.Trail.SetPosition(1,shot.Head.position);
                if(t<1)continue;
                Destroy(shot.Head.gameObject);Destroy(shot.Trail.gameObject);combatFlights.RemoveAt(i);
            }
            for(int i=combatBursts.Count-1;i>=0;i--)
            {
                var burst=combatBursts[i];burst.Age+=dt;float t=burst.Age/burst.Duration;
                if(t>=1){Destroy(burst.Root.gameObject);combatBursts.RemoveAt(i);continue;}
                if(burst.HitShip!=null && burst.HitShip.gameObject.activeInHierarchy)
                    burst.Root.position=burst.HitShip.position;
                if(burst.Explosion)burst.Root.position+=burst.Drift*dt;
                if(burst.Fragments!=null)
                    for(int j=0;j<burst.Fragments.Length;j++)
                    {
                        var shard=burst.Fragments[j];
                        shard.localPosition+=burst.Directions[j*2]*burst.Size*2.7f*dt;
                        shard.Rotate(47*dt,(60+j*38)*dt,-21*dt);
                        shard.localScale=new Vector3(.20f,.09f,.32f)*burst.Size*(1-t*t);
                    }
                if(dt>0)burst.Particles.Simulate(dt,false,false,false);
                float growth=Mathf.Sin(Mathf.Clamp01(t)*Mathf.PI);
                // The shot exists at age zero, including when a simulation step is immediately paused.
                // Start its flash with real geometry; elapsed animation time must not be required for visibility.
                float birthFlash=.65f*Mathf.Clamp01(1-t/.2f);
                burst.Core.localScale=Vector3.one*burst.Size*(burst.Explosion?Mathf.Exp(-6*t):Mathf.Max(growth,birthFlash));
                for(int j=0;j<burst.Sparks.Length;j++)
                {
                    var line=burst.Sparks[j];Vector3 travel=burst.Directions[j]*burst.Size*(.08f+.92f*t)*(burst.Explosion?3.4f:1.3f);
                    line.widthMultiplier=burst.Size*.08f*(1-t);
                    line.SetPosition(0,travel*.7f);line.SetPosition(1,travel);
                }
            }
        }

        private void EmitProjectileWake(Vector3 from,Vector3 to,float width,Color color)
        {
            if(projectileWake==null)
            {
                projectileWake=ModelParticles(CombatEffectRoot(),"Leuchtende Geschosspartikel",1024);
                var main=projectileWake.main;main.simulationSpace=ParticleSystemSimulationSpace.World;
            }
            int count=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from,to)/Mathf.Max(.001f,width*2)),1,16);
            for(int i=1;i<=count;i++)
            {
                bool tip=i==count;
                projectileWake.Emit(new ParticleSystem.EmitParams {position=Vector3.Lerp(from,to,(float)i/count),
                    startSize=width*(tip?2.8f:1.1f),startLifetime=tip?.045f:.12f,
                    startColor=tip?Color.Lerp(color,Color.white,.65f):new Color(color.r,color.g,color.b,.55f)},1);
            }
            projectileWake.Pause(false);
        }

        private void UpdateMissileViews(float dt)
        {
            var missiles=simulation.State.Missiles;
            removedMissiles.Clear();
            foreach(var pair in missileSamples)
                if(missiles==null || !missiles.Contains(pair.Key) || !simulation.IsMissileVisible(pair.Key))removedMissiles.Add(pair.Key);
            foreach(var missile in removedMissiles)missileSamples.Remove(missile);
            if(missiles==null)return;
            float width=Mathf.Clamp(2*sceneCamera.orthographicSize/Mathf.Max(1,sceneCamera.pixelHeight),.008f,.025f);
            foreach(var missile in missiles)
            {
                if(!simulation.IsMissileVisible(missile))continue;
                var at=SpacePosition(missile.Position);
                if(missile.HasPreviousPosition)at=Vector3.Lerp(SpacePosition(missile.PreviousPosition),at,MovementInterpolation);
                if(!missileSamples.TryGetValue(missile,out var last))last=at;
                if(dt>0 || !missileSamples.ContainsKey(missile))
                    EmitProjectileWake(last,at,width,new Color(1,.48f,.12f));
                missileSamples[missile]=at;
            }
        }

        private static Vector3 FlightPoint(CombatFlight shot,float t)
        {
            float lift=4*shot.Arc*t*(1-t);
            if(!shot.Surface)return Vector3.Lerp(shot.Start,shot.End,t)+Vector3.up*lift;
            return SurfaceFlightPoint(shot.Start,shot.End,t,lift);
        }
        internal static Vector3 SurfaceFlightPoint(Vector3 start,Vector3 end,float t,float lift)
        {
            var radial=Vector3.Slerp(start.normalized,end.normalized,t);
            return radial*(Mathf.Lerp(start.magnitude,end.magnitude,t)+lift);
        }

        // All combat geometry, including camera-facing ribbons and particle quads, is
        // generated in rendered world space. Project only the two endpoints.
        private MaterialPropertyBlock combatWorldBlock;
        private void UseCombatWorldSpace(Renderer part)
        {
            if(openPlanetId==0)return;
            if(combatWorldBlock==null)
            {
                combatWorldBlock=new MaterialPropertyBlock();
                combatWorldBlock.SetVector("_PlanetChart",Vector4.zero);
            }
            part.SetPropertyBlock(combatWorldBlock);
        }
        private Vector3 ActorCombatPoint(Transform actor,Vector3 position)
        {
            if(openPlanetId==0)return position;
            if(actor.TryGetComponent<ColonyModelAnchor>(out var anchor))return anchor.Frame.MultiplyPoint3x4(position);
            return ColonyModelFrame(actor.position,actor.rotation,false,AtmosphereSurface).MultiplyPoint3x4(position);
        }

        private Transform CombatEffectRoot()
        {
            if(combatEffectsRoot==null){combatEffectsRoot=new GameObject("Beobachtete Gefechte").transform;combatEffectsRoot.SetParent(transform,false);}
            return combatEffectsRoot;
        }

        private Transform CombatActor(long id,int world)
        {
            Transform actor;
            if(world==0)return shipViews.TryGetValue(id,out actor) && actor!=null && actor.gameObject.activeInHierarchy?actor:null;
            if(world!=openPlanetId)return null;
            if(unitViews.TryGetValue(id,out actor) && actor!=null && actor.gameObject.activeInHierarchy)return actor;
            if(buildingViews.TryGetValue(id,out actor) && actor!=null && actor.gameObject.activeInHierarchy)return actor;
            return invasionViews.TryGetValue(id,out actor) && actor!=null && actor.gameObject.activeInHierarchy?actor:null;
        }

        private Vector3 CombatPosition(int world,double x,double y,long entity=0,double altitude=0)
        {
            var actor=CombatActor(entity,world);
            if(actor!=null)return world==0?actor.position:ActorCombatPoint(actor,actor.position+Vector3.up*.35f);
            if(world==0)return SpacePosition(new SimPoint(x,y,altitude));
            var chart=SurfacePosition(x,0,y);
            var ground=AtmosphereSurface?ProjectSurface(chart):TerrainPoint(chart);
            return ground+ground.normalized*.4f;
        }

        private Vector3 CombatOtherViewAnchor(int world,Vector3 localPoint)
        {
            Transform planet;
            if(openPlanetId==0 && world>0 && planetViews.TryGetValue(world,out planet))
                return planet.position+Vector3.up*(planet.localScale.x*.5f);
            return localPoint+(openPlanetId==0?Vector3.up:localPoint.normalized)*5;
        }

        private void PresentImpact(CombatPresentationEvent fact,Vector3 position)
        {
            if(fact.TargetWorld==0 && !fact.HitObserved)return;
            var hitShip=fact.HitObserved && fact.TargetWorld==0?CombatActor(fact.TargetId,0):null;
            float size=openPlanetId==0?.032f:fact.Kind==CombatVisualKind.Artillery || fact.Kind==CombatVisualKind.Orbital?.65f:.24f;
            CombatImpact(position,size,false,hitShip:hitShip);
            if(fact.HitObserved)
            {
                var hitCue=fact.TargetWorld==0 || fact.Kind==CombatVisualKind.Missile || fact.Kind==CombatVisualKind.MissileImpact?Cue.HeavyHit:
                    fact.Kind==CombatVisualKind.SmallArms?Cue.LightHit:Cue.CannonHit;
                WorldCue(hitCue,position,.62f);
            }
            else WorldCue(Cue.Miss,position,.32f);
        }
        private void PresentDestruction(CombatPresentationEvent fact)
        {
            var position=CombatPosition(fact.TargetWorld,fact.TargetX,fact.TargetY,fact.TargetId,fact.TargetAltitude);
            float radius=1.1f;
            if(fact.TargetWorld==0)
            {
                var ship=simulation.State.Ships.Find(s=>s.Id==fact.TargetId);
                radius=(float)(Definitions.ShipRadius(ship?.Kind??ShipKind.Freighter)*GameSimulation.SystemDisplayScale);
            }
            CombatImpact(position,radius,true,drift:SpacePosition(fact.Motion));
            WorldCue(Cue.Blast,position,.95f);
        }
        private void PresentCombatFact(CombatPresentationEvent fact)
        {
            bool source=fact.SourceVisible && fact.SourceWorld==openPlanetId;
            bool target=fact.TargetKnown && fact.TargetWorld==openPlanetId;
            if(fact.Kind==CombatVisualKind.Airburst)
            {
                if(target && fact.ImpactVisible)
                {
                    var point=SpacePosition(new SimPoint(fact.TargetX,fact.TargetY,fact.TargetAltitude));
                    CombatImpact(point,.052f,true,.48f,drift:SpacePosition(fact.Motion)*.5f,burstName:"Rakete verglüht");
                    WorldCue(Cue.Blast,point,.42f);
                }
                return;
            }
            if(fact.Kind==CombatVisualKind.Explosion)
            {
                if(target && fact.ImpactVisible)PresentDestruction(fact);
                return;
            }
            if(!source && !target)return;
            long endpointActor=fact.FlightTicks>0 && fact.TargetWorld==0?0:fact.TargetId;
            Vector3 end=target?CombatPosition(fact.TargetWorld,fact.TargetX,fact.TargetY,endpointActor,fact.TargetAltitude):Vector3.zero;
            if(fact.IsImpact || fact.Kind==CombatVisualKind.MissileImpact)
            {
                var flight=combatFlights.Find(f=>f.Fact.Sequence==fact.ShotSequence);
                if(flight!=null){Destroy(flight.Head.gameObject);Destroy(flight.Trail.gameObject);combatFlights.Remove(flight);}
                if(target && fact.ImpactVisible)PresentImpact(fact,end);
                return;
            }
            Vector3 start=source?CombatPosition(fact.SourceWorld,fact.SourceX,fact.SourceY,fact.SourceId,fact.SourceAltitude):CombatOtherViewAnchor(fact.SourceWorld,end);
            if(source)
            {
                var actor=CombatActor(fact.SourceId,fact.SourceWorld);
                bool fixedTower=fact.SourceWorld>0 && buildingViews.ContainsKey(fact.SourceId);
                if(target && !fixedTower)SetCombatAim(fact.SourceId,end,fact.TargetWorld,fact.TargetId);
                if(actor!=null)
                {
                    var turret=actor.Find("Turret");
                    // The first visible shot must leave a barrel facing its observed destination.
                    if(target && turret!=null && !fixedTower)TurnCombatTurret(turret,end,360);
                    var muzzle=turret!=null?turret.Find("MuzzlePosition"):actor.Find("MuzzlePosition");
                    if(muzzle!=null)start=ActorCombatPoint(actor,muzzle.position);
                    if(fact.SourceWorld>0 && turret!=null)
                    {
                        var recoil=actor.GetComponent<WeaponRecoil>();
                        if(recoil==null)recoil=actor.gameObject.AddComponent<WeaponRecoil>();
                        recoil.Fire(turret,unitViews.ContainsKey(fact.SourceId));
                    }
                }
                WorldCue(fact.Kind==CombatVisualKind.Laser?Cue.Laser:fact.Kind==CombatVisualKind.MissileLaunch?Cue.Missile:Cue.Shot,start,.28f);
                CombatImpact(start,openPlanetId==0?.021f:.15f,false,.14f,target?(end-start).normalized:actor!=null?(ActorCombatPoint(actor,actor.position+actor.forward)-ActorCombatPoint(actor,actor.position)).normalized:Vector3.up);
            }
            if(fact.Kind==CombatVisualKind.MissileLaunch)return;
            // An unseen attacker supplies no direction, muzzle location or identity to the renderer.
            if(!source && fact.SourceWorld<0)
            {if(target && fact.ImpactVisible)PresentImpact(fact,end);return;}
            if(fact.Kind==CombatVisualKind.Laser && target && fact.ImpactVisible)PresentImpact(fact,end);
            if(!target)
            {
                if(!fact.TargetKnown)return;
                // Cross-view orbital shots leave/enter the local sky without inventing another world's coordinates.
                end=CombatOtherViewAnchor(fact.TargetWorld,start);
            }
            if(combatFlights.Count>=64)return;
            bool artillery=fact.Kind==CombatVisualKind.Artillery,missile=fact.Kind==CombatVisualKind.Missile;
            bool laser=fact.Kind==CombatVisualKind.Laser;
            Color color=laser?new Color(.16f,.85f,1):missile?new Color(1,.58f,.15f):fact.Kind==CombatVisualKind.Orbital?new Color(.35f,.8f,1):new Color(1,.85f,.4f);
            var head=MakePrimitive(PrimitiveType.Sphere,"Geschoss",CombatEffectRoot(),start,Vector3.one*(missile?.09f:.055f),color);
            head.GetComponent<Renderer>().sharedMaterial=MaterialFor(color);
            var trail=MakeLine("Leuchtspur",CombatEffectRoot(),color,missile?.045f:.025f,false);
            if(openPlanetId==0)
            {
                trail.sharedMaterial=ParticleGlow;
                if(laser)
                {
                    if(laserProperties==null){laserProperties=new MaterialPropertyBlock();laserProperties.SetFloat("_Beam",1);}
                    trail.SetPropertyBlock(laserProperties);
                }
                trail.startColor=new Color(color.r,color.g,color.b,laser?.85f:.06f);
                trail.endColor=Color.Lerp(color,Color.white,.4f);
                trail.widthCurve=AnimationCurve.Linear(0,laser?.8f:.15f,1,1);
            }
            UseCombatWorldSpace(head.GetComponent<Renderer>());
            UseCombatWorldSpace(trail);
            trail.useWorldSpace=true;trail.positionCount=2;trail.SetPosition(0,start);trail.SetPosition(1,start);
            float duration=(float)(fact.FlightTicks*Definitions.TickSeconds);
            var hitShip=target && fact.HitObserved && fact.TargetWorld==0?CombatActor(fact.TargetId,0):null;
            combatFlights.Add(new CombatFlight {Surface=openPlanetId!=0,Fact=fact,Head=head,Trail=trail,HitShip=hitShip,Color=color,Start=start,End=end,Duration=laser?.13f:duration,Arc=artillery?Mathf.Min(3,Vector3.Distance(start,end)*.3f):0});
        }

        private void CombatImpact(Vector3 point,float size,bool explosion,float duration=0,Vector3? direction=null,Transform hitShip=null,Vector3 drift=default,string burstName=null)
        {
            if(combatBursts.Count>=96)return;
            var root=new GameObject(burstName??(explosion?"Bestätigte Zerstörung":"Schussreaktion")).transform;root.SetParent(CombatEffectRoot(),false);root.position=point;
            if(openPlanetId!=0)root.rotation=Quaternion.FromToRotation(Vector3.up,point.normalized);
            if(direction.HasValue)direction=root.InverseTransformDirection(direction.Value);
            var core=MakePrimitive(PrimitiveType.Sphere,"Feuerkern",root,Vector3.zero,Vector3.one*size*.25f,new Color(1,.63f,.13f));
            core.GetComponent<Renderer>().sharedMaterial=MaterialFor(explosion?new Color(1,.31f,.06f):new Color(1,.8f,.36f));
            UseCombatWorldSpace(core.GetComponent<Renderer>());
            int count=explosion?11:5;var sparks=new LineRenderer[count];var directions=new Vector3[count];
            for(int i=0;i<count;i++)
            {
                float angle=i*Mathf.PI*2/count;
                directions[i]=new Vector3(Mathf.Cos(angle),.25f+(i%3)*.27f,Mathf.Sin(angle)).normalized;
                if(explosion)
                {
                    float y=1-(2*i+1f)/count,r=Mathf.Sqrt(1-y*y),a=i*2.39996f+combatSequence%17;
                    directions[i]=new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r)*(.55f+i%4*.18f);
                }
                sparks[i]=MakeLine("Funke",root,new Color(1,.46f,.1f),size*.05f,false);sparks[i].positionCount=2;
                UseCombatWorldSpace(sparks[i]);
            }
            Transform[] fragments=null;
            if(explosion && burstName==null)
            {
                fragments=new Transform[4];
                for(int i=0;i<fragments.Length;i++)
                {
                    if(openPlanetId!=0)directions[i*2].y=Mathf.Abs(directions[i*2].y);
                    fragments[i]=Part(root,"Trümmer",directions[i*2]*size*.25f,new Vector3(.2f,.09f,.32f)*size,Steel);
                    UseCombatWorldSpace(fragments[i].GetComponent<Renderer>());
                }
            }
            float life=duration>0?duration:explosion?1.15f:.25f;
            var particles=ModelParticles(root,explosion?"Explosionsglut":direction.HasValue?"Mündungsfunken":"Trefferfunken",48);
            UseCombatWorldSpace(particles.GetComponent<ParticleSystemRenderer>());
            if(explosion)
            {
                if(coolingDebris==null)
                {
                    coolingDebris=new Gradient();
                    coolingDebris.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.53f,.22f),.5f)},
                        new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.25f),new GradientAlphaKey(0,1)});
                }
                var cooling=particles.colorOverLifetime;cooling.enabled=true;cooling.color=coolingDebris;
            }
            int grains=explosion?42:direction.HasValue?12:18;
            for(int i=0;i<grains;i++)
            {
                // A spherical spiral spreads sparks without consuming simulation randomness.
                float y=1-(2*i+1f)/grains,r=Mathf.Sqrt(1-y*y),a=i*2.39996f;
                var ray=new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
                if(direction.HasValue)ray=(direction.Value+ray*.55f).normalized;
                else if(openPlanetId!=0)ray.y=Mathf.Abs(ray.y);
                var spark=new ParticleSystem.EmitParams{position=ray*size*(.12f+i%4*.09f),
                    velocity=ray*(size/life)*(1.1f+i%5*(explosion?.65f:.34f)),startLifetime=life*(.5f+i%5*.11f),
                    startSize=size*(explosion?.23f:.34f),startColor=Color.Lerp(new Color(1,.26f,.045f),new Color(1,.94f,.58f),i%6/5f)};
                particles.Emit(spark,1);
            }
            // Emit can start Unity's particle clock. This burst advances with the
            // simulation below, including when a large world is saved while paused.
            particles.Pause(false);
            combatBursts.Add(new CombatBurst {Root=root,Core=core,HitShip=hitShip,Sparks=sparks,Directions=directions,Size=size,Drift=drift,Fragments=fragments,Explosion=explosion,Duration=life,Particles=particles});
        }

        private void SetCombatAim(long actor,Vector3 position,int world,long target)
        {combatAims[actor]=new CombatAim {Position=position,World=world,Target=target,Until=simulation.State.Tick*Definitions.TickSeconds+3};}

        private void UpdateCombatTurrets(float dt)
        {
            // Explicit attack orders may aim before their next shot, but only at currently observable targets.
            if(openPlanetId>0)
            {
                var p=simulation.FindPlanet(openPlanetId);
                foreach(var building in p.Buildings)
                {
                    if(!Definitions.IsTower(building.Kind) && building.Kind!=BuildingKind.OrbitalBattery)continue;
                    if(!buildingViews.TryGetValue(building.Id,out var model) || !model.gameObject.activeInHierarchy)continue;
                    var pivot=model.Find("Turret");if(pivot==null)continue;
                    float yaw=(float)building.TurretYaw;
                    if(building.LastTraverseTick==simulation.State.Tick)
                        yaw=Mathf.LerpAngle((float)building.PreviousTurretYaw,yaw,MovementInterpolation);
                    pivot.localRotation=Quaternion.Euler(0,yaw,0);
                }
                foreach(var u in p.Units)
                {
                    if(!u.Destroyed && u.Kind==UnitKind.Tank && (u.Order==UnitOrder.Move || u.Order==UnitOrder.Retreat) &&
                        !combatAims.ContainsKey(u.Id) && unitViews.TryGetValue(u.Id,out var view) && view.gameObject.activeSelf)
                    {
                        var pivot=view.Find("Turret");
                        if(pivot!=null)pivot.localRotation=Quaternion.RotateTowards(pivot.localRotation,Quaternion.identity,dt*110);
                    }
                    if(u.Destroyed || u.Order!=UnitOrder.Attack || !simulation.CanSeeEntity(p,PlayerFactionId,u.Id) || !simulation.CanSeeEntity(p,PlayerFactionId,u.TargetId))continue;
                    var target=CombatActor(u.TargetId,p.Id);if(target!=null)SetCombatAim(u.Id,ActorCombatPoint(target,target.position+Vector3.up*.35f),p.Id,u.TargetId);
                }
            }
            else foreach(var ship in simulation.State.Ships)
            {
                long targetId=ship.Order==ShipOrder.Attack?ship.CombatTargetId:ship.AutoCombatTargetId;
                if(targetId==0 || !simulation.IsShipVisible(PlayerFactionId,ship))continue;
                var enemy=simulation.State.Ships.Find(s=>s.Id==targetId);
                if(enemy!=null && simulation.IsShipVisible(PlayerFactionId,enemy))SetCombatAim(ship.Id,CombatPosition(0,enemy.X,enemy.Y,enemy.Id),0,enemy.Id);
            }
            double now=simulation.State.Tick*Definitions.TickSeconds;
            expiredCombatAims.Clear();
            foreach(var item in combatAims)
            {
                if(item.Value.Until<now){expiredCombatAims.Add(item.Key);continue;}
                if(item.Value.World!=openPlanetId)continue;
                var actor=CombatActor(item.Key,openPlanetId);if(actor==null)continue;
                var turret=actor.Find("Turret");if(turret==null)continue;
                var target=CombatActor(item.Value.Target,openPlanetId);
                if(target!=null)item.Value.Position=openPlanetId==0?target.position:ActorCombatPoint(target,target.position+Vector3.up*.35f);
                TurnCombatTurret(turret,item.Value.Position,dt*210);
            }
            foreach(long id in expiredCombatAims)combatAims.Remove(id);
        }

        private void TurnCombatTurret(Transform turret,Vector3 destination,float degrees)
        {
            if(openPlanetId!=0 && turret.parent.TryGetComponent<ColonyModelAnchor>(out var anchor))
                destination=anchor.Frame.inverse.MultiplyPoint3x4(destination);
            Vector3 local=turret.parent.InverseTransformDirection(destination-turret.position);
            if(openPlanetId!=0)local.y=0;
            if(local.sqrMagnitude>.00001f)turret.localRotation=Quaternion.RotateTowards(turret.localRotation,Quaternion.LookRotation(local),degrees);
        }
        public Quaternion CombatTurretRotation(long id)
        {var actor=CombatActor(id,openPlanetId);var turret=actor==null?null:actor.Find("Turret");return turret==null?Quaternion.identity:turret.rotation;}
    }
}
