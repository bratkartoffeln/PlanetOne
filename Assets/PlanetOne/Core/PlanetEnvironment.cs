using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public enum PlanetKind { Rocky, Desert, Temperate, Ocean, Ice, GasGiant, Cratered, Hothouse, ColdDesert, Volcanic, FracturedIce, HazyMoon, IceGiant }

    /// <summary>World composition is data; neither camera nor texture chooses the rules.</summary>
    public static class PlanetEnvironment
    {
        // The prototype star has solar luminosity. Orbit lengths remain scaled (10 units/AU).
        public const double UnitsPerAu = 10;
        public static bool Airborne(PlanetKind kind) { return kind==PlanetKind.GasGiant || kind==PlanetKind.IceGiant; }
        public static bool Airborne(PlanetState p) { return Airborne(p.Kind); }
        public static bool HasAtmosphere(PlanetKind kind)
        { return kind!=PlanetKind.Rocky && kind!=PlanetKind.Cratered && kind!=PlanetKind.FracturedIce && kind!=PlanetKind.Volcanic; }
        public static double RadiusEarths(PlanetState body)
        { return body.Solar==null?RadiusEarths(body.Kind):body.Solar.RadiusKm/OrbitalMotion.EarthRadiusKm; }
        public static double MassEarths(PlanetState body)
        { return body.Solar==null?MassEarths(body.Kind):body.Solar.GM/OrbitalMotion.EarthGM; }
        public static string Name(PlanetKind kind)
        {
            switch(kind) {
                case PlanetKind.Desert: return "Wüstenwelt";
                case PlanetKind.Temperate: return "Bewachsene Welt";
                case PlanetKind.Ocean: return "Ozeanwelt";
                case PlanetKind.Ice: return "Eiswelt";
                case PlanetKind.GasGiant: return "Gasriese";
                case PlanetKind.Cratered: return "Kraterwelt";
                case PlanetKind.Hothouse: return "Treibhauswelt";
                case PlanetKind.ColdDesert: return "Kältewüste";
                case PlanetKind.Volcanic: return "Vulkanwelt";
                case PlanetKind.FracturedIce: return "Eiskrustenwelt";
                case PlanetKind.HazyMoon: return "Dunstwelt";
                case PlanetKind.IceGiant: return "Eisriese";
                default: return "Felswelt";
            }
        }
        public static PlanetKind InitialKind(int id, int parent)
        {
            if(parent >= 0) return PlanetKind.Rocky;
            switch(id) { case 1:return PlanetKind.Temperate; case 2:return PlanetKind.Ice;
                case 4: case 5:return PlanetKind.Desert; case 6:return PlanetKind.Ocean;
                case 7:return PlanetKind.GasGiant; default:return PlanetKind.Rocky; }
        }
        public static double RadiusEarths(PlanetKind kind)
        {
            switch(kind) { case PlanetKind.Rocky:return .28; case PlanetKind.Desert:return .82;
                case PlanetKind.Temperate:return 1; case PlanetKind.Ocean:return 1.25;
                case PlanetKind.Ice:return .9; case PlanetKind.GasGiant:return 9.5; case PlanetKind.IceGiant:return 3.9;
                case PlanetKind.Hothouse:return .95; case PlanetKind.ColdDesert:return .53; case PlanetKind.HazyMoon:return .40;
                default:return .28; }
        }
        // Adopted masses of the game's fictional world archetypes in Earth masses.
        public static double MassEarths(PlanetKind kind)
        {
            switch(kind)
            {
                case PlanetKind.Rocky: return .0123;
                case PlanetKind.Desert: return .55;
                case PlanetKind.Temperate: return 1;
                case PlanetKind.Ocean: return 1.65;
                case PlanetKind.Ice: return .50;
                case PlanetKind.GasGiant: return 95;
                case PlanetKind.IceGiant: return 16;
                case PlanetKind.ColdDesert: return .107;
                case PlanetKind.Hothouse: return .815;
                case PlanetKind.HazyMoon: return .0225;
                case PlanetKind.Volcanic: return .015;
                case PlanetKind.FracturedIce: return .008;
                case PlanetKind.Cratered: return .0123;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static double Albedo(PlanetKind kind)
        {return kind==PlanetKind.Hothouse?.75:kind==PlanetKind.FracturedIce?.6:kind==PlanetKind.ColdDesert?.25:kind==PlanetKind.IceGiant?.33:kind==PlanetKind.Cratered?.12:kind==PlanetKind.Ice?.6:kind==PlanetKind.Ocean?.23:kind==PlanetKind.Rocky?.12:kind==PlanetKind.GasGiant?.5:.3;}
        public static double GreenhouseKelvin(PlanetKind kind)
        {return kind==PlanetKind.Hothouse?500:kind==PlanetKind.HazyMoon?21:kind==PlanetKind.ColdDesert?5:kind==PlanetKind.Temperate?33:kind==PlanetKind.Ocean?45:kind==PlanetKind.Desert?15:kind==PlanetKind.Ice?12:0;}
        public static double StellarAu(GameState state,PlanetState p)
        {return (p.ParentId<0?p:state.Planets.Find(w=>w.Id==p.ParentId)).OrbitSemiMajorAxisKm/OrbitalMotion.AuKm;}
        public static double EquilibriumKelvin(GameState state,PlanetState p)
        {return 278.3*Math.Pow(1-Albedo(p.Kind),.25)/Math.Sqrt(StellarAu(state,p));}
        public static double RotationSeconds(PlanetKind kind)
        {return kind==PlanetKind.GasGiant?240:kind==PlanetKind.Rocky?1200:kind==PlanetKind.Desert?900:600;}
        public static bool AllowsBuilding(PlanetKind world,BuildingKind kind)
        {
            if(kind==BuildingKind.Bridge)return world==PlanetKind.Temperate;
            if(kind==BuildingKind.Shipyard)return Waterways.WetWorld(world);
            if(kind==BuildingKind.GasExtractor)return Airborne(world);
            return !Airborne(world) || (kind!=BuildingKind.Mine && kind!=BuildingKind.CrystalMine && kind!=BuildingKind.Wall && kind!=BuildingKind.Gate);
        }
        // Recoverable gas in the colony's operating band, measured in freight units.
        public static int InitialHydrogen(int seed,PlanetState planet)
        {return Airborne(planet)?1600+2*(int)(unchecked((uint)(seed+planet.Id*191))%401):0;}
        public static bool BlocksGround(int terrain) { return terrain==1 || Waterways.IsWater(terrain); }
        public const int Woodland=6;
        public const int TreesPerCell=3;
        public static SimPoint TreePosition(PlanetState p,int x,int y,int tree)
        {
            uint hash=unchecked((uint)(p.TerrainSeed*31+p.Id*397+x*19349663+y*73856093));
            double angle=((hash%2048)/2048.0+tree/(double)TreesPerCell)*Math.PI*2;
            var center=HexGrid.ToWorld(x,y);
            return new SimPoint(center.X+.30*Math.Cos(angle),center.Y+.30*Math.Sin(angle));
        }

        internal static bool TreesClear(PlanetState p,GridCell cell,GlobeDirection from,GlobeDirection to,double hull)
        {
            int index=cell.Y*p.Width+cell.X;
            if(p.Terrain[index]!=Woodland)return true;
            if(p.TreeNormals==null)p.TreeNormals=new Dictionary<int,GlobeDirection[]>();
            if(!p.TreeNormals.TryGetValue(index,out var trees))
            {
                trees=new GlobeDirection[TreesPerCell];
                for(int i=0;i<trees.Length;i++)trees[i]=CourierCourse.Normal(p,TreePosition(p,cell.X,cell.Y,i));
                p.TreeNormals.Add(index,trees);
            }
            double radius=PlanetGrid.SurfaceRadius(p);
            double gap=(hull+.065)/radius;
            var delta=new GlobeDirection(to.X-from.X,to.Y-from.Y,to.Z-from.Z);
            double length=GeodesicGrid.Dot(delta,delta);
            for(int i=0;i<trees.Length;i++)
            {
                if(GroundScenery.Fallen(p,index,i))continue;
                var tree=trees[i];
                var offset=new GlobeDirection(tree.X-from.X,tree.Y-from.Y,tree.Z-from.Z);
                double dot=GeodesicGrid.Dot(offset,delta);
                // A vehicle loaded beside a trunk may always leave its clearance.
                if(length>0 && dot<0)continue;
                double t=length>0?Math.Min(1,dot/length):0;
                var closest=new GlobeDirection(from.X+t*delta.X,from.Y+t*delta.Y,from.Z+t*delta.Z);
                if(closest.SquaredDistance(tree)<gap*gap)return false;
            }
            return true;
        }

        // One hex per segment preserves the existing capacity, speed, return trip and recovery accounting.
        // Drones use air corridors above the platforms, so intermediate buildings do not obstruct freight.
        public static List<GridCell> AirPath(int width,int height,GridCell start,GridCell end)
        {
            var path=new List<GridCell>{start};var cell=start;
            if (PlanetGrid.MayShorten(width,height,start,end))
            {
                var visited=new Dictionary<GridCell,GridCell>{{start,start}};
                var pending=new Queue<GridCell>();pending.Enqueue(start);
                while(pending.Count>0 && !visited.ContainsKey(end))
                {
                    var current=pending.Dequeue();
                    for(int d=0;d<6;d++)
                    {
                        var next=PlanetGrid.Neighbor(width,height,current.X,current.Y,d);
                        if(visited.ContainsKey(next))continue;
                        visited.Add(next,current);pending.Enqueue(next);
                    }
                }
                path.Clear();
                for(var at=end;!at.Equals(start);at=visited[at])path.Add(at);
                path.Add(start);path.Reverse();return path;
            }
            while(cell.X!=end.X || cell.Y!=end.Y) {
                int remaining=HexGrid.Steps(cell.X,cell.Y,end.X,end.Y);bool found=false;
                for(int d=0;d<6;d++) {
                    var next=HexGrid.Neighbor(cell.X,cell.Y,d);
                    if(next.X<0 || next.Y<0 || next.X>=width || next.Y>=height)continue;
                    if(HexGrid.Steps(next.X,next.Y,end.X,end.Y)>=remaining)continue;
                    cell=next;path.Add(cell);found=true;break;
                }
                if(!found)return null;
            }
            return path;
        }

    }
}
