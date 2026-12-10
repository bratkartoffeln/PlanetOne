using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using PlanetOne.Core;
using PlanetOne.Platform;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public enum SessionPage { Home, NewGame, Load, Save, Guide, Fixtures }

    public sealed partial class PrototypeController
    {
        private sealed class SessionSlot { public string Id; }
        private readonly ConditionalWeakTable<GameSimulation,SessionSlot> sessionSlots=new ConditionalWeakTable<GameSimulation,SessionSlot>();
        private SaveSlots saveSlots;
        private List<SaveSlotInfo> slotCatalog=new List<SaveSlotInfo>();
        private Task<SaveSlotInfo> slotInspection;
        private List<SaveSlotInfo> inspectedCatalog;
        private string inspectingId;
        private Func<GameSimulation> startSessionIo;
        private Task<GameSimulation> sessionIo;
        private Action<GameSimulation> finishSessionIo;
        private string sessionIoCaption;
        private GUIStyle progressCaptionStyle;
        private void DrawSessionProgress(string caption)
        {
            EnsureStyles();
            float scale=UiScale;
            var original=GUI.matrix;var tint=GUI.color;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            GUI.color=Color.white;
            if(progressCaptionStyle==null)
                progressCaptionStyle=new GUIStyle(bodyStyle){alignment=TextAnchor.MiddleCenter,padding=new RectOffset(),fontStyle=FontStyle.Bold};
            progressCaptionStyle.fontSize=FontUnitSize(18);
            progressCaptionStyle.normal.textColor=Color.white;
            float h=Mathf.Max(64,progressCaptionStyle.lineHeight+36);
            var panel=new Rect((Screen.width/scale-300)*.5f,(Screen.height/scale-h)*.5f,300,h);
            DrawPanel(panel);
            GUI.Label(new Rect(panel.x+16,panel.y+10,panel.width-32,h-32),caption+" …",progressCaptionStyle);
            float position=Mathf.PingPong(Time.realtimeSinceStartup*.8f,1);
            Fill(new Rect(panel.x+20,panel.yMax-15,260,3),Border);
            Fill(new Rect(panel.x+20+position*200,panel.yMax-15,60,3),Cyan);
            GUI.color=tint;GUI.matrix=original;
        }
        private bool writingSession;
        internal bool SessionIoPending=>startSessionIo!=null || sessionIo!=null;
        private SessionPage sessionPage;
        private const int SlotsPerPage=SaveSlots.Count;
        private int slotPage;
        private List<SaveSlotInfo> menuSlots=new List<SaveSlotInfo>();
        private GUIStyle sessionCardStyle;
        private Texture2D gameIcon;
        private string selectedSaveSlot;
        private bool hasSession, settingsReturnToMenu;
        private string sessionError, seedInput="", pendingTitle, pendingDetail;
        private int newScenario, guidePage;
        private Action pendingSessionAction;
        public bool HasActiveSession {get{return hasSession;}}
        public bool HasSessionConfirmation {get{return pendingSessionAction!=null;}}
        public SessionPage CurrentSessionPage {get{return sessionPage;}}
        public string ActiveSlotId {get{SessionSlot slot;return sessionSlots.TryGetValue(simulation.HomeSystem,out slot)?slot.Id:null;}}
        public string SessionError {get{return sessionError;}}

        private void InitializeSessions()
        {
            gameIcon = Resources.Load<Texture2D>("PlanetOneIcon");
            saveSlots=new SaveSlots(Application.persistentDataPath);
            campaign=new CampaignProgress(Application.persistentDataPath);
            hasSession=PrototypeSmokeRunner.IsRequested;
            if(!hasSession)ShowSessionPage(SessionPage.Home);
            UpdateCamera();
        }
        public void ConfigureSessionTestPath(string directory,bool titleScreen=false)
        {
            if(!PrototypeSmokeRunner.IsRequested)throw new InvalidOperationException("Only available in explicit smoke mode.");
            campaign=new CampaignProgress(directory);reportedMission=null;retryProgressAt=0;progressError=null;
            slotCatalog.Clear();saveSlots=new SaveSlots(directory);smokeSavePath=null;sessionSlots.Remove(simulation.HomeSystem);RefreshSlots();
            if(titleScreen){ReplaceSession(GameSimulation.CreateDefault(),0);priorSession=null;hasSession=false;ShowSessionPage(SessionPage.Home);UpdateCamera();}
        }
        private void AssignSlot(string id)
        {sessionSlots.Remove(simulation.HomeSystem);if(id!=null)sessionSlots.Add(simulation.HomeSystem,new SessionSlot{Id=id});}
        private void RefreshSlots()
        {
            try
            {
                var fresh=saveSlots.List(inspect:false);
                for(int i=0;i<fresh.Count;i++)
                {
                    var item=fresh[i];var old=slotCatalog.Find(slot=>slot.Id==item.Id);
                    if(old!=null && old.Inspected && old.Exists==item.Exists && old.BackupExists==item.BackupExists &&
                        old.SavedUtc==item.SavedUtc && old.BackupUtc==item.BackupUtc)fresh[i]=old;
                }
                slotCatalog=fresh;
            }
            catch(Exception error){slotCatalog.Clear();sessionError="Speicherplätze konnten nicht gelesen werden: "+error.Message;}
        }
        private void UpdateSlotInspection()
        {
            if(slotInspection!=null)
            {
                if(!slotInspection.IsCompleted)return;
                try
                {
                    var found=slotInspection.GetAwaiter().GetResult();
                    int index=slotCatalog.FindIndex(s=>s.Id==found.Id);
                    if(ReferenceEquals(inspectedCatalog,slotCatalog) && index>=0)
                    {
                        slotCatalog[index]=found;
                        int visible=menuSlots.FindIndex(s=>s.Id==found.Id);
                        if(visible>=0)menuSlots[visible]=found;
                    }
                }
                catch(Exception error)
                {
                    if(ReferenceEquals(inspectedCatalog,slotCatalog))
                    {
                        var failed=slotCatalog.Find(s=>s.Id==inspectingId);
                        if(failed!=null){failed.Inspected=true;failed.Error=error.Message;}
                    }
                }
                slotInspection=null;inspectedCatalog=null;
            }
            if(!menuOpen || sessionPage!=SessionPage.Load && sessionPage!=SessionPage.Save)return;
            bool NeedsInspection(SaveSlotInfo slot)=>!slot.Inspected && (slot.Exists || slot.BackupExists);
            var info=menuSlots.Find(slot=>slot.Id==selectedSaveSlot && NeedsInspection(slot));
            for(int i=slotPage*SlotsPerPage;info==null && i<Math.Min(menuSlots.Count,(slotPage+1)*SlotsPerPage);i++)
                if(NeedsInspection(menuSlots[i]))info=menuSlots[i];
            if(info==null)return;
            var store=saveSlots;var id=info.Id;inspectingId=id;inspectedCatalog=slotCatalog;
            slotInspection=Task.Run(()=>store.Inspect(id));
        }

        private void BeginSessionIo(string caption,Func<GameSimulation> work,Action<GameSimulation> finish,bool writing=false)
        {
            if(SessionIoPending)return;
            sessionError=null;sessionIoCaption=caption;finishSessionIo=finish;
            startSessionIo=work;writingSession=writing;
        }
        private void UpdateSessionIo()
        {
            if(startSessionIo!=null)
            {
                sessionIo=Task.Run(startSessionIo);startSessionIo=null;
                return;
            }
            if(!sessionIo.IsCompleted)return;
            try{finishSessionIo(sessionIo.GetAwaiter().GetResult());}
            catch(Exception error){sessionError=sessionIoCaption+" fehlgeschlagen: "+error.Message;Notify(sessionError);}
            finally{sessionIo=null;finishSessionIo=null;writingSession=false;}
        }
        private void OnApplicationQuit()
        {
            // Complete an already confirmed atomic write when the window closes.
            if(!writingSession)return;
            try
            {
                if(startSessionIo!=null)startSessionIo();
                else sessionIo?.GetAwaiter().GetResult();
            }
            catch(Exception error){Debug.LogError("Speichern beim Beenden fehlgeschlagen: "+error.Message);}
        }

        public void ShowSessionPage(SessionPage page)
        {
            SetMenuVisible(true);settingsOpen=false;sessionPage=page;sessionError=null;pendingSessionAction=null;
            if(page==SessionPage.Save || page==SessionPage.Load)
            {
                RefreshSlots();
                menuSlots=slotCatalog.FindAll(slot=>page==SessionPage.Save?!slot.ReadOnly:slot.Exists || slot.BackupExists);
                int index=menuSlots.FindIndex(slot=>slot.Id==selectedSaveSlot);
                if(index<0)index=Math.Max(0,menuSlots.FindIndex(slot=>slot.Id==ActiveSlotId));
                slotPage=index/SlotsPerPage;
                selectedSaveSlot=menuSlots.Count>0?menuSlots[index].Id:null;
            }
        }
        private void ConfirmSessionAction(string title,string detail,Action action)
        {pendingTitle=title;pendingDetail=detail;pendingSessionAction=action;sessionError=null;}
        public void ResolveSessionConfirmation(bool confirm)
        {var action=pendingSessionAction;pendingSessionAction=null;if(confirm && action!=null)action();}
        private void CloseSessionMenu()
        {if(!hasSession){ShowSessionPage(SessionPage.Home);return;}pendingSessionAction=null;menuOpen=false;commandDismissFrame=Time.frameCount;}
        private void CloseSettings()
        {FlushAudioSettings();settingsOpen=false;if(settingsReturnToMenu || !hasSession)ShowSessionPage(SessionPage.Home);else commandDismissFrame=Time.frameCount;}
        public bool RestorePreviousSession()
        {if(priorSession==null)return false;var previous=priorSession;priorSession=null;ReplaceSession(previous,0);CloseSessionMenu();return true;}
        private bool HandleSessionEscape()
        {
            if(!menuOpen)return false;
            if(pendingSessionAction!=null)ResolveSessionConfirmation(false);
            else if(sessionPage!=SessionPage.Home)ShowSessionPage(SessionPage.Home);
            else CloseSessionMenu();
            return true;
        }
        public bool RequestNewSession(int scenario,string seed)
        {
            int parsed;
            if(scenario<0 || scenario>=ScenarioNames.Length){sessionError="Unbekannte Partie.";return false;}
            if(string.IsNullOrWhiteSpace(seed))parsed=Environment.TickCount;
            else if(!int.TryParse(seed,NumberStyles.Integer,CultureInfo.InvariantCulture,out parsed))
            {sessionError="Der Startwert muss eine ganze Zahl zwischen -2147483648 und 2147483647 sein.";return false;}
            Action start=()=>StartSession(scenario,parsed);
            if(hasSession)ConfirmSessionAction("Neue Partie beginnen?","Ungespeicherter Fortschritt der laufenden Partie geht verloren. Gespeicherte Partien bleiben erhalten.",start);
            else start();
            return true;
        }
        private void StartSession(int scenario,int seed)
        {
            GameSimulation next;
            switch(scenario)
            {
                case 0: next=GameSimulation.CreateReferenceScenario(seed); break;
                case 1: next=GameSimulation.CreateDiplomacyScenario(seed); break;
                case 2: next=GameSimulation.CreateAiScenario(seed); break;
                default: next=GameSimulation.CreateJumpScenario(seed); break;
            }
            ReplaceSession(next,0);priorSession=null;guidePage=0;ShowSessionPage(SessionPage.Guide);
        }
        private void ReplaceSession(GameSimulation next,int view)
        {
            simulation=next;hasSession=true;foodRates.Clear();lastSimulationMessage=simulation.State.LastMessage;
            controlGroups.Clear();shipGroups.Clear();CloseCommandMenu();CancelPlacement();CancelSpacePan();
            militaryTargetMode=null;spaceMoveTargetMode=false;showingSpacePanel=false;showingMilitary=false;showingDiplomacy=false;panelOpen=false;
            BuildSpace();SetView(view);sessionError=null;
        }
        private void SavedSlot(string id)
        {
            AssignSlot(id);sessionError=null;
            Notify("Gespeichert in "+saveSlots.Describe(id).Label+". F5 aktualisiert diesen Platz.");
            RefreshSlots();
        }
        private void BeginSave(string id,bool overwrite,bool close)
        {
            var store=saveSlots;var state=simulation.HomeSystem.State;
            BeginSessionIo("Speichern",()=>{store.Save(id,state,overwrite);return null;},
                _=>{SavedSlot(id);if(close)CloseSessionMenu();},writing:true);
        }

        public bool SaveSessionSlot(string id,bool overwrite=false)
        {
            if(!hasSession){sessionError="Zuerst eine Partie beginnen oder laden.";return false;}
            try
            {saveSlots.Save(id,simulation.HomeSystem.State,overwrite);SavedSlot(id);return true;}
            catch(Exception error){sessionError="Speichern fehlgeschlagen: "+error.Message;Notify(sessionError);return false;}
        }
        public void RequestSaveSessionSlot(string id)
        {
            try
            {
                var info=saveSlots.Describe(id);
                if(info.ReadOnly){sessionError="Bisherige Spielstände bleiben unverändert. Einen neuen Platz wählen.";return;}
                if(info.Exists || info.BackupExists)
                    ConfirmSessionAction(info.Label+" überschreiben?","Der aktuelle Stand ersetzt diesen Speicherplatz. Die letzte gültige Sicherung bleibt erhalten.",()=>BeginSave(id,true,true));
                else BeginSave(id,false,true);
            }
            catch(Exception error){sessionError=error.Message;}
        }
        public void RequestLoadSessionSlot(string id,bool backup=false)
        {
            var store=saveSlots;
            Action load=()=>BeginSessionIo("Laden",()=>new GameSimulation(store.Load(id,backup)),next=>
            {
                if(InstallLoadedSlot(id,backup,next))CloseSessionMenu();
            });
            if(hasSession)ConfirmSessionAction(backup?"Sicherung wiederherstellen?":"Spielstand laden?","Ungespeicherter Fortschritt wird verworfen. "+(backup?"Die vorherige Sicherung wird ausdrücklich geladen; die Hauptdatei bleibt zunächst unverändert.":"Der gewählte Speicherplatz wird geladen."),load);
            else load();
        }
        public bool LoadSessionSlot(string id,bool backup=false)
        {
            try{return InstallLoadedSlot(id,backup,new GameSimulation(saveSlots.Load(id,backup)));}
            catch(Exception error){sessionError="Laden fehlgeschlagen: "+error.Message;Notify(sessionError);return false;}
        }
        private bool InstallLoadedSlot(string id,bool backup,GameSimulation next)
        {
            var previous=simulation;int previousView=openPlanetId;bool previousActive=hasSession;bool replaced=false;
            try
            {
                replaced=true;ReplaceSession(next,0);AssignSlot(saveSlots.IsReadOnly(id)?null:id);priorSession=null;
                Notify(backup?"Sicherung geladen. F5 speichert sie als aktuellen Stand.":"Spielstand geladen. F5 speichert den weiteren Fortschritt.");return true;
            }
            catch(Exception error)
            {
                if(replaced){ReplaceSession(previous,previousView);hasSession=previousActive;}
                sessionError="Laden fehlgeschlagen; laufende Partie bleibt erhalten: "+error.Message;Notify(sessionError);return false;
            }
        }
        private bool QuickSaveSession()
        {
            if(!hasSession)return false;
            string id=ActiveSlotId;
            if(id!=null){BeginSave(id,true,false);return true;}
            id=saveSlots.FirstEmpty();
            if(id!=null){BeginSave(id,false,false);return true;}
            ShowSessionPage(SessionPage.Save);sessionError="Alle acht Plätze sind belegt. Einen Platz auswählen und das Überschreiben bestätigen.";return false;
        }
        private bool QuickLoadSession(bool backup)
        {
            if(ActiveSlotId==null){ShowSessionPage(SessionPage.Load);return false;}
            ShowSessionPage(SessionPage.Load);RequestLoadSessionSlot(ActiveSlotId,backup);return true;
        }
        private void EnterTestMap(GameSimulation fixture,int view)
        {
            if(priorSession==null && hasSession && !simulation.State.MilitaryTestFixture &&
                !simulation.State.InvasionTestFixture && !simulation.State.SpaceTestFixture)priorSession=simulation;
            selectedShips.Clear();miningPanel=false;
            ReplaceSession(fixture,view);
        }
        private void LaunchFixture(Action start)
        {
            Action launch=()=>{bool hadSession=hasSession;start();if(!hadSession)priorSession=null;hasSession=true;UpdateCamera();CloseSessionMenu();};
            if(hasSession)ConfirmSessionAction("Testszenario öffnen?","Separate Prüfkarte mit vorbereiteten Beständen. Die vorherige Partie bleibt über „Zur vorherigen Partie zurück“ erreichbar.",launch);else launch();
        }
        private void DrawSessionMenu(float width)
        {
            GUILayout.BeginHorizontal();
            float size=UiRowHeight(48);
            GUI.DrawTexture(GUILayoutUtility.GetRect(size,size,GUILayout.ExpandWidth(false)),gameIcon,ScaleMode.ScaleToFit);
            GUILayout.Space(10);
            string title=sessionPage==SessionPage.Home?(hasSession?"Spielmenü":"PlanetOne"):
                sessionPage==SessionPage.NewGame?"Neue Partie":sessionPage==SessionPage.Load?"Spiel laden":
                sessionPage==SessionPage.Save?"Spiel speichern":sessionPage==SessionPage.Fixtures?"Prüfkarten":
                hasSession && MissionState.Mission!=MissionId.None?"Missionsziel":"Starthilfe";
            GUILayout.Label(title,titleStyle);
            if(sessionPage!=SessionPage.Home && pendingSessionAction==null)
            {
                GUILayout.FlexibleSpace();
                if(SessionButton("Zurück",HudIcon.Back)){ShowSessionPage(SessionPage.Home);GUIUtility.ExitGUI();}
            }
            GUILayout.EndHorizontal();GUILayout.Space(16);
            if(pendingSessionAction!=null)
            {
                SessionHeading(pendingTitle,HudIcon.Info);
                GUILayout.Label(pendingDetail,bodyStyle);GUILayout.Space(14);
                GUILayout.BeginHorizontal();
                if(SessionButton("Abbrechen",HudIcon.Back))ResolveSessionConfirmation(false);
                if(SessionButton(ConfirmationActionLabel(),HudIcon.Play,true))ResolveSessionConfirmation(true);
                GUILayout.EndHorizontal();return;
            }
            switch(sessionPage)
            {
                case SessionPage.Home: DrawSessionHome();break;
                case SessionPage.NewGame: DrawNewSession();break;
                case SessionPage.Save: case SessionPage.Load: DrawSaveSlots();break;
                case SessionPage.Guide: DrawStartGuide(width);break;
                case SessionPage.Fixtures: DrawSessionFixtures();break;
            }
            if(sessionError!=null)GUILayout.Label(sessionError,bodyStyle);
        }
        private void BeginSessionCard()
        {
            if(sessionCardStyle==null)sessionCardStyle=new GUIStyle{padding=new RectOffset(18,18,16,16),margin=new RectOffset(0,0,0,12)};
            ApplyChromeStates(sessionCardStyle,panelTexture,panelTexture,14);
            GUILayout.BeginVertical(sessionCardStyle);
        }
        private static void EndSessionCard(){GUILayout.EndVertical();}
        private void SessionHeading(string text,HudIcon icon)
        {
            GUILayout.BeginHorizontal();
            Color previous=GUI.color;GUI.color=Cyan;
            GUILayout.Label(HudSymbol(icon),GUILayout.Width(28),GUILayout.Height(28));GUI.color=previous;
            GUILayout.Label(text,headingStyle);GUILayout.EndHorizontal();
        }
        private bool SessionButton(string text,HudIcon icon,bool primary=false)
        {
            bool clicked=GUILayout.Button(new GUIContent(text,HudSymbol(icon)),primary?selectedButtonStyle:buttonStyle,GUILayout.MinHeight(UiRowHeight(44)));
            if(clicked)PlayCue(Cue.Click,.45f);
            return clicked;
        }
        private string ConfirmationActionLabel()
        {
            if(pendingTitle.Contains("überschreiben"))return "Überschreiben";
            if(pendingTitle.Contains("wiederherstellen"))return "Sicherung laden";
            if(pendingTitle.Contains("laden"))return "Spielstand laden";
            if(pendingTitle.Contains("beenden"))return "Spiel beenden";
            if(pendingTitle.Contains("Testszenario"))return "Prüfkarte öffnen";
            return "Partie beginnen";
        }
        private string GameSpeedCaption => EffectiveGameSpeed.ToString("0.##",CultureInfo.GetCultureInfo("de-DE"))+"×";

        private void DrawSessionHome()
        {
            if(hasSession)
            {
                GUILayout.Label(SaveSlots.GameTitle(MissionState),headingStyle);
                if(SessionButton(MissionState.MissionResult==MissionResult.Active?"Fortsetzen":"Welt ansehen",HudIcon.Play,true))CloseSessionMenu();
                GUILayout.Space(8);
                GUILayout.BeginHorizontal();
                if(SessionButton("Speichern",HudIcon.Supply))ShowSessionPage(SessionPage.Save);
                if(SessionButton("Laden",HudIcon.Back))ShowSessionPage(SessionPage.Load);
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if(SessionButton("Freies Spiel",HudIcon.Planet,!hasSession))ShowFreeGames();
            if(SessionButton("Kampagne",HudIcon.Fleet))ShowCampaignCatalogue();
            GUILayout.EndHorizontal();
            if(!hasSession && SessionButton("Spiel laden",HudIcon.Supply))ShowSessionPage(SessionPage.Load);
            GUILayout.BeginHorizontal();
            if(SessionButton(hasSession && MissionState.Mission!=MissionId.None?"Missionsziel":"Starthilfe",HudIcon.Info))ShowSessionPage(SessionPage.Guide);
            if(SessionButton("Prüfkarten",HudIcon.Units))ShowSessionPage(SessionPage.Fixtures);
            GUILayout.EndHorizontal();
            if(hasSession)
            {
                GUILayout.Space(12);GUILayout.Label("Spielgeschwindigkeit   "+GameSpeedCaption,bodyStyle);
                int current=Definitions.NearestGameSpeed(EffectiveGameSpeed);
                int next=Mathf.RoundToInt(GUILayout.HorizontalSlider(current,0,Definitions.NearestGameSpeed(ViewSpeedLimit)));
                if(next!=current)SetSimulationSpeed(Definitions.GameSpeeds[next]);
            }
            if(priorSession!=null && SessionButton("Zur vorherigen Partie",HudIcon.Back))RestorePreviousSession();
            GUILayout.Space(12);GUILayout.BeginHorizontal();
            if(SessionButton("Einstellungen",HudIcon.Settings))SetSettingsVisible(true);
            if(SessionButton("Spiel beenden",HudIcon.Close))
            {if(hasSession)ConfirmSessionAction("Spiel beenden?","Ungespeicherter Fortschritt geht verloren.",()=>Application.Quit());else Application.Quit();}
            GUILayout.EndHorizontal();GUILayout.Label("Version "+Application.version,smallStyle);
        }
        private static readonly string[] ScenarioNames={"Drei Kolonien · Empfohlen","Diplomatische Partie","Gegen einen Computer","Sprungverbindung Helia–Vesper"};
        private static readonly string[] ScenarioDescriptions={
            "Ein Spieler, zwei unabhängige KI, drei Startkolonien und zwei Kristallmonde. Friedlicher Anfang; errichte das Sprungtor allein oder gemeinsam.",
            "Drei Fraktionen mit friedlichem Start. Erkunde, handle und schließe Verträge. Ein gemeinsamer Torsieg ist möglich.",
            "Ein Spieler gegen eine eigenständige KI. Beginn im Krieg; Aufbau und Gegenwehr stehen im Mittelpunkt.",
            "Zwei eigene Außenposten, zwei Sprungtore und ein Frachter. Bringe Metall vom Hafen auf Aster nach Lumen im Vesper-System."};
        internal void ShowFreeGames(){campaignCatalogue=false;ShowSessionPage(SessionPage.NewGame);}
        private void DrawNewSession()
        {
            GUILayout.BeginHorizontal();
            if(SessionButton("Freies Spiel",HudIcon.Planet,!campaignCatalogue))campaignCatalogue=false;
            if(SessionButton("Kampagne & Sonderszenario",HudIcon.Fleet,campaignCatalogue))campaignCatalogue=true;
            GUILayout.EndHorizontal();GUILayout.Space(10);
            if(campaignCatalogue){DrawCampaignCatalogue();return;}
            HudIcon[] icons={HudIcon.Planet,HudIcon.Diplomacy,HudIcon.Units,HudIcon.Fleet};
            for(int i=0;i<ScenarioNames.Length;i+=2)
            {
                GUILayout.BeginHorizontal();
                if(SessionButton(ScenarioNames[i],icons[i],newScenario==i))newScenario=i;
                if(SessionButton(ScenarioNames[i+1],icons[i+1],newScenario==i+1))newScenario=i+1;
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(14);BeginSessionCard();
            GUILayout.Label(ScenarioDescriptions[newScenario],bodyStyle);GUILayout.Space(16);
            GUILayout.Label("Startwert (optional)",headingStyle);
            seedInput=GUILayout.TextField(seedInput,12,GUILayout.MinHeight(UiRowHeight(36)));
            GUILayout.Label("Leer lassen für einen zufälligen Startwert.",smallStyle);
            EndSessionCard();
            if(SessionButton("Partie beginnen",HudIcon.Play,true))RequestNewSession(newScenario,seedInput);
        }
        private void DrawSaveSlots()
        {
            bool saving=sessionPage==SessionPage.Save;
            if(menuSlots.Count==0){GUILayout.Label("Keine Spielstände vorhanden.",bodyStyle);return;}
            int start=slotPage*SlotsPerPage;
            for(int i=start;i<Math.Min(start+SlotsPerPage,menuSlots.Count);i++)
            {
                var slot=menuSlots[i];
                bool backupOnly=!slot.Exists && slot.BackupExists;
                string title=slot.Valid?slot.GameTitle:backupOnly && slot.BackupValid?slot.BackupTitle:
                    !slot.Exists && !slot.BackupExists?"Freier Speicherplatz":slot.Inspected?"Beschädigt":"Wird gelesen …";
                string label=slot.ReadOnly?"Archiv":slot.Label;
                var timestamp=backupOnly?slot.BackupUtc:slot.SavedUtc;
                var row=GUILayoutUtility.GetRect(0,UiRowHeight(52),GUILayout.ExpandWidth(true));
                if(GUI.Button(row,GUIContent.none,slot.Id==selectedSaveSlot?selectedButtonStyle:buttonStyle))
                {selectedSaveSlot=slot.Id;GUIUtility.ExitGUI();}
                float dateWidth=smallStyle.CalcSize(new GUIContent("00.00.0000 · 00:00")).x+12;
                float labelWidth=smallStyle.CalcSize(new GUIContent("Platz 8")).x+20;
                LabelFitted(new Rect(row.x+12,row.y+8,labelWidth,row.height-12),label,smallStyle);
                GUI.Label(new Rect(row.x+12+labelWidth,row.y+5,row.width-labelWidth-dateWidth-28,row.height-8),title,bodyStyle);
                if(timestamp!=default)LabelFitted(new Rect(row.xMax-dateWidth-8,row.y+8,dateWidth,row.height-12),SlotDate(timestamp),smallStyle);
            }
            int pages=(menuSlots.Count+SlotsPerPage-1)/SlotsPerPage;
            if(pages>1)
            {
                GUILayout.BeginHorizontal();
                bool enabled=GUI.enabled;GUI.enabled=enabled && slotPage>0;
                if(SessionButton("Vorherige",HudIcon.Back)){SelectSlotPage(slotPage-1);GUIUtility.ExitGUI();}
                GUI.enabled=enabled;GUILayout.Label("Seite "+(slotPage+1)+" von "+pages,bodyStyle);
                GUI.enabled=enabled && slotPage+1<pages;
                if(SessionButton("Nächste",HudIcon.Play)){SelectSlotPage(slotPage+1);GUIUtility.ExitGUI();}
                GUI.enabled=enabled;GUILayout.EndHorizontal();
            }
            var info=menuSlots.Find(slot=>slot.Id==selectedSaveSlot);
            if(info==null)return;
            GUILayout.Space(12);
            if(info.BackupExists)GUILayout.Label("Sicherung · "+(info.BackupTitle??(info.Inspected?"Beschädigt":"Wird gelesen …"))+" · "+SlotDate(info.BackupUtc),smallStyle);
            if(saving)
            {
                if(SessionButton(info.Exists || info.BackupExists?"Überschreiben …":"Speichern",HudIcon.Supply,true))RequestSaveSessionSlot(info.Id);
            }
            else
            {
                bool enabled=GUI.enabled;GUILayout.BeginHorizontal();
                GUI.enabled=enabled && (info.Inspected?info.Valid:info.Exists);
                if(SessionButton("Laden",HudIcon.Play,true))RequestLoadSessionSlot(info.Id);
                if(info.BackupExists)
                {
                    GUI.enabled=enabled && (info.Inspected?info.BackupValid:info.BackupExists);
                    if(SessionButton("Sicherung laden",HudIcon.Back))RequestLoadSessionSlot(info.Id,true);
                }
                GUI.enabled=enabled;GUILayout.EndHorizontal();
            }
        }
        private static string SlotDate(DateTime utc)=>utc.ToLocalTime().ToString("dd.MM.yyyy · HH:mm",CultureInfo.InvariantCulture);
        internal bool VisibleSlotTitlesReady
        {
            get
            {
                for(int i=slotPage*SlotsPerPage;i<Math.Min(menuSlots.Count,(slotPage+1)*SlotsPerPage);i++)
                    if(!menuSlots[i].Inspected && (menuSlots[i].Exists || menuSlots[i].BackupExists))return false;
                return true;
            }
        }
        internal void SelectSlotPage(int page)
        {
            slotPage=page;selectedSaveSlot=menuSlots[page*SlotsPerPage].Id;
        }
        private static readonly string[] GuideTitles={"1 · Orientierung und Zeit","2 · Grundversorgung aufbauen","3 · Raumfahrt und Nachschub","4 · Partner, Konflikte und Ziel"};
        private static readonly string[] GuideTexts={
            "Linksklick wählt ein Objekt. Rechtsklick bewegt gewählte Einheiten oder greift einen Gegner an. Strg + Rechtsklick öffnet weitere Befehle und Diplomatie; rechts ziehen verschiebt die Kamera. Q/E dreht, das Mausrad zoomt. Die Leertaste pausiert. Im Menü steht die Spielzeit still. Ein Doppelklick auf einen Planeten startet den Anflug zur Oberfläche.",
            "Baue zuerst Hydroponik für Nahrung und eine Solaranlage für Energie. Mine, Schmelze und Werkstatt liefern Erz, Metall und Bauteile. Transporter finden selbst befahrbare Wege zur Baustelle und zwischen Gebäuden. Häufige Fahrten hinterlassen langsam sichtbare Spuren. L zeigt Lieferwege und Engpässe; Waren bleiben tatsächlich im Fahrzeug. Wähle ein Gebäude und öffne „Details“, um fehlende Versorgung zu sehen.",
            "Ein versorgtes Labor ermöglicht Forschung; Raumtransport schaltet den Weg zu weiteren Kolonien frei. Der Raumhafen baut Schiffe aus bezahlten Materialien. Flotte trennt Schiffe, Aufträge, Schiffbau und Abbau. Frachter transportieren echte Waren, keine globalen Bestände.",
            "Diplomatie erlaubt Handel, Zugangsrechte und Koalitionen. Die Drei-Kolonien-Partie beginnt friedlich. Für den Sieg brauchst du Forschung, gelieferte Komponenten und ein gesichertes Sprungtor. Verbündete können gemeinsam gewinnen. F5 speichert; im Menü kannst du einen anderen Speicherplatz wählen."};
        private void DrawStartGuide(float width)
        {
            if(hasSession && MissionState.Mission!=MissionId.None){DrawMissionBriefing();return;}
            if (simulation.OtherSystem!=null && SessionButton("Zur Sprungverbindung Helia–Vesper",HudIcon.Fleet,true))
            {
                OpenJumpConnection();
            }
            string[] topics={"Orientierung","Versorgung","Raumfahrt","Diplomatie"};
            guidePage=DrawWorkspaceTabs(guidePage,topics,width);
            GUILayout.Space(16);BeginSessionCard();
            GUILayout.Label(GuideTitles[guidePage],headingStyle);GUILayout.Space(12);GUILayout.Label(GuideTexts[guidePage],bodyStyle);GUILayout.Space(18);
            if(hasSession && SessionButton(guidePage==0?"Eigene Kolonie öffnen":guidePage==1?"Baukatalog öffnen":guidePage==2?"Forschung öffnen":"Diplomatie öffnen",guidePage==1?HudIcon.Build:guidePage==2?HudIcon.Research:guidePage==3?HudIcon.Diplomacy:HudIcon.Planet,true))OpenGuideDestination(guidePage);
            EndSessionCard();
        }
        public void OpenGuideDestination(int page)
        {
            if(!hasSession)return;CloseSessionMenu();
            if(page<3)
            {var planet=simulation.State.Planets.Find(p=>p.OwnerId==PlayerFactionId);if(planet==null)return;SetView(planet.Id);if(page>0)OpenPresentationSection(page==1?0:4);}
            else OpenPresentationSection(6);
        }
        private void DrawSessionFixtures()
        {
            GUILayout.BeginHorizontal();
            BeginSessionCard();GUILayout.Label("AUFBAU & WELTEN",smallStyle);
            if(SessionButton("Unser Sonnensystem · freies Spiel",HudIcon.Planet))LaunchFixture(StartSolarTestMap);
            GUILayout.Label("Erde mit 1.000 je Rohstoff · ohne Zeitlimit",smallStyle);
            if(SessionButton("Aufbau und Raumfahrt",HudIcon.Build))LaunchFixture(StartSpaceFixture);
            if(SessionButton("Planetentypen und Luftfracht",HudIcon.Planet))LaunchFixture(StartPlanetEnvironmentFixture);
            if(SessionButton("Asteroidenabbau",HudIcon.Metal))LaunchFixture(StartAsteroidFixture);
            EndSessionCard();
            BeginSessionCard();GUILayout.Label("KONFLIKT & ZUSAMMENARBEIT",smallStyle);
            if(SessionButton("Bodengefecht",HudIcon.Units))LaunchFixture(StartMilitaryFixture);
            if(SessionButton("Raumschlacht gegen den Computer",HudIcon.Fleet))LaunchFixture(StartFleetBattleFixture);
            if(SessionButton("Invasion",HudIcon.Fleet))LaunchFixture(StartInvasionFixture);
            if(SessionButton("Verträge und Sprungtor",HudIcon.Diplomacy))LaunchFixture(StartDiplomacyFixture);
            EndSessionCard();
            GUILayout.EndHorizontal();
        }
    }
}
