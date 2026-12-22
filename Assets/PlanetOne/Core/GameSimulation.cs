using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    /// <summary>Authoritative fixed-step simulation. It never receives a camera or active view.</summary>
    public sealed partial class GameSimulation
    {
        public GameState State { get; private set; }
        public SimulationMetrics Metrics {get;set;}

        public GameSimulation(GameState state)
        {
            state = state?.SnapshotRoot ?? state;
            Definitions.ValidateTechnologies(Definitions.Technologies);
            SaveCodec.Validate(state);
            State = state;
            InitializeSurfaceSurveys();
            if (state.LinkedSystem != null) OtherSystem = new GameSimulation(state.LinkedSystem, this);
        }

        public static GameSimulation CreateDefault(int seed = 12345)
        {
            var state = new GameState { Seed = seed };
            state.Factions.Add(new FactionState { Id = 1, Name = "Koloniekonsortium", IsPlayer = true });
            state.Factions.Add(new FactionState { Id = 2, Name = "Freie Stationen", IsPlayer = false });
            state.Relations.Add(new FactionRelation { FirstId = 1, SecondId = 2, Relation = RelationKind.Peace });
            state.Planets.Add(CreatePlanet(state, 1, "Aster", -1, 1, 10, 0.2));
            state.Planets.Add(CreatePlanet(state, 2, "Nereid", -1, 1, 18, 2.5));
            state.Planets.Add(CreatePlanet(state, 3, "Khepri", 2, 0, 3, 0));
            state.Planets[2].Terrain[9 * state.Planets[2].Width + 13] = 3;
            state.Planets.Add(CreatePlanet(state, 5, "Sahra", -1, 0, 7.2, 3.8));
            state.Planets.Add(CreatePlanet(state, 6, "Pelagia", -1, 0, 12.5, 5.2));
            state.Planets.Add(CreatePlanet(state, 7, "Zephyr", -1, 0, 52, 1.6));
            AsteroidGeneration.Populate(state);
            var simulation = new GameSimulation(state);
            simulation.UpdateSpaceKnowledge();
            return simulation;
        }

        private static PlanetState CreatePlanet(GameState state, int id, string name, int parent,
            int owner, double radius, double phase, PlanetKind? kind = null,SolarBody solar=null)
        {
            var p = new PlanetState { Id = id, Name = name, ParentId = parent, OwnerId = owner,
                SolarCatalogueId=solar?.CatalogueId??0, OrbitRadius = radius, OrbitPhase = phase,
                OrbitEccentricity = parent >= 0 ? 0.04 : id == 1 ? 0.06 : id == 2 ? 0.09 : 0.12,
                OrbitPeriapsis = parent >= 0 ? 0.3 : (id - 1) * 0.55,
                Kind = kind ?? PlanetEnvironment.InitialKind(id,parent) };
            var host=parent<0?null:state.Planets.Find(world=>world.Id==parent);
            if(solar!=null){p.OrbitEccentricity=solar.Eccentricity;p.OrbitPeriapsis=solar.Periapsis;}
            p.OrbitSemiMajorAxisKm=solar?.AxisKm??OrbitalMotion.InitialAxisKm(p,host);
            p.OrbitPeriodSeconds=OrbitalMotion.PeriodFor(p,host);
            var dimensions = PlanetGrid.Dimensions(p);
            p.Width = dimensions.X;
            p.Height = dimensions.Y;
            p.Terrain = new int[p.Width * p.Height];
            p.AtmosphericHydrogen=PlanetEnvironment.InitialHydrogen(state.Seed,p);
            p.OreRemaining = new int[p.Terrain.Length];
            p.Roads = new bool[p.Terrain.Length];
            var geography=new PlanetGeography(p,state.Seed);
            if(!PlanetEnvironment.Airborne(p))
            {
                var lattice=GeodesicGrid.For(p);var map=lattice.AtlasMap(p);
                var terrain=new int[lattice.Count];
                for(int i=0;i<terrain.Length;i++)terrain[i]=geography.Terrain(lattice.Center(i));
                for(int i=0;i<p.Terrain.Length;i++)p.Terrain[i]=terrain[map[i]];
            }
            Waterways.Generate(p,state.Seed);
            if(!PlanetEnvironment.Airborne(p) && p.Terrain[2*p.Width+12]==0)p.Terrain[2*p.Width+12]=1;
            foreach (var cell in new[] { new GridCell(4, 4), new GridCell(13, 9), new GridCell(3, 10) })
            {
                int index = cell.Y * p.Width + cell.X;
                if(Waterways.IsWater(p.Terrain[index]) || PlanetEnvironment.Airborne(p))continue;
                p.Terrain[index] = 2;
                p.OreRemaining[index] = 1800 + (int)((uint)(state.Seed + id * 191 + index) % 401);
            }
            if (owner != 0)
            {
                if(!PlanetEnvironment.Airborne(p)) {
                for (int x = 2; x <= 15; x++) p.Roads[6 * p.Width + x] = true;
                for (int y = 2; y <= 11; y++) p.Roads[y * p.Width + 8] = true;
                p.Roads[6 * p.Width + 8] = false;
                p.Roads[5 * p.Width + 4] = true;
                if(solar!=null)for(int i=0;i<p.Roads.Length;i++)if(PlanetEnvironment.BlocksGround(p.Terrain[i]))p.Roads[i]=false;
                }
                var start=new GridCell(8,6);
                if(p.SolarCatalogueId==399)
                {
                    // Grow the colony from the same real land region as the map resolution changes.
                    var former=new PlanetState{Width=144,Height=84}; // Original campaign landing coordinates.
                    var center=SurfaceSite.Cell(p,PlanetGeography.Direction(former,8,6));
                    int best=int.MaxValue;
                    for(int y=2;y<p.Height-2;y++)for(int x=2;x<p.Width-2;x++)
                    {
                        int distance=HexGrid.Steps(center.X,center.Y,x,y);
                        if(distance>=best)continue;
                        bool clear=true;
                        for(int dz=-1;dz<=1 && clear;dz++)for(int dx=-1;dx<=2;dx++)
                            if(p.Terrain[(y+dz)*p.Width+x+dx]!=0){clear=false;break;}
                        if(clear){start=new GridCell(x,y);best=distance;}
                    }
                }
                var headquarters = new BuildingState { Id = state.NextEntityId++, PlanetId = id,
                    Kind = BuildingKind.Headquarters, X = start.X, Y = start.Y, Built = true, Status = "Bereit" };
                headquarters.Site=SurfaceSite.ForSample(p,start.X,start.Y);
                headquarters.Inventory[(int)ResourceKind.Food] = 60;
                headquarters.Inventory[(int)ResourceKind.Metal] = 100;
                headquarters.Inventory[(int)ResourceKind.Parts] = 40;
                p.Buildings.Add(headquarters);
                p.EnergyProduced = 4;
                p.WorkersTotal = 12;
                p.FoodDemandPerMinute = p.Population * Definitions.FoodPerPersonPerSecond * 60;
                p.EnergyCapacity = Definitions.Get(BuildingKind.Headquarters).EnergyStorageCapacity;
            }
            else { p.WorkersTotal = 0; p.Population = 0; p.HousingCapacity = 0; }
            return p;
        }

        public long NextCommandId()
        {
            var id=State.NextCommand++;
            if(OtherSystem!=null) OtherSystem.State.NextCommand=State.NextCommand;
            return id;
        }

        public bool Enqueue(SimCommand command)
        {
            if (MissionEnded) return false;
            if (command == null || command.Id <= 0) return Reject("Ungültiger Befehl.");
            if (State.ProcessedCommandIds.Contains(command.Id) ||
                State.PendingCommands.Exists(c => c.Id == command.Id) ||
                OtherSystem!=null && (OtherSystem.State.ProcessedCommandIds.Contains(command.Id) || OtherSystem.State.PendingCommands.Exists(c=>c.Id==command.Id)))
            { Report(command, false, "DuplicateCommand", "Befehl bereits erteilt."); return false; }
            State.NextCommand = Math.Max(State.NextCommand, command.Id + 1);
            if(OtherSystem!=null) OtherSystem.State.NextCommand=State.NextCommand;
            if (!State.Factions.Exists(f => f.Id == command.IssuerId))
            { Report(command, false, "UnknownFaction", "Unbekannte Fraktion."); State.ProcessedCommandIds.Add(command.Id); return false; }
            if (command.Kind == CommandKind.SetPaused || command.Kind == CommandKind.SetTimeScale)
            {
                State.ProcessedCommandIds.Add(command.Id);
                if (command.IssuerId != State.PlayerFactionId)
                { Report(command, false, "PermissionDenied", "Nur der Spieler steuert die Simulationszeit."); return false; }
                if (command.Kind == CommandKind.SetPaused)
                { State.Paused = command.BoolValue; Report(command, true, "PauseChanged", State.Paused ? "Simulation pausiert." : "Simulation läuft."); }
                else
                {
                    double speed=command.Speed??command.IntValue;
                    if (!(speed>=Definitions.MinimumGameSpeed && speed<=Definitions.MaximumGameSpeed))
                    { Report(command, false, "InvalidValue", "Spieltempo muss zwischen 0,25× und 10× liegen."); return false; }
                    State.TimeScale=speed;Report(command,true,"SpeedChanged","Spieltempo: "+speed.ToString("0.##")+"×.");
                }
                if (OtherSystem != null)
                {
                    OtherSystem.State.Paused = State.Paused;
                    OtherSystem.State.TimeScale = State.TimeScale;
                }
                return true;
            }
            // Copy the intent. The presentation cannot change an already queued command afterwards.
            if(command.FieldBatch!=null && command.FieldBatch.Id==0)command.FieldBatch.Id=command.Id;
            State.PendingCommands.Add(new SimCommand { Id = command.Id, IssuerId = command.IssuerId,
                Kind = command.Kind, PlanetId = command.PlanetId, X = command.X, Y = command.Y, GroundField=command.GroundField,InfantrySlot=command.InfantrySlot,
                FieldGroupId=command.FieldBatch?.Id??command.FieldGroupId,
                Site=command.Site==null?null:new SurfaceSite{OffsetX=command.Site.OffsetX,OffsetZ=command.Site.OffsetZ,Yaw=command.Site.Yaw,AutomaticApproach=command.Site.AutomaticApproach},
                Building = command.Building, TargetId = command.TargetId, ActorId = command.ActorId, DestinationId = command.DestinationId, IntValue = command.IntValue, BoolValue = command.BoolValue, Amount = command.Amount, Minimum = command.Minimum, Reserve = command.Reserve, Terms = command.Terms==null?null:CopyAiValue(command.Terms) });
            if(command.IssuerId==State.PlayerFactionId) State.LastMessage = State.Paused ? "Befehl für die Fortsetzung vorgemerkt." : "Befehl vorgemerkt.";
            return true;
        }

        public void Advance(double realSeconds,double maximumTimeScale=Definitions.MaximumGameSpeed)
        {
            if (homeSystem != null) { homeSystem.Advance(realSeconds,maximumTimeScale); return; }
            if (!(maximumTimeScale>=Definitions.MinimumGameSpeed && maximumTimeScale<=Definitions.MaximumGameSpeed))
                throw new ArgumentOutOfRangeException("maximumTimeScale");
            if (double.IsNaN(realSeconds) || double.IsInfinity(realSeconds) || realSeconds < 0)
                throw new ArgumentOutOfRangeException("realSeconds");
            if (State.Paused || MissionEnded) return;
            State.Accumulator += realSeconds * Definitions.GameplayRate * Math.Min(State.TimeScale,maximumTimeScale);
            while (State.Accumulator + 0.000000001 >= Definitions.TickSeconds)
            {
                State.Accumulator = Math.Max(0, State.Accumulator - Definitions.TickSeconds);
                TickOnce();
                if (MissionEnded) { State.Accumulator=0; break; }
            }
            if (OtherSystem != null) OtherSystem.State.Accumulator = State.Accumulator;
        }

        public void Step(int ticks = 1)
        {
            if (homeSystem != null) { homeSystem.Step(ticks); return; }
            if (ticks < 0) throw new ArgumentOutOfRangeException("ticks");
            if (State.Paused) return;
            for (int i = 0; i < ticks && !MissionEnded; i++) TickOnce();
        }

        private void TickOnce()
        {
            TickLocalSystem();
            if (OtherSystem != null)
            {
                OtherSystem.State.NextEntityId = State.NextEntityId;
                OtherSystem.TickLocalSystem();
                State.NextEntityId = OtherSystem.State.NextEntityId;
                ArriveJumpFlights();
                OtherSystem.ArriveJumpFlights();
            }
            EvaluateMission();
        }

        private void TickLocalSystem()
        {
            foreach(var planet in State.Planets)planet.InsideTick=true;
            try { AdvanceLocalTick(); }
            finally
            {
                foreach(var planet in State.Planets){planet.InsideTick=false;planet.RouteTerrainHash=null;planet.RouteStructuralTerrainHash=null;}
            }
        }

        private void AdvanceLocalTick()
        {
            long measuredStart=Metrics==null?0:System.Diagnostics.Stopwatch.GetTimestamp(),mark=measuredStart;
            foreach (var command in new List<SimCommand>(State.PendingCommands))
            {
                if (State.ProcessedCommandIds.Contains(command.Id)) continue;
                State.ProcessedCommandIds.Add(command.Id);
                Apply(command);
            }
            State.PendingCommands.Clear();
            TickDiplomacy();
            TickFactionExit();
            if(Metrics!=null)mark=Metrics.Record(SimulationStage.Commands,mark);
            foreach (var planet in State.Planets)
            {
                TickEconomy(planet);
                if(Metrics!=null)mark=Metrics.Record(SimulationStage.Economy,mark);
                PlanDeliveries(planet);
                DispatchDeliveries(planet);
                TickShipments(planet);
                FinishDeconstruction(planet);
                if(Metrics!=null)mark=Metrics.Record(SimulationStage.Logistics,mark);
                TickMilitary(planet);
                if(Metrics!=null)mark=Metrics.Record(SimulationStage.Units,mark);
            }
            TickSpace();
            if(Metrics!=null)mark=Metrics.Record(SimulationStage.Space,mark);
            TickInvasion();
            for(int i=0;i<Definitions.SpaceFreightRate;i++)TickCargoRockets();
            RepairShipsNearPorts();
            FinishSpaceFlightTick();
            AdvanceRounds();
            TickJointOperations();
            if(Metrics!=null)mark=Metrics.Record(SimulationStage.Invasion,mark);
            TickAi();
            if(Metrics!=null)mark=Metrics.Record(SimulationStage.Ai,mark);
            TickFactionExit();
            TickGateProjects();
            foreach(var planet in State.Planets)RecordSurfaceSurveys(planet);
            State.Tick++;
            if(Metrics!=null){Metrics.Record(SimulationStage.Victory,mark);Metrics.End(measuredStart);}
        }

        public PlanetState FindPlanet(int planetId) { return State.Planets.Find(p => p.Id == planetId); }

        public double CelestialSeconds(double gameSeconds)
        {
            return State.CelestialOffsetSeconds.GetValueOrDefault()+gameSeconds*OrbitalMotion.CelestialSecondsPerGameSecond;
        }
        public double CurrentCelestialSeconds => CelestialSeconds(State.Tick*Definitions.TickSeconds+State.Accumulator);

        public SimPoint GetOrbitPosition(int planetId)
        {
            return OrbitPositionAt(planetId,CelestialSeconds(State.Tick * Definitions.TickSeconds));
        }

        public SimPoint OrbitPositionAt(int planetId,double seconds)
        {return OrbitPositionAt(planetId,seconds,false);}

        public SimPoint PhysicalOrbitPositionKmAt(int planetId,double seconds)
        {return OrbitPositionAt(planetId,seconds,true);}

        private SimPoint OrbitPositionAt(int planetId,double seconds,bool physical)
        {
            PlanetState planet = FindPlanet(planetId);
            if (planet == null) throw new ArgumentException("Unbekannter Himmelskörper.");
            var point = OrbitalMotion.Position(planet, seconds);
            if(physical)
            {
                double kmPerUnit=planet.OrbitSemiMajorAxisKm/planet.OrbitRadius;
                point.X*=kmPerUnit;point.Y*=kmPerUnit;
            }
            if (planet.ParentId >= 0)
            {
                var parent = OrbitPositionAt(planet.ParentId,seconds,physical);
                point.X += parent.X; point.Y += parent.Y;
            }
            return point;
        }

        public SimPoint GetShipmentPosition(ShipmentState shipment)
        {
            // Physical world coordinates, including curved roads and a temporary give-way maneuver.
            return GroundCourierPosition(shipment);
        }

        public static BuildingState ReplaceableWall(PlanetState planet,BuildingKind kind,int x,int y,int owner,SurfaceSite site)
        {
            if(planet==null || kind!=BuildingKind.Gate && !Definitions.IsTower(kind))return null;
            if(x<0 || y<0 || x>=planet.Width || y>=planet.Height)return null;
            GeodesicGrid fields=null;int selected=-1;
            foreach(var wall in planet.Buildings)
            {
                if(wall.Kind!=BuildingKind.Wall || !wall.Built || wall.Destroyed || wall.Deconstructing || BuildingOwner(planet,wall)!=owner)continue;
                if(site==null)
                {
                    if(wall.X==x && wall.Y==y && (wall.Site==null || wall.Site.AutomaticApproach))return wall;
                    continue;
                }
                if(fields==null)
                {
                    var q=SurfaceSite.Position(x,y,site);
                    fields=GeodesicGrid.ForPlacement(planet);
                    selected=fields.Nearest(PlanetGeography.Direction(planet,q.X,q.Y/HexGrid.RowHeight));
                }
                var at=SurfaceSite.Position(wall.X,wall.Y,wall.Site);
                if(fields.Nearest(PlanetGeography.Direction(planet,at.X,at.Y/HexGrid.RowHeight))==selected)return wall;
            }
            return null;
        }

        public string ValidatePlacement(int planetId, BuildingKind kind, int x, int y, int factionId = 1, SurfaceSite site = null)
        {
            PlanetState p = FindPlanet(planetId);
            if (!State.Factions.Exists(f => f.Id == factionId)) return "Unbekannte Fraktion.";
            if(p!=null && site!=null && (!site.Valid(x,y) || site.AutomaticApproach || !site.OnGrid(p,x,y)))
                return "Ungültige Ausrichtung des Bauplatzes.";
            var wall=ReplaceableWall(p,kind,x,y,factionId,site);
            string error = ValidateCell(p, x, y, factionId, kind==BuildingKind.Bridge,site!=null,wall);
            if (error != null) return error;
            if (!Enum.IsDefined(typeof(BuildingKind), kind) || kind == BuildingKind.Headquarters)
                return "Dieser Gebäudetyp kann hier nicht gebaut werden.";
            if(!PlanetEnvironment.AllowsBuilding(p.Kind,kind))
            {
                if(kind==BuildingKind.Shipyard || kind==BuildingKind.Bridge)
                    return "Diese Infrastruktur benötigt eine Welt mit flüssigem Oberflächenwasser.";
                return kind==BuildingKind.GasExtractor ? "Gasförderer benötigen einen Gasriesen." : "Gasstationen besitzen keinen festen Boden für Minen, Mauern oder Straßentore. Metall und Erz per Raumfracht importieren.";
            }
            if(kind==BuildingKind.Bridge && Waterways.BridgeAxis(p,x,y,site)<0)
                return "Die Brücke braucht einen schmalen Fluss mit zwei gegenüberliegenden befahrbaren Ufern.";
            if(kind==BuildingKind.Shipyard && Waterways.ShoreDirection(p,x,y,site)<0)
                return "Die Küstenwerft benötigt einen Landbauplatz direkt am Wasser.";
            string technologyError = BuildingTechnologyError(kind, factionId);
            if (technologyError != null) return technologyError;
            int index = y * p.Width + x;
            if (kind == BuildingKind.CrystalMine && p.Terrain[index] != 3) return "Kristallminen benötigen ein Kristallvorkommen.";
            if (kind != BuildingKind.CrystalMine && p.Terrain[index] == 3) return "Dieses Feld ist für Kristallabbau reserviert.";
            if (kind == BuildingKind.Mine && p.Terrain[index] != 2) return "Erzminen benötigen ein Erzvorkommen.";
            if (kind != BuildingKind.Mine && p.Terrain[index] == 2) return "Dieses Feld ist für den Erzabbau reserviert.";
            if (!PlanetGrid.CanExpand(p,factionId,x,y,site))return BuildRadiusMessage;
            if(site!=null || p.Buildings.Exists(b=>b.Site!=null && !b.Site.AutomaticApproach))
            {
                var foundation=new SurfaceSite.Footprint(p,kind,x,y,site);
                foreach(var b in p.Buildings)
                    if(b!=wall && !b.Destroyed && foundation.Overlaps(new SurfaceSite.Footprint(p,b.Kind,b.X,b.Y,b.Site)) &&
                        !JoinedFortification(p,kind,x,y,site,factionId,b))
                        return "Die Grundfläche überlappt ein Gebäude.";
                if(site!=null && !SurfaceSite.TerrainAligned(kind))
                {
                    var terrain=new PlanetGeography(p,State.Seed);
                    double low=double.MaxValue,high=double.MinValue;
                    for(int i=0;i<9;i++)
                    {
                        var sample=foundation.Sample(i);
                        var cell=SurfaceSite.Cell(p,sample);
                        int soil=p.Terrain[cell.Y*p.Width+cell.X];
                        if(PlanetEnvironment.BlocksGround(soil) || soil==PlanetEnvironment.Woodland)return "Die Grundfläche reicht in unbebaubares Gelände.";
                        double h=terrain.Elevation(sample);low=Math.Min(low,h);high=Math.Max(high,h);
                    }
                    if((high-low)*(p.Solar==null?.64:.23)>.42)return "Das Gelände ist für dieses Fundament zu steil.";
                }
            }
            if(site==null)
            {
                var anchor=SurfaceSite.ForSample(p,x,y);
                var where=SurfaceSite.Position(x,y,anchor);
                var normal=PlanetGeography.Direction(p,where.X,where.Y/HexGrid.RowHeight);
                foreach(var existing in p.Buildings)
                {
                    if(existing==wall || existing.Destroyed || existing.Site==null)continue;
                    var other=SurfaceSite.Position(existing.X,existing.Y,existing.Site);
                    if(normal.SquaredDistance(PlanetGeography.Direction(p,other.X,other.Y/HexGrid.RowHeight))<1e-14)
                        return "Die Baufläche ist bereits belegt.";
                }
            }
            var headquarters = p.Buildings.Find(b => b.Kind == BuildingKind.Headquarters && b.Built);
            var proposedSite = new BuildingState { X = x, Y = y, Kind=kind, Site=site };
            if (headquarters == null || FindPath(p, headquarters, proposedSite) == null)
                return "Kein befahrbarer Weg vom Kommandozentrum zum Bauplatz. Gelände und Gebäude versperren die Zufahrt.";
            var definition = Definitions.Get(kind);
            var shortages = new List<string>();
            var total=new int[Definitions.ResourceCount];
            var reachable=new int[Definitions.ResourceCount];
            foreach(var source in p.Buildings)
            {
                if(!IsStorage(source) || !source.Built || source.Deconstructing || source.Destroyed || BuildingOwner(p,source)!=factionId)continue;
                bool useful=false;
                for(int r=0;r<total.Length;r++)
                {
                    int free=FreeSupplyStock(p,factionId,source,r);
                    total[r]+=free;
                    if(free>0 && reachable[r]<definition.Cost[r])useful=true;
                }
                if(!useful || source!=headquarters && FindPath(p,source,proposedSite)==null)continue;
                bool supplied=true;
                for(int r=0;r<reachable.Length;r++)
                {
                    reachable[r]+=FreeSupplyStock(p,factionId,source,r);
                    if(reachable[r]<definition.Cost[r])supplied=false;
                }
                if(supplied)return null;
            }
            for (int r = 0; r < Definitions.ResourceCount; r++)
            {
                if(definition.Cost[r]==0)continue;
                int available = reachable[r];
                if (available >= definition.Cost[r]) continue;
                string missing = (definition.Cost[r]-available) + " " + Definitions.ResourceName((ResourceKind)r);
                if (total[r] >= definition.Cost[r]) missing += " (Lager nicht erreichbar)";
                shortages.Add(missing);
            }
            return shortages.Count == 0 ? null : "Am Bauplatz fehlen: " + string.Join(", ",shortages);
        }

        private static string ValidateCell(PlanetState p, int x, int y, int factionId, bool bridge=false,bool freeSite=false,BuildingState replacedWall=null)
        {
            if (p == null) return "Unbekannter Planet.";
            if (p.OwnerId == 0 || p.OwnerId != factionId) return "Keine eigene Kolonie an diesem Ort.";
            if (x < 0 || y < 0 || x >= p.Width || y >= p.Height) return "Außerhalb der Baufläche.";
            if (p.Terrain[y * p.Width + x] == 1 || p.Terrain[y*p.Width+x]==PlanetEnvironment.Woodland)
            {
                if (p.Kind==PlanetKind.Desert) return "Fels und Schluchten sind nicht bebaubar.";
                if (p.Kind==PlanetKind.Ice) return "Das Eisfeld ist unpassierbar.";
                if (p.Kind==PlanetKind.Temperate) return "Dichter Bewuchs oder Fels versperrt den Bauplatz.";
                return "Fels ist nicht bebaubar.";
            }
            if (Waterways.IsWater(p.Terrain[y*p.Width+x]) && !bridge) return "Hier ist Wasser. Einen Bauplatz am Ufer wählen.";
            if (!freeSite && p.Buildings.Exists(b => b!=replacedWall && b.X == x && b.Y == y)) return "Die Baufläche ist bereits belegt.";
            return null;
        }

        private bool Reject(string message) { State.LastMessage = message; return false; }

        private void Apply(SimCommand command)
        {
            PlanetState p = FindPlanet(command.PlanetId);
            if (!State.Factions.Exists(f => f.Id == command.IssuerId))
            { Report(command, false, "UnknownFaction", "Unbekannte Fraktion."); return; }
            if (!FactionActive(command.IssuerId)) { Report(command,false,"FactionInactive","Ausgeschiedene Fraktion kann keine Aufträge erteilen."); return; }
            if (command.Kind==CommandKind.BuildShip || command.Kind==CommandKind.BuildWarship || command.Kind==CommandKind.CancelShipBuild)
            { ApplyShipBuild(command); return; }
            if (command.ActorId != 0 && command.Kind != CommandKind.CancelFreight && command.Kind != CommandKind.SetFreightSafety &&
                State.Ships.Exists(s => s.Id == command.ActorId && s.OwnerId == command.IssuerId && s.Rocket != null))
            { Report(command,false,"RocketInService","Zuerst den Raketenumschlag abschließen oder den Frachtauftrag abbrechen."); return; }
            if (command.Kind == CommandKind.JumpSystem) { ApplyJump(command); return; }
            if (command.Kind == CommandKind.AttackShip || command.Kind == CommandKind.InstallShipShield) { ApplyInvasion(command); return; }
            if (OtherSystem != null && command.Kind == CommandKind.Surrender)
            { Report(command,false,"NoOpponent","Die Expedition hat keinen Kriegsgegner."); return; }
            if(command.Kind==CommandKind.ConnectSupply){ApplySupplyConnection(command);return;}
            if(command.Kind==CommandKind.CancelRecruitUnit || command.Kind==CommandKind.WorkshopService || command.Kind==CommandKind.PatrolUnit)
            {
                if(p==null)Report(command,false,"UnknownPlanet","Unbekannter Planet.");
                else ApplyMilitary(p,command);
                return;
            }
            if (command.Kind == CommandKind.SalvageCargo) { ApplySalvage(command); return; }
            if (command.Kind == CommandKind.ScanSignal) { ApplySignalScan(command); return; }
            if (command.Kind == CommandKind.MineAsteroid) { ApplyMining(command); return; }
            if (command.Kind == CommandKind.PatrolShip || command.Kind == CommandKind.StopShipPatrol || command.Kind == CommandKind.SetFreightSafety) { ApplySpace(command); return; }
            if (command.Kind >= CommandKind.ProposeTreaty) { ApplyDiplomacy(command); return; }
            if (p == null) { Report(command, false, "UnknownPlanet", "Unbekannter Planet."); return; }
            if (command.Kind >= CommandKind.AttackShip) { ApplyInvasion(command); return; }
            if (command.Kind >= CommandKind.BuildShip) { ApplySpace(command); return; }
            if (command.Kind >= CommandKind.RecruitUnit) { ApplyMilitary(p, command); return; }
            if (p.OwnerId != command.IssuerId || p.OwnerId == 0)
            { Report(command, false, "PermissionDenied", "Keine eigene Kolonie an diesem Ort."); return; }
            string error;
            if(PlanetEnvironment.Airborne(p) && (command.Kind==CommandKind.PlaceRoad || command.Kind==CommandKind.RemoveRoad))
            { Report(command,false,"AirFreightOnly","Gasstationen nutzen Frachtdrohnen zwischen Plattformen; Straßen sind hier nicht möglich."); return; }
            if (command.Kind == CommandKind.RemoveRoad)
            {
                if (command.X < 0 || command.Y < 0 || command.X >= p.Width || command.Y >= p.Height ||
                    command.Site!=null && !command.Site.OnGrid(p,command.X,command.Y) ||
                    !RoadAtField(p,command.X,command.Y,command.Site,State.Tick))
                { Report(command, false, "InvalidTarget", "Hier verläuft keine Versorgungsverbindung."); return; }
                ChangeTrailField(p,SurfaceSite.Position(command.X,command.Y,command.Site),State.Tick,true);
                p.Roads[command.Y * p.Width + command.X] = false;
                Report(command, true, "RoadRemoved", "Straßenabschnitt zurückgebaut."); return;
            }
            if (command.Kind == CommandKind.PlaceRoad)
            {
                error = ValidateCell(p, command.X, command.Y, command.IssuerId);
                if (error != null) { Report(command, false, "InvalidPlacement", error); return; }
                int index = command.Y * p.Width + command.X;
                if (p.Roads[index]) { Report(command, false, "Occupied", "Hier verläuft bereits eine Versorgungsverbindung."); return; }
                if (p.Terrain[index] >= 2) { Report(command, false, "InvalidTerrain", "Erzvorkommen für den Bergbau freihalten."); return; }
                p.Roads[index] = true;
                Report(command, true, "RoadPlaced", "Versorgungsabschnitt angelegt. Verbindungen sind vorläufig kostenfrei.");
                return;
            }
            if (command.Kind == CommandKind.SetBuildingEnabled || command.Kind == CommandKind.SetBuildingPriority ||
                command.Kind == CommandKind.CancelConstruction || command.Kind == CommandKind.DemolishBuilding)
            {
                var target = p.Buildings.Find(b => b.Id == command.TargetId);
                if (target == null || target.Deconstructing || BuildingOwner(p,target)!=command.IssuerId)
                { Report(command, false, "InvalidTarget", "Das Gebäude fehlt oder wird bereits zurückgebaut."); return; }
                if (target.Kind == BuildingKind.Headquarters)
                { Report(command, false, "ProtectedHeadquarters", "Das Kommandozentrum sichert die Grundversorgung."); return; }
                if (command.Kind == CommandKind.SetBuildingEnabled)
                {

                    target.Enabled = command.BoolValue;
                    Report(command, true, "BuildingEnabled", target.Enabled ? "Betrieb eingeschaltet." : "Betrieb angehalten."); return;
                }
                if (command.Kind == CommandKind.SetBuildingPriority)
                {
                    if (command.IntValue < 0 || command.IntValue > 2)
                    { Report(command, false, "InvalidValue", "Priorität muss 0, 1 oder 2 sein."); return; }
                    target.Priority = command.IntValue; Report(command, true, "PriorityChanged", "Betriebspriorität geändert."); return;
                }
                if ((command.Kind == CommandKind.CancelConstruction && target.Built) ||
                    (command.Kind == CommandKind.DemolishBuilding && !target.Built))
                { Report(command, false, "InvalidTarget", target.Built ? "Fertiges Gebäude mit Abriss zurückbauen." : "Baustelle mit Bauabbruch zurückbauen."); return; }
                BeginDeconstruction(p, target);
                Report(command, true, "DeconstructionStarted", "Rückbau begonnen. Material wird vor Ort geborgen und abgeholt."); return;
            }
            if (command.Kind != CommandKind.PlaceBuilding) { Report(command, false, "InvalidCommand", "Unbekannter Befehl."); return; }
            error = ValidatePlacement(command.PlanetId, command.Building, command.X, command.Y, command.IssuerId,command.Site);
            if (error != null) { Report(command, false, PlacementCode(error), error); return; }
            var building=ReplaceableWall(p,command.Building,command.X,command.Y,command.IssuerId,command.Site);
            if(building==null)
            {
                building=new BuildingState {Id=State.NextEntityId++, PlanetId=p.Id, X=command.X,Y=command.Y,
                    Site=command.Site??SurfaceSite.ForSample(p,command.X,command.Y)};
                p.Buildings.Add(building);
            }
            else
            {
                // Keep deliveries and ownership addressed to this location throughout the rebuild.
                building.Built=false;building.ConstructionStarted=false;building.BuildProgress=0;
                building.Operational=false;building.Status="Umbau der Mauer";
                if(command.Site!=null && command.Building!=BuildingKind.Gate)
                {
                    if(building.Site==null)building.Site=new SurfaceSite();
                    building.Site.Yaw=command.Site.Yaw;
                }
            }
            ChangeTrailField(p,SurfaceSite.Position(building.X,building.Y,building.Site),State.Tick,true);
            building.Kind=command.Building;building.Health=Definitions.BuildingHealth(command.Building);
            building.Priority=command.Building==BuildingKind.Farm?2:1;
            if(building.Kind==BuildingKind.Spaceport && PlanetEnvironment.Airborne(p))
                building.Supply.Target[(int)ResourceKind.Hydrogen]=8;
            var definition = Definitions.Get(command.Building);
            for (int r = 0; r < Definitions.ResourceCount; r++)
            {
                int remaining = definition.Cost[r];
                foreach (var source in p.Buildings)
                {
                    if (BuildingOwner(p,source)!=command.IssuerId || !source.Built || source.Deconstructing || !IsStorage(source) || remaining == 0 || FindPath(p,source,building)==null) continue;
                    int amount = Math.Min(remaining, source.Inventory[r] - source.ReservedOutgoing[r]);
                    if (amount <= 0) continue;
                    ReserveDelivery(p, source, building, r, amount);
                    remaining -= amount;
                }
            }
            Report(command, true, "BuildingPlanned", definition.Name + " geplant. Baumaterial wird angeliefert.");
        }

        private void Report(SimCommand command, bool success, string code, string message)
        {
            if(command.IssuerId==State.PlayerFactionId) State.LastMessage = message;
            State.CommandResults.Add(new CommandResult { CommandId = command.Id, Tick = State.Tick,
                Success = success, Code = code, Message = message });
            if (State.CommandResults.Count > Definitions.EventHistoryLimit) State.CommandResults.RemoveAt(0);
            Emit(command.IssuerId, command.PlanetId, command.TargetId, success ? code : "CommandRejected", message);
        }

        private void Emit(int factionId, int planetId, long entityId, string code, string message)
        {
            State.Events.Add(new SimulationEvent { Id = State.NextEventId++, Tick = State.Tick,
                FactionId = factionId, PlanetId = planetId, EntityId = entityId, Code = code, Message = message });
            if (State.Events.Count > Definitions.EventHistoryLimit) State.Events.RemoveAt(0);
        }

        public const string BuildRadiusMessage = "Bauplatz zu weit entfernt. Maximal 5 Waben Abstand zu einem fertigen eigenen Gebäude.";

        private static string PlacementCode(string message)
        {
            if (message == BuildRadiusMessage) return "OutsideBuildRadius";
            if (message.StartsWith("Nicht genug", StringComparison.Ordinal)) return "InsufficientStock";
            if (message.StartsWith("Zuerst", StringComparison.Ordinal)) return "RoadRequired";
            if (message.Contains("belegt") || message.Contains("bereits")) return "Occupied";
            return "InvalidTerrain";
        }

        public static bool IsStorage(BuildingState b)
        { return b.Kind == BuildingKind.Headquarters || b.Kind == BuildingKind.Warehouse; }

        private static int Total(int[] goods)
        { int total = 0; foreach (int amount in goods) total += amount; return total; }

        public static int FreeSpace(BuildingState building)
        {
            return Math.Max(0, StorageCapacity(building) - Total(building.Inventory) -
                Total(building.ReservedIncoming) - building.ProductionReservedSpace - building.ReservedReturnSpace);
        }

        public static int StorageCapacity(BuildingState building)
        { return Math.Max(Definitions.Get(building.Kind).Capacity, building.CapacityOverride) + building.LegacyCapacityAllowance; }

        private static bool PathStillValid(PlanetState p, List<GridCell> path)
        {
            if(PlanetEnvironment.Airborne(p))return true;
            for (int i = 1; i < path.Count; i++)
                if (!GateEdgeOpen(p,path[i-1],path[i]) || i<path.Count-1 && !CargoCellOpen(p,path[i].X,path[i].Y)) return false;
            return true;
        }

        private static List<GridCell> FindPath(PlanetState p, BuildingState source, BuildingState target)
        { return FreeCargoPath(p,source,target); }
    }
}
