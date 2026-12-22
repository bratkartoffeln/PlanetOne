using System;
using System.Collections;
using System.IO;
using PlanetOne.Core;
using PlanetOne.Platform;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunMoonColonizationChecks()
        {
            var args=Environment.GetCommandLineArgs();
            int reference=Array.IndexOf(args,"-referenceSave");
            if(reference>=0)
            {
                SnapshotStore.Save(controller.ActiveSavePath,SnapshotStore.Load(args[reference+1]));
                Require(controller.LoadGame(),"Loaded isolated copy of the solar-system save");
            }
            else controller.StartSolarTestMap();
            controller.SetSimulationPaused(true);controller.SetMenuVisible(false);controller.SetView(0);
            var game=controller.Simulation;
            var moon=game.State.Planets.Find(p=>p.SolarCatalogueId==301);
            Require(moon!=null && moon.ParentId==1 && moon.OwnerId==0,"Earth's Moon is uncolonized");
            var ship=game.State.Ships.Find(s=>s.OwnerId==1 && s.Kind==ShipKind.ColonyShip &&
                !s.Destroyed && !s.Consumed && game.AtPlanetDock(s,moon.Id));
            if(reference<0)
            {
                var definition=Definitions.Ships[(int)ShipKind.ColonyShip];
                var orbit=game.GetOrbitPosition(moon.Id);
                ship=new ShipState{Id=game.State.NextEntityId++,OwnerId=1,Kind=ShipKind.ColonyShip,
                    X=orbit.X,Y=orbit.Y,Altitude=.20,TargetPlanetId=moon.Id,Order=ShipOrder.Guard,
                    Crew=definition.Crew,Cargo=(int[])definition.ColonyCargo.Clone(),
                    Health=Definitions.SpaceWeapons[(int)ShipKind.ColonyShip].Health};
                game.State.Ships.Add(ship);
                controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);
            }
            Require(ship!=null && game.ValidateColonization(ship,moon)==null,
                "A fully equipped colony ship is ready beside the actual Earth Moon");
            controller.SetSpaceFocus(controller.CelestialView(moon.Id).position);
            Require(controller.SelectShip(ship.Id),"Select the arrived colony ship");
            yield return null;
            Require(controller.OpenSelectionCommandMenu(controller.WorldViewport.center) &&
                controller.CommandMenuLabels[0]=="Kolonie gründen","Colony ship exposes founding as its primary action");
            controller.CloseCommandMenu();
            Require(controller.SelectPlanet(moon.Id),"Select Earth's Moon directly, clearing the ship selection");
            yield return null;
            yield return Capture("moon-colonize-direct.png");
            Require(captureFailure==null,captureFailure??"Direct Moon action captured");
            Require(controller.OpenSelectionCommandMenu(controller.WorldViewport.center) &&
                controller.CommandMenuLabels[0]=="Kolonie gründen","Earth Moon exposes founding without a selected ship");
            int count=game.State.PendingCommands.Count;
            ship.Crew--;
            Require(!controller.InvokeContextCommand("colonize") && game.State.PendingCommands.Count==count,
                "Founding remains disabled when the crew is incomplete");
            ship.Crew++;
            Require(controller.InvokeContextCommand("colonize"),"Moon action submits the actual founding order");
            var command=game.State.PendingCommands[game.State.PendingCommands.Count-1];
            Require(command.Kind==CommandKind.Colonize && command.ActorId==ship.Id && command.PlanetId==moon.Id,
                "The automatically selected colony ship and Earth Moon are pinned in the command");
            controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);
            Require(ship.Consumed && moon.OwnerId==1 && moon.Population==12 && moon.Buildings.Count==1 &&
                moon.Buildings[0].Kind==BuildingKind.Headquarters,"Earth Moon was colonized through the visible button");
            controller.SelectPlanet(moon.Id);
            yield return null;
            yield return Capture("moon-colony-founded.png");
        }
    }
}
