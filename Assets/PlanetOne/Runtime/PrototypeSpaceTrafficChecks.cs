using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunPatrolChecks()
        {
            controller.SetMenuVisible(false);controller.StartInvasionFixture();controller.SetSimulationPaused(true);controller.SetView(0);
            var game=controller.Simulation;
            var ship=game.State.Ships.Find(s=>s.OwnerId==1 && s.Kind==ShipKind.EscortFrigate);
            ship.X=80;ship.Y=80;ship.Altitude=0;ship.Order=ShipOrder.Hold;
            controller.SelectShip(ship.Id);controller.CloseContextPanel();
            controller.SetSpaceFocus(PrototypeController.SpacePosition(81,80));yield return null;
            Camera.main.orthographicSize=10;yield return null;
            var point=(Vector2)Camera.main.WorldToScreenPoint(PrototypeController.SpacePosition(79,83));
            Require(controller.BeginSpacePan(point,true) && controller.EndSpacePan(point) &&
                Array.Exists(controller.CommandMenuLabels,label=>label=="Bis hier patrouillieren"),"Ctrl-right-click offers a patrol to this point ("+string.Join(", ",controller.CommandMenuLabels)+")");
            yield return Capture("fleet-patrol-menu.png");
            Require(controller.InvokeContextCommand("patrol-here"),"Queue patrol through the location menu");
            void Step(){controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);}
            Step();Require(ship.Order==ShipOrder.Patrol && ship.GoalX==79 && ship.GoalY==83,"Patrol starts at the selected coordinates");
            controller.SetView(1);yield return null;
            for(int i=0;i<240 && !ship.PatrolReturning;i++)Step();
            Require(ship.PatrolReturning,"Ship changed direction during colony view");
            Require(controller.SaveGame() && controller.LoadGame(),"Patrol restored via player save and load");
            game=controller.Simulation;ship=game.State.Ships.Find(s=>s.Id==ship.Id);
            Require(ship!=null && ship.Order==ShipOrder.Patrol && ship.PatrolReturning && ship.Status=="Patrouille · zum Ausgangspunkt","Loaded return leg and matching ship status");
            controller.SetView(0);controller.SelectShip(ship.Id);controller.CloseContextPanel();
            controller.SetSpaceFocus(PrototypeController.SpacePosition(81,80));
            yield return null;Camera.main.orthographicSize=10;yield return null;yield return null;
            yield return Capture("fleet-patrol-return.png");
            Require(controller.VisibleOrderArrowCount==1,"Reselected patrol has an active return forecast after loading");
            controller.SetSpaceFocus(controller.ShipView(ship.Id).position);
            controller.ZoomSystem(80);
            yield return Capture("fleet-patrol-arrow-origin.png");
            controller.SetSpaceFocus(PrototypeController.SpacePosition(81,80));
            Camera.main.orthographicSize=10;
            Require(controller.OpenSelectionCommandMenu(point) && controller.InvokeContextCommand("stop-patrol"),"Stop patrol from the selected ship");
            Step();Require(ship.Order==ShipOrder.Hold,"Ship acknowledges the stop");
            Require(controller.OpenSelectionCommandMenu(point) && controller.InvokeContextCommand("patrol") && controller.IsShipMovePending,"Ship menu starts patrol target selection");
            point=Camera.main.WorldToScreenPoint(PrototypeController.SpacePosition(82,80));
            Require(controller.RequestShipMoveAtScreen(point),"Choose the patrol point in the system");
            Step();Require(ship.Order==ShipOrder.Patrol && ship.GoalX==82 && ship.GoalY==80,"Ship menu assigns the chosen patrol");
            yield return null;
            var feedback=Array.Find(controller.GetComponents<AudioSource>(),s=>s.clip!=null && s.clip.name=="FlightConfirm");
            Require(feedback!=null && feedback.clip.length<.2f && feedback.volume>0 && feedback.volume<=.16f,
                "Choosing a ship patrol target plays the short quiet confirmation");
            Require(Mathf.Abs(controller.ShipView(ship.Id).localScale.x-.075f)<.00001f,"In-world ship is ten percent of its former model scale");

            controller.StartMilitaryFixture();controller.SetView(1);controller.SetSimulationPaused(true);
            game=controller.Simulation;
            var infantry=game.FindPlanet(1).Units.Find(u=>u.Kind==UnitKind.Infantry && u.OwnerId==1);
            controller.SelectUnit(infantry.Id);controller.CloseContextPanel();yield return null;
            controller.SetSurfaceFocus(controller.UnitView(infantry.Id).position);yield return null;
            point=controller.SurfaceScreenPoint(8,2);
            Require(controller.OpenContextMenuAtScreen(point) && controller.InvokeContextCommand("patrol-here"),"Ground menu assigns a patrol to a selected infantry unit");
            Step();Require(infantry.Patrol!=null && infantry.GroundField.HasValue && infantry.InfantrySlot>0,
                "A single infantry patrol reserves a stand on the clicked placement field");
            int? goal=infantry.GroundField;
            controller.SetView(0);yield return null;
            for(int i=0;i<600 && infantry.GroundField==goal;i++)Step();
            Require(infantry.Patrol!=null && infantry.GroundField!=goal,"Ground patrol reverses during system view");
            controller.SetView(1);controller.SelectUnit(infantry.Id);controller.CloseContextPanel();yield return null;yield return null;
            Require(controller.VisibleOrderArrowCount==1,"Selected ground patrol shows its current destination");
            yield return Capture("ground-patrol-return.png");
            Require(controller.OpenSelectionCommandMenu(controller.WorldViewport.center) && controller.InvokeContextCommand("hold"),"Hold ends the ground patrol");
            Step();Require(infantry.Patrol==null && infantry.Order==UnitOrder.Hold,"Infantry holds its position");
        }

        private IEnumerator RunSpaceTrafficVisualChecks()
        {
            controller.StartInvasionFixture();controller.SetSimulationPaused(true);controller.SetView(0);controller.CloseContextPanel();
            var actual=controller.Simulation;
            foreach(var old in actual.State.Ships)actual.DestroyShip(old.Id);
            var runner=TrafficVisualShip(actual,ShipKind.Scout,29,30,40,30);
            yield return null;yield return null;
            var movingScout=controller.ShipView(runner.Id);
            var companion=TrafficVisualShip(actual,ShipKind.Freighter,31,30,31,30);
            var station=TrafficVisualShip(actual,ShipKind.OrbitalYard,30,30,30,30);
            station.Order=ShipOrder.Hold;station.TargetPlanetId=1;
            companion.Order=ShipOrder.Hold;
            controller.SetSpaceFocus(PrototypeController.SpacePosition(30,30));Camera.main.orthographicSize=6;
            yield return null;yield return null;
            var aBox=controller.UnitSelectionScreenRect(runner.Id,true);var bBox=controller.UnitSelectionScreenRect(companion.Id,true);
            var low=Vector2.Min(aBox.min,bBox.min)-Vector2.one*5;var high=Vector2.Max(aBox.max,bBox.max)+Vector2.one*5;
            ShipPointerEvent(EventType.MouseDown,high);ShipPointerEvent(EventType.MouseDrag,low);
            yield return Capture("space-selection-rectangle.png");
            ShipPointerEvent(EventType.MouseUp,low);
            Require(controller.SelectedShipCount==2,"Dragging backwards encloses two ships and excludes the stationary yard");
            controller.CloseContextPanel();
            Camera.main.orthographicSize=6;
            aBox=controller.UnitSelectionScreenRect(runner.Id,true);
            ShipPointerEvent(EventType.MouseDown,aBox.center);
            // The pressed ship has moved by the time the button is released.
            runner.Y+=.8;yield return null;yield return null;
            ShipPointerEvent(EventType.MouseUp,aBox.center);
            Require(controller.SelectedShipCount==1,"Click selects one rendered ship from the previous group");
            Require(controller.RenderedShipNameCount==0,"Ship labels start hidden");
            controller.HandleShortcut(KeyCode.F3);yield return null;yield return null;
            Require(controller.RenderedShipNameCount>=2,"F3 reveals the visible ship names");
            controller.HandleShortcut(KeyCode.F3);yield return null;yield return null;
            Require(controller.RenderedShipNameCount==0,"Second F3 hides ship names");
            actual.DestroyShip(companion.Id);controller.CloseContextPanel();
            Require(controller.RequestSpaceOrder(CommandKind.MoveShipPosition,runner.Id),
                "Selected ship accepts a flight towards the star");
            controller.SetSpaceFocus(Vector3.zero);Camera.main.orthographicSize=60;
            yield return Capture("space-flight-preview.png");
            Require(controller.VisibleOrderArrowCount==1,"Selected ship shows its predicted approach");
            // Resume the original trip for the existing engine and traffic checks.
            controller.RequestSpaceOrder(CommandKind.FlyShip,runner.Id,planet:1);
            var plume=movingScout.GetComponent<ShipExhaust>().Plume;
            controller.SetSimulationSpeed(10);
            controller.SetSimulationPaused(false);
            float deadline=Time.realtimeSinceStartup+RealTimeForSimulation(2);
            while(plume.particleCount<4 && Time.realtimeSinceStartup<deadline)yield return null;
            Require(plume.particleCount>=4,"Moving scout emits paired engine particles");
            controller.SetSimulationPaused(true);
            controller.SetSpaceFocus(movingScout.position);Camera.main.orthographicSize=1.25f;
            controller.CaptureWorld(Path.Combine(outputDirectory,"space-engine-plume.png"));
            actual.DestroyShip(runner.Id);
            var ships=new Dictionary<ShipKind,ShipState>();
            foreach(ShipKind kind in Enum.GetValues(typeof(ShipKind)))ships[kind]=InvasionFixture.AddShip(actual,1,1,kind);
            yield return null;yield return null;
            var radii=new Dictionary<ShipKind,float>();var report=new List<string>();
            foreach(var entry in ships)
            {
                var view=controller.ShipView(entry.Value.Id);float radius=ModelYawRadius(view,true);
                float allowed=(float)Definitions.ShipRadius(entry.Key)*PrototypeController.SpaceDistanceScale;
                radii[entry.Key]=radius;
                report.Add(entry.Key+": mesh yaw envelope="+radius.ToString("F5",System.Globalization.CultureInfo.InvariantCulture)+"; core world radius="+allowed.ToString("F5",System.Globalization.CultureInfo.InvariantCulture));
                Require(view.gameObject.activeInHierarchy && radius>0 && radius<=allowed+.00001f,"Rendered ship body including full turret sweep stays inside its physical radius: "+entry.Key);
            }
            File.WriteAllLines(Path.Combine(outputDirectory,"space-traffic-model-radii.txt"),report.ToArray());

            // Clone the actual rendered geometry into an isolated, labelled rendering fixture. Its positions
            // come exclusively from ordinary fixed ticks of a separate test simulation, never invented paths.
            var first=Instantiate(controller.ShipView(ships[ShipKind.Scout].Id).gameObject);first.name="Verkehrsprüfung · Aufklärer";
            var second=Instantiate(controller.ShipView(ships[ShipKind.TorpedoShip].Id).gameObject);second.name="Verkehrsprüfung · Torpedoschiff";
            first.transform.SetParent(null,true);second.transform.SetParent(null,true);
            foreach(var old in actual.State.Ships)actual.DestroyShip(old.Id);
            var simulation=GameSimulation.CreateDefault(1818);simulation.State.SpaceTestFixture=true;
            var a=TrafficVisualShip(simulation,ShipKind.Scout,29.2,30,34,30);
            var b=TrafficVisualShip(simulation,ShipKind.TorpedoShip,30.8,30,26,30);
            var motionA=first.GetComponent<MotionFacing>();var motionB=second.GetComponent<MotionFacing>();
            if(motionA==null)motionA=first.AddComponent<MotionFacing>();if(motionB==null)motionB=second.AddComponent<MotionFacing>();
            Vector3 startA=PrototypeController.SpacePosition(a.FlightPosition),startB=PrototypeController.SpacePosition(b.FlightPosition);
            motionA.MoveTick(startA,0,Vector3.up,simulation.State.Tick,1);motionB.MoveTick(startB,0,Vector3.up,simulation.State.Tick,1);
            controller.SetSpaceFocus(PrototypeController.SpacePosition(30,30));Camera.main.orthographicSize=4;
            bool separated=true,monotonic=true,exact=true;int middleFrames=0;
            for(int tick=0;tick<12;tick++)
            {
                startA=PrototypeController.SpacePosition(a.FlightPosition);startB=PrototypeController.SpacePosition(b.FlightPosition);
                simulation.Step();
                Vector3 targetA=PrototypeController.SpacePosition(a.FlightPosition),targetB=PrototypeController.SpacePosition(b.FlightPosition);
                Vector3 priorA=startA,priorB=startB;
                for(int sample=0;sample<=4;sample++)
                {
                    float alpha=sample/4f;
                    motionA.MoveTick(targetA,0,Vector3.up,simulation.State.Tick,alpha);
                    motionB.MoveTick(targetB,0,Vector3.up,simulation.State.Tick,alpha);
                    var turret=second.transform.Find("Turret");if(turret!=null)turret.localRotation=Quaternion.Euler(0,tick*53+sample*41,0);
                    Vector3 renderA=first.transform.position,renderB=second.transform.position;
                    exact&=Vector3.Distance(renderA,Vector3.Lerp(startA,targetA,alpha))<.0001f && Vector3.Distance(renderB,Vector3.Lerp(startB,targetB,alpha))<.0001f;
                    monotonic&=Vector3.Dot(renderA-priorA,targetA-startA)>=-.00001f && Vector3.Dot(renderB-priorB,targetB-startB)>=-.00001f;
                    separated&=Vector3.Distance(renderA,renderB)+.0001f>=radii[ShipKind.Scout]+radii[ShipKind.TorpedoShip];
                    if(sample>0 && sample<4 && Vector3.Distance(targetA,startA)>.001f)middleFrames++;
                    priorA=renderA;priorB=renderB;
                    yield return null;
                    if(tick==4 && sample==2){yield return Capture("space-traffic-swept-models.png");Require(captureFailure==null,captureFailure??"Actual ship geometry follows shared tick interpolation during counterflow");}
                }
            }
            Require(exact && monotonic && middleFrames>=12,"Actual MoveTick path renders several monotonic shared-alpha positions for real simulation ticks");
            Require(separated,"Rotating rendered ship envelopes remain separate throughout counterflow intermediate frames");
            Vector3 skipped=first.transform.position+Vector3.right*3;
            motionA.MoveTick(skipped,0,Vector3.up,simulation.State.Tick+3,.2f);
            Require(Vector3.Distance(first.transform.position,skipped)<.0001f,"Skipped movement ticks use the safe authoritative sample instead of cutting across unobserved segments");
            Destroy(first);Destroy(second);yield return null;
        }

        private void ShipPointerEvent(EventType type,Vector2 point)
        {
            controller.HandleSpaceEvents(new Event{type=type,button=0,mousePosition=new Vector2(point.x,Screen.height-point.y)});
        }

        private static ShipState TrafficVisualShip(GameSimulation simulation,ShipKind kind,double x,double y,int goalX,int goalY)
        {
            var d=Definitions.Ships[(int)kind];var w=Definitions.SpaceWeapons[(int)kind];
            var ship=new ShipState{Id=simulation.State.NextEntityId++,OwnerId=1,Kind=kind,X=x,Y=y,GoalX=goalX,GoalY=goalY,Order=ShipOrder.MovePosition,Crew=d.Crew,Health=w.Health,Ammunition=w.Ammo};
            simulation.State.Ships.Add(ship);return ship;
        }

        // Vertex projection bounds the real triangle surface. For an independently rotating turret,
        // pivot distance + vertex distance is a conservative envelope for every possible yaw angle.
        private static float ModelYawRadius(Transform root,bool includeTurretSweep)
        {
            return PrototypeController.ModelMotionRadius(root,includeTurretSweep,false);
        }
    }
}
