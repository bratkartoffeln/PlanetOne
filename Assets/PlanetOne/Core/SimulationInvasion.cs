using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public static partial class Definitions
    {
        public const int ShieldParts=6,ShieldElectronics=4,ShieldRefitSeconds=8,ShieldRechargeDelay=8;
    }

    public sealed partial class GameSimulation
    {
        public static int BuildingOwner(PlanetState p, BuildingState b) { return b.OwnerId < 0 ? 0 : b.OwnerId == 0 ? p.OwnerId : b.OwnerId; }
        private ShipState ActiveShip(long id) { return State.Ships.Find(s=>s.Id==id && !s.Destroyed && !s.Consumed); }
        private bool EnemyNear(PlanetState p, int owner, double x, double y, double radius)
        { return p.Units.Exists(u=>!u.Destroyed && u.Layer==TargetLayer.Ground && AtWar(owner,u.OwnerId) && HexGrid.Distance(u.X,u.Y,x,y)<=radius); }
        // A circular cap with the range of the original atlas at its mean cell area.
        public static double ShieldAngle(PlanetState p,double range=Definitions.ShieldRadius) =>
            range*Math.Sqrt(4*Math.PI/(p.Width*(double)p.Height*HexGrid.RowHeight));
        internal static bool WithinShieldRange(PlanetState p,double x,double y,int sx,int sy,SurfaceSite site,double range)
        {
            var origin=SurfaceSite.Position(sx,sy,site);
            var center=PlanetGeography.Direction(p,origin.X,origin.Y/HexGrid.RowHeight);
            var target=PlanetGeography.Direction(p,HexGrid.ToWorld(x,y).X,y);
            return GeodesicGrid.Dot(center,target)>=Math.Cos(ShieldAngle(p,range))-1e-12;
        }
        public bool Shielded(PlanetState p, int attacker, double x, double y)
        { return p.Buildings.Exists(b=>b.Kind==BuildingKind.ShieldGenerator && b.Operational && !b.Destroyed && AtWar(attacker,BuildingOwner(p,b)) && WithinShieldRange(p,x,y,b.X,b.Y,b.Site,Definitions.ShieldRadius)); }
        public bool LocalOrbitThreat(int faction, int planet)
        { var pos=GetOrbitPosition(planet); return State.Ships.Exists(s=>IsShipVisible(faction,s) && AtWar(faction,s.OwnerId) && Definitions.SpaceWeapons[(int)s.Kind].Damage>0 && (s.FlightPosition-pos).Length<=Definitions.OrbitalRadius); }
        public string LandingError(ShipState s, PlanetState p, int x, int y)
        {
            if(s.Kind!=ShipKind.LandingTransport || s.TransportPhase!=TransportPhase.Space) return "Landungstransporter im Raum benötigt.";
            if(State.Evacuations.Exists(e=>e.Guest==s.OwnerId&&e.PlanetId==p.Id&&e.Ships.Contains(s.Id)&&e.UntilTick>State.Tick))return "Evakuierungsträger darf während der Räumungsfrist nicht erneut landen.";
            if(!IsPlanetVisible(s.OwnerId,p.Id) || (s.FlightPosition-GetOrbitPosition(p.Id)).Length>Definitions.OrbitalRadius) return "Zielwelt zuerst aufklären und nahen Orbit erreichen.";
            if(p.OwnerId!=0 && p.OwnerId!=s.OwnerId && !AtWar(s.OwnerId,p.OwnerId) && !(HasAccess(s.OwnerId,p.OwnerId,p.Id,AccessRight.Landing)&&HasAccess(s.OwnerId,p.OwnerId,p.Id,AccessRight.Stationing))) return "Keine militärische Landeberechtigung im Frieden.";
            if(Shielded(p,s.OwnerId,x,y)) return "Aktiver Schild: anderen Landeort wählen.";
            foreach(var cell in HexGrid.LandingCells(x,y))
                if(!Inside(p,cell.X,cell.Y) || p.Terrain[cell.Y*p.Width+cell.X]!=0 || Shielded(p,s.OwnerId,cell.X,cell.Y) || p.Buildings.Exists(b=>!b.Destroyed && b.X==cell.X && b.Y==cell.Y) || p.Units.Exists(u=>!u.Destroyed && HexGrid.Distance(u.X,u.Y,cell.X,cell.Y)<0.7)) return "Freie Landezone aus Zentrum und sechs Nachbarwaben benötigt.";
            if(State.Ships.Exists(v=>v.Id!=s.Id && !v.Destroyed && v.TargetPlanetId==p.Id && v.TransportPhase!=TransportPhase.Space && HexGrid.Steps(v.LandingX,v.LandingY,x,y)<=2)) return "Landefläche ist bereits reserviert.";
            return null;
        }
        private bool AtLoadingPoint(ShipState s, PlanetState p, UnitState u)
        {
            if(s.Kind!=ShipKind.LandingTransport || s.Troops.Count>=Definitions.TroopCapacity || u==null || u.Destroyed || u.OwnerId!=s.OwnerId || u.Layer!=TargetLayer.Ground) return false;
            if(s.TransportPhase==TransportPhase.Landed) return s.TargetPlanetId==p.Id && HexGrid.Distance(u.X,u.Y,s.LandingX,s.LandingY)<=1.5;
            var port=p.Buildings.Find(b=>PortOwned(b,s.OwnerId) && b.Operational);
            return s.TransportPhase==TransportPhase.Space && port!=null && AtPlanetDock(s,p.Id) && HexGrid.Distance(u.X,u.Y,port.X,port.Y)<=1.5;
        }
        private void ApplyInvasion(SimCommand c)
        {
            var p=FindPlanet(c.PlanetId); var s=ActiveShip(c.ActorId); string error=null;
            if(c.Kind==CommandKind.CaptureBuilding || c.Kind==CommandKind.RestoreHeadquarters || c.Kind==CommandKind.EstablishBeachhead)
            { ApplyGroundInvasion(p,c); return; }
            if(s==null || s.OwnerId!=c.IssuerId) error="Eigenes aktives Schiff benötigt.";
            else if(c.Kind==CommandKind.LoadTroop)
            {
                var u=p.Units.Find(v=>v.Id==c.TargetId);
                if(u!=null && u.Kind==UnitKind.SurveyBoat)error="Wasserfahrzeuge bleiben auf dem Gewässer.";
                else if(!AtLoadingPoint(s,p,u)) error="Truppe muss am eigenen Hafen oder neben dem gelandeten Träger stehen; vier Plätze maximal.";
                else
                {
                    if(u.Food==0 && s.Cargo[0]>0){s.Cargo[0]--;p.ConsumedTotals[0]++;u.Food++;}
                    p.Units.Remove(u);u.Order=UnitOrder.Hold;u.Path.Clear();u.PathDistance=0;u.Traffic=null;
                    u.GroundField=null;u.NextGroundField=null;u.FieldCourse=null;u.FieldRetryTick=0;
                    u.X=u.Y=u.GoalX=u.GoalY=0;s.Troops.Add(u);s.Status="Verladen: "+s.Troops.Count+" / 4";
                }
            }
            else if(c.Kind==CommandKind.UnloadTroop)
            {
                if(State.Evacuations.Exists(e=>e.Guest==s.OwnerId&&e.PlanetId==p.Id&&e.UntilTick>State.Tick&&e.Ships.Contains(s.Id))) {Report(c,false,"EvacuationOnly","Räumung erlaubt nur Einladen und Abflug.");return;}
                var u=s.Troops.Find(v=>v.Id==c.TargetId && !v.Destroyed);
                if(u==null || s.TransportPhase!=TransportPhase.Landed || s.TargetPlanetId!=p.Id) error="Geladene Einheit und gelandeter Träger benötigt.";
                else
                {
                    GridCell? cell=null;
                    foreach(var landingCell in HexGrid.LandingCells(s.LandingX,s.LandingY))
                    { int x=landingCell.X,y=landingCell.Y; if(GroundCellAvailable(p,u.OwnerId,u.Kind,x,y)) cell=new GridCell(x,y); }
                    if(!cell.HasValue) error="Landefläche belegt; Truppen zuerst wegbewegen.";
                    else { s.Troops.Remove(u); u.X=u.GoalX=cell.Value.X; u.Y=u.GoalY=cell.Value.Y; u.Status="Gelandet"; p.Units.Add(u); }
                }
            }
            else if(c.Kind==CommandKind.LandTransport)
            {
                error=LandingError(s,p,c.X,c.Y);
                if(error==null) { s.TransportPhase=TransportPhase.Descending; s.TargetPlanetId=p.Id; s.LandingX=c.X; s.LandingY=c.Y; s.ActionProgress=0; s.Order=ShipOrder.Hold; Emit(s.OwnerId,p.Id,s.Id,"Descent","Abstieg auf "+p.Name+"; Träger angreifbar."); if(p.OwnerId!=0 && p.OwnerId!=s.OwnerId) Emit(p.OwnerId,p.Id,s.Id,"EnemyDescent","Feindlicher Abstieg auf "+p.Name+"."); }
            }
            else if(c.Kind==CommandKind.LaunchTransport)
            {
                if(s.TransportPhase!=TransportPhase.Landed) error="Träger ist nicht gelandet.";
                else { s.TransportPhase=TransportPhase.Ascending; s.ActionProgress=0; s.Status="Evakuierung: Aufstieg"; }
            }
            else if(c.Kind==CommandKind.LoadShipSupplies)
            {
                var port=FindBuilding(c.TargetId);
                if(c.IntValue<0 || c.IntValue>=Definitions.ResourceCount || c.Amount>CargoRocket.Capacity || c.Amount<=0 || s.Kind!=ShipKind.LandingTransport || !PortOwned(port,c.IssuerId) || !port.Operational || s.TransportPhase!=TransportPhase.Space || !AtPlanetDock(s,port.PlanetId)) error="Träger am betriebsfähigen eigenen Hafen und gültige Menge benötigt.";
                else if(Total(s.Cargo)+c.Amount>Definitions.Ships[(int)s.Kind].Capacity || port.Inventory[c.IntValue]-port.ReservedOutgoing[c.IntValue]<c.Amount) error="Frachtraum oder freie Hafenware fehlt.";
                else StartRocket(s,port,RocketMission.Supplies,RocketManifest(c.IntValue,c.Amount));
            }
            else if(s.TransportPhase!=TransportPhase.Space || s.Kind==ShipKind.OrbitalYard) error="Bewegliches Schiff im Raum benötigt.";
            else if(c.Kind==CommandKind.AttackShip)
            {
                var target=ActiveShip(c.TargetId);
                if(target==null || !IsShipVisible(c.IssuerId,target) || !AtWar(c.IssuerId,target.OwnerId) || ProtectedShip(c.IssuerId,target) || Definitions.SpaceWeapons[(int)s.Kind].Damage==0) error="Aufgeklärtes feindliches Raumziel und bewaffnetes Schiff benötigt.";
                else { CancelFreight(s); s.CombatTargetId=target.Id; s.Order=ShipOrder.Attack; }
            }
            else if(c.Kind==CommandKind.RetreatShip)
            { if(!IsPlanetKnown(c.IssuerId,p.Id)) error="Rückzugswelt unbekannt."; else { CancelFreight(s); s.AutoSupply=false; s.Order=ShipOrder.Retreat; s.TargetPlanetId=p.Id; } }
            else if(c.Kind==CommandKind.InstallShipShield)
            {
                var yard=ActiveShip(c.TargetId);
                if(s.ShieldInstalled || yard==null || yard.Kind!=ShipKind.OrbitalYard || yard.OwnerId!=s.OwnerId)
                    error="Eine eigene Orbitalwerft und ein Schiff ohne Schild werden benötigt.";
                else if(s.Freight!=null || s.Mining!=null || ShipPledged(s.Id))
                    error="Den laufenden Einsatz zuerst abschließen.";
                else {s.Order=ShipOrder.ShieldRefit;s.CombatTargetId=yard.Id;s.AutoSupply=false;ResetSpaceDestination(s);}
            }
            else if(c.Kind==CommandKind.RepairShip)
            {
                var yard=ActiveShip(c.TargetId);
                if(yard==null || yard.Kind!=ShipKind.OrbitalYard || !HasAccess(c.IssuerId,yard.OwnerId,yard.TargetPlanetId,AccessRight.Repair)) error="Eigene oder vertraglich freigegebene Orbitalwerft benötigt.";
                else { CancelFreight(s); s.CombatTargetId=yard.Id; s.Order=ShipOrder.Repair; }
            }
            else if(c.Kind==CommandKind.OrbitalBombard)
            {
                if(s.Kind!=ShipKind.TorpedoShip || s.Ammunition<2 || !Inside(p,c.X,c.Y) || !IsCellVisible(p,c.IssuerId,c.X,c.Y) || !AtWar(c.IssuerId,p.OwnerId) || (s.FlightPosition-GetOrbitPosition(p.Id)).Length>Definitions.OrbitalRadius) error="Torpedoschiff im nahen Orbit, zwei Munition und aktuelle Bodenaufklärung benötigt.";
                else { s.Order=ShipOrder.Bombard; s.TargetPlanetId=p.Id; s.LandingX=c.X; s.LandingY=c.Y; s.ActionProgress=0; Emit(p.OwnerId,p.Id,s.Id,"OrbitalWarning","Orbitalfeuer angekündigt: "+c.X+" / "+c.Y); }
            }
            else error="Unbekannter Invasionsbefehl.";
            if(error==null && s!=null && (c.Kind==CommandKind.AttackShip || c.Kind==CommandKind.RetreatShip || c.Kind==CommandKind.RepairShip ||
                c.Kind==CommandKind.InstallShipShield || c.Kind==CommandKind.OrbitalBombard))
            {ClearAutoCombat(s);ResetSpaceDestination(s);}
            Report(c,error==null,error==null?"InvasionOrderAccepted":"InvalidInvasionOrder",error??"Auftrag angenommen.");
        }
        private void ApplyGroundInvasion(PlanetState p, SimCommand c)
        {
            var u=p.Units.Find(v=>v.Id==c.ActorId && !v.Destroyed && v.OwnerId==c.IssuerId && v.Layer==TargetLayer.Ground);
            string error=null; var b=p.Buildings.Find(v=>v.Id==c.TargetId);
            if(u==null) error="Eigene aktive Bodeneinheit benötigt.";
            else if(EvacuatingUnit(p,u)) error="Räumung: Besetzung und Feldbau gesperrt.";
            else if(c.Kind==CommandKind.EstablishBeachhead)
            {
                if(u.Kind!=UnitKind.Engineer || u.Parts<Definitions.BeachheadParts || u.Food<1 || !Inside(p,c.X,c.Y) || !CanTraverse(p,u.OwnerId,u.Kind,c.X,c.Y) || HexGrid.Distance(u.X,u.Y,c.X,c.Y)>1.5 || EnemyNear(p,u.OwnerId,c.X,c.Y,2) || State.Beachheads.Exists(h=>!h.Destroyed && h.PlanetId==p.Id && h.X==c.X && h.Y==c.Y)) error="Pionier mit vier Bauteilen und Nahrung an freier gesicherter Fläche benötigt.";
                else { u.Parts-=Definitions.BeachheadParts; u.Food--; p.ConsumedTotals[3]+=Definitions.BeachheadParts; State.Beachheads.Add(new BeachheadState {Id=State.NextEntityId++,OwnerId=u.OwnerId,PlanetId=p.Id,X=c.X,Y=c.Y,Food=1}); }
            }
            else if(c.Kind==CommandKind.RestoreHeadquarters)
            {
                if(u.Kind!=UnitKind.Engineer || u.Parts<4 || b==null || b.Kind!=BuildingKind.Headquarters || !b.Destroyed || b.RestoreWorkerId!=0 || HexGrid.Distance(u.X,u.Y,b.X,b.Y)>1.5 || EnemyNear(p,u.OwnerId,b.X,b.Y,Definitions.CaptureRadius)) error="Pionier mit vier Bauteilen an gesicherter freier Verwaltungsruine benötigt.";
                else { u.Parts-=4; p.ConsumedTotals[3]+=4; b.RestoreWorkerId=u.Id; b.RestoreProgress=0; }
            }
            else if(b==null || b.Destroyed || !b.Built || u.Kind!=UnitKind.Infantry || (BuildingOwner(p,b)!=0 && !AtWar(u.OwnerId,BuildingOwner(p,b))) || HexGrid.Distance(u.X,u.Y,b.X,b.Y)>1.5) error="Infanterie muss unmittelbar am feindlichen intakten Gebäude stehen.";
            else { if(b.CapturingFaction==0 || CaptureOwner(b.CapturingFaction,p.Id)!=CaptureOwner(u.OwnerId,p.Id)){b.CapturingFaction=u.OwnerId;b.CaptureProgress=0;} u.Order=UnitOrder.Hold; u.Path.Clear(); u.PathDistance=0; }
            Report(c,error==null,error==null?"GroundInvasionAccepted":"InvalidGroundInvasion",error??"Bodenauftrag angenommen.");
        }
        private void TickInvasion()
        {
            AdvanceMissiles();
            foreach(var s in new List<ShipState>(State.Ships))
            {
                if(s.Destroyed || s.Consumed) continue;
                if(s.ShieldInstalled)
                {
                    if(s.ShieldDelay>0)s.ShieldDelay=Math.Max(0,s.ShieldDelay-Definitions.TickSeconds);
                    else s.ShieldCharge=Math.Min(s.ShieldCapacity,s.ShieldCharge+s.ShieldCapacity*Definitions.TickSeconds/20);
                }
                s.Cooldown=Math.Max(0,s.Cooldown-Definitions.TickSeconds);
                if(s.Kind==ShipKind.OrbitalYard) { TickYard(s); continue; }
                if(evadingMissiles.Contains(s.Id))continue;
                if(s.Rocket!=null) continue;
                if(s.TransportPhase!=TransportPhase.Space) { TickTransport(s); continue; }
                if(s.Order==ShipOrder.Retreat) { if(MoveShip(s,GetOrbitPosition(s.TargetPlanetId))) s.Order=ShipOrder.Guard; s.Status="Geordneter Rückzug"; continue; }
                if(s.Order==ShipOrder.Repair) { TickShipRepair(s); continue; }
                if(s.Order==ShipOrder.ShieldRefit) { TickShieldRefit(s); continue; }
                if(s.Order==ShipOrder.Bombard) { TickBombard(s); continue; }
                var weapon=Definitions.SpaceWeapons[(int)s.Kind]; if(weapon.Damage==0) continue;
                ShipState enemy=null;
                if(s.Order==ShipOrder.Attack || s.AutoCombatTargetId!=0)
                {
                    bool ordered=s.Order==ShipOrder.Attack;
                    enemy=ActiveShip(ordered?s.CombatTargetId:s.AutoCombatTargetId);
                    if(enemy==null || !AtWar(s.OwnerId,enemy.OwnerId) || !IsShipVisible(s.OwnerId,enemy) || ProtectedShip(s.OwnerId,enemy))
                    {
                        if(ordered){s.Order=ShipOrder.Hold;s.CombatTargetId=0;}
                        s.AutoCombatTargetId=0;s.Status="Zielkontakt beendet";continue;
                    }
                    double distance=(s.FlightPosition-enemy.FlightPosition).Length;
                    if(enemy.Order==ShipOrder.Retreat && distance>weapon.Range)
                    {
                        if(ordered){s.Order=ShipOrder.Hold;s.CombatTargetId=0;}
                        s.AutoCombatTargetId=0;s.Status="Gefecht beendet · Ziel entkommen";continue;
                    }
                    if(distance>weapon.Range){MoveShip(s,enemy.FlightPosition);s.Status="Verfolgt Schiff #"+enemy.Id;}
                    else ManeuverInCombat(s,enemy,weapon.Range);
                }
                else
                {
                    foreach(var target in State.Ships) if(AtWar(s.OwnerId,target.OwnerId) && (s.FlightPosition-target.FlightPosition).Length<=weapon.Range && IsShipVisible(s.OwnerId,target) && !ProtectedShip(s.OwnerId,target)) { enemy=target; break; }
                }
                if(enemy==null || ProtectedShip(s.OwnerId,enemy) || s.Cooldown>0 || s.Ammunition==0 || (s.FlightPosition-enemy.FlightPosition).Length>weapon.Range) continue;
                s.Ammunition--; s.Cooldown=weapon.Interval;
                var kind=s.Kind==ShipKind.TorpedoShip?CombatVisualKind.MissileLaunch:
                    s.Kind==ShipKind.Corvette?CombatVisualKind.Laser:CombatVisualKind.Cannon;
                if(kind==CombatVisualKind.MissileLaunch)
                {
                    var launch=RecordCombatShot(kind,0,s.Id,s.X,s.Y,0,enemy.Id,enemy.X,enemy.Y);
                    if(launch!=null){launch.HitObserved=false;launch.ImpactVisible=false;}
                    if(State.Missiles==null)State.Missiles=new List<SpaceMissile>();
                    var direction=enemy.FlightPosition-s.FlightPosition;
                    State.Missiles.Add(new SpaceMissile { Owner=s.OwnerId,Target=enemy.Id,Position=s.FlightPosition,
                        Velocity=direction*(1/Math.Max(.001,direction.Length))+new SimPoint(0,0,.32),Remaining=4,RangeLeft=Definitions.MissileFlightRange });
                }
                else if(kind==CombatVisualKind.Laser)
                {
                    var beam=RecordCombatShot(kind,0,s.Id,s.X,s.Y,0,enemy.Id,enemy.X,enemy.Y);
                    HurtShip(enemy,weapon.Damage,beam);
                }
                else FireRound(kind,s.OwnerId,0,s.Id,s.X,s.Y,0,enemy.Id,enemy.X,enemy.Y,weapon.Damage);
                s.Status="Raumgefecht gegen #"+enemy.Id;
                Emit(enemy.OwnerId,enemy.TargetPlanetId,enemy.Id,"ShipUnderAttack","Schiff #"+enemy.Id+" unter Beschuss.");
            }
            foreach(var p in State.Planets) { TickOrbitalDefense(p); TickOccupation(p); }
            foreach(var h in State.Beachheads) TickBeachhead(h);
        }

        private readonly Dictionary<long,int> fleetPursuers=new Dictionary<long,int>();
        private readonly List<ShipState> seekingContact=new List<ShipState>();

        private static void ClearAutoCombat(ShipState ship)
        {
            ship.AutoCombatTargetId=0;ship.CombatOrigin=null;ship.CombatOriginPlanetId=0;
        }

        private SimPoint CombatReturnPoint(ShipState ship)
        {
            var origin=ship.CombatOrigin.Value;
            return ship.CombatOriginPlanetId!=0?origin+GetOrbitPosition(ship.CombatOriginPlanetId):origin;
        }

        private void AssignFleetContacts()
        {
            foreach(var faction in State.Factions)
            {
                fleetPursuers.Clear();seekingContact.Clear();
                foreach(var ship in State.Ships)
                {
                    if(ship.OwnerId!=faction.Id)continue;
                    bool ready=OccupiesSpace(ship) && ship.Ammunition>0 && ship.Rocket==null &&
                        Definitions.SpaceWeapons[(int)ship.Kind].Damage>0;
                    bool duty=ship.Order==ShipOrder.Hold || ship.Order==ShipOrder.Guard ||
                        ship.Order==ShipOrder.Patrol || ship.Order==ShipOrder.Escort;
                    bool autonomous=ready && duty;
                    long previous=ship.AutoCombatTargetId;
                    if(!autonomous || previous!=0 && !FleetContact(ship,ActiveShip(previous),Definitions.FleetPursuitRange))
                        ship.AutoCombatTargetId=0;
                    if(!OccupiesSpace(ship) || !duty)ClearAutoCombat(ship);
                    else if(previous!=0 && ship.AutoCombatTargetId==0)ResetSpaceDestination(ship);
                    long target=ready && ship.Order==ShipOrder.Attack?ship.CombatTargetId:ship.AutoCombatTargetId;
                    if(target!=0){fleetPursuers.TryGetValue(target,out int count);fleetPursuers[target]=count+1;}
                    else if(autonomous)seekingContact.Add(ship);
                }
                foreach(var ship in seekingContact)
                {
                    ShipState best=null;int fewest=int.MaxValue;double nearest=double.MaxValue;
                    foreach(var enemy in State.Ships)
                    {
                        if(!FleetContact(ship,enemy,Definitions.FleetContactRange))continue;
                        fleetPursuers.TryGetValue(enemy.Id,out int count);
                        double distance=(ship.FlightPosition-enemy.FlightPosition).LengthSquared;
                        if(count>fewest || count==fewest && (distance>nearest || distance==nearest && best!=null && enemy.Id>=best.Id))continue;
                        best=enemy;fewest=count;nearest=distance;
                    }
                    if(best==null)continue;
                    if(!ship.CombatOrigin.HasValue)
                    {
                        ship.CombatOriginPlanetId=ship.StationPlanetId;
                        if(ship.Order==ShipOrder.Guard && (ship.FlightPosition-GetOrbitPosition(ship.TargetPlanetId)).Length<=Definitions.OrbitalRadius)
                            ship.CombatOriginPlanetId=ship.TargetPlanetId;
                        ship.CombatOrigin=ship.CombatOriginPlanetId==0?ship.FlightPosition:
                            ship.FlightPosition-GetOrbitPosition(ship.CombatOriginPlanetId);
                    }
                    ship.AutoCombatTargetId=best.Id;fleetPursuers[best.Id]=fewest+1;
                    ResetSpaceDestination(ship);
                }
            }
        }

        private bool FleetContact(ShipState ship,ShipState enemy,double radius)
        {
            if(enemy==null || enemy.OwnerId==ship.OwnerId || !OccupiesSpace(enemy) ||
                Definitions.SpaceWeapons[(int)enemy.Kind].Damage==0)return false;
            double distance=(ship.FlightPosition-enemy.FlightPosition).LengthSquared;
            double range=Definitions.SpaceWeapons[(int)ship.Kind].Range;
            if(distance>radius*radius || !AtWar(ship.OwnerId,enemy.OwnerId) ||
                !IsShipVisible(ship.OwnerId,enemy) || ProtectedShip(ship.OwnerId,enemy))return false;
            if(distance<=range*range)return true;
            if(enemy.Order==ShipOrder.Retreat)return false;
            if(ship.CombatOrigin.HasValue && (enemy.FlightPosition-CombatReturnPoint(ship)).LengthSquared>
                Definitions.FleetPursuitRange*Definitions.FleetPursuitRange)return false;
            if(ship.Order==ShipOrder.Guard)
                return (enemy.FlightPosition-GetOrbitPosition(ship.TargetPlanetId)).LengthSquared<=radius*radius;
            if(ship.Order==ShipOrder.Escort)
            {
                var convoy=ActiveShip(ship.EscortId);
                return convoy!=null && (enemy.FlightPosition-convoy.FlightPosition).LengthSquared<=radius*radius;
            }
            return true;
        }

        private void ManeuverInCombat(ShipState ship,ShipState enemy,double range)
        {
            var outward=ship.FlightPosition-enemy.FlightPosition;
            double distance=outward.Length;
            if(distance<.0001)return;
            outward=outward*(1/distance);
            // Both opponents bank around the same inclined axis. Change altitude as the firing pass develops.
            double phase=(Math.Min(ship.Id,enemy.Id)%23)*.71+State.Tick*Definitions.TickSeconds*.16;
            var axis=new SimPoint(.72*Math.Cos(phase),.72*Math.Sin(phase),.8);
            var tangent=new SimPoint(axis.Y*outward.Z-axis.Z*outward.Y,axis.Z*outward.X-axis.X*outward.Z,
                axis.X*outward.Y-axis.Y*outward.X);
            var waypoint=enemy.FlightPosition+enemy.FlightMotion*.45+outward*(range*.62)+tangent*(range*.45);
            ship.StationPlanetId=0;
            AdvanceSpaceTraffic(ship,waypoint,false);
        }

        private readonly HashSet<long> evadingMissiles=new HashSet<long>();

        private bool TryEvadeMissile(ShipState ship)
        {
            if(State.Missiles==null)return false;
            SpaceMissile closest=null;
            double nearest=double.MaxValue;
            foreach(var missile in State.Missiles)
            {
                if(missile.Target!=ship.Id || !AtWar(ship.OwnerId,missile.Owner))continue;
                double distance=(missile.Position-ship.FlightPosition).LengthSquared;
                if(distance>=nearest || !SpacePointVisible(ship.OwnerId,missile.Position))continue;
                closest=missile;nearest=distance;
            }
            if(closest==null)return false;
            var away=ship.FlightPosition-closest.Position;
            away=away*(1/Math.Max(.00001,away.Length));
            // Bank across the approach. Keep the same side throughout a salvo.
            var side=new SimPoint(-away.Y,away.X,0);
            if(side.LengthSquared<.0001)side=new SimPoint(1,0,0);
            side=side*(1/side.Length);
            var normal=new SimPoint(-away.Z*side.Y,away.Z*side.X,away.X*side.Y-away.Y*side.X);
            var breakDirection=away*.35+(side+normal*.75)*(ship.Id%2==0?1:-1);
            ship.StationPlanetId=0;
            AdvanceSpaceTraffic(ship,ship.FlightPosition+breakDirection,false);
            ship.Status="Weicht einer anfliegenden Rakete aus";
            evadingMissiles.Add(ship.Id);
            return true;
        }

        public bool IsMissileVisible(SpaceMissile missile)
        { return missile.Owner==State.PlayerFactionId || SpacePointVisible(State.PlayerFactionId,missile.Position); }

        private void AdvanceMissiles()
        {
            var missiles=State.Missiles;
            if(missiles==null)return;
            double dt=Definitions.TickSeconds;
            for(int i=missiles.Count-1;i>=0;i--)
            {
                var missile=missiles[i];
                var enemy=ActiveShip(missile.Target);
                if(enemy==null || !OccupiesSpace(enemy) || !AtWar(missile.Owner,enemy.OwnerId) ||
                    ProtectedShip(missile.Owner,enemy) || !IsShipVisible(missile.Owner,enemy))
                {MissileAirburst(missile);missiles.RemoveAt(i);continue;}
                var delta=enemy.FlightPosition-missile.Position;
                double contact=Definitions.ShipRadius(enemy.Kind)+.025;
                if(delta.LengthSquared>contact*contact && SimPoint.Dot(delta,missile.Velocity)<0)
                {MissileAirburst(missile);missiles.RemoveAt(i);continue;}
                var desired=delta*(2.5/Math.Max(.001,delta.Length));
                var correction=desired-missile.Velocity;
                missile.Velocity+=correction*Math.Min(1,4*dt/Math.Max(.001,correction.Length));
                double range=missile.RangeLeft??Math.Min(Definitions.MissileFlightRange,2.5*missile.Remaining);
                var step=LimitFlightVector(missile.Velocity*Math.Min(dt,missile.Remaining),range);
                missile.Remaining-=dt;missile.RangeLeft=Math.Max(0,range-step.Length);
                double fraction=Math.Max(0,Math.Min(1,SimPoint.Dot(delta,step)/Math.Max(.000001,step.LengthSquared)));
                missile.PreviousPosition=missile.Position;missile.HasPreviousPosition=true;
                missile.Position+=step;
                if((delta-step*fraction).Length>contact)
                {
                    if(missile.RangeLeft<=1e-8 || missile.Remaining<=0){MissileAirburst(missile);missiles.RemoveAt(i);}
                    continue;
                }
                CombatPresentationEvent impact=null;
                if(IsShipVisible(State.PlayerFactionId,enemy))
                {
                    impact=new CombatPresentationEvent {Kind=CombatVisualKind.MissileImpact,SourceWorld=-1,TargetWorld=0,
                        TargetId=enemy.Id,TargetX=enemy.X,TargetY=enemy.Y,TargetAltitude=enemy.Altitude,
                        TargetKnown=true,ImpactVisible=true,HitObserved=true};
                    AddCombatPresentation(impact);
                }
                double multiplier=enemy.Kind==ShipKind.Corvette || enemy.Kind==ShipKind.Scout?.4:1.5;
                HurtShip(enemy,Definitions.SpaceWeapons[(int)ShipKind.TorpedoShip].Damage*multiplier,impact);
                missiles.RemoveAt(i);
            }
            if(missiles.Count==0)State.Missiles=null;
        }
        private void MissileAirburst(SpaceMissile missile)
        {
            if(!IsMissileVisible(missile))return;
            var p=missile.Position;
            AddCombatPresentation(new CombatPresentationEvent{Kind=CombatVisualKind.Airburst,TargetWorld=0,SourceWorld=-1,
                TargetX=p.X,TargetY=p.Y,TargetAltitude=p.Z,TargetKnown=true,ImpactVisible=true,Motion=missile.Velocity});
        }
        private void HurtShip(ShipState s, double damage,CombatPresentationEvent shot=null)
        {
            if(s.Destroyed || s.Consumed) return;
            if(s.ShieldInstalled && damage>0)
            {
                double absorbed=Math.Min(s.ShieldCharge,damage);
                s.ShieldCharge-=absorbed;damage-=absorbed;s.ShieldDelay=Definitions.ShieldRechargeDelay;
            }
            s.Health=Math.Max(0,s.Health-damage);
            if(s.Health>0) return;
            bool ground=s.TransportPhase!=TransportPhase.Space;
            RecordCombatExplosion(ground?s.TargetPlanetId:0,s.Id,ground?s.LandingX:s.X,ground?s.LandingY:s.Y,shot);
            DestroyShip(s.Id);
        }
        private void TickYard(ShipState yard)
        {
            var p=FindPlanet(yard.TargetPlanetId);UpdateYardTrafficAnchor(yard);
            var port=p.Buildings.Find(b=>PortOwned(b,yard.OwnerId) && b.Operational);
            if(port==null) { yard.Status="Werft ohne eigenen Hafenanschluss"; return; }
            SupplyYard(yard,port);
            if(yard.ProductionKind<0) { yard.Status="Orbitalwerft bereit; Hafenmaterial wird übertragen"; return; }
            var d=Definitions.Ships[yard.ProductionKind];
            if(!yard.ProductionPaid)
            {
                for(int r=0;r<Definitions.ResourceCount;r++) if(yard.Cargo[r]<d.Cost[r]) { yard.Status="Werft wartet auf Hafentransfer"; return; }
                if(p.Population-d.Crew<4) { yard.Status="Werft wartet auf Besatzung"; return; }
                for(int r=0;r<Definitions.ResourceCount;r++) { yard.Cargo[r]-=d.Cost[r]; p.ConsumedTotals[r]+=d.Cost[r]; }
                p.Population-=d.Crew; p.WorkersTotal=Math.Min(p.WorkersTotal,p.Population); p.WorkersUsed=Math.Min(p.WorkersUsed,p.WorkersTotal); yard.ProductionPaid=true;
            }
            yard.ProductionProgress+=Definitions.TickSeconds;
            yard.Status="Werftbau: "+d.Name+" "+(int)(100*yard.ProductionProgress/d.Seconds)+"%";
            if(yard.ProductionProgress<d.Seconds) return;
            SimPoint launch;
            if(!TrySpaceSpawn((ShipKind)yard.ProductionKind,yard.OwnerId,yard.FlightPosition,out launch))
            {yard.ProductionProgress=d.Seconds;yard.Status="Schiff fertig; Werftausflug belegt";return;}
            var weapon=Definitions.SpaceWeapons[yard.ProductionKind];
            State.Ships.Add(new ShipState {Id=State.NextEntityId++,OwnerId=yard.OwnerId,Kind=(ShipKind)yard.ProductionKind,Health=weapon.Health,Ammunition=weapon.Ammo,Crew=d.Crew,X=launch.X,Y=launch.Y,Altitude=launch.Z,TargetPlanetId=p.Id,Order=ShipOrder.Guard});
            yard.ProductionKind=NextShipBuild(yard.ShipQueue); yard.ProductionProgress=0; yard.ProductionPaid=false;
        }
        private void TickShieldRefit(ShipState s)
        {
            var yard=ActiveShip(s.CombatTargetId);
            if(yard==null || yard.OwnerId!=s.OwnerId || yard.Kind!=ShipKind.OrbitalYard)
            {s.Order=ShipOrder.Hold;s.Status="Schildnachrüstung unterbrochen · Werft fehlt";return;}
            if(!MoveShip(s,yard.FlightPosition)){s.Status="Zur Schildnachrüstung";return;}
            int parts=(int)ResourceKind.Parts,electronics=(int)ResourceKind.Electronics;
            if(yard.Cargo[parts]<Definitions.ShieldParts || yard.Cargo[electronics]<Definitions.ShieldElectronics)
            {s.Status="Schildnachrüstung wartet auf Bauteile und Elektronik";return;}
            s.ShieldWork+=Definitions.TickSeconds;
            s.Status="Schildnachrüstung "+(int)(100*s.ShieldWork/Definitions.ShieldRefitSeconds)+" %";
            if(s.ShieldWork<Definitions.ShieldRefitSeconds)return;
            var totals=FindPlanet(yard.TargetPlanetId).ConsumedTotals;
            yard.Cargo[parts]-=Definitions.ShieldParts;totals[parts]+=Definitions.ShieldParts;
            yard.Cargo[electronics]-=Definitions.ShieldElectronics;totals[electronics]+=Definitions.ShieldElectronics;
            s.ShieldInstalled=true;s.ShieldWork=0;s.ShieldCharge=s.ShieldCapacity;
            s.Order=ShipOrder.Guard;s.TargetPlanetId=yard.TargetPlanetId;s.Status="Schutzschild einsatzbereit";
        }

        private void TickShipRepair(ShipState s)
        {
            var yard=ActiveShip(s.CombatTargetId);
            if(yard==null || !HasAccess(s.OwnerId,yard.OwnerId,yard.TargetPlanetId,AccessRight.Repair) || yard.Kind!=ShipKind.OrbitalYard) { s.Order=ShipOrder.Hold; return; }
            if(!MoveShip(s,yard.FlightPosition)) return;
            var d=Definitions.SpaceWeapons[(int)s.Kind];
            if(s.Health>=d.Health && s.Ammunition>=d.Ammo) { s.Order=ShipOrder.Guard; s.TargetPlanetId=yard.TargetPlanetId; return; }
            s.Status="Reparatur/Nachmunitionierung: Werftbauteile benötigt";
            if(s.Cooldown>0 || yard.Cargo[3]<=0) return;
            yard.Cargo[3]--; FindPlanet(yard.TargetPlanetId).ConsumedTotals[3]++; s.Cooldown=1;
            if(s.Health<d.Health) s.Health=Math.Min(d.Health,s.Health+Definitions.RepairPerPart);
            else s.Ammunition=Math.Min(d.Ammo,s.Ammunition+Definitions.AmmoPerPart);
        }
        private void TickTransport(ShipState s)
        {
            var p=FindPlanet(s.TargetPlanetId); var pos=GetOrbitPosition(p.Id); s.X=pos.X; s.Y=pos.Y;
                if(s.TransportPhase==TransportPhase.Landed)
                {
                    s.Status="Brückenkopf: gelandet; Entladen oder Evakuieren";
                    foreach(var u in p.Units) if(!u.Destroyed && !ProtectedShip(u.OwnerId,s) && !EvacuatingUnit(p,u) && AtWar(s.OwnerId,u.OwnerId) && u.Kind!=UnitKind.AntiAir && u.Cooldown<=0 && u.Ammunition>0 && HexGrid.Distance(u.X,u.Y,s.LandingX,s.LandingY)<=Definitions.Get(u.Kind).Range && HasLineOfSight(p,u.X,u.Y,s.LandingX,s.LandingY))
                    { u.Ammunition--; u.Cooldown=Definitions.Get(u.Kind).Interval; FireRound(UnitShotKind(u.Kind),u.OwnerId,p.Id,u.Id,u.X,u.Y,p.Id,s.Id,s.LandingX,s.LandingY,Definitions.Get(u.Kind).Damage); }
                    return;
                }
            s.ActionProgress+=Definitions.TickSeconds;
            s.Status=(s.TransportPhase==TransportPhase.Descending?"Abstieg ":"Aufstieg ")+(int)(100*s.ActionProgress/Definitions.TransitionSeconds)+"%";
            foreach(var b in p.Buildings)
            {
                if(ProtectedShip(BuildingOwner(p,b),s) || b.Kind!=BuildingKind.FlakTower || !b.Operational || b.Destroyed || !AtWar(s.OwnerId,BuildingOwner(p,b)) || b.Ammunition<=0 || HexGrid.Distance(s.LandingX,s.LandingY,b.X,b.Y)>Definitions.GetTower(b.Kind).Range) continue;
                if(!AimSurfaceTower(p,b,HexGrid.ToWorld(s.LandingX,s.LandingY)) || b.FireCooldown>0)continue;
                b.Ammunition--; b.FireCooldown=Definitions.GetTower(b.Kind).Interval; FireRound(CombatVisualKind.Flak,BuildingOwner(p,b),p.Id,b.Id,b.X,b.Y,p.Id,s.Id,s.LandingX,s.LandingY,Definitions.GetTower(b.Kind).Damage);
            }
            foreach(var u in p.Units)
            {
                if(u.Destroyed || ProtectedShip(u.OwnerId,s) || u.Kind!=UnitKind.AntiAir || !AtWar(s.OwnerId,u.OwnerId) || u.Cooldown>0 || u.Ammunition<=0 || HexGrid.Distance(s.LandingX,s.LandingY,u.X,u.Y)>Definitions.Get(u.Kind).Range) continue;
                u.Ammunition--; u.Cooldown=Definitions.Get(u.Kind).Interval; FireRound(CombatVisualKind.Flak,u.OwnerId,p.Id,u.Id,u.X,u.Y,p.Id,s.Id,s.LandingX,s.LandingY,Definitions.Get(u.Kind).Damage);
            }
            if(s.Destroyed || s.ActionProgress<Definitions.TransitionSeconds) return;
            if(s.TransportPhase==TransportPhase.Descending)
            {
                s.TransportPhase=TransportPhase.Space;
                string landingError=LandingError(s,p,s.LandingX,s.LandingY);
                if(landingError!=null) { s.TransportPhase=TransportPhase.Ascending; s.ActionProgress=0; s.Status="Landung abgebrochen: "+landingError; return; }
                s.TransportPhase=TransportPhase.Landed;
            }
            else
            {
                SimPoint arrival;
                if(!TrySpaceSpawn(s.Kind,s.OwnerId,pos,out arrival))
                {s.ActionProgress=Definitions.TransitionSeconds;s.Status="Aufstieg wartet auf freien Orbitplatz";return;}
                s.X=arrival.X;s.Y=arrival.Y;s.Altitude=arrival.Z;s.VerticalVelocity=0;s.TransportPhase=TransportPhase.Space;s.Order=ShipOrder.Guard;
                s.TrafficGoalSet=true;s.TrafficAnchorX=pos.X;s.TrafficAnchorY=pos.Y;
                s.TrafficOffsetX=arrival.X-pos.X;s.TrafficOffsetY=arrival.Y-pos.Y;s.TrafficYieldUntil=0;
            }
            s.ActionProgress=0;
        }
        private void TickOrbitalDefense(PlanetState p)
        {
            foreach(var b in p.Buildings)
            {
                if(b.Kind!=BuildingKind.OrbitalBattery || !b.Operational || b.Destroyed) continue;
                b.FireCooldown=Math.Max(0,b.FireCooldown-Definitions.TickSeconds);
                if(b.Ammunition==0 && b.Inventory[3]-b.ReservedOutgoing[3]>0) { b.Inventory[3]--; p.ConsumedTotals[3]++; b.Ammunition=Definitions.AmmoPerPart; }
                if(b.Ammunition==0) continue;
                foreach(var s in State.Ships) if(IsShipVisible(BuildingOwner(p,b),s) && AtWar(BuildingOwner(p,b),s.OwnerId) && (s.FlightPosition-GetOrbitPosition(p.Id)).Length<=Definitions.OrbitalRadius)
                {
                    var direction=new SimPoint(s.X,s.Y)-GetOrbitPosition(p.Id);
                    double bearing=direction.LengthSquared<1e-12?b.TurretYaw:Math.Atan2(direction.X,direction.Y)*180/Math.PI-(b.Site?.Yaw??0);
                    if(AimTower(b,bearing) && b.FireCooldown<=0)
                    { b.Ammunition--; b.FireCooldown=2; FireRound(CombatVisualKind.Orbital,BuildingOwner(p,b),p.Id,b.Id,b.X,b.Y,0,s.Id,s.X,s.Y,24); }
                    break;
                }
            }
        }
        private void TickBombard(ShipState s)
        {
            var p=FindPlanet(s.TargetPlanetId);
            if(!AtWar(s.OwnerId,p.OwnerId) || !IsCellVisible(p,s.OwnerId,s.LandingX,s.LandingY) || (s.FlightPosition-GetOrbitPosition(p.Id)).Length>Definitions.OrbitalRadius || s.Ammunition<2) { s.Order=ShipOrder.Hold; s.Status="Feuerauftrag abgebrochen: Ziel oder Aufklärung verloren"; return; }
            s.ActionProgress+=Definitions.TickSeconds; s.Status="Orbitalfeuer vorbereitet: "+(int)(100*s.ActionProgress/Definitions.BombardSeconds)+"%";
            if(s.ActionProgress<Definitions.BombardSeconds) return;
            s.Ammunition-=2; s.Order=ShipOrder.Hold; s.ActionProgress=0;
            FireRound(CombatVisualKind.Orbital,s.OwnerId,0,s.Id,s.X,s.Y,p.Id,0,s.LandingX,s.LandingY,70);
        }
        private void TickOccupation(PlanetState p)
        {
            foreach(var b in p.Buildings)
            {
                if(b.Destroyed && b.RestoreWorkerId!=0)
                {
                    var restorer=p.Units.Find(u=>u.Id==b.RestoreWorkerId && !u.Destroyed && u.Kind==UnitKind.Engineer);
                    if(restorer==null) {b.RestoreWorkerId=0;b.RestoreProgress=0;continue;}
                    if(HexGrid.Distance(restorer.X,restorer.Y,b.X,b.Y)>1.5 || EnemyNear(p,restorer.OwnerId,b.X,b.Y,Definitions.CaptureRadius)) continue;
                    b.RestoreProgress+=Definitions.TickSeconds;b.Status="Verwaltung wird repariert";
                    if(b.RestoreProgress<Definitions.BeachheadSeconds) continue;
                    b.Destroyed=false;b.Deconstructing=false;b.Built=true;b.Health=64;b.Enabled=true;b.RestoreWorkerId=0;b.RestoreProgress=0;
                }
                int faction=b.CapturingFaction; if(faction==0 || b.Destroyed) continue;
                var infantry=p.Units.Find(u=>!u.Destroyed && u.OwnerId==faction && u.Kind==UnitKind.Infantry && u.Layer==TargetLayer.Ground && HexGrid.Distance(u.X,u.Y,b.X,b.Y)<=1.5);
                if(infantry==null || EnemyNear(p,faction,b.X,b.Y,Definitions.CaptureRadius) || (BuildingOwner(p,b)!=0 && !AtWar(faction,BuildingOwner(p,b))) || EvacuatingUnit(p,infantry)) { b.CaptureProgress=0; continue; }
                b.CaptureProgress+=Definitions.TickSeconds;
                if(b.CaptureProgress<Definitions.CaptureSeconds) continue;
                if(b.Kind==BuildingKind.Headquarters && !HasInvasionSupply(p,infantry)) { b.CaptureProgress=Definitions.CaptureSeconds; b.Status="Verwaltung gesichert; erreichbarer Versorgungspunkt fehlt"; continue; }
                CancelPortWork(p,b);
                if(b.RecruitPaid && b.RecruitKind>=0)
                    RefundRecruitment(p,b);
                b.RecruitQueue=null;b.RecruitKind=-1;b.RecruitPaid=false;b.RecruitProgress=0;
                b.CapacityOverride=Math.Max(StorageCapacity(b),Total(b.Inventory)+Total(b.ReservedIncoming)+b.ReservedReturnSpace+b.ProductionReservedSpace);
                if(b.Kind==BuildingKind.Headquarters)
                {
                    int old=p.OwnerId;
                    foreach(var other in p.Buildings) if(other.OwnerId==0) other.OwnerId=old;
                    p.OwnerId=CaptureOwner(faction,p.Id); p.GatePermissions.Clear();
                    Emit(faction,p.Id,b.Id,"PlanetCaptured",p.Name+" gesichert; verbleibende Verteidiger und Anlagen bestehen fort.");
                }
                b.OwnerId=CaptureOwner(faction,p.Id); b.Enabled=true; b.CapturingFaction=0; b.CaptureProgress=0; b.Operational=false;
                ReconcileOccupationLogistics(p);
            }
        }
        private bool HasInvasionSupply(PlanetState p, UnitState infantry)
        {
            foreach(var h in State.Beachheads) if(!h.Destroyed && h.Progress>=Definitions.BeachheadSeconds && h.PlanetId==p.Id && (h.OwnerId==infantry.OwnerId || HasAccess(infantry.OwnerId,h.OwnerId,p.Id,AccessRight.Supply)) && h.Food>0 && !EnemyNear(p,h.OwnerId,h.X,h.Y,2) && GroundPath(p,infantry,h.X,h.Y,false)!=null) return true;
            foreach(var b in p.Buildings) if(b.Kind==BuildingKind.Spaceport && b.Built && !b.Destroyed && BuildingOwner(p,b)==infantry.OwnerId && b.Inventory[0]-b.ReservedOutgoing[0]>0 && !EnemyNear(p,infantry.OwnerId,b.X,b.Y,2) && GroundPath(p,infantry,b.X,b.Y,true)!=null) return true;
            return false;
        }
        private void ReconcileOccupationLogistics(PlanetState p)
        {
            for(int i=p.Deliveries.Count-1;i>=0;i--)
            {
                var d=p.Deliveries[i];var a=FindBuilding(d.SourceId);var b=FindBuilding(d.TargetId);
                if(BuildingOwner(p,a)==BuildingOwner(p,b)) continue;
                a.ReservedOutgoing[(int)d.Resource]-=d.Amount;b.ReservedIncoming[(int)d.Resource]-=d.Amount;p.Deliveries.RemoveAt(i);
            }
            for(int i=p.Shipments.Count-1;i>=0;i--)
            {
                var d=p.Shipments[i];var a=FindBuilding(d.SourceId);var b=FindBuilding(d.TargetId);
                if(IsConstructionVehicle(d))
                { if(BuildingOwner(p,a)!=BuildingOwner(p,b))ReturnConstructionVehicle(d); continue; }
                if(BuildingOwner(p,a)==BuildingOwner(p,b) || d.Phase==ShipmentPhase.Recovering || d.Phase==ShipmentPhase.Returning) continue;
                b.ReservedIncoming[(int)d.Resource]-=d.Amount;
                if(d.Phase==ShipmentPhase.Loading) {a.ReservedOutgoing[(int)d.Resource]-=d.Amount;RecallCourier(p,d);continue;}
                a.ReservedReturnSpace-=d.Amount;a.ReservedIncoming[(int)d.Resource]+=d.Amount;d.RecoveryReserved=true;d.Phase=ShipmentPhase.Recovering;
                d.ReverseDrivingPath(true);d.DistanceTravelled=d.Path.Count-1-d.DistanceTravelled;d.PhaseProgress=0;d.RouteBlocked=true;
            }
        }
        private void TickBeachhead(BeachheadState h)
        {
            if(h.Destroyed) return; var p=FindPlanet(h.PlanetId);
            foreach(var enemy in p.Units)
            {
                var weapon=Definitions.Get(enemy.Kind);
                if(enemy.Destroyed || EvacuatingUnit(p,enemy) || !AtWar(h.OwnerId,enemy.OwnerId) || weapon.AntiAir || enemy.Cooldown>0 || enemy.Ammunition<=0 || HexGrid.Distance(enemy.X,enemy.Y,h.X,h.Y)>weapon.Range || !HasLineOfSight(p,enemy.X,enemy.Y,h.X,h.Y)) continue;
                enemy.Ammunition--;enemy.Cooldown=weapon.Interval;
                FireRound(UnitShotKind(enemy.Kind),enemy.OwnerId,p.Id,enemy.Id,enemy.X,enemy.Y,p.Id,h.Id,h.X,h.Y,weapon.Damage,enemy.Kind);
            }
            if(EnemyNear(p,h.OwnerId,h.X,h.Y,2)) return;
            var engineer=p.Units.Find(u=>!u.Destroyed && u.OwnerId==h.OwnerId && u.Kind==UnitKind.Engineer && HexGrid.Distance(u.X,u.Y,h.X,h.Y)<=1.5);
            if(h.Progress<Definitions.BeachheadSeconds) { if(engineer!=null) h.Progress=Math.Min(Definitions.BeachheadSeconds,h.Progress+Definitions.TickSeconds); return; }
            foreach(var s in State.Ships) if(!s.Destroyed && s.TransportPhase==TransportPhase.Landed && s.TargetPlanetId==p.Id && s.OwnerId==h.OwnerId && HexGrid.Distance(s.LandingX,s.LandingY,h.X,h.Y)<=2)
            { h.Food+=s.Cargo[0]; h.Parts+=s.Cargo[3]; s.Cargo[0]=s.Cargo[3]=0; }
            foreach(var u in p.Units) if(!u.Destroyed && (u.OwnerId==h.OwnerId || HasAccess(u.OwnerId,h.OwnerId,p.Id,AccessRight.Supply)) && HexGrid.Distance(u.X,u.Y,h.X,h.Y)<=1.5 && u.Cooldown<=0)
            {
                if(u.Food<4 && h.Food>0) { h.Food--;u.Food++;u.Cooldown=1; }
                if(u.Ammunition<Definitions.Get(u.Kind).Ammo && h.Parts>0) { h.Parts--;p.ConsumedTotals[3]++;u.Ammunition=Math.Min(Definitions.Get(u.Kind).Ammo,u.Ammunition+Definitions.AmmoPerPart);u.Cooldown=1; }
                if(Definitions.CanRepair(u.Kind) && u.Parts<8 && h.Parts>0) {h.Parts--;u.Parts++;u.Cooldown=1;}
            }
        }
    }
}
