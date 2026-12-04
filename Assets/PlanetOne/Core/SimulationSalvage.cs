using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed class WreckContact
    {
        public long Id;
        public int[] Available;
    }

    public sealed partial class GameSimulation
    {
        public bool IsWreckVisible(int faction, ShipState wreck)
        {
            return wreck.Destroyed && wreck.WreckCargo != null && State.Ships.Contains(wreck) &&
                SpacePointVisible(faction, new SimPoint(wreck.X, wreck.Y));
        }

        public WreckContact GetWreckContact(int faction, ShipState wreck)
        {
            return IsWreckVisible(faction, wreck) ? ObserveWreck(wreck) : null;
        }

        private WreckContact ObserveWreck(ShipState wreck)
        {
            var available = (int[])wreck.WreckCargo.Clone();
            foreach (var ship in State.Ships)
            {
                var job = ship.Freight;
                if (job != null && job.WreckId == wreck.Id) available[(int)job.Resource] -= job.Amount;
            }
            return new WreckContact { Id = wreck.Id, Available = available };
        }

        private void ApplySalvage(SimCommand command)
        {
            var ship = ActiveShip(command.ActorId);
            var wreck = State.Ships.Find(s => s.Id == command.TargetId);
            var port = FindBuilding(command.DestinationId);
            int resource = command.IntValue, capacity = Definitions.Ships[(int)ShipKind.Salvager].Capacity;
            string error = null;
            if (ship == null || ship.Kind != ShipKind.Salvager || ship.OwnerId != command.IssuerId ||
                ship.Freight != null || Total(ship.Cargo) != 0 || ShipPledged(ship.Id))
                error = "Ein freies eigenes Bergungsschiff auswählen.";
            else if (wreck == null || !IsWreckVisible(ship.OwnerId, wreck)) error = "Kein Wrack im Sensorbereich.";
            else if (!PortOwned(port, ship.OwnerId) || port.PlanetId != command.PlanetId) error = "Eigenen Zielhafen auswählen.";
            else if (resource < 0 || resource >= Definitions.ResourceCount || command.Amount < 1 || command.Amount > capacity)
                error = "Ungültige Bergungsladung.";
            else
            {
                int amount = Math.Min(command.Amount, Math.Min(ObserveWreck(wreck).Available[resource], FreeSpace(port)));
                if (amount == 0) error = "Keine freie Wrackladung oder kein Platz am Zielhafen.";
                else
                {
                    port.ReservedIncoming[resource] += amount;
                    ship.Freight = new FreightJob { WreckId = wreck.Id, TargetId = port.Id, Resource = (ResourceKind)resource, Amount = amount };
                    ship.Order = ShipOrder.Freight;
                    ResetSpaceDestination(ship);
                }
            }
            Report(command, error == null, error == null ? "SalvageAccepted" : "InvalidSalvage", error ?? "Bergung und Rücktransport beauftragt.");
        }

        private void TickWreckPickup(ShipState ship, FreightJob job)
        {
            var wreck = State.Ships.Find(s => s.Id == job.WreckId);
            int resource = (int)job.Resource;
            if (wreck == null || wreck.WreckCargo == null || wreck.WreckCargo[resource] < job.Amount ||
                !PortOwned(FindBuilding(job.TargetId), ship.OwnerId))
            {
                CancelFreight(ship);
                return;
            }
            ship.Status = "Anflug auf Wrack #" + wreck.Id;
            if (!MoveShip(ship, new SimPoint(wreck.X, wreck.Y))) return;
            job.Phase = FreightPhase.Loading;
            job.Progress += Definitions.TickSeconds;
            ship.Status = "Birgt " + job.Amount + " " + Definitions.ResourceName(job.Resource);
            if (job.Progress + 1e-8 < job.Amount * Definitions.SpaceTransferSeconds) return;
            wreck.WreckCargo[resource] -= job.Amount;
            if (Total(wreck.WreckCargo) == 0) wreck.WreckCargo = null;
            State.SpaceLostTotals[resource] -= job.Amount;
            ship.Cargo[resource] += job.Amount;
            job.WreckId = 0;
            job.Phase = FreightPhase.Deliver;
            job.Progress = 0;
            ResetSpaceDestination(ship);
        }
    }

    public static partial class SaveCodec
    {
        private static void ValidateWrecks(GameState state, Dictionary<long, ShipState> ships)
        {
            var available = new Dictionary<long, int[]>();
            var outstanding = new long[Definitions.ResourceCount];
            foreach (var ship in state.Ships)
            {
                if (ship.WreckCargo == null) continue;
                Goods(ship.WreckCargo);
                long total = 0;
                for (int r = 0; r < outstanding.Length; r++) { outstanding[r] += ship.WreckCargo[r]; total += ship.WreckCargo[r]; }
                Require(ship.Destroyed && ship.TransportPhase == TransportPhase.Space && total > 0 &&
                    total <= Definitions.Ships[(int)ship.Kind].Capacity, "Ungültige Wrackladung.");
                available.Add(ship.Id, (int[])ship.WreckCargo.Clone());
            }
            for (int r = 0; r < outstanding.Length; r++)
                Require(outstanding[r] <= state.SpaceLostTotals[r], "Wrackladung übersteigt den tatsächlichen Verlust.");
            foreach (var ship in ships.Values)
            {
                var job = ship.Freight;
                if (job == null || job.WreckId == 0) continue;
                int[] goods;
                Require(available.TryGetValue(job.WreckId, out goods) && goods[(int)job.Resource] >= job.Amount, "Wrackladung fehlt oder ist mehrfach reserviert.");
                goods[(int)job.Resource] -= job.Amount;
            }
        }
    }
}
