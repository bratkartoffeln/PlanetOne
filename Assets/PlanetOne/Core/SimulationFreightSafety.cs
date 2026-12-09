using System;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        // Use the entry into the range circle, so a large weapons envelope can
        // block the course before a closer ship with shorter-range weapons.
        private ShipState FreightThreat(ShipState ship, SimPoint goal, double clearance)
        {
            double dx = goal.X - ship.X, dy = goal.Y - ship.Y;
            double length = Math.Sqrt(dx * dx + dy * dy);
            double firstEntry = double.MaxValue;
            ShipState first = null;
            foreach (var contact in State.Ships)
            {
                var weapon = Definitions.SpaceWeapons[(int)contact.Kind];
                if (weapon.Damage == 0 || !OccupiesSpace(contact) || !AtWar(ship.OwnerId, contact.OwnerId)) continue;
                double radius = weapon.Range + clearance;
                double x = contact.X - ship.X, y = contact.Y - ship.Y;
                double along = length > 0 ? (x * dx + y * dy) / length : 0;
                double offsetSquared = Math.Max(0, x * x + y * y - along * along);
                if (offsetSquared >= radius * radius) continue;
                double halfChord = Math.Sqrt(radius * radius - offsetSquared);
                double entry = Math.Max(0, along - halfChord);
                if (along + halfChord < 0 || entry > length || entry > firstEntry) continue;
                if (along <= 0 && Distance(contact.X, contact.Y, goal) >= radius) continue;
                if ((entry == firstEntry && first != null && contact.Id >= first.Id) || !IsShipVisible(ship.OwnerId, contact)) continue;
                first = contact;
                firstEntry = entry;
            }
            return first;
        }

        private bool HasFreightEscort(ShipState ship)
        {
            foreach (var escort in State.Ships)
                if (escort.Order == ShipOrder.Escort && escort.EscortId == ship.Id &&
                    OccupiesSpace(escort) && !AtWar(ship.OwnerId, escort.OwnerId) &&
                    Definitions.SpaceWeapons[(int)escort.Kind].Damage > 0 && escort.Ammunition > 0 &&
                    Distance(ship.X, ship.Y, escort.X, escort.Y) <= Definitions.OrbitalRadius &&
                    IsShipVisible(ship.OwnerId, escort)) return true;
            return false;
        }

        private bool AdjustFreightCourse(ShipState ship, SimPoint destination)
        {
            if (ship.Safety == FreightSafety.Proceed) return false;
            var threat = FreightThreat(ship, destination, .65);
            if (threat == null) return false;
            string status;
            if (ship.Safety == FreightSafety.WaitForEscort)
            {
                if (HasFreightEscort(ship)) return false;
                status = "Feindkontakt · wartet auf bewaffnete Eskorte";
            }
            else
            {
                double radius = Definitions.SpaceWeapons[(int)threat.Kind].Range + .65;
                status = "Hafenkurs bedroht · wartet auf freie Passage";
                if (Distance(threat.X, threat.Y, destination) > radius)
                {
                    double x = ship.X - threat.X, y = ship.Y - threat.Y;
                    double distance = Math.Sqrt(x * x + y * y);
                    double side = x * (destination.Y - threat.Y) - y * (destination.X - threat.X) >= 0 ? 1 : -1;
                    double turn = Math.Acos(Math.Min(1, radius / Math.Max(.001, distance))) + .32;
                    for (int attempt = 0; attempt < 2; attempt++, side = -side)
                    {
                        double angle = Math.Atan2(y, x) + side * turn;
                        var waypoint = new SimPoint(threat.X + (radius + .5) * Math.Cos(angle),
                            threat.Y + (radius + .5) * Math.Sin(angle));
                        if (Distance(0, 0, waypoint) < SafeStarRadius || FreightThreat(ship, waypoint, 0) != null) continue;
                        AdvanceSpaceTraffic(ship, waypoint, true);
                        ship.Status = "Umfliegt aufgeklärten Feindkontakt";
                        return true;
                    }
                }
            }
            if (!spaceMoved.Contains(ship.Id)) BrakeFlight(ship);
            ship.Status = status;
            return true;
        }
    }
}
