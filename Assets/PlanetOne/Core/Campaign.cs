using System;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    public enum MissionId { None, FirstHarvest, VesperConvoy, LostFreighter, ReliefConvoy }
    public enum MissionResult { Active, Won, Lost }

    public sealed class MissionDefinition
    {
        public readonly string Name, Briefing, Objective;
        public readonly int Target, Minutes;
        public static bool Standalone(MissionId id) => id==MissionId.LostFreighter || id==MissionId.ReliefConvoy;

        private MissionDefinition(string name, string briefing, string objective, int target, int minutes)
        { Name=name; Briefing=briefing; Objective=objective; Target=target; Minutes=minutes; }

        public static MissionDefinition Get(MissionId id)
        {
            switch (id)
            {
                case MissionId.FirstHarvest: return harvest;
                case MissionId.VesperConvoy: return convoy;
                case MissionId.LostFreighter: return rescue;
                case MissionId.ReliefConvoy: return relief;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }

        private static readonly MissionDefinition harvest=new MissionDefinition("Erste Ernte",
            "Die erste Kolonie startet auf der Erde im Sonnensystem. Das Kontrollzentrum versorgt die erste Schicht aus Vorräten. Baue eine Hydroponik und halte sie in Betrieb, damit die Expedition nach Vesper aufbrechen kann.",
            "Nahrung in der Startkolonie erzeugen",12,6);
        private static readonly MissionDefinition convoy=new MissionDefinition("Konvoi nach Vesper",
            "Die Expedition hat Aster erreicht. Für Lumens Außenposten stehen zwölf Kristalle am Raumhafen von Aster bereit. Wähle den Frachter, verlade die Kristalle und springe nach Vesper. Dort entlädt er am Hafen.",
            "Kristalle im Hafen von Lumen",12,5);
        private static readonly MissionDefinition rescue=new MissionDefinition("Havarie über Aster",
            "Ein Frachter ist nahe Aster verunglückt. Wähle das Bergungsschiff, das Wrack und den Raumhafen von Aster. Bringe seine acht Kristalle vor Ablauf des Bergungsfensters zur Oberfläche.",
            "Kristalle im Hafen von Aster",8,4);
        private static readonly MissionDefinition relief=new MissionDefinition("Versorgung unter Feuer",
            "Asters Werkstatt produziert Bauteile für Nereids neuen Raumhafen. Warte, bis "+GameSimulation.ReliefParts+
            " Bauteile an der Startrampe auf Aster liegen. Schicke sie per Frachter zur bestehenden Landestelle auf Nereid. Umfliege den Sperrposten oder teile die Fregatte als Eskorte zu. Auf Nereid bringen Kuriere die Fracht zur Baustelle.",
            "Neuen Raumhafen auf Nereid fertigstellen",1,15);
    }

    public sealed partial class GameState
    {
        [DataMember(EmitDefaultValue=false)] public MissionId Mission;
        [DataMember(EmitDefaultValue=false)] public MissionResult MissionResult;
        [DataMember(EmitDefaultValue=false)] public long ReliefPortSiteId;
    }

    public sealed partial class GameSimulation
    {
        private static void PopulateSolarSystem(GameState state)
        {
            foreach(var body in SolarBody.Worlds)
                state.Planets.Add(CreatePlanet(state,body.Id,body.Name,body.Parent,body.CatalogueId==399?1:0,
                    body.MapAxis,body.MeanAnomaly,body.Kind,body));
            AsteroidGeneration.Populate(state);
        }

        internal static int SolarTestCapacity => 1000*Definitions.ResourceCount+Definitions.Get(BuildingKind.Headquarters).Capacity;

        public static GameSimulation CreateSolarTestMap(int seed)
        {
            var state=new GameState{Seed=seed,SpaceTestFixture=true};
            state.Factions.Add(new FactionState{Id=1,IsPlayer=true,Name="Koloniekonsortium"});
            PopulateSolarSystem(state);
            var depot=state.Planets.Find(p=>p.SolarCatalogueId==399).Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            depot.CapacityOverride=SolarTestCapacity;
            for(int i=0;i<Definitions.ResourceCount;i++)depot.Inventory[i]=1000;
            var game=new GameSimulation(state);
            game.UpdateSpaceKnowledge();
            state.LastMessage="Prüfkarte Sonnensystem · 1.000 je Rohstoff im Kontrollzentrum der Erde · ohne Zeitlimit";
            return game;
        }

        public static GameSimulation CreateMission(MissionId id, int seed)
        {
            var definition=MissionDefinition.Get(id);
            GameSimulation game;
            if(id==MissionId.ReliefConvoy)game=CreateReliefConvoy(seed);
            else if (id==MissionId.VesperConvoy)
            {
                game=CreateJumpScenario(seed);
                var port=game.FindPlanet(JumpPortPlanet).Buildings.Find(b=>b.Kind==BuildingKind.Spaceport);
                port.Inventory[(int)ResourceKind.Crystals]=definition.Target;
            }
            else
            {
                var state=new GameState { Seed=seed };
                state.Factions.Add(new FactionState { Id=1, IsPlayer=true, Name="Koloniekonsortium" });
                if(id==MissionId.FirstHarvest)
                    PopulateSolarSystem(state);
                else state.Planets.Add(CreatePlanet(state,1,"Aster",-1,1,10,.2));
                var colony=state.Planets.Find(p=>p.Id==1);
                if (id==MissionId.LostFreighter)
                {
                    foreach (var kind in new[]{BuildingKind.SolarPlant,BuildingKind.Spaceport})
                        colony.Buildings.Add(new BuildingState { Id=state.NextEntityId++, PlanetId=1, Kind=kind,
                            X=kind==BuildingKind.Spaceport?9:7, Y=5, Built=true, Health=Definitions.BuildingHealth(kind) });
                }
                game=new GameSimulation(state);
                if (id==MissionId.LostFreighter)
                {
                    game.SpawnScenarioShip(1,1,ShipKind.Salvager);
                    var carrier=game.SpawnScenarioShip(1,1,ShipKind.Freighter);
                    carrier.X+=2.5;
                    carrier.Cargo[(int)ResourceKind.Crystals]=definition.Target;
                    game.DestroyShip(carrier.Id);
                }
                game.UpdateSpaceKnowledge();
            }
            game.State.Mission=id;
            game.State.LastMessage=definition.Name;
            return game;
        }

        internal ShipState SpawnScenarioShip(int planet,int owner,ShipKind kind)
        {
            var anchor=GetOrbitPosition(planet);SimPoint pos;
            if(!TrySpaceSpawn(kind,owner,anchor,out pos))throw new InvalidOperationException("Orbitalbereich besitzt keinen freien Schiffstandort.");
            var d=Definitions.Ships[(int)kind];var w=Definitions.SpaceWeapons[(int)kind];
            var ship=new ShipState {Id=State.NextEntityId++,OwnerId=owner,Kind=kind,X=pos.X,Y=pos.Y,Altitude=pos.Z,TargetPlanetId=planet,Order=ShipOrder.Guard,Crew=d.Crew,Health=w.Health,Ammunition=w.Ammo,
                TrafficGoalSet=true,TrafficAnchorX=anchor.X,TrafficAnchorY=anchor.Y,TrafficAnchorAltitude=pos.Z,TrafficOffsetX=pos.X-anchor.X,TrafficOffsetY=pos.Y-anchor.Y};
            State.Ships.Add(ship);return ship;
        }

        public int MissionProgress => ObjectiveCount(HomeSystem.State);

        internal static int ObjectiveCount(GameState root)
        {
            if(root.Mission==MissionId.ReliefConvoy)
            {
                var outpost=root.Planets.Find(p=>p.Id==ReliefOutpostId && p.OwnerId==root.PlayerFactionId);
                return outpost!=null && outpost.Buildings.Exists(b=>b.Id==root.ReliefPortSiteId && b.Kind==BuildingKind.Spaceport &&
                    b.Built && !b.Destroyed && !b.Deconstructing && BuildingOwner(outpost,b)==root.PlayerFactionId)?1:0;
            }
            var system=root.Mission==MissionId.VesperConvoy?root.LinkedSystem:root;
            var colony=system.Planets.Find(p=>p.Id==1);
            if (colony==null || colony.OwnerId!=root.PlayerFactionId) return 0;
            if (root.Mission==MissionId.FirstHarvest) return colony.ProducedTotals[(int)ResourceKind.Food];
            int crystals=0;
            foreach (var b in colony.Buildings)
                if (b.Kind==BuildingKind.Spaceport && b.Built && !b.Destroyed && BuildingOwner(colony,b)==root.PlayerFactionId)
                    crystals+=b.Inventory[(int)ResourceKind.Crystals];
            return crystals;
        }

        public long MissionTicksLeft => Math.Max(0,Deadline(HomeSystem.State.Mission)-HomeSystem.State.Tick);
        internal static long Deadline(MissionId id) => (long)(MissionDefinition.Get(id).Minutes*60/Definitions.TickSeconds);
        private bool MissionEnded => HomeSystem.State.MissionResult!=MissionResult.Active;

        private void EvaluateMission()
        {
            if (State.Mission==MissionId.None) return;
            if (MissionProgress>=MissionDefinition.Get(State.Mission).Target) State.MissionResult=MissionResult.Won;
            else if (MissionTicksLeft==0) State.MissionResult=MissionResult.Lost;
        }
    }
}
