using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract, Serializable]
    public sealed class JumpFlight
    {
        [DataMember] public long Departed;
        [DataMember] public ShipState Ship;
    }

    public sealed partial class GameState
    {
        // The home system owns the snapshot. Each departure list owns its ships until arrival.
        [DataMember(EmitDefaultValue=false)] public GameState LinkedSystem;
        [DataMember(EmitDefaultValue=false)] public List<JumpFlight> JumpFlights;
        internal GameState SnapshotRoot;

        internal IEnumerable<ShipState> ShipsIncludingTransit()
        {
            foreach (var ship in Ships) yield return ship;
            if (JumpFlights != null) foreach (var flight in JumpFlights) yield return flight.Ship;
        }
    }

    public sealed partial class GameSimulation
    {
        public const int JumpTravelTicks = 240;
        public const int JumpPortPlanet = 1;
        private readonly GameSimulation homeSystem;
        public GameSimulation OtherSystem { get; private set; }
        public GameSimulation HomeSystem => homeSystem ?? this;
        public string SystemName => homeSystem!=null?"Vesper":State.Mission==MissionId.FirstHarvest && FindPlanet(1)?.SolarCatalogueId==399?"Sol":"Helia";

        private GameSimulation(GameState local, GameSimulation home)
        {
            State = local;
            InitializeSurfaceSurveys();
            homeSystem = home;
            OtherSystem = home;
            local.SnapshotRoot = home.State;
        }

        public static GameSimulation CreateJumpScenario(int seed)
        {
            var home = CreateJumpSector(seed, true, 100);
            var away = CreateJumpSector(unchecked(seed * 1664525 + 1013904223), false, home.NextEntityId);
            var orbit = OrbitalMotion.Position(home.Planets[0], 0);
            var ship = new ShipState { Id=away.NextEntityId++, Kind=ShipKind.Freighter, OwnerId=1,
                Crew=Definitions.Ships[(int)ShipKind.Freighter].Crew, X=orbit.X, Y=orbit.Y,
                TargetPlanetId=JumpPortPlanet, StationPlanetId=JumpPortPlanet, Status="Am Sprunghafen bereit" };
            home.Ships.Add(ship);
            home.LinkedSystem = away;
            home.NextEntityId = away.NextEntityId;
            var game = new GameSimulation(home);
            game.UpdateSpaceKnowledge();
            game.OtherSystem.UpdateSpaceKnowledge();
            return game;
        }

        private static GameState CreateJumpSector(int seed, bool home, long nextId)
        {
            var state = new GameState { Seed=seed, NextEntityId=nextId, JumpFlights=new List<JumpFlight>() };
            var faction = new FactionState { Id=1, Name="Expeditionsflotte", IsPlayer=true };
            foreach (var tech in Definitions.Technologies) faction.Research.Completed.Add(tech.Id);
            state.Factions.Add(faction);
            var rng = new Random(seed);
            var colony = CreatePlanet(state,JumpPortPlanet,home?"Aster":"Lumen",-1,1,
                (home?10:7)+rng.NextDouble()*2,rng.NextDouble()*OrbitalMotion.Tau,home?PlanetKind.Temperate:PlanetKind.Desert);
            state.Planets.Add(colony);
            state.Planets.Add(CreatePlanet(state,2,home?"Nereid":"Rime",-1,0,18+rng.NextDouble()*3,rng.NextDouble()*OrbitalMotion.Tau));
            state.Planets.Add(CreatePlanet(state,3,home?"Khepri":"Taris",2,0,2+rng.NextDouble(),rng.NextDouble()*OrbitalMotion.Tau));
            state.Planets[2].Terrain[9*state.Planets[2].Width+13]=3;
            AsteroidGeneration.Populate(state);
            foreach (var kind in new[]{BuildingKind.SolarPlant,BuildingKind.JumpGate,BuildingKind.Spaceport})
            {
                var b = new BuildingState { Id=state.NextEntityId++, PlanetId=colony.Id, Kind=kind, X=5+colony.Buildings.Count, Y=7,
                    Health=Definitions.BuildingHealth(kind), Built=true, Operational=true };
                if (kind==BuildingKind.Spaceport && home) b.Inventory[(int)ResourceKind.Metal]=36;
                colony.Buildings.Add(b);
            }
            state.LastMessage="Sprungverbindung Helia–Vesper. Öffne Flotte → Sprungverbindung für den ersten Transport.";
            return state;
        }

        private BuildingState JumpGate(int owner)
        {
            var colony=FindPlanet(JumpPortPlanet);
            return colony.Buildings.Find(b=>b.Kind==BuildingKind.JumpGate && b.Built && b.Enabled && b.Operational &&
                !b.Destroyed && !b.Deconstructing && BuildingOwner(colony,b)==owner);
        }

        public string JumpError(int owner, long actor, int resource, int amount)
        {
            if (OtherSystem==null) return "In diesem Szenario gibt es keine Sprungverbindung.";
            var ship=ActiveShip(actor);
            if (ship==null || ship.OwnerId!=owner || ship.Kind==ShipKind.OrbitalYard || ship.TransportPhase!=TransportPhase.Space)
                return "Ein eigenes flugfähiges Schiff auswählen.";
            if (JumpGate(owner)==null || OtherSystem.JumpGate(owner)==null) return "Beide Sprungtore müssen in Betrieb sein.";
            if (!AtPlanetDock(ship,JumpPortPlanet)) return "Zuerst den Sprunghafen auf "+FindPlanet(JumpPortPlanet).Name+" anfliegen.";
            if (ship.Rocket!=null || ship.Freight!=null || ship.Mining!=null || ship.AutoSupply || State.Routes.Exists(r=>r.ShipId==actor && r.Enabled))
                return "Laufenden Transport-, Abbau- oder Routenauftrag zuerst beenden.";
            if (amount<0 || resource<0 || resource>=Definitions.ResourceCount || amount>Definitions.Ships[(int)ship.Kind].Capacity-Total(ship.Cargo))
                return "Ungültige Ladung oder zu wenig freier Frachtraum.";
            if (amount>0 && JumpLoadingPort(owner,resource,amount)==null) return "Betriebsfähige Startrampe mit freier Ware benötigt.";
            return null;
        }

        private BuildingState JumpLoadingPort(int owner,int resource,int amount)
        {
            return FindPlanet(JumpPortPlanet).Buildings.Find(b=>PortOwned(b,owner) && b.Enabled && b.Operational &&
                b.Inventory[resource]-b.ReservedOutgoing[resource]>=amount);
        }

        private void ApplyJump(SimCommand command)
        {
            string error=JumpError(command.IssuerId,command.ActorId,command.IntValue,command.Amount);
            if (error!=null) { Report(command,false,"JumpUnavailable",error); return; }
            var ship=ActiveShip(command.ActorId);
            ClearAutoCombat(ship);
            if (command.Amount>0)
            {
                StartJumpRocket(ship,JumpLoadingPort(ship.OwnerId,command.IntValue,command.Amount),command.IntValue,command.Amount);
                Report(command,true,"JumpLoading","Transportrakete belädt das Sprungschiff.");
                return;
            }
            DepartJump(ship);
            Report(command,true,"JumpDeparted","Sprung nach "+OtherSystem.SystemName+" begonnen.");
        }

        private void StartJumpRocket(ShipState ship,BuildingState port,int resource,int amount)
        {
            int packed=Math.Min(amount,CargoRocket.Capacity);
            StartRocket(ship,port,RocketMission.Jump,RocketManifest(resource,packed));
            ship.Rocket.RemainingJumpLoad=amount-packed;
            port.ReservedOutgoing[resource]+=amount-packed;
        }

        private void DepartJump(ShipState ship)
        {
            State.Routes.RemoveAll(r=>r.ShipId==ship.Id);
            foreach (var escort in State.Ships)
                if (escort.Order==ShipOrder.Escort && escort.EscortId==ship.Id)
                { escort.Order=ShipOrder.Hold; escort.EscortId=0; }
            ResetSpaceDestination(ship);
            ship.TargetPlanetId=0; ship.EscortId=0; ship.CombatTargetId=0;
            ship.VelocityX=0; ship.VelocityY=0; ship.Altitude=0; ship.VerticalVelocity=0; ship.Order=ShipOrder.Hold; ship.Status="Im Sprung";
            State.Ships.Remove(ship);
            State.JumpFlights.Add(new JumpFlight { Ship=ship, Departed=State.Tick });
        }

        private void ArriveJumpFlights()
        {
            var flights=State.JumpFlights;
            for (int i=0;i<flights.Count;)
            {
                var flight=flights[i];
                var ship=flight.Ship;
                SimPoint exit;
                if (State.Tick-flight.Departed<JumpTravelTicks || !OtherSystem.TrySpaceSpawn(ship.Kind,ship.OwnerId,
                    OtherSystem.GetOrbitPosition(JumpPortPlanet),out exit)) { i++; continue; }
                flights.RemoveAt(i);
                var anchor=OtherSystem.GetOrbitPosition(JumpPortPlanet);
                ship.X=exit.X; ship.Y=exit.Y; ship.Altitude=exit.Z; ship.StationAltitude=exit.Z; ship.TrafficAnchorAltitude=exit.Z; ship.TargetPlanetId=JumpPortPlanet;
                ship.StationPlanetId=JumpPortPlanet; ship.StationOffsetX=exit.X-anchor.X; ship.StationOffsetY=exit.Y-anchor.Y;
                ship.TrafficGoalSet=true; ship.TrafficAnchorX=anchor.X; ship.TrafficAnchorY=anchor.Y;
                ship.TrafficOffsetX=ship.StationOffsetX; ship.TrafficOffsetY=ship.StationOffsetY;
                ship.Status="Im Zielorbit angekommen";
                OtherSystem.State.Ships.Add(ship);
                string message=Definitions.Ships[(int)ship.Kind].Name+" #"+ship.Id+" ist in "+OtherSystem.SystemName+" angekommen.";
                OtherSystem.Emit(ship.OwnerId,JumpPortPlanet,ship.Id,"JumpArrived",message);
                State.LastMessage=OtherSystem.State.LastMessage=message;
                OtherSystem.UpdateSpaceKnowledge();
            }
        }
    }
}
