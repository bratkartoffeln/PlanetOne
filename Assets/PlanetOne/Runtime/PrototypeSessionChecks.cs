using System;
using System.Collections;
using System.Globalization;
using System.IO;
using PlanetOne.Core;
using PlanetOne.Platform;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private void CheckSolarAngularSizesAndDepth()
        {
            var sky=controller.SpaceBackdropCamera;
            var bodies=GameObject.Find("Wandelsterne").transform;
            var sun=bodies.Find("Sonnenscheibe");var moon=bodies.Find("Mond");
            // The colony sky doubles body radii for legibility (D-108). Compare the underlying physical angles.
            float Diameter(Transform t){return 2*Mathf.Asin(t.lossyScale.x*.25f/Vector3.Distance(t.position,sky.transform.position))*Mathf.Rad2Deg;}
            float solar=Diameter(sun),lunar=Diameter(moon);
            Require(solar>.51f && solar<.55f && lunar>.47f && lunar<.59f,"Physical angular diameters from Earth: Sun "+solar+"°, Moon "+lunar+"°");
            var pose=sky.transform.rotation;float fov=sky.fieldOfView;int mask=Camera.main.cullingMask;
            var pos=moon.position;var scale=moon.localScale;
            try
            {
                Camera.main.cullingMask=0;sky.transform.LookAt(sun.position);sky.fieldOfView=3;
                var ray=sun.position-sky.transform.position;
                float Probe(float depth,string label)
                {
                    moon.position=sky.transform.position+depth*ray;
                    moon.localScale=Vector3.one*(sun.lossyScale.x*.65f*depth);
                    var frame=CaptureSkyFrame(label);
                    float value=SkyLuminance(frame,sky,sun.position);
                    Destroy(frame);return value;
                }
                float hidden=Probe(1.5f,"sun-foreground"),transit=Probe(.5f,"moon-foreground");
                Require(hidden>.8f && transit<hidden-.25f,"Solar occultation and lunar transit rendered in depth order: "+hidden+" / "+transit);
            }
            finally
            {
                moon.position=pos;moon.localScale=scale;sky.transform.rotation=pose;sky.fieldOfView=fov;Camera.main.cullingMask=mask;
            }
        }

        private void CheckCloudMotion(Renderer clouds)
        {
            // Fixed camera, light and Earth orientation. Subtract the matching clear
            // sky at each instant so animated water cannot count as moving weather.
            float now=Shader.GetGlobalFloat("_PlanetOneSeconds");
            Texture2D[] frames=new Texture2D[4];
            try
            {
                for(int i=0;i<4;i++)
                {
                    clouds.enabled=i%2==0;
                    Shader.SetGlobalFloat("_PlanetOneSeconds",now+(i/2)*(float)SolarBody.Get(399).SpinPeriodSeconds);
                    frames[i]=CaptureSkyFrame("earth-weather-"+i);
                }
                float difference=0;int samples=0;
                for(int y=frames[0].height/4;y<frames[0].height*3/4;y+=6)
                    for(int x=frames[0].width/4;x<frames[0].width*3/4;x+=6)
                    {
                        float cloudy=frames[0].GetPixel(x,y).grayscale-frames[1].GetPixel(x,y).grayscale;
                        float later=frames[2].GetPixel(x,y).grayscale-frames[3].GetPixel(x,y).grayscale;
                        difference+=Mathf.Abs(later-cloudy);samples++;
                    }
                Require(difference/samples>.002f,"Cloud cover moves relative to fixed Earth over one rotation: "+difference/samples);
            }
            finally
            {
                clouds.enabled=true;Shader.SetGlobalFloat("_PlanetOneSeconds",now);
                foreach(var frame in frames)if(frame!=null)Destroy(frame);
            }
        }

        private IEnumerator RunCampaignChecks()
        {
            controller.ConfigureSessionTestPath(Path.Combine(outputDirectory,"campaign"),true);
            controller.ShowCampaignCatalogue();
            Require(!controller.RequestMission(MissionId.VesperConvoy),"Chapter two is initially locked");
            yield return null;yield return Capture("campaign-selection.png");
            Require(controller.RequestMission(MissionId.FirstHarvest),"Chapter one can start");
            var game=controller.Simulation;
            controller.SetMenuVisible(false);
            Require(game.SystemName=="Sol" && game.State.Planets.Count==18,"Chapter one opens the Solar System");
            controller.SetSimulationPaused(true);yield return null;yield return Capture("campaign-sol-inner.png");
            foreach(var world in game.State.Planets)
            {
                var body=controller.CelestialView(world.Id);
                Require(body.gameObject.activeSelf && body.GetComponent<Renderer>().sharedMaterial.mainTexture.name==world.SolarCatalogueId.ToString(),
                    "Catalogue and global albedo available for "+world.Name);
            }
            Require(controller.CelestialView(6).Find("Saturnringe")!=null,"Saturn displays its ring system");
            var lunarBody=controller.Simulation.FindPlanet(9);
            var zeroMeridian=new Vector3(1,0,-1).normalized;
            for(int i=0;i<32;i++)
            {
                double t=lunarBody.OrbitPeriodSeconds*i/32;
                var pos=OrbitalMotion.Position(lunarBody,t);
                var earthward=new Vector3(-(float)pos.X,0,-(float)pos.Y).normalized;
                var rotation=PrototypeController.PlanetAxialRotation(lunarBody,t);
                Require(Vector3.Angle(rotation*zeroMeridian,earthward)<10 &&
                    Mathf.Abs(Vector3.Angle(rotation*Vector3.up,Vector3.up)-6.68f)<.01f,
                    "Lunar near side and inclined pole track mean Earth through a full orbit");
            }
            controller.FocusPlanet(8,false);var neptune=controller.CelestialView(8).position;
            controller.SetSpaceFocus(neptune);
            Require(Vector3.Distance(neptune,controller.SpaceFocus)<.01f,"Camera can pan to Neptune outside the old system limit");
            controller.SetSpaceFocus(Vector3.zero);controller.ZoomSystem(-22);yield return null;
            var edge=Camera.main.WorldToViewportPoint(neptune);
            Require(edge.x>=0 && edge.x<=1 && edge.y>=0 && edge.y<=1 && edge.z<Camera.main.farClipPlane,
                "The full system remains visible to Neptune at overview zoom");
            controller.ZoomSystem(22);
            controller.FocusPlanet(6,false);controller.ZoomSystem(12);
            yield return null;yield return Capture("campaign-sol-saturn-rings.png");
            foreach(int id in new[]{1,2,3,4,10,11,5,6,15,7,8})
            {
                var world=game.FindPlanet(id);
                controller.SetView(id);controller.SetColonyZoom(13);yield return null;
                var surface=GameObject.Find(PlanetEnvironment.Airborne(world)?"Wolkendecke unter den Stationen":"Durchgehendes Relief");
                var mat=surface.GetComponent<Renderer>().sharedMaterial;
                Require(mat.GetFloat("_Solar")==1 && mat.GetTexture("_WorldMap")!=null && mat.shader.isSupported,
                    "Surface relief and mapped material rendered on "+world.Name);
                var weather=surface.transform.parent.Find("Wolkenschicht");
                Require((weather!=null)==(world.Kind==PlanetKind.Temperate),"Climate-appropriate cloud shell on "+world.Name);
                if(id==1)
                {
                    CheckCloudMotion(weather.GetComponent<Renderer>());
                    CheckSolarAngularSizesAndDepth();
                    var earth=PrototypeController.PlanetAxialRotation(world,0);
                    var noon=PrototypeController.PlanetAxialRotation(world,300*OrbitalMotion.CelestialRate);
                    var midnight=PrototypeController.PlanetAxialRotation(world,600*OrbitalMotion.CelestialRate);
                    Require(Quaternion.Angle(earth,noon)>179.9f && Quaternion.Angle(earth,midnight)<.05f,
                        "Earth completes half a sidereal turn in five real minutes and a full turn in ten at 1x");
                }
                if(id==15)
                {
                    var sky=controller.SpaceBackdropCamera;
                    var saturn=GameObject.Find("Wandelsterne").transform.Find("Saturn");
                    float opening=Mathf.Asin(Mathf.Abs(Vector3.Dot(saturn.up,(sky.transform.position-saturn.position).normalized)))*Mathf.Rad2Deg;
                    Require(opening<1 && saturn.Find("Saturnringe").gameObject.activeInHierarchy,"Saturn rings seen nearly edge-on from Titan ("+opening+" degrees)");
                }
                if(id>=5 && id<=8)
                {
                    controller.SetColonyZoom(24);yield return null;
                    var ring=surface.transform.parent.Find(world.Name+"ringe");
                    var orbitalRing=controller.CelestialView(id).Find(world.Name+"ringe");
                    Require(ring!=null && orbitalRing!=null && ring.GetComponent<MeshFilter>().sharedMesh==orbitalRing.GetComponent<MeshFilter>().sharedMesh &&
                        Mathf.Abs(ring.lossyScale.x-2*PrototypeController.ColonyRadius(world))<.001f,"Equatorial ring matches the orbital profile and radius on "+world.Name);
                }
                yield return Capture("campaign-sol-"+world.Name+".png");
            }
            controller.SetView(1);controller.SetSimulationPaused(false);
            var hq=game.FindPlanet(1).Buildings[0];
            Require(controller.RequestConstruction(1,BuildingKind.Farm,hq.X+2,hq.Y-1),"Place the first hydroponics farm");
            game.Step(45);controller.SetSimulationPaused(true);yield return null;
            Require(controller.SaveSessionSlot("slot-1") && controller.LoadSessionSlot("slot-1"),"Mid-construction campaign slot can be restored");
            game=controller.Simulation;controller.SetSimulationPaused(false);
            for(int i=0;i<2000 && game.State.MissionResult==MissionResult.Active;i++)game.Step();
            yield return null;yield return null;
            Require(game.State.MissionResult==MissionResult.Won && controller.CurrentSessionPage==SessionPage.Guide,"Winning chapter displays its result");
            yield return new WaitForSecondsRealtime(4.2f);
            Require(Array.Exists(controller.GetComponents<AudioSource>(),s=>s.isPlaying && s.clip?.name=="Jenseits des Sprungtors"),"Victory plays its musical finale");
            yield return Capture("campaign-first-victory.png");
            Require(controller.RequestMission(MissionId.VesperConvoy),"Victory opens chapter two");
            controller.SetMenuVisible(false);controller.OpenJumpConnection();
            game=controller.Simulation;
            Require(controller.RequestSpaceOrder(CommandKind.JumpSystem,game.State.Ships[0].Id,value:(int)ResourceKind.Crystals,amount:12),"Send the real convoy");
            controller.ViewLinkedSystem();
            for(int i=0;i<1400 && game.State.MissionResult==MissionResult.Active;i++)game.Step();
            yield return null;yield return null;
            Require(game.State.MissionResult==MissionResult.Won && controller.Simulation.MissionProgress==12,"Both chapters completed from the destination view");
            yield return Capture("campaign-finale.png");
            Require(controller.LoadSessionSlot("slot-1") && controller.RequestMission(MissionId.LostFreighter),"Older slot and standalone selection work after the campaign");
            controller.ResolveSessionConfirmation(true);game=controller.Simulation;
            controller.SetMenuVisible(false);
            game.Step((int)game.MissionTicksLeft);
            yield return null;yield return null;
            Require(game.State.MissionResult==MissionResult.Lost,"Missed recovery window ends the standalone mission");
            yield return Capture("campaign-timeout.png");
            Require(controller.RequestMission(MissionId.LostFreighter) && controller.Simulation.State.Tick==0,"Restart restores the lost freighter");
            controller.ConfigureSessionTestPath(Path.Combine(outputDirectory,"campaign"),true);
            Require(controller.RequestMission(MissionId.VesperConvoy),"Reopening the profile keeps earned access");
            Require(controller.RequestMission(MissionId.ReliefConvoy),"Standalone relief mission can be selected");
            controller.ResolveSessionConfirmation(true);
            game=controller.Simulation;
            Require(game.State.Mission==MissionId.ReliefConvoy && controller.CurrentSessionPage==SessionPage.Guide,
                "Relief mission opens with a briefing");
            yield return null;yield return Capture("relief-01-briefing.png");
            controller.OpenReliefTransport();
            Require(controller.SpaceWorkspace==2 && controller.SupplyWorkspace==1 && controller.SelectedShipCount==1,
                "Briefing opens the existing freight workflow with the carrier selected");
            controller.SetSimulationPaused(false);
            var source=game.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            int parts=(int)ResourceKind.Parts;
            for(int i=0;i<6000 && source.Inventory[parts]<GameSimulation.ReliefParts;i++)game.Step();
            var carrier=game.State.Ships.Find(s=>s.Kind==ShipKind.Freighter);
            Require(source.Inventory[parts]>=GameSimulation.ReliefParts &&
                controller.RequestSpaceOrder(CommandKind.AssignFreight,carrier.Id,source.Id,GameSimulation.ReliefOutpostId,parts,GameSimulation.ReliefParts),
                "The relief fleet collects locally produced parts");
            for(int i=0;i<6000 && !(carrier.Rocket!=null && carrier.Rocket.Descending && carrier.Rocket.Progress<.2);i++)game.Step();
            Require(carrier.Rocket!=null && carrier.Rocket.Descending && game.MissionProgress==0,
                "Frachtlander docks before completing the port objective");
            controller.SetSimulationPaused(true);yield return null;yield return null;
            controller.FocusRocket(carrier.Rocket);yield return null;yield return Capture("relief-02-docking.png");
            Require(controller.SaveSessionSlot("slot-2") && controller.LoadSessionSlot("slot-2"),"Reload relief cargo while docked");
            game=controller.Simulation;controller.SetSimulationPaused(false);
            for(int i=0;i<4500 && game.State.MissionResult==MissionResult.Active;i++)game.Step();
            var site=game.FindBuilding(game.State.ReliefPortSiteId);
            Require(game.State.MissionResult==MissionResult.Won && site.Built,"Surface delivery and construction win the restored mission");
            yield return null;yield return Capture("relief-03-victory.png");
        }

        private IEnumerator RunSessionChecks()
        {
            string directory=Path.Combine(outputDirectory,"sessions");var slots=new SaveSlots(directory);
            controller.ConfigurePresentationTestPath(Path.Combine(outputDirectory,"sessions-presentation.json"));
            controller.ConfigureSessionTestPath(directory,true);
            Require(!controller.HasActiveSession,"Title screen does not start a playable fixture");
            yield return new WaitForSecondsRealtime(4.2f);
            Require(Array.Exists(controller.GetComponents<AudioSource>(),s=>s.isPlaying && s.clip!=null && s.clip.name=="Aufbruch zu PlanetOne"),
                "The title screen plays the designated PlanetOne title recording");
            long tick=controller.Simulation.State.Tick;yield return null;yield return null;
            Require(controller.Simulation.State.Tick==tick && !controller.IsWorldPoint(controller.WorldViewport.center),"Title holds simulation time and blocks world input");
            controller.HandleShortcut(KeyCode.Escape);
            Require(!controller.HasActiveSession && controller.CurrentSessionPage==SessionPage.Home && !controller.HandleShortcut(KeyCode.Space),"Escape cannot enter the preview simulation");
            yield return Capture("sessions-title.png");Require(captureFailure==null,captureFailure??"Title screen captured");
            var before=controller.Simulation;
            Require(!controller.RequestNewSession(0,"not a seed") && ReferenceEquals(before,controller.Simulation),"Invalid seed does not replace the running state");
            Require(controller.RequestNewSession(0,"8026") && controller.HasActiveSession && !controller.HasSessionConfirmation,"First normal game starts without a discard prompt");
            string reference=SaveCodec.ToJson(GameSimulation.CreateReferenceScenario(8026).State);
            Require(SaveCodec.ToJson(controller.Simulation.State)==reference,"Menu starts the actual deterministic F05 economy without bonus grants");
            yield return null;yield return null;
            Require(SaveCodec.ToJson(controller.Simulation.State)==reference && !controller.Simulation.State.Paused,"Guide freezes time without rewriting the simulation pause flag");
            controller.RequestNewSession(2,"2026");
            Require(controller.HasSessionConfirmation && SaveCodec.ToJson(controller.Simulation.State)==reference,"Replacing a live game waits for explicit confirmation");
            controller.ResolveSessionConfirmation(false);
            Require(SaveCodec.ToJson(controller.Simulation.State)==reference,"Cancelled new game keeps the complete old state");
            controller.RequestNewSession(2,"2026");controller.ResolveSessionConfirmation(true);
            Require(SaveCodec.ToJson(controller.Simulation.State)==SaveCodec.ToJson(GameSimulation.CreateAiScenario(2026).State),"War scenario uses its ordinary economy and validated scenario factory");
            controller.RequestNewSession(1,"2026");controller.ResolveSessionConfirmation(true);
            Require(SaveCodec.ToJson(controller.Simulation.State)==SaveCodec.ToJson(GameSimulation.CreateDiplomacyScenario(2026).State),"Diplomatic scenario uses its actual deterministic start");
            controller.RequestNewSession(0,"8026");controller.ResolveSessionConfirmation(true);
            long speedTick=controller.Simulation.State.Tick;
            controller.SetView(0);
            Require(controller.EffectiveGameSpeed==1 && controller.SetSimulationSpeed(10) && controller.EffectiveGameSpeed==10,
                "The system view starts at normal speed and accepts tenfold speed");
            controller.SetView(1);
            Require(controller.EffectiveGameSpeed==2 && !controller.SetSimulationSpeed(3) && controller.Simulation.State.TimeScale==10,
                "Terrain caps the active clock and blocks higher orders while retaining the system preference");
            controller.SetView(0);
            Require(controller.EffectiveGameSpeed==10,"Returning to space restores the selected system speed");
            controller.SetView(1);
            Require(controller.SetSimulationSpeed(.25) && controller.EffectiveGameSpeed==.25 && controller.Simulation.State.Tick==speedTick,
                "The terrain accepts quarter speed without advancing the menu clock");
            controller.SetSimulationPaused(true);reference=SaveCodec.ToJson(controller.Simulation.State);
            for(int page=0;page<4;page++)
            {controller.OpenGuideDestination(page);Require(SaveCodec.ToJson(controller.Simulation.State)==reference,"Guide navigation issues no simulation commands: "+page);controller.ShowSessionPage(SessionPage.Guide);}
            Require(controller.SaveGame() && controller.SessionIoPending,"F5 starts an asynchronous write");
            while(controller.SessionIoPending)yield return null;
            Require(controller.ActiveSlotId=="slot-1","First F5 saves to an empty slot");
            Require(SaveCodec.ToJson(slots.Load("slot-1"))==reference,"Quick save stores the complete current state");
            controller.SetSimulationPaused(false);controller.Simulation.Step(20);controller.SetSimulationPaused(true);string second=SaveCodec.ToJson(controller.Simulation.State);
            Require(second!=reference,"Overwrite fixture contains actual simulation progress");
            controller.RequestSaveSessionSlot("slot-1");
            Require(controller.HasSessionConfirmation && SaveCodec.ToJson(slots.Load("slot-1"))==reference,"Occupied slot remains untouched before confirmation");
            controller.ResolveSessionConfirmation(false);
            Require(SaveCodec.ToJson(slots.Load("slot-1"))==reference,"Cancelled overwrite preserves the saved game");
            controller.RequestSaveSessionSlot("slot-1");controller.ResolveSessionConfirmation(true);
            while(controller.SessionIoPending)yield return null;
            Require(SaveCodec.ToJson(slots.Load("slot-1"))==second && SaveCodec.ToJson(slots.Load("slot-1",true))==reference,"Confirmed overwrite creates the correct independent backup");
            controller.ShowSessionPage(SessionPage.Load);var running=controller.Simulation;
            controller.RequestLoadSessionSlot("slot-1",true);controller.ResolveSessionConfirmation(false);
            Require(ReferenceEquals(running,controller.Simulation) && SaveCodec.ToJson(running.State)==second,"Cancelled backup load keeps the running game");
            File.WriteAllText(slots.PathFor("slot-1"),"{damaged");
            controller.RequestLoadSessionSlot("slot-1");controller.ResolveSessionConfirmation(true);
            while(controller.SessionIoPending)yield return null;
            Require(controller.SessionError!=null && ReferenceEquals(running,controller.Simulation) && controller.ActiveSlotId=="slot-1","Damaged load keeps state and active slot binding");
            controller.ShowSessionPage(SessionPage.Load);yield return Capture("sessions-damaged.png");Require(captureFailure==null,captureFailure??"Corrupt slot and explicit backup captured");
            controller.RequestLoadSessionSlot("slot-1",true);controller.ResolveSessionConfirmation(true);
            Require(controller.SessionIoPending,"Restoring the backup starts asynchronously");
            while(controller.SessionIoPending)yield return null;
            Require(SaveCodec.ToJson(controller.Simulation.State)==reference,"Explicit backup restores exactly the previous state");
            Require(controller.SaveGame(),"Started recovery save");
            while(controller.SessionIoPending)yield return null;
            Require(SaveCodec.ToJson(slots.Load("slot-1",true))==reference,"Saving recovery retains the good backup");
            Require(controller.SaveSessionSlot("slot-2") && controller.ActiveSlotId=="slot-2","Saving a second slot changes only that session's destination");
            string legacy=slots.PathFor("prototype-save");SnapshotStore.Save(legacy,GameSimulation.CreateDefault(19).State);string legacyBytes=File.ReadAllText(legacy);
            Require(controller.LoadSessionSlot("prototype-save") && controller.ActiveSlotId==null,"Old saves load without becoming an overwrite destination");
            Require(controller.SaveGame(),"Started legacy save");
            while(controller.SessionIoPending)yield return null;
            Require(controller.ActiveSlotId=="slot-3" && File.ReadAllText(legacy)==legacyBytes,"F5 after legacy load chooses a free slot and preserves the old file");
            foreach(Action start in new Action[]{controller.StartSolarTestMap,controller.StartPlanetEnvironmentFixture,controller.StartSpaceFixture,
                controller.StartInvasionFixture,controller.StartMilitaryFixture,controller.StartAsteroidFixture,controller.StartDiplomacyFixture,controller.StartFleetBattleFixture})
            {
                start();controller.SetSimulationPaused(true);yield return null;
                var test=controller.Simulation;
                test.State.Paused=false;test.Step();test.State.Paused=true;
                SaveCodec.Validate(test.State);
                Require(controller.ActiveSlotId==null,"Fixture opens and advances independently: "+start.Method.Name);
            }
            Require(controller.RestorePreviousSession() && controller.ActiveSlotId=="slot-3","Returning from a fixture restores the previous save destination");
            controller.Simulation.State.Paused=true;controller.SetMenuVisible(false);
            Require(controller.HandleShortcut(KeyCode.F9) && controller.HasSessionConfirmation,"F9 requests confirmation before discarding live progress");
            controller.HandleShortcut(KeyCode.Escape);
            Require(!controller.HasSessionConfirmation && controller.CurrentSessionPage==SessionPage.Load,"Escape cancels the load confirmation");
            for(int i=4;i<=SaveSlots.Count;i++)slots.Save(SaveSlots.Id(i),controller.Simulation.State);
            controller.RequestNewSession(0,"8027");controller.ResolveSessionConfirmation(true);
            Require(!controller.SaveGame() && controller.CurrentSessionPage==SessionPage.Save && controller.ActiveSlotId==null,"Full slots open a choice instead of overwriting another game");
            Require(File.ReadAllText(legacy)==legacyBytes && SaveCodec.ToJson(slots.Load("slot-2"))==reference,"Full catalog and new session preserve prior games");
            var savedTextScale=controller.TextScale;
            controller.SetTextScale(1.4f,false);
            controller.ShowSessionPage(SessionPage.Load);
            controller.SelectSlotPage(1);
            while(!controller.VisibleSlotTitlesReady)yield return null;
            yield return Capture("sessions-archive.png");
            Require(controller.MenuContentFits,"Older saves on the second load page fit at maximum text size");
            controller.SelectSlotPage(0);
            while(!controller.VisibleSlotTitlesReady)yield return null;
            yield return Capture("sessions-full-catalogue.png");
            Require(controller.MenuContentFits,"All eight slots, backup action and archive navigation fit together");
            for(int page=0;page<4;page++)
            {
                controller.ShowSettingsPage(page);yield return null;yield return new WaitForEndOfFrame();
                Require(controller.MenuContentFits,"Settings page fits at maximum text size: "+page);
            }
            yield return Capture("sessions-audio.png");
            Require(captureFailure==null,"Audio settings captured");
            yield return new WaitForSecondsRealtime(4.2f);
            var channels=controller.GetComponents<AudioSource>();
            var music=Array.Find(channels,source=>source.isPlaying && source.clip!=null && source.clip.loadType==AudioClipLoadType.Streaming);
            var effects=Array.Find(channels,source=>!source.loop && source.clip==null);
            Require(music!=null && effects!=null,"Streaming music plays throughout menu navigation");
            var clips=Resources.LoadAll<AudioClip>("Audio");
            Require(clips.Length==29 && Array.FindAll(clips,c=>c.loadType==AudioClipLoadType.Streaming && c.length>120).Length==11,
                "Eleven streaming tracks and eighteen effect clips shipped");
            foreach(var clip in clips)
            {
                if(clip.loadType==AudioClipLoadType.Streaming)continue;
                var samples=new float[Mathf.Min(8192,clip.samples)*clip.channels];
                Require(clip.GetData(samples,0) && Array.Exists(samples,s=>Mathf.Abs(s)>.001f),"Decoded effect waveform: "+clip.name);
            }
            controller.ChangeAudioMix(.7f,.6f,.2f,true);
            Require(music.volume==0 && effects.volume==0,"Mute silences music and effects together");
            controller.SetSettingsVisible(false);
            controller.ReloadPresentationSettings();
            Require(music.volume==0 && effects.volume==0,"Mute restored from settings");
            controller.ChangeAudioMix(.7f,.6f,.2f,false);
            controller.SetSettingsVisible(false);controller.ReloadPresentationSettings();
            Require(Mathf.Approximately(music.volume,.14f) && Mathf.Approximately(effects.volume,.42f),"Independent channel levels restored");
            controller.SetPlaylistMode(true);controller.SelectPlaylistTrack(7);
            yield return new WaitForSecondsRealtime(2.4f);
            controller.ReloadPresentationSettings();
            controller.ShowSettingsPage(3);controller.OpenPlaylist();
            yield return null;yield return new WaitForEndOfFrame();
            Require(controller.MenuContentFits,"Playlist fits at maximum text size");
            yield return Capture("sessions-playlist.png");Require(captureFailure==null,"Playlist captured");
            foreach(string title in new[]{"MyVeryOwnDeadShip","Transit im Sternenlicht","Abfangkurs","Unter Sperrfeuer"})
            {
                var current=Array.Find(channels,source=>source.isPlaying && source.clip?.name==title);
                Require(current!=null && !current.loop,"Manual playlist plays "+title+" in order");
                current.time=current.clip.length-1;
                yield return new WaitForSecondsRealtime(2.4f);
            }
            Require(Array.Exists(channels,source=>source.isPlaying && source.clip?.name=="Aufbruch zu PlanetOne"),"Playlist wraps to its first title");
            controller.SelectPlaylistTrack(2);yield return new WaitForSecondsRealtime(2.4f);
            var survey=Array.Find(channels,source=>source.isPlaying && source.clip?.name=="Stille Kartografie");
            Require(survey!=null,"Selected playlist title starts");
            survey.time=survey.clip.length-1;
            yield return new WaitForSecondsRealtime(2.4f);
            Require(Array.Exists(channels,source=>source.isPlaying && source.clip?.name=="Lichter der Kolonie"),"Manual selection continues at its successor");
            controller.SetPlaylistMode(false);
            controller.ShowCampaignCatalogue();yield return null;yield return new WaitForEndOfFrame();
            Require(controller.MenuContentFits,"Campaign catalogue fits at maximum text size");
            controller.ShowFreeGames();
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                controller.SetInterfaceLayout(layout);
                foreach(SessionPage page in new[]{SessionPage.Home,SessionPage.NewGame,SessionPage.Save,SessionPage.Load,SessionPage.Guide,SessionPage.Fixtures})
                {
                    controller.ShowSessionPage(page);tick=controller.Simulation.State.Tick;yield return null;
                    if(page==SessionPage.Load || page==SessionPage.Save)
                        while(!controller.VisibleSlotTitlesReady)yield return null;
                    yield return new WaitForEndOfFrame();
                    Require(controller.MenuContentFits,"Page fits without scrolling: "+layout+"/"+page);
                    Require(!controller.IsWorldPoint(controller.WorldViewport.center) && controller.Simulation.State.Tick==tick,"Session page blocks input and freezes time: "+layout+"/"+page);
                    yield return Capture("sessions-"+layout+"-"+page+".png");Require(captureFailure==null,captureFailure??("Session page captured: "+layout+"/"+page));
                }
            }
            controller.SetTextScale(savedTextScale,false);
            controller.ShowSessionPage(SessionPage.Home);tick=controller.Simulation.State.Tick;
            controller.HandleShortcut(KeyCode.Escape);
            yield return new WaitForSecondsRealtime(RealTimeForSimulation(1.5*Definitions.TickSeconds));
            Require(controller.Simulation.State.Tick>tick,"Closing the menu resumes an unpaused game");
            controller.SetSimulationPaused(true);tick=controller.Simulation.State.Tick;controller.ShowSessionPage(SessionPage.Home);controller.HandleShortcut(KeyCode.Escape);yield return new WaitForSecondsRealtime(.15f);
            Require(controller.Simulation.State.Tick==tick && controller.Simulation.State.Paused,"Closing the menu preserves a player-paused game");
            controller.ShowSessionPage(SessionPage.Fixtures);yield return null;
            yield return Capture("sessions-solar-test-map.png");
            controller.StartSolarTestMap();controller.SetSimulationPaused(true);
            var free=controller.Simulation;
            var depot=free.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            Require(free.State.SpaceTestFixture && free.State.Mission==MissionId.None && free.State.Planets.Count==18 &&
                System.Array.TrueForAll(depot.Inventory,n=>n==1000),"Solar free-play fixture starts with a thousand of each stock and no deadline");
            foreach(int previousWorld in new[]{6,7})
            {
                controller.StartPlanetEnvironmentFixture();controller.SetView(previousWorld);
                Require(controller.OpenPlanetId==previousWorld,"Replacement fixture opens its ocean or gas world: "+previousWorld);
                int seed=9180+previousWorld;
                Require(controller.RequestNewSession(0,seed.ToString()) && controller.HasSessionConfirmation,"Replacing a fixture still asks before discarding it");
                controller.ResolveSessionConfirmation(true);yield return null;
                Require(controller.OpenPlanetId==0 && !controller.IsViewTransitioning && controller.Simulation.FindPlanet(previousWorld)==null,
                    "Session replacement clears a previous world that does not exist in the new scenario: "+previousWorld);
                Require(SaveCodec.ToJson(controller.Simulation.State)==SaveCodec.ToJson(GameSimulation.CreateReferenceScenario(seed).State),
                    "Ocean/gas fixture replacement preserves the exact new reference economy: "+previousWorld);
            }
            controller.SetMenuVisible(false);controller.SetView(0);controller.SetSpaceFocus(Vector3.zero);controller.CloseContextPanel();yield return null;
            Require(controller.SelectStarAtScreen(Camera.main.WorldToScreenPoint(Vector3.zero)) && controller.StarSelected,"Replacement test selects the actual central star");
            Require(controller.RequestNewSession(0,"9188") && controller.HasSessionConfirmation,"Star selection does not bypass session confirmation");
            controller.ResolveSessionConfirmation(true);yield return null;
            Require(controller.OpenPlanetId==0 && !controller.StarSelected && controller.Simulation.FindPlanet(controller.SelectedPlanetId)!=null &&
                SaveCodec.ToJson(controller.Simulation.State)==SaveCodec.ToJson(GameSimulation.CreateReferenceScenario(9188).State),
                "Starting a new reference game after star selection selects a valid world without dereferencing the star sentinel");
            controller.RequestNewSession(3,"123");controller.ResolveSessionConfirmation(true);
            controller.SetSimulationPaused(true);controller.OpenJumpConnection();
            var home=controller.Simulation;var vessel=home.State.Ships[0];
            Require(home.OtherSystem!=null && controller.SelectShip(vessel.Id),"Jump scenario starts with a selectable local freighter");
            controller.OpenJumpConnection();yield return null;
            yield return Capture("m12-departure.png");Require(captureFailure==null,"Departure panel rendered");
            Require(controller.RequestSpaceOrder(CommandKind.JumpSystem,vessel.Id,value:(int)ResourceKind.Metal,amount:12),"Fleet controls submit a loaded jump");
            controller.SetSimulationPaused(false);home.Step();
            for(int i=0;i<2000 && home.State.JumpFlights.Count==0;i++)home.Step();
            home.Step(19);controller.SetSimulationPaused(true);
            controller.ViewLinkedSystem();yield return null;
            Require(controller.RenderedShipCount==0 && home.State.JumpFlights.Count==1,"Destination map keeps the travelling ship off its sensor display");
            yield return Capture("m12-transit.png");Require(captureFailure==null,"Transit manifest rendered");
            Require(controller.SaveSessionSlot("slot-8",true) && controller.LoadSessionSlot("slot-8") &&
                controller.Simulation.State.JumpFlights.Count==1,"Saving from Vesper preserves both systems and the flight");
            home=controller.Simulation;controller.SetSimulationPaused(false);home.Step(GameSimulation.JumpTravelTicks-20);
            controller.SetSimulationPaused(true);controller.ViewLinkedSystem();yield return null;
            Require(controller.ActiveSlotId=="slot-8" && controller.RenderedShipCount==1 &&
                controller.Simulation.State.Ships[0].Cargo[(int)ResourceKind.Metal]==12,"Arrival is visible with its original cargo and active slot");
            yield return Capture("m12-arrival.png");Require(captureFailure==null,"Arrival panel rendered");
            var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"-referenceSave");
            if(arg>=0 && arg+1<args.Length && Array.IndexOf(args,"-sessionUiOnly")>=0)
            {
                string copy=Path.Combine(outputDirectory,"large-session");
                var sample=new SaveSlots(copy);string path=sample.PathFor("slot-3");
                Directory.CreateDirectory(Path.GetDirectoryName(path));File.Copy(args[arg+1],path);
                controller.ConfigureSessionTestPath(copy);
                var timer=System.Diagnostics.Stopwatch.StartNew();
                controller.ShowSessionPage(SessionPage.Load);
                double menuMs=timer.Elapsed.TotalMilliseconds;
                controller.RequestLoadSessionSlot("slot-3");controller.ResolveSessionConfirmation(true);
                int loadStart=Time.frameCount;
                yield return Capture("slot-loading.png");
                while(controller.SessionIoPending)yield return null;
                int loadFrames=Time.frameCount-loadStart;
                Require(controller.ActiveSlotId=="slot-3" && loadFrames>=2,"Player renders frames while reading the reference slot");
                controller.SetSimulationPaused(true);long savedTick=controller.Simulation.State.Tick;
                Require(controller.SaveGame(),"F5 writes back to the isolated reference copy");
                int writeStart=Time.frameCount;
                yield return Capture("slot-saving.png");
                while(controller.SessionIoPending)yield return null;
                int writeFrames=Time.frameCount-writeStart;
                Require(writeFrames>=2 && controller.Simulation.State.Tick==savedTick && sample.Load("slot-3").Tick==savedTick &&
                    File.Exists(path+".bak"),"Reference slot saves at a stable tick while the player renders");
                Debug.Log("Reference slot menu "+menuMs.ToString("F1",CultureInfo.InvariantCulture)+
                    " ms, load "+loadFrames+" frames, save "+writeFrames+" frames.");
            }
            controller.ConfigureSmokeSavePath(Path.Combine(outputDirectory,"smoke-save.json"));
        }
    }
}
