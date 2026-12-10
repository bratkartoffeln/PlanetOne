using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    public enum TransportPhase { Space, Descending, Landed, Ascending }
    public sealed partial class GameState
    {
        [DataMember(EmitDefaultValue=false)] public List<SpaceMissile> Missiles;
    }

    [DataContract, Serializable]
    public sealed class SpaceMissile
    {
        [DataMember] public int Owner;
        [DataMember] public long Target;
        [DataMember] public SimPoint Position, Velocity;
        public SimPoint PreviousPosition { get; internal set; }
        public bool HasPreviousPosition { get; internal set; }
        [DataMember] public double Remaining;
        [DataMember(EmitDefaultValue=false)] public double? RangeLeft;
    }
    public sealed partial class ShipState
    {
        [DataMember] public double Health = 100;
        [DataMember] public int Ammunition;
        [DataMember] public double Cooldown, ActionProgress;
        [DataMember] public long CombatTargetId;
        [DataMember(EmitDefaultValue=false)] public long AutoCombatTargetId;
        [DataMember(EmitDefaultValue=false)] public SimPoint? CombatOrigin;
        [DataMember(EmitDefaultValue=false)] public int CombatOriginPlanetId;
        [DataMember] public TransportPhase TransportPhase;
        [DataMember] public int LandingX, LandingY;
        [DataMember] public int ProductionKind = -1;
        [DataMember(EmitDefaultValue=false)] public List<ShipKind> ShipQueue;
        [DataMember] public double ProductionProgress;
        [DataMember] public bool ProductionPaid;
        [DataMember] public List<UnitState> Troops = new List<UnitState>();
    }
    [DataContract, Serializable]
    public sealed class BeachheadState
    {
        [DataMember] public long Id;
        [DataMember] public int OwnerId, PlanetId, X, Y;
        [DataMember] public int Food, Parts;
        [DataMember] public double Progress;
        [DataMember] public double Health = 100;
        [DataMember] public bool Destroyed;
    }
    public sealed class SpaceWeaponDefinition
    {
        public readonly double Health, Range, Interval;
        public readonly int Damage, Ammo;
        public SpaceWeaponDefinition(double health, double range, int damage, double interval, int ammo)
        { Health=health; Range=range; Damage=damage; Interval=interval; Ammo=ammo; }
    }
    public static partial class Definitions
    {
        public const double MissileFlightRange=3.25;
        public const double FleetContactRange=5, FleetPursuitRange=6.5;
        public const double PortRepairRadius=1.35;
        public const int PortRepairTicks=80, PortRepairPoints=6;
        public const double TransitionSeconds=8, CaptureSeconds=8, CaptureRadius=2.5, OrbitalRadius=3;
        public const double ShieldRadius=3, BombardSeconds=6, BeachheadSeconds=6;
        public const int TroopCapacity=4, BeachheadParts=4;
        public static readonly SpaceWeaponDefinition[] SpaceWeapons = {
            new SpaceWeaponDefinition(100,0,0,1,0), new SpaceWeaponDefinition(160,0,0,1,0),
            new SpaceWeaponDefinition(100,0,0,1,0), new SpaceWeaponDefinition(400,0,0,1,0),
            new SpaceWeaponDefinition(100,1,4,1,24), new SpaceWeaponDefinition(140,1.5,14,1,32),
            new SpaceWeaponDefinition(240,2,20,1.2,40), new SpaceWeaponDefinition(140,2.5,35,2.5,16),
            new SpaceWeaponDefinition(180,0,0,1,0), new SpaceWeaponDefinition(120,0,0,1,0)
        };
    }
}
