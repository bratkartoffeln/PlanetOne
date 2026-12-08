using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public static partial class SaveCodec
    {
        private static void MigrateMilitary(GameState state)
        {
            Require(state.Planets != null, "Alte Weltliste fehlt.");
            foreach (var p in state.Planets)
            {
                Require(p != null && p.Buildings != null, "Alter Koloniezustand fehlt.");
                p.Units = new List<UnitState>(); p.Sightings = new List<SightingState>();
                p.GatePermissions = new List<GatePermission>(); p.LostTotals = new int[Definitions.ResourceCount];
                foreach (var b in p.Buildings)
                {
                    b.Health = Definitions.BuildingHealth(b.Kind); b.Destroyed = false;
                    b.Operational = false; b.Ammunition = 0; b.FireCooldown = 0;
                    b.RecruitKind = -1; b.RecruitPaid = false; b.RecruitProgress = 0;
                }
            }
            state.MilitaryTestFixture = false; state.Version = 3;
        }

        private static void ValidateMilitary(GameState state, PlanetState p, HashSet<int> factions, HashSet<long> entities)
        {
            Goods(p.LostTotals);
            Require(p.Units != null && p.Sightings != null && p.GatePermissions != null && p.Units.Count <= 10000, "Militärzustand fehlt oder ist zu groß.");
            foreach (var b in p.Buildings)
            {
                Require(Finite(b.Health) && b.Health >= 0 && b.Health <= Definitions.BuildingHealth(b.Kind) &&
                    b.Destroyed == (b.Health == 0) && (!b.Destroyed || b.Deconstructing), "Ungültiger Gebäudeschaden.");
                Require(b.Ammunition >= 0 && b.Ammunition <= Definitions.TowerAmmoCapacity &&
                    b.TurretYaw>=0 && b.TurretYaw<360 &&
                    Finite(b.FireCooldown) && b.FireCooldown >= 0 && Finite(b.RecruitProgress) && b.RecruitProgress >= 0,
                    "Ungültige Militärproduktion.");
                Require(b.RecruitKind == -1 || (Enum.IsDefined(typeof(UnitKind), b.RecruitKind) &&
                    Definitions.Producer((UnitKind)b.RecruitKind) == b.Kind && b.Built && !b.Deconstructing &&
                    b.RecruitProgress <= Definitions.Get((UnitKind)b.RecruitKind).Seconds), "Ungültiger Rekrutierungsauftrag.");
                Require(b.RecruitQueue==null || b.RecruitKind>=0 && b.RecruitQueue.TrueForAll(kind=>
                    Enum.IsDefined(typeof(UnitKind),kind) && Definitions.Producer(kind)==b.Kind),"Ungültige Ausbildungswarteschlange.");
                Require(b.RecruitKind != -1 || (!b.RecruitPaid && b.RecruitProgress == 0), "Verwaiste Rekrutierung.");
            }
            foreach (var u in p.Units)
            {
                Require(u != null && u.Id > 0 && entities.Add(u.Id) && factions.Contains(u.OwnerId) &&
                    Enum.IsDefined(typeof(UnitKind), u.Kind) && Enum.IsDefined(typeof(UnitOrder), u.Order) &&
                    Enum.IsDefined(typeof(TargetLayer), u.Layer), "Ungültige Einheit.");
                var d = Definitions.Get(u.Kind);
                if(u.Patrol!=null)
                {
                    var route=u.Patrol;
                    Require(u.Order==UnitOrder.Move && ValidGroundCell(p,route.OtherEnd) && route.OtherField.HasValue==u.GroundField.HasValue,"Ungültige Bodenpatrouille.");
                    if(route.OtherField.HasValue)
                    {
                        var grid=GeodesicGrid.ForPlacement(p);
                        Require(grid.Contains(route.OtherField.Value) && SurfaceSite.Cell(p,grid.Center(route.OtherField.Value)).Equals(route.OtherEnd) &&
                            route.OtherInfantrySlot>=0 && route.OtherInfantrySlot<=3 &&
                            (route.OtherInfantrySlot==0 || Definitions.Producer(u.Kind)==BuildingKind.Barracks),"Ungültiger Patrouillenpunkt.");
                    }
                }
                Require(ValidSteering(u.Steering),"Ungültige Fahrzeugausrichtung.");
                Require(Finite(u.RepairProgress) && u.RepairProgress >= 0 && u.RepairProgress < Definitions.WorkshopRepairSeconds &&
                    Finite(u.DockProgress) && u.DockProgress >= 0 && u.DockProgress <= 1 &&
                    (u.ServiceBay != 0 || u.DockProgress == 0) && u.DepartureTick >= 0 && u.DepartureTick <= state.Tick,
                    "Ungültiger Reparatur- oder Ausfahrtfortschritt.");
                if(u.GroundField.HasValue || u.NextGroundField.HasValue)
                {
                    var grid=GeodesicGrid.ForPlacement(p);
                    Require(u.GroundField.HasValue && grid.Contains(u.GroundField.Value) && (!u.NextGroundField.HasValue ||
                        grid.Contains(u.NextGroundField.Value)),"Ungültiges Formationsfeld.");
                }
                if(u.FieldCourse!=null)
                {
                    Require(u.GroundField.HasValue && u.FieldCourse.Count>0,"Fahrweg ohne Zielfeld.");
                    foreach(var q in u.FieldCourse)Require(Finite(q.X) && Finite(q.Y) && q.X>=-1 && q.X<=p.Width+1 &&
                        q.Y>=-1 && q.Y<=(p.Height+1)*HexGrid.RowHeight,"Ungültiger Punkt im Oberflächenfahrweg.");
                }
                Require(u.InfantrySlot>=0 && u.InfantrySlot<=3 && (u.InfantrySlot==0 || Definitions.Producer(u.Kind)==BuildingKind.Barracks),"Ungültiger Infanteriestandplatz.");
                Require(Finite(u.X) && Finite(u.Y) && u.X >= -1 && u.Y >= -1 && u.X <= p.Width && u.Y <= p.Height &&
                    ValidGroundCell(p,HexGrid.CellAt(u.X,u.Y)) &&
                    Finite(u.Health) && u.Health >= 0 && u.Health <= d.Health && u.Destroyed == (u.Health == 0), "Ungültiger Einheitenort oder Schaden.");
                Require(u.Ammunition >= 0 && u.Ammunition <= d.Ammo && u.Food >= 0 && u.Food <= 4 && u.Parts >= 0 && u.Parts <= 8 &&
                    (Definitions.CanRepair(u.Kind) || u.Parts == 0) && Finite(u.Cooldown) && u.Cooldown >= 0 &&
                    Finite(u.RationTime) && u.RationTime >= 0 && u.RationTime < Definitions.RationSeconds + 0.000001,
                    "Ungültige Einheitenvorräte.");
                Require(u.Layer == TargetLayer.Ground || state.MilitaryTestFixture, "Übergangsziel benötigt eine ausgewiesene P12-Testfixture.");
                Require(u.Path != null && Finite(u.PathDistance) && u.PathDistance >= 0 &&
                    u.PathDistance <= Math.Max(0, u.Path.Count - 1), "Ungültiger Bodenweg.");
                Require(u.GoalX >= 0 && u.GoalY >= 0 && u.GoalX < p.Width && u.GoalY < p.Height, "Ungültiges Bodenziel.");
                for (int i = 0; i < u.Path.Count; i++)
                {
                    var c = u.Path[i];
                    Require(c.X >= 0 && c.Y >= 0 && c.X < p.Width && c.Y < p.Height, "Bodenweg außerhalb der Karte.");
                    if (i > 0) Require(u.DirectPath?c.X!=u.Path[i-1].X||c.Y!=u.Path[i-1].Y:PlanetGrid.Adjacent(p,c, u.Path[i - 1]), "Ungültige Bodenwegpunkte.");
                }
                if (u.Path.Count > 0 && (u.Traffic==null||!u.Traffic.Yielding))
                {
                    int i = Math.Min((int)u.PathDistance, u.Path.Count - 1);
                    var a = u.Path[i]; var b = u.Path[Math.Min(i + 1, u.Path.Count - 1)]; double t = u.PathDistance - i;
                    if(u.DirectPath)
                    {
                        var expected=i+1<u.Path.Count?GameSimulation.DirectGroundPosition(p,u,i,t):HexGrid.ToWorld(a.X,a.Y);
                        var at=HexGrid.ToWorld(u.X,u.Y);
                        Require(Math.Abs(at.X-expected.X)<.000001&&Math.Abs(at.Y-expected.Y)<.000001,"Direkter Bodenweg und Position widersprechen sich.");
                    }
                    else
                    {
                        var expected=PlanetGrid.EdgePosition(p.Width,p.Height,a,b,t);
                        var at=HexGrid.ToWorld(u.X,u.Y);
                        Require(Math.Abs(expected.X-at.X)<.000001 && Math.Abs(expected.Y-at.Y)<.000001,
                            "Bodenweg und Einheitenposition widersprechen sich.");
                    }
                }
                ValidateGroundTraffic(state,p,u.Traffic);
                Require(u.Traffic==null||!u.Traffic.Docked,"Bodentruppe besitzt einen ungültigen Fahrzeugdockzustand.");
                if(u.Traffic!=null&&u.Traffic.Yielding)
                {
                    var expected=GameSimulation.YieldPosition(p.Width,p.Height,u.Traffic);var at=GameSimulation.GroundUnitPosition(u);
                    Require(Math.Abs(at.X-expected.X)<.000001&&Math.Abs(at.Y-expected.Y)<.000001,"Ausweichweg und Einheitenposition widersprechen sich.");
                }
            }
            if(p.Id>0)
            {
                var cargoIndices=new HashSet<int>();var fieldIndices=new HashSet<int>();var positions=new List<SimPoint>();var radii=new List<double>();
                foreach(var unit in p.Units)if(!unit.Destroyed&&unit.Layer==TargetLayer.Ground){if(unit.GroundField.HasValue)fieldIndices.Add(positions.Count);positions.Add(GameSimulation.GroundUnitPosition(unit));radii.Add(GameSimulation.GroundUnitRadius(unit.Kind));}
                foreach(var shipment in p.Shipments)
                {
                    ValidateGroundTraffic(state,p,shipment.Traffic);
                    if(GameSimulation.GroundCourierDocked(shipment))
                    {
                        var at=GameSimulation.GroundCourierPosition(shipment);
                        Require(p.Buildings.Exists(b=>(b.Id==shipment.SourceId||b.Id==shipment.TargetId||b.Id==shipment.HomeId)&&GroundAtBuilding(p,at,b,GameSimulation.IsConstructionVehicle(shipment) && b.Id==shipment.TargetId)),"Innenfahrzeug steht außerhalb seines tatsächlichen Gebäudes.");
                    }
                    else {cargoIndices.Add(positions.Count);positions.Add(GameSimulation.GroundCourierPosition(shipment));radii.Add(GameSimulation.GroundCourierRadius(shipment));}
                }
                for(int i=0;i<positions.Count;i++)for(int j=i+1;j<positions.Count;j++)
                {if(cargoIndices.Contains(i)&&cargoIndices.Contains(j)) continue;double dx=positions[i].X-positions[j].X,dy=positions[i].Y-positions[j].Y;double radius=radii[i]+radii[j]-GameSimulation.GroundTrafficTolerance;Require(fieldIndices.Contains(i)||fieldIndices.Contains(j)?CourierCourse.Distance(p,positions[i],positions[j])>=radius:dx*dx+dy*dy>=radius*radius,"Bodeneinheiten oder Fahrzeuge überlagern sich.");}
            }
            if(p.Surveys!=null)
            {
                var owners=new HashSet<int>();
                foreach(var map in p.Surveys)
                    Require(map!=null && factions.Contains(map.FactionId) && owners.Add(map.FactionId) &&
                        map.Cells!=null && map.Cells.Length==(p.Terrain.Length+7)/8 &&
                        (map.GeographicCells==null || map.GeographicCells.Length==(GeodesicGrid.For(p).Count+7)/8),"Ungültige Erkundungskarte.");
            }
            var sightings = new HashSet<string>();
            foreach (var s in p.Sightings)
                Require(s != null && factions.Contains(s.FactionId) && s.EntityId > 0 && s.EntityId < state.NextEntityId &&
                    s.Tick >= 0 && s.Tick <= state.Tick && s.X >= 0 && s.Y >= 0 && s.X < p.Width && s.Y < p.Height &&
                    sightings.Add(s.FactionId + ":" + s.EntityId), "Ungültige letzte Sichtung.");
            var gates = new HashSet<string>();
            foreach (var g in p.GatePermissions)
                Require(g != null && factions.Contains(g.FactionId) &&
                    p.Buildings.Exists(b => b.Id == g.GateId && b.Kind == BuildingKind.Gate) &&
                    gates.Add(g.FactionId + ":" + g.GateId), "Ungültiges Torrecht.");
        }
        private static bool ValidGroundCell(PlanetState p,GridCell at)
        {return at.X>=0 && at.Y>=0 && at.X<p.Width && at.Y<p.Height;}

        private static void ValidateGroundTraffic(GameState state,PlanetState planet,GroundTrafficState traffic)
        {
            if(traffic==null)return;
            Require(traffic.WaitTicks>=0&&Finite(traffic.Progress)&&traffic.Progress>=0&&traffic.Progress<=1&&Finite(traffic.StartX)&&Finite(traffic.StartY)&&Finite(traffic.RequestX)&&Finite(traffic.RequestY),"Ungültiger Bodenverkehrszustand.");
            Require(Finite(traffic.YieldFraction) && traffic.YieldFraction>=0 && traffic.YieldFraction<=1,"Ungültige Ausweichstrecke.");
            Require(!traffic.Yielding || (!traffic.Docked||traffic.Progress==1)&&traffic.YieldForId>0&&traffic.YieldForId<state.NextEntityId&&traffic.YieldSinceTick>=0&&traffic.YieldSinceTick<=state.Tick&&traffic.GoalX>=0&&traffic.GoalY>=0&&traffic.GoalX<planet.Width&&traffic.GoalY<planet.Height,"Ungültiges Ausweichmanöver.");
            Require(!traffic.Yielding || traffic.StartX>=-1&&traffic.StartX<=planet.Width+1&&traffic.StartY>=-1&&traffic.StartY<=planet.Height&&ValidGroundCell(planet,HexGrid.FromWorld(traffic.StartX,traffic.StartY)),"Ausweichfahrt beginnt außerhalb der Karte.");
        }
        private static bool GroundAtBuilding(PlanetState p,SimPoint position,BuildingState building,bool work)
        {
            var dock=SurfaceSite.DockPoint(p,building,work);
            if(CourierCourse.Distance(p,position,dock)<.00001)return true;
            {
                var shape=new SurfaceSite.Footprint(p,building.Kind,building.X,building.Y,building.Site);
                var at=CourierCourse.Normal(p,position);
                var grid=GeodesicGrid.ForPlacement(p);int field=grid.Nearest(shape.Normal);double radius=PlanetGrid.SurfaceRadius(p);
                for(int side=0;side<grid.Degree(field);side++)
                    if(at.SquaredDistance(shape.ClearEdge(SurfaceSite.EdgeBerth(grid,field,side,radius)))*radius*radius<1e-8)return true;
                for(int side=1;side<=16;side++)
                    if(at.SquaredDistance(shape.ServiceSide(side,false))*Math.Pow(PlanetGrid.SurfaceRadius(p),2)<1e-8)return true;
            }
            var center=HexGrid.ToWorld(building.X,building.Y);
            double dx=center.X-position.X,dy=center.Y-position.Y;
            return dx*dx+dy*dy<=(GameSimulation.RoadLaneOffset+.000001)*(GameSimulation.RoadLaneOffset+.000001);
        }
    }
}
