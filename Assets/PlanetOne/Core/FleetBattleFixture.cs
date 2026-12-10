using System;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    public sealed partial class GameState
    {
        [DataMember(EmitDefaultValue=false)] public bool FleetBattleFixture;
    }

    public sealed partial class GameSimulation
    {
        public static GameSimulation CreateFleetBattleFixture()
        {
            var game=CreateAiScenario();
            var state=game.State;
            state.SpaceTestFixture=true;state.FleetBattleFixture=true;
            state.ScenarioTitle="Raumschlacht gegen den Computer";
            foreach(var faction in state.Factions)
            {
                int id=faction.Id;
                var world=game.FindPlanet(id);
                foreach(Technology tech in Enum.GetValues(typeof(Technology)))faction.Research.Completed.Add(tech);
                var hq=world.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
                var port=InvasionFixture.AddBuilding(game,id,BuildingKind.Spaceport,9,5);
                InvasionFixture.AddBuilding(game,id,BuildingKind.Farm,7,7);
                InvasionFixture.AddBuilding(game,id,BuildingKind.SolarPlant,7,5);
                InvasionFixture.AddBuilding(game,id,BuildingKind.SolarPlant,6,6);
                InvasionFixture.AddBuilding(game,id,BuildingKind.Housing,9,7);
                foreach(var building in world.Buildings)
                {
                    if(building.Site!=null)continue;
                    var position=HexGrid.ToWorld(building.X,building.Y);
                    var site=SurfaceSite.Snap(world,PlanetGeography.Direction(world,position.X,building.Y),0,out var cell);
                    site.AutomaticApproach=true;
                    building.Site=cell.X==building.X && cell.Y==building.Y?site:SurfaceSite.ForSample(world,building.X,building.Y);
                }
                world.Population=60;port.Priority=2;
                foreach(var store in new[]{hq,port})
                {
                    store.CapacityOverride=4000;
                    for(int r=0;r<Definitions.ResourceCount;r++)store.Inventory[r]=500;
                }
                game.SpawnScenarioShip(id,id,ShipKind.OrbitalYard);
                int row=-1;
                foreach(var kind in new[]{ShipKind.Corvette,ShipKind.EscortFrigate,ShipKind.TorpedoShip})
                {
                    var ship=game.SpawnScenarioShip(id,id,kind);
                    // Opposing formations in open space. Shipyards stay in their respective home orbits.
                    game.ResetSpaceDestination(ship);ship.Order=ShipOrder.Hold;
                    ship.X=id==1?20:24;ship.Y=20+row*.7;ship.Altitude=row++*.12;
                }
                var enemy=game.FindPlanet(3-id);
                if(!state.SpaceSightings.Exists(c=>c.FactionId==id && c.PlanetId==enemy.Id))
                    state.SpaceSightings.Add(new SpaceSighting {FactionId=id,PlanetId=enemy.Id,KnownOwnerId=enemy.OwnerId});
            }
            game.UpdateSpaceKnowledge();
            state.LastMessage="Prüfkarte Raumschlacht · beide Flotten und Heimatbasen sind einsatzbereit.";
            return game;
        }

        private static AiIntent PlanFleetBattle(AiObservation view)
        {
            var yard=view.Ships.Find(s=>s.OwnerId==view.FactionId && s.Kind==ShipKind.OrbitalYard);
            int count=view.Ships.FindAll(s=>s.OwnerId==view.FactionId && Definitions.SpaceWeapons[(int)s.Kind].Damage>0).Count;
            var home=view.Worlds.Find(w=>w.OwnerId==view.FactionId);
            var enemyWorld=view.Worlds.Find(w=>view.Enemies.Contains(w.OwnerId));
            if(yard!=null && home!=null && count<8 && yard.ProductionKind<0)
            {
                var kind=count%3==0?ShipKind.Corvette:count%3==1?ShipKind.EscortFrigate:ShipKind.TorpedoShip;
                return new AiIntent("Flotte verstärken","Schiff an der eigenen Werft bauen","Material vom Raumhafen abwarten",
                    new SimCommand{Kind=CommandKind.BuildWarship,ActorId=yard.Id,PlanetId=home.Id,IntValue=(int)kind});
            }
            foreach(var ship in view.Ships)
            {
                if(ship.OwnerId!=view.FactionId || Definitions.SpaceWeapons[(int)ship.Kind].Damage<=0)continue;
                if(yard!=null && (ship.Ammunition==0 || ship.Health<Definitions.SpaceWeapons[(int)ship.Kind].Health*.25))
                {
                    if(ship.Order==ShipOrder.Repair)continue;
                    return new AiIntent("Zur Werft","Munition oder Struktur erschöpft","Reparatur und Nachladung abwarten",
                        new SimCommand{Kind=CommandKind.RepairShip,ActorId=ship.Id,TargetId=yard.Id,PlanetId=yard.TargetPlanetId});
                }
                if(ship.Order==ShipOrder.Repair || ship.CombatOrigin.HasValue)continue;
                ShipState target=null;double nearest=double.MaxValue;
                foreach(var contact in view.Ships)
                {
                    if(!view.Enemies.Contains(contact.OwnerId))continue;
                    double distance=(contact.FlightPosition-ship.FlightPosition).LengthSquared;
                    if(distance<nearest){nearest=distance;target=contact;}
                }
                if(target!=null)
                {
                    if(ship.Order==ShipOrder.Attack && ship.CombatTargetId==target.Id)continue;
                    return new AiIntent("Raumgefecht","Aufgeklärtes Schiff abfangen","Annäherung fortsetzen",
                        new SimCommand{Kind=CommandKind.AttackShip,ActorId=ship.Id,TargetId=target.Id,PlanetId=ship.TargetPlanetId});
                }
                if(enemyWorld!=null && ship.TargetPlanetId!=enemyWorld.Id)
                    return new AiIntent("Feindorbit anfliegen","Gegnerische Basis ist kartiert","Feindkontakt abwarten",
                        new SimCommand{Kind=CommandKind.FlyShip,ActorId=ship.Id,PlanetId=enemyWorld.Id});
            }
            return new AiIntent("Flotte im Einsatz","Laufende Flug- und Bauaufträge","Neue Kontakte abwarten");
        }
    }
}
