using System;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        public SimPoint GetAsteroidPosition(AsteroidState asteroid) {return AsteroidGeneration.Position(asteroid,CelestialSeconds(State.Tick*Definitions.TickSeconds));}
        public bool IsAsteroidVisible(int faction,AsteroidState asteroid) {return SpacePointVisible(faction,GetAsteroidPosition(asteroid));}
        private AsteroidState MineralSignal => State.Asteroids.Count==0 ? null : State.Asteroids[(int)((uint)State.Seed % State.Asteroids.Count)];
        public AsteroidState LocatedSignal(int faction)
        {
            var owner=State.Factions.Find(f=>f.Id==faction);
            return owner!=null && owner.Research.SignalLocated ? MineralSignal : null;
        }
        private static bool ActiveSurveyor(ShipState ship)
        {
            return ship.Kind==ShipKind.SurveyShip && !ship.Destroyed && !ship.Consumed && ship.TransportPhase==TransportPhase.Space;
        }
        private void DetectMineralSignal()
        {
            var signal=MineralSignal;
            if(signal==null)return;
            foreach(var ship in State.Ships)
            {
                if(!ActiveSurveyor(ship))continue;
                var research=State.Factions.Find(f=>f.Id==ship.OwnerId).Research;
                if(research.SignalLocated || (ship.FlightPosition-GetAsteroidPosition(signal)).Length>Definitions.Ships[(int)ship.Kind].Sight)continue;
                research.SignalLocated=true;
                AnnounceSurvey(ship,"MineralSignal","Mineralsignal bei Asteroid #"+signal.Id+" entdeckt. Unter Flotte → Abbau kann ein Sensorschiff den Fund untersuchen.");
            }
        }
        private void AnnounceSurvey(ShipState ship,string kind,string message)
        {
            Emit(ship.OwnerId,0,ship.Id,kind,message);
            if(ship.OwnerId==State.PlayerFactionId)State.LastMessage=message;
        }
        public int? ObservedAsteroidOre(int faction,AsteroidState asteroid)
        {
            if(IsAsteroidVisible(faction,asteroid))return asteroid.RemainingOre;
            if(!HasTechnology(faction,Technology.SpectralAnalysis))return null;
            var target=GetAsteroidPosition(asteroid);
            foreach(var ship in State.Ships)
                if(ship.OwnerId==faction && ActiveSurveyor(ship) && (ship.FlightPosition-target).Length<=30)return asteroid.RemainingOre;
            return null;
        }
        private void ApplySignalScan(SimCommand command)
        {
            var ship=State.Ships.Find(s=>s.Id==command.ActorId && s.OwnerId==command.IssuerId && ActiveSurveyor(s));
            var signal=LocatedSignal(command.IssuerId);
            string error=null;
            if(ship==null || ship.Rocket!=null || ShipPledged(ship.Id))error="Ein verfügbares eigenes Sensorschiff wird benötigt.";
            else if(signal==null || signal.Id!=command.TargetId)error="Kein bekanntes Mineralsignal am Ziel.";
            else if(State.Factions.Find(f=>f.Id==ship.OwnerId).Research.SignatureAnalyzed)error="Die Signatur wurde bereits untersucht.";
            else if(ship.Order!=ShipOrder.ScanSignal)
            {
                ResetSpaceDestination(ship);
                ship.Order=ShipOrder.ScanSignal;ship.ScanSeconds=0;ship.Status="Anflug zum Mineralsignal";
            }
            Report(command,error==null,error==null?"SurveyAccepted":"InvalidSurvey",error??"Anflug und Nahscan beauftragt.");
        }
        private void TickSignalScan(ShipState ship)
        {
            var research=State.Factions.Find(f=>f.Id==ship.OwnerId).Research;
            var signal=LocatedSignal(ship.OwnerId);
            if(signal!=null && !research.SignatureAnalyzed)
            {
                var point=GetAsteroidPosition(signal);
                MoveShip(ship,point);
                if((ship.FlightPosition-point).Length>.8){ship.ScanSeconds=0;ship.Status="Anflug zum Mineralsignal";return;}
                ship.ScanSeconds+=Definitions.TickSeconds;
                ship.Status="Nahscan · "+Math.Min(100,(int)(ship.ScanSeconds*100/6))+" %";
                if(ship.ScanSeconds+1e-8<6)return;
                research.SignatureAnalyzed=true;
                AnnounceSurvey(ship,"SignatureAnalyzed","Mineralsignatur identifiziert. Spektralanalyse ist jetzt im Forschungsbaum verfügbar.");
            }
            ship.ScanSeconds=0;ship.Order=ShipOrder.Hold;ship.Status="Nahscan abgeschlossen";
        }
        private void ApplyMining(SimCommand command)
        {
            var ship=State.Ships.Find(s=>s.Id==command.ActorId && s.OwnerId==command.IssuerId && !s.Destroyed && !s.Consumed);
            var asteroid=State.Asteroids.Find(a=>a.Id==command.TargetId);
            var planet=FindPlanet(command.PlanetId);
            var port=planet==null?null:planet.Buildings.Find(b=>PortOwned(b,command.IssuerId) && (command.DestinationId==0 || b.Id==command.DestinationId));
            string error=null;
            if(ship==null || ship.Kind!=ShipKind.Freighter || ship.TransportPhase!=TransportPhase.Space || ship.Freight!=null || ship.Mining!=null || Total(ship.Cargo)>0 || ShipPledged(ship.Id))error="Freier eigener Frachter benötigt.";
            else if(!HasTechnology(command.IssuerId,Technology.Transport))error="Raumtransport mit Bergbaudrohnen muss erforscht sein.";
            else if(asteroid==null || !IsAsteroidVisible(command.IssuerId,asteroid))error="Asteroid muss zunächst mit einem Schiff erkundet werden.";
            else if(port==null)error="Eigener Rücknahmehafen benötigt.";
            else if(command.Amount<1 || command.Amount>Definitions.Ships[0].Capacity)error="Ungültige Abbaumenge.";
            else
            {
                int amount=Math.Min(command.Amount,Math.Min(asteroid.RemainingOre-asteroid.ReservedOre,FreeSpace(port)));
                if(amount==0)error="Vorkommen erschöpft, reserviert oder Hafenlager voll.";
                else
                {
                    asteroid.ReservedOre+=amount;port.ReservedIncoming[(int)ResourceKind.Ore]+=amount;
                    ship.Mining=new MiningJob {AsteroidId=asteroid.Id,PortId=port.Id,Amount=amount};
                    ResetSpaceDestination(ship);ship.Order=ShipOrder.Mine;ship.AutoSupply=false;
                    foreach(var route in State.Routes)if(route.ShipId==ship.Id)route.Enabled=false;
                    ship.Status="Flug zum Asteroiden";
                }
            }
            Report(command,error==null,error==null?"MiningAccepted":"InvalidMining",error??"Abbau und Rücktransport beauftragt.");
        }
        private void TickMining(ShipState ship)
        {
            var job=ship.Mining;var asteroid=State.Asteroids.Find(a=>a.Id==job.AsteroidId);var port=FindBuilding(job.PortId);
            if(!PortOwned(port,ship.OwnerId)) {CancelFreight(ship);ship.Status="Abbau beendet: Rücknahmehafen verloren";return;}
            ship.Status="Anflug: Asteroid "+asteroid.Id;
            if(!MoveShip(ship,GetAsteroidPosition(asteroid)))return;
            ship.Status="Bergbaudrohnen: "+job.Extracted+" / "+job.Amount+" Erz";
            job.Progress+=Definitions.TickSeconds;
            if(job.Progress+1e-8<AsteroidGeneration.SecondsPerOre)return;
            job.Progress-=AsteroidGeneration.SecondsPerOre;job.Extracted++;
            asteroid.RemainingOre--;asteroid.ReservedOre--;ship.Cargo[(int)ResourceKind.Ore]++;State.SpaceMinedOre++;
            if(job.Extracted<job.Amount)return;
            ship.Freight=new FreightJob {TargetId=port.Id,Resource=ResourceKind.Ore,Amount=job.Amount,Phase=FreightPhase.Deliver};
            ResetSpaceDestination(ship);ship.Mining=null;ship.Order=ShipOrder.Freight;ship.Status="Erz wird zum Hafen gebracht";
        }
        private void CancelMining(ShipState ship)
        {
            if(ship.Mining==null)return;
            var job=ship.Mining;var asteroid=State.Asteroids.Find(a=>a.Id==job.AsteroidId);var port=FindBuilding(job.PortId);
            asteroid.ReservedOre-=job.Amount-job.Extracted;
            if(port!=null)port.ReservedIncoming[(int)ResourceKind.Ore]-=job.Amount;
            ship.Mining=null;
        }
    }
}
