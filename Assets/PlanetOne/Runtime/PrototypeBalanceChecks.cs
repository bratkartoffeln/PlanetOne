using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using PlanetOne.Core;
using PlanetOne.Platform;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunBalanceChecks()
        {
            var args=Environment.GetCommandLineArgs();
            int saveIndex=Array.IndexOf(args,"-referenceSave");
            if(saveIndex>=0)
            {
                File.Copy(args[saveIndex+1],controller.ActiveSavePath,true);
                Require(controller.LoadGame(),"Orbit check loaded an isolated copy of the supplied save");
            }
            else controller.StartInvasionFixture();
            controller.SetSimulationPaused(true);
            controller.SetMenuVisible(false);
            controller.SetView(0);
            controller.CloseContextPanel();
            yield return null;
            var game=controller.Simulation;
            int player=game.State.PlayerFactionId;
            LineRenderer orbit=null;
            double largest=0;
            foreach(var world in game.State.Planets)
            {
                if(game.IsPlanetKnown(player,world.Id))continue;
                var line=GameObject.Find("Umlaufbahn "+world.Name).GetComponent<LineRenderer>();
                bool visible=world.ParentId<=0 || game.IsPlanetKnown(player,world.ParentId);
                Require(line.enabled==visible && line.sharedMaterial.shader.name=="PlanetOne/UnexploredOrbit" &&
                    !controller.CelestialView(world.Id).gameObject.activeInHierarchy && !controller.SelectPlanet(world.Id),
                    world.Name+": unknown body hidden and unselectable, charted orbit "+visible);
                if(visible && world.OrbitRadius>largest){largest=world.OrbitRadius;orbit=line;}
            }
            Require(orbit!=null,"Test system includes a charted orbit around an undiscovered body");
            var withOrbit=CaptureSkyFrame("orbit-visible");
            orbit.enabled=false;
            var withoutOrbit=CaptureSkyFrame("orbit-hidden-control");
            orbit.enabled=true;
            var lit=withOrbit.GetPixels32();
            var dark=withoutOrbit.GetPixels32();
            int changed=0;
            for(int i=0;i<lit.Length;i++)
                if(lit[i].g-dark[i].g>8)changed++;
            Destroy(withOrbit);Destroy(withoutOrbit);
            Require(changed>100,"Undiscovered orbit contributes "+changed+" visibly brighter pixels");
            yield return Capture("unexplored-orbits.png");

            var campaign=RunCampaignChecks();
            while(campaign.MoveNext())yield return campaign.Current;
            string slots=Path.Combine(outputDirectory,"balance");
            string checkpoints=Path.Combine(slots,"reference");
            controller.ConfigureSessionTestPath(slots,true);
            Require(controller.RequestNewSession(0,"8026"),"F05 starts from the normal new-game menu");
            string initial=SaveCodec.ToJson(controller.Simulation.State);
            // Fast-forward a private copy of the exact new-game state. Both opponents run normally.
            // Keeping it off the render thread also keeps the UI responsive during the long campaign.
            var play=Task.Run(()=>
            {
                ReferenceTests.PlaySolo(new GameSimulation(SaveCodec.FromJson(initial)),checkpoints);
                ReferenceTests.CooperativeVictory();
            });
            while(!play.IsCompleted)yield return null;
            play.GetAwaiter().GetResult();
            foreach(string route in new[]{"solo","coalition"})
            {
                var result=ShowBalanceResult(slots,checkpoints,route);
                while(result.MoveNext())yield return result.Current;
            }
            Require(captureFailure==null,captureFailure??"Campaign, orbits and victory screens captured");
        }

        private IEnumerator ShowBalanceResult(string directory,string checkpoints,string route)
        {
            bool coalition=route=="coalition";
            var state=SnapshotStore.Load(Path.Combine(checkpoints,coalition?"cooperative-victory.json":"victory.json"));
            Require(state.Winners.Count==(coalition?2:1) && state.Winners.Contains(1) &&
                (!coalition || state.Winners.Contains(3)) && state.GateProjects.Exists(project=>project.Complete),
                route+" completed the gate at tick "+state.Tick);
            string slot=coalition?"slot-2":"slot-1";
            new SaveSlots(directory).Save(slot,state);
            Require(controller.LoadSessionSlot(slot) && controller.Simulation.State.Tick==state.Tick,route+" winning session survives save/load");
            controller.SetSimulationPaused(true);
            controller.SetMenuVisible(false);
            controller.OpenDiplomacySection(4);
            yield return null;
            Require(controller.ScenarioOutcomeText.Contains("Koloniekonsortium") &&
                (!coalition || controller.ScenarioOutcomeText.Contains("Helios-Verbund")),route+" result names the winning factions");
            var moon=controller.Simulation.FindPlanet(3);
            var orbit=GameObject.Find("Umlaufbahn "+moon.Name).GetComponent<LineRenderer>();
            Require(controller.CelestialView(moon.Id).gameObject.activeInHierarchy && orbit.enabled &&
                orbit.sharedMaterial.shader.name!="PlanetOne/UnexploredOrbit","Scouted and colonized moon has its normal orbit and visible body");
            yield return Capture("balance-"+route+"-victory.png");
        }
    }
}
