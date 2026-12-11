using System;
using System.Globalization;
using System.IO;
using PlanetOne.Core;
using PlanetOne.Platform;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private CampaignProgress campaign;
        private GameState reportedMission;
        private bool campaignCatalogue;
        private MissionId chosenMission=MissionId.FirstHarvest;
        private string progressError;
        private float retryProgressAt;
        private GameState MissionState => simulation.HomeSystem.State;

        internal bool RequestMission(MissionId id)
        {
            if (!campaign.CanStart(id))
            { sessionError="Schließe zuerst „Erste Ernte“ ab."; return false; }
            var definition=MissionDefinition.Get(id);
            Action start=()=>
            {
                var next=GameSimulation.CreateMission(id,14000+(int)id);
                if(id==MissionId.FirstHarvest)selectedPlanetId=1;
                ReplaceSession(next,0); priorSession=null; reportedMission=null;
                ShowSessionPage(SessionPage.Guide);
            };
            if (hasSession && MissionState.MissionResult==MissionResult.Active)
                ConfirmSessionAction("„"+definition.Name+"“ beginnen?","Die laufende Partie wird ersetzt. Gespeicherte Spielstände und freigeschaltete Missionen bleiben erhalten.",start);
            else start();
            return true;
        }

        private void UpdateMission()
        {
            if (!hasSession || MissionState.Mission==MissionId.None) return;
            var state=MissionState;
            if (Time.unscaledTime>=retryProgressAt)
            {
                try { campaign.Observe(state); progressError=null; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                { progressError="Kampagnenfortschritt konnte nicht gespeichert werden. "+e.Message; retryProgressAt=Time.unscaledTime+3; }
            }
            if (state.MissionResult==MissionResult.Active || reportedMission==state) return;
            reportedMission=state;
            ShowSessionPage(SessionPage.Guide);
        }

        private string MissionStatus()
        {
            var state=MissionState;
            var definition=MissionDefinition.Get(state.Mission);
            var time=TimeSpan.FromSeconds(Math.Ceiling(simulation.MissionTicksLeft*Definitions.TickSeconds));
            return definition.Objective+"   "+Math.Min(simulation.MissionProgress,definition.Target)+" / "+definition.Target+
                "   ·   "+time.ToString(@"m\:ss",CultureInfo.InvariantCulture)+" übrig";
        }

        internal void ShowCampaignCatalogue()
        { campaignCatalogue=true; ShowSessionPage(SessionPage.NewGame); }

        private void DrawCampaignCatalogue()
        {
            foreach (MissionId id in new[]{MissionId.FirstHarvest,MissionId.VesperConvoy,MissionId.LostFreighter,MissionId.ReliefConvoy})
            {
                var def=MissionDefinition.Get(id);
                string prefix=MissionDefinition.Standalone(id)?"Sonderszenario":id==MissionId.FirstHarvest?"Kapitel 1":"Kapitel 2";
                string status=!campaign.CanStart(id)?" · Gesperrt":!MissionDefinition.Standalone(id) && campaign.Completed>=(int)id?" · Abgeschlossen":"";
                if (SessionButton(prefix+" · "+def.Name+status,id==MissionId.FirstHarvest?HudIcon.Build:HudIcon.Fleet,chosenMission==id))
                    chosenMission=id;
            }
            GUILayout.Space(12);
            BeginSessionCard();
            var selected=MissionDefinition.Get(chosenMission);
            SessionHeading(selected.Name,HudIcon.Info);
            GUILayout.Label(selected.Briefing,bodyStyle);
            GUILayout.Label(selected.Objective+" · Zielmenge "+selected.Target+" · "+selected.Minutes+" Minuten Spielzeit",smallStyle);
            if (campaign.CanStart(chosenMission))
            { if (SessionButton("Mission beginnen",HudIcon.Play,true)) RequestMission(chosenMission); }
            else GUILayout.Label("Wird durch den Sieg in „Erste Ernte“ freigeschaltet.",smallStyle);
            EndSessionCard();
        }

        private void DrawMissionBriefing()
        {
            var state=MissionState;
            var definition=MissionDefinition.Get(state.Mission);
            bool won=state.MissionResult==MissionResult.Won, active=state.MissionResult==MissionResult.Active;
            SessionHeading(definition.Name,HudIcon.Planet);
            GUILayout.Space(12); BeginSessionCard();
            GUILayout.Label(active?"Missionsauftrag":won?"Mission erfüllt":"Missionszeit abgelaufen",headingStyle);
            if(active)GUILayout.Label(state.Mission==MissionId.FirstHarvest && simulation.FindPlanet(1).Solar==null?
                "Baue eine Hydroponik in der Startkolonie und erzeuge zwölf Nahrung.":definition.Briefing,bodyStyle);
            GUILayout.Space(10); GUILayout.Label(MissionStatus(),headingStyle);
            if (progressError!=null) GUILayout.Label(progressError,bodyStyle);
            if(state.Mission==MissionId.ReliefConvoy && active)DrawReliefBriefing(state);
            else if (active && SessionButton(state.Mission==MissionId.FirstHarvest?"Zum Baukatalog · "+simulation.FindPlanet(1).Name:
                state.Mission==MissionId.VesperConvoy?"Zur Sprungverbindung":"Zur Wrackbergung",HudIcon.Play,true))
            {
                CloseSessionMenu();
                if (state.Mission==MissionId.FirstHarvest) { SetView(1); OpenPresentationSection(1); }
                else if (state.Mission==MissionId.VesperConvoy)
                { jumpResource=(int)ResourceKind.Crystals; jumpAmount=definition.Target.ToString(); OpenJumpConnection(); }
                else { SetView(0); OpenSalvagePanel(); }
            }
            if (won && state.Mission==MissionId.FirstHarvest && campaign.CanStart(MissionId.VesperConvoy) &&
                SessionButton("Weiter zu Kapitel 2 · Konvoi nach Vesper",HudIcon.Fleet,true)) RequestMission(MissionId.VesperConvoy);
            if (won && state.Mission==MissionId.VesperConvoy) GUILayout.Label("Beide Kapitel der Kampagne sind abgeschlossen.",bodyStyle);
            if (SessionButton("Mission neu starten",HudIcon.Back)) RequestMission(state.Mission);
            if (SessionButton("Zur Missionsauswahl",HudIcon.Menu)) ShowCampaignCatalogue();
            EndSessionCard();
        }

        private void DrawReliefBriefing(GameState state)
        {
            int parts=(int)ResourceKind.Parts;
            var home=simulation.FindPlanet(1);
            var outpost=simulation.FindPlanet(GameSimulation.ReliefOutpostId);
            var source=home.Buildings.Find(b=>b.Kind==BuildingKind.Spaceport && b.Built && !b.Destroyed && !b.Deconstructing);
            var receiver=outpost.Buildings.Find(b=>b.Kind==BuildingKind.Spaceport && b.Id!=state.ReliefPortSiteId && b.Built && !b.Destroyed && !b.Deconstructing);
            var site=simulation.FindBuilding(state.ReliefPortSiteId);
            GUILayout.Label("Bauteile · Aster frei: "+(source==null?0:Math.Max(0,source.Inventory[parts]-source.ReservedOutgoing[parts]-source.Supply.ExportReserve[parts]))+
                " · Nereid am Hafen: "+(receiver?.Inventory[parts]??0)+" · Verlust im All: "+state.SpaceLostTotals[parts],smallStyle);
            if(site!=null)
                GUILayout.Label(site.ConstructionStarted?site.Status:
                    "Baustelle · "+site.Inventory[parts]+" / "+GameSimulation.ReliefParts+" Bauteile · "+site.ReservedIncoming[parts]+" unterwegs am Boden",smallStyle);
            else GUILayout.Label("Die Zielbaustelle wurde entfernt. Starte die Mission neu.",smallStyle);
            var carrier=simulation.State.Ships.Find(s=>s.OwnerId==PlayerFactionId && s.Kind==ShipKind.Freighter && !s.Destroyed && !s.Consumed);
            var escort=simulation.State.Ships.Find(s=>s.OwnerId==PlayerFactionId && s.Kind==ShipKind.EscortFrigate && !s.Destroyed && s.Ammunition>0);
            GUILayout.BeginHorizontal();
            if(SessionButton(carrier==null?"Ersatzfrachter bauen":"Zum Frachttransport",HudIcon.Fleet,true))
                OpenReliefTransport();
            if(carrier!=null && escort!=null && SessionButton("Fregatte als Eskorte zuweisen",HudIcon.Fleet))
            {
                RequestSpaceOrder(CommandKind.EscortShip,escort.Id,carrier.Id);
                RequestSpaceOrder(CommandKind.SetFreightSafety,carrier.Id,value:(int)FreightSafety.WaitForEscort);
                OpenReliefTransport();
            }
            GUILayout.EndHorizontal();
        }

        internal void OpenReliefTransport()
        {
            CloseSessionMenu();SetView(0);
            var source=simulation.FindPlanet(1).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport && b.Built && !b.Destroyed && !b.Deconstructing);
            chosenPort=source?.Id??0;
            var carrier=simulation.State.Ships.Find(s=>s.OwnerId==PlayerFactionId && s.Kind==ShipKind.Freighter && !s.Destroyed && !s.Consumed);
            if(carrier==null){SetSpaceWorkspace(0,2);return;}
            SelectShip(carrier.Id);
            spaceTarget=GameSimulation.ReliefOutpostId;freightResource=(int)ResourceKind.Parts;
            freightAmount=GameSimulation.ReliefParts.ToString(CultureInfo.InvariantCulture);
            SetSpaceWorkspace(2,1);
        }
    }
}
