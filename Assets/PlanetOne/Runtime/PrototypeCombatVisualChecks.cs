using System;
using System.Collections;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunGroundTurnChecks()
        {
            controller.StartMilitaryFixture();controller.SetSimulationPaused(true);
            var sim=controller.Simulation;var planet=sim.FindPlanet(1);
            sim.State.Relations[0].Relation=RelationKind.Peace;
            var tank=planet.Units.Find(u=>u.Kind==UnitKind.Tank && u.OwnerId==1);
            var parked=planet.Units.Find(u=>u.Kind==UnitKind.Tank && u.OwnerId==2);
            tank.X=tank.GoalX=18;tank.Y=tank.GoalY=20;parked.X=parked.GoalX=22;parked.Y=parked.GoalY=20;
            for(int y=18;y<=22;y++)for(int x=17;x<=27;x++)planet.Terrain[y*planet.Width+x]=0;
            var center=HexGrid.ToWorld(22,20);
            controller.SetSurfaceFocus(new Vector3((float)center.X,0,(float)center.Y));controller.SetOrbitCamera(-30,65);
            Camera.main.orthographicSize=3.8f;
            controller.SelectUnit(tank.Id);controller.CloseContextPanel();
            yield return null;yield return null;
            controller.RequestUnitOrder(tank.Id,CommandKind.MoveUnit,26,20);
            controller.SetSimulationPaused(false);
            controller.SetSimulationSpeed(2);
            float deadline=Time.realtimeSinceStartup+RealTimeForSimulation(8);
            bool rounded=false,interpolated=false;
            while(Time.realtimeSinceStartup<deadline && tank.X<25.98)
            {
                yield return null;
                var view=controller.UnitView(tank.Id);var at=GameSimulation.GroundUnitPosition(tank);
                if(tank.Path.Count>2 && tank.PathDistance>.6)rounded=true;
                Vector3 bar;
                if(controller.TryUnitBarAnchor(tank.Id,out bar) &&
                    Vector2.Distance(new Vector2((float)at.X,(float)at.Y),new Vector2(view.position.x,view.position.z))>.003f &&
                    Vector3.Distance(bar,controller.ModelScreen(view,view.position+Vector3.up*.6f))<.01f)
                    interpolated=true;
            }
            controller.SetSimulationPaused(true);
            var tracks=controller.UnitView(tank.Id).parent.GetComponentInChildren<TrackField>();
            Require(rounded && tank.X>=25.98 && tracks.GetComponent<MeshFilter>().sharedMesh.vertexCount>=80,"Tank leaves paired tread marks along its completed detour");
            var prints=tracks.GetComponent<MeshFilter>().sharedMesh.vertices;
            for(int i=0;i<prints.Length;i+=4)
            {
                float width=Vector3.Distance(prints[i],prints[i+3]),length=Vector3.Distance(prints[i],prints[i+1]);
                Require(width>.03f && length/width>.60f && length/width<1.6f,"Track contact retains the tread aspect ratio on the globe");
                if(i>=32)break;
            }
            Require(interpolated,"Health bar follows the rendered tank between simulation ticks");
            yield return Capture("tank-turn-tracks-hud.png");Require(captureFailure==null,"Rounded tank tracks and selected unit HUD captured");
        }

        private IEnumerator RunCombatVisualChecks()
        {
            controller.ConfigurePresentationTestPath(System.IO.Path.Combine(outputDirectory,"combat-audio.json"));
            if(!controller.HasActiveSession)controller.RequestNewSession(0,"918");
            controller.SetMenuVisible(false);controller.SetSettingsVisible(false);
            controller.StartMilitaryFixture();controller.SetSimulationPaused(true);controller.CloseContextPanel();
            var sim=controller.Simulation;var planet=sim.FindPlanet(1);
            var source=planet.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Tank);
            var target=planet.Units.Find(u=>u.OwnerId==2 && u.Kind==UnitKind.Tank);
            // Clearly isolated finite fixture: all other weapons are disabled, no presentation-only shot is fabricated.
            foreach(var u in planet.Units)u.Ammunition=0;
            foreach(var b in planet.Buildings){b.Enabled=false;b.Ammunition=0;}
            source.X=12;source.Y=15;source.GoalX=12;source.GoalY=15;source.Ammunition=4;
            target.X=14;target.Y=15;target.GoalX=14;target.GoalY=15;target.Health=Definitions.Get(target.Kind).Health;
            SaveCodec.Validate(sim.State);
            controller.SetSurfaceFocus(new Vector3(13.5f,0,15*(float)HexGrid.RowHeight));controller.SetOrbitCamera(0,48);
            yield return null;yield return new WaitForSecondsRealtime(4.2f);
            var tank=controller.UnitView(source.Id);Quaternion chassis=tank.rotation;
            Require(tank.Find("Turret")!=null && tank.Find("Turret/MuzzlePosition")!=null,"Combat vehicle has a separate turret and physical muzzle");
            Vector3 turretRest=tank.Find("Turret").localPosition;
            var hull=tank.Find("Kettenschürze");Vector3 hullRest=hull.localPosition;
            sim.State.Paused=false;sim.Step();sim.State.Paused=true;
            yield return null;yield return null;
            Require(Vector3.Distance(turretRest,tank.Find("Turret").localPosition)>.05f &&
                Vector3.Distance(hullRest,hull.localPosition)>.015f,"Real shot recoils both turret and chassis geometry");
            Require(source.Ammunition==3 && target.Health==Definitions.Get(target.Kind).Health,"Muzzle flash precedes loss of health");
            Require(controller.ActiveCombatProjectileCount==1 && controller.LastPresentedCombatSequence==sim.CombatPresentationSequence,"Each actual observed round creates one projectile");
            var channels=controller.GetComponents<AudioSource>();
            AudioSource Heard(string name)=>Array.Find(channels,s=>s.clip!=null && s.clip.name==name);
            var muzzleSound=Heard("impactMetal_000");
            var peaceMusic=Heard("Lichter der Kolonie");var combatMusic=Heard("Feuerlinie")??Heard("Unter Sperrfeuer");
            Require(peaceMusic!=null && combatMusic!=null && peaceMusic.isPlaying && combatMusic.isPlaying &&
                peaceMusic.volume>0 && combatMusic.volume>0,"A real observed ground attack crossfades from colony music to battle music");
            Require(muzzleSound!=null && Heard("explosionCrunch_001")==null,"Metallic shot plays at launch before the cannon hit");
            Require(Quaternion.Angle(chassis,tank.rotation)<.01f,"Aiming the gun leaves the vehicle chassis unchanged");
            var enemyModel=controller.UnitView(target.Id);
            var targetPoint=enemyModel.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(enemyModel.position+Vector3.up*.35f);
            Vector3 direction=tank.GetComponent<ColonyModelAnchor>().Frame.inverse.MultiplyPoint3x4(targetPoint)-tank.Find("Turret").position;direction.y=0;
            Require(Vector3.Dot(tank.Find("Turret").forward,direction.normalized)>.95f,"Independent turret faces the actual observed opponent");
            string frozen=SaveCodec.ToJson(sim.State);yield return null;yield return null;
            Require(SaveCodec.ToJson(sim.State)==frozen && controller.ActiveCombatProjectileCount==1,"Paused projectile rendering cannot modify simulation or consume ammunition");
            var effectRoot=controller.transform.Find("Beobachtete Gefechte");
            Require(VisibleCombatBurstGeometry(effectRoot.Find("Schussreaktion")),"Paused first-frame muzzle flash has nonzero visible mesh and spark geometry");
            Require(effectRoot.Find("Schussreaktion/Mündungsfunken").GetComponent<ParticleSystem>().particleCount>0,"An observed shot emits particles at its muzzle");
            var projectile=effectRoot.Find("Geschoss");Vector3 origin=projectile.position;
            controller.SetSimulationPaused(false);float motionDeadline=Time.realtimeSinceStartup+2;
            do {yield return null;} while(projectile!=null && Vector3.Distance(origin,projectile.position)<=.005f && Time.realtimeSinceStartup<motionDeadline);
            controller.SetSimulationPaused(true);
            Require(projectile!=null && Vector3.Distance(origin,projectile.position)>.005f,"Projectile visibly travels between rendered frames");
            yield return Capture("combat-projectile-turret.png");Require(captureFailure==null,captureFailure??"Real projectile and independently aimed turret captured");

            // A second real round is lethal; the presentation cannot invent a destruction.
            sim.State.Paused=false;sim.Step(8);sim.State.Paused=true;yield return null;
            Require(target.Health<Definitions.Get(target.Kind).Health,"First projectile reached its target");
            source.Cooldown=0;target.Health=1;
            sim.State.Paused=false;sim.Step();sim.State.Paused=true;
            yield return null;yield return null;
            Require(!target.Destroyed,"Second launch cannot destroy its target early");
            controller.SetSimulationPaused(false);
            float impactDeadline=Time.realtimeSinceStartup+3;
            while(controller.transform.Find("Beobachtete Gefechte/Bestätigte Zerstörung")==null && Time.realtimeSinceStartup<impactDeadline)yield return null;
            controller.SetSimulationPaused(true);
            Require(target.Destroyed && sim.CombatPresentationEvents[sim.CombatPresentationEvents.Count-1].Kind==CombatVisualKind.Explosion,"Explosion follows actual lethal combat damage");
            Require(VisibleCombatBurstGeometry(controller.transform.Find("Beobachtete Gefechte/Bestätigte Zerstörung")),"Paused first-frame confirmed explosion has visible mesh and spark geometry");
            var hitSound=Heard("explosionCrunch_001");var blastSound=Heard("HullBlast");
            Require(hitSound!=null && blastSound!=null && hitSound.volume>2*muzzleSound.volume &&
                blastSound.volume>hitSound.volume,"Cannon hit is louder than launch and destruction is strongest");
            Require(controller.transform.Find("Beobachtete Gefechte/Bestätigte Zerstörung/Explosionsglut").GetComponent<ParticleSystem>().particleCount>0,"A confirmed explosion contains live particles");
            yield return Capture("combat-confirmed-explosion.png");Require(captureFailure==null,captureFailure??"Actual destruction effect captured");
            var artillery=planet.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Artillery);
            artillery.X=12;artillery.Y=14;artillery.Ammunition=1;artillery.Cooldown=0;
            controller.RequestUnitOrder(artillery.Id,CommandKind.AttackPosition,14,15);
            controller.SetSimulationPaused(false);
            float missDeadline=Time.realtimeSinceStartup+4;
            while(Heard("SoilImpact")==null && Time.realtimeSinceStartup<missDeadline)yield return null;
            controller.SetSimulationPaused(true);
            Require(Heard("SoilImpact")!=null,"Observed round on empty terrain plays the ground impact");
            controller.SetView(0);yield return null;
            Require(controller.ActiveCombatVisualCount==0,"Changing world clears previous effects instead of replaying combat");
            controller.SetView(1);yield return null;
            Require(controller.ActiveCombatVisualCount==0,"Returning to a battlefield does not replay recorded shots");

            // A real powered gun tower fires at a visible fixture unit.
            controller.StartMilitaryFixture();controller.SetSimulationPaused(true);
            sim=controller.Simulation;planet=sim.FindPlanet(1);
            var tower=planet.Buildings.Find(b=>b.Kind==BuildingKind.GunTower);
            var intruder=planet.Units.Find(u=>u.OwnerId==2);intruder.X=tower.X+1;intruder.Y=tower.Y;
            controller.SetView(0);
            if(tower.Site==null)tower.Site=new SurfaceSite();
            tower.Site.Yaw=240;
            controller.SetView(1);
            tower.Priority=2;tower.Ammunition=6;
            foreach(var gun in planet.Units)gun.Ammunition=0;
            yield return null;yield return null;
            var battery=controller.ConstructionView(tower.Id).Find("Turret");
            var rest=battery.localPosition;
            sim.State.Paused=false;sim.Step();sim.State.Paused=true;yield return null;yield return null;
            Require(tower.Ammunition==6 && Mathf.DeltaAngle(0,(float)tower.TurretYaw)<0 && Mathf.Abs(Mathf.DeltaAngle(battery.localEulerAngles.y,(float)tower.TurretYaw))<.1f,"Rotated tower starts turning toward the intruder before spending ammunition");
            sim.State.Paused=false;for(int i=0;i<45 && tower.Ammunition==6;i++)sim.Step();sim.State.Paused=true;yield return null;yield return null;
            Require(tower.Ammunition==5 && (battery.localPosition-rest).magnitude>.05f,"Real defensive tower shot recoils the weapon mount");
            var victim=controller.UnitView(intruder.Id);
            var victimPoint=victim.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(victim.position);
            var frame=battery.parent.GetComponent<ColonyModelAnchor>().Frame;
            var targetDirection=frame.inverse.MultiplyPoint3x4(victimPoint)-battery.parent.position;
            Require(Vector3.Angle(battery.forward,Vector3.ProjectOnPlane(targetDirection,Vector3.up))<8,
                "The barrel on the rotated foundation faces the rendered target when it fires");
            var damaged=planet.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Tank);
            damaged.X=16;damaged.Y=15;damaged.Health=30;tower.Health=32;
            sim.State.Relations[0].Relation=RelationKind.Peace;
            controller.SetSurfaceFocus(controller.UnitView(damaged.Id).position);
            controller.RequestUnitOrder(damaged.Id,CommandKind.MoveUnit,23,15);
            controller.SetSimulationSpeed(2);controller.SetSimulationPaused(false);yield return new WaitForSecondsRealtime(RealTimeForSimulation(1.3));
            controller.SetSimulationPaused(true);
            var tracks=controller.UnitView(damaged.Id).parent.GetComponentInChildren<TrackField>();
            Require(tracks!=null && tracks.GetComponent<MeshFilter>().sharedMesh.vertexCount>=8,"Tracked movement leaves paired ground prints");
            int vehicleParticles=controller.UnitView(damaged.Id).GetComponent<FieldWear>().Particles.particleCount;
            int towerParticles=controller.ConstructionView(tower.Id).GetComponent<FieldWear>().Particles.particleCount;
            Require(vehicleParticles>0 && towerParticles>0,"Critical vehicles and buildings emit damage particles: "+vehicleParticles+" / "+towerParticles);
            controller.SetSurfaceFocus(controller.UnitView(damaged.Id).position);Camera.main.orthographicSize=1.6f;
            controller.CaptureWorld(System.IO.Path.Combine(outputDirectory,"damaged-tank-tracks.png"));
            sim.State.Paused=false;sim.Step((int)(20/Definitions.TickSeconds));sim.State.Paused=true;
            yield return null;yield return null;
            Require(tracks.GetComponent<MeshFilter>().sharedMesh.vertexCount==0,"Old track impressions have faded from the terrain");

            var turn=RunGroundTurnChecks();while(turn.MoveNext())yield return turn.Current;
            controller.StartAsteroidFixture();controller.SetSimulationPaused(true);controller.CloseContextPanel();yield return null;
            var space=controller.Simulation;
            foreach(var asteroid in space.State.Asteroids)
            {
                var view=controller.AsteroidView(asteroid.Id);var bounds=view.GetComponent<Renderer>().bounds.size;
                Require(Mathf.Max(bounds.x,Mathf.Max(bounds.y,bounds.z))<.14f,"Enlarged rock remains below half the smallest moon: "+asteroid.Id);
                float original=.012f+(float)asteroid.DiameterKm*.0048f;
                Require(Mathf.Abs(view.localScale.x-Mathf.Min(.11f,original*1.8f))<.00001f,"Asteroid geometry is enlarged 1.8 times with a moon-safe cap: "+asteroid.Id);
            }
            float zoom=Camera.main.orthographicSize;
            foreach(float size in new[]{.25f,7f,55f,110f})
            {
                Camera.main.orthographicSize=size;yield return null;yield return null;
                foreach(var world in space.State.Planets)
                    Require(Mathf.Abs(controller.OrbitScreenWidth(world.Id)-PrototypeController.OrbitLinePixels)<.001f,"Orbit stroke keeps its screen width at zoom "+size+" / "+world.Name);
            }
            Camera.main.orthographicSize=zoom;
            controller.InspectAsteroid(space.State.Asteroids[0].Id);yield return null;
            yield return Capture("asteroid-enlarged-detail.png");Require(captureFailure==null,captureFailure??"Enlarged asteroid captured at close range");
            controller.StartInvasionFixture();controller.SetView(0);controller.SetSimulationPaused(true);controller.CloseContextPanel();
            var fleet=controller.Simulation;
            foreach(var vessel in fleet.State.Ships)vessel.Ammunition=0;
            var escort=TrafficVisualShip(fleet,ShipKind.EscortFrigate,30,30,30,30);
            var freighter=TrafficVisualShip(fleet,ShipKind.Freighter,31,30,33,30);
            freighter.OwnerId=2;freighter.X=34;
            controller.SetSpaceFocus(PrototypeController.SpacePosition(32,30));Camera.main.orthographicSize=6;
            yield return null;yield return null;
            Require(controller.SelectShip(escort.Id) && controller.RequestSpaceOrder(CommandKind.AttackShip,escort.Id,freighter.Id),
                "Selected escort accepts an attack beyond weapon range");
            controller.CloseContextPanel();
            yield return Capture("space-attack-arrow.png");
            var targetPixel=(Vector2)Camera.main.WorldToScreenPoint(controller.ShipView(freighter.Id).position);
            Require(captureFailure==null && controller.DrawnAttackTipPixel.HasValue &&
                Vector2.Distance(controller.DrawnAttackTipPixel.Value,targetPixel)<1,"Red attack tip lands on the target hull beyond the approach position");
            freighter.X=31;escort.Order=ShipOrder.Attack;escort.CombatTargetId=freighter.Id;
            freighter.Health=2*Definitions.SpaceWeapons[(int)escort.Kind].Damage;
            controller.SetSpaceFocus(PrototypeController.SpacePosition(30.5,30));
            Camera.main.orthographicSize=1.5f;
            yield return null;
            controller.SetSimulationPaused(false);
            Transform impact=null;
            bool tracerCaptured=false;
            float deadline=Time.realtimeSinceStartup+RealTimeForSimulation(4)+8;
            do
            {
                yield return null;
                var root=controller.transform.Find("Beobachtete Gefechte");
                if(root!=null)
                    foreach(Transform effect in root)
                    {
                        if(effect.Find("Trefferfunken")!=null){impact=effect;break;}
                        if(tracerCaptured || effect.name!="Leuchtspur")continue;
                        var line=effect.GetComponent<LineRenderer>();
                        float pixel=2*Camera.main.orthographicSize/Camera.main.pixelHeight;
                        float length=Vector3.Distance(line.GetPosition(0),line.GetPosition(1))/pixel;
                        if(length<4)continue;
                        Require(length<=12.1f && line.widthMultiplier/pixel<=1.56f && line.startColor.a<line.endColor.a,
                            "Space cannon tracer stays short and tapers behind its head");
                        controller.SetSimulationPaused(true);
                        controller.SetSpaceFocus(line.GetPosition(1));
                        Camera.main.orthographicSize=.85f;
                        yield return Capture("space-cannon-tracer.png");
                        Require(captureFailure==null,"Space cannon tracer captured");
                        tracerCaptured=true;controller.SetSimulationPaused(false);
                        break;
                    }
            }while(impact==null && Time.realtimeSinceStartup<deadline);
            Require(tracerCaptured && impact!=null && Vector3.Distance(impact.position,controller.ShipView(freighter.Id).position)<.001f,
                "Visible space impact is attached to the moving freighter hull");
            Transform debris=null;
            deadline=Time.realtimeSinceStartup+RealTimeForSimulation(16)+2;
            while(debris==null && Time.realtimeSinceStartup<deadline)
            {
                yield return null;
                var root=controller.transform.Find("Beobachtete Gefechte");
                if(root!=null)foreach(Transform burst in root)if(burst.Find("Explosionsglut")!=null){debris=burst;break;}
            }
            Require(freighter.Destroyed && debris!=null && debris.Find("Trümmer")!=null && debris.Find("Feuerkern").localScale.x<=
                Definitions.ShipRadius(freighter.Kind)*GameSimulation.SystemDisplayScale+.001,"Ship destruction flash fits the lost hull");
            controller.SetSpaceFocus(debris.position);Camera.main.orthographicSize=.45f;
            var debrisGrains=debris.Find("Explosionsglut").GetComponent<ParticleSystem>();
            while(debris!=null && debrisGrains.time<.14f && Time.realtimeSinceStartup<deadline)yield return null;
            Require(debris!=null && debrisGrains.particleCount>0,"Hot debris remains visible after the initial flash");
            controller.SetSimulationPaused(true);
            yield return Capture("space-freighter-destruction.png");
            Require(captureFailure==null,"Compact ship destruction captured");
            yield return new WaitForSecondsRealtime(4.2f);
            Require((Heard("Alarm im Orbit")??Heard("Abfangkurs"))?.isPlaying==true,"An observed space attack selects the orbital battle score");
            fleet.State.Relations[0].Relation=RelationKind.Peace;
            controller.SetSimulationPaused(false);
            yield return new WaitForSecondsRealtime(15);
            var spaceMusic=Heard("Zwischen den Welten")??Heard("Transit im Sternenlicht");
            Require(spaceMusic?.isPlaying==true && Heard("Alarm im Orbit")==null && Heard("Abfangkurs")==null,
                "After a quiet interval the space score resumes and the battle channel stops");
            string nextTitle=spaceMusic.clip.name=="Zwischen den Welten"?"Transit im Sternenlicht":"Zwischen den Welten";
            spaceMusic.time=spaceMusic.clip.length-1;
            yield return new WaitForSecondsRealtime(2.4f);
            Require(Heard(nextTitle)?.isPlaying==true,"A continuing peaceful flight crosses over to a different matching track");
            controller.SetSimulationPaused(true);
            fleet.State.Relations[0].Relation=RelationKind.War;
            var laserShip=TrafficVisualShip(fleet,ShipKind.Corvette,40,40,40,40);
            var rocketShip=TrafficVisualShip(fleet,ShipKind.TorpedoShip,40,40.5,40,40);
            var contact=TrafficVisualShip(fleet,ShipKind.Freighter,41,40,44,40);contact.OwnerId=2;
            var freighterInGroup=TrafficVisualShip(fleet,ShipKind.Freighter,39,39,39,39);
            Require(controller.SelectShip(freighterInGroup.Id) && controller.SelectShip(laserShip.Id,true) && controller.SelectShip(rocketShip.Id,true),"Mixed fleet selected");
            controller.CloseContextPanel();
            controller.SetSpaceFocus(PrototypeController.SpacePosition(40.5,40));Camera.main.orthographicSize=2;
            yield return null;yield return null;
            var attackPoint=controller.UnitSelectionScreenRect(contact.Id,true).center;
            Require(controller.IssueDefaultOrderAtScreen(attackPoint) && fleet.State.PendingCommands.FindAll(c=>c.Kind==CommandKind.AttackShip && c.TargetId==contact.Id).Count==2,
                "One click orders both armed ships to attack the same contact");
            fleet.State.Paused=false;fleet.Step();fleet.State.Paused=true;yield return null;yield return null;
            Require(laserShip.CombatTargetId==contact.Id && rocketShip.CombatTargetId==contact.Id && freighterInGroup.Order!=ShipOrder.Attack,
                "Both weapons retain the shared target and the freighter keeps its orders");
            var effectsRoot=controller.transform.Find("Beobachtete Gefechte");
            bool beam=false;
            foreach(Transform effect in effectsRoot)
                if(effect.name=="Leuchtspur" && effect.TryGetComponent<LineRenderer>(out var line))
                    beam|=Vector3.Distance(line.GetPosition(0),line.GetPosition(1))>1;
            Require(beam && Heard("PulseLaser")!=null && Heard("MissileIgnition")!=null,"Corvette beam spans both hulls and both weapons sound at launch");
            Require(fleet.State.Missiles?.Count==1 && effectsRoot.Find("Leuchtende Geschosspartikel").GetComponent<ParticleSystem>().particleCount>0,
                "Visible live missile emits a luminous trail");
            yield return Capture("space-laser-and-missile.png");Require(captureFailure==null,"Laser and guided missile captured");
            var ordered=contact.Order;
            fleet.State.Paused=false;fleet.Step(3);fleet.State.Paused=true;yield return null;yield return null;
            Require(contact.Order==ordered && Mathf.Abs((float)contact.VerticalVelocity)>.001f &&
                controller.ShipView(contact.Id)!=null,"The targeted freighter banks out of plane while retaining its order");
        }

        private bool VisibleCombatBurstGeometry(Transform burst)
        {
            if(burst==null || !burst.gameObject.activeInHierarchy)return false;
            var core=burst.Find("Feuerkern");if(core==null)return false;
            var renderer=core.GetComponent<Renderer>();
            if(renderer==null || !renderer.enabled || renderer.bounds.size.sqrMagnitude<.0001f)return false;
            var bounds=renderer.bounds;var camera=Camera.main;
            var centre=camera.WorldToScreenPoint(bounds.center);
            var edge=camera.WorldToScreenPoint(bounds.center+camera.transform.right*bounds.extents.magnitude);
            if(centre.z<=0 || !camera.pixelRect.Contains(centre) || Vector2.Distance(centre,edge)<1)return false;
            foreach(var spark in burst.GetComponentsInChildren<LineRenderer>())
                if(spark.enabled && spark.positionCount>1 && spark.widthMultiplier>0 && Vector3.Distance(spark.GetPosition(0),spark.GetPosition(1))>.0001f)return true;
            return false;
        }
    }
}
