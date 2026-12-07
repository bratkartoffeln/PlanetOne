using System;
using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        // Presentation plane clears the large planet models; simulation coordinates remain unchanged.
        private const float ShipDisplayHeight = 2.3f;
        private readonly Dictionary<long, Transform> shipViews = new Dictionary<long, Transform>();
        private readonly HashSet<long> visibleShipIds=new HashSet<long>();
        private readonly List<long> selectedShips = new List<long>();
        private readonly Dictionary<int, List<long>> shipGroups = new Dictionary<int, List<long>>();
        private bool showingSpacePanel;
        private int spacePanelTab, spaceTarget = 3, freightResource = 2;
        private long chosenPort;
        private string freightAmount = "20", supplyMinimum = "8", supplyTarget = "24", supplyReserve = "12";
        private int supplyPriority = 1;
        private Vector2? shipSelectionStart;
        private Vector2 shipSelectionCurrent;
        private long pressedShip;
        private int supplyTask, selectedTechnology;
        private bool portPickerOpen;
        private long supplyEditPort;
        private int supplyEditResource=-1;
        private string supplyFormError;
        public int SpaceWorkspace { get { return spacePanelTab; } }
        public int SupplyWorkspace { get { return supplyTask; } }
        public void SetSpaceWorkspace(int section,int task=0)
        {
            if(section==0 && task==2){OpenPresentationSection(ShipbuildingSection);return;}
            ShowSpacePanel(section);
            if(section==0)fleetTask=Mathf.Clamp(task,0,4);
            if(section==2)supplyTask=Mathf.Clamp(task,0,1);
            if(section==3)invasionTask=Mathf.Clamp(task,0,2);
        }
        public int RenderedShipCount { get { int n=0; foreach(var t in shipViews.Values) if(t.gameObject.activeSelf) n++; return n; } }
        public void ShowSpacePanel(int tab) { CloseCommandMenu();contextOpen=true;panelOpen=true;showingDiplomacy=false;showingSpacePanel=true; spacePanelTab=Mathf.Clamp(tab,0,3);presentationSection=spacePanelTab==1?4:spacePanelTab==2?5:3; sidebarScroll=Vector2.zero; }
        public void StartSpaceFixture()
        {
            if (!simulation.State.MilitaryTestFixture && !simulation.State.SpaceTestFixture) priorSession = simulation;
            simulation=SpaceFixture.Create(); foodRates.Clear(); selectedShips.Clear(); shipGroups.Clear();
            BuildSpace(); SetView(0); showingSpacePanel=true; spacePanelTab=0; chosenPort=0; Notify(simulation.State.LastMessage);
        }
        public bool SelectShip(long id, bool additive=false)
        {
            var selected=simulation.State.Ships.Find(s=>s.Id==id && s.OwnerId==PlayerFactionId && !s.Destroyed && !s.Consumed);
            if(selected==null)return false;
            CloseCommandMenu();selectedAsteroidId=0;
            if(!additive) selectedShips.Clear(); if(!selectedShips.Contains(id)) selectedShips.Add(id);
            contextOpen=true;panelOpen=false;showingDiplomacy=false;showingSpacePanel=true;presentationSection=3;spacePanelTab=0;
            if(!additive && selected.Kind==ShipKind.OrbitalYard)OpenShipbuilding(true,id);
            if(!additive && selected.Kind==ShipKind.Salvager)OpenSalvagePanel();
            return true;
        }
        public bool RequestSpaceOrder(CommandKind kind, long actor=0, long target=0, int planet=1, int value=0, int amount=0, int minimum=0, int reserve=0, int priority=1, bool flag=false, long destination=0)
        { return SubmitIntent(new SimCommand {Kind=kind, ActorId=actor, DestinationId=destination, TargetId=target, PlanetId=planet, IntValue=value, Amount=amount, Minimum=minimum, Reserve=reserve, X=priority, BoolValue=flag}); }
        private void UpdateShipViews()
        {
            visibleShipIds.Clear();
            foreach(var ship in simulation.State.Ships)
            {
                Transform view;
                if(!simulation.IsShipVisible(PlayerFactionId,ship))continue;
                visibleShipIds.Add(ship.Id);
                if(!shipViews.TryGetValue(ship.Id,out view))
                {
                    view=new GameObject("Schiff "+ship.Id).transform;view.SetParent(spaceRoot,false);BuildShipModel(view,ship.Kind);
                    var exhaust=view.gameObject.AddComponent<ShipExhaust>();
                    exhaust.Plume=ModelParticles(view,"Düsenstrahl",56);
                    Part(view,"Fraktionsmarkierung",new Vector3(0,0.11f,0.35f),new Vector3(0.25f,0.02f,0.08f),DiplomaticColor(ship.OwnerId));
                    shipViews[ship.Id]=view;
                }
                view.gameObject.SetActive(true); UpdateMotionPose(view,SpacePosition(ship.X,ship.Y,ShipDisplayHeight),0);
                view.localScale=Vector3.one*(.75f*(float)Definitions.SpaceUnitScale);
                view.GetComponent<ShipExhaust>().Advance(view.position,openPlanetId==0?AnimationDelta:0);
            }
            foreach(var entry in shipViews)
                if(entry.Value.gameObject.activeSelf && !visibleShipIds.Contains(entry.Key))entry.Value.gameObject.SetActive(false);
            selectedShips.RemoveAll(id=>!simulation.State.Ships.Exists(s=>s.Id==id && !s.Destroyed && !s.Consumed));
        }
        internal int SelectedShipCount => selectedShips.Count;
        internal int RenderedShipNameCount {get;private set;}
        internal void HandleSpaceEvents(Event e)
        {
            if(openPlanetId!=0) return;
            var point=new Vector2(e.mousePosition.x,Screen.height-e.mousePosition.y);
            if(suppressShipSelectionUntilUp){if(e.type==EventType.MouseUp)suppressShipSelectionUntilUp=false;return;}
            if(spaceMoveTargetMode)return;
            if(e.type==EventType.KeyDown)
            {
                for(int i=1;i<=3;i++) if(e.keyCode==KeyCode.Alpha1+i-1)
                { if(e.control) shipGroups[i]=new List<long>(selectedShips); else if(shipGroups.ContainsKey(i)) { selectedShips.Clear(); foreach(long id in shipGroups[i]) SelectShip(id,true); } }
            }
            if(e.button!=0 || viewFlightActive)return;
            if(e.type==EventType.MouseDown && IsWorldPoint(point))
            {
                shipSelectionStart=shipSelectionCurrent=point;
                var hit=PickSpaceShip(point);pressedShip=hit.Owner==PlayerFactionId?hit.Id:0;
                e.Use();
            }
            else if(e.type==EventType.MouseDrag && shipSelectionStart.HasValue)
            {shipSelectionCurrent=point;e.Use();}
            else if(e.type==EventType.MouseUp && shipSelectionStart.HasValue)
            {FinishShipSelection(point,e.shift);e.Use();}
        }

        private Rect ShipMarquee(Vector2 end)
        {
            var start=shipSelectionStart.Value;
            return Rect.MinMaxRect(Mathf.Min(start.x,end.x),Mathf.Min(start.y,end.y),Mathf.Max(start.x,end.x),Mathf.Max(start.y,end.y));
        }
        private void DrawShipMarquee(float scale)
        {
            if(Vector2.Distance(shipSelectionStart.Value,shipSelectionCurrent)<6)return;
            var box=ShipMarquee(shipSelectionCurrent);
            var rect=new Rect(box.x/scale,(Screen.height-box.yMax)/scale,box.width/scale,box.height/scale);
            Fill(rect,new Color(.15f,.8f,.9f,.15f));
            Fill(new Rect(rect.x,rect.y,rect.width,1.5f),Cyan);
            Fill(new Rect(rect.x,rect.yMax-1.5f,rect.width,1.5f),Cyan);
            Fill(new Rect(rect.x,rect.y,1.5f,rect.height),Cyan);
            Fill(new Rect(rect.xMax-1.5f,rect.y,1.5f,rect.height),Cyan);
        }
        private void FinishShipSelection(Vector2 point,bool additive)
        {
            var start=shipSelectionStart.Value;var box=ShipMarquee(point);shipSelectionStart=null;
            if(Vector2.Distance(start,point)>=6)
            {
                if(!additive)selectedShips.Clear();
                foreach(var s in simulation.State.Ships)
                {
                    if(s.OwnerId!=PlayerFactionId || !visibleShipIds.Contains(s.Id))continue;
                    var bounds=UnitSelectionScreenRect(s.Id,true);
                    if(bounds.width>0 && bounds.Overlaps(box))SelectShip(s.Id,true);
                }
                return;
            }
            if(!IsWorldPoint(point))return;
            if(pressedShip!=0 && visibleShipIds.Contains(pressedShip) && SelectShip(pressedShip,additive))return;
            var hit=PickSpaceShip(point);
            if(hit.Id!=0 && hit.Owner==PlayerFactionId){SelectShip(hit.Id,additive);return;}
            if(PickWreck(point) || PickCargoDock(point))return;
            if(!additive)selectedShips.Clear();
            if(PickAsteroid(point))return;
            int chosen=0;float nearest=float.MaxValue;
            foreach(var pair in planetViews)
            {
                if(!simulation.IsPlanetKnown(PlayerFactionId,pair.Key))continue;
                var screen=sceneCamera.WorldToScreenPoint(pair.Value.position);
                float distance=Vector2.Distance(screen,point);
                if(screen.z>0 && distance<Mathf.Max(24,PlanetScreenRadius(pair.Key)+8) && distance<nearest){nearest=distance;chosen=pair.Key;}
            }
            if(chosen==0){SelectStarAtScreen(point);lastClickedPlanet=0;return;}
            SelectPlanet(chosen);
            if(lastClickedPlanet==chosen && Time.unscaledTime-lastPlanetClick<.35f)OpenSelectedPlanet();
            lastClickedPlanet=chosen;lastPlanetClick=Time.unscaledTime;
        }
        public bool IsShipMovePending {get{return spaceMoveTargetMode;}}
        private bool choosingPatrol;
        public void BeginShipMove(bool patrol=false)
        {
            if(openPlanetId!=0 || selectedShips.Count==0)return;
            spaceMoveTargetMode=true;choosingPatrol=patrol;shipSelectionStart=null;
        }
        public bool RequestShipMoveAtScreen(Vector2 screenPoint)
        {
            if(openPlanetId!=0 || selectedShips.Count==0 || !IsWorldPoint(screenPoint))return false;
            int target=0;float nearest=float.MaxValue;
            foreach(var p in simulation.State.Planets)
            {
                if(!simulation.IsPlanetKnown(PlayerFactionId,p.Id))continue;
                float distance=Vector2.Distance(sceneCamera.WorldToScreenPoint(planetViews[p.Id].position),screenPoint);
                if(distance<Mathf.Max(24,PlanetScreenRadius(p.Id)+8) && distance<nearest){target=p.Id;nearest=distance;}
            }
            bool accepted=false;
            bool patrol=spaceMoveTargetMode && choosingPatrol;
            if(target!=0 && !patrol)
            {
                spaceTarget=target;
                foreach(long id in selectedShips)accepted=RequestSpaceOrder(CommandKind.FlyShip,id,planet:target) || accepted;
            }
            else
            {
                Ray ray=sceneCamera.ScreenPointToRay(screenPoint);float distance;
                if(new Plane(Vector3.up,Vector3.up*ShipDisplayHeight).Raycast(ray,out distance))
                {
                    var point=ray.GetPoint(distance);
                    foreach(long id in selectedShips)accepted=SubmitIntent(new SimCommand {Kind=patrol?CommandKind.PatrolShip:CommandKind.MoveShipPosition,ActorId=id,PlanetId=1,X=Mathf.RoundToInt(point.x/SpaceDistanceScale),Y=Mathf.RoundToInt(point.z/SpaceDistanceScale)}) || accepted;
                }
            }
            if(accepted && spaceMoveTargetMode){spaceMoveTargetMode=false;suppressShipSelectionUntilUp=true;shipSelectionStart=null;}
            return accepted;
        }
        private void DrawShipLabels(float scale)
        {
            RenderedShipNameCount=0;
            if(showShipNames)foreach(var ship in simulation.State.Ships)
            {
                if(!simulation.IsShipVisible(PlayerFactionId,ship)) continue;
                if(!shipViews.TryGetValue(ship.Id,out var view) || !view.gameObject.activeInHierarchy)continue;
                var screen=sceneCamera.WorldToScreenPoint(view.position);
                if(!sceneCamera.pixelRect.Contains(screen)) continue;
                RenderedShipNameCount++;
                string name=Definitions.Ships[(int)ship.Kind].Name+" #"+ship.Id;
                Vector2 size=smallStyle.CalcSize(new GUIContent(name));
                var labelRect = new Rect(screen.x/scale-size.x*.5f-4,(Screen.height-screen.y)/scale-size.y-12,size.x+8,size.y+4);

                Fill(labelRect,new Color(0.015f,0.035f,0.05f,0.37f));
                GUI.Label(labelRect,name,smallStyle);
                if(selectedShips.Contains(ship.Id) && (ship.Order==ShipOrder.Fly || ship.Order==ShipOrder.Guard))
                    GUI.Label(new Rect(screen.x/scale-50,(Screen.height-screen.y)/scale+8,260,UiRowHeight(30)),"→ "+simulation.FindPlanet(ship.TargetPlanetId).Name,smallStyle);
                if(selectedShips.Contains(ship.Id) && ship.Order==ShipOrder.MovePosition)
                    GUI.Label(new Rect(screen.x/scale-50,(Screen.height-screen.y)/scale+8,260,UiRowHeight(30)),"→ "+ship.GoalX+" / "+ship.GoalY,smallStyle);
            }
            foreach(var sight in simulation.State.SpaceSightings)
            {
                if(sight.FactionId!=PlayerFactionId || sight.ShipId==0) continue;
                var current=simulation.State.Ships.Find(s=>s.Id==sight.ShipId);
                if(current!=null && simulation.IsShipVisible(PlayerFactionId,current)) continue;
                var screen=sceneCamera.WorldToScreenPoint(SpacePosition(sight.X,sight.Y,ShipDisplayHeight));
                if(sceneCamera.pixelRect.Contains(screen)) GUI.Label(new Rect(screen.x/scale,(Screen.height-screen.y)/scale,260,UiRowHeight(30)*2),"Letzte Sichtung #"+sight.ShipId+"\n"+FormatTime(sight.Tick*Definitions.TickSeconds),smallStyle);
            }
        }
        private void DrawSpacePanel()
        {
            int next=DrawWorkspaceTabs(spacePanelTab,new[]{"Flotte","Forschung","Versorgung","Raumkampf"});
            if(next!=spacePanelTab)ShowSpacePanel(next);
            GUILayout.Space(14);
            bool fixture=simulation.State.SpaceTestFixture;
            if(fixture && spacePanelTab!=1)
            {
                GUILayout.Label("PRÜFKARTE · separate Testsitzung",smallStyle);
                if(priorSession!=null && GUILayout.Button("Zur laufenden Kolonie zurück",buttonStyle)) { RestorePreviousSession(); return; }
            }
            if(spacePanelTab==0) DrawFleetPanel(); else if(spacePanelTab==1)
            {
                DrawResearchPanel();
                if(fixture && priorSession!=null && GUILayout.Button("Prüfkarte verlassen",buttonStyle))RestorePreviousSession();
            }
            else if(spacePanelTab==2) DrawSupplyPanel(); else DrawInvasionPanel();
        }
        private bool WorkspaceButton(string label,bool selected=false)
        {return GUILayout.Button(label,selected?selectedButtonStyle:buttonStyle,GUILayout.MinHeight(UiRowHeight(36)));}
        private void WorkspaceHeading(string title,string hint=null)
        {GUILayout.Space(10);GUILayout.Label(title,headingStyle);if(!string.IsNullOrEmpty(hint))GUILayout.Label(hint,smallStyle);GUILayout.Space(6);}
        private BuildingState ChoosePort(bool forShipbuilding=false)
        {
            var ports=new List<BuildingState>();
            foreach(var p in simulation.State.Planets) if(p.OwnerId==PlayerFactionId) foreach(var b in p.Buildings)
            {
                if(b.Kind==BuildingKind.Spaceport && b.Built && !b.Destroyed && !b.Deconstructing && GameSimulation.BuildingOwner(p,b)==PlayerFactionId)ports.Add(b);
            }
            BuildingState selected=ports.Find(b=>b.Id==chosenPort);
            if(selected==null && ports.Count>0){selected=ports.Find(b=>b.PlanetId==selectedPlanetId) ?? ports[0];chosenPort=selected.Id;}
            if(!forShipbuilding)WorkspaceHeading("RAUMHAFEN");
            if(selected==null) GUILayout.Label(AtmosphereSurface?"Eine Raumhafen-Plattform auf einer eigenen Gaswelt bauen.":"Auf einer eigenen Kolonie einen Raumhafen bauen.",mutedStyle);
            else
            {
                if(WorkspaceButton(simulation.FindPlanet(selected.PlanetId).Name+" · Hafen #"+selected.Id+(ports.Count>1?"  ▾":""),true) && ports.Count>1)portPickerOpen=!portPickerOpen;
                if(portPickerOpen && ports.Count>1)foreach(var port in ports)
                    if(WorkspaceButton(simulation.FindPlanet(port.PlanetId).Name+" · Hafen #"+port.Id,port.Id==chosenPort)){chosenPort=port.Id;selected=port;portPickerOpen=false;}
                if(!forShipbuilding){GUILayout.Label(selected.Status,smallStyle);GUILayout.Label("Verfügbar: "+GoodsText(selected.Inventory),smallStyle);}
            }
            return selected;
        }
        private void DrawFleetPanel()
        {
            if (simulation.OtherSystem!=null)
            {
                if (WorkspaceButton("Sprungverbindung · "+simulation.SystemName+" ↔ "+simulation.OtherSystem.SystemName,jumpPanelOpen))
                    jumpPanelOpen=!jumpPanelOpen;
                if (jumpPanelOpen) { DrawJumpConnection(); return; }
            }
            int next=DrawWorkspaceTabs(fleetTask,new[]{"Schiffe","Aufträge","Schiffbau","Abbau","Bergung"});
            if(next==2){OpenPresentationSection(ShipbuildingSection);return;}
            if(next!=fleetTask){fleetTask=next;sidebarScroll=Vector2.zero;}
            GUILayout.Space(12);
            if(fleetTask==4){DrawSalvagePanel();return;}
            if(fleetTask==3){miningPanel=true;DrawMiningPanel();return;}
            if(fleetTask==0)
            {
            WorkspaceHeading("EIGENE SCHIFFE","Schiff auswählen; Umschalt ergänzt die Auswahl.");
            bool any=false;
            foreach(var s in simulation.State.Ships)
            {
                if(s.OwnerId!=PlayerFactionId || s.Destroyed || s.Consumed) continue;
                any=true;
                if(WorkspaceButton(Definitions.Ships[(int)s.Kind].Name+" #"+s.Id,selectedShips.Contains(s.Id))) {SelectShip(s.Id,Event.current.shift);panelOpen=true;}
                if(selectedShips.Contains(s.Id)) { GUILayout.Label(s.Status,bodyStyle); GUILayout.Label("An Bord: "+GoodsText(s.Cargo),smallStyle);GUILayout.Space(6); }
            }
            if(!any)GUILayout.Label("Noch keine Schiffe. Unter Schiffbau einen eigenen Raumhafen wählen.",mutedStyle);
            if(!any && WorkspaceButton("Zum Schiffbau"))OpenPresentationSection(ShipbuildingSection);
            if(selectedShips.Count>0 && WorkspaceButton("Befehle für die Auswahl …",true))OpenSelectionCommandMenu(Input.mousePosition);
            GUILayout.Space(12);GUILayout.Label("Ein Schiff auswählen. Rechtsklick fliegt zum Ziel oder greift einen Gegner an. Strg + Rechtsklick öffnet weitere Befehle.",smallStyle);return;
            }
            if(fleetTask==1)
            {
            GUILayout.Label("FLOTTENAUFTRAG",headingStyle);
            if(selectedShips.Count==0){GUILayout.Label("Wähle zuerst ein Schiff oder eine Gruppe aus.",mutedStyle);if(WorkspaceButton("Schiffe auswählen"))fleetTask=0;return;}
            GUILayout.Label(selectedShips.Count+" ausgewählte Schiffe",smallStyle);
            GUILayout.Label("ZIELWELT",headingStyle);
            foreach(var p in simulation.State.Planets)
                if(simulation.IsPlanetKnown(PlayerFactionId,p.Id) && WorkspaceButton(p.Name,spaceTarget==p.Id)) spaceTarget=p.Id;
            var targetWorld=simulation.FindPlanet(spaceTarget);
            if(targetWorld!=null && !simulation.IsPlanetKnown(PlayerFactionId,spaceTarget))targetWorld=null;
            bool enabled=GUI.enabled;GUI.enabled=enabled && targetWorld!=null && simulation.IsPlanetKnown(PlayerFactionId,spaceTarget);
            WorkspaceHeading("AKTION",targetWorld==null?"Zielwelt auswählen":selectedShips.Count+" Schiffe → "+targetWorld.Name);
            if(WorkspaceButton("Zum Ziel fliegen",true)) foreach(long id in selectedShips) RequestSpaceOrder(CommandKind.FlyShip,id,planet:spaceTarget);
            if(WorkspaceButton("Zielwelt bewachen")) foreach(long id in selectedShips) RequestSpaceOrder(CommandKind.GuardPlanet,id,planet:spaceTarget);
            if(selectedShips.Exists(id=>simulation.State.Ships.Exists(s=>s.Id==id && s.Kind==ShipKind.ColonyShip)) && WorkspaceButton("Hier Kolonie gründen")) foreach(long id in selectedShips) if(simulation.State.Ships.Exists(s=>s.Id==id && s.Kind==ShipKind.ColonyShip))RequestSpaceOrder(CommandKind.Colonize,id,planet:spaceTarget);
            if(WorkspaceButton("Zieloberfläche öffnen")) SetView(spaceTarget);
            GUI.enabled=enabled;
            if(selectedShips.Count>1 && WorkspaceButton("Erstes ausgewähltes Schiff eskortieren")) for(int i=1;i<selectedShips.Count;i++) RequestSpaceOrder(CommandKind.EscortShip,selectedShips[i],selectedShips[0]);
            return;
            }
        }
        private bool jumpPanelOpen;
        private int jumpResource=(int)ResourceKind.Metal;
        private string jumpAmount="12";

        internal void OpenJumpConnection()
        {
            CloseSessionMenu();
            if (openPlanetId!=0) SetView(0);
            if (openPlanetId==0 && selectedShips.Count==0) FocusPlanet(GameSimulation.JumpPortPlanet,false);
            SetSpaceWorkspace(0); jumpPanelOpen=true;
        }

        internal void ViewLinkedSystem()
        {
            var next=simulation.OtherSystem;
            if (next==null) return;
            ReplaceSession(next,0);
            chosenPort=0; selectedAsteroidId=0; spaceTarget=GameSimulation.JumpPortPlanet;
            OpenJumpConnection();
        }

        private void DrawJumpConnection()
        {
            var destination=simulation.OtherSystem;
            WorkspaceHeading(simulation.SystemName+" → "+destination.SystemName,
                simulation.FindPlanet(GameSimulation.JumpPortPlanet).Name+" → "+destination.FindPlanet(GameSimulation.JumpPortPlanet).Name+
                " · "+(GameSimulation.JumpTravelTicks*Definitions.TickSeconds).ToString("0")+" s Flugzeit");
            if (WorkspaceButton(destination.SystemName+" ansehen")) { ViewLinkedSystem(); GUIUtility.ExitGUI(); }
            DrawJumpFlights(simulation); DrawJumpFlights(destination);
            WorkspaceHeading("Schiff am Sprunghafen");
            foreach(var ship in simulation.State.Ships)
            {
                if(ship.OwnerId!=PlayerFactionId || ship.Destroyed || ship.Consumed || ship.Kind==ShipKind.OrbitalYard) continue;
                if(WorkspaceButton(Definitions.Ships[(int)ship.Kind].Name+" #"+ship.Id,selectedShips.Contains(ship.Id)))
                { SelectShip(ship.Id); panelOpen=true; }
            }
            if(selectedShips.Count!=1) { GUILayout.Label("Ein Schiff für den Sprung auswählen.",smallStyle);return; }
            long actor=selectedShips[0];
            string error=simulation.JumpError(PlayerFactionId,actor,jumpResource,0);
            if(error!=null)
            {
                GUILayout.Label(error,smallStyle);
                var ship=simulation.State.Ships.Find(s=>s.Id==actor);
                if(ship!=null && !simulation.AtPlanetDock(ship,GameSimulation.JumpPortPlanet) && WorkspaceButton("Sprunghafen anfliegen"))
                    RequestSpaceOrder(CommandKind.FlyShip,actor,planet:GameSimulation.JumpPortPlanet);
                return;
            }
            if(WorkspaceButton("Mit vorhandener Ladung springen"))
                RequestSpaceOrder(CommandKind.JumpSystem,actor,value:jumpResource);
            WorkspaceHeading("Zusätzliche Hafenfracht");
            var names=new string[Definitions.ResourceCount];
            for(int i=0;i<names.Length;i++) names[i]=Definitions.ResourceName((ResourceKind)i);
            jumpResource=GUILayout.SelectionGrid(jumpResource,names,3,buttonStyle);
            GUILayout.BeginHorizontal(); GUILayout.Label("Menge",smallStyle);
            jumpAmount=GUILayout.TextField(jumpAmount,3,GUILayout.Width(72)); GUILayout.EndHorizontal();
            int amount;
            error=int.TryParse(jumpAmount,out amount) && amount>0 ? simulation.JumpError(PlayerFactionId,actor,jumpResource,amount) : "Positive Menge eingeben.";
            if(error==null)
            {
                if(WorkspaceButton(amount+" "+names[jumpResource]+" verladen und springen",true))
                    RequestSpaceOrder(CommandKind.JumpSystem,actor,value:jumpResource,amount:amount);
            }
            else GUILayout.Label(error,smallStyle);
        }

        private void DrawJumpFlights(GameSimulation origin)
        {
            foreach(var flight in origin.State.JumpFlights)
            {
                var ship=flight.Ship;
                if(ship.OwnerId!=PlayerFactionId) continue;
                double seconds=(GameSimulation.JumpTravelTicks-(origin.State.Tick-flight.Departed))*Definitions.TickSeconds;
                string eta=seconds>0?Math.Ceiling(seconds)+" s":"wartet auf freien Zielorbit";
                GUILayout.Label(Definitions.Ships[(int)ship.Kind].Name+" #"+ship.Id+" → "+origin.OtherSystem.SystemName+" · "+eta,bodyStyle);
                GUILayout.Label("An Bord: "+GoodsText(ship.Cargo),smallStyle);
            }
        }

        private const int ShipbuildingSection=7;
        private bool orbitalCatalogue, yardPickerOpen;
        private long chosenYard;
        internal bool ShipbuildingVisible => panelOpen && presentationSection==ShipbuildingSection;

        private void OpenShipbuilding(bool orbital,long siteId)
        {
            orbitalCatalogue=orbital;
            if(orbital)chosenYard=siteId; else chosenPort=siteId;
            yardPickerOpen=portPickerOpen=false;
            OpenPresentationSection(ShipbuildingSection);
        }

        private void DrawShipbuilding()
        {
            int tab=DrawWorkspaceTabs(orbitalCatalogue?1:0,new[]{"Raumhafen","Orbitalwerft"});
            if((tab==1)!=orbitalCatalogue)
            {
                orbitalCatalogue=tab==1; sidebarScroll=Vector2.zero; yardPickerOpen=portPickerOpen=false;
            }
            if(!orbitalCatalogue)
            {
                var port=ChoosePort(true);
                if(port!=null)DrawPortProduction(port);
                else
                {
                    var colony=simulation.FindPlanet(selectedPlanetId);
                    if(colony==null || colony.OwnerId!=PlayerFactionId)colony=simulation.State.Planets.Find(p=>p.OwnerId==PlayerFactionId);
                    if(colony!=null && WorkspaceButton("Baukatalog auf "+colony.Name+" öffnen"))
                    { SetView(colony.Id); OpenPresentationSection(1); SelectBuildCategory(1); }
                }
                return;
            }
            var yards=simulation.State.Ships.FindAll(s=>s.OwnerId==PlayerFactionId && s.Kind==ShipKind.OrbitalYard && !s.Destroyed && !s.Consumed);
            if(yards.Count==0)
            {
                GUILayout.Label("Baue zuerst eine Orbitalwerft an einem eigenen Raumhafen.",bodyStyle);
                if(WorkspaceButton("Zum Raumhafen"))orbitalCatalogue=false;
                return;
            }
            var yard=yards.Find(s=>s.Id==chosenYard) ?? yards.Find(s=>s.TargetPlanetId==selectedPlanetId) ?? yards[0];
            chosenYard=yard.Id;
            if(WorkspaceButton(YardLabel(yard)+(yards.Count>1?"  ▾":""),true) && yards.Count>1)yardPickerOpen=!yardPickerOpen;
            if(yardPickerOpen && yards.Count>1)foreach(var site in yards)
                if(WorkspaceButton(YardLabel(site),site==yard)){chosenYard=site.Id;yard=site;yardPickerOpen=false;}
            DrawShipTiles(null,yard);
        }

        private string YardLabel(ShipState yard)
        {return simulation.FindPlanet(yard.TargetPlanetId).Name+" · Werft #"+yard.Id;}

        private void DrawPortProduction(BuildingState port) { DrawShipTiles(port,null); }

        private void DrawShipTiles(BuildingState port,ShipState yard)
        {
            bool orbital=yard!=null;
            var world=simulation.FindPlanet(orbital?yard.TargetPlanetId:port.PlanetId);
            if(orbital)port=world.Buildings.Find(b=>b.Kind==BuildingKind.Spaceport && b.Built && b.Enabled && b.Operational &&
                !b.Destroyed && !b.Deconstructing && GameSimulation.BuildingOwner(world,b)==PlayerFactionId);
            int current=orbital?yard.ProductionKind:port.ShipBuildKind;
            bool paid=orbital?yard.ProductionPaid:port.ShipBuildPaid;
            var queue=orbital?yard.ShipQueue:port.ShipQueue;
            int orders=(current<0?0:1)+(queue==null?0:queue.Count);
            GUILayout.Label((orbital?"Werftschiffe":"Zivile Schiffe")+" · "+orders+" / "+GameSimulation.ShipBuildLimit+" Aufträge",headingStyle);
            GUILayout.Label("Linksklick bestellt · Rechtsklick entfernt einen Auftrag",smallStyle);
            bool connected=port!=null && port.Enabled && port.Operational;
            if(orbital && yard.Rocket!=null && port!=null)DrawPadManifest(port);
            if(orbital && !connected)GUILayout.Label("Ein betriebsfähiger eigener Raumhafen im selben Orbit fehlt.",bodyStyle);
            int[] supply=port==null?null:ProductionSupply(world,port);
            int first=orbital?(int)ShipKind.Scout:0, end=orbital?Definitions.Ships.Length:(int)ShipKind.OrbitalYard+1;
            int columns=ProductionColumns;
            for(int i=first;i<end;i++)
            {
                if((i-first)%columns==0)GUILayout.BeginHorizontal();
                var def=Definitions.Ships[i];
                bool active=current==i,locked=!simulation.HasTechnology(PlayerFactionId,def.Required);
                int[] missing=new int[Definitions.ResourceCount];
                if(!active || !paid)for(int r=0;r<missing.Length;r++)
                    missing[r]=Math.Max(0,def.Cost[r]-(supply==null?0:supply[r])-(orbital?yard.Cargo[r]:0)-(orbital && yard.Rocket!=null && yard.Rocket.Mission==RocketMission.Yard?yard.Rocket.Manifest[r]:0));
                float progress=active?Mathf.Clamp01((float)((orbital?yard.ProductionProgress:port.ShipBuildProgress)/def.Seconds)):0;
                bool crewMissing=(!active || !paid) && world.Population-def.Crew<4;
                bool stopped=active && (!connected || crewMissing || Array.Exists(missing,n=>n>0) || progress>=1);
                int count=(active?1:0)+(queue==null?0:queue.FindAll(k=>(int)k==i).Count);
                string status=!active?"Eingereiht":stopped?"Wartet":!paid?"Anlieferung":Mathf.FloorToInt(progress*100)+" %";
                string detail=locked?"Forschung: "+Definitions.Technologies[(int)def.Required].Name:
                    def.Crew+" Besatzung · "+def.Seconds+" s"+(crewMissing?" · Zu wenig Besatzung":"");
                if(active)detail+="\n"+(orbital?yard.Status:port.Status);
                Rect tile=ProductionRect(columns);
                bool remove=productionPointerInContent && tile.Contains(Event.current.mousePosition) &&
                    Event.current.type==EventType.MouseDown && Event.current.button==1;
                if(remove)Event.current.Use();
                bool add=ProductionTile(tile,def.Name,ShipPortrait((ShipKind)i),def.Cost,missing,detail,active,count,status,progress,stopped,locked);
                if(add || remove && count>0)
                    RequestSpaceOrder(remove?CommandKind.CancelShipBuild:orbital?CommandKind.BuildWarship:CommandKind.BuildShip,
                        actor:orbital?yard.Id:0,target:orbital?0:port.Id,planet:world.Id,value:i);
                if((i-first+1)%columns==0 || i==end-1)GUILayout.EndHorizontal();
            }
        }
        private void DrawResearchPanel()
        {
            var r=simulation.State.Factions.Find(f=>f.Id==PlayerFactionId).Research;
            BuildingState lab=null;
            foreach(var p in simulation.State.Planets) if(p.OwnerId==PlayerFactionId) foreach(var b in p.Buildings)
                if(b.Kind==BuildingKind.Laboratory && b.Built && !b.Destroyed && !b.Deconstructing && GameSimulation.BuildingOwner(p,b)==PlayerFactionId)
                {
                    if(lab==null || LabPreference(b)>LabPreference(lab))lab=b;
                }
            int LabPreference(BuildingState b)
            {
                return (openPlanetId==b.PlanetId?4:0)+(b.Operational?2:0)+(r.Active>=0 && r.LaboratoryId==b.Id?1:0);
            }
            if(lab==null)GUILayout.Label("Ein Forschungslabor errichten. Bereits erzielter Fortschritt bleibt bei Laborverlust erhalten.",mutedStyle);
            else GUILayout.Label("Forschungsstandort: "+simulation.FindPlanet(lab.PlanetId).Name,smallStyle);
            if(r.Active>=0)
            {
                var project=Definitions.Technologies[r.Active];
                GUILayout.Label(project.Name+" · "+Mathf.Clamp(Mathf.RoundToInt((float)(r.Progress/project.Seconds*100)),0,100)+" %",bodyStyle);
                if(!r.Paid || r.Status.StartsWith("Forschung pausiert"))GUILayout.Label(r.Status,smallStyle);
            }
            var branch=Definitions.Technologies[selectedTechnology].Branch;
            var next=(ResearchBranch)DrawWorkspaceTabs((int)branch,Definitions.ResearchBranchNames);
            if(next!=branch)SelectResearch(Array.Find(Definitions.Technologies,d=>d.Branch==next).Id);
            foreach(var d in Definitions.Technologies)
            {
                if(d.Branch!=next)continue;
                string state=r.Completed.Contains(d.Id)?" · Erforscht":r.Active==(int)d.Id?" · In Arbeit":
                    simulation.ResearchError(PlayerFactionId,d.Id)!=null?" · Gesperrt":" · Offen";
                if(WorkspaceButton(d.Name+state,selectedTechnology==(int)d.Id))SelectResearch(d.Id);
            }
            var selected=Definitions.Technologies[selectedTechnology];
            WorkspaceHeading(selected.Name,selected.Benefit);
            var missing=new List<string>();
            foreach(var prerequisite in selected.Prerequisites)
                if(!r.Completed.Contains(prerequisite))missing.Add(Definitions.Technologies[(int)prerequisite].Name);
            if(missing.Count>0)GUILayout.Label("Vorher erforschen: "+string.Join(", ",missing),bodyStyle);
            if(r.Completed.Contains(selected.Id)){GUILayout.Label("Für die eigene Fraktion freigeschaltet.",smallStyle);return;}
            GUILayout.Label("Versuchsmaterial: "+GoodsText(selected.Cost)+" · "+selected.Seconds+" s",bodyStyle);
            bool active=r.Active==selectedTechnology;
            if(active && r.Paid)GUILayout.Label("Versuchsmaterial bereits verbraucht.",smallStyle);
            else if(lab!=null)
            {
                var shortage=new int[Definitions.ResourceCount];
                for(int i=0;i<shortage.Length;i++)
                    shortage[i]=Math.Max(0,selected.Cost[i]-lab.Inventory[i]+lab.ReservedOutgoing[i]);
                GUILayout.Label(Array.Exists(shortage,n=>n>0)?"Fehlt im Labor: "+GoodsText(shortage):"Versuchsmaterial im Labor vorhanden.",smallStyle);
            }
            string error=simulation.ResearchError(PlayerFactionId,selected.Id);
            if(r.Active>=0 && !active)GUILayout.Label("Zuerst das laufende Projekt abschließen.",smallStyle);
            if(active && lab!=null && lab.Id==r.LaboratoryId)return;
            bool wasEnabled=GUI.enabled;GUI.enabled=wasEnabled && lab!=null && error==null && (r.Active<0 || active);
            if(WorkspaceButton(active?"An diesem Labor fortsetzen":"Forschung beauftragen",true))RequestSpaceOrder(CommandKind.StartResearch,target:lab.Id,planet:lab.PlanetId,value:(int)selected.Id);
            GUI.enabled=wasEnabled;
        }
        internal void SelectResearch(Technology technology) { selectedTechnology=(int)technology; }
        private void DrawSupplyPanel()
        {
            int next=DrawWorkspaceTabs(supplyTask,new[]{"Hafenregeln","Transport"});
            if(next!=supplyTask){supplyTask=next;sidebarScroll=Vector2.zero;supplyFormError=null;}
            var port=ChoosePort(); if(port==null) return;
            DrawPadManifest(port);
            WorkspaceHeading("WARE");
            freightResource=DrawWorkspaceTabs(freightResource,new[]{"Nahrung","Erz","Metall","Bauteile","Kristalle","Elektronik","Wasserstoff"});
            int r=freightResource;
            if(supplyEditPort!=port.Id || supplyEditResource!=r)
            {
                supplyEditPort=port.Id;supplyEditResource=r;supplyMinimum=port.Supply.Minimum[r].ToString();supplyTarget=port.Supply.Target[r].ToString();supplyReserve=port.Supply.ExportReserve[r].ToString();supplyPriority=port.Supply.Priority[r];supplyFormError=null;
            }
            if(supplyTask==0){DrawSupplyRuleEditor(port,r);return;}
            DrawTransportEditor(port,r);
        }
        private void DrawSupplyRuleEditor(BuildingState port,int r)
        {
            WorkspaceHeading("AUTOMATISCHE VERSORGUNG","Lokale Kuriere füllen den Hafen. Das automatische Netz ergänzt fehlende Waren.");
            GUILayout.Label("Aktuell: Minimum "+port.Supply.Minimum[r]+" / Ziel "+port.Supply.Target[r]+" / Exportreserve "+port.Supply.ExportReserve[r],smallStyle);
            GUILayout.Label("Zugesagt: "+port.ReservedIncoming[r]+" · reservierter Export: "+port.ReservedOutgoing[r],smallStyle);
            GUILayout.Space(10);GUILayout.Label("Mindestbestand · Nachschub anfordern unter",smallStyle);supplyMinimum=GUILayout.TextField(supplyMinimum,4,GUILayout.MinHeight(UiRowHeight(32)));
            GUILayout.Label("Zielbestand · bis zu diesem Wert auffüllen",smallStyle);supplyTarget=GUILayout.TextField(supplyTarget,4,GUILayout.MinHeight(UiRowHeight(32)));
            GUILayout.Label("Exportreserve · im Quellhafen zurückbehalten",smallStyle);supplyReserve=GUILayout.TextField(supplyReserve,4,GUILayout.MinHeight(UiRowHeight(32)));
            WorkspaceHeading("PRIORITÄT");
            GUILayout.BeginHorizontal();
            string[] priorities={"Niedrig","Normal","Hoch"};
            for(int i=0;i<priorities.Length;i++)
                if(WorkspaceButton(priorities[i],i==supplyPriority))supplyPriority=i;
            GUILayout.EndHorizontal();
            int minimum,target,reserve;
            if(WorkspaceButton("Versorgungsregel übernehmen",true))
            {
                if(!int.TryParse(supplyMinimum,out minimum) || !int.TryParse(supplyTarget,out target) || !int.TryParse(supplyReserve,out reserve) || minimum<0 || target<minimum || reserve<0)supplyFormError="Ganze Zahlen eingeben. Der Zielbestand muss mindestens dem Mindestbestand entsprechen.";
                else{supplyFormError=null;RequestSpaceOrder(CommandKind.SetSupplyPolicy,target:port.Id,planet:port.PlanetId,value:r,amount:target,minimum:minimum,reserve:reserve,priority:supplyPriority);}
            }
            if(supplyFormError!=null)GUILayout.Label(supplyFormError,bodyStyle);
        }
        private void DrawTransportEditor(BuildingState port,int r)
        {
            WorkspaceHeading("FRACHTER AUSWÄHLEN");bool any=false;
            foreach(var ship in simulation.State.Ships) if(ship.OwnerId==PlayerFactionId && ship.Kind==ShipKind.Freighter && !ship.Destroyed && !ship.Consumed)
            {
                any=true;if(WorkspaceButton("Frachter #"+ship.Id,selectedShips.Contains(ship.Id))) { selectedShips.Clear(); selectedShips.Add(ship.Id); }
                if(selectedShips.Contains(ship.Id))GUILayout.Label(ship.Status+"\nAn Bord: "+GoodsText(ship.Cargo),smallStyle);
            }
            if(!any){GUILayout.Label("Noch kein Frachter vorhanden. Einen Frachter im Schiffbau beauftragen.",mutedStyle);if(WorkspaceButton("Zum Schiffbau"))SetSpaceWorkspace(0,2);return;}
            WorkspaceHeading("ZIELKOLONIE");
            foreach(var p in simulation.State.Planets) if(p.OwnerId==PlayerFactionId && WorkspaceButton(p.Name,spaceTarget==p.Id)) spaceTarget=p.Id;
            GUILayout.Label("Menge je Fahrt · 1 bis 40",smallStyle); freightAmount=GUILayout.TextField(freightAmount,3,GUILayout.MinHeight(UiRowHeight(32)));
            int amount;bool amountValid=int.TryParse(freightAmount,out amount) && amount>0 && amount<=40;
            var carriers=selectedShips.FindAll(id=>simulation.State.Ships.Exists(s=>s.Id==id && s.OwnerId==PlayerFactionId && s.Kind==ShipKind.Freighter && !s.Destroyed && !s.Consumed));
            if(carriers.Count==0)GUILayout.Label("Einen Frachter aus der Liste auswählen.",smallStyle);
            if(!amountValid)GUILayout.Label("Für eine Lieferung eine ganze Zahl zwischen 1 und 40 eingeben.",smallStyle);
            bool enabled=GUI.enabled;GUI.enabled=enabled && carriers.Count>0 && amountValid && simulation.State.Planets.Exists(p=>p.Id==spaceTarget && p.OwnerId==PlayerFactionId);
            if(WorkspaceButton("Einmalige Lieferung",true)) foreach(long id in carriers) RequestSpaceOrder(CommandKind.AssignFreight,id,port.Id,spaceTarget,r,amount);
            if(WorkspaceButton("Feste Route einrichten")) foreach(long id in carriers) RequestSpaceOrder(CommandKind.SetTradeRoute,id,port.Id,spaceTarget,r,amount);
            GUI.enabled=enabled && carriers.Count>0;
            if(WorkspaceButton("Automatischem Netz zuordnen")) foreach(long id in carriers) RequestSpaceOrder(CommandKind.SetAutoSupply,id,flag:true);
            if(WorkspaceButton("Auftrag / Route abbrechen")) foreach(long id in carriers) RequestSpaceOrder(CommandKind.CancelFreight,id);
            GUI.enabled=enabled;
            GUILayout.Label("Geladene Ware bleibt bei Abbruch an Bord und wird zu einem eigenen Hafen mit freiem Platz zurückgebracht.",smallStyle);
        }
    }
}
