using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    public enum ResourceKind { Food, Ore, Metal, Parts, Crystals, Electronics, Hydrogen }
    public enum BuildingKind { Headquarters, Mine, Smelter, SolarPlant, Warehouse, Workshop, Farm, Housing,
        Barracks, VehicleFactory, MilitaryDepot, GunTower, AntiTankTower, FlakTower, ArtilleryTower, Wall, Gate, Spaceport, Laboratory, CrystalMine, ElectronicsFactory, ShieldGenerator, OrbitalBattery, JumpGate, GasExtractor, Shipyard, Bridge }
    public enum CommandKind { PlaceBuilding, PlaceRoad, RemoveRoad, CancelConstruction, DemolishBuilding,
        SetBuildingEnabled, SetBuildingPriority, SetPaused, SetTimeScale,
        RecruitUnit, MoveUnit, AttackTarget, HoldPosition, RetreatUnit, AttackPosition, ResupplyUnit, RepairTarget, BuildShip, FlyShip, GuardPlanet, EscortShip, Colonize, StartResearch, SetSupplyPolicy, AssignFreight, CancelFreight, SetAutoSupply, SetTradeRoute, MoveShipPosition,
        AttackShip, RetreatShip, RepairShip, BuildWarship, LoadTroop, UnloadTroop, LandTransport, LaunchTransport, LoadShipSupplies, EstablishBeachhead, CaptureBuilding, OrbitalBombard, RestoreHeadquarters, ProposeTreaty, AcceptTreaty, RejectTreaty, WithdrawTreaty, TerminateTreaty, BreachTreaty, DeclareWar, DispatchTrade, PledgeShip, StartJointOperation, CancelJointOperation, ActivateGate, Surrender, MineAsteroid, ConnectSupply, CancelRecruitUnit, WorkshopService, JumpSystem, CancelShipBuild, SalvageCargo, PatrolShip, StopShipPatrol, PatrolUnit, ScanSignal, SetFreightSafety, InstallShipShield }
    public enum ShipmentPhase { Loading, InTransit, Unloading, Returning, Recovering,
        BuilderOutbound, Building, BuilderReturning }
    public enum RelationKind { Peace, War }

    [DataContract, Serializable]
    public sealed class FactionState
    {
        [DataMember] public int Id;
        [DataMember] public string Name;
        [DataMember] public bool IsPlayer;
        [DataMember] public FactionStatus Status;
        [DataMember] public ResearchState Research = new ResearchState();
    }

    [DataContract, Serializable]
    public sealed class FactionRelation
    {
        [DataMember] public int FirstId;
        [DataMember] public int SecondId;
        [DataMember] public RelationKind Relation;
    }

    [DataContract, Serializable]
    public sealed class CommandResult
    {
        [DataMember] public long CommandId;
        [DataMember] public long Tick;
        [DataMember] public bool Success;
        [DataMember] public string Code;
        [DataMember] public string Message;
    }

    [DataContract, Serializable]
    public sealed class SimulationEvent
    {
        [DataMember] public long Id;
        [DataMember] public long Tick;
        [DataMember] public int FactionId;
        [DataMember] public int PlanetId;
        [DataMember] public long EntityId;
        [DataMember] public string Code;
        [DataMember] public string Message;
    }

    [DataContract, Serializable]
    public struct GridCell
    {
        [DataMember] public int X;
        [DataMember] public int Y;
        public GridCell(int x, int y) { X = x; Y = y; }
    }

    public struct SimPoint
    {
        public double X;
        public double Y;
        public double Z;
        public SimPoint(double x, double y, double z=0) { X=x; Y=y; Z=z; }
        public double LengthSquared => X*X+Y*Y+Z*Z;
        public double Length => Math.Sqrt(LengthSquared);
        public static SimPoint operator +(SimPoint a,SimPoint b) => new SimPoint(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
        public static SimPoint operator -(SimPoint a,SimPoint b) => new SimPoint(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
        public static SimPoint operator *(SimPoint a,double k) => new SimPoint(a.X*k,a.Y*k,a.Z*k);
        public static double Dot(SimPoint a,SimPoint b) => a.X*b.X+a.Y*b.Y+a.Z*b.Z;
    }

    [DataContract, Serializable]
    public sealed class SimCommand
    {
        [DataMember] public long Id;
        [DataMember] public int IssuerId = 1;
        [DataMember] public CommandKind Kind;
        [DataMember] public int PlanetId;
        [DataMember] public int X;
        [DataMember] public int Y;
        [DataMember] public BuildingKind Building;
        [DataMember(EmitDefaultValue=false)] public SurfaceSite Site;
        [DataMember] public long TargetId;
        [DataMember] public int IntValue;
        [DataMember(EmitDefaultValue=false)] public int? GroundField;
        [DataMember(EmitDefaultValue=false)] public int InfantrySlot;
        [IgnoreDataMember] internal FieldMoveBatch FieldBatch;
        [DataMember(EmitDefaultValue=false)] internal long FieldGroupId;
        [DataMember(EmitDefaultValue=false)] public double? Speed;
        [DataMember] public bool BoolValue;
        [DataMember] public long ActorId;
        [DataMember] public long DestinationId;
        [DataMember] public int Amount, Minimum, Reserve;
        [DataMember] public TreatyTerms Terms;
    }

    [DataContract, Serializable]
    public sealed partial class GameState
    {
        [DataMember] public int Version = SaveCodec.CurrentVersion;
        [DataMember(EmitDefaultValue=false)] public long? CelestialEpochTick=0;
        [DataMember(EmitDefaultValue=false)] public double? CelestialOffsetSeconds=0;
        [OnDeserialized] private void RestoreCelestialEpoch(StreamingContext context)
        {
            // Previous saves advanced both clocks at the astronomical rate.
            if(!CelestialEpochTick.HasValue)CelestialEpochTick=Tick;
            if(!CelestialOffsetSeconds.HasValue)
            {
                double epoch=CelestialEpochTick.Value*Definitions.TickSeconds;
                double time=Tick*Definitions.TickSeconds+(Version<=8?0:Accumulator);
                double previous=epoch+(time-epoch)*OrbitalMotion.CelestialRate;
                CelestialOffsetSeconds=previous-time*OrbitalMotion.CelestialSecondsPerGameSecond;
            }
        }
        [DataMember] public List<AsteroidBelt> AsteroidBelts = new List<AsteroidBelt>();
        [DataMember] public List<AsteroidState> Asteroids = new List<AsteroidState>();
        [DataMember] public int SpaceMinedOre;
        [DataMember] public bool DiplomacyScenario;
        [DataMember(EmitDefaultValue=false)] public string ScenarioTitle;
        [DataMember] public List<TreatyState> Treaties=new List<TreatyState>();
        [DataMember] public List<EvacuationState> Evacuations=new List<EvacuationState>();
        [DataMember] public List<DiplomacyEvent> DiplomacyEvents=new List<DiplomacyEvent>();
        [DataMember] public List<GateProject> GateProjects=new List<GateProject>();
        [DataMember] public List<int> Winners=new List<int>();
        [DataMember] public bool AiScenario;
        [DataMember] public List<AiState> ComputerFactions = new List<AiState>();
        [DataMember] public bool InvasionTestFixture;
        [DataMember] public List<BeachheadState> Beachheads = new List<BeachheadState>();
        [DataMember] public List<ShipState> Ships = new List<ShipState>();
        [DataMember] public List<TradeRoute> Routes = new List<TradeRoute>();
        [DataMember] public List<SpaceSighting> SpaceSightings = new List<SpaceSighting>();
        [DataMember] public int[] SpaceLostTotals = new int[Definitions.ResourceCount];
        [DataMember] public bool SpaceTestFixture;
        [DataMember] public bool MilitaryTestFixture;
        [DataMember] public int Seed;
        [DataMember] public long Tick;
        [DataMember] public long NextEntityId = 100;
        [DataMember] public long NextCommand = 1;
        [DataMember] public bool Paused;
        [DataMember] public double TimeScale = Definitions.DefaultGameSpeed;
        [DataMember] public double Accumulator;
        [DataMember] public int PlayerFactionId = 1;
        [DataMember] public long NextEventId = 1;
        [DataMember] public List<FactionState> Factions = new List<FactionState>();
        [DataMember] public List<FactionRelation> Relations = new List<FactionRelation>();
        [DataMember] public List<CommandResult> CommandResults = new List<CommandResult>();
        [DataMember] public List<SimulationEvent> Events = new List<SimulationEvent>();
        [DataMember] public List<PlanetState> Planets = new List<PlanetState>();
        [DataMember] public List<SimCommand> PendingCommands = new List<SimCommand>();
        [DataMember] public List<long> ProcessedCommandIds = new List<long>();
        [DataMember] public string LastMessage = "Kolonie bereit. Transporter suchen selbst ihren Weg. Baue Energieversorgung und Erzverarbeitung.";
    }

    [DataContract, Serializable]
    public sealed class PlanetState
    {
        [IgnoreDataMember] internal bool InsideTick;
        [IgnoreDataMember] internal long? RouteTerrainHash,RouteStructuralTerrainHash;
        [IgnoreDataMember] internal int TerrainSeed;
        [DataMember(EmitDefaultValue=false)] public Dictionary<int,GroundSceneryState> Scenery;
        [DataMember(EmitDefaultValue=false)] public int SceneryRevision,SceneryTopology;
        [IgnoreDataMember] internal Dictionary<int,GlobeDirection[]> TreeNormals;
        [DataMember] public int Id;
        [DataMember] public string Name;
        [DataMember] public int ParentId = -1;
        [DataMember] public int OwnerId;
        [DataMember(EmitDefaultValue=false)] public int SolarCatalogueId;
        public SolarBody Solar => SolarBody.Get(SolarCatalogueId);
        [DataMember] public double OrbitRadius; // tactical chart units
        [DataMember(EmitDefaultValue=false)] public double OrbitSemiMajorAxisKm;
        [DataMember] public double OrbitPeriodSeconds;
        [DataMember] public double OrbitPhase;
        [DataMember] public double OrbitEccentricity;
        [DataMember] public double OrbitPeriapsis;
        [DataMember] public PlanetKind Kind;
        [DataMember] public int Width = 28;
        [DataMember] public int Height = 22;
        // Terrain: 0 = ground/platform airspace, 1 = rock, 2 = ore, 3 = crystal, 4 = open water.
        [DataMember] public int[] Terrain;
        [DataMember] public int[] OreRemaining;
        [DataMember] public int AtmosphericHydrogen;
        [DataMember] public bool[] Roads;
        [DataMember] public List<BuildingState> Buildings = new List<BuildingState>();
        [DataMember] public List<DeliveryOrder> Deliveries = new List<DeliveryOrder>();
        [DataMember] public List<ShipmentState> Shipments = new List<ShipmentState>();
        [DataMember] public List<GroundTrailState> Trails = new List<GroundTrailState>();
        [DataMember] public int EnergyProduced;
        [DataMember] public int EnergyUsed;
        [DataMember] public int WorkersTotal = 16;
        [DataMember] public int WorkersUsed;
        [DataMember] public int Population = 16;
        [DataMember] public int HousingCapacity = 16;
        [DataMember] public double Productivity = 1;
        [DataMember] public double FoodDemandPerMinute;
        [DataMember] public int FoodConsumedTotal;
        [DataMember] public int FoodProducedTotal;
        [DataMember] public double FoodShortageSeconds;
        [DataMember] public double PopulationGrowthProgress;
        [DataMember] public double FoodDebt;
        [DataMember] public double EnergyStored;
        [DataMember] public double EnergyCapacity;
        [DataMember] public int[] ProducedTotals = new int[Definitions.ResourceCount];
        [DataMember] public int[] ConsumedTotals = new int[Definitions.ResourceCount];
        [DataMember] public int[] RecoveredTotals = new int[Definitions.ResourceCount];
        [DataMember] public int[] LostTotals = new int[Definitions.ResourceCount];
        [DataMember] public List<UnitState> Units = new List<UnitState>();
        [DataMember(EmitDefaultValue=false)] public List<SurfaceSurvey> Surveys;
        [DataMember] public List<SightingState> Sightings = new List<SightingState>();
        [DataMember] public List<GatePermission> GatePermissions = new List<GatePermission>();
    }

    [DataContract, Serializable]
    public sealed class BuildingState
    {
        // Zero inherits strategic ownership until a contested occupation fixes a local owner.
        [DataMember] public int OwnerId;
        [DataMember] public int CapturingFaction;
        [DataMember] public double CaptureProgress;
        [DataMember] public long RestoreWorkerId;
        [DataMember] public double RestoreProgress;
        [DataMember] public long Id;
        [DataMember] public int PlanetId;
        [DataMember] public int X;
        [DataMember] public int Y;
        [DataMember] public BuildingKind Kind;
        [DataMember(EmitDefaultValue=false)] public SurfaceSite Site;
        [DataMember] public bool Built;
        [DataMember(EmitDefaultValue=false)] public bool AccessBlocked;
        [DataMember] public bool ConstructionStarted;
        [DataMember] public double BuildProgress;
        [DataMember] public bool CycleActive;
        [DataMember] public double CycleProgress;
        [DataMember] public int ProductionReservedSpace;
        [DataMember] public int[] Inventory = new int[Definitions.ResourceCount];
        [DataMember] public int[] ReservedOutgoing = new int[Definitions.ResourceCount];
        [DataMember] public int[] ReservedIncoming = new int[Definitions.ResourceCount];
        [DataMember] public string Status = "Baustelle";
        [DataMember] public bool Enabled = true;
        [DataMember] public int Priority = 1;
        [DataMember] public bool Deconstructing;
        [DataMember] public int CapacityOverride;
        [DataMember] public double EnergyStored;
        [DataMember] public int ReservedReturnSpace;
        [DataMember(EmitDefaultValue=false)] public List<long> Couriers;
        [DataMember(EmitDefaultValue=false)] public long NextCourierExitTick;
        [DataMember] public int LegacyCapacityAllowance;
        [DataMember] public bool PowerBlocked;
        [DataMember] public double Health = 160;
        [DataMember] public bool Destroyed;
        [DataMember] public bool Operational;
        [DataMember] public int Ammunition;
        [DataMember] public double FireCooldown;
        [DataMember(EmitDefaultValue=false)] public double TurretYaw;
        public double PreviousTurretYaw;
        public long LastTraverseTick;
        [DataMember] public int RecruitKind = -1;
        [DataMember(EmitDefaultValue=false)] public List<UnitKind> RecruitQueue;
        [DataMember] public bool RecruitPaid;
        [DataMember] public double RecruitProgress;
        [DataMember] public int ShipBuildKind = -1;
        [DataMember(EmitDefaultValue=false)] public List<ShipKind> ShipQueue;
        [DataMember] public bool ShipBuildPaid;
        [DataMember] public double ShipBuildProgress;
        [DataMember] public SupplyPolicy Supply = new SupplyPolicy();
    }

    [DataContract, Serializable]
    public sealed class DeliveryOrder
    {
        [DataMember] public long Id;
        [DataMember] public long SourceId;
        [DataMember] public long TargetId;
        [DataMember] public ResourceKind Resource;
        [DataMember] public int Amount;
    }

    [DataContract, Serializable]
    public sealed class ShipmentState
    {
        [IgnoreDataMember] internal int ChartWidth, ChartHeight;
        [IgnoreDataMember] internal PlanetState World;
        [IgnoreDataMember] internal List<GridCell> SampledPath;
        [IgnoreDataMember] internal GridCell SampledStart;
        [IgnoreDataMember] internal SimPoint[] Lane;
        [IgnoreDataMember] internal CourierCourse Course;
        [DataMember(EmitDefaultValue=false)] private CourierCourse FreeCourse
        {
            get => Course!=null && SampledPath==Path && Path.Count>1 && SampledStart.Equals(Path[0]) ? Course : null;
            set => Course=value;
        }
        // A lane depends on which obstacles existed when this trip was planned.
        // Persist its geometry so loading in front of a temporary barrier is exact.
        [DataMember(EmitDefaultValue=false)] private SimPoint[] DrivingLane
        {
            get => Path!=null && Path.Count>1 && SampledPath==Path && SampledStart.Equals(Path[0]) ? Lane : null;
            set => Lane=value;
        }
        [OnDeserialized] private void RestoreLane(StreamingContext context)
        {
            DrivingSampleTick=-1;
            if((Lane==null && Course==null) || Path==null || Path.Count==0)return;
            SampledPath=Path;SampledStart=Path[0];
        }
        internal void ReverseDrivingPath(bool retrace)
        {
            DrivingSampleTick=-1;YieldingToCourier=0;
            bool reuse=retrace && Path.Count>1 && Path==SampledPath && Path[0].Equals(SampledStart);
            Course=reuse?Course?.Reversed():null;
            if(reuse && Lane!=null)Array.Reverse(Lane);
            else Lane=null;
            Path.Reverse();
            SampledPath=reuse?Path:null;
            if(reuse)SampledStart=Path[0];
        }
        public ShipmentState() {}
        public ShipmentState(PlanetState planet) { World=planet; ChartWidth=planet.Width; ChartHeight=planet.Height; }
        [DataMember(EmitDefaultValue=false)] public long CourierId;
        [DataMember(EmitDefaultValue=false)] public long HomeId;
        [DataMember(EmitDefaultValue=false)] public bool ApproachingSource;
        [DataMember] public long Id;
        [DataMember] public long SourceId;
        [DataMember] public long TargetId;
        [DataMember] public ResourceKind Resource;
        [DataMember] public int Amount;
        [DataMember] public ShipmentPhase Phase;
        [DataMember] public List<GridCell> Path = new List<GridCell>();
        [DataMember] public double DistanceTravelled;
        [DataMember] public double PhaseProgress;
        [DataMember(EmitDefaultValue=false)] internal long? BlockedSince;
        [IgnoreDataMember] internal long? FailedTopology, ReturnAttemptTopology;
        [DataMember] public bool RecoveryReserved;
        [DataMember] public bool RouteBlocked;
        [DataMember] public GroundTrafficState Traffic;
        [DataMember] public bool Airborne;
        [DataMember] public bool BuilderTurnPending;
        [DataMember(EmitDefaultValue=false)] public GroundSteering Steering;
        [DataMember] public bool RoadEntryCentered;
        [IgnoreDataMember] internal long DrivingSampleTick=-1;
        [IgnoreDataMember] internal SimPoint PreviousDrivePoint,CurrentDrivePoint;
        [DataMember(EmitDefaultValue=false)] internal long YieldingToCourier;
        [DataMember] public double PassingOffset;
    }
}
