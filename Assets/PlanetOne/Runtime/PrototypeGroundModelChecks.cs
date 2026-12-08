using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunCourierSpacingChecks()
        {
            controller.StartMilitaryFixture();controller.SetSimulationPaused(true);
            controller.SetView(1);controller.CloseContextPanel();
            var planet=controller.Simulation.FindPlanet(1);
            planet.Shipments.Clear();
            var fleet=new List<ShipmentState>();
            for(int i=0;i<4;i++)
            {
                var vehicle=new ShipmentState{Id=controller.Simulation.State.NextEntityId++,SourceId=planet.Buildings[0].Id,
                    TargetId=planet.Buildings[1].Id,Phase=i==0?ShipmentPhase.BuilderOutbound:ShipmentPhase.InTransit};
                for(int x=16;x<=24;x++) vehicle.Path.Add(new GridCell(i==3?40-x:x,16));
                fleet.Add(vehicle);planet.Shipments.Add(vehicle);
            }
            controller.SetSurfaceFocus(new Vector3(20,0,16*(float)HexGrid.RowHeight));
            var previous=new Vector3[fleet.Count];
            int frames=70;
            for(int frame=0;frame<=frames;frame++)
            {
                // A fixed simulated tick per observation, independent of render or test-machine speed.
                controller.Simulation.State.Tick++;
                foreach(var vehicle in fleet)vehicle.DistanceTravelled=2.5+frame*.055;
                yield return null;
                for(int i=0;i<fleet.Count;i++)
                {
                    var first=controller.ShipmentModel(fleet[i].Id);
                    Vector3 Surface(Transform t)=>PrototypeController.GlobeNormal(planet,t.position.x,t.position.z/(float)HexGrid.RowHeight)*(float)PlanetGrid.SurfaceRadius(planet);
                    var current=Surface(first);
                    if(frame>0)Require(Vector3.Distance(current,previous[i])<=Definitions.CourierSpeed*Definitions.TickSeconds+.001,
                        "Passing and merging stay within the vehicle speed at sample "+frame+"/"+i);
                    if(frame>0 && (current-previous[i]).sqrMagnitude>.000002f)
                    {
                        var frameBasis=first.GetComponent<ColonyModelAnchor>().Frame;
                        var forward=Vector3.ProjectOnPlane(frameBasis.MultiplyVector(first.forward),current.normalized).normalized;
                        var travel=Vector3.ProjectOnPlane(current-previous[i],current.normalized).normalized;
                        Require(Vector3.Dot(forward,travel)>.94f,"The visible chassis drives along its longitudinal axis at "+frame+"/"+i);
                    }
                    previous[i]=current;
                    for(int j=i+1;j<fleet.Count;j++)
                    {
                        var second=controller.ShipmentModel(fleet[j].Id);
                        var delta=current-Surface(second);
                        float gap=first.GetComponent<VehicleModelSize>().VisualRadius+second.GetComponent<VehicleModelSize>().VisualRadius;
                        Require(delta.sqrMagnitude+.0001f>=gap*gap,"Rendered vehicles keep model clearance at frame "+frame+" pair "+i+"/"+j);
                    }
                }
                if(frame==15) {Camera.main.orthographicSize=2;controller.CaptureWorld(Path.Combine(outputDirectory,"courier-spacing.png"));}
            }
            Require(controller.ShipmentModel(fleet[0].Id).position.x>controller.ShipmentModel(fleet[3].Id).position.x,
                "The opposing vehicles actually pass each other while keeping their wheels aligned");
            planet.Shipments.RemoveRange(1,3);
            fleet[0].PassingOffset=0;
            yield return null;yield return null;
            var display=controller.ShipmentModel(fleet[0].Id).position;
            Require(Mathf.Abs(display.z-16*(float)HexGrid.RowHeight)<.001f,"Lone builder follows the route centre");
            var arguments=System.Environment.GetCommandLineArgs();int arg=Array.IndexOf(arguments,"-referenceSave");
            if(arg<0 || arg+1>=arguments.Length)yield break;
            PlanetOne.Platform.SnapshotStore.Save(controller.ActiveSavePath,PlanetOne.Platform.SnapshotStore.Load(arguments[arg+1]));
            Require(controller.LoadGame(),"Loaded isolated copy of the active freight fixture");
            controller.SetView(1);controller.CloseContextPanel();controller.SetSimulationPaused(true);yield return null;
            var game=controller.Simulation;planet=game.FindPlanet(1);
            var sites=planet.Buildings.FindAll(b=>!b.Built && !b.Deconstructing && !b.Destroyed);
            if(sites.Count==0)
            {
                var outside=RunGatePreviewChecks(planet);
                while(outside.MoveNext())yield return outside.Current;
                yield break;
            }
            var center=SurfaceSite.Position(planet.Buildings[0].X,planet.Buildings[0].Y,planet.Buildings[0].Site);
            controller.SetSurfaceFocus(new Vector3((float)center.X,0,(float)center.Y));controller.SetColonyZoom(6);
            yield return Capture("loaded-freight-before.png");
            var grid=GeodesicGrid.ForPlacement(planet);
            foreach(var building in planet.Buildings)
            {
                if(building.Destroyed || GameSimulation.BuildingOwner(planet,building)!=game.State.PlayerFactionId)continue;
                var pos=SurfaceSite.Position(building.X,building.Y,building.Site);
                int field=grid.Nearest(PlanetGeography.Direction(planet,pos.X,pos.Y/HexGrid.RowHeight));
                var n=grid.Center(field);
                controller.CloseContextPanel();controller.SetSurfaceFocus(new Vector3((float)pos.X,0,(float)pos.Y));yield return null;
                for(int d=0;d<grid.Degree(field);d++)
                {
                    var near=grid.Center(grid.Neighbor(field,d));
                    var inside=new Vector3((float)(n.X*.6+near.X*.4),(float)(n.Y*.6+near.Y*.4),(float)(n.Z*.6+near.Z*.4)).normalized;
                    var pixel=controller.FieldScreenPoint(new GlobeDirection(inside.x,inside.y,inside.z));
                    controller.CloseContextPanel();
                    Require(controller.BeginSurfaceSelection(pixel) && controller.EndSurfaceSelection(pixel) &&
                        controller.SelectedBuildingId==building.Id,"Click inside field selects the owning building "+building.Id+" / "+d);
                }
            }
            controller.SelectBuilding(0);controller.CloseContextPanel();
            controller.SetSurfaceFocus(new Vector3((float)center.X,0,(float)center.Y));
            long begin=game.State.Tick;
            while(sites.Exists(b=>!b.Built) && game.State.Tick-begin<3600)
            {
                controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);yield return null;
            }
            Require(sites.TrueForAll(b=>b.Built),"Resumed all "+sites.Count+" original building orders within "+(game.State.Tick-begin)+" ticks");
            yield return Capture("loaded-freight-completed.png");
            var wall=planet.Buildings.Find(b=>b.Kind==BuildingKind.Wall && b.Site!=null && !b.Site.AutomaticApproach && b.Built &&
                game.ValidatePlacement(planet.Id,BuildingKind.Gate,b.X,b.Y,game.State.PlayerFactionId,b.Site)==null);
            if(wall!=null)
            {
                var oldView=controller.ConstructionView(wall.Id);
                Require(controller.PreviewConstructionAtCell(BuildingKind.Gate,wall.X,wall.Y,wall.Site),"Paid gate can replace this wall");
                var preview=controller.PlacementPreviewView;
                var previewGate=preview.Find("Maueranschluss/Ausgerichtetes Tor");
                var previewAxis=preview.GetComponent<ColonyModelAnchor>().Frame.MultiplyVector(previewGate.right).normalized;
                controller.EndConstructionPreview();
                Require(controller.RequestConstruction(planet.Id,BuildingKind.Gate,wall.X,wall.Y,wall.Site),"Gate conversion submitted");
                controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);yield return null;
                Require(wall.Kind==BuildingKind.Gate && controller.ConstructionView(wall.Id)!=oldView,"Wall mesh replaced while the gate is being built");
                for(int t=0;t<2400 && !wall.Built;t++)
                {controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);if(t%16==0)yield return null;}
                yield return null;
                var finished=controller.ConstructionView(wall.Id);
                var gate=finished.Find("Ausgerichtetes Tor");
                Require(finished.Find("Laternenmast")==null && finished.Find("Hoflaterne")==null,
                    "The gate has no courtyard lamp in its vehicle passage");
                Require(wall.Built && gate!=null && gate.Find("Torschranke").gameObject.activeInHierarchy &&
                    Mathf.Abs(Vector3.Dot(previewAxis,finished.GetComponent<ColonyModelAnchor>().Frame.MultiplyVector(gate.right).normalized))>.999f,
                    "Completed gate keeps the preview alignment and has its moving barrier");
                controller.SetSurfaceFocus(finished.position);controller.SetColonyZoom(3);
                yield return Capture("converted-gate-in-wall.png");
            }
            // Close the ground only in this isolated fixture and verify that a reopened
            // colony clears its warning without any manual changes to a building.
            var isolated=sites[sites.Count-1];var terrain=(int[])planet.Terrain.Clone();
            var buildingAt=SurfaceSite.Position(isolated.X,isolated.Y,isolated.Site);
            controller.SetSurfaceFocus(new Vector3((float)buildingAt.X,0,(float)buildingAt.Y));
            Require(!isolated.AccessBlocked,"A reachable building has no access warning");
            for(int side=0;side<6;side++)
            {
                var cell=PlanetGrid.Neighbor(planet,isolated.X,isolated.Y,side);
                planet.Terrain[cell.Y*planet.Width+cell.X]=1;
            }
            controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);yield return null;
            Require(isolated.AccessBlocked,"An isolated occupied field is marked inaccessible");
            Require(!planet.Buildings[0].AccessBlocked,"The reachable headquarters keeps its normal appearance");
            var outline=GameObject.Find("Gesperrte Zufahrt "+isolated.Id)?.GetComponent<LineRenderer>();
            Require(outline!=null && outline.loop && outline.positionCount>=20,"The inaccessible building has a surveyed closed field outline");
            float low=1,high=0,until=Time.unscaledTime+2.9f;
            while(Time.unscaledTime<until){float a=outline.sharedMaterial.color.a;low=Mathf.Min(low,a);high=Mathf.Max(high,a);yield return null;}
            Require(high-low>.65f,"Only the field rim pulses slowly while the access text stays steady");
            yield return Capture("loaded-inaccessible-site.png");
            System.Array.Copy(terrain,planet.Terrain,terrain.Length);
            controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);
            Require(!isolated.AccessBlocked,"The warning clears automatically when access returns");
            yield return null;
            Require(outline==null || !outline.enabled,"Reopening the field clears its red outline");
            yield return Capture("loaded-reopened-site.png");

        }
        private IEnumerator RunColonyTrafficChecks()
        {
            var args=Environment.GetCommandLineArgs();
            int arg=Array.IndexOf(args,"-referenceSave");
            Require(arg>=0 && arg+1<args.Length,"Reference save supplied for mixed colony traffic");
            var fixture=PlanetOne.Platform.SnapshotStore.Load(args[arg+1]);
            var colony=fixture.Planets.Find(p=>p.Id==1);
            var barracks=colony.Buildings.Find(b=>b.Kind==BuildingKind.Barracks && b.Built && !b.Destroyed);
            // This load test needs two deployments. Its original barracks faced
            // the perimeter and could only deploy by jumping the wall.
            if(barracks?.Site!=null)
            {
                var middle=SurfaceSite.Position(barracks.X,barracks.Y,barracks.Site);
                var centerNormal=PlanetGeography.Direction(colony,middle.X,middle.Y/HexGrid.RowHeight);
                var barriers=GameSimulation.CourierFootprints(colony);
                var gatePoint=GameSimulation.BarracksExitDirection(colony,barracks,1);
                if(!barriers.Clear(centerNormal,gatePoint,GameSimulation.GroundUnitRadius(UnitKind.Infantry),garage:barracks.Id))
                {
                    barracks.Site.Yaw=(barracks.Site.Yaw+180)%360;
                    Require(barriers.Clear(centerNormal,GameSimulation.BarracksExitDirection(colony,barracks,1),
                        GameSimulation.GroundUnitRadius(UnitKind.Infantry),garage:barracks.Id),"Fixture barracks opens into the free courtyard");
                }
            }
            PlanetOne.Platform.SnapshotStore.Save(controller.ActiveSavePath,fixture);
            Require(controller.LoadGame(),"Loaded isolated colony");
            controller.SetSimulationPaused(true);controller.SetView(1);controller.CloseContextPanel();
            var game=controller.Simulation;var planet=game.FindPlanet(1);
            var grid=GeodesicGrid.ForPlacement(planet);double radius=PlanetGrid.SurfaceRadius(planet);
            var gate=planet.Buildings.Find(b=>b.Kind==BuildingKind.Gate && b.Built && !b.Destroyed);
            var headquarters=planet.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters && b.Built && !b.Destroyed);
            var tanks=planet.Units.FindAll(u=>!u.Destroyed && u.OwnerId==planet.OwnerId && u.Kind==UnitKind.Tank);
            Require(gate!=null && headquarters!=null && tanks.Count==5 && planet.Shipments.Count==0,"Five original tanks and an idle depot in the fortified colony");
            var g=SurfaceSite.Position(gate.X,gate.Y,gate.Site);var h=SurfaceSite.Position(headquarters.X,headquarters.Y,headquarters.Site);
            GlobeDirection Normal(SimPoint q)=>PlanetGeography.Direction(planet,q.X,q.Y/HexGrid.RowHeight);
            var entrance=Normal(g);var center=Normal(h);var target=PlanetGrid.SurfaceLerp(planet,g,h,.6);
            controller.SetSurfaceFocus(new Vector3((float)target.X,0,(float)target.Y));controller.SetColonyZoom(4);
            yield return null;yield return null;
            var reserved=new Dictionary<long,int>();
            double Order(int field)
            {
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var orders=game.PlanGroupMove(planet,planet.OwnerId,tanks.ConvertAll(u=>u.Id),field);
                reserved.Clear();
                foreach(var command in orders)
                {
                    command.Id=game.NextCommandId();
                    if(!game.Enqueue(command))throw new InvalidOperationException("Rejected formation order");
                    reserved.Add(command.ActorId,command.GroundField.Value);
                }
                timer.Stop();
                Require(new HashSet<int>(reserved.Values).Count==5,"Five distinct assigned fields");
                return timer.Elapsed.TotalMilliseconds;
            }
            double inwardCommand=Order(grid.Nearest(Normal(target)));
            int recruits=0;
            foreach(var building in planet.Buildings)
                if(building.Built && !building.Destroyed && (building.Kind==BuildingKind.Barracks || building.Kind==BuildingKind.VehicleFactory))
                    for(int i=0;i<2;i++)
                    {
                        var kind=building.Kind==BuildingKind.Barracks?UnitKind.Infantry:UnitKind.Tank;
                        if(game.Enqueue(new SimCommand{Id=game.NextCommandId(),PlanetId=planet.Id,IssuerId=planet.OwnerId,
                            Kind=CommandKind.RecruitUnit,TargetId=building.Id,IntValue=(int)kind}))recruits++;
                    }
            Require(recruits==4,"Four recruitment orders placed with regular material costs");
            var delivered=new HashSet<long>();var couriers=new HashSet<long>();var crossed=new HashSet<long>();
            var previous=new Dictionary<long,GlobeDirection>();
            var cargoPositions=new Dictionary<long,GlobeDirection>();
            foreach(var tank in tanks)previous.Add(tank.Id,Normal(GameSimulation.GroundUnitPosition(tank)));
            var walls=GameSimulation.CourierFootprints(planet);var frames=new List<double>();
            int inward=0,outward=0,departure=0,peak=0,quiet=0,tick=0;double outwardCommand=0;
            game.Metrics=new SimulationMetrics();
            for(tick=1;tick<=2200;tick++)
            {
                double frameStart=Time.realtimeSinceStartupAsDouble;
                controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);
                foreach(var trip in planet.Shipments)
                {
                    couriers.Add(trip.CourierId);
                    var now=Normal(GameSimulation.CourierDisplayPosition(trip));
                    if(cargoPositions.TryGetValue(trip.Id,out var before) &&
                        (!walls.Clear(before,now,GameSimulation.GroundCourierRadius(trip)-.001,berth:GameSimulation.CourierDestination(trip)) ||
                        radius*Math.Sqrt(now.SquaredDistance(before))>Definitions.CourierSpeed*Definitions.TickSeconds*1.03))
                        throw new InvalidOperationException("Courier crossed a structure or jumped at tick "+tick);
                    cargoPositions[trip.Id]=now;
                    if(trip.Phase==ShipmentPhase.Unloading)delivered.Add(trip.Id);
                }
                if(outward==0)peak=Math.Max(peak,planet.Shipments.Count);
                bool settled=true;
                foreach(var tank in tanks)
                {
                    var now=Normal(GameSimulation.GroundUnitPosition(tank));var before=previous[tank.Id];
                    if(!walls.Clear(before,now,GameSimulation.GroundUnitRadius(tank.Kind)-.001))
                        throw new InvalidOperationException("Tank crossed a solid structure at tick "+tick);
                    if(departure==0 && before.SquaredDistance(now)>1e-14)departure=tick;
                    if(radius*Math.Sqrt(now.SquaredDistance(entrance))<.42)crossed.Add(tank.Id);
                    settled &= tank.Order==UnitOrder.Hold && tank.Traffic?.Yielding!=true &&
                        radius*Math.Sqrt(now.SquaredDistance(grid.Center(reserved[tank.Id])))<.001;
                    previous[tank.Id]=now;
                }
                if(settled && inward==0)
                {
                    Require(crossed.Count==5,"All five hulls passed through the gate into the colony");
                    inward=tick;crossed.Clear();
                    yield return Capture("mixed-traffic-inside.png");
                    double x=3*center.X-2*entrance.X,y=3*center.Y-2*entrance.Y,z=3*center.Z-2*entrance.Z;
                    double length=Math.Sqrt(x*x+y*y+z*z);
                    outwardCommand=Order(grid.Nearest(new GlobeDirection(x/length,y/length,z/length)));
                }
                else if(settled && inward>0 && outward==0)
                {
                    Require(crossed.Count==5,"All five hulls passed through the gate on their outward journey");
                    outward=tick;
                }
                quiet=outward>0 && planet.Shipments.Count==0 && delivered.Count>=14?quiet+1:0;
                if(quiet>=20)break;
                yield return null;
                if(tick!=inward)frames.Add((Time.realtimeSinceStartupAsDouble-frameStart)*1000);
            }
            SaveCodec.Validate(game.State);
            Require(departure>0 && departure<=10 && inward>0 && outward>0 && quiet>=20 &&
                couriers.Count>=2 && peak>=2,"Group arrives in both directions and concurrent freight clears before the tick limit");
            File.WriteAllText(Path.Combine(outputDirectory,"traffic-stages.csv"),game.Metrics.Csv());
            double tickP95=SimulationMetrics.Percentile(game.Metrics.TickMilliseconds,.95),frameP95=SimulationMetrics.Percentile(frames,.95);
            Require(tickP95<=20 && frameP95<=33.3,string.Format(CultureInfo.InvariantCulture,
                "Mixed traffic: first motion {0}, interior {1}, exterior {2}, finished {3} ticks. {4} unloads, {5} couriers, peak {6}. Orders {7:F2}/{8:F2} ms. Tick p95 {9:F2} ms, frame p95 {10:F2} ms.",
                departure,inward,outward,tick,delivered.Count,couriers.Count,peak,inwardCommand,outwardCommand,
                tickP95,frameP95));
            // A paid squad can still be waiting for the first squad to clear the barracks exit.
            var squad=planet.Units.Find(u=>u.OwnerId==planet.OwnerId && u.Kind==UnitKind.Infantry && !u.Destroyed);
            Require(squad!=null,"First trained squad deployed");
            foreach(var command in game.PlanGroupMove(planet,planet.OwnerId,new[]{squad.Id},grid.Nearest(Normal(target))))
            {command.Id=game.NextCommandId();game.Enqueue(command);}
            bool Deployed()=>planet.Units.FindAll(u=>!u.Destroyed && u.OwnerId==planet.OwnerId && u.Kind==UnitKind.Tank).Count==7 &&
                planet.Units.FindAll(u=>!u.Destroyed && u.OwnerId==planet.OwnerId && u.Kind==UnitKind.Infantry).Count==2;
            for(int i=0;i<200 && !Deployed();i++)
            {controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);yield return null;}
            Require(Deployed(),"Two paid tanks and two squads reached the surface after clearing the barracks exit");
            SaveCodec.Validate(game.State);
        }

        private IEnumerator RunSavedTankGateChecks()
        {
            var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"-referenceSave");
            Require(arg>=0 && arg+1<args.Length,"Reference save supplied for the tank route");
            PlanetOne.Platform.SnapshotStore.Save(controller.ActiveSavePath,PlanetOne.Platform.SnapshotStore.Load(args[arg+1]));
            Require(controller.LoadGame(),"Loaded isolated tank save");controller.SetView(1);controller.SetSimulationPaused(true);
            var game=controller.Simulation;var planet=game.FindPlanet(1);var grid=GeodesicGrid.ForPlacement(planet);
            var tank=planet.Units.Find(u=>u.Order==UnitOrder.Move && u.Kind==UnitKind.Tank && u.GroundField.HasValue);
            Require(tank!=null,"The reference has a tank with an outstanding destination");
            int assigned=tank.GroundField.Value;double radius=PlanetGrid.SurfaceRadius(planet);
            GlobeDirection Position(UnitState u){var q=GameSimulation.GroundUnitPosition(u);return PlanetGeography.Direction(planet,q.X,q.Y/HexGrid.RowHeight);}
            void Step(){controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);}
            int ticks=0;
            var travelling=planet.Units.FindAll(u=>u.OwnerId==tank.OwnerId && !u.Destroyed && u.Kind==UnitKind.Tank &&
                u.Order==UnitOrder.Move && u.GroundField.HasValue);
            if(travelling.Count>1)
            {
                var starts=new Dictionary<long,GlobeDirection>();var previousPositions=new Dictionary<long,GlobeDirection>();
                var destinations=new Dictionary<long,int>();var started=new HashSet<long>();
                var walls=GameSimulation.CourierFootprints(planet);
                foreach(var u in travelling){starts[u.Id]=previousPositions[u.Id]=Position(u);destinations[u.Id]=u.GroundField.Value;}
                for(ticks=1;ticks<=1500;ticks++)
                {
                    Step();
                    foreach(var u in travelling)
                    {
                        var n=Position(u);
                        if(!walls.Clear(previousPositions[u.Id],n,GameSimulation.GroundUnitRadius(u.Kind)-.001))
                            throw new InvalidOperationException("Tank crossed a solid structure: "+u.Id);
                        if(radius*Math.Sqrt(n.SquaredDistance(starts[u.Id]))>.00001 && started.Add(u.Id))
                            Require(ticks<=10,"Tank "+u.Id+" started its saved long-distance order at tick "+ticks);
                        previousPositions[u.Id]=n;
                    }
                    if(travelling.TrueForAll(u=>u.Order==UnitOrder.Hold))break;
                    if(ticks%8==0)yield return null;
                }
                Require(started.Count==travelling.Count && travelling.TrueForAll(u=>u.Order==UnitOrder.Hold &&
                    radius*Math.Sqrt(Position(u).SquaredDistance(grid.Center(destinations[u.Id])))<.001),
                    "All tanks reached their saved destination fields by tick "+ticks);
                yield break;
            }
            while(ticks<300 && tank.Order==UnitOrder.Move){Step();ticks++;yield return null;}
            Require(tank.Order==UnitOrder.Hold && radius*Math.Sqrt(Position(tank).SquaredDistance(grid.Center(assigned)))<.001,
                "Saved tank "+tank.Id+" reached its original field "+assigned+" in "+ticks+" ticks");
            var gate=planet.Buildings.Find(b=>b.Kind==BuildingKind.Gate && b.Built && !b.Destroyed);
            var center=planet.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            Require(gate!=null && center!=null,"The colony has a gate and headquarters");
            var g=SurfaceSite.Position(gate.X,gate.Y,gate.Site);var h=SurfaceSite.Position(center.X,center.Y,center.Site);
            var point=PlanetGrid.SurfaceLerp(planet,g,h,.6);int field=grid.Nearest(PlanetGeography.Direction(planet,point.X,point.Y/HexGrid.RowHeight));
            var entrance=PlanetGeography.Direction(planet,g.X,g.Y/HexGrid.RowHeight);
            var tanks=planet.Units.FindAll(u=>!u.Destroyed && u.OwnerId==planet.OwnerId && u.Kind==UnitKind.Tank);
            for(int i=0;i<tanks.Count;i++)Require(controller.SelectUnit(tanks[i].Id,i>0),"Select tank for the inward group order");
            controller.CloseContextPanel();controller.SetSurfaceFocus(new Vector3((float)point.X,0,(float)point.Y));controller.SetColonyZoom(4);
            yield return null;yield return null;
            var click=controller.FieldScreenPoint(grid.Center(field));
            int pending=game.State.PendingCommands.Count;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            bool accepted=controller.IssueDefaultOrderAtScreen(click);timer.Stop();
            Require(accepted && game.State.PendingCommands.Count==pending+tanks.Count,"One interior click reserves a field for each tank");
            Debug.Log("Interior group click for "+tanks.Count+" tanks: "+timer.Elapsed.TotalMilliseconds.ToString("F2",CultureInfo.InvariantCulture)+" ms");
            var crossed=new HashSet<long>();var previous=new Dictionary<long,GlobeDirection>();var departed=new HashSet<long>();
            foreach(var u in tanks)previous[u.Id]=Position(u);
            var obstacles=GameSimulation.CourierFootprints(planet);
            // A personal save may begin much farther from the gate than the original
            // short fixture. Include the actual approach at the tank's driving speed.
            int inwardLimit=600;
            foreach(var u in tanks)
            {
                double Arc(GlobeDirection a,GlobeDirection b)=>2*radius*Math.Asin(Math.Min(1,Math.Sqrt(a.SquaredDistance(b))*.5));
                double distance=Arc(Position(u),entrance)+Arc(entrance,grid.Center(field));
                inwardLimit=Math.Max(inwardLimit,300+(int)Math.Ceiling(distance/(Definitions.GroundSpeed(u)*Definitions.TickSeconds)));
            }
            for(ticks=0;ticks<inwardLimit;ticks++)
            {
                Step();yield return null;
                foreach(var u in tanks)
                {
                    var n=Position(u);
                    if(previous[u.Id].SquaredDistance(n)>1e-14 && departed.Add(u.Id))
                        Debug.Log("Interior order starts tank "+u.Id+" on tick "+(ticks+1));
                    if(!obstacles.Clear(previous[u.Id],n,GameSimulation.GroundUnitRadius(u.Kind)-.001))
                        throw new InvalidOperationException("Tank "+u.Id+" intersected a solid structure");
                    previous[u.Id]=n;
                    if(radius*Math.Sqrt(n.SquaredDistance(entrance))<.42)crossed.Add(u.Id);
                }
                if(tanks.TrueForAll(u=>u.Order==UnitOrder.Hold && u.Traffic?.Yielding!=true))break;
            }
            Require(crossed.Count==tanks.Count && tanks.TrueForAll(u=>u.GroundField.HasValue && u.Order==UnitOrder.Hold &&
                radius*Math.Sqrt(Position(u).SquaredDistance(grid.Center(u.GroundField.Value)))<.001),
                "All "+tanks.Count+" tanks crossed the gate and reached their assigned interior field");
            yield return Capture("tanks-inside-wall.png");

            // Reflect the gate across headquarters and go one headquarters-to-gate
            // distance farther. The direct path to this exterior field hits the far wall.
            var headquarters=PlanetGeography.Direction(planet,h.X,h.Y/HexGrid.RowHeight);
            double dx=3*headquarters.X-2*entrance.X,dy=3*headquarters.Y-2*entrance.Y,dz=3*headquarters.Z-2*entrance.Z;
            double length=Math.Sqrt(dx*dx+dy*dy+dz*dz);
            int outside=grid.Nearest(new GlobeDirection(dx/length,dy/length,dz/length));
            Require(tanks.TrueForAll(u=>!obstacles.Clear(Position(u),grid.Center(outside),GameSimulation.GroundUnitRadius(u.Kind))),
                "The opposite exterior destination is behind a solid wall");
            controller.CloseContextPanel();
            var focus=PlanetGeography.SurfacePoint(planet,grid.Center(outside));controller.SetSurfaceFocus(new Vector3((float)focus.X,0,(float)focus.Y));
            yield return null;yield return null;
            pending=game.State.PendingCommands.Count;
            Require(controller.IssueDefaultOrderAtScreen(controller.FieldScreenPoint(grid.Center(outside))),
                "Exterior field click orders the selected group to leave the enclosure");
            var slots=new Dictionary<long,int>();
            for(int i=pending;i<game.State.PendingCommands.Count;i++)
            {
                var command=game.State.PendingCommands[i];
                if(command.Kind==CommandKind.MoveUnit && command.GroundField.HasValue)slots.Add(command.ActorId,command.GroundField.Value);
            }
            Require(slots.Count==tanks.Count && new HashSet<int>(slots.Values).Count==tanks.Count && slots.ContainsValue(outside),
                "Outbound click reserves five distinct fields around the exterior destination");
            crossed.Clear();departed.Clear();
            for(ticks=1;ticks<=600;ticks++)
            {
                Step();yield return null;
                foreach(var u in tanks)
                {
                    var now=Position(u);var prior=previous[u.Id];
                    if(!obstacles.Clear(prior,now,GameSimulation.GroundUnitRadius(u.Kind)-.001))
                        throw new InvalidOperationException("Outbound tank "+u.Id+" crossed a wall or gate post");
                    if(prior.SquaredDistance(now)>1e-14 && departed.Add(u.Id))
                        Require(now.SquaredDistance(entrance)<prior.SquaredDistance(entrance),
                            "Tank "+u.Id+" approaches the gate on its first outbound step (tick "+ticks+")");
                    if(radius*Math.Sqrt(now.SquaredDistance(entrance))<.42)crossed.Add(u.Id);
                    previous[u.Id]=now;
                }
                if(tanks.TrueForAll(u=>u.Order==UnitOrder.Hold && u.Traffic?.Yielding!=true))break;
            }
            Require(crossed.Count==tanks.Count && departed.Count==tanks.Count && ticks<=600 && tanks.TrueForAll(u=>
                u.GroundField==slots[u.Id] && radius*Math.Sqrt(Position(u).SquaredDistance(grid.Center(slots[u.Id])))<.001),
                "All "+tanks.Count+" tanks passed the gate and reached their assigned exterior fields by tick "+ticks);
        }

        private IEnumerator CheckCourierBetweenTicks(PlanetState planet,ShipmentState trip)
        {
            var game=controller.Simulation;
            // Keep the real-time clock from advancing twice while the player renders
            // each observation. Advance through the normal unpaused simulation clock.
            controller.SetMenuVisible(true);
            controller.SetSimulationPaused(false);
            int movingTicks=0;
            try
            {
                double rate=controller.GameplaySecondsPerRealSecond;
                double radius=PlanetGrid.SurfaceRadius(planet);
                for(int tick=0;tick<4;tick++)
                {
                    var from=GameSimulation.CourierDisplayPosition(trip);
                    game.Advance((Definitions.TickSeconds-game.State.Accumulator)/rate,Definitions.MaximumSurfaceGameSpeed);
                    var to=GameSimulation.CourierDisplayPosition(trip);
                    var source=PlanetGeography.Direction(planet,from.X,from.Y/HexGrid.RowHeight);
                    var target=PlanetGeography.Direction(planet,to.X,to.Y/HexGrid.RowHeight);
                    bool moving=radius*Math.Sqrt(source.SquaredDistance(target))>.02;
                    if(moving)movingTicks++;
                    for(int frame=0;frame<4;frame++)
                    {
                        if(frame>0)game.Advance(Definitions.TickSeconds/(4*rate),Definitions.MaximumSurfaceGameSpeed);
                        yield return null;
                        if(!moving)continue;
                        var expected=PlanetGrid.SurfaceLerp(planet,from,to,frame*.25);
                        var normal=PlanetGeography.Direction(planet,expected.X,expected.Y/HexGrid.RowHeight);
                        var model=controller.ShipmentModel(trip.Id).position;
                        var actual=PlanetGeography.Direction(planet,model.x,model.z/HexGrid.RowHeight);
                        double error=radius*Math.Sqrt(actual.SquaredDistance(normal));
                        Require(error<.002,"Moving freight follows the rendered quarter-tick "+frame+" at tick "+game.State.Tick+
                            " (position error "+error.ToString("F4",CultureInfo.InvariantCulture)+")");
                    }
                }
            }
            finally{controller.SetSimulationPaused(true);controller.SetMenuVisible(false);}
            Require(movingTicks>=3,"Continuous freight movement verified across successive tick boundaries");
        }

        private IEnumerator RunGatePreviewChecks(PlanetState planet)
        {
            var game=controller.Simulation;
            var gate=planet.Buildings.Find(b=>b.Kind==BuildingKind.Gate && b.Built);
            Require(gate!=null,"The finished reference colony has a gate");
            var gateView=controller.ConstructionView(gate.Id);
            Require(gateView!=null && gateView.Find("Laternenmast")==null && gateView.Find("Hoflaterne")==null,
                "The saved gate has no freestanding lamp in the passage");
            controller.SetSurfaceFocus(gateView.position);controller.SetColonyZoom(3);
            yield return Capture("saved-gate-clear-passage.png");

            var grid=GeodesicGrid.ForPlacement(planet);
            GlobeDirection Direction(BuildingState b)
            {
                var q=SurfaceSite.Position(b.X,b.Y,b.Site);
                return PlanetGeography.Direction(planet,q.X,q.Y/HexGrid.RowHeight);
            }
            var home=Direction(planet.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters));
            var anchors=planet.Buildings.FindAll(b=>b.Built && !b.Destroyed && b.Kind!=BuildingKind.Wall && b.Kind!=BuildingKind.Gate);
            anchors.Sort((a,b)=>Direction(b).SquaredDistance(home).CompareTo(Direction(a).SquaredDistance(home)));
            var seen=new HashSet<int>();SurfaceSite site=null;GridCell cell=default;
            double maxPreviewMs=0;
            bool Preview(GridCell c,SurfaceSite s)
            {
                var timer=System.Diagnostics.Stopwatch.StartNew();
                bool valid=controller.PreviewConstructionAtCell(BuildingKind.SolarPlant,c.X,c.Y,s);
                maxPreviewMs=Math.Max(maxPreviewMs,timer.Elapsed.TotalMilliseconds);
                return valid;
            }
            foreach(var anchor in anchors)
            {
                int field=grid.Nearest(Direction(anchor));
                for(int d=0;d<grid.Degree(field);d++)
                {
                    int next=grid.Neighbor(field,d);if(!seen.Add(next))continue;
                    var candidate=SurfaceSite.Snap(planet,grid.Center(next),0,out cell);
                    if(!Preview(cell,candidate))continue;
                    gate.Kind=BuildingKind.Wall;
                    bool sealedField;
                    try{sealedField=!Preview(cell,candidate) &&
                        controller.PlacementPreviewReason.Contains("Kein befahrbarer Weg");}
                    finally{gate.Kind=BuildingKind.Gate;}
                    if(sealedField){site=candidate;break;}
                }
                if(site!=null)break;
            }
            Require(site!=null,"Found an exterior field accessible only through the gate");
            var position=SurfaceSite.Position(cell.X,cell.Y,site);
            controller.SetSurfaceFocus(new Vector3((float)position.X,0,(float)position.Y));yield return null;
            Require(Preview(cell,site) && controller.PlacementModelPreviewValid,"Reopening the gate immediately restores the green exterior preview");
            Debug.Log("Exterior field preview maximum including model updates: "+maxPreviewMs.ToString("F1",CultureInfo.InvariantCulture)+" ms");
            yield return Capture("exterior-site-preview.png");
            controller.EndConstructionPreview();long firstId=game.State.NextEntityId;
            Require(controller.RequestConstruction(planet.Id,BuildingKind.SolarPlant,cell.X,cell.Y,site),"Submitted the exterior building order");
            controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);yield return null;
            var building=planet.Buildings.Find(b=>b.Id>=firstId && b.Kind==BuildingKind.SolarPlant && b.X==cell.X && b.Y==cell.Y);
            Require(building!=null,"The exterior preview agrees with authoritative placement");
            long tick=game.State.Tick;
            var watched=new HashSet<long>();var completed=new HashSet<long>();
            var returning=new HashSet<long>();var crossed=new HashSet<long>();var builders=new HashSet<long>();
            var previous=new Dictionary<long,GlobeDirection>();
            var gateCenter=Direction(gate);double radius=PlanetGrid.SurfaceRadius(planet);
            int sweeps=0,unloadingSamples=0;bool checkedFrames=false;
            while(game.State.Tick-tick<3600)
            {
                controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);
                yield return null;
                foreach(var trip in planet.Shipments)
                {
                    if(trip.TargetId==building.Id)
                    {
                        watched.Add(trip.Id);
                        if(GameSimulation.IsConstructionVehicle(trip))builders.Add(trip.Id);
                    }
                    if(watched.Contains(trip.Id) && (trip.Phase==ShipmentPhase.Returning ||
                        trip.Phase==ShipmentPhase.BuilderReturning))returning.Add(trip.Id);
                }
                var walls=GameSimulation.CourierFootprints(planet);
                foreach(long id in watched)
                {
                    var model=controller.ShipmentModel(id);
                    if(model==null){completed.Add(id);continue;}
                    var pos=model.position;
                    var point=PlanetGeography.Direction(planet,pos.x,pos.z/HexGrid.RowHeight);
                    if(previous.TryGetValue(id,out var before))
                    {
                        var size=model.GetComponent<VehicleModelSize>();
                        if(!walls.Clear(before,point,.235,size.EnteringGarage?size.ArrivalGarage:0))
                            throw new InvalidOperationException("Vehicle "+id+" intersects a building or fortification at tick "+game.State.Tick);
                        var trip=planet.Shipments.Find(t=>t.Id==id);
                        var crate=model.GetComponentInChildren<CargoTransferPose>(true);
                        if(trip!=null && trip.Phase==ShipmentPhase.Unloading && trip.PhaseProgress>0 && trip.Amount>0)
                        {
                            var dock=GameSimulation.CourierPathPosition(trip,trip.Path.Count-1,0);
                            var normal=PlanetGeography.Direction(planet,dock.X,dock.Y/HexGrid.RowHeight);
                            Require(radius*Math.Sqrt(point.SquaredDistance(normal))<.02 && radius*Math.Sqrt(before.SquaredDistance(point))<.003 &&
                                crate!=null && crate.Progress>0,"Cargo leaves a stationary vehicle at its assigned service berth");
                            unloadingSamples++;
                        }
                        sweeps++;
                    }
                    previous[id]=point;
                    if(returning.Contains(id) && radius*Math.Sqrt(point.SquaredDistance(gateCenter))<.42)crossed.Add(id);
                }
                if(!checkedFrames)
                {
                    var moving=planet.Shipments.Find(t=>t.TargetId==building.Id && t.Phase==ShipmentPhase.InTransit &&
                        GameSimulation.UsesEdgeBerths(t) && t.DistanceTravelled>0 && t.DistanceTravelled<GameSimulation.ShipmentArrivalDistance(t)*.5);
                    if(moving!=null)
                    {
                        var frames=CheckCourierBetweenTicks(planet,moving);while(frames.MoveNext())yield return frames.Current;
                        checkedFrames=true;previous.Clear();
                    }
                }
                if(building.Built && watched.Count>0 && completed.Count==watched.Count)break;
            }
            Require(checkedFrames && building.Built && unloadingSamples>0 && sweeps>0 && crossed.Overlaps(builders) && !crossed.IsSubsetOf(builders) &&
                completed.SetEquals(watched),
                "Freight returns through the open gate and reaches its garage. Built="+building.Built+
                ", returned through gate="+crossed.Count+", retired="+completed.Count+"/"+watched.Count+", sweeps="+sweeps);
            Debug.Log("Rendered exterior freight and builder: "+sweeps+" clear sweeps, "+unloadingSamples+" stationary unloading samples, "+crossed.Count+" returns through gate.");
            yield return Capture("exterior-site-completed.png");
        }

        private IEnumerator RunGroundModelRadiusChecks()
        {
            var exits=RunProductionDoorChecks();while(exits.MoveNext())yield return exits.Current;
            var activity=RunModelActivityChecks();while(activity.MoveNext())yield return activity.Current;
            controller.StartPlanetEnvironmentFixture();controller.SetSimulationPaused(true);
            var report=new List<string>();
            foreach(int planetId in new[]{1,7})
            {
                controller.SetView(planetId);controller.CloseContextPanel();yield return null;yield return null;
                bool gas=PlanetEnvironment.Airborne(controller.Simulation.FindPlanet(planetId));
                var models=new List<Transform>();var names=new List<string>();
                foreach(UnitKind kind in Enum.GetValues(typeof(UnitKind)))
                {
                    int i=models.Count;models.Add(controller.CreateVehicleGeometryProbe(kind,0,16+(i%4)*3,12+(i/4)*3));names.Add(kind.ToString());
                }
                for(int type=1;type<=2;type++)
                {int i=models.Count;models.Add(controller.CreateVehicleGeometryProbe(UnitKind.Engineer,type,16+(i%4)*3,12+(i/4)*3));names.Add(type==1?"Kurier":"Baufahrzeug");}
                for(int i=0;i<models.Count;i++)
                {
                    var model=models[i];var size=model.GetComponent<VehicleModelSize>();
                    float yawRadius=ModelYawRadius(model,true),envelope=PrototypeController.ModelMotionRadius(model,true,!gas);
                    Require(size!=null && yawRadius>0 && envelope<=size.VisualRadius+.00001f,"Real "+(gas?"gas":"land")+" model including moving parts fits its visual envelope: "+names[i]);
                    if(!gas && (names[i]=="Infantry" || names[i]=="AntiTank"))
                        Require(size.PreferredScale==.5f && size.VisualRadius==(names[i]=="Infantry"?.18f:.19f),"Foot soldier is displayed at half size: "+names[i]);
                    if(!gas&&(names[i]=="Kurier"||names[i]=="Baufahrzeug"))
                        Require(envelope<GameSimulation.RoadLaneOffset&&size.VisualRadius>.2f,
                            "Restored full-size model leaves space for opposing traffic: "+names[i]);
                    report.Add((gas?"Gas":"Land")+" / "+names[i]+": scale "+size.PreferredScale.ToString("F5",CultureInfo.InvariantCulture)+" -> "+size.AppliedScale.ToString("F5",CultureInfo.InvariantCulture)+
                        "; envelope "+size.BeforeRadius.ToString("F5",CultureInfo.InvariantCulture)+" -> "+envelope.ToString("F5",CultureInfo.InvariantCulture)+"; yaw="+yawRadius.ToString("F5",CultureInfo.InvariantCulture)+"; visual="+size.VisualRadius.ToString("F5",CultureInfo.InvariantCulture));
                    var turret=model.Find("Turret");var crane=model.Find("Kranarm");Quaternion craneRest=crane==null?Quaternion.identity:crane.localRotation;
                    for(int heading=0;heading<4;heading++)
                    {
                        model.rotation=Quaternion.Euler(gas?0:37,heading*90+19,gas?0:23);
                        if(turret!=null)turret.localRotation=Quaternion.Euler(0,heading*90+31,0);
                        if(crane!=null)crane.localRotation=Quaternion.AngleAxis(heading%2==0?22:-22,Vector3.up)*craneRest;
                        Require(ActualHorizontalMeshRadius(model)<=size.VisualRadius+.0001f,"Rotated/tilted actual mesh remains within visual footprint: "+names[i]+" / "+heading+" / "+gas);
                    }
                    model.rotation=Quaternion.Euler(0,180,0);if(turret!=null)turret.localRotation=Quaternion.identity;if(crane!=null)crane.localRotation=craneRest;
                }
                controller.SetSurfaceFocus(new Vector3(20.5f,0,13.5f*(float)HexGrid.RowHeight));controller.SetOrbitCamera(0,65);Camera.main.orthographicSize=5;
                yield return null;yield return Capture(gas?"ground-traffic-models-gas.png":"ground-traffic-models-land.png");
                Require(captureFailure==null,captureFailure??"All six unit types plus courier and builder rendered at physical scale");
                if(!gas)
                {
                    var forward=controller.CreateVehicleGeometryProbe(UnitKind.Engineer,1,12,6);
                    var reverse=controller.CreateVehicleGeometryProbe(UnitKind.Engineer,1,12,6);
                    models.Add(forward);models.Add(reverse);
                    forward.position+=new Vector3(0,.02f,(float)GameSimulation.RoadLaneOffset);
                    reverse.position+=new Vector3(0,.02f,-(float)GameSimulation.RoadLaneOffset);
                    forward.rotation=Quaternion.Euler(0,90,0);reverse.rotation=Quaternion.Euler(0,-90,0);
                    Require(Vector3.Distance(forward.position,reverse.position)>ActualHorizontalMeshRadius(forward)+ActualHorizontalMeshRadius(reverse),
                        "Opposing full-size courier meshes fit side by side in the supply corridor");
                    controller.SetSurfaceFocus(new Vector3(12,0,6*(float)HexGrid.RowHeight));controller.SetOrbitCamera(0,75);
                    yield return null;
                    // Synchronous world render: the normal camera update would reset a
                    // temporary inspection zoom before an asynchronous screenshot.
                    Camera.main.orthographicSize=.8f;
                    controller.CaptureWorld(Path.Combine(outputDirectory,"supply-corridor-passing-models.png"));
                    Require(ScreenshotExists(Path.Combine(outputDirectory,"supply-corridor-passing-models.png")),"Full-size couriers captured without a permanent road surface");
                }
                foreach(var model in models)Destroy(model.gameObject);yield return null;
            }
            File.WriteAllLines(Path.Combine(outputDirectory,"ground-traffic-model-radii.txt"),report.ToArray());
        }

        private IEnumerator RunProductionDoorChecks()
        {
            controller.StartMilitaryFixture();controller.SetSimulationPaused(true);controller.CloseContextPanel();
            var sim=controller.Simulation;var planet=sim.FindPlanet(1);
            var tank=planet.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Tank);
            PlaceDirectOrderUnit(tank,19,16);tank.Health-=30;
            var sites=new BuildingState[2];var shutters=new RollingDoor[2];
            var closed=new float[2];var launched=new long[2];var crossing=new bool[2];
            for(int i=0;i<2;i++)
            {
                var kind=i==0?BuildingKind.Barracks:BuildingKind.VehicleFactory;
                var site=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Built=true,Kind=kind,
                    X=16+i*3,Y=18,Health=Definitions.BuildingHealth(kind),Priority=2};
                planet.Buildings.Add(site);sites[i]=site;
            }
            controller.SetSurfaceFocus(new Vector3(18,0,18*(float)HexGrid.RowHeight));
            yield return null;yield return null;
            foreach(var unit in planet.Units)unit.Ammunition=0;
            var surface=controller.UnitView(tank.Id).parent;
            for(int i=0;i<2;i++)
            {
                var site=sites[i];
                shutters[i]=Array.Find(surface.GetComponentsInChildren<RollingDoor>(),d=>d.name=="Hallentor" &&
                    Mathf.Abs(d.transform.position.x-site.X)<.45f && Mathf.Abs(d.transform.position.z-site.Y*(float)HexGrid.RowHeight)<.45f);
                Require(shutters[i]!=null,"Production portal exists on "+site.Kind);
                closed[i]=shutters[i].transform.localScale.y;
                // Paid fixtures run through the normal final production tick and exit reservation.
                var kind=i==0?UnitKind.Infantry:UnitKind.MobileWorkshop;
                site.RecruitKind=(int)kind;site.RecruitPaid=true;site.RecruitProgress=Definitions.Get(kind).Seconds;
            }
            controller.SetSimulationSpeed(2);controller.SetSimulationPaused(false);
            float deadline=Time.realtimeSinceStartup+RealTimeForSimulation(7);
            while(Time.realtimeSinceStartup<deadline)
            {
                yield return null;
                for(int i=0;i<2;i++)
                {
                    var site=sites[i];var unit=planet.Units.Find(u=>u.DepartureBuilding==site.Id);
                    if(unit==null || controller.UnitView(unit.Id)==null)continue;
                    launched[i]=unit.Id;
                    float dx=controller.UnitView(unit.Id).position.x-site.X;
                    if(dx>.12f && dx<.72f && shutters[i].transform.localScale.y<closed[i]*.25f)crossing[i]=true;
                }
                if(crossing[0] && crossing[1] && shutters[0].transform.localScale.y>closed[0]*.97f &&
                    shutters[1].transform.localScale.y>closed[1]*.97f)break;
            }
            for(int i=0;i<2;i++)Require(crossing[i] && shutters[i].transform.localScale.y>closed[i]*.97f,
                "Paid "+sites[i].Kind+" unit crossed its open portal before closure: "+sites[i].Status);
            controller.SetSimulationPaused(true);controller.SelectUnit(launched[1]);controller.CloseContextPanel();
            controller.SetSurfaceFocus(controller.UnitView(tank.Id).position);yield return null;
            Vector2 point=controller.UnitSelectionScreenRect(tank.Id,false).center;
            Require(controller.PointerActionAtScreen(point)==WorldPointerAction.Repair && controller.IssueDefaultOrderAtScreen(point),
                "Mobile workshop right-click repairs the damaged tank");
            sites[1].Health-=10;
            var buildingPoint=controller.SurfaceScreenPoint(sites[1].X,sites[1].Y);
            Require(controller.PointerActionAtScreen(buildingPoint)==WorldPointerAction.Repair && controller.IssueDefaultOrderAtScreen(buildingPoint),
                "Damaged factory offers a direct building repair");
            controller.SelectUnit(launched[0],true);controller.CloseContextPanel();
            Require(controller.PointerActionAtScreen(point)==WorldPointerAction.Move,"Mixed selection keeps the movement pointer");
        }

        private IEnumerator RunModelActivityChecks()
        {
            controller.StartMilitaryFixture();controller.SetSimulationPaused(true);controller.CloseContextPanel();
            var sim=controller.Simulation;var planet=sim.FindPlanet(1);
            foreach(var u in planet.Units)u.Ammunition=0;
            foreach(var b in planet.Buildings)b.Ammunition=0;
            var foot=planet.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Infantry);
            var gate=planet.Buildings.Find(b=>b.Kind==BuildingKind.Gate && b.X==11);
            var depot=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.Warehouse,X=16,Y=16,Built=true};
            var destination=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.Warehouse,X=20,Y=16,Built=true};
            planet.Buildings.Add(depot);planet.Buildings.Add(destination);
            foot.X=gate.X;foot.Y=gate.Y;foot.GoalX=gate.X;foot.GoalY=gate.Y;
            yield return null;yield return null;
            var infantry=controller.UnitView(foot.Id);
            var terrain=infantry.parent.Find("Durchgehendes Relief").GetComponent<MeshCollider>();
            var tank=controller.UnitView(planet.Units.Find(u=>u.OwnerId==1 && u.Kind==UnitKind.Tank).Id);
            float worstGap=0;
            foreach(int side in new[]{-1,1})foreach(int end in new[]{-1,1})
            {
                var sole=tank.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(tank.TransformPoint(new Vector3(side*.25f,.031f,end*.25f)));
                Vector3 up=sole.normalized;
                Require(terrain.Raycast(new Ray(sole+up*2,-up),out var hit,4),"Track contact lies above rendered terrain");
                worstGap=Mathf.Max(worstGap,Vector3.Distance(hit.point,sole));
            }
            Require(worstGap<.018f && Vector3.Angle(tank.up,Vector3.up)>.1f,"Both track axles follow the terrain mesh slope within 0.018 world units");
            controller.SetOrbitCamera(-35,29);controller.SetSurfaceFocus(tank.position);Camera.main.orthographicSize=.8f;
            controller.CaptureWorld(Path.Combine(outputDirectory,"tank-track-ground-contact.png"));
            var gateView=Array.Find(infantry.parent.GetComponentsInChildren<RollingDoor>(),d=>d.name=="Torschranke" && Vector3.Distance(d.transform.position,infantry.position)<1);
            float closed=gateView.transform.localScale.y;
            var flag=infantry.parent.GetComponentInChildren<ColonyFlag>().GetComponent<MeshFilter>().sharedMesh;
            var flagStart=flag.vertices;
            controller.SetSimulationSpeed(2);controller.SetSimulationPaused(false);
            yield return new WaitForSecondsRealtime(RealTimeForSimulation(.35));
            Require(gateView.transform.localScale.y<closed*.15f,"Gate retracts for a permitted unit occupying its passage");
            var transverse=gateView.transform.parent.forward;
            controller.SetOrbitCamera(Mathf.Atan2(transverse.x,transverse.z)*Mathf.Rad2Deg-30,42);
            controller.SetSurfaceFocus(infantry.position);Camera.main.orthographicSize=.86f;
            controller.CaptureWorld(Path.Combine(outputDirectory,"gate-infantry-passage.png"));
            var flagEnd=flag.vertices;
            Require(flagStart[0]==flagEnd[0] && (flagStart[flagStart.Length-1]-flagEnd[flagEnd.Length-1]).magnitude>.0001f,"Flag ripples at its free edge while its mast edge stays pinned");
            var rig=infantry.GetComponent<InfantryStride>();
            sim.Enqueue(new SimCommand{Id=sim.NextCommandId(),IssuerId=1,PlanetId=1,ActorId=foot.Id,Kind=CommandKind.MoveUnit,X=14,Y=6});
            float until=Time.realtimeSinceStartup+RealTimeForSimulation(4);bool gait=false;
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;
                if(!gait && Quaternion.Angle(rig.Hips[0].localRotation,rig.Hips[1].localRotation)>12 &&
                    Quaternion.Angle(rig.Knees[0].localRotation,Quaternion.identity)>5)
                {
                    gait=true;controller.SetSurfaceFocus(infantry.position);Camera.main.orthographicSize=.7f;
                    controller.CaptureWorld(Path.Combine(outputDirectory,"infantry-stride.png"));
                }
                if(gait && gateView.transform.localScale.y>closed*.97f)break;
            }
            Require(gait,"Walking infantry alternates hips and flexes the knee during a move order");
            Require(gateView.transform.localScale.y>closed*.97f,"Gate closes again after the unit passes");
            // An empty courier returning after unloading still needs both loading bays.
            var courier=new ShipmentState{Id=sim.State.NextEntityId++,SourceId=destination.Id,TargetId=depot.Id,
                Phase=ShipmentPhase.Returning,Traffic=new GroundTrafficState{Docked=true}};
            for(int x=16;x<=20;x++)courier.Path.Add(new GridCell(x,16));
            planet.Shipments.Add(courier);
            var doors=infantry.parent.GetComponentsInChildren<RollingDoor>();
            var leaving=Array.Find(doors,d=>Mathf.Abs(d.transform.position.x-16)<.36f && Mathf.Abs(d.transform.position.z-16*(float)HexGrid.RowHeight)<.5f);
            var arriving=Array.Find(doors,d=>Mathf.Abs(d.transform.position.x-20)<.36f && Mathf.Abs(d.transform.position.z-16*(float)HexGrid.RowHeight)<.5f);
            float shutter=leaving.transform.localScale.y;bool departed=false,arrived=false;
            until=Time.realtimeSinceStartup+RealTimeForSimulation(4);
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;
                departed|=leaving.transform.localScale.y<shutter*.5f;arrived|=arriving.transform.localScale.y<shutter*.5f;
                if(departed && arrived && !planet.Shipments.Contains(courier) && arriving.transform.localScale.y>shutter*.98f)break;
            }
            Require(departed && arrived && leaving.transform.localScale.y>shutter*.98f && arriving.transform.localScale.y>shutter*.98f,
                "Departure and arrival open the depot shutters and both close after the courier clears them");
            controller.SetSimulationPaused(true);
        }
        private static float ActualHorizontalMeshRadius(Transform root)
        {
            float radius=0;
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>())if(filter.sharedMesh!=null)
                foreach(var vertex in filter.sharedMesh.vertices)
                {var delta=filter.transform.TransformPoint(vertex)-root.position;radius=Mathf.Max(radius,new Vector2(delta.x,delta.z).magnitude);}
            return radius;
        }
    }
}
