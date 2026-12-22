using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    /// <summary>Explicit graphics-enabled player smoke test, never installed during normal play.</summary>
    public sealed partial class PrototypeSmokeRunner : MonoBehaviour
    {
        private string outputDirectory;
        private string captureFailure;
        private readonly List<string> results = new List<string>();
        private PrototypeController controller;

        public static bool IsRequested
        {
            get
            {
                foreach (string argument in Environment.GetCommandLineArgs())
                    if (string.Equals(argument, "-planetOneSmoke", StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
        }

        private IEnumerator Start()
        {
            if (!IsRequested) { Destroy(this); yield break; }
            Application.runInBackground=true;
            Exception setupFailure = null;
            try
            {
                outputDirectory = ReadOutputPath();
                Directory.CreateDirectory(outputDirectory);
                controller = GetComponent<PrototypeController>();
                Require(controller != null && controller.Simulation != null, "Controller and simulation initialized");
                controller.ConfigureSmokeSavePath(Path.Combine(outputDirectory, "smoke-save.json"));
                Require(!string.Equals(controller.ActiveSavePath, PrototypeController.SavePath, StringComparison.OrdinalIgnoreCase), "Smoke uses separate storage");
            }
            catch (Exception exception) { setupFailure = exception; }
            if (setupFailure != null) { Complete(false, setupFailure); yield break; }

            IEnumerator run = Array.IndexOf(Environment.GetCommandLineArgs(),"-colonizationOnly")>=0 ? RunMoonColonizationChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-shadowsOnly")>=0 ? RunShadowChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-groundPhysicsOnly")>=0 ? RunGroundPhysicsChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-waterOnly")>=0 ? RunWaterChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-strategicOnly")>=0 ? RunStrategicChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-researchOnly")>=0 ? RunResearchChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-colonyTrafficOnly")>=0 ? RunColonyTrafficChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-patrolOnly")>=0 ? RunPatrolChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-skyOnly")>=0 ? RunSkyChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-performanceOnly")>=0 ? RunPerformanceChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-balanceOnly")>=0 ? RunBalanceChecks() :
                Array.IndexOf(Environment.GetCommandLineArgs(),"-flightOnly")>=0?RunFlightVisibilityChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-campaignOnly")>=0?RunCampaignChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-cargoRocketOnly")>=0?RunCargoRocketChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-supplyNetworkOnly")>=0?RunSupplyNetworkChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-surfaceEdgeOnly")>=0?RunSurfaceEdgeChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-buildSidebarOnly")>=0?RunBuildSidebarChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-tankGateOnly")>=0?RunSavedTankGateChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-courierSpacingOnly")>=0?RunCourierSpacingChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-interactionOnly")>=0?RunInteractionChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-polishOnly")>=0?RunPolishChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-sessionUiOnly")>=0?RunSessionChecks():Array.IndexOf(Environment.GetCommandLineArgs(),"-commandUiOnly")>=0?RunCommandChecks():RunChecks();
            while (true)
            {
                bool hasNext = false;
                Exception failure = null;
                try { hasNext = run.MoveNext(); }
                catch (Exception exception) { failure = exception; }
                if (failure != null) { Complete(false, failure); yield break; }
                if (!hasNext) break;
                yield return run.Current;
            }
            Complete(true, null);
        }

        private IEnumerator RunStrategicChecks()
        {
            if(!controller.HasActiveSession)controller.RequestNewSession(0,"918");
            controller.SetMenuVisible(false);controller.StartMilitaryFixture();controller.SetSimulationPaused(true);controller.CloseContextPanel();
            var planet=controller.Simulation.FindPlanet(1);
            var tank=planet.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Tank);
            yield return null;yield return null;
            controller.SetSurfaceFocus(controller.UnitView(tank.Id).position);
            foreach(float zoom in new[]{3f,10f,12f,24f})
            {
                controller.SetColonyZoom(zoom);yield return null;yield return null;
                var rect=controller.StrategicUnitRect(tank.Id);
                Require(Mathf.Abs(rect.width-(zoom==3?0:28.8f))<.001f,"Ground marker pixel width at zoom "+zoom);
                if(zoom==24)
                {
                    Require(controller.BeginSurfaceSelection(rect.center) && controller.EndSurfaceSelection(rect.center) && controller.SelectedUnitCount>1,"A ground cluster selects multiple own units");
                    controller.UseControlGroup(1,true);
                    yield return new WaitForEndOfFrame();
                    Require(controller.DrawnUnitSelectionFrames==1 && controller.DrawnGroupBadges==1,"Ground cluster has one selection frame with its control group");
                    yield return Capture("markers-ground.png");Require(captureFailure==null,"Selected ground markers captured");
                }
            }
            controller.SetColonyZoom(3);yield return null;yield return new WaitForEndOfFrame();
            Require(!Camera.main.orthographic && Mathf.Abs(Camera.main.fieldOfView-12)<.05f,"Tactical terrain uses a narrow perspective lens");
            Require(controller.DrawnUnitSelectionFrames>1,"Close zoom restores individual unit frames");
            int previousCount=controller.SelectedUnitCount;
            controller.SelectUnit(tank.Id);controller.UseControlGroup(2,true);controller.UseControlGroup(1,false);
            Require(controller.SelectedUnitCount==previousCount-1 && controller.SelectUnit(tank.Id,true) &&
                controller.SelectedUnitCount==previousCount,"Reassigned tank is absent when recalling its old squad");
            controller.UseControlGroup(2,false);
            Require(controller.SelectedUnitCount==1 && controller.SelectUnit(tank.Id,true) && controller.SelectedUnitCount==1,"Tank belongs to its new squad");
            controller.SetColonyZoom(24);
            yield return null;
            var hq=planet.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            var hqMarker=controller.StrategicUnitRect(hq.Id,true);
            Require(hqMarker.width>0,"Headquarters marker visible");
            for(int click=0;click<2;click++)
                Require(controller.BeginSurfaceSelection(hqMarker.center) && controller.EndSurfaceSelection(hqMarker.center),"Headquarters marker click "+click);
            yield return new WaitForSecondsRealtime(1);
            var hqPoint=SurfaceSite.Position(hq.X,hq.Y,hq.Site);
            var hqPixel=controller.WorldScreen(new Vector3((float)hqPoint.X,0,(float)hqPoint.Y));
            Require(controller.StrategicUnitRect(hq.Id,true).width==0 && Vector2.Distance(hqPixel,Camera.main.pixelRect.center)<45,
                "Double clicking the headquarters flies to its close surface view");
            controller.SetColonyZoom(24);
            var opposite=controller.UnitView(tank.Id).position;
            opposite.x+=planet.Width*.5f;opposite.z=(planet.Height-1)*(float)HexGrid.RowHeight-opposite.z;
            controller.SetSurfaceFocus(opposite);yield return null;yield return null;
            Require(controller.StrategicUnitRect(tank.Id).width==0,"No marker through the back of the planet");
            foreach(var pair in new[]{new Vector2(0,planet.Height*.5f),new Vector2(planet.Width*.25f,planet.Height*.5f),new Vector2(planet.Width*.5f,.2f)})
            {
                var left=PrototypeController.GlobeNormal(planet,pair.x-.4f,pair.y)*50;
                var right=PrototypeController.GlobeNormal(planet,pair.x+.4f,pair.y)*50;
                var mid=PrototypeController.SurfaceFlightPoint(left,right,.5f,1);
                Require(Mathf.Abs(mid.magnitude-51)<.001f && Vector3.Angle(mid,left)<Vector3.Angle(right,left),
                    "Projectile uses the short arc and local vertical at chart position "+pair);
            }
            controller.StartSpaceFixture();controller.SetSimulationPaused(true);controller.SetView(0);controller.CloseContextPanel();
            var ship=controller.Simulation.State.Ships[0];yield return null;yield return null;
            controller.SetSpaceFocus(controller.ShipView(ship.Id).position);
            controller.ZoomSystem(50);yield return null;
            Require(controller.StrategicUnitRect(ship.Id).width==0,"Close ship model has no strategic marker");
            foreach(float relativeSize in new[]{.74f,.76f,2f,8f})
            {
                var camera=Camera.main;
                float steps=Mathf.Log(relativeSize*camera.pixelHeight*.008f/camera.orthographicSize)/Mathf.Log(.85f);
                controller.ZoomSystem(steps);yield return null;yield return null;
                float expected=relativeSize<.75f?0:28.8f;
                Require(Mathf.Abs(controller.StrategicUnitRect(ship.Id).width-expected)<.001f,"Ship marker pixel width at relative camera span "+relativeSize);
            }
            Require(controller.SelectShip(ship.Id),"Partial fleet selection");
            var other=controller.Simulation.State.Ships.Find(s=>s.Id!=ship.Id && s.OwnerId==ship.OwnerId && !s.Consumed && !s.Destroyed);
            controller.SelectShip(other.Id,true);controller.UseControlGroup(1,true);
            controller.SelectShip(ship.Id);controller.UseControlGroup(2,true);controller.UseControlGroup(1,false);
            Require(controller.SelectedShipCount==1 && controller.SelectShip(other.Id,true) &&
                controller.SelectedShipCount==1,"Old fleet group selects only its remaining ship");
            controller.UseControlGroup(2,false);
            yield return new WaitForEndOfFrame();
            Require(controller.DrawnUnitSelectionFrames==1 && controller.DrawnGroupBadges==1,"Selected fleet marker carries its new group number");
            var before=controller.StrategicUnitRect(ship.Id);
            var game=controller.Simulation;
            Require(game.Enqueue(new SimCommand{Kind=CommandKind.MoveShipPosition,Id=game.NextCommandId(),IssuerId=1,
                PlanetId=1,ActorId=ship.Id,X=(int)ship.X+25,Y=(int)ship.Y+12}),"Moving marker flight command accepted");
            for(int i=0;i<4;i++)
            {
                AdvanceSeconds(.5);yield return null;yield return null;
                var moving=controller.StrategicUnitRect(ship.Id);
                var modelPixel=(Vector2)Camera.main.WorldToScreenPoint(controller.ShipView(ship.Id).position);
                Require(moving.size==before.size && Vector2.Distance(moving.center,modelPixel)<.01f &&
                    controller.DrawnUnitSelectionFrames==1,"Moving marker retains diameter, centre and single frame "+i);
            }
            Require(Vector2.Distance(before.center,controller.StrategicUnitRect(ship.Id).center)>.05f,"Ship marker followed actual movement");
            var dock=controller.transform.GetComponentsInChildren<Transform>();
            Require(Array.Exists(dock,t=>t.name=="Orbitaler Frachthafen" && Mathf.Abs(t.localScale.x-.1f)<.0001f),"Orbital cargo dock uses fleet scale");
            yield return Capture("markers-fleet.png");Require(captureFailure==null,"Fleet markers captured");
            controller.SetInterfaceLayout(InterfaceLayout.OrbitalBridge,false);
            var home=controller.Simulation.FindPlanet(1);
            var port=home.Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            Require(controller.ListedBuilding(home,port) && !controller.ListedBuilding(home,new BuildingState{Kind=BuildingKind.Wall}) &&
                !controller.ListedBuilding(home,new BuildingState{Kind=BuildingKind.Gate}),"World building list includes the spaceport and excludes walls and gates");
            Require(controller.ToggleWorldBuildings(home.Id),"Expand buildings beneath their own world");
            yield return null;yield return Capture("system-buildings.png");
            Require(captureFailure==null && controller.ToggleWorldBuildings(home.Id)==false,"Building list can be collapsed again");
            Require(controller.OpenListedBuilding(home,port),"Select a listed surface building");
            while(controller.IsViewTransitioning)yield return null;
            Require(controller.OpenPlanetId==home.Id && controller.SelectedBuildingId==port.Id,"System building entry flies to its surface and selects the requested building");
            var colonyShip=game.State.Ships.Find(s=>s.Kind==ShipKind.ColonyShip);
            game.State.Paused=false;
            controller.RequestSpaceOrder(CommandKind.FlyShip,colonyShip.Id,planet:3);
            for(int i=0;i<4000 && !game.AtPlanetDock(colonyShip,3);i++)game.Step();
            controller.RequestSpaceOrder(CommandKind.Colonize,colonyShip.Id,planet:3);game.Step();game.State.Paused=true;
            var founded=game.FindPlanet(3);
            Require(colonyShip.Consumed && founded.Buildings.Count==1,"Paid colony ship founds the test colony");
            controller.SetView(3);controller.CloseContextPanel();controller.SetColonyZoom(3);
            var foundedHq=founded.Buildings[0];var hqModel=controller.ConstructionView(foundedHq.Id);
            controller.SetSurfaceFocus(hqModel.position);controller.SelectBuilding(foundedHq.Id);controller.CloseContextPanel();
            yield return null;yield return null;
            var grid=GeodesicGrid.ForPlacement(founded);
            var center=hqModel.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(hqModel.position).normalized;
            var field=grid.Nearest(new GlobeDirection(center.x,center.y,center.z));var target=grid.Center(field);
            Require(Vector3.Distance(center,new Vector3((float)target.X,(float)target.Y,(float)target.Z))*PrototypeController.ColonyRadius(founded)<.005f,
                "Rendered founding headquarters is centred on the physical placement grid");
            yield return Capture("founded-headquarters-grid.png");
            var generator=InvasionFixture.AddBuilding(game,3,BuildingKind.ShieldGenerator,9,6);generator.Operational=true;
            yield return null;yield return null;
            var shield=controller.ConstructionView(generator.Id).Find("Schildkuppel");
            Require(shield!=null && shield.gameObject.activeInHierarchy,"A newly powered surface generator raises its dome");
            var canopy=shield.GetComponent<MeshFilter>().sharedMesh.vertices;
            var expectedAngle=(float)GameSimulation.ShieldAngle(founded)*Mathf.Rad2Deg;
            for(int i=0;i<64;i++)
                Require(Mathf.Abs(Vector3.Angle(shield.position,shield.TransformPoint(canopy[i*14+1]))-expectedAngle)<.005f,
                    "Shield ground radius agrees with the geodesic protection area");
            Require(shield.TransformPoint(canopy[canopy.Length-1]).magnitude>shield.position.magnitude+1 &&
                shield.GetComponent<MeshRenderer>().sharedMaterial.renderQueue>=3000,"Transparent shield rises above the colony");
            controller.SetSurfaceFocus(controller.ConstructionView(generator.Id).position);controller.SetColonyZoom(4.8f);
            yield return null;yield return Capture("colony-local-shield.png");
            generator.Operational=false;yield return null;yield return null;
            Require(!shield.gameObject.activeInHierarchy,"Shield drops when its generator goes offline");
            controller.StartFleetBattleFixture();controller.SetSimulationPaused(true);yield return null;
            var battle=controller.Simulation;
            battle.State.Paused=false;battle.Step();battle.State.Paused=true;
            var engaged=battle.State.Ships.FindAll(s=>s.AutoCombatTargetId!=0);
            Require(engaged.Count==6 && new HashSet<long>(engaged.ConvertAll(s=>s.AutoCombatTargetId)).Count==6,
                "Both three-ship formations pursue different enemies without an attack order");
            battle.State.Paused=false;battle.Step(60);battle.State.Paused=true;
            yield return null;yield return Capture("automatic-fleet-engagement.png");
            controller.SetView(1);controller.CloseContextPanel();yield return null;
            var colony=battle.FindPlanet(1);
            var launchpad=colony.Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            controller.SetSurfaceFocus(controller.ConstructionView(launchpad.Id).position);controller.SetColonyZoom(4);
            controller.SelectBuilding(launchpad.Id);controller.CloseContextPanel();yield return null;yield return null;
            yield return Capture("fleet-base-foundations.png");
            foreach(var building in colony.Buildings)
            {
                var model=controller.ConstructionView(building.Id);var plate=model.Find("Fundament");
                if(plate==null)continue;
                var mesh=plate.GetComponent<MeshFilter>().sharedMesh;
                var middle=mesh.vertices[0];middle.y=0;
                Require(middle.magnitude<.10f,"Model sits on its own foundation: "+building.Kind+" offset "+middle.magnitude.ToString("F3"));
            }
            var rim=GameObject.Find("Auswahl").GetComponent<LineRenderer>();
            var rigid=controller.ConstructionView(launchpad.Id).GetComponent<ColonyModelAnchor>();
            var at=rigid.Frame.MultiplyPoint3x4(rigid.transform.position);
            for(int i=0;i<rim.positionCount;i++)
                Require(Vector3.Distance(rim.GetPosition(i),at)<.85f,"Selection rim encloses the physical spaceport");
            controller.StartFleetBattleFixture();controller.SetSimulationPaused(true);yield return null;
            battle=controller.Simulation;
            var yard=battle.State.Ships.Find(s=>s.OwnerId==1 && s.Kind==ShipKind.OrbitalYard);
            var cruiser=battle.State.Ships.Find(s=>s.OwnerId==1 && s.Kind==ShipKind.EscortFrigate);
            Require(controller.RequestInvasionOrder(CommandKind.InstallShipShield,cruiser.Id,yard.Id,yard.TargetPlanetId),"Fixture ship accepts an orbital shield refit");
            battle.State.Paused=false;
            for(int i=0;i<1800 && !cruiser.ShieldInstalled && !cruiser.Destroyed;i++)battle.Step();
            battle.State.Paused=true;
            Require(cruiser.ShieldInstalled && !cruiser.Destroyed,"Shield comes online using the fixture's real spaceport supplies");
            yield return null;yield return null;
            controller.SetSpaceFocus(controller.ShipView(cruiser.Id).position);Camera.main.orthographicSize=.7f;
            yield return null;yield return Capture("fleet-battle-shield.png");
            Require(captureFailure==null,"Player ship with hull and shield indicators captured");
            var combat=RunCombatVisualChecks();while(combat.MoveNext())yield return combat.Current;
        }
        private IEnumerator RunResearchChecks()
        {
            controller.SetMenuVisible(false);controller.StartSpaceFixture();controller.SetSimulationPaused(true);
            controller.SetInterfaceLayout(InterfaceLayout.CommandCenter,false);
            controller.SetSpaceWorkspace(1);
            var game=controller.Simulation;
            var state=SaveCodec.ToJson(game.State);
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                controller.SetInterfaceLayout(layout,false);controller.OpenPresentationSection(4);yield return null;yield return null;
                Require(controller.ResearchTreeOpen && !controller.IsWorldPoint(controller.WorldViewport.center),"Research captures world input in "+layout);
                foreach(var d in Definitions.Technologies)
                {
                    if(!game.State.Factions[0].Research.IsRevealed(d.Id)){Require(controller.VisibleResearchCard(d.Id).width==0,"Hidden discovery has no card");continue;}
                    var point=controller.ResearchViewport.position+controller.VisibleResearchCard(d.Id).center;
                    controller.BeginResearchDrag(point.x);controller.EndResearchDrag(point);
                    Require(controller.ResearchSelection==d.Id,"Fitted card reachable in "+layout+": "+d.Name);
                }
                Require(controller.HandleShortcut(KeyCode.Escape) && !controller.ResearchTreeOpen,"Escape returns to the game");
            }
            controller.SetInterfaceLayout(InterfaceLayout.CommandCenter,false);controller.SetSpaceWorkspace(1);
            controller.SetResearchZoom(2);yield return null;yield return null;
            var origin=controller.VisibleResearchCard(Technology.Transport);var start=controller.ResearchViewport.center;
            controller.BeginResearchDrag(start.x);controller.DragResearchTo(start.x-200);controller.EndResearchDrag(start-Vector2.right*200);
            Require(Mathf.Abs(controller.VisibleResearchCard(Technology.Transport).x-origin.x+200)<1 &&
                controller.ResearchSelection==Technology.TowerFeed,"Drag scrolls 200 units without selecting a crossed card");
            controller.ScrollResearchTo(float.MaxValue);yield return null;
            var far=controller.ResearchViewport.position+controller.VisibleResearchCard(Technology.Sensors).center;
            controller.BeginResearchDrag(far.x);controller.EndResearchDrag(far);
            Require(controller.ResearchSelection==Technology.Sensors,"Scrolled card uses the visible hit position");
            controller.FitResearchTree();
            foreach(var id in new[]{Technology.CargoHandling,Technology.Electronics,Technology.Sensors,Technology.FieldMaintenance,Technology.ReinforcedWalls})
            {
                controller.SelectResearch(id);yield return null;yield return null;
                yield return Capture("research-"+id+".png");
                Require(captureFailure==null && SaveCodec.ToJson(game.State)==state,"Inspecting "+id+" preserves goods and orders");
            }
            var lab=game.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Laboratory);
            controller.SetSimulationPaused(false);
            Require(controller.SubmitResearch(lab),"Lab accepts selected fortification research");
            for(int i=0;i<2000 && !game.State.Factions[0].Research.Paid;i++)game.Step();
            Require(game.State.Factions[0].Research.Paid && game.State.Factions[0].Research.Progress>0,"Delivered materials start the project");
            controller.SetSimulationPaused(true);yield return null;yield return Capture("research-progress.png");
            Require(captureFailure==null,"Active research rendered");
            // The core test obtains the sample by flight and scan. Exercise the resulting fifth column in the player.
            var research=game.State.Factions[0].Research;
            research.SignatureAnalyzed=research.SignalLocated=true;
            controller.FitResearchTree();yield return null;yield return null;
            var card=controller.VisibleResearchCard(Technology.SpectralAnalysis);
            var pixel=controller.ResearchViewport.position+card.center;
            Require(card.width>0 && controller.ResearchViewport.Contains(pixel),"Discovered technology fits inside the fifth column");
            controller.BeginResearchDrag(pixel.x);controller.EndResearchDrag(pixel);
            Require(controller.ResearchSelection==Technology.SpectralAnalysis,"Revealed spectral project can be selected");
            yield return Capture("research-mineral-discovery.png");Require(captureFailure==null,"Discovered project captured");
        }
        private IEnumerator RunCargoRocketChecks()
        {
            controller.ConfigurePresentationTestPath(Path.Combine(outputDirectory,"cargo-presentation.json"));
            controller.SetMenuVisible(false);controller.StartInvasionFixture();controller.SetSimulationPaused(false);
            var game=controller.Simulation;
            void FlyTo(CargoRocket rocket,double phase)
            {
                for(int i=0;i<rocket.Duration*12 && rocket.Progress<phase;i++)game.Step();
                Require(rocket.Progress>=phase,"Rocket reached flight progress "+phase);
            }
            var port=game.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            var yard=game.State.Ships.Find(s=>s.Kind==ShipKind.OrbitalYard);
            controller.RequestSpaceOrder(CommandKind.BuildWarship,yard.Id,planet:1,value:(int)ShipKind.Corvette);
            controller.RequestSpaceOrder(CommandKind.BuildWarship,yard.Id,planet:1,value:(int)ShipKind.EscortFrigate);
            for(int i=0;i<600 && (yard.Rocket==null || yard.Rocket.Manifest[2]==0);i++)game.Step();
            var flight=yard.Rocket;
            Require(flight!=null && flight.Manifest[2]>0 && !flight.Loaded,"Mixed yard cargo allocated at pad");
            controller.SetSimulationPaused(true);controller.SetView(1);controller.CloseContextPanel();controller.FocusRocket(flight);
            yield return null;yield return null;
            var model=controller.CargoRocketModel(yard.Id);
            Require(model!=null && model.Find("Metall")!=null,"Metal containers at surface launchpad");
            Require(CargoRocket.CarrierCapacity(flight.Payload)==100 && model.Find("Triebwerksflammen").childCount==5,
                "A heavy manifest launches on a carrier with four visible additional engines");
            yield return Capture("rocket-01-loading.png");
            controller.SetSimulationPaused(false);FlyTo(flight,.27);controller.SetSimulationPaused(true);
            yield return null;yield return null;
            var atmosphere=model.parent.Find("Startwolke und Kondensstreifen").GetComponent<ParticleSystem>();
            Require(atmosphere.particleCount>8,"Smoke spreads around the pad during ignition");
            var puffs=new ParticleSystem.Particle[atmosphere.main.maxParticles];
            int puffCount=atmosphere.GetParticles(puffs);
            var nozzle=model.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(model.position);
            bool nearNozzle=false;
            for(int i=0;i<puffCount;i++)nearNozzle|=Vector3.Distance(puffs[i].position,nozzle)<1;
            Require(nearNozzle && atmosphere.main.simulationSpace==ParticleSystemSimulationSpace.World,
                "Ignition smoke is emitted at the projected rocket in globe space");
            yield return Capture("rocket-01-ignition.png");
            controller.SetSimulationPaused(false);FlyTo(flight,.40);controller.SetSimulationPaused(true);
            yield return null;yield return null;
            Require(model.position.y>controller.SurfaceElevation(port.X,port.Y)+.7f && flight.Loaded,"Loaded rocket lifts above terrain");
            yield return Capture("rocket-02-ascent.png");
            Require(atmosphere.particleCount>8,"Launch smoke and vapour remain visible in paused simulation time");
            var from=model.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(model.position);
            controller.SetSimulationPaused(false);FlyTo(flight,.41);controller.SetSimulationPaused(true);
            yield return null;yield return null;
            var rocketFrame=model.GetComponent<ColonyModelAnchor>().Frame;
            var flown=rocketFrame.MultiplyPoint3x4(model.position)-from;
            Require(Vector3.Angle(rocketFrame.MultiplyVector(model.up),flown)<4,"Rocket nose follows the visible ascent trajectory");
            controller.SetSimulationPaused(false);FlyTo(flight,.66);controller.SetSimulationPaused(true);
            yield return null;yield return null;
            Require(controller.CargoRocketModel(yard.Id)!=null && model.position.y>controller.SurfaceElevation(port.X,port.Y)+12 &&
                atmosphere.particleCount>8 && controller.WorldScreen(model.position).y<Camera.main.pixelRect.yMax,"High ascent remains in view with a persistent atmospheric trail");
            yield return Capture("rocket-02-high-ascent.png");
            int beforeViewChange=flight.Ticks;
            controller.SetView(0);controller.CloseContextPanel();controller.FocusRocket(flight);
            yield return null;
            Require(flight.Ticks==beforeViewChange && controller.CargoRocketModel(yard.Id)!=null,"Switching view preserves the orbital position of a launch in progress");
            Require(controller.CargoRocketModel(yard.Id).Find("Triebwerksflammen").childCount==5,"The same heavy carrier is visible in orbit");
            var beforeOrbit=controller.CargoRocketModel(yard.Id).position;
            controller.SetSimulationPaused(false);game.Step(8);controller.SetSimulationPaused(true);
            yield return null;yield return null;
            Require(yard.Rocket==flight && flight.Ticks==beforeViewChange+8*Definitions.SpaceFreightRate &&
                Vector3.Distance(beforeOrbit,controller.CargoRocketModel(yard.Id).position)>.001f,"The same consignment advances visibly at flight speed after leaving terrain");
            yield return Capture("rocket-03-orbit.png");
            bool Docked(ShipState owner)
            {
                var rocket=controller.CargoRocketModel(owner.Id);
                var hatch=controller.ShipView(owner.Id).Find("Frachtschleuse");
                return rocket!=null && Vector3.Distance(rocket.TransformPoint(new Vector3(.32f,.30f,0)),hatch.position)<.00015f &&
                    !rocket.Find("Triebwerksflammen").gameObject.activeSelf && hatch.Find("Schott rechts").localPosition.z>.10f;
            }
            int Containers(long id)
            {
                int count=0;foreach(Transform child in controller.CargoRocketModel(id))
                    for(int r=0;r<Definitions.ResourceCount;r++)if(child.name==Definitions.ResourceName((ResourceKind)r) && child.gameObject.activeSelf)count++;
                return count;
            }
            controller.SetSimulationPaused(false);FlyTo(flight,.85);controller.SetSimulationPaused(true);yield return null;yield return null;
            Require(Docked(yard),"Rocket brakes at the shipyard airlock and opens its cargo doors");
            int beforeTransfer=Containers(yard.Id);
            controller.SetSimulationPaused(false);FlyTo(flight,.93);controller.SetSimulationPaused(true);yield return null;yield return null;
            Require(Docked(yard) && Containers(yard.Id)<beforeTransfer && yard.Rocket==flight,"Docked containers move into the ship before final receipt");
            controller.FocusRocket(flight);yield return null;yield return Capture("rocket-03-docked-unloading.png");
            controller.SetSimulationPaused(false);
            for(int i=0;i<4000 && yard.Rocket!=null;i++)game.Step();
            var receiver=InvasionFixture.AddShip(game,1,1,ShipKind.Freighter);
            receiver.Cargo[(int)ResourceKind.Crystals]=9; // isolated inbound cargo fixture
            for(int i=0;i<1200 && (receiver.Rocket==null || receiver.Rocket.Waiting || receiver.Rocket.Progress<.09);i++)game.Step();
            var lander=receiver.Rocket;
            controller.SetSimulationPaused(true);yield return null;yield return null;
            Require(lander!=null && lander.Descending && Docked(receiver),"Return cargo loads through the freighter airlock before departure");
            controller.FocusRocket(lander);yield return null;yield return Capture("rocket-04-docked-loading.png");
            controller.SetSimulationPaused(false);FlyTo(lander,.35);
            Require(lander!=null && lander.Descending && lander.Loaded && receiver.Cargo[(int)ResourceKind.Crystals]==0,"Orbiter handed real cargo to descending lander");
            controller.SetSimulationPaused(true);controller.FocusRocket(lander);
            yield return null;yield return Capture("rocket-04-descent.png");
            controller.SetView(1);controller.CloseContextPanel();controller.FocusRocket(lander);
            controller.SetSimulationPaused(false);FlyTo(lander,.90);controller.SetSimulationPaused(true);
            yield return null;yield return null;
            Require(controller.CargoRocketModel(receiver.Id)!=null && port.Inventory[(int)ResourceKind.Crystals]==0,"Lander on the pad before ground receipt");
            yield return Capture("rocket-05-unloading.png");
            controller.SetSimulationPaused(false);FlyTo(lander,1);
            Require(port.Inventory[(int)ResourceKind.Crystals]==9 && receiver.Rocket==null,"Nine crystals entered surface inventory exactly once");
            controller.SetView(0);
            Require(controller.SelectShip(receiver.Id),"Select freighter for its next voyage");
            Require(Array.Exists(controller.GetComponents<AudioSource>(),s=>!s.loop && s.isPlaying),"Ship selection plays an effect alongside the music");
            controller.SetSpaceWorkspace(2,1);
            Require(controller.RequestSpaceOrder(CommandKind.SetFreightSafety,receiver.Id,value:(int)FreightSafety.WaitForEscort),"Select escort policy");
            game.Step();
            Require(receiver.Safety==FreightSafety.WaitForEscort && controller.SupplyWorkspace==1,"Freight safety in transport workspace");
            yield return null;
            yield return Capture("freight-safety.png");
            Require(captureFailure==null,"Freight policy selection captured");
        }

        private void CheckPolarHexes(PlanetState p)
        {
            var grid=GeodesicGrid.For(p);float worst=1;int count=0;
            Vector3 Center(int id)
            {
                var d=grid.Center(id);return new Vector3((float)d.X,(float)d.Y,(float)d.Z);
            }
            for(int id=0;id<grid.Count;id++)
            {
                Vector3 n=Center(id);
                if(Mathf.Abs(n.y)<Mathf.Sin(Mathf.PI/3))continue;
                Vector3 e=Vector3.Cross(n,Vector3.forward).normalized, f=Vector3.Cross(n,e);
                // Principal axes of the actual spherical Voronoi corners. Consecutive
                // bisectors meet at an equidistant point of the three cell centres.
                var offsets=new Vector3[grid.Degree(id)];
                for(int i=0;i<offsets.Length;i++)offsets[i]=Center(grid.Neighbor(id,i))-n;
                Array.Sort(offsets,(a,b)=>Mathf.Atan2(Vector3.Dot(a,f),Vector3.Dot(a,e)).CompareTo(
                    Mathf.Atan2(Vector3.Dot(b,f),Vector3.Dot(b,e))));
                float xx=0,yy=0,xy=0;
                for(int i=0;i<offsets.Length;i++)
                {
                    var corner=Vector3.Cross(offsets[i],offsets[(i+1)%offsets.Length]).normalized;
                    float u=Vector3.Dot(corner,e),v=Vector3.Dot(corner,f);
                    xx+=u*u;yy+=v*v;xy+=u*v;
                }
                float split=Mathf.Sqrt((xx-yy)*(xx-yy)+4*xy*xy);
                worst=Mathf.Max(worst,Mathf.Sqrt((xx+yy+split)/(xx+yy-split)));count++;
            }
            Require(count>0 && worst<1.28f,"Polar geodesic cells on "+p.Name+" count "+count+
                " max principal-axis ratio "+worst.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
        }

        private IEnumerator RunSurfaceEdgeChecks()
        {
            controller.SetMenuVisible(false);controller.StartPlanetEnvironmentFixture();
            controller.SetOrbitCamera(17,47);
            controller.SetView(1);
            Require(Mathf.Abs(Mathf.DeltaAngle(controller.CameraYaw,-60))<.01f,"Colony opens at minus sixty degrees");
            controller.SetOrbitCamera(120,65);controller.ResetCameraView();
            yield return null;
            Require(Mathf.Abs(Mathf.DeltaAngle(controller.CameraYaw,-60))<.01f,"Camera reset restores minus sixty degrees");
            // At this bearing the edge from the 150-degree corner to the 90-degree corner runs left to right.
            var middle=controller.SurfaceFocus;
            var alongEdge=new Vector3(.8660254f,0,.5f)*.2f;
            var left=controller.WorldScreen(middle-alongEdge);
            var right=controller.WorldScreen(middle+alongEdge);
            Require(Mathf.Abs(left.y-right.y)<.8f && right.x>left.x+1,"Default camera projects the expected hex edge horizontally from left to right");
            yield return Capture("surface-default-bearing.png");
            float oldSize=Camera.main.orthographicSize;
            controller.ZoomColonyWheel(-4);
            Require(Camera.main.orthographicSize==oldSize,"Wheel input retains the initial frame");
            yield return null;
            float between=Camera.main.orthographicSize;
            yield return new WaitForSecondsRealtime(.55f);
            Require(between>oldSize && Camera.main.orthographicSize>between,"Mouse wheel zoom passes through intermediate frames");
            foreach(var candidate in controller.Simulation.State.Planets)CheckPolarHexes(candidate);
            foreach(int world in new[]{1,6,7})
            {
                controller.SetView(world);controller.SetSurfaceFocus(Vector3.zero);
                yield return null;
                yield return Capture("surface-edge-"+world+".png");
                var planet=controller.Simulation.FindPlanet(world);
                var colony=planet.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
                int x=colony==null?8:colony.X,y=colony==null?6:colony.Y;
                var center=HexGrid.ToWorld(x,y);
                controller.SetSurfaceFocus(new Vector3((float)center.X,0,(float)center.Y));
                var terrain=GameObject.Find("Durchgehendes Relief").GetComponent<MeshCollider>();
                var existing=colony==null?null:controller.ConstructionView(colony.Id);
                if(colony!=null)Require(existing!=null,"Headquarters is present on the terrain before zooming");
                foreach(float zoom in new[]{3f,6.2f,9.9f,10f,10.1f,16f,24f})
                {
                    controller.SetColonyZoom(zoom);yield return null;
                    var pickedCenter=controller.SurfaceCellAtScreen(Camera.main.pixelRect.center);
                    Require(terrain.gameObject.activeInHierarchy && terrain==GameObject.Find("Durchgehendes Relief").GetComponent<MeshCollider>() &&
                        (existing==null || existing.gameObject.activeInHierarchy) && pickedCenter.Equals(new GridCell(x,y)),
                        "Zoom keeps the original terrain and colony models active on "+planet.Name+" at "+zoom+
                        " (centre "+pickedCenter.X+","+pickedCenter.Y+", expected "+x+","+y+")");
                }
                if(colony!=null)
                {
                    var screen=controller.WorldScreen(existing.position+Vector3.up*.15f);
                    float size=Camera.main.orthographicSize;
                    Require(controller.BeginSurfaceSelection(screen) && controller.EndSurfaceSelection(screen) &&
                        controller.SelectedBuildingId==colony.Id && Camera.main.orthographicSize==size,"Clicking the actual distant headquarters selects it at the current zoom");
                    controller.SelectBuilding(0);
                }
                var picked=controller.SurfaceCellAtScreen(Camera.main.pixelRect.center);
                Require(controller.HasPlanetTerrain && picked.Equals(new GridCell(x,y)),"Globe picking returns the focused colony hex");
                yield return Capture("surface-globe-"+world+".png");
                if(world==1)
                {
                    var sight=(Texture2D)Shader.GetGlobalTexture("_ColonySight");
                    bool boundary=false;
                    for(int sy=0;sy<planet.Height&&!boundary;sy++)for(int sx=0;sx+1<planet.Width&&!boundary;sx++)
                    {
                        if(!controller.Simulation.IsCellVisible(planet,1,sx,sy) || controller.Simulation.IsCellVisible(planet,1,sx+1,sy))continue;
                        float u=(sx+(sy&1)*.5f+.5f)/planet.Width,v=(sy+.5f)/planet.Height;
                        var inside=sight.GetPixelBilinear(u,v).r;
                        var fringe=sight.GetPixelBilinear(u+.5f/planet.Width,v).r;
                        var outside=sight.GetPixelBilinear(u+1f/planet.Width,v).r;
                        boundary=inside>.97f && fringe>.15f && fringe<.85f && outside<.03f;
                    }
                    Require(boundary,"Fog covers hidden centers and softly blends neighbouring hexes along the sensor boundary");
                    var polar=HexGrid.ToWorld(planet.Width/4,planet.Height/2);
                    controller.SetSurfaceFocus(new Vector3((float)polar.X,0,(float)polar.Y));
                    yield return null;
                    Require(controller.SurfaceCellAtScreen(Camera.main.pixelRect.center).Equals(new GridCell(planet.Width/4,planet.Height/2)),"Polar cell is individually pickable");
                    yield return Capture("surface-globe-pole.png");
                    var beforePan=controller.SurfaceFocus;
                    var pointer=Camera.main.pixelRect.center;
                    Require(controller.BeginSurfacePan(pointer),"Right drag starts on the polar hemisphere");
                    controller.ContinueSpacePan(pointer+Vector2.right*60);
                    controller.EndSpacePan(pointer+Vector2.right*60);SettleGlobeGrab();
                    Require((controller.SurfaceFocus-beforePan).sqrMagnitude>.04f && controller.HasPlanetTerrain,"Dragging rotates the globe across the polar surface");
                }
                var other=HexGrid.ToWorld(planet.Width-3,planet.Height-5);
                controller.SetSurfaceFocus(new Vector3((float)other.X,0,(float)other.Y));yield return null;
                Require(controller.SurfaceCellAtScreen(Camera.main.pixelRect.center).Equals(new GridCell(planet.Width-3,planet.Height-5)),"Far hemisphere is navigable");
                controller.SetColonyZoom(6.2f);yield return null;
                Require(controller.HasPlanetTerrain && controller.SurfaceCellAtScreen(Camera.main.pixelRect.center).Equals(new GridCell(planet.Width-3,planet.Height-5)),"Tactical return opens the same hex");
            }
            var groundChecks=CheckPlanetModelsAndGrab();while(groundChecks.MoveNext())yield return groundChecks.Current;
            var skyChecks=CheckNightSkyAndInertia();while(skyChecks.MoveNext())yield return skyChecks.Current;
            var survey=CheckSurveyRendering();while(survey.MoveNext())yield return survey.Current;
            var phases=CheckSkyPhases();while(phases.MoveNext())yield return phases.Current;
            controller.SetView(0);
            Require(controller.CameraYaw==17,"System camera keeps its independent bearing");
        }

        private IEnumerator RunBuildSidebarChecks()
        {
            controller.SetMenuVisible(false);
            controller.StartMilitaryFixture();
            controller.SetInterfaceLayout(InterfaceLayout.CommandCenter,false);
            controller.OpenPresentationSection(1);
            yield return null;yield return null;
            yield return Capture("build-sidebar.png");
            Require(captureFailure==null && ScreenshotExists(Path.Combine(outputDirectory,"build-sidebar.png")),"Rendered construction sidebar");
            var sim=controller.Simulation;var planet=sim.FindPlanet(1);
            var hq=planet.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            int oldParts=hq.Inventory[3];hq.Inventory[3]=0;
            yield return null;yield return Capture("build-shortage.png");
            hq.Inventory[3]=oldParts;
            controller.SelectBuildCategory(1);
            yield return null;yield return Capture("build-industry.png");
            controller.SelectBuildCategory(0);
            var barracks=planet.Buildings.Find(b=>b.Kind==BuildingKind.Barracks);
            controller.SelectBuilding(barracks.Id);
            yield return null;yield return Capture("infantry-production.png");
            var factory=planet.Buildings.Find(b=>b.Kind==BuildingKind.VehicleFactory);
            // The combat map's east-facing factory apron is hemmed in by housing and troops.
            // Give this production fixture three free deployment cells for its three stationary outputs.
            factory.X=3;factory.Y=8;controller.SetView(planet.Id);
            // Production fixture with enough local inventory to fund three sequential jobs.
            factory.Inventory[0]=6;factory.Inventory[2]=34;factory.Inventory[3]=12;
            controller.SetSimulationPaused(false);
            Require(controller.SelectBuilding(factory.Id),"Single selection opens the producer");
            foreach(var kind in new[]{UnitKind.Tank,UnitKind.Artillery,UnitKind.Tank})
                Require(controller.RequestRecruitment(factory.Id,kind),"Submitted sequential production click");
            sim.Step(22);controller.SetSimulationPaused(true);
            Require(factory.RecruitKind==(int)UnitKind.Tank && factory.RecruitQueue.Count==2 && factory.RecruitPaid,"One paid tank and two future jobs");
            yield return null;yield return Capture("vehicle-production-queue.png");
            controller.SetSimulationPaused(false);
            controller.RequestBuildingOperation(1,factory.Id,CommandKind.SetBuildingEnabled,0,false);
            sim.Step();double held=factory.RecruitProgress;sim.Step(12);
            Require(factory.RecruitProgress==held,"Pause retains unit progress and future orders");
            controller.SetSimulationPaused(true);
            yield return null;yield return Capture("vehicle-production-paused.png");
            controller.SetSimulationPaused(false);
            controller.RequestBuildingOperation(1,factory.Id,CommandKind.SetBuildingEnabled,0,true);sim.Step();
            var copy=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(sim.State)));copy.State.Paused=false;
            var copyPlanet=copy.FindPlanet(1);var copyFactory=copyPlanet.Buildings.Find(b=>b.Id==factory.Id);
            int start=copyPlanet.Units.Count;
            for(int tick=0;tick<1200 && copyFactory.RecruitKind>=0;tick++)copy.Step();
            Require(copyFactory.RecruitQueue==null && copyFactory.RecruitKind<0 && copyPlanet.Units.Count==start+3 &&
                copyPlanet.Units[start].Kind==UnitKind.Tank && copyPlanet.Units[start+1].Kind==UnitKind.Artillery &&
                copyPlanet.Units[start+2].Kind==UnitKind.Tank,"Saved FIFO produces exactly the three ordered units: "+copyFactory.Status+" · "+(copyPlanet.Units.Count-start)+"/3");
            controller.SetSimulationPaused(false);
            Require(controller.RequestConstruction(1,BuildingKind.SolarPlant,4,6),"Submitted solar construction");
            sim.Step();
            var site=planet.Buildings.Find(b=>b.X==4 && b.Y==6 && !b.Built);
            Require(site!=null,"Construction placed at chosen hex");
            Require(controller.RequestBuildingOperation(1,site.Id,CommandKind.SetBuildingEnabled,0,false),"Submitted hold");
            sim.Step(80);
            Require(!site.Enabled && site.BuildProgress==0,"Held construction stays paused");
            controller.RequestBuildingOperation(1,site.Id,CommandKind.SetBuildingEnabled,0,true);sim.Step();
            Require(site.Enabled,"Construction resumes");
            controller.RequestBuildingOperation(1,site.Id,CommandKind.SetBuildingEnabled,0,false);sim.Step();
            controller.RequestBuildingOperation(1,site.Id,CommandKind.CancelConstruction);sim.Step();
            Require(site.Deconstructing || !planet.Buildings.Contains(site),"Cancellation invokes material recovery");
            controller.SetSimulationPaused(true);
            sim.State.Factions.Add(new FactionState {Id=3,Name="Radar-Prüffraktion"});
            sim.State.Relations.Add(new FactionRelation {FirstId=1,SecondId=3,Relation=RelationKind.War});
            var contacts=planet.Units.FindAll(u=>u.OwnerId==2 && !u.Destroyed);
            contacts[0].X=5;contacts[0].Y=2;
            contacts[1].X=10;contacts[1].Y=11;contacts[1].OwnerId=3;
            Require(sim.IsCellVisible(planet,1,5,2) && sim.IsCellVisible(planet,1,10,11),"Two different hostile factions in radar range");
            yield return null;yield return Capture("radar-teams.png");
            sim.State.Ships.Add(new ShipState {Id=sim.State.NextEntityId++,Kind=ShipKind.Scout,OwnerId=1,X=0,Y=7});
            var red=new ShipState {Id=sim.State.NextEntityId++,Kind=ShipKind.Corvette,OwnerId=2,X=-10,Y=7};
            var violet=new ShipState {Id=sim.State.NextEntityId++,Kind=ShipKind.Corvette,OwnerId=3,X=10,Y=7};
            sim.State.Ships.Add(red);sim.State.Ships.Add(violet);
            controller.SetView(0);
            Require(sim.IsShipVisible(1,red) && sim.IsShipVisible(1,violet),"Two hostile fleets within scout range");
            yield return null;yield return Capture("radar-space-teams.png");
            controller.StartInvasionFixture();
            var shipGame=controller.Simulation;
            var yard=shipGame.State.Ships.Find(s=>s.Kind==ShipKind.OrbitalYard && s.OwnerId==1);
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                controller.SetInterfaceLayout(layout,false);
                controller.OpenPresentationSection(1);
                Require(controller.ShipbuildingVisible,"Direct space construction entry: "+layout);
                yield return null;yield return Capture("shipbuilding-port-"+layout+".png");
            }
            Require(controller.SelectShip(yard.Id) && controller.ShipbuildingVisible,"Selecting the orbital yard opens shipbuilding");
            controller.SetSimulationPaused(false);
            yard.Cargo=(int[])Definitions.Ships[(int)ShipKind.Corvette].Cost.Clone();
            controller.RequestSpaceOrder(CommandKind.BuildWarship,yard.Id,planet:yard.TargetPlanetId,value:(int)ShipKind.Corvette);
            controller.RequestSpaceOrder(CommandKind.BuildWarship,yard.Id,planet:yard.TargetPlanetId,value:(int)ShipKind.Corvette);
            shipGame.Step(110);controller.SetSimulationPaused(true);
            Require(yard.ProductionPaid && yard.ProductionProgress>0 && yard.ShipQueue.Count==1,"Warship progress and repeat order present");
            yield return null;yield return Capture("shipbuilding-yard-progress.png");
            controller.StartInvasionFixture();
            var salvageGame=controller.Simulation;
            var salvageYard=salvageGame.State.Ships.Find(s=>s.Kind==ShipKind.OrbitalYard && s.OwnerId==1);
            var salvagePort=salvageGame.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            var wreck=salvageGame.State.Ships.Find(s=>s.Kind==ShipKind.LandingTransport);
            salvageGame.DestroyShip(wreck.Id);
            controller.SetSimulationPaused(false);
            Require(controller.RequestSpaceOrder(CommandKind.BuildWarship,salvageYard.Id,planet:1,value:(int)ShipKind.Salvager),"Build salvager through orbital yard");
            ShipState salvager=null;
            for(int i=0;i<2400 && salvager==null;i++)
            {salvageGame.Step();salvager=salvageGame.State.Ships.Find(s=>s.Kind==ShipKind.Salvager);}
            Require(salvager!=null && controller.SelectShip(salvager.Id),"Completed salvager opens recovery controls");
            controller.SetSimulationPaused(true);
            Require(controller.FocusWreck(wreck.Id),"Focus visible wreck in system view");
            yield return null;yield return Capture("salvage-wreck-and-port.png");
            controller.SetSimulationPaused(false);
            int food=(int)ResourceKind.Food, lost=salvageGame.State.SpaceLostTotals[food];
            Require(controller.RequestSpaceOrder(CommandKind.SalvageCargo,salvager.Id,wreck.Id,1,food,12,destination:salvagePort.Id),"Submit visible wreck and home port");
            for(int i=0;i<1800 && salvager.Cargo[food]==0;i++)salvageGame.Step();
            Require(salvager.Cargo[food]==12 && salvagePort.ReservedIncoming[food]>=12,"Physical pickup and reserved berth storage");
            for(int i=0;i<1800 && salvager.Freight!=null;i++)salvageGame.Step();
            Require(salvager.Freight==null && salvager.Cargo[food]==0 && salvageGame.State.SpaceLostTotals[food]==lost-12,"Delivery completed");
            controller.SetSimulationPaused(true);
            controller.ConfigurePresentationTestPath(Path.Combine(outputDirectory,"tab-settings.json"));
            controller.SetTextScale(1.4f,false);
            controller.ShowSpacePanel(0);
            yield return null;yield return Capture("fleet-tabs-large.png");
            controller.OpenDiplomacySection(1);
            yield return null;yield return Capture("diplomacy-tabs-large.png");
            controller.ShowSettingsPage(1);
            yield return null;yield return Capture("settings-tabs-large.png");
        }
        private IEnumerator RunChecks()
        {
            GameSimulation original = controller.Simulation;
            Require(controller.SetSimulationPaused(true), "Pause uses the validated controller command");
            long pausedTick = original.State.Tick;
            controller.SetView(0);
            yield return null;
            yield return null;
            Require(original.State.Tick == pausedTick, "Pause freezes simulation across rendered frames");
            string presentationPath=Path.Combine(outputDirectory,"presentation-test.json");
            controller.ConfigurePresentationTestPath(presentationPath);
            string unchanged=SaveCodec.ToJson(original.State);
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                Require(controller.SetInterfaceLayout(layout),"Layout switches: "+layout);
                controller.ReloadPresentationSettings();
                Require(controller.CurrentLayout==layout,"Layout survives settings reload: "+layout);
                controller.SetView(1);yield return null;
                controller.OpenPresentationSection(1);yield return null;
                var center=controller.SurfaceScreenPoint(8,6);
                var cell=controller.SurfaceCellAtScreen(center);
                Require(cell.X==8 && cell.Y==6,"Layout camera preserves hex picking: "+layout);
                Require(!controller.IsWorldPoint(new Vector2(20,Screen.height-20)),"Header never sends a world command: "+layout);
                controller.SetSettingsVisible(true);
                Require(!controller.IsWorldPoint(controller.WorldViewport.center),"Settings block world input: "+layout);
                controller.SetSettingsVisible(false);
                Require(SaveCodec.ToJson(original.State)==unchanged,"Layout preserves complete simulation state: "+layout);
                yield return Capture("layout-"+layout+"-surface.png");
                Require(captureFailure==null,captureFailure??("Surface frame captured: "+layout));
                controller.SetView(0);yield return null;
                Require(controller.SelectPlanet(1) && controller.OpenPlanetId==0 && controller.SelectedPlanetId==1,"Planet selection keeps the system open: "+layout);
                if(layout!=InterfaceLayout.CommandCenter)
                {
                    Require(controller.IsContextCardOpen && !controller.IsWorldPoint(controller.ContextCardScreenRect.center),"Compact planet card blocks world input: "+layout);
                    var covered=controller.ContextCardScreenRect.center;
                    controller.CloseContextPanel();
                    Require(controller.IsWorldPoint(covered),"Closing the selection card releases the world: "+layout);
                    controller.SelectPlanet(1);
                }
                yield return Capture("layout-"+layout+"-space.png");
                Require(captureFailure==null,captureFailure??("System frame captured: "+layout));
                Require(controller.OpenSelectedPlanet(),"Surface action begins the selected world approach: "+layout);
                while(controller.IsViewTransitioning)yield return null;
                Require(controller.OpenPlanetId==1,"Surface approach opens the selected world: "+layout);
                for(int section=0;section<=6;section++){controller.OpenPresentationSection(section);yield return null;}
                Require(SaveCodec.ToJson(original.State)==unchanged,"Selection and all management sections preserve simulation: "+layout);
            }
            File.WriteAllText(presentationPath,"{\"Layout\":999,\"Scale\":0}");controller.ReloadPresentationSettings();
            Require(controller.CurrentLayout==InterfaceLayout.CommandCenter && controller.WorldViewport.width>0,"Invalid preferences recover to a usable layout");
            controller.SetView(0);controller.ResetCameraView();yield return null;
            string beforeCamera=SaveCodec.ToJson(original.State);
            var background=controller.SpaceBackdropCamera;var stars=controller.BackgroundStarPositions;
            int nearStar=-1,farStar=-1;float nearDepth=float.MaxValue,farDepth=0;
            for(int i=0;i<stars.Length;i++)
            {
                var projected=background.WorldToScreenPoint(stars[i]);
                if(projected.z<=0 || !background.pixelRect.Contains(projected))continue;
                if(projected.z<nearDepth){nearStar=i;nearDepth=projected.z;}
                if(projected.z>farDepth){farStar=i;farDepth=projected.z;}
            }
            Require(nearStar>=0 && farStar>=0 && farDepth>nearDepth*4,"Visible background stars occupy genuinely different distances");
            Vector2 nearBefore=background.WorldToScreenPoint(stars[nearStar]),farBefore=background.WorldToScreenPoint(stars[farStar]);
            Vector2 sunBefore=Camera.main.WorldToScreenPoint(Vector3.zero);
            controller.SetSpaceFocus(new Vector3(10,0,0));
            float nearShift=Vector2.Distance(nearBefore,background.WorldToScreenPoint(stars[nearStar]));
            float farShift=Vector2.Distance(farBefore,background.WorldToScreenPoint(stars[farStar]));
            float worldShift=Vector2.Distance(sunBefore,Camera.main.WorldToScreenPoint(Vector3.zero));
            Require(nearShift>farShift*3 && farShift>0.01f && nearShift<worldShift*0.1f,"Parallax is subtle and decreases with actual star depth");
            controller.ResetCameraView();Vector2 starBeforeTurn=background.WorldToScreenPoint(stars[nearStar]);
            controller.SetOrbitCamera(22,50);
            Require(Vector2.Distance(starBeforeTurn,background.WorldToScreenPoint(stars[nearStar]))>20,"World-fixed background rotates with the camera view");
            yield return Capture("space-background-rotated.png");Require(captureFailure==null,captureFailure??"Rotated background captured");
            controller.ResetCameraView();
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                controller.SetInterfaceLayout(layout);controller.CloseContextPanel();var start=controller.WorldViewport.center;
                Require(!controller.BeginSpacePan(new Vector2(20,Screen.height-20)),"HUD cannot start a camera drag: "+layout);
                Require(controller.BeginSpacePan(start),"Right drag begins in the world: "+layout);
                controller.ContinueSpacePan(start+new Vector2(95,40));controller.EndSpacePan(start+new Vector2(95,40));
                Require(controller.SpaceFocus.sqrMagnitude>1 && Vector2.Distance(controller.WorldViewport.center,Camera.main.WorldToScreenPoint(Vector3.zero))>50,"System camera pans away from the central star: "+layout);
                yield return Capture("space-panned-"+layout+".png");Require(captureFailure==null,captureFailure??"Panned system captured");
                controller.ResetCameraView();Require(controller.SpaceFocus==Vector3.zero,"Home restores system focus: "+layout);
            }
            Require(SaveCodec.ToJson(original.State)==beforeCamera,"Camera panning and background rotation preserve complete simulation state");
            var spinBefore=controller.CelestialView(1).rotation;yield return null;yield return null;
            Require(Quaternion.Angle(spinBefore,controller.CelestialView(1).rotation)<0.001f,"Paused planets preserve their axial rotation");
            float spin=Quaternion.Angle(PrototypeController.PlanetAxialRotation(1,0),PrototypeController.PlanetAxialRotation(1,30));
            Require(spin>15 && spin<20,"Axial rotation is clearly visible but remains slower than the camera");
            Require(controller.HasSurfaceAtlas,"Authored material atlas loaded in the Windows player");
            controller.ExportModelCatalogue(outputDirectory);
            Require(File.Exists(Path.Combine(outputDirectory,"building-Headquarters.png")),"Building catalogue renders actual textured models");
            controller.SetInterfaceLayout(InterfaceLayout.CommandCenter);
            controller.SetView(0);
            controller.SetSettingsVisible(true);
            yield return Capture("presentation-settings.png");
            Require(captureFailure==null,captureFailure??"Settings frame captured");
            controller.SetSettingsVisible(false);
            controller.SetMenuVisible(true);
            Require(!controller.IsWorldPoint(controller.WorldViewport.center),"Game menu blocks world input");
            yield return Capture("game-menu.png");Require(captureFailure==null,captureFailure??"Game menu captured");
            controller.SetMenuVisible(false);
            Require(controller.SetSimulationSpeed(2) && original.State.TimeScale == 2, "Speed control submits a validated 2x command");
            Require(controller.SetSimulationSpeed(1) && original.State.TimeScale == 1 && original.State.Tick == pausedTick, "Returning to 1x preserves the paused simulation tick");
            yield return Capture("space.png");
            Require(captureFailure == null, captureFailure ?? "System screenshot written");

            controller.SetView(1);
            yield return null;
            Require(ReferenceEquals(original, controller.Simulation), "Space and surface share one simulation instance");
            Require(controller.OpenPlanetId == 1, "Surface view opens Aster");
            PlanetState planet = original.FindPlanet(1);
            int checkedCenters=0,checkedEdges=0;
            for (int y = 0; y < planet.Height; y++) for (int x = 0; x < planet.Width; x++)
            {
                if(!controller.IsSurfacePointVisible(x,y))continue;
                var picked = controller.SurfaceCellAtScreen(controller.SurfaceScreenPoint(x, y));
                if (picked.X != x || picked.Y != y) throw new InvalidOperationException("Hex camera picking mismatch at "+x+","+y+" -> "+picked.X+","+picked.Y);
                checkedCenters++;
                for (int d = 0; d < 6; d++)
                {
                    var n=PlanetGrid.Neighbor(planet,x,y,d);
                    var sample=PlanetGrid.EdgePosition(planet.Width,planet.Height,new GridCell(x,y),n,.51);
                    double sy=sample.Y/HexGrid.RowHeight,sx=sample.X-HexGrid.ToWorld(0,sy).X;
                    if(!controller.IsSurfacePointVisible(sx,sy))continue;
                    picked=controller.SurfaceCellAtScreen(controller.SurfaceScreenPoint(sx,sy));
                    if(!picked.Equals(n))throw new InvalidOperationException("Hex edge camera picking mismatch at "+x+","+y+" toward "+n.X+","+n.Y+" got "+picked.X+","+picked.Y);
                    checkedEdges++;
                }
            }
            Require(checkedCenters>45 && checkedEdges>240,"Relief camera resolves visible hex centers and edges: "+checkedCenters+" / "+checkedEdges);
            float low=float.MaxValue,high=float.MinValue;
            for(int y=0;y<planet.Height;y++)for(int x=0;x<planet.Width;x++){float h=controller.SurfaceElevation(x,y);low=Mathf.Min(low,h);high=Mathf.Max(high,h);}
            Require(high-low>.65f,"Temperate terrain has rolling relief without a forced valley");
            float savedHeight=controller.SurfaceElevation(3,4);
            controller.SetView(0);controller.SetView(1);
            Require(Mathf.Approximately(savedHeight,controller.SurfaceElevation(3,4)),"Reopening a world preserves deterministic relief");
            int previousBuildings = planet.Buildings.Count;
            int initialFood = GoodsOnPlanet(planet, ResourceKind.Food);
            int initialMetal = GoodsOnPlanet(planet, ResourceKind.Metal);
            int initialOreDeposit = planet.OreRemaining[4 + 4 * planet.Width];
            QueueBuild(1, BuildingKind.SolarPlant, 10, 5);
            QueueBuild(1, BuildingKind.Farm, 9, 7);
            QueueBuild(1, BuildingKind.Mine, 4, 4);
            QueueBuild(1, BuildingKind.Smelter, 6, 5);
            QueueBuild(1, BuildingKind.Workshop, 11, 5);
            QueueBuild(1, BuildingKind.Housing, 7, 7);
            QueueBuild(2, BuildingKind.SolarPlant, 10, 5);
            QueueBuild(2, BuildingKind.Farm, 9, 7);
            Require(planet.Buildings.Count == previousBuildings, "Paused build commands do not execute early");
            yield return null;
            Require(original.State.Tick == pausedTick, "Queued orders preserve pause");

            AdvanceSeconds(180);
            Require(CompletedBuildings(planet) == previousBuildings + 6, "Basic food and industry chain plus housing built through real deliveries");
            Require(planet.Population > 16 && planet.HousingCapacity == 28, "Housing permits population and workforce growth");
            BuildingState farm = FindBuilding(planet, BuildingKind.Farm);
            Require(controller.SelectBuilding(farm.Id) && controller.SelectedBuildingId == farm.Id, "Building selection opens the economy inspector");
            Require(controller.RequestBuildingOperation(1, farm.Id, CommandKind.SetBuildingPriority, 2), "Priority uses the controller command adapter");
            AdvanceSeconds(0.05);
            Require(farm.Priority == 2, "Farm receives high operating and supply priority");
            Require(controller.RequestBuildingOperation(1, farm.Id, CommandKind.SetBuildingEnabled, 0, false), "Pause building operation is accepted");
            AdvanceSeconds(0.05);
            Require(!farm.Enabled, "Building production can be paused independently");
            yield return null;
            yield return Capture("surface-details.png");
            Require(captureFailure == null, captureFailure ?? "Building inspector screenshot written");
            Require(controller.RequestBuildingOperation(1, farm.Id, CommandKind.SetBuildingEnabled, 0, true), "Resume building operation is accepted");
            AdvanceSeconds(0.05);
            Require(farm.Enabled, "Building production resumes through a validated command");

            // Time advances in the shared core, without stock changes or a second gameplay simulation.
            int consumedAtStart = planet.FoodConsumedTotal;
            int producedAtStart = planet.FoodProducedTotal;
            long economyStartTick = original.State.Tick;
            for (int minute = 0; minute < 20; minute++)
            {
                AdvanceSeconds(60);
                if (planet.FoodShortageSeconds > 0 || planet.Productivity < 0.999)
                    throw new InvalidOperationException("Food supply failed in economy minute " + (minute + 1) + ".");
                yield return null;
            }
            Require(original.State.Tick - economyStartTick == 24000, "Colony runs for twenty additional simulation minutes");
            Require(planet.FoodConsumedTotal - consumedAtStart > initialFood, "Ongoing food consumption exceeds the complete starting ration stock");
            Require(planet.FoodProducedTotal > producedAtStart && GoodsOnPlanet(planet, ResourceKind.Food) > 0, "Local hydroponics replaces consumed food without imports or injections");
            Require(planet.Population == 28 && planet.WorkersTotal > 12, "Population reaches housing capacity and supplies additional workers");
            Require(GoodsOnPlanet(planet, ResourceKind.Ore) > 0 && GoodsOnPlanet(planet, ResourceKind.Metal) > 0 && GoodsOnPlanet(planet, ResourceKind.Parts) > 0,
                "Ore, metal and parts are present in the locally supplied economy");
            Require(planet.OreRemaining[4 + 4 * planet.Width] > 0 && planet.OreRemaining[4 + 4 * planet.Width] < initialOreDeposit,
                "Finite ore deposit is reduced by real mining without being reset");

            // Expansion drains full factory output buffers and costs more metal than the initial endowment.
            for (int x = 12; x <= 15; x++) QueueBuild(1, BuildingKind.Warehouse, x, 5);
            AdvanceSeconds(90);
            Require(CompletedBuildings(planet) == previousBuildings + 10, "Locally supplied economy completes four additional warehouses");
            Require(BuildingMaterialCost(planet, ResourceKind.Metal) > initialMetal,
                "Completed expansion uses more metal than the starting stock and is funded by local production");
            controller.SetView(1);
            yield return null;
            Require(controller.RenderedBuildingCount == planet.Buildings.Count, "Advanced economy renders every current building");
            Require(controller.RenderedShipmentCount == planet.Shipments.Count,
                "All dispatched couriers remain visible, including during physical goods transfer");
            yield return Capture("surface.png");
            Require(captureFailure == null, captureFailure ?? "Surface screenshot written after simulation advance");
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                controller.SetInterfaceLayout(layout);controller.SetView(1);
                Require(controller.SelectBuilding(farm.Id),"Populated colony selection works: "+layout);
                if(layout!=InterfaceLayout.CommandCenter)Require(controller.IsContextCardOpen && !controller.IsWorldPoint(controller.ContextCardScreenRect.center),"Building opens a compact protected selection card: "+layout);
                yield return Capture("colony-"+layout+"-selection.png");Require(captureFailure==null,captureFailure??"Populated colony selection captured");
            }
            controller.SetInterfaceLayout(InterfaceLayout.CommandCenter);controller.SetView(1);
            string beforeOrbit=SaveCodec.ToJson(original.State);
            foreach(float yaw in new[]{45f,135f,225f,315f})
            {
                controller.SetOrbitCamera(yaw,38);yield return null;
                int visible=0;
                for(int y=0;y<planet.Height;y++)for(int x=0;x<planet.Width;x++)
                {
                    if(!controller.IsSurfacePointVisible(x,y))continue;
                    var cell=controller.SurfaceCellAtScreen(controller.SurfaceScreenPoint(x,y));
                    if(cell.X!=x || cell.Y!=y)throw new InvalidOperationException("Rotated relief picking mismatch at "+yaw+": "+x+","+y+" got "+cell.X+","+cell.Y);
                    visible++;
                }
                Require(visible>30,"Rotated terrain selection resolves visible cells at "+yaw+" degrees: "+visible);
                yield return Capture("surface-orbit-"+yaw+".png");Require(captureFailure==null,captureFailure??"Orbit frame captured");
            }
            Require(SaveCodec.ToJson(original.State)==beforeOrbit,"Orbit and elevation changes preserve the complete simulation");
            controller.SetOrbitCamera(0,50);

            // Separate disruption checks follow the uninterrupted twenty-minute economy period.
            BuildingState mine = FindBuilding(planet, BuildingKind.Mine);
            ShipmentState tracked = WaitForFreshShipment(planet, mine.Id);
            long trackedId = tracked.Id;
            int trackedAmount = tracked.Amount;
            // The fixture temporarily closes the six exits around the producing mine.
            var terrainBefore=(int[])planet.Terrain.Clone();
            foreach(var cell in HexGrid.LandingCells(mine.X,mine.Y))
                if(cell.X!=mine.X || cell.Y!=mine.Y)planet.Terrain[cell.Y*planet.Width+cell.X]=1;
            AdvanceSeconds(3);
            Require(tracked.RouteBlocked && tracked.Amount==trackedAmount,"Isolated cargo stays with its courier");
            SimPoint stopped=original.GetShipmentPosition(tracked);
            AdvanceSeconds(3);
            Require(SamePosition(stopped,original.GetShipmentPosition(tracked)),"Blocked cargo waits at its physical location");
            string expected=SaveCodec.ToJson(original.State);
            Require(controller.SaveGame() && File.Exists(controller.ActiveSavePath),"Runtime save records the interrupted delivery");
            Array.Copy(terrainBefore,planet.Terrain,terrainBefore.Length);
            AdvanceSeconds(2);
            Require(controller.LoadGame() && SaveCodec.ToJson(controller.Simulation.State)==expected,"Load restores blocked cargo, terrain and reservations exactly");
            Require(controller.OpenPlanetId==1,"Surface remains selected after loading");
            GameSimulation restored=controller.Simulation;
            planet=restored.FindPlanet(1);
            Array.Copy(terrainBefore,planet.Terrain,terrainBefore.Length);
            AdvanceSeconds(90);
            Require(!planet.Shipments.Exists(s=>s.Id==trackedId && s.Amount>0),"Reopening the terrain lets the original cargo arrive");
            yield return null;
            Require(controller.RenderedTrailCount>0,"Resumed traffic leaves visible ground traces");

            // Exercise cancellation and real salvage through the inspector's own command adapter.
            QueueBuild(1, BuildingKind.Warehouse, 7, 5);
            AdvanceSeconds(0.05);
            BuildingState cancelled = BuildingAt(planet, 7, 5);
            Require(cancelled != null && !cancelled.Built, "Additional construction is created as a real unfinished site");
            long cancelledId = cancelled.Id;
            Require(controller.RequestBuildingOperation(1, cancelledId, CommandKind.CancelConstruction), "Unfinished site can be cancelled through the controller");
            AdvanceSeconds(60);
            Require(!planet.Buildings.Exists(b => b.Id == cancelledId), "Cancelled site clears after its physical reservations and cargo settle");
            QueueBuild(1, BuildingKind.Warehouse, 7, 5);
            AdvanceSeconds(90);
            BuildingState warehouse = BuildingAt(planet, 7, 5);
            Require(warehouse != null && warehouse.Built, "Economy finances and completes an additional warehouse");
            int[] recovery = GameSimulation.GetRecoveryPreview(warehouse);
            Require(recovery[(int)ResourceKind.Metal] >= Definitions.Get(BuildingKind.Warehouse).Cost[(int)ResourceKind.Metal] / 2, "Demolition preview includes the stated material recovery");
            Require(controller.RequestBuildingOperation(1, warehouse.Id, CommandKind.DemolishBuilding), "Completed building can enter physical recovery through the controller");
            AdvanceSeconds(0.05);
            Require(warehouse.Deconstructing || !planet.Buildings.Contains(warehouse), "Demolished warehouse no longer operates as a normal building");

            controller.SetView(2);
            controller.SetView(0);
            controller.SetView(1);
            Require(ReferenceEquals(restored, controller.Simulation), "Repeated view switches preserve restored simulation identity");
            Require(controller.SelectBuilding(warehouse.Id), "Recovery site opens in the same inspector used during normal play");
            yield return null;
            yield return Capture("surface-restored.png");
            Require(captureFailure == null, captureFailure ?? "Restored surface screenshot written");
            controller.StartMilitaryFixture();
            Require(controller.Simulation.State.MilitaryTestFixture && controller.Simulation.State.Paused, "M3 fixture is explicitly labelled and initially paused");
            PlanetState battlefield = controller.Simulation.FindPlanet(1);
            UnitState tank = battlefield.Units.Find(u => u.OwnerId == 1 && u.Kind == UnitKind.Tank);
            Require(controller.SelectUnit(tank.Id) && controller.SelectedUnitCount == 1, "Military selection uses the controller adapter");
            yield return null;
            Require(controller.RenderedUnitCount >= 6, "Own troops are visibly rendered");
            string beforeGroundPan=SaveCodec.ToJson(controller.Simulation.State);var groundStart=controller.WorldViewport.center;
            Require(controller.BeginSurfacePan(groundStart),"Selected ground unit permits camera drag");
            controller.ContinueSpacePan(groundStart+new Vector2(-80,30));controller.EndSpacePan(groundStart+new Vector2(-80,30));
            Require(SaveCodec.ToJson(controller.Simulation.State)==beforeGroundPan,"Ground dragging does not issue an order to selected troops");controller.ResetCameraView();
            yield return Capture("military-defense.png");
            Require(captureFailure == null, captureFailure ?? "Defense screenshot written");
            var targetWorld=HexGrid.ToWorld(8,2);
            controller.SetSurfaceFocus(new Vector3((float)targetWorld.X,0,(float)targetWorld.Y));
            Vector2 groundTarget=controller.SurfaceScreenPoint(8,2);int pendingGround=controller.Simulation.State.PendingCommands.Count;
            Require(controller.BeginSurfacePan(groundTarget) && controller.Simulation.State.PendingCommands.Count==pendingGround,"Short right click waits until release on the surface");
            Require(controller.EndSpacePan(groundTarget) && !controller.IsCommandMenuOpen && controller.Simulation.State.PendingCommands.Count==pendingGround+1,"Plain right click queues exactly one ground movement without a menu");
            var moveOrder=controller.Simulation.State.PendingCommands[pendingGround];
            Require(moveOrder.ActorId==tank.Id && moveOrder.GroundField.HasValue && moveOrder.X==8 && moveOrder.Y==2,
                "The vehicle order identifies the visible destination in the northern approach");
            var reservedField=GeodesicGrid.ForPlacement(battlefield).Center(moveOrder.GroundField.Value);
            Vector3 tankBefore=controller.UnitView(tank.Id).position;
            AdvanceSeconds(1);yield return new WaitForSecondsRealtime(.7f);
            var tankView=controller.UnitView(tank.Id);Vector3 tankDelta=tankView.position-tankBefore;tankDelta.y=0;
            Vector3 tankForward=tankView.forward;tankForward.y=0;
            Require(tankDelta.sqrMagnitude>0.001f && Vector3.Dot(tankForward.normalized,tankDelta.normalized)>0.99f,"Vehicle hull faces actual movement on the terrain");
            Quaternion stoppedHeading=tankView.rotation;yield return null;
            Require(Quaternion.Angle(stoppedHeading,tankView.rotation)<0.01f,"Paused vehicle preserves its heading");
            controller.SetOrbitCamera(120,42);yield return null;
            Require(Quaternion.Angle(stoppedHeading,tankView.rotation)<0.01f,"Camera rotation does not rotate the vehicle model");
            yield return Capture("military-orbit.png");Require(captureFailure==null,captureFailure??"Rotated vehicle frame captured");controller.SetOrbitCamera(0,50);
            AdvanceSeconds(11);
            var actualPosition=GameSimulation.GroundUnitPosition(tank);
            var actualDirection=PlanetGeography.Direction(battlefield,actualPosition.X,actualPosition.Y/HexGrid.RowHeight);
            Require(tank.Order==UnitOrder.Hold && PlanetGrid.SurfaceRadius(battlefield)*Math.Sqrt(actualDirection.SquaredDistance(reservedField))<.001,
                "Mobile reserve reaches the centre of its reserved northern field around existing buildings");
            MilitaryFixture.OrderAttack(controller.Simulation, true);
            MilitaryFixture.OrderAttack(controller.Simulation, false);
            AdvanceSeconds(10);
            Require(battlefield.Units.Exists(u => u.Health < Definitions.Get(u.Kind).Health), "Both finite attack groups produce real combat damage");
            Require(controller.RequestUnitOrder(tank.Id, CommandKind.RetreatUnit, 5, 3), "Retreat command accepted");
            AdvanceSeconds(6);
            Require(tank.Destroyed || (tank.X == 5 && tank.Y == 3), "Retreat follows a physical route or records a real casualty");
            yield return null;
            yield return Capture("military-combat.png");
            Require(captureFailure == null, captureFailure ?? "Combat screenshot written");
            Require(controller.SaveGame(), "Military state saves through normal storage adapter");
            string militaryJson = SaveCodec.ToJson(controller.Simulation.State);
            Require(controller.LoadGame() && SaveCodec.ToJson(controller.Simulation.State) == militaryJson, "Military load preserves exact state and orders");
            yield return null;
            yield return Capture("military-restored.png");
            Require(captureFailure == null, captureFailure ?? "Restored military screenshot written");
            controller.StartSpaceFixture();
            var space = controller.Simulation;
            Require(space.State.SpaceTestFixture && space.State.Paused, "M4 demonstration uses a separate paused session");
            Require(space.HasTechnology(1, Technology.Colonization) && space.FindPlanet(1).ProducedTotals[2] > 100, "M4 ships and research were paid through the regular economy");
            var colonyShip = space.State.Ships.Find(s => s.Kind == ShipKind.ColonyShip);
            var freighter = space.State.Ships.Find(s => s.Kind == ShipKind.Freighter);
            Require(controller.SelectShip(colonyShip.Id), "Colony ship selection uses the input adapter");
            yield return null;
            Require(controller.RenderedShipCount == 2, "Both paid ships are rendered in the system");
            yield return Capture("space-fleet.png");
            Require(captureFailure == null, captureFailure ?? "Fleet screenshot written");
            string beforeFleetDrag=SaveCodec.ToJson(space.State);var dragStart=controller.WorldViewport.center;
            Require(controller.BeginSpacePan(dragStart),"Selected fleet permits camera dragging");
            controller.ContinueSpacePan(dragStart+new Vector2(85,30));
            Require(!controller.EndSpacePan(dragStart+new Vector2(85,30)) && SaveCodec.ToJson(space.State)==beforeFleetDrag,"Right dragging with a selected fleet never queues a flight");
            controller.ResetCameraView();
            string beforeHudOrders=SaveCodec.ToJson(space.State);
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                controller.SetInterfaceLayout(layout);controller.SelectShip(colonyShip.Id);controller.BeginShipMove();
                Require(!controller.RequestShipMoveAtScreen(new Vector2(20,Screen.height-20)) && controller.IsShipMovePending,"Header click cannot issue or consume a flight command: "+layout);
                if(layout==InterfaceLayout.OrbitalBridge)
                {
                    var bottomCommands=new Vector2(Screen.width*.5f,controller.WorldViewport.yMin*.5f);
                    Require(!controller.IsContextCardOpen && !controller.RequestShipMoveAtScreen(bottomCommands) && controller.IsShipMovePending,"Bottom fleet commands protect the pending flight target: "+layout);
                }
                if(layout==InterfaceLayout.OpenSpace)Require(controller.IsContextCardOpen && !controller.RequestShipMoveAtScreen(controller.ContextCardScreenRect.center) && controller.IsShipMovePending,"Selection card protects the pending flight target: "+layout);
                controller.SetSettingsVisible(true);
                Require(!controller.RequestShipMoveAtScreen(controller.WorldViewport.center),"Modal settings block flight orders: "+layout);
                controller.SetSettingsVisible(false);
                yield return Capture("fleet-"+layout+"-selection.png");Require(captureFailure==null,captureFailure??"Fleet selection captured");
            }
            Require(SaveCodec.ToJson(space.State)==beforeHudOrders,"Blocked HUD orders leave complete space state unchanged");
            controller.SetInterfaceLayout(InterfaceLayout.CommandCenter);
            Require(controller.RequestShipMoveAtScreen(controller.WorldViewport.center) && !controller.IsShipMovePending,"Move action accepts a world target and exits target mode");
            string beforeCancel=SaveCodec.ToJson(space.State);controller.BeginShipMove();controller.BeginSpacePan(controller.WorldViewport.center);
            Require(!controller.EndSpacePan(controller.WorldViewport.center) && !controller.IsShipMovePending && SaveCodec.ToJson(space.State)==beforeCancel,"Short right click cancels an explicit flight target without an extra order");
            Require(controller.BeginSpacePan(controller.WorldViewport.center,true) && controller.EndSpacePan(controller.WorldViewport.center) && controller.IsCommandMenuOpen && SaveCodec.ToJson(space.State)==beforeCancel,"Control-right-click opens fleet commands without an unintended flight");
            controller.CloseCommandMenu();
            AdvanceSeconds(0.2);
            Require(colonyShip.Order==ShipOrder.MovePosition,"HUD movement reaches the shared simulation command queue");
            Require(controller.RequestSpaceOrder(CommandKind.FlyShip, colonyShip.Id, planet: 3), "Flight to moving moon queued");
            Vector3 shipBefore=controller.ShipView(colonyShip.Id).position;
            AdvanceSeconds(2);yield return new WaitForSecondsRealtime(.7f);
            var shipView=controller.ShipView(colonyShip.Id);Vector3 shipDelta=shipView.position-shipBefore;shipDelta.y=0;
            Require(shipDelta.sqrMagnitude>0.01f && Vector3.Dot(shipView.forward,shipDelta.normalized)>0.99f,"Spacecraft hull faces its actual flight direction");
            controller.SetOrbitCamera(65,35);yield return null;yield return Capture("space-orbit.png");Require(captureFailure==null,captureFailure??"Spatial fleet frame captured");controller.SetOrbitCamera(0,50);
            controller.SetView(1); controller.SetView(2); controller.SetView(0);
            Require(ReferenceEquals(space, controller.Simulation), "Flight keeps simulation identity across surface switches");
            Require(controller.SaveGame(), "In-flight space state saves");
            string spaceJson = SaveCodec.ToJson(space.State);
            Require(controller.LoadGame() && SaveCodec.ToJson(controller.Simulation.State) == spaceJson, "In-flight space state restores exactly");
            space = controller.Simulation;
            AdvanceSeconds(15);
            Require(controller.RequestSpaceOrder(CommandKind.Colonize, colonyShip.Id, planet: 3), "Founding uses normal validated adapter");
            AdvanceSeconds(0.05);
            Require(space.FindPlanet(3).OwnerId == 1 && space.State.Ships.Find(s => s.Id == colonyShip.Id).Consumed, "Moon receives colony and consumes its original ship");
            controller.SetView(3); controller.ShowSpacePanel(0);
            yield return null;
            yield return Capture("space-colony.png");
            Require(captureFailure == null, captureFailure ?? "Founded colony screenshot written");
            QueueBuild(3, BuildingKind.Farm, 9, 7); QueueBuild(3, BuildingKind.SolarPlant, 10, 5); QueueBuild(3, BuildingKind.Spaceport, 11, 5);
            AdvanceSeconds(100);
            var sourcePort = space.FindPlanet(1).Buildings.Find(b => b.Kind == BuildingKind.Spaceport);
            var destinationPort = FindBuilding(space.FindPlanet(3), BuildingKind.Spaceport);
            Require(controller.RequestSpaceOrder(CommandKind.SetSupplyPolicy, target: sourcePort.Id, value: 2, amount: 40, minimum: 20, reserve: 10), "Port buffer and export reserve configured through controller");
            AdvanceSeconds(40);
            Require(sourcePort.Inventory[2] >= 20, "Couriers physically stock the source port");
            int moonMetal = GoodsOnPlanet(space.FindPlanet(3), ResourceKind.Metal);
            Require(controller.RequestSpaceOrder(CommandKind.AssignFreight, freighter.Id, sourcePort.Id, 3, 2, 10), "Physical freight order accepted through controller");
            AdvanceSeconds(7);
            controller.SetView(0); controller.ShowSpacePanel(2);
            yield return null;
            yield return Capture("space-logistics.png");
            Require(captureFailure == null, captureFailure ?? "Freight screenshot written");
            AdvanceSeconds(30);
            Require(GoodsOnPlanet(space.FindPlanet(3), ResourceKind.Metal) == moonMetal + 10 && destinationPort.Inventory[2] == 10, "Real cargo arrives without duplicate planetary stock");
            controller.ShowSpacePanel(1);
            yield return null;
            yield return Capture("space-research.png");
            Require(captureFailure == null, captureFailure ?? "Research screenshot written");
            Require(controller.SaveGame(), "M4 session saves after founding and delivery");
            spaceJson = SaveCodec.ToJson(space.State);
            Require(controller.LoadGame() && SaveCodec.ToJson(controller.Simulation.State) == spaceJson, "M4 final save retains colony freight research and knowledge");

            controller.StartInvasionFixture();
            var invasion=controller.Simulation;
            Require(invasion.State.InvasionTestFixture && invasion.State.Paused,"M5 finite fixture starts paused in its own session");
            var carrier=invasion.State.Ships.Find(s=>s.Kind==ShipKind.LandingTransport);
            Require(carrier.Troops.Count==4 && invasion.FindPlanet(1).Units.Count==0,"M5 four troops exist only in their carrier");
            invasion.Enqueue(new SimCommand {Id=invasion.NextCommandId(),IssuerId=1,Kind=CommandKind.SetPaused,BoolValue=false});
            controller.SelectShip(carrier.Id);controller.ShowSpacePanel(3);
            foreach(var ship in invasion.State.Ships) if(ship.OwnerId==1 && ship.Kind!=ShipKind.OrbitalYard) controller.RequestSpaceOrder(CommandKind.FlyShip,ship.Id,planet:2);
            invasion.Step(500);
            Require(invasion.State.Ships.Exists(s=>s.OwnerId==2 && s.Destroyed),"M5 real fleet weapons defeat the local corvette");
            Require(!carrier.Destroyed && carrier.Troops.Count==4,"M5 supplied transport survives escorted approach");
            yield return null;yield return Capture("invasion-orbit.png");
            controller.RequestInvasionOrder(CommandKind.LandTransport,carrier.Id,planet:2,x:4,y:9);invasion.Step(50);
            Require(carrier.TransportPhase==TransportPhase.Descending,"M5 descent has a real vulnerable transition");
            controller.SetView(2);yield return null;yield return Capture("invasion-descent.png");
            Require(controller.SaveGame(),"M5 descent saves");string descent=SaveCodec.ToJson(invasion.State);
            Require(controller.LoadGame() && SaveCodec.ToJson(controller.Simulation.State)==descent,"M5 descent restores exactly");
            invasion=controller.Simulation;carrier=invasion.State.Ships.Find(s=>s.Kind==ShipKind.LandingTransport);invasion.Step(120);
            var troopIds=new System.Collections.Generic.List<long>();foreach(var u in carrier.Troops) troopIds.Add(u.Id);
            foreach(long id in troopIds){controller.RequestInvasionOrder(CommandKind.UnloadTroop,carrier.Id,id,2);invasion.Step();}
            Require(carrier.Troops.Count==0 && invasion.FindPlanet(2).Units.FindAll(u=>u.OwnerId==1).Count==4,"M5 all transported identities are active only on destination surface");
            var ground=invasion.FindPlanet(2);var engineer=ground.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Engineer);
            controller.RequestInvasionOrder(CommandKind.EstablishBeachhead,engineer.Id,planet:2,x:(int)engineer.X,y:(int)engineer.Y);invasion.Step(140);
            Require(invasion.State.Beachheads.Exists(h=>h.Progress==Definitions.BeachheadSeconds && h.Food>0),"M5 paid pioneer establishes supplied beachhead");
            var infantry=ground.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Infantry);
            controller.RequestUnitOrder(infantry.Id,CommandKind.MoveUnit,7,6);invasion.Step(160);
            var hq=ground.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            controller.RequestInvasionOrder(CommandKind.CaptureBuilding,infantry.Id,hq.Id,2);invasion.Step(180);
            Require(ground.OwnerId==1 && ground.Units.Exists(u=>u.OwnerId==2 && !u.Destroyed),"M5 infantry and supply capture planet without deleting surviving defenders");
            controller.SelectUnit(infantry.Id);controller.ShowSpacePanel(3);yield return null;yield return Capture("invasion-capture.png");
            Require(controller.SaveGame(),"M5 occupation saves");string occupied=SaveCodec.ToJson(invasion.State);
            Require(controller.LoadGame() && SaveCodec.ToJson(controller.Simulation.State)==occupied,"M5 occupation stocks owners and troops restore exactly");
            controller.StartAiScenario();var computerGame=controller.Simulation;
            Require(computerGame.State.AiScenario && computerGame.FindPlanet(2).OwnerId==2 && computerGame.State.Ships.Count==0,"M6 normal AI scenario starts with its own colony and no free fleet");
            string playerMessage=computerGame.State.LastMessage;
            computerGame.Step(400);
            Require(computerGame.State.LastMessage==playerMessage,"M6 private AI orders and construction do not leak through player notifications");
            // Run the actual AI while the player views another world; no scripted build commands.
            controller.SetView(1);
            for(int i=0;i<59;i++){computerGame.Step(400);yield return null;}
            Require(computerGame.FindPlanet(2).ProducedTotals[2]>30 && computerGame.FindPlanet(2).ProducedTotals[3]>10,"M6 AI funds its economy through real production in the background");
            Require(computerGame.State.Factions.Find(f=>f.Id==2).Research.Completed.Contains(Technology.Transport),"M6 AI researches through its paid laboratory");
            controller.SetView(0);yield return null;yield return Capture("ai-system.png");
            Require(captureFailure==null,captureFailure??"M6 system render written without revealing hidden enemy colonies");
            computerGame.State.Paused=true;
            Require(controller.SaveGame(),"M6 plans knowledge reservations and logs save");string aiSaved=SaveCodec.ToJson(computerGame.State);
            Require(controller.LoadGame()&&SaveCodec.ToJson(controller.Simulation.State)==aiSaved,"M6 restored AI state matches exactly");
            var aiCopy=new GameSimulation(SaveCodec.FromJson(aiSaved));aiCopy.State.Paused=false;controller.Simulation.State.Paused=false;
            aiCopy.Step(80);controller.Simulation.Step(80);
            Require(SaveCodec.ToJson(aiCopy.State)==SaveCodec.ToJson(controller.Simulation.State),"M6 restored AI continues with identical decisions and commands");
            controller.Simulation.State.Paused=true;controller.SetView(1);yield return null;yield return Capture("ai-player-colony.png");
            Require(captureFailure==null,captureFailure??"M6 player world remains renderable during AI operation");
            controller.StartDiplomacyScenario();var diplomacy=controller.Simulation;
            Require(diplomacy.State.Factions.Count==3&&diplomacy.State.ComputerFactions.Count==2&&!diplomacy.AtWar(1,2)&&!diplomacy.AtWar(2,3),"M7 regular scenario starts with three peaceful independent factions");
            Require(diplomacy.State.Ships.Count==0&&diplomacy.State.Planets.FindAll(p=>p.OwnerId>0).TrueForAll(p=>p.Buildings.Count==1&&p.Buildings[0].Inventory[2]==100),"M7 normal start has equal finite stocks and no fixture fleet");
            diplomacy.Step(2400);
            Require(diplomacy.State.Treaties.Exists(t=>GameSimulation.TreatyLive(t)&&t.Terms.Members.Contains(2)&&t.Terms.Members.Contains(3)),"M7 computer factions negotiate through normal simulation commands");
            controller.StartDiplomacyFixture();diplomacy=controller.Simulation;
            Require(diplomacy.State.SpaceTestFixture&&diplomacy.State.LastMessage.Contains("TESTFIXTURE"),"M7 prepared gate assets are explicitly isolated as a test fixture");
            Require(controller.RequestDiplomacy(new SimCommand{Kind=CommandKind.ProposeTreaty,Terms=new TreatyTerms{Kind=TreatyKind.Coalition,Members=new List<int>{1,2,3}}}),"M7 controller queues coalition proposal");diplomacy.Step();
            var pact=diplomacy.State.Treaties[0];
            Require(pact.Phase==TreatyPhase.Proposed&&!diplomacy.SharesSensors(1,2),"M7 proposal alone grants no coalition rights");
            diplomacy.Enqueue(new SimCommand{Id=diplomacy.NextCommandId(),IssuerId=2,Kind=CommandKind.AcceptTreaty,TargetId=pact.Id});diplomacy.Step();
            Require(!GameSimulation.TreatyLive(pact),"M7 every coalition participant must consent");
            diplomacy.Enqueue(new SimCommand{Id=diplomacy.NextCommandId(),IssuerId=3,Kind=CommandKind.AcceptTreaty,TargetId=pact.Id});diplomacy.Step();
            Require(GameSimulation.TreatyLive(pact)&&diplomacy.SharesSensors(1,2)&&diplomacy.SharesSensors(1,3),"M7 unanimous coalition shares current sensors");
            Require(!diplomacy.HasAccess(1,2,2,AccessRight.Landing),"M7 coalition grants no unagreed landing rights");
            controller.SetView(0);yield return null;yield return Capture("diplomacy-coalition.png");
            Require(captureFailure==null,captureFailure??"M7 shared system view renders coalition worlds");
            var jumpGate=diplomacy.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.JumpGate);
            Require(controller.RequestDiplomacy(new SimCommand{Kind=CommandKind.ActivateGate,TargetId=jumpGate.Id}),"M7 controller requests public gate activation");diplomacy.Step();
            Require(diplomacy.State.GateProjects.Count==1&&diplomacy.State.GateProjects[0].Activating&&diplomacy.State.GateProjects[0].Participants.Count==3,"M7 gate locks consenting coalition participants at activation start");
            diplomacy.State.Paused=true;Require(controller.SaveGame(),"M7 contracts and gate progress save");string diplomaticSave=SaveCodec.ToJson(diplomacy.State);
            Require(controller.LoadGame()&&SaveCodec.ToJson(controller.Simulation.State)==diplomaticSave,"M7 save restores treaties participants and exact remaining time");
            diplomacy=controller.Simulation;diplomacy.State.Paused=false;diplomacy.Step(Definitions.GateSecureTicks);
            Require(diplomacy.State.Winners.Count==3&&diplomacy.State.GateProjects[0].Complete,"M7 coalition completes the real securing phase and wins together");
            Require(jumpGate.Inventory[4]==8,"M7 replacing the simulation did not mutate detached old state");
            Require(diplomacy.FindPlanet(1).ConsumedTotals[4]>=8,"M7 successful activation consumes actual delivered crystals");
            diplomacy.State.Paused=true;controller.SetView(1);yield return null;yield return Capture("diplomacy-gate.png");
            Require(captureFailure==null,captureFailure??"M7 completed gate world renders in the real player");
            controller.StartPlanetEnvironmentFixture();var environments=controller.Simulation;
            Require(environments.State.SpaceTestFixture && environments.State.Paused,"Environment showcase is isolated and paused");
            controller.SetInterfaceLayout(InterfaceLayout.OpenSpace);controller.SetView(0);yield return null;
            yield return Capture("planet-types-system.png");Require(captureFailure==null,captureFailure??"Six distinct planetary bodies rendered");
            foreach(var world in environments.State.Planets) {
                controller.SelectPlanet(world.Id);controller.SetView(world.Id);controller.ResetCameraView();yield return null;
                float elevation=controller.SurfaceElevation(8,6);
                Require(!float.IsNaN(elevation) && !float.IsInfinity(elevation),"Finite environment elevation: "+world.Kind);
                var relief=GameObject.Find("Durchgehendes Relief").GetComponent<Renderer>();
                if(world.Kind!=PlanetKind.GasGiant)Require(relief.enabled && (Camera.main.cullingMask & (1<<relief.gameObject.layer))!=0 && relief.sharedMaterial.mainTexture!=null,"Textured terrain reaches the actual camera: "+world.Kind);
                else Require(!relief.enabled && GameObject.Find("Wolkendecke unter den Stationen")!=null,"Gas view has clouds below platforms instead of solid terrain");
                yield return Capture("biome-"+world.Kind+".png");Require(captureFailure==null,captureFailure??"Biome captured");
                string stateBefore=SaveCodec.ToJson(environments.State);var focus=controller.SurfaceFocus;var start=controller.WorldViewport.center;
                Require(controller.BeginSurfacePan(start),"Right drag starts on the surface: "+world.Kind);
                controller.ContinueSpacePan(start+new Vector2(-120,-35));controller.EndSpacePan(start+new Vector2(-120,-35));SettleGlobeGrab();
                Require(Vector3.Distance(focus,controller.SurfaceFocus)>1,"Right drag moves surface focus: "+world.Kind);
                Require(SaveCodec.ToJson(environments.State)==stateBefore,"Surface dragging issues no simulation command: "+world.Kind);
                Require(!controller.BeginSurfacePan(new Vector2(8,Screen.height-8)),"HUD blocks surface drag: "+world.Kind);
                controller.SetOrbitCamera(55,55);yield return null;yield return Capture("biome-panned-"+world.Kind+".png");Require(captureFailure==null,captureFailure??"Rotated biome captured");
            }
            var atmosphere=environments.FindPlanet(7);controller.SetView(7);controller.ResetCameraView();
            Require(!controller.PreviewConstructionAtCell(BuildingKind.Warehouse,20,16) &&
                !controller.PlacementModelPreviewValid && controller.PlacementPreviewReason==GameSimulation.BuildRadiusMessage,
                "Distant site shows the five-hex restriction on the construction ghost");
            controller.EndConstructionPreview();
            QueueBuild(7,BuildingKind.Warehouse,12,5);AdvanceSeconds(1);yield return null;
            Require(atmosphere.Shipments.Exists(s=>s.Amount>0 && s.Phase==ShipmentPhase.InTransit),"Gas construction uses actual airborne cargo");
            bool wheel=false,container=false,platform=false;
            foreach(var t in controller.GetComponentsInChildren<Transform>()) {if(t.name=="Laufrad")wheel=true;if(t.name=="Frachtcontainer")container=true;if(t.name=="Schwebendes Fundament")platform=true;}
            Require(!wheel && container && platform,"Gas colony renders flying cargo and floating bases without wheels");
            yield return Capture("gas-air-freight.png");Require(captureFailure==null,captureFailure??"Air freight captured");
            Require(controller.SaveGame() && controller.LoadGame(),"Planet environments and airborne cargo load in the real player");
            atmosphere=controller.Simulation.FindPlanet(7);
            QueueBuild(7,BuildingKind.GasExtractor,11,7);
            QueueBuild(7,BuildingKind.Spaceport,8,9);
            AdvanceSeconds(Definitions.TickSeconds);
            var gasPort=atmosphere.Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            var extractor=atmosphere.Buildings.Find(b=>b.Kind==BuildingKind.GasExtractor);
            for(int i=0;i<200 && gasPort.Inventory[(int)ResourceKind.Hydrogen]<8;i++)AdvanceSeconds(1);
            Require(gasPort.Inventory[(int)ResourceKind.Hydrogen]==8 && extractor.Built && atmosphere.ProducedTotals[(int)ResourceKind.Hydrogen]>=8,"Working atmospheric extractor supplies the spaceport by drone");
            controller.SelectBuilding(extractor.Id);
            var platformPoint=HexGrid.ToWorld(extractor.X,extractor.Y);
            controller.SetSurfaceFocus(new Vector3((float)platformPoint.X,0,(float)platformPoint.Y));
            yield return null;yield return Capture("gas-hydrogen-extraction.png");Require(captureFailure==null,"Working gas platform captured");
            controller.StartAsteroidFixture();var mining=controller.Simulation;controller.SetOrbitCamera(0,50);
            foreach(var world in mining.State.Planets)
                Require(controller.CelestialView(world.Id).localScale.x<=controller.StarView.localScale.x*.5f,"Planet radius limited to half the star radius: "+world.Name);
            Require(controller.CelestialView(3).localScale.x<controller.CelestialView(2).localScale.x*.3f,"Moon is much smaller than its parent");
            foreach(var world in mining.State.Planets)
            {var position=mining.GetOrbitPosition(world.Id);Require(Vector3.Distance(controller.CelestialView(world.Id).position,PrototypeController.SpacePosition(position.X,position.Y))<.001f,"Scaled orbit and planet position agree: "+world.Name);}
            Require(controller.CoronaSymmetry(0,0)<.03f && controller.CoronaSymmetry(6,0)<.03f && controller.CoronaSymmetry(-6,53)<.03f,"Corona stays symmetric at centre and both panned edges including rotation");
            controller.ShowSpacePanel(0);yield return null;yield return Capture("asteroid-system.png");Require(captureFailure==null,captureFailure??"Scaled system captured");
            controller.SetSpaceFocus(new Vector3(9,0,0));yield return null;yield return Capture("corona-panned.png");Require(captureFailure==null,captureFailure??"Off-centre corona captured");
            var deposit=mining.State.Asteroids[0];var miner=mining.State.Ships.Find(s=>s.Kind==ShipKind.Freighter);var miningPort=mining.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
            controller.SelectShip(miner.Id);controller.FocusAsteroid(deposit.Id);Require(controller.RequestAsteroidApproach(miner.Id,deposit.Id),"Asteroid approach uses ordinary ship orders");
            AdvanceSeconds(24);yield return null;
            Require(mining.IsAsteroidVisible(1,deposit),"Scouting reveals the real deposit");
            foreach(var asteroid in mining.State.Asteroids) {
                var size=controller.AsteroidView(asteroid.Id).GetComponent<Renderer>().bounds.size;
                Require(Mathf.Max(size.x,Mathf.Max(size.y,size.z))<controller.CelestialView(3).lossyScale.x*.5f,"Enlarged asteroid geometry remains below half the moon diameter: "+asteroid.Id);
            }
            Require(controller.RequestSpaceOrder(CommandKind.MineAsteroid,miner.Id,deposit.Id,1,amount:12),"Mining submitted through the common command adapter");
            AdvanceSeconds(8);yield return null;
            Require(miner.Mining!=null && miner.Cargo[1]>0 && miner.Cargo[1]<12 && miningPort.ReservedIncoming[1]==12,"Mining loads partial real cargo and reserves its return capacity");
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {controller.SetInterfaceLayout(layout);controller.SelectShip(miner.Id);controller.FocusAsteroid(deposit.Id);yield return null;yield return Capture("asteroid-mining-"+layout+".png");Require(captureFailure==null,captureFailure??"Mining panel captured");}
            string miningSave=SaveCodec.ToJson(mining.State);Require(controller.SaveGame() && controller.LoadGame() && SaveCodec.ToJson(controller.Simulation.State)==miningSave,"Active mining reloads exactly in the player");
            mining=controller.Simulation;miner=mining.State.Ships.Find(s=>s.Id==miner.Id);deposit=mining.State.Asteroids.Find(a=>a.Id==deposit.Id);
            AdvanceSeconds(50);yield return null;
            Require(miner.Mining==null && miner.Freight==null && miner.Cargo[1]==0 && mining.State.SpaceMinedOre==12 && deposit.InitialOre-deposit.RemainingOre==12,"Mined ore returns and unloads once at a working port");
            controller.SetInterfaceLayout(InterfaceLayout.CommandCenter);controller.SelectShip(miner.Id);controller.SelectAsteroid(deposit.Id);
            yield return Capture("asteroid-delivered.png");Require(captureFailure==null,captureFailure??"Mining delivery captured");
            string beforeMapInspection=SaveCodec.ToJson(mining.State);
            controller.ShowBeltOverview();yield return null;
            Require(controller.BeltDustVisibility>.95f,"Belt dust provides an overview cue");
            yield return Capture("asteroid-dust-overview.png");Require(captureFailure==null,captureFailure??"Dust overview captured");
            controller.InspectAsteroid(deposit.Id);yield return null;
            Require(controller.BeltDustVisibility<.01f,"Dust recedes on approach to reveal individual rocks");
            yield return Capture("asteroid-closeup.png");Require(captureFailure==null,captureFailure??"Individual asteroid captured");
            foreach(InterfaceLayout layout in Enum.GetValues(typeof(InterfaceLayout)))
            {
                controller.SetInterfaceLayout(layout);controller.ShowBeltOverview();yield return null;
                Vector2 starPoint=Camera.main.WorldToScreenPoint(Vector3.zero);
                Require(controller.SelectStarAtScreen(starPoint) && controller.StarSelected,"Star click selects its own information card: "+layout);
                Require(!controller.OpenSelectedPlanet() && controller.OpenPlanetId==0,"Star selection offers no planetary surface: "+layout);
                controller.SetSettingsVisible(true);Require(!controller.SelectStarAtScreen(starPoint),"Modal settings block star clicks: "+layout);controller.SetSettingsVisible(false);
                Require(!controller.SelectStarAtScreen(new Vector2(8,Screen.height-8)),"HUD clicks cannot select the star: "+layout);
                yield return Capture("star-selection-"+layout+".png");Require(captureFailure==null,captureFailure??"Star card captured");
                controller.OpenStarDetails();yield return null;yield return Capture("star-details-"+layout+".png");Require(captureFailure==null,captureFailure??"Star information captured");
                Require(controller.SelectPlanet(1) && !controller.StarSelected,"Planet selection replaces star selection: "+layout);
            }
            Require(SaveCodec.ToJson(mining.State)==beforeMapInspection,"Belt zoom and star information never mutate resources orders or time");

            controller.StartReferenceScenario();controller.SetSimulationPaused(true);
            var reference=controller.Simulation;
            Require(reference.State.Planets.Count==5 && reference.State.ComputerFactions.Count==2 && reference.State.Ships.Count==0,"F05 starts three ordinary colonies and two independent AI without free fleets");
            Require(controller.SaveGame(),"Reference game saves through the real filesystem adapter");
            string referenceJson=SaveCodec.ToJson(reference.State);
            Require(controller.SaveGame(),"Second save creates the previous valid snapshot");
            File.WriteAllText(controller.ActiveSavePath,"{damaged");
            Require(!controller.LoadGame() && ReferenceEquals(reference,controller.Simulation) && SaveCodec.ToJson(reference.State)==referenceJson,"Corrupt file leaves the complete running simulation unchanged");
            Require(controller.LoadBackupGame() && SaveCodec.ToJson(controller.Simulation.State)==referenceJson,"Explicit backup action restores the previous valid reference game");
            Require(controller.SaveGame(),"Saving after recovery keeps the last valid backup");
            Require(SaveCodec.ToJson(PlanetOne.Platform.SnapshotStore.Load(controller.ActiveSavePath+".bak"))==referenceJson,"Corrupt primary never overwrites the valid backup");
            controller.StartSpaceFixture();controller.SetView(2);
            Require(controller.OpenPlanetId==2 && !reference.IsPlanetKnown(1,2),"Fixture views a world that is unknown in the saved reference game");
            Require(controller.LoadGame() && controller.OpenPlanetId==0,"Loading an unknown former surface returns to the system without leaking old terrain");
            Require(SaveCodec.ToJson(controller.Simulation.State)==referenceJson,"View fallback does not change saved knowledge or simulation state");
            controller.SetView(1);yield return null;yield return Capture("reference-start-surface.png");Require(captureFailure==null,captureFailure??"Reference colony captured");
            controller.SetView(0);yield return null;yield return Capture("reference-start-system.png");Require(captureFailure==null,captureFailure??"Reference system captured");
            controller.SetSettingsVisible(true);
            Require(!controller.HandleShortcut(KeyCode.Space)&&controller.Simulation.State.Paused,"Settings consume pause shortcuts without changing the simulation");
            Require(!controller.HandleShortcut(KeyCode.F9),"Settings block accidental load shortcuts");
            Require(controller.HandleShortcut(KeyCode.Escape),"Escape dismisses the active modal through the keyboard adapter");
            Require(controller.HandleShortcut(KeyCode.F5),"F5 dispatches the same validated save action as the menu");
            string keyboardSave=SaveCodec.ToJson(controller.Simulation.State);
            Require(controller.HandleShortcut(KeyCode.Space)&&!controller.Simulation.State.Paused,"Space resumes through the real shortcut dispatcher");
            controller.Simulation.Step(5);controller.HandleShortcut(KeyCode.Space);
            Require(controller.HandleShortcut(KeyCode.F9)&&SaveCodec.ToJson(controller.Simulation.State)==keyboardSave,"F9 restores the exact saved state after keyboard pause and continuation");
            controller.SetView(1);var shortcutWorld=controller.Simulation;
            Require(controller.HandleShortcut(KeyCode.Tab),"Tab starts the return flight");while(controller.IsViewTransitioning)yield return null;
            Require(controller.OpenPlanetId==0&&ReferenceEquals(shortcutWorld,controller.Simulation),"Return flight preserves the simulation");
            var performance=RunPerformanceChecks();
            while(performance.MoveNext())yield return performance.Current;
            var commandChecks=RunCommandChecks();while(commandChecks.MoveNext())yield return commandChecks.Current;
            var sessionChecks=RunSessionChecks();while(sessionChecks.MoveNext())yield return sessionChecks.Current;
            var polishChecks=RunPolishChecks();while(polishChecks.MoveNext())yield return polishChecks.Current;
        }

        private IEnumerator RunPerformanceChecks()
        {
            string referenceFile=null;var arguments=Environment.GetCommandLineArgs();
            for(int i=0;i<arguments.Length-1;i++)if(arguments[i]=="-referenceSave")referenceFile=arguments[i+1];
            if(referenceFile!=null)
            {
                controller.SetMenuVisible(false);
                var startup=GameSimulation.CreateReferenceScenario(8026);startup.Metrics=new SimulationMetrics();startup.Step(5000);
                File.WriteAllText(Path.Combine(outputDirectory,"startup-performance.csv"),startup.Metrics.Csv());
                Require(SimulationMetrics.Percentile(startup.Metrics.TickMilliseconds,.95)<20,"Reference startup simulation p95 stays within 20 ms during the first 5000 ticks");
                PlanetOne.Platform.SnapshotStore.Save(controller.ActiveSavePath,PlanetOne.Platform.SnapshotStore.Load(referenceFile));
                Require(controller.LoadGame(),"Exported Windows player loads the paid end-to-end reference outcome");
                var measured=controller.Simulation;controller.SetSimulationPaused(false);
                measured.Step(200);measured.Metrics=new SimulationMetrics();measured.Step(5000);
                var metrics=measured.Metrics;measured.Metrics=null;controller.SetSimulationPaused(true);
                File.WriteAllText(Path.Combine(outputDirectory,"simulation-performance.csv"),metrics.Csv());
                int buildings=0,units=0,couriers=0;foreach(var world in measured.State.Planets){buildings+=world.Buildings.Count;units+=world.Units.Count;couriers+=world.Shipments.Count;}
                string hardware="CPU: "+SystemInfo.processorType+"\nRAM MiB: "+SystemInfo.systemMemorySize+"\nGPU: "+SystemInfo.graphicsDeviceName+"\nGPU MiB: "+SystemInfo.graphicsMemorySize+"\nAPI: "+SystemInfo.graphicsDeviceVersion+"\nOS: "+SystemInfo.operatingSystem+"\nResolution: "+Screen.width+"x"+Screen.height+"\nWorlds: "+measured.State.Planets.Count+"\nBuildings: "+buildings+"\nShips: "+measured.State.Ships.Count+"\nUnits: "+units+"\nCouriers: "+couriers+"\nAI: "+measured.State.ComputerFactions.Count+"\nTarget FPS: "+Application.targetFrameRate+"\nVSync: "+QualitySettings.vSyncCount;
                File.WriteAllText(Path.Combine(outputDirectory,"performance-hardware.txt"),hardware);
                Require(SimulationMetrics.Percentile(metrics.TickMilliseconds,.95)<20,"Reference simulation p95 stays within the declared 20 ms per tick budget");
                foreach(int view in new[]{0,1})
                {
                    controller.SetView(view);for(int i=0;i<60;i++)yield return null;
                    var frames=new List<double>();for(int i=0;i<360;i++){yield return null;frames.Add(Time.unscaledDeltaTime*1000);}
                    double p95=SimulationMetrics.Percentile(frames,.95);
                    File.AppendAllText(Path.Combine(outputDirectory,"render-performance.csv"),(view==0?"system":"surface")+","+frames.Count+","+p95.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+"\n");
                    Require(p95<33.3,"Reference "+(view==0?"system":"surface")+" render frame p95 stays within 33.3 ms (simulation measured separately)");
                    yield return Capture(view==0?"reference-completed-system.png":"reference-completed-surface.png");Require(captureFailure==null,captureFailure??"Completed reference view captured");
                }
                long memory=PlanetOne.Platform.ProcessMemory.WorkingSetBytes();
                File.AppendAllText(Path.Combine(outputDirectory,"performance-hardware.txt"),"\nWorking set bytes: "+memory);
                Require(memory>0&&memory<2L*1024*1024*1024,"Reference player working set stays below the declared 2 GiB budget");
                Require(measured.State.Winners.Contains(1)&&controller.ScenarioOutcomeText.Contains("Koloniekonsortium"),"Completed reference outcome names the player in the persistent result display");
                if(measured.State.Winners.Contains(3))Require(controller.ScenarioOutcomeText.Contains("Helios-Verbund"),"Shared victory names the actual coalition partner in the result display");
            }
        }

        private void QueueBuild(int planetId, BuildingKind kind, int x, int y)
        {
            string invalidReason = controller.Simulation.ValidatePlacement(planetId, kind, x, y, controller.PlayerFactionId);
            if (invalidReason != null) throw new InvalidOperationException("Smoke placement invalid: " + invalidReason);
            bool accepted = controller.RequestConstruction(planetId, kind, x, y);
            if (!accepted) throw new InvalidOperationException("Smoke build command was rejected.");
        }

        private float RealTimeForSimulation(double seconds)
        {
            return (float)(seconds/controller.GameplaySecondsPerRealSecond);
        }

        private void AdvanceSeconds(double seconds)
        {
            if (!controller.SetSimulationPaused(false)) throw new InvalidOperationException("Unpause command rejected.");
            controller.Simulation.Step((int)Math.Round(seconds / Definitions.TickSeconds));
            if (!controller.SetSimulationPaused(true)) throw new InvalidOperationException("Pause command rejected.");
        }

        private ShipmentState WaitForFreshShipment(PlanetState planet, long sourceId)
        {
            controller.SetSimulationPaused(false);
            ShipmentState found = null;
            for (int tick = 0; tick < 6000 && found == null; tick++)
            {
                controller.Simulation.Step();
                found = planet.Shipments.Find(s => s.SourceId == sourceId && s.Amount > 0 && s.Phase == ShipmentPhase.InTransit && s.DistanceTravelled < 0.01);
            }
            controller.SetSimulationPaused(true);
            if (found == null) throw new InvalidOperationException("No fresh loaded mine courier appeared for the interruption check.");
            return found;
        }

        private static int GoodsOnPlanet(PlanetState planet, ResourceKind resource)
        {
            int amount = 0;
            foreach (BuildingState building in planet.Buildings) amount += building.Inventory[(int)resource];
            foreach (ShipmentState shipment in planet.Shipments) if (shipment.Resource == resource) amount += shipment.Amount;
            return amount;
        }

        private static int CompletedBuildings(PlanetState planet)
        {
            int amount = 0;
            foreach (BuildingState building in planet.Buildings) if (building.Built) amount++;
            return amount;
        }

        private static int BuildingMaterialCost(PlanetState planet, ResourceKind resource)
        {
            int amount = 0;
            foreach (BuildingState building in planet.Buildings)
                if (building.Built) amount += Definitions.Get(building.Kind).Cost[(int)resource];
            return amount;
        }

        private static BuildingState FindBuilding(PlanetState planet, BuildingKind kind)
        {
            BuildingState building = planet.Buildings.Find(b => b.Kind == kind && b.Built);
            if (building == null) throw new InvalidOperationException("Missing completed building " + kind + ".");
            return building;
        }

        private static BuildingState BuildingAt(PlanetState planet, int x, int y)
        {
            return planet.Buildings.Find(b => b.X == x && b.Y == y);
        }

        private static bool SamePosition(SimPoint a, SimPoint b)
        {
            return Math.Abs(a.X - b.X) < 0.001 && Math.Abs(a.Y - b.Y) < 0.001;
        }

        private IEnumerator Capture(string fileName)
        {
            captureFailure = null;
            string path = Path.Combine(outputDirectory, fileName);
            if (Application.isBatchMode)
            {
                yield return null;
                try { controller.CaptureWorld(path); }
                catch (Exception exception) { captureFailure = "Offscreen render failed: " + exception.Message; }
                yield break;
            }
            yield return new WaitForEndOfFrame();
            try
            {
                if (File.Exists(path)) File.Delete(path);
                ScreenCapture.CaptureScreenshot(path);
            }
            catch (Exception exception) { captureFailure = "Screenshot scheduling failed: " + exception.Message; }
            if (captureFailure != null) yield break;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!ScreenshotExists(path))
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    captureFailure = "Screenshot timeout: " + path;
                    yield break;
                }
                yield return null;
            }
        }

        private static bool ScreenshotExists(string path)
        {
            try
            {
                // CaptureScreenshot writes asynchronously: a non-empty file can still
                // be locked or incomplete. Require a closed writer and the PNG footer.
                using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))
                {
                    if(stream.Length<=256)return false;
                    stream.Seek(-12,SeekOrigin.End);
                    byte[] end={0,0,0,0,73,69,78,68,174,66,96,130};
                    foreach(byte value in end)if(stream.ReadByte()!=value)return false;
                    return true;
                }
            }
            catch (IOException) { return false; }
        }

        private void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            results.Add("PASS " + message);
            Debug.Log("PlanetOne smoke: PASS " + message);
        }

        private void Complete(bool success, Exception exception)
        {
            results.Insert(0, success ? "PASS PlanetOne graphics smoke" : "FAIL PlanetOne graphics smoke");
            if (exception != null) results.Add(exception.ToString());
            results.Add("This is a programmatic render/integration check, not a complete manual usability test.");
            if (Application.isBatchMode) results.Add("Headless batch mode: world rendered via Camera.Render/RenderTexture; IMGUI and manual input not visually tested.");
            try
            {
                if (!string.IsNullOrEmpty(outputDirectory)) File.WriteAllLines(Path.Combine(outputDirectory, "smoke-result.txt"), results.ToArray());
            }
            catch (Exception reportFailure) { Debug.LogException(reportFailure); success = false; }
            if (success) Debug.Log("PlanetOne smoke completed successfully.");
            else Debug.LogError("PlanetOne smoke failed: " + exception);
            Application.Quit(success ? 0 : 1);
        }

        private static string ReadOutputPath()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length; i++)
            {
                if (!string.Equals(arguments[i], "-smokeOutput", StringComparison.OrdinalIgnoreCase)) continue;
                if (i + 1 >= arguments.Length || string.IsNullOrWhiteSpace(arguments[i + 1]))
                    throw new ArgumentException("-smokeOutput needs a directory path.");
                return Path.GetFullPath(arguments[i + 1]);
            }
            return Path.Combine(Application.persistentDataPath, "Smoke", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        }
    }
}
