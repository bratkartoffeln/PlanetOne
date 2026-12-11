namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        public const int ReliefOutpostId=2;
        public static int ReliefParts => Definitions.Get(BuildingKind.Spaceport).Cost[(int)ResourceKind.Parts];

        private static GameSimulation CreateReliefConvoy(int seed)
        {
            var state=new GameState{Seed=seed};
            state.Factions.Add(new FactionState{Id=1,IsPlayer=true,Name="Koloniekonsortium"});
            state.Factions[0].Research.Completed.Add(Technology.Transport);
            state.Factions.Add(new FactionState{Id=2,Name="Sperrflottille"});
            state.Relations.Add(new FactionRelation{FirstId=1,SecondId=2,Relation=RelationKind.War});
            state.ComputerFactions.Add(new AiState{FactionId=2,Profile=AiProfile.Expansion});
            var home=CreatePlanet(state,1,"Aster",-1,1,10,.2);
            var outpost=CreatePlanet(state,ReliefOutpostId,"Nereid",-1,1,18,.5);
            state.Planets.Add(home);
            state.Planets.Add(outpost);
            var game=new GameSimulation(state);

            BuildingState Add(PlanetState world,BuildingKind kind,int x,int y,bool built=true)
            {
                var b=new BuildingState{Id=state.NextEntityId++,PlanetId=world.Id,Kind=kind,X=x,Y=y,Built=built,
                    Health=Definitions.BuildingHealth(kind),Site=SurfaceSite.SnapWithinSample(world,x,y)};
                world.Buildings.Add(b);
                return b;
            }
            foreach(var world in state.Planets)
            {
                for(int y=4;y<=9;y++)for(int x=4;x<=13;x++)
                {
                    int i=y*world.Width+x;
                    world.Terrain[i]=0;world.OreRemaining[i]=0;
                }
                world.Buildings[0].Inventory[(int)ResourceKind.Parts]=0;
                Add(world,BuildingKind.SolarPlant,7,5);
                Add(world,BuildingKind.Farm,9,7);
                Add(world,BuildingKind.Housing,7,7);
            }
            Add(home,BuildingKind.SolarPlant,10,5);
            var source=Add(home,BuildingKind.Spaceport,9,5);
            source.Supply.Target[(int)ResourceKind.Parts]=ReliefParts*2;
            source.Supply.ExportReserve[(int)ResourceKind.Parts]=0;
            Add(home,BuildingKind.Workshop,10,6);
            Add(home,BuildingKind.Smelter,6,5);
            int ore=5*home.Width+5;
            home.Terrain[ore]=2;home.OreRemaining[ore]=240;
            Add(home,BuildingKind.Mine,5,5);
            Add(outpost,BuildingKind.Spaceport,9,5);
            state.ReliefPortSiteId=Add(outpost,BuildingKind.Spaceport,10,6,false).Id;

            game.SpawnScenarioShip(1,1,ShipKind.Freighter);
            game.SpawnScenarioShip(1,1,ShipKind.EscortFrigate);
            var guard=game.SpawnScenarioShip(ReliefOutpostId,2,ShipKind.EscortFrigate);
            var wingman=game.SpawnScenarioShip(ReliefOutpostId,2,ShipKind.Scout);
            var from=game.GetOrbitPosition(home.Id);
            var to=game.GetOrbitPosition(outpost.Id);
            var course=(from-to)*(1/(from-to).Length);
            var checkpoint=to+course*5.5;
            foreach(var ship in new[]{guard,wingman})
            {
                game.ResetSpaceDestination(ship);ship.Order=ShipOrder.Hold;
                ship.X=checkpoint.X;ship.Y=checkpoint.Y+(ship==wingman?1.5:0);ship.Altitude=0;
            }
            game.UpdateSpaceKnowledge();
            return game;
        }

        private static AiIntent PlanReliefBlockade(AiObservation view)
        {
            foreach(var guard in view.Ships)
            {
                if(guard.OwnerId!=view.FactionId || guard.Kind!=ShipKind.EscortFrigate || guard.Ammunition==0 ||
                    guard.Order==ShipOrder.Attack || guard.AutoCombatTargetId!=0)continue;
                double range=Definitions.SpaceWeapons[(int)guard.Kind].Range;
                var target=view.Ships.Find(ship=>ship.Kind==ShipKind.Freighter && view.Enemies.Contains(ship.OwnerId) &&
                    (ship.FlightPosition-guard.FlightPosition).Length<=range);
                if(target!=null)
                    return new AiIntent("Frachter abfangen","Feindlicher Frachter in Waffenreichweite","Sperrposten halten",
                        new SimCommand{Kind=CommandKind.AttackShip,ActorId=guard.Id,TargetId=target.Id,PlanetId=ReliefOutpostId});
            }
            return new AiIntent("Sperrposten halten","Sichtbare Ziele in Reichweite abwarten","Position halten");
        }
    }
}
