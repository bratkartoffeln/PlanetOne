using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        public bool AtWar(int a, int b)
        { return a != b && State.Relations.Exists(r => r.Relation == RelationKind.War &&
            ((r.FirstId == a && r.SecondId == b) || (r.FirstId == b && r.SecondId == a))); }

        private static double Distance(double ax, double ay, double bx, double by)
        { double x = ax - bx, y = ay - by; return Math.Sqrt(x * x + y * y); }
        private static bool Inside(PlanetState p, int x, int y)
        { return x >= 0 && y >= 0 && x < p.Width && y < p.Height; }

        public bool HasLineOfSight(PlanetState p, double ax, double ay, double bx, double by)
        {
            int pole;
            var start = HexGrid.CellAt(ax, ay); int startX = start.X, startY = start.Y;
            var a = HexGrid.ToWorld(ax, ay); var bWorld = PlanetGrid.Image(p,a,HexGrid.ToWorld(bx,by),out pole);
            int steps=(int)Math.Ceiling(Distance(a.X,a.Y,bWorld.X,bWorld.Y)*4);
            var end = HexGrid.CellAt(bx, by); int endX = end.X, endY = end.Y;
            for (int i = 1; i < steps; i++)
            {
                var sample = PlanetGrid.SightCell(p,a.X + (bWorld.X - a.X) * i / steps, a.Y + (bWorld.Y - a.Y) * i / steps,pole);
                int x = sample.X, y = sample.Y;
                if ((x == startX && y == startY) || (x == endX && y == endY)) continue;
                if (!Inside(p, x, y) || p.Terrain[y * p.Width + x] == 1 || p.Terrain[y*p.Width+x]==PlanetEnvironment.Woodland) return false;
                if (p.Buildings.Exists(b => !b.Destroyed && b.X == x && b.Y == y &&
                    (b.Kind == BuildingKind.Wall || b.Kind == BuildingKind.Gate))) return false;
            }
            return true;
        }

        private bool GroundSensorSees(PlanetState p,double ax,double ay,double x,double y,double range)
        {return PlanetGrid.Distance(p,ax,ay,x,y)<=range && HasLineOfSight(p,ax,ay,x,y);}

        public bool IsCellVisible(PlanetState p, int faction, double x, double y)
        {
            foreach (var u in p.Units)
                if (!u.Destroyed && SharesSensors(faction,u.OwnerId) && u.Layer == TargetLayer.Ground &&
                    GroundSensorSees(p,u.X,u.Y,x,y,Definitions.Get(u.Kind).Sight)) return true;
            foreach (var b in p.Buildings)
                    if (SharesSensors(faction,BuildingOwner(p,b)) && b.Built && !b.Destroyed && !b.Deconstructing && GroundSensorSees(p,b.X,b.Y,x,y,Definitions.BuildingSight)) return true;
            return false;
        }

        public bool CanSeeEntity(PlanetState p, int faction, long id)
        {
            var u = p.Units.Find(v => v.Id == id && !v.Destroyed);
            if (u != null) return u.OwnerId == faction || IsCellVisible(p, faction, u.X, u.Y);
            var b = p.Buildings.Find(v => v.Id == id && !v.Destroyed);
            return b != null && (faction == BuildingOwner(p,b) || IsCellVisible(p, faction, b.X, b.Y));
        }

        public bool CanTraverse(PlanetState p, int faction, UnitKind kind, int x, int y, long unitId=0)
        {
            if (!Inside(p,x,y) || LandingBlocksGround(p,x,y))return false;
            int terrain=p.Terrain[y*p.Width+x];
            if(kind==UnitKind.SurveyBoat)return Waterways.IsWater(terrain);
            if(terrain==1)return false;
            var building = p.Buildings.Find(b => b.X == x && b.Y == y && !b.Destroyed);
            if(Waterways.IsWater(terrain))return Waterways.OpenBridge(building);
            if (building == null) return true;
            if (building.Kind == BuildingKind.Gate && building.Built && !building.Deconstructing)
                return MayUseGroundGate(p,building,faction,unitId);
            // Friendly infantry may occupy completed civilian buildings for cover.
            return kind == UnitKind.Infantry && faction == BuildingOwner(p,building) && building.Built && !building.Deconstructing &&
                building.Kind < BuildingKind.Barracks;
        }

        private bool MayUseGroundGate(PlanetState p,BuildingState gate,int faction,long unitId)
        {
            int owner=BuildingOwner(p,gate);
            return faction==owner || State.Evacuations.Exists(e=>e.Guest==faction && e.PlanetId==p.Id && e.UntilTick>State.Tick && e.Units.Contains(unitId)) ||
                !AtWar(faction,owner) && (HasAccess(faction,owner,p.Id,AccessRight.MilitaryTransit) || p.GatePermissions.Exists(g=>g.GateId==gate.Id && g.FactionId==faction));
        }

        public List<SimCommand> PlanGroupMove(PlanetState p,int owner,IEnumerable<long> actors,int center)
        {
            var result=new List<SimCommand>();
            var grid=GeodesicGrid.ForPlacement(p);
            if(!grid.Contains(center))return result;
            var ids=new HashSet<long>(actors);
            var units=p.Units.FindAll(u=>ids.Contains(u.Id) && u.OwnerId==owner && !u.Destroyed && u.Layer==TargetLayer.Ground);
            if(units.Count==0)return result;
            var reserved=new Dictionary<int,int>();
            var unseated=new List<UnitState>();
            var fortifications=HasPlacedDefenses(p)?CargoTopology(p):null;
            var stands=units.Exists(FootSoldier)?fortifications??CargoTopology(p):null;
            void Reserve(int field,int slot)
            {
                reserved.TryGetValue(field,out int mask);
                reserved[field]=mask|(slot>=1 && slot<=3?1<<slot:14);
            }
            foreach(var u in p.Units)
            {
                if(ids.Contains(u.Id) || u.Destroyed || u.Layer!=TargetLayer.Ground ||
                    u.OwnerId!=owner && !CanSeeEntity(p,owner,u.Id))continue;
                int occupied=grid.Nearest(CourierCourse.Normal(p,GroundUnitPosition(u)));
                int slot=u.OwnerId==owner && FootSoldier(u)?u.InfantrySlot:0;
                if(stands!=null && u.OwnerId==owner && FootSoldier(u) && u.Order==UnitOrder.Hold && (slot==0 || u.GroundField!=occupied))
                    unseated.Add(u);
                else Reserve(occupied,u.GroundField==occupied?slot:0);
                if(u.OwnerId==owner && (u.Order==UnitOrder.Move || u.Order==UnitOrder.Retreat) && u.GroundField.HasValue)Reserve(u.GroundField.Value,slot);
            }
            foreach(var c in State.PendingCommands)
                if((c.Kind==CommandKind.MoveUnit || c.Kind==CommandKind.PatrolUnit) && c.PlanetId==p.Id && c.IssuerId==owner &&
                    !ids.Contains(c.ActorId) && c.GroundField.HasValue)Reserve(c.GroundField.Value,c.InfantrySlot);
            foreach(var u in unseated)
            {
                int occupied=grid.Nearest(CourierCourse.Normal(p,GroundUnitPosition(u)));
                reserved.TryGetValue(occupied,out int used);
                Reserve(occupied,ClosestFieldStand(p,grid,occupied,u,used,stands));
            }
            var origin=new Dictionary<long,GlobeDirection>();
            foreach(var u in units)origin[u.Id]=CourierCourse.Normal(p,GroundUnitPosition(u));
            units.Sort((a,b)=>a.Id.CompareTo(b.Id));
            var layer=new List<int>{center};var seen=new HashSet<int>{center};
            // Fill the innermost reachable ring first. At equal radius give the
            // field to the closest unit, independent of selection enumeration.
            int rings=3+(int)Math.Ceiling(Math.Sqrt(units.Count));
            for(int ring=0;ring<=rings && units.Count>0;ring++)
            {
                var next=new List<int>();
                foreach(int field in layer)
                {
                    for(int i=0;i<grid.Degree(field);i++){int n=grid.Neighbor(field,i);if(seen.Add(n))next.Add(n);}
                    reserved.TryGetValue(field,out int mask);
                    if(mask==14 || units.Count==0)continue;
                    var nrm=grid.Center(field);var cell=SurfaceSite.Cell(p,nrm);
                    var point=PlanetGeography.SurfacePoint(p,nrm);
                    while(mask!=14 && units.Count>0)
                    {
                        UnitState best=null;double nearest=double.MaxValue;int bestSlot=0;
                        foreach(var u in units)
                        {
                            if(FootSoldier(u))
                            {
                                int slot=ClosestFieldStand(p,grid,field,u,mask,stands);
                                if(slot!=0)
                                {
                                    var stand=FieldStand(p,grid,field,slot);
                                    double walk=origin[u.Id].SquaredDistance(stand);
                                    if(walk<nearest){best=u;nearest=walk;bestSlot=slot;}
                                }
                                continue;
                            }
                            if(mask!=0)continue;
                            double cost=origin[u.Id].SquaredDistance(nrm);
                            if(cost>=nearest)continue;
                            if(!PlanetEnvironment.TreesClear(p,cell,nrm,nrm,GroundUnitRadius(u.Kind)))continue;
                            if(fortifications!=null && FieldVehicle(u))
                            {
                                if(!VehicleLegClear(p,fortifications,u,nrm,nrm))continue;
                            }
                            else if(!CanTraverse(p,owner,u.Kind,cell.X,cell.Y,u.Id) || !GroundSegmentClear(p,u,GroundUnitPosition(u),point,false,true) &&
                                GroundPath(p,u,cell.X,cell.Y,false,false,false)==null)continue;
                            best=u;nearest=cost;bestSlot=0;
                        }
                        if(best==null)break;
                        units.Remove(best);result.Add(new SimCommand{Kind=CommandKind.MoveUnit,PlanetId=p.Id,IssuerId=owner,
                            ActorId=best.Id,X=cell.X,Y=cell.Y,GroundField=field,InfantrySlot=bestSlot});
                        mask|=bestSlot==0?14:1<<bestSlot;
                    }
                }
                layer=next;
            }
            if(fortifications!=null && result.Count>1)
            {
                var batch=new FieldMoveBatch();
                foreach(var command in result)command.FieldBatch=batch;
            }
            return result;
        }

        // Consecutive move orders to the same hex claim separate arrival cells.
        // Search over walkable terrain so an adjacent slot behind a wall is not assigned.
        private GridCell FormationDestination(PlanetState planet, UnitState unit, int x, int y)
        {
            var claimed = new HashSet<int>();
            foreach (var other in planet.Units)
            {
                if ((other.Kind==UnitKind.SurveyBoat)!=(unit.Kind==UnitKind.SurveyBoat) || other.Id == unit.Id || other.Destroyed || other.OwnerId != unit.OwnerId || other.Layer != TargetLayer.Ground) continue;
                if (other.Order == UnitOrder.Move)
                    claimed.Add(other.GoalY * planet.Width + other.GoalX);
            }
            if (!claimed.Contains(y * planet.Width + x)) return new GridCell(x,y);
            var start = HexGrid.CellAt(unit.X,unit.Y);
            var queue = new Queue<GridCell>();
            var seen = new HashSet<int> {start.Y * planet.Width + start.X};
            queue.Enqueue(start);
            var best = start;
            int bestDistance = int.MaxValue;
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                int distance = HexGrid.Steps(cell.X,cell.Y,x,y);
                if (distance < bestDistance && !claimed.Contains(cell.Y * planet.Width + cell.X) &&
                    GroundKnownCellFree(planet,unit,cell.X,cell.Y))
                {
                    best = cell;
                    bestDistance = distance;
                    if (distance == 1) break;
                }
                for (int d=0; d<6; d++)
                {
                    var next = PlanetGrid.Neighbor(planet,cell.X,cell.Y,d);
                    if (Inside(planet,next.X,next.Y) && GateEdgeOpen(planet,cell,next,unit.Kind==UnitKind.SurveyBoat) && seen.Add(next.Y * planet.Width + next.X) &&
                        CanTraverse(planet,unit.OwnerId,unit.Kind,next.X,next.Y,unit.Id)) queue.Enqueue(next);
                }
            }
            return best;
        }
        private List<GridCell> GroundPath(PlanetState p, UnitState u, int x, int y, bool adjacent,bool avoidTraffic=true,bool allowFallback=true)
        {
            var startCell = HexGrid.CellAt(u.X, u.Y); int sx = startCell.X, sy = startCell.Y;
            if (!Inside(p, sx, sy) || !Inside(p, x, y)) return null;
            int start = sy * p.Width + sx;
            int arrivalRadius=adjacent?1:0;
            bool firingPosition=adjacent&&(u.Order==UnitOrder.Attack||u.Order==UnitOrder.Bombard);
            double targetX=x,targetY=y;int targetOwner;TargetLayer targetLayer;
            if(firingPosition&&u.Order==UnitOrder.Attack&&
                (!Target(p,u.TargetId,out targetX,out targetY,out targetOwner,out targetLayer)||!CanSeeEntity(p,u.OwnerId,u.TargetId)))return null;
            var weapon=Definitions.Get(u.Kind);
            if(avoidTraffic&&!adjacent&&!u.GroundField.HasValue)foreach(var other in p.Units)
                if((other.Kind==UnitKind.SurveyBoat)==(u.Kind==UnitKind.SurveyBoat) && other.Id!=u.Id&&!other.Destroyed&&other.Layer==TargetLayer.Ground&&other.Order==UnitOrder.Hold&&(other.OwnerId==u.OwnerId||CanSeeEntity(p,u.OwnerId,other.Id))&&HexGrid.Distance(other.X,other.Y,x,y)<GroundUnitRadius(u.Kind)+GroundUnitRadius(other.Kind))
                    arrivalRadius=Math.Max(arrivalRadius,(int)Math.Ceiling(GroundUnitRadius(u.Kind)+GroundUnitRadius(other.Kind)));

            // Positions and visibility cannot change during this search. Snapshot them once.
            var occupied = new HashSet<int>();
            var traffic = new List<GroundAgent>();
            if (avoidTraffic)
                foreach (var agent in GroundAgents(p))
                {
                    if (agent.Id == u.Id || agent.Afloat!=(u.Kind==UnitKind.SurveyBoat)) continue;
                    var at = HexGrid.FromWorld(agent.Position.X,agent.Position.Y);
                    if (agent.Owner != u.OwnerId && !(agent.Unit != null ? CanSeeEntity(p,u.OwnerId,agent.Id) : IsCellVisible(p,u.OwnerId,at.X,at.Y))) continue;
                    if(!u.GroundField.HasValue || agent.Unit==null)occupied.Add(at.Y*p.Width+at.X);
                    traffic.Add(agent);
                }
            var probe = UnitAgent(u);
            bool Arrived(int cell)
            {
                int cx=cell%p.Width,cy=cell/p.Width;
                if(occupied.Contains(cell))return false;
                if(firingPosition)return PlanetGrid.Distance(p,cx,cy,targetX,targetY)<=weapon.Range &&
                    (weapon.Indirect || HasLineOfSight(p,cx,cy,targetX,targetY));
                return cx==x && cy==y || arrivalRadius>0 && PlanetGrid.Within(p.Width,p.Height,cx,cy,x,y,arrivalRadius);
            }
            bool Passable(int at,GridCell n,int direction)
            {
                var from=new GridCell(at%p.Width,at/p.Width);
                if(occupied.Contains(n.Y*p.Width+n.X) || !GateEdgeOpen(p,from,n,u.Kind==UnitKind.SurveyBoat) ||
                    !CanTraverse(p,u.OwnerId,u.Kind,n.X,n.Y,u.Id))return false;
                if(avoidTraffic)
                {
                    probe.Position=HexGrid.ToWorld(from.X,from.Y);
                    var destination=HexGrid.ToWorld(n.X,n.Y);
                    if(PlanetGrid.IsCut(from,n))destination=PlanetGrid.SurfaceImage(p.Width,p.Height,probe.Position,destination,out _);
                    foreach(var other in traffic)
                        if(BlocksGroundSegment(p,probe,destination,other))return false;
                }
                return true;
            }
            var result=SurfaceRoutes.For(p).Find(start,arrivalRadius==0?y*p.Width+x:-1,Arrived,Passable);
            return result??(avoidTraffic && allowFallback?GroundPath(p,u,x,y,adjacent,false):null);
        }

        public static int RecruitmentCount(PlanetState planet, BuildingKind producer, int owner)
        {
            int count = 0;
            foreach (var building in planet.Buildings)
                if (building.Kind == producer && BuildingOwner(planet,building) == owner && building.RecruitKind >= 0 && !building.Destroyed && !building.Deconstructing)
                    count += 1 + (building.RecruitQueue == null ? 0 : building.RecruitQueue.Count);
            return count;
        }

        private static void AdvanceRecruitment(BuildingState b)
        {
            b.RecruitKind = -1;
            b.RecruitPaid = false;
            b.RecruitProgress = 0;
            if (b.RecruitQueue == null || b.RecruitQueue.Count == 0) return;
            b.RecruitKind = (int)b.RecruitQueue[0];
            b.RecruitQueue.RemoveAt(0);
            if (b.RecruitQueue.Count == 0) b.RecruitQueue = null;
        }

        private void CancelRecruitOrder(PlanetState p, BuildingState b, SimCommand c)
        {
            var kind = (UnitKind)c.IntValue;
            int index = b.RecruitQueue == null ? -1 : b.RecruitQueue.LastIndexOf(kind);
            if (index >= 0)
            {
                b.RecruitQueue.RemoveAt(index);
                if (b.RecruitQueue.Count == 0) b.RecruitQueue = null;
            }
            else if (b.RecruitKind == c.IntValue)
            {
                if (b.RecruitPaid) RefundRecruitment(p,b);
                AdvanceRecruitment(b);
                b.Status = b.RecruitKind < 0 ? "Bereit" : "Rekrutierung bestellt";
            }
            else { Report(c,false,"NoRecruitment","Kein Auftrag dieses Typs vorhanden."); return; }
            Report(c,true,"RecruitmentCancelled","Ein Auftrag entfernt.");
        }

        private static void RefundRecruitment(PlanetState p, BuildingState b)
        {
            var recruit = Definitions.Get((UnitKind)b.RecruitKind);
            p.Population += recruit.Crew;
            var cost = recruit.Cost;
            for (int r = 0; r < cost.Length; r++)
            {
                b.Inventory[r] += cost[r];
                p.ConsumedTotals[r] -= cost[r];
            }
            int required = Total(b.Inventory) + Total(b.ReservedIncoming) + b.ReservedReturnSpace + b.ProductionReservedSpace;
            if(required>StorageCapacity(b)) b.CapacityOverride=required-b.LegacyCapacityAllowance;
        }

        private void ApplyMilitary(PlanetState p, SimCommand c)
        {
            if (c.Kind == CommandKind.RecruitUnit || c.Kind == CommandKind.CancelRecruitUnit)
            {
                var b = p.Buildings.Find(v => v.Id == c.TargetId);
                if (b == null || BuildingOwner(p,b) != c.IssuerId || !b.Built || b.Destroyed || b.Deconstructing)
                { Report(c, false, "PermissionDenied", "Keine eigene betriebsfähige Produktionsstätte."); return; }
                if (!Enum.IsDefined(typeof(UnitKind), c.IntValue) || Definitions.Producer((UnitKind)c.IntValue) != b.Kind)
                { Report(c, false, "InvalidUnit", "Dieser Einheitentyp benötigt eine andere Produktionsstätte."); return; }
                if (c.Kind == CommandKind.CancelRecruitUnit) { CancelRecruitOrder(p,b,c); return; }
                if (RecruitmentCount(p,b.Kind,c.IssuerId) >= Definitions.PlanetRecruitmentLimit)
                { Report(c,false,"RecruitmentQueueFull","Alle 20 Produktionsplätze dieser Kategorie sind belegt."); return; }
                if (b.RecruitKind >= 0)
                {
                    if (b.RecruitQueue==null) b.RecruitQueue=new List<UnitKind>();
                    b.RecruitQueue.Add((UnitKind)c.IntValue);
                    Report(c,true,"RecruitmentQueued","Auftrag eingereiht.");return;
                }
                b.RecruitKind = c.IntValue; b.RecruitProgress = 0; b.RecruitPaid = false;
                Report(c, true, "RecruitmentQueued", "Rekrutierung bestellt; Material wird physisch angeliefert."); return;
            }
            var u = p.Units.Find(v => v.Id == c.ActorId && !v.Destroyed);
            if (u == null || u.OwnerId != c.IssuerId || u.Layer != TargetLayer.Ground)
            { Report(c, false, "PermissionDenied", "Keine eigene aktive Bodeneinheit."); return; }
            if(EvacuatingUnit(p,u))
            {
                if(c.Kind!=CommandKind.MoveUnit && c.Kind!=CommandKind.RetreatUnit && c.Kind!=CommandKind.HoldPosition){Report(c,false,"EvacuationOnly","Räumung erlaubt nur Abzug und Verladung.");return;}
                if(c.Kind!=CommandKind.HoldPosition && !State.Ships.Exists(s=>!s.Destroyed&&s.OwnerId==u.OwnerId&&s.TargetPlanetId==p.Id&&s.TransportPhase==TransportPhase.Landed&&HexGrid.Steps(c.X,c.Y,s.LandingX,s.LandingY)<=1)){Report(c,false,"EvacuationRoute","Abzug muss zum gelandeten eigenen Evakuierungsträger führen.");return;}
            }
            UnitOrder order;
            switch (c.Kind)
            {
                case CommandKind.MoveUnit:
                case CommandKind.PatrolUnit: order = UnitOrder.Move; break;
                case CommandKind.RetreatUnit: order = UnitOrder.Retreat; break;
                case CommandKind.HoldPosition: order = UnitOrder.Hold; break;
                case CommandKind.AttackTarget: order = UnitOrder.Attack; break;
                case CommandKind.AttackPosition: order = UnitOrder.Bombard; break;
                case CommandKind.ResupplyUnit: order = UnitOrder.Resupply; break;
                case CommandKind.WorkshopService: order = UnitOrder.WorkshopService; break;
                case CommandKind.RepairTarget: order = UnitOrder.Repair; break;
                default: Report(c, false, "InvalidCommand", "Unbekannter Militärbefehl."); return;
            }
            int x = c.X, y = c.Y;
            if (order == UnitOrder.Attack)
            {
                if (Definitions.Get(u.Kind).Damage == 0) { Report(c,false,"Unarmed","Diese Einheit ist unbewaffnet."); return; }
                int owner; TargetLayer layer; double tx, ty;
                if (!Target(p, c.TargetId, out tx, out ty, out owner, out layer) || !CanSeeEntity(p, u.OwnerId, c.TargetId))
                { Report(c, false, "TargetNotVisible", "Ziel ist nicht aktuell aufgeklärt."); return; }
                if (ProtectedGuest(p,u.OwnerId,c.TargetId)) {Report(c,false,"ProtectedEvacuation","Abziehendes Kontingent ist geschützt.");return;}
                if (!AtWar(u.OwnerId, owner)) { Report(c, false, "NotAtWar", "Kein gültiger Kriegszustand."); return; }
                if (!ValidWeaponTarget(Definitions.Get(u.Kind).AntiAir, layer))
                { Report(c, false, "InvalidTargetLayer", "Waffe kann diese Zielebene nicht bekämpfen."); return; }
                var targetCell = HexGrid.CellAt(tx, ty); x = targetCell.X; y = targetCell.Y;
            }
            if (order == UnitOrder.Bombard)
            {
                if (!Inside(p, x, y) || !Definitions.Get(u.Kind).Indirect ||
                    (!IsCellVisible(p, u.OwnerId, x, y) && !p.Sightings.Exists(s => s.FactionId == u.OwnerId && s.X == x && s.Y == y)))
                { Report(c, false, "TargetNotKnown", "Artillerie benötigt eine aufgeklärte oder zuletzt bekannte Zielposition."); return; }
            }
            if (order == UnitOrder.Resupply || order == UnitOrder.Repair)
            {
                int owner; TargetLayer layer; double tx, ty;
                if (!Target(p, c.TargetId, out tx, out ty, out owner, out layer) || (owner != u.OwnerId && !HasAccess(u.OwnerId,owner,p.Id,order==UnitOrder.Resupply?AccessRight.Supply:AccessRight.Repair)))
                { Report(c, false, "PermissionDenied", "Versorgung und Reparatur benötigen ein eigenes Ziel."); return; }
                var depot = p.Buildings.Find(b => b.Id == c.TargetId && b.Kind == BuildingKind.MilitaryDepot && b.Built && !b.Deconstructing);
                if (order == UnitOrder.Resupply && depot == null && u.Kind != UnitKind.Engineer)
                { Report(c, false, "DepotRequired", "Zum Nachfüllen ein Militärdepot anfahren."); return; }
                if (order == UnitOrder.Repair && (!Definitions.CanRepair(u.Kind) || (u.Kind == UnitKind.MobileWorkshop && (u.Id == c.TargetId || layer != TargetLayer.Ground || p.Units.Exists(v => v.Id == c.TargetId && Definitions.Producer(v.Kind) == BuildingKind.Barracks)))))
                { Report(c, false, "EngineerRequired", "Pioniere reparieren eigene Ziele, Werkstätten andere Fahrzeuge und Gebäude."); return; }
                var targetCell = HexGrid.CellAt(tx, ty); x = targetCell.X; y = targetCell.Y;
            }
            if (order == UnitOrder.WorkshopService)
            {
                var station = p.Buildings.Find(b => b.Id == c.TargetId);
                if (!CanUseWorkshop(p,u,station))
                { Report(c,false,"WorkshopRequired","Ein beschädigtes Fahrzeug und eine zugängliche Werkstatt werden benötigt."); return; }
                var entry = WorkshopApproach(p,u,station);
                x = entry.X; y = entry.Y;
            }
            if (order != UnitOrder.Hold && !Inside(p, x, y))
            { Report(c, false, "InvalidPosition", "Ziel liegt außerhalb der Oberfläche."); return; }
            if((order==UnitOrder.Move || order==UnitOrder.Retreat) && u.Kind==UnitKind.SurveyBoat && !Waterways.IsWater(p.Terrain[y*p.Width+x]))
            { Report(c,false,"WaterRequired","Das Aufklärungsboot benötigt ein Ziel auf dem Wasser."); return; }
            int? requestedField=c.GroundField;
            int requestedSlot=FootSoldier(u)?c.InfantrySlot:0;
            bool fieldOrder=order==UnitOrder.Move || order==UnitOrder.Retreat;
            if(fieldOrder && !requestedField.HasValue && LandFieldUnit(u) && HasPlacedDefenses(p))
            {
                var grid=GeodesicGrid.ForPlacement(p);
                int clicked=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(x,y)));
                var options=PlanGroupMove(p,u.OwnerId,new[]{u.Id},clicked);
                if(options.Count==0){Report(c,false,"InvalidPosition","Am Ziel ist kein befahrbares Feld frei.");return;}
                requestedField=options[0].GroundField;requestedSlot=options[0].InfantrySlot;x=options[0].X;y=options[0].Y;
            }
            if(fieldOrder && requestedField.HasValue)
            {
                var grid=GeodesicGrid.ForPlacement(p);int field=requestedField.Value;
                if(!grid.Contains(field) || !SurfaceSite.Cell(p,grid.Center(field)).Equals(new GridCell(x,y)) ||
                    requestedSlot<0 || requestedSlot>3 ||
                    !(FootSoldier(u) || FieldVehicle(u) && HasPlacedDefenses(p)?VehicleLegClear(p,CargoTopology(p),u,FieldStand(p,grid,field,requestedSlot),FieldStand(p,grid,field,requestedSlot)):
                        CanTraverse(p,u.OwnerId,u.Kind,x,y,u.Id)))
                {Report(c,false,"InvalidPosition","Das gewählte Zielfeld ist nicht befahrbar.");return;}
            }
            GroundPatrol patrol=null;
            if(c.Kind==CommandKind.PatrolUnit)
            {
                var start=HexGrid.CellAt(u.X,u.Y);
                int? startField=null;
                if(requestedField.HasValue)
                {
                    var grid=GeodesicGrid.ForPlacement(p);
                    startField=grid.Nearest(CourierCourse.Normal(p,GroundUnitPosition(u)));
                    start=SurfaceSite.Cell(p,grid.Center(startField.Value));
                }
                if((requestedField.HasValue ? startField==requestedField : start.Equals(new GridCell(x,y))) ||
                    !requestedField.HasValue && !CanTraverse(p,u.OwnerId,u.Kind,x,y,u.Id))
                {Report(c,false,"InvalidPosition","Ein anderes befahrbares Patrouillenziel wählen.");return;}
                patrol=new GroundPatrol{OtherEnd=start,OtherField=startField,
                    OtherInfantrySlot=startField.HasValue && u.GroundField==startField?u.InfantrySlot:0};
            }
            bool fieldStop=order==UnitOrder.Hold && u.GroundField.HasValue;
            if(fieldStop)
            {
                var grid=GeodesicGrid.ForPlacement(p);
                var here=CourierCourse.Normal(p,GroundUnitPosition(u));
                requestedField=grid.Nearest(here);
                requestedSlot=FootSoldier(u) && u.GroundField==requestedField &&
                    here.SquaredDistance(FieldStand(p,grid,requestedField.Value,u.InfantrySlot))<1e-14?u.InfantrySlot:0;
                var at=SurfaceSite.Cell(p,grid.Center(requestedField.Value));x=at.X;y=at.Y;
            }
            fieldRequests.Remove(u.Id);u.Patrol=patrol;
            u.GroundField=fieldOrder || fieldStop?requestedField:null;u.NextGroundField=null;u.FieldCourse=null;u.FieldRetryTick=0;
            u.FieldGroupId=fieldOrder?c.FieldGroupId:0;u.Formation=null;
            if(u.Traffic!=null&&u.Traffic.Yielding){u.Traffic.Yielding=false;u.Traffic.YieldForId=0;u.Traffic.Progress=0;}
            bool holdStand=!fieldStop && order==UnitOrder.Hold && u.InfantrySlot>0;
            if(!holdStand)u.InfantrySlot=(fieldOrder || fieldStop) && requestedField.HasValue?requestedSlot:0;
            if(fieldOrder && u.InfantrySlot>0)SeatUnassignedInfantry(p,GeodesicGrid.ForPlacement(p),requestedField.Value,u,u.InfantrySlot);
            ResetRepair(u); u.Path.Clear(); u.PathDistance = 0; u.Order = order; u.TargetId = c.TargetId;
            var currentCell=HexGrid.CellAt(u.X,u.Y);u.RecenterToCell=!u.GroundField.HasValue && HexGrid.Distance(u.X,u.Y,currentCell.X,currentCell.Y)>.000001;
            if(FootSoldier(u) && HasPlacedDefenses(p))u.RecenterToCell=false;
            if (order == UnitOrder.Move && !u.GroundField.HasValue) { var slot = InfantryDestination(p,u,x,y) ?? FormationDestination(p,u,x,y); x = slot.X; y = slot.Y; }
            if(holdStand){x=currentCell.X;y=currentCell.Y;u.RecenterToCell=false;}
            if(u.InfantrySlot>0 && currentCell.X==x && currentCell.Y==y)u.RecenterToCell=false;
            u.GoalX = x; u.GoalY = y; u.Status = "Befehl übernommen";
            Report(c, true, "UnitOrderAccepted", "Einheitenbefehl übernommen.");
        }

        public static bool ValidWeaponTarget(bool antiAir, TargetLayer layer)
        { return antiAir ? layer == TargetLayer.LandingTransition : layer == TargetLayer.Ground; }

        private bool Target(PlanetState p, long id, out double x, out double y, out int owner, out TargetLayer layer)
        {
            var u = p.Units.Find(v => v.Id == id && !v.Destroyed);
            if (u != null) { x = u.X; y = u.Y; owner = u.OwnerId; layer = u.Layer; return true; }
            var b = p.Buildings.Find(v => v.Id == id && !v.Destroyed);
            if (b != null) { x = b.X; y = b.Y; owner = BuildingOwner(p,b); layer = TargetLayer.Ground; return true; }
            x = y = 0; owner = 0; layer = TargetLayer.Ground; return false;
        }

        private void TickMilitary(PlanetState p)
        {
            AdvanceFieldSearches(p);
            foreach (var b in p.Buildings)
            {
                if (b.Destroyed || b.Deconstructing || BuildingOwner(p,b)==0) continue;
                if (b.RecruitKind >= 0 && BuildingOwner(p,b)==p.OwnerId) TickRecruitment(p, b);
                if (Definitions.IsTower(b.Kind)) TickTower(p, b);
            }
            foreach (var u in p.Units)
            {
                if (u.Destroyed) continue;
                u.Cooldown = Math.Max(0, u.Cooldown - Definitions.TickSeconds);
                u.RationTime += Definitions.TickSeconds;
                if (u.RationTime >= Definitions.RationSeconds)
                { u.RationTime = 0; if (u.Food > 0) u.Food--; }
                if (u.Layer != TargetLayer.Ground) continue;
                TickUnit(p, u);
            }
            foreach (var faction in State.Factions)
            {
                foreach (var u in p.Units)
                    if (!u.Destroyed && u.OwnerId != faction.Id && CanSeeEntity(p, faction.Id, u.Id))
                        Remember(p, faction.Id, u.Id, HexGrid.CellAt(u.X, u.Y).X, HexGrid.CellAt(u.X, u.Y).Y);
                if (p.OwnerId != faction.Id)
                    foreach (var b in p.Buildings)
                        if (!b.Destroyed && CanSeeEntity(p, faction.Id, b.Id)) Remember(p, faction.Id, b.Id, b.X, b.Y);
            }
        }

        private void Remember(PlanetState p, int faction, long id, int x, int y)
        {
            var s = p.Sightings.Find(v => v.FactionId == faction && v.EntityId == id);
            if (s == null) { s = new SightingState { FactionId = faction, EntityId = id }; p.Sightings.Add(s); }
            s.X = x; s.Y = y; s.Tick = State.Tick;
        }

        private void TickRecruitment(PlanetState p, BuildingState b)
        {
            var kind = (UnitKind)b.RecruitKind; var d = Definitions.Get(kind);
            if (!b.Operational) return;
            if (!b.RecruitPaid)
            {
                // Leave the emergency workforce in the colony. Recruitment consumes population once.
                if (p.Population - d.Crew < 4) { b.Status = "Zu wenig Bevölkerung für Rekrutierung"; return; }
                var cost = d.Cost;
                for (int r = 0; r < Definitions.ResourceCount; r++) if (b.Inventory[r] - b.ReservedOutgoing[r] < cost[r])
                { b.Status = "Wartet auf Rekrutierungsmaterial"; return; }
                for (int r = 0; r < Definitions.ResourceCount; r++) { b.Inventory[r] -= cost[r]; p.ConsumedTotals[r] += cost[r]; }
                p.Population -= d.Crew; p.WorkersTotal = Math.Min(p.WorkersTotal, p.Population);
                p.WorkersUsed = Math.Min(p.WorkersUsed, p.WorkersTotal); b.RecruitPaid = true;
            }
            double trainingRate = b.Kind == BuildingKind.Barracks ? ResearchWorkRate(BuildingOwner(p,b),Technology.InfantryTraining) : 1;
            b.RecruitProgress = Math.Min(d.Seconds, b.RecruitProgress + Definitions.TickSeconds * p.Productivity * Definitions.ProductionRate(b) * trainingRate);
            b.Status = "Rekrutierung " + (int)(100 * b.RecruitProgress / d.Seconds) + " %";
            if (b.RecruitProgress + 0.000001 < d.Seconds) return;

            // The east-facing gate serves the three cells in front of the apron.
            bool boat=kind==UnitKind.SurveyBoat;
            bool fieldExit=b.Kind==BuildingKind.Barracks && (b.Site!=null && !b.Site.AutomaticApproach ||
                p.Buildings.Exists(other=>!other.Destroyed && (other.Kind==BuildingKind.Wall || other.Kind==BuildingKind.Gate)));
            foreach (int direction in boat?LaunchDirections:DepartureDirections)
            {
                if(boat && b.Site!=null && !b.Site.AutomaticApproach && direction!=Waterways.ShoreDirection(p,b.X,b.Y,b.Site))continue;
                var neighbor = boat?PlanetGrid.Neighbor(p,b.X,b.Y,direction):HallApproach(p,b,direction); int x = neighbor.X, y = neighbor.Y;
                var recruit=new UnitState{Id=State.NextEntityId,OwnerId=p.OwnerId,Kind=kind,X=x,Y=y,Health=d.Health,
                    DepartureBuilding=b.Id,DepartureTick=State.Tick,Ammunition=d.Ammo,Food=d.Food,GoalX=x,GoalY=y};
                if(fieldExit)
                {
                    if(!TryBarracksExit(p,b,recruit))break;
                }
                else if (!GroundCellAvailable(p,p.OwnerId,kind,x,y)) continue;
                int spareParts = kind == UnitKind.MobileWorkshop ? Definitions.WorkshopStarterParts : 0;
                p.ConsumedTotals[(int)ResourceKind.Parts] -= spareParts;
                recruit.Parts=spareParts;p.Units.Add(recruit);State.NextEntityId++;
                AdvanceRecruitment(b);
                Emit(p.OwnerId, p.Id, b.Id, "UnitProduced", d.Name + " einsatzbereit."); return;
            }
            b.Status = "Ausgang durch Einheiten oder Gebäude blockiert";
        }

        private static readonly int[] LaunchDirections={0,1,2,3,4,5};
        private static readonly int[] DepartureDirections = { 0, 1, 5 };

        private static GridCell HallApproach(PlanetState p,BuildingState hall,int direction)
        {
            if(hall.Site==null || hall.Site.AutomaticApproach)
                return HexGrid.Neighbor(hall.X,hall.Y,hall.X==p.Width-1?(direction+3)%6:direction);
            return PlanetGrid.Neighbor(p,hall.X,hall.Y,(direction-(int)(hall.Site.Yaw/60)+6)%6);
        }

        private GridCell WorkshopApproach(PlanetState p,UnitState vehicle,BuildingState station)
        {
            var fallback = HallApproach(p,station,0);
            foreach (int direction in DepartureDirections)
            {
                var cell = HallApproach(p,station,direction);
                if (GroundCellAvailable(p,vehicle.OwnerId,vehicle.Kind,cell.X,cell.Y,vehicle.Id) &&
                    !p.Units.Exists(u=>u.Id!=vehicle.Id && !u.Destroyed && u.Order==UnitOrder.WorkshopService &&
                        u.TargetId==station.Id && u.GoalX==cell.X && u.GoalY==cell.Y)) return cell;
            }
            return fallback;
        }

        private static void ResetRepair(UnitState u)
        {
            u.ActiveRepairTarget = 0;
            u.RepairProgress = 0;
        }

        public bool CanUseWorkshop(PlanetState p, UnitState u, BuildingState station)
        {
            if (u.Destroyed || u.Layer != TargetLayer.Ground || Definitions.Producer(u.Kind) != BuildingKind.VehicleFactory ||
                u.Health >= Definitions.Get(u.Kind).Health || station == null || station.Kind != BuildingKind.Workshop ||
                !station.Built || station.Destroyed || station.Deconstructing) return false;
            int owner = BuildingOwner(p,station);
            return owner == u.OwnerId || HasAccess(u.OwnerId,owner,p.Id,AccessRight.Repair);
        }

        private void TickWorkshopService(PlanetState p, UnitState u)
        {
            var station = p.Buildings.Find(b => b.Id == u.TargetId);
            if (!CanUseWorkshop(p,u,station))
            { u.Order = UnitOrder.Hold; ResetRepair(u); return; }
            if (u.ServiceBay == 0)
            {
                if (p.Units.Exists(v => !v.Destroyed && v.ServiceBay == station.Id))
                { u.Status = "Wartet auf freien Reparaturplatz"; return; }
                if (u.Path.Count==0 && !GroundCellAvailable(p,u.OwnerId,u.Kind,u.GoalX,u.GoalY,u.Id))
                {
                    var entry=WorkshopApproach(p,u,station);
                    u.GoalX=entry.X; u.GoalY=entry.Y;
                }
                if (HexGrid.Distance(u.X,u.Y,u.GoalX,u.GoalY) > .00001)
                { MoveGround(p,u,false); return; }
                u.ServiceBay = station.Id;
                u.Path.Clear(); u.PathDistance = 0;
            }
            if (u.DockProgress < 1)
            {
                u.DockProgress = Math.Min(1,u.DockProgress + Definitions.TickSeconds / Definitions.DockSeconds);
                u.Status = "Fährt in die Werkstatt"; return;
            }
            int parts = (int)ResourceKind.Parts;
            if (!station.Operational || station.Inventory[parts] <= station.ReservedOutgoing[parts])
            { ResetRepair(u); u.Status = station.Operational ? "Werkstatt wartet auf freie Bauteile" : "Werkstatt außer Betrieb"; return; }
            if (!RepairInterval(u,u.Id)) return;
            station.Inventory[parts]--;
            p.ConsumedTotals[parts]++;
            double max = Definitions.Get(u.Kind).Health;
            u.Health = Math.Min(max,u.Health + Definitions.RepairPerPart);
            if (u.Health >= max) { ResetRepair(u); u.Order = UnitOrder.Hold; }
        }

        private static bool RepairInterval(UnitState worker,long target,double rate=1)
        {
            if (worker.ActiveRepairTarget != target) worker.RepairProgress = 0;
            worker.ActiveRepairTarget = target;
            worker.Status = "Repariert";
            worker.RepairProgress += Definitions.TickSeconds * rate;
            if (worker.RepairProgress + .000001 < Definitions.WorkshopRepairSeconds) return false;
            worker.RepairProgress = 0;
            return true;
        }

        private void TickUnit(PlanetState p, UnitState u)
        {
            if (u.DepartureBuilding != 0)
            {
                if ((State.Tick-u.DepartureTick)*Definitions.TickSeconds < Definitions.DepartureSeconds)
                { u.Status = "Verlässt Produktionsgebäude"; return; }
                u.DepartureBuilding = 0; u.DepartureTick = 0;
            }
            if (u.ServiceBay != 0 && (u.Order != UnitOrder.WorkshopService || u.TargetId != u.ServiceBay))
            {
                u.DockProgress = Math.Max(0,u.DockProgress - Definitions.TickSeconds / Definitions.DockSeconds);
                if (u.DockProgress <= 0) u.ServiceBay = 0;
                u.Status = "Verlässt die Werkstatt"; return;
            }
            if(TickGroundYield(p,UnitAgent(u))) { ResetRepair(u); return; }
            if(u.RecenterToCell&&!CenterGroundUnit(p,u)){ResetRepair(u);return;}
            var d = Definitions.Get(u.Kind);
            if(EvacuatingUnit(p,u)){if(u.Order==UnitOrder.Move||u.Order==UnitOrder.Retreat)MoveGround(p,u,false);return;}
            if (u.Order == UnitOrder.WorkshopService) { TickWorkshopService(p,u); return; }
            if (u.Order == UnitOrder.Attack)
            {
                double x, y; int owner; TargetLayer layer;
                if (!Target(p, u.TargetId, out x, out y, out owner, out layer) || !AtWar(u.OwnerId, owner) ||
                    !CanSeeEntity(p, u.OwnerId, u.TargetId) || ProtectedGuest(p,u.OwnerId,u.TargetId))
                { u.Order = UnitOrder.Hold; u.TargetId = 0; u.Path.Clear(); u.PathDistance = 0; u.Status = "Ziel verloren; hält letzte Position"; return; }
                var goal = HexGrid.CellAt(x, y); u.GoalX = goal.X; u.GoalY = goal.Y;
                if (PlanetGrid.Distance(p,u.X, u.Y, x, y) <= d.Range && (d.Indirect || HasLineOfSight(p, u.X, u.Y, x, y)))
                { u.Path.Clear(); u.PathDistance = 0; FireUnit(p, u, u.TargetId, x, y, layer); return; }
                MoveGround(p, u, true); return;
            }
            if (u.Order == UnitOrder.Bombard)
            {
                if (PlanetGrid.Distance(p,u.X, u.Y, u.GoalX, u.GoalY) > d.Range) { MoveGround(p, u, true); return; }
                if (u.Cooldown > 0 || u.Ammunition <= 0) { u.Status = u.Ammunition <= 0 ? "Munition fehlt" : "Lädt nach"; return; }
                u.Ammunition--; u.Cooldown = d.Interval; u.Status = "Beschießt bekannte Position";
                var shot=RecordCombatShot(UnitShotKind(u.Kind), p.Id, u.Id, u.X, u.Y, p.Id, 0, u.GoalX, u.GoalY, u.OwnerId == State.PlayerFactionId);
                ChangeTrailField(p,HexGrid.ToWorld(u.GoalX,u.GoalY),State.Tick,true);
                // Deliberate area fire does not track hidden targets or reveal hit information.
                foreach (var other in p.Units)
                    if (!other.Destroyed && other.Layer == TargetLayer.Ground && !ProtectedGuest(p,u.OwnerId,other.Id) && AtWar(u.OwnerId, other.OwnerId) &&
                        PlanetGrid.Distance(p,other.X, other.Y, u.GoalX, u.GoalY) <= Definitions.AreaFireRadius)
                    {ObserveAreaHit(shot,other.Id,other.X,other.Y);HurtUnit(p, other, d.Damage, u.Kind,shot);}
                var b = p.Buildings.Find(v => !v.Destroyed && v.X == u.GoalX && v.Y == u.GoalY);
                if (b != null && AtWar(u.OwnerId, BuildingOwner(p,b)))
                {ObserveAreaHit(shot,b.Id,b.X,b.Y);HurtBuilding(p, b, d.Damage,shot);}
                return;
            }
            if (u.Order == UnitOrder.Resupply || u.Order == UnitOrder.Repair)
            {
                double x, y; int owner; TargetLayer layer;
                if (!Target(p, u.TargetId, out x, out y, out owner, out layer) || (owner != u.OwnerId && !HasAccess(u.OwnerId,owner,p.Id,u.Order==UnitOrder.Resupply?AccessRight.Supply:AccessRight.Repair)))
                { ResetRepair(u); u.Order = UnitOrder.Hold; return; }
                var goal = HexGrid.CellAt(x, y); u.GoalX = goal.X; u.GoalY = goal.Y;
                var workTarget=p.Units.Find(v=>v.Id==u.TargetId&&!v.Destroyed);
                double workRange=workTarget==null?1.1:Math.Max(1.1,GroundUnitRadius(u.Kind)+GroundUnitRadius(workTarget.Kind)+.15);
                if (u.Kind == UnitKind.MobileWorkshop && u.Order == UnitOrder.Repair) workRange = Definitions.WorkshopRadius + .000001;
                if (PlanetGrid.Distance(p,u.X, u.Y, x, y) > workRange) { ResetRepair(u); MoveGround(p, u, true); return; }
                if (u.Order == UnitOrder.Resupply) Supply(p, u); else Repair(p, u, u.TargetId);
                return;
            }
            if (u.Order == UnitOrder.Move || u.Order == UnitOrder.Retreat)
            {
                var patrol=u.Patrol;
                if(patrol!=null && u.Kind!=UnitKind.Tank && d.Damage>0 && u.Ammunition>0)
                {
                    long contact=FindWeaponTarget(p,u.OwnerId,u.X,u.Y,d.Range,d.Indirect,d.AntiAir);
                    if(contact!=0 && Target(p,contact,out var tx,out var ty,out var owner,out var layer))
                    { FireUnit(p,u,contact,tx,ty,layer);return; }
                }
                MoveGround(p, u, false);
                if(patrol!=null && u.Order==UnitOrder.Hold)
                {
                    var reached=new GridCell(u.GoalX,u.GoalY);
                    int? reachedField=u.GroundField;
                    u.GoalX=patrol.OtherEnd.X;u.GoalY=patrol.OtherEnd.Y;u.GroundField=patrol.OtherField;
                    patrol.OtherEnd=reached;patrol.OtherField=reachedField;
                    u.Order=UnitOrder.Move;u.Patrol=patrol;u.FieldGroupId=0;u.Formation=null;
                    u.Path.Clear();u.PathDistance=0;u.FieldCourse=null;u.NextGroundField=null;u.FieldRetryTick=0;
                    int reachedSlot=u.InfantrySlot;
                    u.InfantrySlot=FootSoldier(u) && u.GroundField.HasValue?patrol.OtherInfantrySlot:0;
                    patrol.OtherInfantrySlot=reachedSlot;
                    if(!u.GroundField.HasValue && FootSoldier(u))AssignInfantryStand(p,u,new GridCell(u.GoalX,u.GoalY));
                    u.Status="Patrouille wendet";
                }
                if (u.Kind != UnitKind.Tank || u.Cooldown > 0 || u.Ammunition <= 0) return;
            }
            if (u.Kind == UnitKind.MobileWorkshop)
            {
                UnitState repair = null;
                double worst = 1;
                foreach (var other in p.Units)
                {
                    if (other == u || other.Destroyed || other.OwnerId != u.OwnerId || other.Layer != TargetLayer.Ground ||
                        Definitions.Producer(other.Kind) == BuildingKind.Barracks || PlanetGrid.Distance(p,u.X,u.Y,other.X,other.Y) > Definitions.WorkshopRadius + .000001) continue;
                    double condition = other.Health / Definitions.Get(other.Kind).Health;
                    if (condition < 1 && other.Id == u.ActiveRepairTarget) { repair = other; break; }
                    if (condition < worst || (repair != null && condition == worst && other.Id < repair.Id)) { repair = other; worst = condition; }
                }
                if (repair != null) Repair(p,u,repair.Id); else { ResetRepair(u); u.Status = "Werkstatt in Bereitschaft"; }
                return;
            }
            long target = FindWeaponTarget(p, u.OwnerId, u.X, u.Y, d.Range, d.Indirect, d.AntiAir);
            if (target != 0)
            { double x, y; int owner; TargetLayer layer; Target(p, target, out x, out y, out owner, out layer); FireUnit(p, u, target, x, y, layer); }
            else if (u.Order == UnitOrder.Hold) u.Status = u.Ammunition == 0 ? "Hält Stellung; Munition fehlt" : "Hält Stellung";
        }

        private void MoveGround(PlanetState p, UnitState u, bool adjacent)
        {
            if(adjacent && FootSoldier(u) && HasPlacedDefenses(p))
            {
                // Combat and supply orders also use the legal gate corridor. The
                // parent order checks range and target movement every tick.
                var grid=GeodesicGrid.ForPlacement(p);
                int target=grid.Nearest(CourierCourse.Normal(p,HexGrid.ToWorld(u.GoalX,u.GoalY)));
                if(u.ApproachTargetField!=target || !u.GroundField.HasValue)
                {
                    var approach=PlanGroupMove(p,u.OwnerId,new[]{u.Id},target);
                    if(approach.Count==0){u.Status="Kein zugänglicher Stand am Ziel";return;}
                    u.GroundField=approach[0].GroundField;u.InfantrySlot=approach[0].InfantrySlot;u.ApproachTargetField=target;
                    u.FieldCourse=null;u.FieldRetryTick=0;fieldRequests.Remove(u.Id);
                }
                var assignment=u.Order;MoveThroughDefenses(p,u);u.Order=assignment;return;
            }
            if(!adjacent && (u.Order==UnitOrder.Move || u.Order==UnitOrder.Retreat) && u.GroundField.HasValue)
            {
                var location=HexGrid.CellAt(u.X,u.Y);
                bool woodland=u.Kind!=UnitKind.SurveyBoat && (p.Terrain[location.Y*p.Width+location.X]==PlanetEnvironment.Woodland ||
                    p.Terrain[u.GoalY*p.Width+u.GoalX]==PlanetEnvironment.Woodland);
                if(woodland || u.FieldCourse!=null || FootSoldier(u) || FieldVehicle(u) && HasPlacedDefenses(p)){MoveThroughDefenses(p,u);return;}
                if(ApproachGroupField(p,u))return;
            }
            if(!adjacent && u.InfantrySlot>0 && ApproachInfantrySlot(p,u))return;
            if(!adjacent && !u.GroundField.HasValue && u.InfantrySlot==0 && (u.Order==UnitOrder.Move||u.Order==UnitOrder.Retreat))
                foreach(var other in p.Units)
                    if(other.Id!=u.Id&&!other.Destroyed&&other.Layer==TargetLayer.Ground&&other.Order==UnitOrder.Hold&&
                        (other.Traffic==null || !other.Traffic.Yielding) &&
                        (other.OwnerId!=u.OwnerId || other.GoalX==u.GoalX && other.GoalY==u.GoalY) &&
                        (other.OwnerId==u.OwnerId||CanSeeEntity(p,u.OwnerId,other.Id))&&
                        HexGrid.Distance(other.X,other.Y,u.GoalX,u.GoalY)<GroundUnitRadius(u.Kind)+GroundUnitRadius(other.Kind)&&
                        HexGrid.Distance(u.X,u.Y,u.GoalX,u.GoalY)<=Math.Ceiling(GroundUnitRadius(u.Kind)+GroundUnitRadius(other.Kind)))
                    {u.Path.Clear();u.PathDistance=0;u.Order=UnitOrder.Hold;u.Status="Freien Platz am Ziel erreicht";return;}
            // Reroute only at cell centers; an invalid next segment never teleports a unit.
            if (u.Path.Count == 0 || u.PathDistance >= u.Path.Count - 1 - 0.000001)
            {
                var center = HexGrid.CellAt(u.X, u.Y); double cx = center.X, cy = center.Y;
                double offset = HexGrid.Distance(u.X, u.Y, cx, cy);
                if (offset > 0.000001)
                {
                    CenterGroundUnit(p,u);
                    return;
                }
                u.X=cx;u.Y=cy;
                var destination = new GridCell(u.GoalX,u.GoalY);
                if (!adjacent && SurfaceLegClear(p,u,GroundUnitPosition(u),HexGrid.ToWorld(destination.X,destination.Y)))
                {
                    u.DirectPath = true;
                    u.Path = center.X == destination.X && center.Y == destination.Y ? new List<GridCell>{center} : new List<GridCell>{center,destination};
                }
                else
                {
                    var route = GroundPath(p,u,u.GoalX,u.GoalY,adjacent);
                    u.Path=StraightenGroundPath(p,u,route) ?? new List<GridCell>();
                    u.DirectPath=true;
                }
                u.PathDistance=0;u.SurfacePath=true;u.RoundedPath=u.DirectPath;
                if (u.Path.Count == 0) { u.Status = "Weg blockiert; Durchbruch oder andere Route nötig"; return; }
                if (u.Path.Count == 1)
                { if (u.Order == UnitOrder.Move || u.Order == UnitOrder.Retreat) u.Order = UnitOrder.Hold; u.Status = "Ziel erreicht"; return; }
            }
            int index = Math.Min((int)u.PathDistance, u.Path.Count - 2); var next = u.Path[index + 1];
            if (!CanTraverse(p, u.OwnerId, u.Kind, next.X, next.Y,u.Id) || !u.DirectPath && !GateEdgeOpen(p,u.Path[index],next,u.Kind==UnitKind.SurveyBoat))
            { if (u.DirectPath || u.PathDistance == index) { u.RecenterToCell=u.DirectPath;u.Path.Clear(); u.PathDistance = 0; } u.Status = "Weg blockiert"; return; }
            double speed = Definitions.GroundSpeed(u);
            if(u.DirectPath)
            {
                var previousCell=u.Path[index];var from=HexGrid.ToWorld(previousCell.X,previousCell.Y);var to=HexGrid.ToWorld(next.X,next.Y);
                double distance=u.SurfacePath?new SurfaceLeg(p,from,to).Length:Distance(from.X,from.Y,to.X,to.Y);
                double progress=Math.Min(index+1,u.PathDistance+speed*Definitions.TickSeconds/Math.Max(.000001,distance));
                var position=DirectGroundPosition(p,u,index,progress-index);
                if(!GroundSegmentClear(p,u,GroundUnitPosition(u),position,false,u.SurfacePath)){u.Path.Clear();u.PathDistance=0;u.RecenterToCell=true;u.Status="Weg geändert; zentriert sich";return;}
                if(MoveGroundTraffic(p,u,position))
                {u.PathDistance=progress;SetGroundUnitPosition(u,position);if(progress==u.Path.Count-1){u.X=next.X;u.Y=next.Y;}u.Status="Unterwegs";}
                return;
            }
            // Stop at each cell to revalidate obstacles before crossing another segment.
            double nextDistance=Math.Min(index+1,u.PathDistance+speed*Definitions.TickSeconds);
            double fraction=nextDistance-index;var previous=u.Path[index];
            var groundPoint=PlanetGrid.EdgePosition(p.Width,p.Height,previous,next,fraction);
            if(!MoveGroundTraffic(p,u,groundPoint))
            {if(u.Traffic!=null&&!u.Traffic.Yielding&&u.Traffic.WaitTicks%12==0&&Math.Abs(u.PathDistance-index)<.000001){u.Path.Clear();u.PathDistance=0;}return;}
            u.PathDistance=nextDistance;SetGroundUnitPosition(u,groundPoint);
            u.Status = u.Order == UnitOrder.Retreat ? "Zieht sich zurück" : "Unterwegs";
        }

        private long FindWeaponTarget(PlanetState p, int owner, double x, double y, double range, bool indirect, bool antiAir)
        {
            long result = 0; double nearest = range + 0.000001;
            foreach (var u in p.Units)
            {
                double distance = PlanetGrid.Distance(p,x, y, u.X, u.Y);
                if (u.Destroyed || ProtectedGuest(p,owner,u.Id) || !AtWar(owner, u.OwnerId) || !ValidWeaponTarget(antiAir, u.Layer) || distance >= nearest ||
                    !CanSeeEntity(p, owner, u.Id) || (!indirect && !HasLineOfSight(p, x, y, u.X, u.Y))) continue;
                nearest = distance; result = u.Id;
            }
            return result;
        }

        private void FireUnit(PlanetState p, UnitState u, long target, double x, double y, TargetLayer layer)
        {
            var d = Definitions.Get(u.Kind);
            if (!ValidWeaponTarget(d.AntiAir, layer)) return;
            if (u.Ammunition <= 0) { u.Status = "Munition fehlt; Depot oder Versorgung anfordern"; return; }
            if (u.Cooldown > 0) return;
            u.Ammunition--; u.Cooldown = d.Interval * (u.Food > 0 ? 1 : Definitions.UnfedReloadFactor); u.Status = "Feuert";
            var shot=RecordCombatShot(UnitShotKind(u.Kind), p.Id, u.Id, u.X, u.Y, p.Id, target, x, y);
            var enemy = p.Units.Find(v => v.Id == target);
            if (enemy != null) HurtUnit(p, enemy, d.Damage, u.Kind,shot);
            else { var b = p.Buildings.Find(v => v.Id == target); if (b != null) HurtBuilding(p, b, d.Damage,shot); }
        }

        public bool HasCover(PlanetState p, UnitState u)
        {
            if (u.Kind != UnitKind.Infantry && u.Kind != UnitKind.AntiTank) return false;
            var cell = HexGrid.CellAt(u.X, u.Y); int x = cell.X, y = cell.Y;
            if (p.Buildings.Exists(b => !b.Destroyed && HexGrid.Steps(b.X, b.Y, x, y) <= 1)) return true;

            for (int i = 0; i < 6; i++)
            { var n = HexGrid.Neighbor(x, y, i); if (Inside(p, n.X, n.Y) && (p.Terrain[n.Y*p.Width+n.X]==1 || p.Terrain[n.Y*p.Width+n.X]==PlanetEnvironment.Woodland)) return true; }
            return false;
        }

        private void HurtUnit(PlanetState p, UnitState u, double damage, UnitKind attacker,CombatPresentationEvent shot=null)
        {
            if (u.Destroyed) return;
            if (u.Kind == UnitKind.Tank) damage *= attacker == UnitKind.AntiTank ? Definitions.TankAntiArmorFactor :
                attacker == UnitKind.Infantry ? Definitions.TankInfantryFactor : Definitions.TankOtherDamageFactor;
            if (HasCover(p, u)) damage *= Definitions.CoverDamageFactor;
            u.Health = Math.Max(0, u.Health - damage);
            if (u.Health > 0) return;
            RecordCombatExplosion(p.Id, u.Id, u.X, u.Y,shot);
            u.Destroyed = true; u.Path.Clear(); u.PathDistance = 0; u.Status = "Vernichtet";
            p.LostTotals[(int)ResourceKind.Parts] += u.Parts; u.Parts = 0;
            Emit(u.OwnerId, p.Id, u.Id, "UnitDestroyed", Definitions.Get(u.Kind).Name + " verloren.");
        }

        private void TickTower(PlanetState p, BuildingState b)
        {
            if (b.FireCooldown > 0)
                b.FireCooldown = Math.Max(0, b.FireCooldown - Definitions.TickSeconds * ResearchWorkRate(BuildingOwner(p,b),Technology.TowerFeed));
            if (!b.Built || !b.Operational) return;
            if (b.Ammunition <= Definitions.TowerAmmoCapacity - Definitions.AmmoPerPart &&
                b.Inventory[0] - b.ReservedOutgoing[0] > 0 && b.Inventory[3] - b.ReservedOutgoing[3] > 0)
            { b.Inventory[0]--; b.Inventory[3]--; p.ConsumedTotals[0]++; p.ConsumedTotals[3]++; b.Ammunition += Definitions.AmmoPerPart; }
            var weapon = Definitions.GetTower(b.Kind);
            if (b.Ammunition == 0) { b.Status = "Munition fehlt; Nahrung und Bauteile anliefern"; return; }
            long target = FindWeaponTarget(p, BuildingOwner(p,b), b.X, b.Y, weapon.Range, weapon.Indirect, weapon.AntiAir);
            if (target == 0) return;
            var enemy = p.Units.Find(u => u.Id == target);
            if(!AimSurfaceTower(p,b,GroundUnitPosition(enemy)) || b.FireCooldown>0)return;
            b.Ammunition--; b.FireCooldown = weapon.Interval;
            var shot=RecordCombatShot(UnitShotKind(weapon.AttackKind), p.Id, b.Id, b.X, b.Y, p.Id, enemy.Id, enemy.X, enemy.Y);
            HurtUnit(p, enemy, weapon.Damage, weapon.AttackKind,shot);
        }

        private bool AimSurfaceTower(PlanetState planet,BuildingState tower,SimPoint target)
        {
            var mount=new SurfaceSite.Footprint(planet,tower.Kind,tower.X,tower.Y,tower.Site);
            var local=mount.LocalDirection(CourierCourse.Normal(planet,target));
            double bearing=local.LengthSquared<1e-20?tower.TurretYaw:Math.Atan2(local.X,local.Y)*180/Math.PI;
            return AimTower(tower,bearing);
        }

        private bool AimTower(BuildingState tower,double bearing)
        {
            long completedTick=State.Tick+1;
            if(tower.LastTraverseTick==completedTick)return false;
            tower.LastTraverseTick=completedTick;
            tower.PreviousTurretYaw=tower.TurretYaw;
            double delta=(bearing%360-tower.TurretYaw+900)%360-180;
            double maxStep=Definitions.TowerTraverseDegreesPerSecond*Definitions.TickSeconds;
            tower.TurretYaw=(tower.TurretYaw+Math.Max(-maxStep,Math.Min(maxStep,delta))+360)%360;
            if(Math.Abs(delta)<=maxStep)
            {
                // A muzzle flash is presented on this tick. Show the final barrel angle with it.
                if(tower.FireCooldown<=0)tower.PreviousTurretYaw=tower.TurretYaw;
                return true;
            }
            tower.Status="Richtet Geschütz aus";return false;
        }

        private void Supply(PlanetState p, UnitState u)
        {
            if (u.Cooldown > 0) return;
            var depot = p.Buildings.Find(b => b.Id == u.TargetId && b.Kind == BuildingKind.MilitaryDepot);
            if (depot != null)
            {
                if (!depot.Operational || depot.Destroyed) { u.Status = "Depot ohne Betriebsmittel"; return; }
                if (u.Food < 4 && depot.Inventory[0] - depot.ReservedOutgoing[0] > 0)
                { depot.Inventory[0]--; p.ConsumedTotals[0]++; u.Food++; }
                if (u.Ammunition < Definitions.Get(u.Kind).Ammo && depot.Inventory[3] - depot.ReservedOutgoing[3] > 0)
                { depot.Inventory[3]--; p.ConsumedTotals[3]++; u.Ammunition = Math.Min(Definitions.Get(u.Kind).Ammo, u.Ammunition + Definitions.AmmoPerPart); }
                if (Definitions.CanRepair(u.Kind) && u.Parts < 8 && depot.Inventory[3] - depot.ReservedOutgoing[3] > 0)
                { depot.Inventory[3]--; u.Parts++; }
                u.Status = "Am Depot; Vorräte werden nachgefüllt"; u.Cooldown = Definitions.SupplyTransferSeconds; return;
            }
            var target = p.Units.Find(v => v.Id == u.TargetId && !v.Destroyed);
            if (target == null || u.Kind != UnitKind.Engineer) return;
            if (u.Parts > 0 && target.Ammunition < Definitions.Get(target.Kind).Ammo)
            { u.Parts--; p.ConsumedTotals[3]++; target.Ammunition = Math.Min(Definitions.Get(target.Kind).Ammo, target.Ammunition + Definitions.AmmoPerPart); }
            if (u.Food > 1 && target.Food < 4) { u.Food--; target.Food++; }
            u.Status = u.Parts == 0 ? "Bauteile erschöpft; Depot anfahren" : "Versorgt Verband"; u.Cooldown = Definitions.SupplyTransferSeconds;
        }

        private void Repair(PlanetState p, UnitState u, long targetId)
        {
            var target = p.Units.Find(v => v.Id == targetId && !v.Destroyed);
            var building = p.Buildings.Find(b => b.Id == targetId && !b.Destroyed);
            double maximum = target != null ? Definitions.Get(target.Kind).Health : building != null ? Definitions.BuildingHealth(building.Kind) : 0;
            double health = target != null ? target.Health : building != null ? building.Health : 0;
            if (health >= maximum) { ResetRepair(u); u.Order = UnitOrder.Hold; return; }
            if (u.Parts == 0) { ResetRepair(u); u.Status = "Reparatur benötigt mitgeführte Bauteile"; return; }
            if (u.Kind == UnitKind.MobileWorkshop)
            {
                if (!RepairInterval(u,targetId,ResearchWorkRate(u.OwnerId,Technology.FieldMaintenance))) return;
            }
            else
            {
                u.ActiveRepairTarget = targetId;
                if (u.Cooldown > 0) return;
            }
            health = Math.Min(maximum, health + Definitions.RepairPerPart);
            if (target != null) target.Health = health; else building.Health = health;
            u.Parts--; p.ConsumedTotals[3]++; u.Cooldown = Definitions.SupplyTransferSeconds; u.Status = "Repariert";
            if (health >= maximum || u.Parts == 0) ResetRepair(u);
            if (health >= maximum) u.Order = UnitOrder.Hold;
        }

        private void HurtBuilding(PlanetState p, BuildingState b, double damage,CombatPresentationEvent shot=null)
        {
            if (b.Destroyed) return;
            if ((b.Kind == BuildingKind.Wall || b.Kind == BuildingKind.Gate) && HasTechnology(BuildingOwner(p,b),Technology.ReinforcedWalls))
                damage *= Definitions.ReinforcedDamageFactor;
            b.Health = Math.Max(0, b.Health - damage);
            if (b.Health > 0) return;
            RecordCombatExplosion(p.Id, b.Id, b.X, b.Y,shot);
            // Cancel delivery relationships through the proven return-cargo flow first.
            // Military destruction has zero building-cost recovery; real courier cargo survives.
            var stock = (int[])b.Inventory.Clone();
            int recruits = b.RecruitKind >= 0 && b.RecruitPaid ? Definitions.Get((UnitKind)b.RecruitKind).Crew : 0;
            int minedOre = b.CycleActive && (b.Kind == BuildingKind.Mine || b.Kind == BuildingKind.CrystalMine) ? Definitions.Get(b.Kind).Outputs[b.Kind == BuildingKind.CrystalMine ? 4 : 1] : 0;
            b.Destroyed = true; BeginDeconstruction(p, b);
            p.Population -= recruits;
            p.OreRemaining[b.Y * p.Width + b.X] -= minedOre;
            for (int r = 0; r < Definitions.ResourceCount; r++)
            {
                p.RecoveredTotals[r] -= b.Inventory[r] - stock[r];
                p.LostTotals[r] += stock[r]; b.Inventory[r] = 0;
            }
            b.Destroyed = true; b.Operational = false; b.Ammunition = 0;
            // Outgoing uncollected stock is lost; loaded shipments keep their real cargo.
            for (int i = p.Deliveries.Count - 1; i >= 0; i--)
                if (p.Deliveries[i].SourceId == b.Id)
                { var o = p.Deliveries[i]; p.Buildings.Find(v => v.Id == o.TargetId).ReservedIncoming[(int)o.Resource] -= o.Amount; b.ReservedOutgoing[(int)o.Resource] -= o.Amount; p.Deliveries.RemoveAt(i); }
            for (int i = p.Shipments.Count - 1; i >= 0; i--)
                if (p.Shipments[i].SourceId == b.Id && p.Shipments[i].Phase == ShipmentPhase.Loading)
                { var s = p.Shipments[i]; p.Buildings.Find(v => v.Id == s.TargetId).ReservedIncoming[(int)s.Resource] -= s.Amount; b.ReservedOutgoing[(int)s.Resource] -= s.Amount; RecallCourier(p,s); }
            Emit(p.OwnerId, p.Id, b.Id, "BuildingDestroyed", Definitions.Get(b.Kind).Name + " zerstört.");
        }
    }
}
