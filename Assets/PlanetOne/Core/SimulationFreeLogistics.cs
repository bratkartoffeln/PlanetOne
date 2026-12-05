using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        public static int FortificationMask(PlanetState p,int x,int y,int owner,bool includeTowers=true)
        {
            int mask=0;
            for(int d=0;d<6;d++)
            {
                var cell=PlanetGrid.Neighbor(p,x,y,d);
                foreach(var b in p.Buildings)
                    if(!b.Destroyed && b.X==cell.X && b.Y==cell.Y && (b.Kind==BuildingKind.Wall || b.Kind==BuildingKind.Gate || includeTowers && Definitions.IsTower(b.Kind)) && BuildingOwner(p,b)==owner)
                    { mask |= 1<<d; break; }
            }
            return mask;
        }

        // Choose the opposing pair closest to the normal of the adjoining wall.
        // Prefer an unoccupied pair, including at bends and junctions.
        public static int GatePassage(int mask)
        {
            double best=double.MaxValue; int axis=1;
            for(int k=0;k<3;k++)
            {
                int d=(k+1)%3;
                var n=HexGrid.Neighbor(0,0,d); var along=HexGrid.ToWorld(n.X,n.Y);
                double cost=0;
                for(int j=0;j<6;j++) if((mask & (1<<j))!=0)
                {
                    var c=HexGrid.Neighbor(0,0,j);var arm=HexGrid.ToWorld(c.X,c.Y);
                    cost+=Math.Pow(along.X*arm.X+along.Y*arm.Y,2);
                    if(j%3==d)cost+=10;
                }
                if(cost<best-.000001){best=cost;axis=d;}
            }
            return axis;
        }
        public static bool GateEdgeOpen(PlanetState p,GridCell a,GridCell b,bool afloat=false)
        {
            if(a.X==b.X && a.Y==b.Y)return true;
            foreach(var gate in p.Buildings)
            {
                bool bridge=gate.Kind==BuildingKind.Bridge && !afloat;
                if(gate.Destroyed || !bridge && (gate.Kind!=BuildingKind.Gate || !gate.Built || gate.Deconstructing))continue;
                bool from=a.X==gate.X && a.Y==gate.Y;
                if(!from && (b.X!=gate.X || b.Y!=gate.Y))continue;
                var other=from?b:a;
                int axis=bridge?Waterways.BridgeAxis(p,gate.X,gate.Y):GatePassage(FortificationMask(p,gate.X,gate.Y,BuildingOwner(p,gate)));
                if(axis<0)return false;
                var first=PlanetGrid.Neighbor(p,gate.X,gate.Y,axis);var second=PlanetGrid.Neighbor(p,gate.X,gate.Y,axis+3);
                if(!(first.X==other.X && first.Y==other.Y || second.X==other.X && second.Y==other.Y))return false;
            }
            return true;
        }
        private sealed class CargoRoutes
        {
            public long Topology=long.MinValue;
            public bool[] Blocked;
            public int[] Passage;
            public readonly Dictionary<long,List<GridCell>> Paths=new Dictionary<long,List<GridCell>>();
        }
        private static readonly ConditionalWeakTable<PlanetState,CargoRoutes> cargoRoutes=new ConditionalWeakTable<PlanetState,CargoRoutes>();
        private static CargoRoutes CargoTopology(PlanetState p)
        {
            long hash=17;
            unchecked
            {
                foreach(int terrain in p.Terrain)hash=hash*31+terrain;
                foreach(var b in p.Buildings)if(!b.Destroyed)hash=hash*31+b.X*103+b.Y*13+(int)b.Kind+(b.Built?1024:0)+(b.Deconstructing?2048:0)+BuildingOwner(p,b)*8192;
            }
            var cache=cargoRoutes.GetValue(p,_=>new CargoRoutes());
            if(cache.Topology==hash)return cache;
            cache.Topology=hash;cache.Paths.Clear();cache.Blocked=new bool[p.Terrain.Length];cache.Passage=new int[p.Terrain.Length];
            foreach(var g in p.Buildings)if(g.Kind==BuildingKind.Gate && g.Built && !g.Destroyed && !g.Deconstructing)
                cache.Passage[g.Y*p.Width+g.X]=1+GatePassage(FortificationMask(p,g.X,g.Y,BuildingOwner(p,g)));
            for(int i=0;i<p.Terrain.Length;i++)cache.Blocked[i]=PlanetEnvironment.BlocksGround(p.Terrain[i]);
            foreach(var b in p.Buildings)
            {
                if(b.Destroyed)continue;
                int index=b.Y*p.Width+b.X;
                if(b.Kind==BuildingKind.Bridge)cache.Passage[index]=1;
                cache.Blocked[index]=!Waterways.OpenBridge(b) && !(b.Kind==BuildingKind.Gate && b.Built && !b.Deconstructing && BuildingOwner(p,b)==p.OwnerId);
            }
            return cache;
        }
        private static bool CargoCellOpen(PlanetState p,int x,int y)
        {
            if(!Inside(p,x,y))return false;
            var b=p.Buildings.Find(v=>!v.Destroyed && v.X==x && v.Y==y);
            return b==null ? !PlanetEnvironment.BlocksGround(p.Terrain[y*p.Width+x]) :
                Waterways.OpenBridge(b) || b.Kind==BuildingKind.Gate && b.Built && !b.Deconstructing && BuildingOwner(p,b)==p.OwnerId;
        }
        private static List<GridCell> FreeCargoPath(PlanetState p,BuildingState source,BuildingState target)
        {
            if(source==null||target==null||!Inside(p,source.X,source.Y)||!Inside(p,target.X,target.Y))return null;
            if(PlanetEnvironment.Airborne(p))return PlanetEnvironment.AirPath(p.Width,p.Height,new GridCell(source.X,source.Y),new GridCell(target.X,target.Y));
            var cache=CargoTopology(p);int start=source.Y*p.Width+source.X,finish=target.Y*p.Width+target.X;
            long key=(long)start*p.Terrain.Length+finish;List<GridCell> found;
            if(cache.Paths.TryGetValue(key,out found))return found==null?null:new List<GridCell>(found);
            found=SurfaceRoutes.For(p).Find(start,finish,cell=>cell==finish,(at,n,d)=>
            {
                int next=n.Y*p.Width+n.X;
                if(next!=finish && cache.Blocked[next])return false;
                if(cache.Passage[at]==0 && cache.Passage[next]==0)return true;
                return GateEdgeOpen(p,new GridCell(at%p.Width,at/p.Width),n);
            });
            cache.Paths[key]=found;
            return found==null?null:new List<GridCell>(found);
        }
    }
}
