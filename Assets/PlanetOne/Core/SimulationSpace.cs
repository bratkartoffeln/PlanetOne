using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        public BuildingState FindBuilding(long id)
        { foreach (var p in State.Planets) { var b = p.Buildings.Find(v => v.Id == id); if (b != null) return b; } return null; }
        public bool HasTechnology(int faction, Technology technology)
        {
            foreach (var owner in State.Factions)
                if (owner.Id == faction) return owner.Research.Completed.Contains(technology);
            return false;
        }
        private double ResearchWorkRate(int faction, Technology technology)
        { return HasTechnology(faction,technology) ? Definitions.SpecializedWorkRate : 1; }
        public string BuildingTechnologyError(BuildingKind kind, int faction)
        {
            if(kind==BuildingKind.JumpGate && !HasTechnology(faction,Technology.Sensors)) return "Sprungtor benötigt fortgeschrittene Sensoren.";
            if (kind == BuildingKind.CrystalMine && !HasTechnology(faction, Technology.CrystalMining)) return "Forschung Kristallabbau fehlt.";
            if (kind == BuildingKind.ElectronicsFactory && !HasTechnology(faction, Technology.Electronics)) return "Forschung Elektronik fehlt.";
            return null;
        }
        public string ResearchError(int faction, Technology technology)
        {
            if (!Enum.IsDefined(typeof(Technology), technology)) return "Unbekannte Technologie.";
            var owner=State.Factions.Find(f=>f.Id==faction);
            if(owner==null || !owner.Research.IsRevealed(technology))return "Unbekannte Technologie.";
            if (HasTechnology(faction, technology)) return "Bereits erforscht.";
            foreach (var requirement in Definitions.Technologies[(int)technology].Prerequisites)
                if (!HasTechnology(faction, requirement)) return "Voraussetzung: " + Definitions.Technologies[(int)requirement].Name;
            return null;
        }
        private bool PortOwned(BuildingState b, int owner)
        { return b != null && b.Kind == BuildingKind.Spaceport && b.Built && !b.Deconstructing && !b.Destroyed && BuildingOwner(FindPlanet(b.PlanetId),b) == owner; }
        private void ApplySpace(SimCommand c)
        {
            var p = FindPlanet(c.PlanetId); var b = FindBuilding(c.TargetId);
            var ship = State.Ships.Find(s => s.Id == c.ActorId && s.OwnerId == c.IssuerId && !s.Destroyed && !s.Consumed);
            string error = null;
            if (c.Kind == CommandKind.StartResearch)
            {
                var research = State.Factions.Find(f => f.Id == c.IssuerId).Research;
                error = ResearchError(c.IssuerId, (Technology)c.IntValue);
                if (b == null || b.Kind != BuildingKind.Laboratory || !b.Built || b.Destroyed || b.Deconstructing || BuildingOwner(FindPlanet(b.PlanetId),b) != c.IssuerId) error = "Eigenes fertiges Labor benötigt.";
                else if (research.Active >= 0 && research.Active != c.IntValue) error = "Laufende Forschung zuerst abschließen.";
                if (error == null) { research.Active = c.IntValue; research.LaboratoryId = b.Id; research.Status = "Material wird angeliefert"; }
            }
            else if (c.Kind == CommandKind.SetSupplyPolicy)
            {
                if (!PortOwned(b, c.IssuerId)) error = "Eigener Raumhafen benötigt.";
                else if (c.IntValue < 0 || c.IntValue >= Definitions.ResourceCount || c.Minimum < 0 || c.Amount < c.Minimum || c.Amount > 200 || c.Reserve < 0 || c.Reserve > 200 || c.X < 0 || c.X > 2) error = "Ungültige Versorgungswerte.";
                else { int r = c.IntValue; b.Supply.Minimum[r] = c.Minimum; b.Supply.Target[r] = c.Amount; b.Supply.ExportReserve[r] = c.Reserve; b.Supply.Priority[r] = c.X; }
            }
            else if (ship == null) error = "Eigenes aktives Schiff benötigt.";
            else if (ship.Kind == ShipKind.OrbitalYard || ship.TransportPhase != TransportPhase.Space) error = "Station oder gelandeter Träger kann keinen Raumflugauftrag ausführen.";
            else if (c.Kind == CommandKind.SetFreightSafety)
            {
                if (ship.Kind != ShipKind.Freighter || !Enum.IsDefined(typeof(FreightSafety), c.IntValue)) error = "Frachter und gültige Sicherheitsregel benötigt.";
                else ship.Safety = (FreightSafety)c.IntValue;
            }
            else if (c.Kind == CommandKind.CancelFreight)
            { CancelFreight(ship); ship.AutoSupply = false; foreach (var route in State.Routes) if (route.ShipId == ship.Id) route.Enabled = false; }
            else if (c.Kind == CommandKind.SetAutoSupply)
            { if (ship.Kind != ShipKind.Freighter) error = "Frachter benötigt."; else { ship.AutoSupply = c.BoolValue; foreach (var route in State.Routes) if (route.ShipId == ship.Id) route.Enabled = false; } }
            else if (c.Kind == CommandKind.AssignFreight || c.Kind == CommandKind.SetTradeRoute)
            {
                var target = p.Buildings.Find(v => PortOwned(v, c.IssuerId));
                if (!PortOwned(b, c.IssuerId) || target == null || b.PlanetId == p.Id || c.IntValue < 0 || c.IntValue >= Definitions.ResourceCount || c.Amount <= 0 || c.Amount > Definitions.Ships[0].Capacity || ship.Kind != ShipKind.Freighter)
                    error = "Gültige eigene Häfen, Ware und Frachtmenge benötigt.";
                else if (c.Kind == CommandKind.SetTradeRoute)
                {
                    State.Routes.RemoveAll(r => r.ShipId == ship.Id);
                    State.Routes.Add(new TradeRoute { Id = State.NextEntityId++, ShipId = ship.Id, SourceId = b.Id, TargetId = target.Id, Resource = (ResourceKind)c.IntValue, Amount = c.Amount });
                    ship.AutoSupply = false;
                }
                else if (!TryFreight(ship, b, target, c.IntValue, c.Amount)) error = "Kein freier Frachter, exportierbarer Bestand oder Zielplatz.";
            }
            else if (ship.Freight != null || ship.Mining != null || Total(ship.Cargo) > 0 && ship.Kind != ShipKind.ColonyShip && ship.Kind != ShipKind.LandingTransport) error = "Frachtauftrag zuerst abschließen oder abbrechen.";
            else if (c.Kind == CommandKind.Colonize) error = Colonize(ship, p);
            else if (c.Kind == CommandKind.StopShipPatrol)
            {
                if(ship.Order!=ShipOrder.Patrol)error="Das Schiff hat keine aktive Patrouille.";
                else { ship.Order=ShipOrder.Hold;ship.Status="Patrouille beendet"; }
            }
            else if (c.Kind == CommandKind.MoveShipPosition || c.Kind == CommandKind.PatrolShip)
            {
                double limit=OrbitalMotion.ChartBoundary(State);
                if(c.IntValue < -1 || c.IntValue > 1)error="Ungültige Überflugrichtung.";
                else if (Math.Abs((long)c.X) > limit || Math.Abs((long)c.Y) > limit) error = "Flugziel außerhalb des Sternsystems.";
                else if(c.Kind==CommandKind.PatrolShip)
                {
                    if(Distance(ship.X,ship.Y,new SimPoint(c.X,c.Y))<1)error="Einen weiter entfernten Wendepunkt wählen.";
                    else if((double)c.X*c.X+(double)c.Y*c.Y<SafeStarRadius*SafeStarRadius)error="Den Wendepunkt außerhalb der Sonnenkorona wählen.";
                    else if(State.Routes.Exists(r=>r.ShipId==ship.Id && r.Enabled))error="Zuerst die feste Frachtroute beenden.";
                    else
                    {
                        ship.PatrolStartX=ship.X;ship.PatrolStartY=ship.Y;ship.PatrolReturning=false;
                        ship.GoalX=c.X;ship.GoalY=c.Y;ship.Order=ShipOrder.Patrol;ship.AutoSupply=false;
                    }
                }
                else { ship.GoalX = c.X; ship.GoalY = c.Y; ship.Order = ShipOrder.MovePosition; ship.AutoSupply = false; }
            }
            else if (c.Kind == CommandKind.FlyShip || c.Kind == CommandKind.GuardPlanet)
            {
                if (!IsPlanetKnown(c.IssuerId, p.Id)) error = "Zielwelt ist unbekannt.";
                else { ship.Order = c.Kind == CommandKind.FlyShip ? ShipOrder.Fly : ShipOrder.Guard; ship.TargetPlanetId = p.Id; ship.AutoSupply = false; }
            }
            else if (c.Kind == CommandKind.EscortShip)
            {
                var target = State.Ships.Find(s => s.Id == c.TargetId && (s.OwnerId == c.IssuerId || SharesSensors(c.IssuerId,s.OwnerId) || State.Treaties.Exists(t=>TreatyLive(t)&&t.Terms.Kind==TreatyKind.JointOperation&&t.Terms.EscortTarget==s.Id&&t.Terms.Members.Contains(c.IssuerId))) && !s.Destroyed && !s.Consumed);
                if (target == null || target.Id == ship.Id || EscortCycle(ship.Id, target)) error = "Ungültiges Eskortziel.";
                else { ship.Order = ShipOrder.Escort; ship.EscortId = target.Id; ship.AutoSupply = false; }
            }
            else error = "Unbekannter Raumbefehl.";
            if (error == null && ship != null && ship.Order == ShipOrder.Patrol &&
                (c.Kind == CommandKind.SetTradeRoute || c.Kind == CommandKind.SetAutoSupply && c.BoolValue))
            {
                ship.Order = ShipOrder.Hold;
                ship.Status = "Wartet auf Frachtauftrag";
                ResetSpaceDestination(ship);
            }
            else if(error==null && ship!=null && c.Kind!=CommandKind.SetAutoSupply && c.Kind!=CommandKind.Colonize && c.Kind!=CommandKind.SetFreightSafety)
            {
                ResetSpaceDestination(ship);
                ship.PassageSide=c.Kind==CommandKind.MoveShipPosition || c.Kind==CommandKind.PatrolShip?c.IntValue:0;
                ClearAutoCombat(ship);
            }
            Report(c, error == null, error == null ? "SpaceOrderAccepted" : "InvalidSpaceOrder", error ?? "Auftrag angenommen.");
        }
        private bool EscortCycle(long ownId, ShipState target)
        {
            var seen = new HashSet<long> { ownId };
            while (target != null) { if (!seen.Add(target.Id)) return true; target = target.Order == ShipOrder.Escort ? State.Ships.Find(s => s.Id == target.EscortId) : null; }
            return false;
        }
        public string ValidateColonization(ShipState ship,PlanetState p)
        {
            if(ship==null || ship.Destroyed || ship.Consumed || ship.Kind!=ShipKind.ColonyShip)return "Kolonieschiff benötigt.";
            if(p==null || p.OwnerId!=0 || p.Buildings.Count!=0)return "Unbesiedelte Welt benötigt.";
            if(ship.Crew!=Definitions.Ships[(int)ShipKind.ColonyShip].Crew)return "Vollständige Gründungsbesatzung benötigt.";
            for(int resource=0;resource<Definitions.ResourceCount;resource++)
                if(ship.Cargo[resource]<Definitions.Ships[(int)ShipKind.ColonyShip].ColonyCargo[resource])return "Vollständige reale Gründungsausrüstung benötigt.";
            if(!IsPlanetVisible(ship.OwnerId,p.Id))return "Zielwelt zuerst erkunden.";
            if(!AtPlanetDock(ship,p.Id))return "Kolonieschiff muss den Zielorbit erreichen.";
            if(p.Terrain[6*p.Width+8]!=0)return "Gründungsfläche ist blockiert.";
            return null;
        }

        private string Colonize(ShipState ship, PlanetState p)
        {
            var issue=ValidateColonization(ship,p);
            if(issue!=null)return issue;
            int x = 8, y = 6;
            var headquarters = new BuildingState { Id = State.NextEntityId++, PlanetId = p.Id, Kind = BuildingKind.Headquarters, Built = true, X = x, Y = y, Health = Definitions.BuildingHealth(BuildingKind.Headquarters), Inventory = (int[])ship.Cargo.Clone() };
            headquarters.Site=SurfaceSite.SnapWithinSample(p,x,y);
            p.OwnerId = ship.OwnerId; p.Population = ship.Crew; p.HousingCapacity = 16; p.WorkersTotal = (int)(p.Population * Definitions.WorkforceFraction);
            p.Buildings.Add(headquarters);
            if(!PlanetEnvironment.Airborne(p)) {
            for (int rx = 2; rx <= 15; rx++) if (p.Terrain[6 * p.Width + rx] == 0 && rx != x) p.Roads[6 * p.Width + rx] = true;
            for (int ry = 2; ry <= 11; ry++) if (p.Terrain[ry * p.Width + x] == 0 && ry != y) p.Roads[ry * p.Width + x] = true;
            }
            ship.Cargo = new int[Definitions.ResourceCount]; ship.Crew = 0; ship.Consumed = true; ship.Order = ShipOrder.Hold; ship.Status = "In Kolonie umgewandelt";
            Emit(ship.OwnerId, p.Id, ship.Id, "ColonyFounded", "Kolonie auf " + p.Name + " gegründet; Schiff und Ausrüstung wurden übertragen.");
            return null;
        }
        private void PlanSpaceInputs(PlanetState p, BuildingState b)
        {
            if(b.Kind!=BuildingKind.Spaceport && b.Kind!=BuildingKind.Laboratory)return;
            var desired=ShipBuildStock(b.ShipBuildKind,b.ShipBuildPaid,b.ShipQueue,StorageCapacity(b));
            if(b.ShipBuildKind>=0 && !b.ShipBuildPaid && b.ShipQueue!=null && b.ShipQueue.Count>0)
                PlanProductionInputs(p,b,Definitions.Ships[b.ShipBuildKind].Cost);
            var research = State.Factions.Find(f => f.Id == p.OwnerId).Research;
            if (research.Active >= 0 && research.LaboratoryId == b.Id && !research.Paid)
                for (int r = 0; r < Definitions.ResourceCount; r++) desired[r] = Math.Max(desired[r], Definitions.Technologies[research.Active].Cost[r]);
            if (b.Kind == BuildingKind.Spaceport)
            {
                foreach (var yard in State.Ships)
                    if (!yard.Destroyed && yard.Kind == ShipKind.OrbitalYard && yard.OwnerId == BuildingOwner(p,b) && yard.TargetPlanetId == p.Id)
                    {
                        var stock=ShipBuildStock(yard.ProductionKind,yard.ProductionPaid,yard.ShipQueue,Definitions.Ships[(int)yard.Kind].Capacity);
                        for(int r=0;r<desired.Length;r++)
                        {
                            int incoming=yard.Rocket!=null && yard.Rocket.Loaded && yard.Rocket.Mission==RocketMission.Yard?yard.Rocket.Manifest[r]:0;
                            int net=stock[r]-yard.Cargo[r]-incoming;
                            if((yard.ProductionKind<0 || yard.ProductionPaid) && r==(int)ResourceKind.Parts)net=Math.Max(8,net);
                            desired[r]=Math.Max(desired[r],net);
                        }
                    }
            }
            for(int r=0;r<desired.Length;r++)
            {
                int wanted=desired[r];
                if(b.Kind==BuildingKind.Spaceport)wanted=Math.Max(wanted,b.Supply.Target[r]);
                if(wanted>0)PlanInput(p,b,r,wanted);
            }
        }
        private bool Pay(PlanetState p, BuildingState b, int[] cost)
        {
            for (int r = 0; r < Definitions.ResourceCount; r++) if (b.Inventory[r] - b.ReservedOutgoing[r] < cost[r]) return false;
            for (int r = 0; r < Definitions.ResourceCount; r++) { b.Inventory[r] -= cost[r]; p.ConsumedTotals[r] += cost[r]; }
            return true;
        }
        private void TickSpace()
        {
            BeginSpaceTrafficTick();
            foreach (var p in State.Planets) foreach (var b in p.Buildings)
            {
                if (!b.Operational || b.Deconstructing || b.ShipBuildKind < 0) continue;
                var d = Definitions.Ships[b.ShipBuildKind];
                if (!b.ShipBuildPaid)
                {
                    if (p.Population - d.Crew < 4) { b.Status = "Zu wenig Besatzung; vier Bewohner bleiben zurück"; continue; }
                    if (!Pay(p, b, d.Cost)) { b.Status = "Wartet auf Schiffsmaterial"; continue; }
                    p.Population -= d.Crew; p.WorkersTotal = Math.Min(p.WorkersTotal, p.Population); p.WorkersUsed = Math.Min(p.WorkersUsed, p.WorkersTotal); b.ShipBuildPaid = true;
                }
                b.ShipBuildProgress += Definitions.TickSeconds * p.Productivity * Definitions.ProductionRate(b); b.Status = "Schiffsbau " + (int)(100 * b.ShipBuildProgress / d.Seconds) + "%";
                if (b.ShipBuildProgress + 0.0000001 < d.Seconds) continue;
                SimPoint pos;
                if(!TrySpaceSpawn((ShipKind)b.ShipBuildKind,p.OwnerId,GetOrbitPosition(p.Id),out pos))
                {b.ShipBuildProgress=d.Seconds;b.Status="Schiff fertig; wartet auf freien Ausflug";continue;}
                State.Ships.Add(new ShipState { Id = State.NextEntityId++, OwnerId = p.OwnerId, Kind = (ShipKind)b.ShipBuildKind, X = pos.X, Y = pos.Y, Altitude=pos.Z, Crew = d.Crew, Cargo = (int[])d.ColonyCargo.Clone(), TargetPlanetId = p.Id, Order = ShipOrder.Guard, Health = Definitions.SpaceWeapons[b.ShipBuildKind].Health });
                for (int r = 0; r < Definitions.ResourceCount; r++) p.ConsumedTotals[r] -= d.ColonyCargo[r];
                b.ShipBuildKind = NextShipBuild(b.ShipQueue); b.ShipBuildPaid = false; b.ShipBuildProgress = 0; b.Status = "Schiff fertiggestellt";
            }
            foreach (var f in State.Factions)
            {
                var research = f.Research; if (research.Active < 0) continue;
                var b = FindBuilding(research.LaboratoryId);
                if (b == null || b.Deconstructing || BuildingOwner(FindPlanet(b.PlanetId),b) != f.Id) { research.Status = "Forschung pausiert: neues Labor zuweisen"; continue; }
                if (!b.Operational) { research.Status = "Forschung pausiert: " + b.Status; continue; }
                var d = Definitions.Technologies[research.Active];
                if (!research.Paid) { if (!Pay(FindPlanet(b.PlanetId), b, d.Cost)) { research.Status = "Versuchsmaterial wird angeliefert"; continue; } research.Paid = true; }
                research.Progress += Definitions.TickSeconds * FindPlanet(b.PlanetId).Productivity * Definitions.ProductionRate(b); research.Status = d.Name + " " + (int)(100 * research.Progress / d.Seconds) + "%";
                if (research.Progress + 0.0000001 < d.Seconds) continue;
                research.Completed.Add(d.Id); research.Active = -1; research.Paid = false; research.Progress = 0; research.Status = d.Name + " freigeschaltet";
                Emit(f.Id, b.PlanetId, b.Id, "ResearchCompleted", research.Status);
            }
            var occupiedBerths = new HashSet<long>();
            AssignFleetContacts();
            evadingMissiles.Clear();
            foreach (var ship in State.Ships)
            {
                if (ship.Destroyed || ship.Consumed) continue;
                if (ship.Kind == ShipKind.OrbitalYard || ship.TransportPhase != TransportPhase.Space) continue;
                if (TryEvadeMissile(ship)) continue;
                if (ship.Rocket != null) { MoveShip(ship, GetOrbitPosition(ship.Rocket.PlanetId)); continue; }
                if (ship.Mining != null) { TickMining(ship); continue; }
                if (ship.Order == ShipOrder.ScanSignal) { TickSignalScan(ship); continue; }
                if (ship.Freight == null && (ship.Kind == ShipKind.Freighter || ship.Kind == ShipKind.Salvager) && Total(ship.Cargo) > 0) RecoverCargo(ship);
                if (ship.Freight == null && Total(ship.Cargo) == 0)
                {
                    var route = State.Routes.Find(r => r.ShipId == ship.Id && r.Enabled);
                    if (route != null && !TryFreight(ship, FindBuilding(route.SourceId), FindBuilding(route.TargetId), (int)route.Resource, route.Amount)) ship.Status = "Route wartet: Quellbestand, Exportreserve oder Zielplatz";
                    else if (route == null && ship.AutoSupply) PlanAutomaticFreight(ship);
                }
                if (ship.Freight != null) { TickFreight(ship, occupiedBerths); continue; }
                if (ship.AutoCombatTargetId != 0) continue;
                if(ship.CombatOrigin.HasValue)
                {
                    ship.Status="Kehrt zur Ausgangsposition zurück";
                    if(MoveShip(ship,CombatReturnPoint(ship)))
                    {ClearAutoCombat(ship);ResetSpaceDestination(ship);ship.Status="Ausgangsposition erreicht";}
                    continue;
                }
                if(ship.Order==ShipOrder.Patrol)
                {
                    const string inbound = "Patrouille · zum Ausgangspunkt", outbound = "Patrouille · zum Wendepunkt";
                    ship.Status = ship.PatrolReturning ? inbound : outbound;
                    if(MoveShip(ship,ship.PatrolDestination))
                    {
                        ship.PatrolReturning=!ship.PatrolReturning;
                        ship.Status = ship.PatrolReturning ? inbound : outbound;
                        ResetSpaceDestination(ship);
                    }
                }
                else if (ship.Order == ShipOrder.MovePosition)
                {
                    ship.Status = "Freier Flug / Erkundung";
                    if (MoveShip(ship, new SimPoint(ship.GoalX, ship.GoalY))) { ship.Order = ShipOrder.Hold; ship.Status = "Position erreicht"; }
                }
                else if (ship.Order == ShipOrder.Fly || ship.Order == ShipOrder.Guard)
                {
                    ship.Status = ship.Order == ShipOrder.Fly ? "Flug zu " + FindPlanet(ship.TargetPlanetId).Name : "Bewacht " + FindPlanet(ship.TargetPlanetId).Name;
                    var orbit=GetOrbitPosition(ship.TargetPlanetId);
                    // A stationary guard already in the local orbit holds its current berth.
                    if(ship.Order==ShipOrder.Guard && !ship.TrafficGoalSet && (ship.FlightPosition-orbit).Length<=Definitions.OrbitalRadius)
                    {
                        ship.TrafficGoalSet=true;ship.TrafficAnchorX=orbit.X;ship.TrafficAnchorY=orbit.Y;
                        ship.TrafficOffsetX=ship.X-orbit.X;ship.TrafficOffsetY=ship.Y-orbit.Y;
                    }
                    bool arrived=MoveShip(ship,orbit);
                    if (ship.Order == ShipOrder.Fly && arrived) { ship.Order = ShipOrder.Guard; ship.Status = "Ziel erreicht"; }
                }
                else if (ship.Order == ShipOrder.Escort)
                {
                    var target = State.Ships.Find(s => s.Id == ship.EscortId && !s.Destroyed && !s.Consumed && (s.OwnerId == ship.OwnerId || SharesSensors(ship.OwnerId,s.OwnerId) || State.Treaties.Exists(t=>TreatyLive(t)&&t.Terms.Kind==TreatyKind.JointOperation&&t.Terms.EscortTarget==s.Id&&t.Terms.Members.Contains(ship.OwnerId))));
                    if (target == null) { ship.Order = ShipOrder.Hold; ship.Status = "Eskortziel nicht verfügbar"; }
                    else { MoveShip(ship, target.FlightPosition); ship.Status = "Eskortiert Schiff " + target.Id; }
                }
            }
            UpdateSpaceKnowledge();
        }
        private static double Distance(double x, double y, SimPoint target) { return Math.Sqrt((x - target.X) * (x - target.X) + (y - target.Y) * (y - target.Y)); }
        private bool MoveShip(ShipState ship, SimPoint target)
        {
            return MoveShipWithTraffic(ship,target);
        }
        private bool TryFreight(ShipState ship, BuildingState source, BuildingState target, int resource, int requested)
        {
            if (ship.Kind != ShipKind.Freighter || ship.Freight != null || ship.Mining != null || Total(ship.Cargo) != 0 || !PortOwned(source, ship.OwnerId) || !PortOwned(target, ship.OwnerId) || source.PlanetId == target.PlanetId) return false;
            int available = source.Inventory[resource] - source.ReservedOutgoing[resource] - source.Supply.ExportReserve[resource];
            int amount = Math.Min(Math.Min(requested, Definitions.Ships[(int)ship.Kind].Capacity), Math.Min(available, FreeSpace(target)));
            if (amount <= 0) return false;
            source.ReservedOutgoing[resource] += amount; target.ReservedIncoming[resource] += amount;
            ship.Freight = new FreightJob { SourceId = source.Id, TargetId = target.Id, Resource = (ResourceKind)resource, Amount = amount };
            ResetSpaceDestination(ship);ship.Order = ShipOrder.Freight; return true;
        }
        private void PlanAutomaticFreight(ShipState ship)
        {
            for (int priority = 2; priority >= 0; priority--) foreach (var p in State.Planets) foreach (var target in p.Buildings)
            {
                if (!PortOwned(target, ship.OwnerId)) continue;
                for (int r = 0; r < Definitions.ResourceCount; r++)
                {
                    int stock = target.Inventory[r] + target.ReservedIncoming[r];
                    if (stock < target.Supply.Minimum[r]) target.Supply.Replenishing[r] = true;
                    if (stock >= target.Supply.Target[r]) target.Supply.Replenishing[r] = false;
                    if (!target.Supply.Replenishing[r] || target.Supply.Priority[r] != priority) continue;
                    foreach (var sourcePlanet in State.Planets) foreach (var source in sourcePlanet.Buildings)
                        if (TryFreight(ship, source, target, r, target.Supply.Target[r] - stock)) return;
                    ship.Status = "Versorgungsbedarf: " + p.Name + " / " + Definitions.ResourceName((ResourceKind)r) + "; exportierbarer Bestand fehlt";
                }
            }
        }
        private void TickFreight(ShipState ship, HashSet<long> berths)
        {
            var job = ship.Freight;
            if (job.WreckId != 0) { TickWreckPickup(ship, job); return; }
            var source = FindBuilding(job.SourceId); var target = FindBuilding(job.TargetId);
            bool collecting = job.Phase <= FreightPhase.Loading;
            if (!(job.TreatyId>0?TradePortValid(job,target,false):PortOwned(target, ship.OwnerId)) || collecting && !(job.TreatyId>0?TradePortValid(job,source,true):PortOwned(source, ship.OwnerId))) { CancelFreight(ship); ship.Status = "Hafen verloren; Fracht bleibt an Bord"; return; }
            var port = collecting ? source : target;
            var destination = GetOrbitPosition(port.PlanetId);
            if (ship.Kind == ShipKind.Freighter && AdjustFreightCourse(ship, destination)) return;
            bool arrived = MoveShip(ship, destination);
            ship.Status = (collecting ? "Abholung: " : "Lieferung: ") + FindPlanet(port.PlanetId).Name + " / " + job.Amount + " " + Definitions.ResourceName(job.Resource);
            if (!arrived) return;
            if (!port.Operational) { ship.Status = "Hafentransfer pausiert: " + port.Status; return; }
            if (PadBusy(port) || !berths.Add(port.Id)) { ship.Status = "Wartet auf freie Startrampe"; return; }
            job.Phase = collecting ? FreightPhase.Loading : FreightPhase.Unloading;
            job.Progress = 0;
            StartRocket(ship,port,collecting ? RocketMission.Export : RocketMission.Import,RocketManifest((int)job.Resource,job.Amount));
        }
        private void CancelFreight(ShipState ship, bool carrierLost=false)
        {
            bool launchedExport = ship.Rocket != null && ship.Rocket.Mission==RocketMission.Export && ship.Rocket.Loaded;
            AbortRocket(ship,carrierLost);
            ResetSpaceDestination(ship);
            CancelMining(ship);
            var job = ship.Freight;
            if (job != null)
            {
                if(job.TreatyId>0){var treaty=State.Treaties.Find(t=>t.Id==job.TreatyId);if(treaty!=null)treaty.Reason="Lieferung unterbrochen; geladene Ware bleibt beim Lieferanten und kehrt physisch zurück";}
                var source = FindBuilding(job.SourceId); var target = FindBuilding(job.TargetId); int r = (int)job.Resource;
                if (!launchedExport && source != null && job.Phase <= FreightPhase.Loading) source.ReservedOutgoing[r] -= job.Amount;
                if (target != null) target.ReservedIncoming[r] -= job.Amount;
            }
            ship.Freight = null; ship.Order = ShipOrder.Hold; ship.Status = Total(ship.Cargo) > 0 ? "Fracht gesichert; sucht eigenen Rücknahmehafen" : "Auftrag abgebrochen";
        }
        private void RecoverCargo(ShipState ship)
        {
            for (int r = 0; r < Definitions.ResourceCount; r++) if (ship.Cargo[r] > 0)
            {
                BuildingState nearest = null; double best = double.MaxValue;
                foreach (var p in State.Planets) foreach (var port in p.Buildings)
                    if (PortOwned(port, ship.OwnerId) && FreeSpace(port) >= ship.Cargo[r])
                    { double distance = Distance(ship.X, ship.Y, GetOrbitPosition(p.Id)); if (distance < best) { best = distance; nearest = port; } }
                if (nearest == null) { ship.Status = "Fracht an Bord: kein eigener Hafen mit freiem Platz"; return; }
                nearest.ReservedIncoming[r] += ship.Cargo[r];
                ship.Freight = new FreightJob { SourceId = 0, TargetId = nearest.Id, Resource = (ResourceKind)r, Amount = ship.Cargo[r], Phase = FreightPhase.Deliver };
                ResetSpaceDestination(ship);ship.Order = ShipOrder.Freight; return;
            }
        }
        public void DestroyShip(long shipId)
        {
            var ship = State.Ships.Find(s => s.Id == shipId); if (ship == null || ship.Destroyed || ship.Consumed) return;
            CancelFreight(ship,true);
            if (ship.TransportPhase == TransportPhase.Space && ship.FlightPosition.LengthSquared >= CoronaRadius*CoronaRadius && Total(ship.Cargo) > 0)
                ship.WreckCargo = (int[])ship.Cargo.Clone();
            for (int r = 0; r < Definitions.ResourceCount; r++) { State.SpaceLostTotals[r] += ship.Cargo[r]; ship.Cargo[r] = 0; }
            ship.Destroyed = true; ship.Crew = 0; ship.AutoSupply = false; ship.Status = "Zerstört";
            ship.Health = 0; ship.Order = ShipOrder.Hold;
            foreach (var troop in ship.Troops) { troop.Destroyed = true; troop.Health = 0; State.SpaceLostTotals[3] += troop.Parts; troop.Parts = 0; }
            ship.ShipQueue=null; ship.ProductionKind = -1; ship.ProductionPaid = false; ship.ProductionProgress = 0;
            foreach (var route in State.Routes) if (route.ShipId == ship.Id) route.Enabled = false;
        }
        private void CancelPortWork(PlanetState p, BuildingState b)
        {
            foreach (var ship in State.Ships) if (ship.Rocket != null && ship.Rocket.PortId == b.Id || ship.Mining != null && ship.Mining.PortId == b.Id || ship.Freight != null && (ship.Freight.SourceId == b.Id || ship.Freight.TargetId == b.Id)) CancelFreight(ship);
            if (b.ShipBuildPaid && b.ShipBuildKind >= 0)
            {
                var d = Definitions.Ships[b.ShipBuildKind];
                if (!b.Destroyed) { for (int r = 0; r < Definitions.ResourceCount; r++) { b.Inventory[r] += d.Cost[r]; p.ConsumedTotals[r] -= d.Cost[r]; } p.Population += d.Crew; }
            }
            b.ShipQueue=null; b.ShipBuildKind = -1; b.ShipBuildPaid = false; b.ShipBuildProgress = 0;
        }
        public bool IsPlanetVisible(int faction, int planetId)
        { var p = FindPlanet(planetId); return SharesSensors(faction,p.OwnerId) ||
            State.SpaceSightings.Exists(s=>s.FactionId==faction && s.PlanetId==planetId) || SpacePointVisible(faction,GetOrbitPosition(planetId)); }
        public bool IsPlanetKnown(int faction, int planetId)
        { return (FindPlanet(planetId)?.SolarCatalogueId??0)!=0 || State.Treaties.Exists(t=>TreatyLive(t)&&t.Terms.Members.Contains(faction)&&t.Terms.PlanetId==planetId) || IsPlanetVisible(faction, planetId) || State.SpaceSightings.Exists(s => s.FactionId == faction && s.PlanetId == planetId); }
        public bool IsShipVisible(int faction, ShipState ship)
          { return !ship.Destroyed && !ship.Consumed && ship.TransportPhase == TransportPhase.Space &&
                (OtherSystem==null || State.Ships.Contains(ship)) && (ship.OwnerId == faction || SpacePointVisible(faction, ship.FlightPosition)); }
        private bool SpacePointVisible(int faction, SimPoint point)
        {
            if(State.SpaceSurveys?.Find(map=>map.Faction==faction)?.Contains(point)==true)return true;
            foreach (var p in State.Planets) if (SharesSensors(faction,p.OwnerId) && (point-GetOrbitPosition(p.Id)).Length <= 6) return true;
            foreach (var s in State.Ships) if (SharesSensors(faction,s.OwnerId) && !s.Destroyed && !s.Consumed && (s.FlightPosition-point).Length <= Definitions.Ships[(int)s.Kind].Sight) return true;
            return false;
        }
        private void UpdateSpaceKnowledge()
        {
            DetectMineralSignal();
            foreach (var faction in State.Factions)
            {
                RecordSpaceSurvey(faction.Id);
                foreach (var p in State.Planets) if (IsPlanetVisible(faction.Id, p.Id))
                {
                    var sight = State.SpaceSightings.Find(v => v.FactionId == faction.Id && v.PlanetId == p.Id);
                    if (sight == null) { sight = new SpaceSighting { FactionId = faction.Id, PlanetId = p.Id }; State.SpaceSightings.Add(sight); }
                    sight.KnownOwnerId = p.OwnerId; sight.Tick = State.Tick; var point = GetOrbitPosition(p.Id); sight.X = point.X; sight.Y = point.Y;
                }
                foreach (var ship in State.Ships) if (ship.OwnerId != faction.Id && IsShipVisible(faction.Id, ship))
                {
                    var sight = State.SpaceSightings.Find(v => v.FactionId == faction.Id && v.ShipId == ship.Id);
                    if (sight == null) { sight = new SpaceSighting { FactionId = faction.Id, ShipId = ship.Id }; State.SpaceSightings.Add(sight); }
                    sight.KnownOwnerId = ship.OwnerId; sight.Kind = ship.Kind; sight.X = ship.X; sight.Y = ship.Y; sight.Altitude=ship.Altitude; sight.Tick = State.Tick;
                    State.SpaceSurveys.Find(m=>m.Faction==faction.Id).Remember(ship.FlightPosition);
                }
            }
        }
    }
}
