using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    public enum ShipKind { Freighter, ColonyShip, SurveyShip, OrbitalYard, Scout, Corvette, EscortFrigate, TorpedoShip, LandingTransport, Salvager }
    public enum ShipOrder { Hold, Fly, Guard, Escort, Freight, MovePosition, Attack, Retreat, Repair, Bombard, Mine, Patrol, ScanSignal, ShieldRefit }
    public enum FreightPhase { Collect, Loading, Deliver, Unloading }
    public enum FreightSafety { Detour, WaitForEscort, Proceed }
    public enum Technology { Transport, Colonization, CrystalMining, Electronics, Sensors,
        CargoHandling, InfantryTraining, FieldMaintenance, ReinforcedWalls, TowerFeed, SpectralAnalysis }
    public enum ResearchBranch { Logistics, Industry, Fleet, Ground, Fortifications }

    [DataContract, Serializable]
    public sealed partial class ShipState
    {
        [DataMember] public long Id;
        [DataMember] public int OwnerId;
        [DataMember] public ShipKind Kind;
        [DataMember] public double X, Y;
        [DataMember(EmitDefaultValue=false)] public double VelocityX, VelocityY;
        [DataMember(EmitDefaultValue=false)] public double Altitude, VerticalVelocity, TrafficAnchorAltitude, StationAltitude;
        [DataMember(EmitDefaultValue=false)] public int PassageSide;
        [DataMember(EmitDefaultValue=false)] public bool ShieldInstalled;
        [DataMember(EmitDefaultValue=false)] public double ShieldCharge,ShieldWork,ShieldDelay;
        public double ShieldCapacity => Definitions.SpaceWeapons[(int)Kind].Health*.4;
        internal bool FreightHull => Kind==ShipKind.Freighter || Kind==ShipKind.Salvager;
        internal double CruiseSpeed => Definitions.Ships[(int)Kind].Speed*(FreightHull && Freight!=null?Definitions.SpaceFreightRate:1);
        public SimPoint FlightPosition => new SimPoint(X,Y,Altitude);
        public SimPoint FlightMotion => new SimPoint(VelocityX,VelocityY,VerticalVelocity);
        [DataMember(EmitDefaultValue=false)] public int StationPlanetId;
        [DataMember(EmitDefaultValue=false)] public double StationOffsetX, StationOffsetY;
        internal ShipState ForecastCopy() { return (ShipState)MemberwiseClone(); }
        [DataMember] public double GoalX, GoalY;
        [DataMember(EmitDefaultValue=false)] public double PatrolStartX, PatrolStartY;
        [DataMember(EmitDefaultValue=false)] public bool PatrolReturning;
        public SimPoint PatrolDestination => PatrolReturning ? new SimPoint(PatrolStartX,PatrolStartY) : new SimPoint(GoalX,GoalY);
        [DataMember] public ShipOrder Order;
        [DataMember(EmitDefaultValue=false)] public double ScanSeconds;
        [DataMember] public int TargetPlanetId;
        [DataMember] public long EscortId;
        [DataMember] public bool Destroyed, Consumed, AutoSupply;
        [DataMember] public int Crew;
        [DataMember] public int[] Cargo = new int[Definitions.ResourceCount];
        [DataMember(EmitDefaultValue=false)] public int[] WreckCargo;
        [DataMember] public FreightJob Freight;
        [DataMember(EmitDefaultValue=false)] public FreightSafety Safety;
        [DataMember] public MiningJob Mining;
        [DataMember] public bool TrafficGoalSet;
        [DataMember] public double TrafficAnchorX, TrafficAnchorY, TrafficOffsetX, TrafficOffsetY;
        [DataMember] public double TrafficYieldX, TrafficYieldY;
        [DataMember] public long TrafficYieldUntil, TrafficYieldFor;
        [DataMember] public int TrafficWaitTicks;
        [DataMember] public string Status = "Bereit";
    }
    [DataContract, Serializable]
    public sealed class FreightJob
    {
        [DataMember] public long SourceId, TargetId;
        [DataMember(EmitDefaultValue=false)] public long WreckId;
        [DataMember] public long TreatyId;
        [DataMember] public bool PaymentLeg;
        [DataMember] public ResourceKind Resource;
        [DataMember] public int Amount;
        [DataMember] public FreightPhase Phase;
        [DataMember] public double Progress;
    }
    [DataContract, Serializable]
    public sealed class SupplyPolicy
    {
        [DataMember] public int[] Minimum = new int[Definitions.ResourceCount];
        [DataMember] public int[] Target = new int[Definitions.ResourceCount];
        [DataMember] public int[] ExportReserve = new int[] { 24, 16, 20, 12, 0, 0, 0 };
        [DataMember] public int[] Priority = new int[] { 2, 1, 1, 1, 1, 1, 1 };
        [DataMember] public bool[] Replenishing = new bool[Definitions.ResourceCount];
    }
    [DataContract, Serializable]
    public sealed class TradeRoute
    {
        [DataMember] public long Id, ShipId, SourceId, TargetId;
        [DataMember] public ResourceKind Resource;
        [DataMember] public int Amount;
        [DataMember] public bool Enabled = true;
    }
    [DataContract, Serializable]
    public sealed class ResearchState
    {
        [DataMember] public List<Technology> Completed = new List<Technology>();
        [DataMember(EmitDefaultValue=false)] public bool SignalLocated, SignatureAnalyzed;
        public bool IsRevealed(Technology technology) => technology!=Technology.SpectralAnalysis || SignatureAnalyzed || Completed.Contains(technology);
        [DataMember] public int Active = -1;
        [DataMember] public long LaboratoryId;
        [DataMember] public bool Paid;
        [DataMember] public double Progress;
        [DataMember] public string Status = "Kein Forschungsauftrag";
    }
    [DataContract, Serializable]
    public sealed class SpaceSighting
    {
        [DataMember] public int FactionId, PlanetId, KnownOwnerId;
        [DataMember] public long ShipId, Tick;
        [DataMember(EmitDefaultValue=false)] public double Altitude;
        [DataMember] public ShipKind Kind;
        [DataMember] public double X, Y;
    }
    public sealed class ShipDefinition
    {
        public readonly string Name;
        public readonly int[] Cost, ColonyCargo;
        public readonly int Crew, Capacity;
        public readonly double Seconds, Speed, Sight;
        public readonly Technology Required;
        public ShipDefinition(string name, int[] cost, int crew, int capacity, double seconds, double speed, double sight, Technology required, int[] cargo = null)
        { Name = name; Cost = cost; Crew = crew; Capacity = capacity; Seconds = seconds; Speed = speed * Definitions.MobileSpeedFactor * Definitions.SpaceUnitScale; Sight = sight; Required = required; ColonyCargo = cargo ?? new int[Definitions.ResourceCount]; }
    }
    public sealed class TechnologyDefinition
    {
        public readonly Technology Id;
        public readonly string Name, Benefit;
        public readonly ResearchBranch Branch;
        public readonly Technology[] Prerequisites;
        public readonly int[] Cost;
        public readonly double Seconds;
        public TechnologyDefinition(Technology id, ResearchBranch branch, string name, string benefit, double seconds, int[] cost, params Technology[] prerequisites)
        { Id = id; Branch = branch; Name = name; Benefit = benefit; Seconds = seconds; Cost = cost; Prerequisites = prerequisites; }
    }
    public static partial class Definitions
    {
        public const double SpaceTransferSeconds = 0.5; // per item, one berth per port
        public const double SpaceUnitScale = 0.1;
        public const int SpaceFreightRate=2;
        public const double DockDistance = 0.25;
        public const double SpecializedWorkRate = 1.25;
        public const double ReinforcedDamageFactor = 0.8;
        public static readonly string[] ResearchBranchNames = { "Logistik", "Industrie", "Raumfahrt und Flotten", "Bodentruppen", "Festungsbau" };
        public static readonly ShipDefinition[] Ships = {
            new ShipDefinition("Frachter", new[] { 4,0,16,6,0,0, 0 }, 2, 40, 12, 6, 5, Technology.Transport),
            new ShipDefinition("Kolonieschiff", new[] { 44,0,100,32,0,0, 0 }, 12, 140, 20, 5, 6, Technology.Colonization, new[] {40,0,80,20,0,0,0}),
            new ShipDefinition("Sensorschiff", new[] {4,0,16,6,0,4,0}, 2, 0, 14, 8, 12, Technology.Sensors),
            new ShipDefinition("Orbitalwerft", new[] {8,0,30,12,0,0,0}, 4, 160, 24, 0, 8, Technology.Transport),
            new ShipDefinition("Aufklärer", new[] {2,0,12,4,0,0,0}, 1, 0, 10, 9, 12, Technology.Transport),
            new ShipDefinition("Korvette", new[] {4,0,20,8,0,0,0}, 2, 0, 16, 7, 7, Technology.Transport),
            new ShipDefinition("Eskortfregatte", new[] {6,0,32,14,0,0,0}, 3, 0, 24, 5, 8, Technology.Transport),
            new ShipDefinition("Torpedoschiff", new[] {4,0,28,12,0,0,0}, 2, 0, 22, 4, 7, Technology.Transport),
            new ShipDefinition("Landungstransporter", new[] {4,0,24,10,0,0,0}, 2, 24, 18, 5, 6, Technology.Transport),
            new ShipDefinition("Bergungsschiff", new[] {4,0,20,8,0,0,0}, 2, 24, 16, 6, 8, Technology.Transport)
        };
        public static readonly TechnologyDefinition[] Technologies = {
            new TechnologyDefinition(Technology.Transport, ResearchBranch.Logistics, "Raumtransport", "Erlaubt den Bau von Frachtern und Orbitalwerften am Raumhafen.", 12, new[] {0,0,4,2,0,0,0}),
            new TechnologyDefinition(Technology.Colonization, ResearchBranch.Fleet, "Koloniemodule", "Schaltet das Kolonieschiff zur Gründung neuer Kolonien frei.", 16, new[] {0,0,6,3,0,0,0}, Technology.Transport),
            new TechnologyDefinition(Technology.CrystalMining, ResearchBranch.Industry, "Kristallabbau", "Schaltet die Kristallmine für erschlossene Kristallvorkommen frei.", 14, new[] {0,0,4,2,0,0,0}, Technology.Transport),
            new TechnologyDefinition(Technology.Electronics, ResearchBranch.Industry, "Elektronik", "Schaltet die Elektronikfabrik zur Verarbeitung von Kristallen frei.", 20, new[] {0,0,4,2,4,0,0}, Technology.CrystalMining, Technology.Colonization),
            new TechnologyDefinition(Technology.Sensors, ResearchBranch.Fleet, "Fortgeschrittene Sensoren", "Schaltet Sensorschiff und Sprungtor frei.", 20, new[] {0,0,0,4,0,4,0}, Technology.Electronics),
            new TechnologyDefinition(Technology.CargoHandling, ResearchBranch.Logistics, "Frachtumschlag", "Bodentransporter be- und entladen 25 % schneller.", 16, new[] {0,0,4,4,0,0,0}, Technology.Transport),
            new TechnologyDefinition(Technology.InfantryTraining, ResearchBranch.Ground, "Infanterieausbildung", "Kasernen bilden alle Fußtruppen 25 % schneller aus.", 14, new[] {4,0,2,3,0,0,0}),
            new TechnologyDefinition(Technology.FieldMaintenance, ResearchBranch.Ground, "Feldinstandsetzung", "Mobile Werkstätten reparieren Einheiten und Gebäude 25 % schneller.", 20, new[] {0,0,4,4,0,2,0}, Technology.InfantryTraining, Technology.Electronics),
            new TechnologyDefinition(Technology.ReinforcedWalls, ResearchBranch.Fortifications, "Verstärkte Befestigungen", "Mauern und Tore erleiden 20 % weniger Trefferschaden.", 16, new[] {0,0,8,2,0,0,0}),
            new TechnologyDefinition(Technology.TowerFeed, ResearchBranch.Fortifications, "Turmladeautomatik", "Bodengeschütze laden 25 % schneller nach.", 22, new[] {0,0,6,4,0,2,0}, Technology.ReinforcedWalls, Technology.Electronics),
            new TechnologyDefinition(Technology.SpectralAnalysis, ResearchBranch.Industry, "Spektralanalyse", "Eigene Sensorschiffe messen den verbliebenen Erzbestand bis zu 30 Entfernungseinheiten weit.", 24, new[] {0,0,0,4,0,4,0}, Technology.Sensors)
        };
        public static void ValidateTechnologies(TechnologyDefinition[] definitions)
        {
            var nodes = new Dictionary<Technology, TechnologyDefinition>();
            foreach (var d in definitions)
                if (d == null || nodes.ContainsKey(d.Id) || !Enum.IsDefined(typeof(Technology), d.Id) || d.Seconds <= 0 || d.Cost == null || d.Cost.Length != Definitions.ResourceCount)
                    throw new ArgumentException("Ungültige Technologiedefinition.");
                else { foreach (int n in d.Cost) if (n < 0) throw new ArgumentException("Negative Forschungskosten."); nodes.Add(d.Id, d); }
            var visiting = new HashSet<Technology>(); var visited = new HashSet<Technology>();
            foreach (var d in definitions) VisitTechnology(d.Id, nodes, visiting, visited);
        }
        private static void VisitTechnology(Technology id, Dictionary<Technology, TechnologyDefinition> nodes, HashSet<Technology> visiting, HashSet<Technology> visited)
        {
            if (visited.Contains(id)) return;
            if (!nodes.ContainsKey(id) || !visiting.Add(id)) throw new ArgumentException("Fehlender oder zyklischer Technologieverweis.");
            foreach (var prerequisite in nodes[id].Prerequisites) VisitTechnology(prerequisite, nodes, visiting, visited);
            visiting.Remove(id); visited.Add(id);
        }
    }
}
