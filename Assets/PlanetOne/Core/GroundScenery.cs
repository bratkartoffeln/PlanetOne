using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract,Serializable]
    public sealed class GroundSceneryState
    {
        [DataMember] public int FallenTrees, RockDamage, Revision;
        [DataMember] public bool RockMoved, RockDestroyed;
        [DataMember] public double RockX, RockZ;
    }

    // Only changed objects occupy savegame space. All others are generated from the seed.
    public static class GroundScenery
    {
        public const int BoulderHealth=48;
        public static bool CanCrushTrees(UnitKind kind) => kind==UnitKind.Tank || kind==UnitKind.Artillery;
        public static uint Seed(PlanetState planet,int cell)
        {
            unchecked
            {
                uint h=(uint)(planet.TerrainSeed*31+planet.Id*397+cell*19349663);
                h^=h>>16;h*=0x7feb352d;h^=h>>15;h*=0x846ca68b;return h^(h>>16);
            }
        }

        public static GroundSceneryState Changed(PlanetState planet,int index)
        {
            return planet.Scenery!=null && planet.Scenery.TryGetValue(index,out var change)?change:null;
        }

        public static bool HasLooseStone(PlanetState p,int index)
        {
            return !PlanetEnvironment.Airborne(p) && p.Terrain[index]==0 && !p.Roads[index] &&
                Seed(p,index)%7==0 && !p.Buildings.Exists(b=>!b.Destroyed && b.Y*p.Width+b.X==index) &&
                Changed(p,index)?.RockDestroyed!=true && (Changed(p,index)?.FallenTrees??0)==0;
        }

        public static SimPoint LooseStone(PlanetState p,int index)
        {
            var change=Changed(p,index);
            return change?.RockMoved==true?new SimPoint(change.RockX,change.RockZ):OriginalStone(p,index);
        }

        public static SimPoint OriginalStone(PlanetState p,int index)
        {
            var center=HexGrid.ToWorld(index%p.Width,index/p.Width);
            double angle=Seed(p,index)%4096*Math.PI*2/4096;
            return center+new SimPoint(Math.Cos(angle),Math.Sin(angle))*.24;
        }

        public static bool Fallen(PlanetState p,int index,int tree)
        {
            return ((Changed(p,index)?.FallenTrees??0)&(1<<tree))!=0;
        }

        private static GroundSceneryState Modify(PlanetState p,int index)
        {
            if(p.Scenery==null)p.Scenery=new Dictionary<int,GroundSceneryState>();
            if(!p.Scenery.TryGetValue(index,out var change))
                p.Scenery.Add(index,change=new GroundSceneryState());
            change.Revision=++p.SceneryRevision;
            return change;
        }

        private static double SegmentDistanceSquared(GlobeDirection from,GlobeDirection to,GlobeDirection target)
        {
            var delta=new GlobeDirection(to.X-from.X,to.Y-from.Y,to.Z-from.Z);
            var offset=new GlobeDirection(target.X-from.X,target.Y-from.Y,target.Z-from.Z);
            double t=Math.Max(0,Math.Min(1,GeodesicGrid.Dot(offset,delta)/Math.Max(1e-14,GeodesicGrid.Dot(delta,delta))));
            var closest=new GlobeDirection(from.X+t*delta.X,from.Y+t*delta.Y,from.Z+t*delta.Z);
            return closest.SquaredDistance(target);
        }

        private static bool Touches(GlobeDirection from,GlobeDirection to,GlobeDirection target,double radius)
            =>SegmentDistanceSquared(from,to,target)<=radius*radius;

        public static double TreeFallAngle(PlanetState p,int index,int tree)
            =>(Seed(p,index)^(uint)(tree*19349663))%360;

        public static double FallenTrunkHeight(PlanetState p,GlobeDirection point)
        {
            if(p.Scenery==null || p.Scenery.Count==0)return 0;
            var center=SurfaceSite.Cell(p,point);
            double radius=PlanetGrid.SurfaceRadius(p),height=0;
            for(int i=-1;i<6;i++)
            {
                var cell=i<0?center:PlanetGrid.Neighbor(p,center.X,center.Y,i);
                int index=cell.Y*p.Width+cell.X;
                int mask=Changed(p,index)?.FallenTrees??0;
                if(mask==0)continue;
                for(int tree=0;tree<PlanetEnvironment.TreesPerCell;tree++)
                {
                    if((mask&(1<<tree))==0)continue;
                    var root=PlanetEnvironment.TreePosition(p,cell.X,cell.Y,tree);
                    double angle=TreeFallAngle(p,index,tree)*Math.PI/180;
                    var tip=root+new SimPoint(-Math.Cos(angle),Math.Sin(angle))*.65;
                    double distance=SegmentDistanceSquared(CourierCourse.Normal(p,root),CourierCourse.Normal(p,tip),point)*radius*radius;
                    const double width=.14;
                    if(distance<width*width)height=Math.Max(height,.105*Math.Sqrt(1-distance/(width*width)));
                }
            }
            return height;
        }

        internal static void RollThrough(PlanetState p,SimPoint from,SimPoint to,double hull,bool heavy)
        {
            if(PlanetEnvironment.Airborne(p) || (to-from).LengthSquared<1e-14)return;
            var a=CourierCourse.Normal(p,from);var b=CourierCourse.Normal(p,to);
            var cell=SurfaceSite.Cell(p,b);var before=SurfaceSite.Cell(p,a);
            Interact(p,cell,a,b,hull,heavy);
            if(!cell.Equals(before))Interact(p,before,a,b,hull,heavy);
            for(int i=0;i<6;i++)
            {
                var neighbor=PlanetGrid.Neighbor(p,cell.X,cell.Y,i);
                if(!neighbor.Equals(before) && !neighbor.Equals(cell))Interact(p,neighbor,a,b,hull,heavy);
            }
        }

        private static void Interact(PlanetState p,GridCell cell,GlobeDirection from,GlobeDirection to,double hull,bool heavy)
        {
            int index=cell.Y*p.Width+cell.X;
            double radius=PlanetGrid.SurfaceRadius(p);
            if(heavy && p.Terrain[index]==PlanetEnvironment.Woodland)
            {
                for(int tree=0;tree<PlanetEnvironment.TreesPerCell;tree++)
                    if(!Fallen(p,index,tree) && Touches(from,to,CourierCourse.Normal(p,PlanetEnvironment.TreePosition(p,cell.X,cell.Y,tree)),(hull+.065)/radius))
                        FellTree(p,index,tree);
            }
            if(!HasLooseStone(p,index))return;
            var position=LooseStone(p,index);
            var n=CourierCourse.Normal(p,position);
            if(!Touches(from,to,n,(hull+.11)/radius))return;
            // Contact impulse along the tangent of the spherical surface.
            var delta=new GlobeDirection(to.X-from.X,to.Y-from.Y,to.Z-from.Z);
            double radial=GeodesicGrid.Dot(n,delta);
            var tangent=GeodesicGrid.Unit(delta.X-radial*n.X,delta.Y-radial*n.Y,delta.Z-radial*n.Z);
            if(double.IsNaN(tangent.X))return;
            double impulse=(heavy?.30:.20)/radius;
            var pushed=GeodesicGrid.Unit(n.X+tangent.X*impulse,n.Y+tangent.Y*impulse,n.Z+tangent.Z*impulse);
            var destination=SurfaceSite.Cell(p,pushed);
            if(!destination.Equals(cell))
            {
                if(heavy)Modify(p,index).RockDestroyed=true;
                return;
            }
            var newPosition=PlanetGeography.SurfacePoint(p,pushed);
            var change=Modify(p,index);
            change.RockMoved=true;
            change.RockX=newPosition.X;change.RockZ=newPosition.Y;
        }

        private static void FellTree(PlanetState p,int index,int tree)
        {
            var change=Modify(p,index);change.FallenTrees|=1<<tree;
            p.SceneryTopology++;
            if(change.FallenTrees==(1<<PlanetEnvironment.TreesPerCell)-1)
            {
                p.Terrain[index]=0;
                p.RouteTerrainHash=null;
            }
        }

        public static bool Target(PlanetState p,int x,int y,out SimPoint target)
        {
            target=default;
            if(x<0 || y<0 || x>=p.Width || y>=p.Height || PlanetEnvironment.Airborne(p))return false;
            int index=y*p.Width+x;
            if(p.Terrain[index]==1 && p.Kind!=PlanetKind.Desert)
            {target=HexGrid.ToWorld(x,y);return true;}
            if(p.Terrain[index]==PlanetEnvironment.Woodland)
                for(int tree=0;tree<PlanetEnvironment.TreesPerCell;tree++)
                    if(!Fallen(p,index,tree))
                    {target=PlanetEnvironment.TreePosition(p,x,y,tree);return true;}
            if(HasLooseStone(p,index)){target=LooseStone(p,index);return true;}
            return false;
        }

        internal static void Impact(PlanetState p,double x,double y,double damage,bool orbital)
        {
            if(p==null || PlanetEnvironment.Airborne(p))return;
            var point=CourierCourse.Normal(p,HexGrid.ToWorld(x,y));
            var cell=SurfaceSite.Cell(p,point);
            ImpactCell(p,cell,point,damage,orbital);
            for(int i=0;i<6;i++)ImpactCell(p,PlanetGrid.Neighbor(p,cell.X,cell.Y,i),point,damage,orbital);
        }

        private static void ImpactCell(PlanetState p,GridCell cell,GlobeDirection point,double damage,bool orbital)
        {
            int index=cell.Y*p.Width+cell.X;
            double radius=(orbital?1.2:.68)/PlanetGrid.SurfaceRadius(p);
            double within=radius*radius;
            if(p.Terrain[index]==PlanetEnvironment.Woodland && damage>=8)
                for(int tree=0;tree<PlanetEnvironment.TreesPerCell;tree++)
                    if(!Fallen(p,index,tree) && point.SquaredDistance(CourierCourse.Normal(p,PlanetEnvironment.TreePosition(p,cell.X,cell.Y,tree)))<=within)
                        FellTree(p,index,tree);
            if(HasLooseStone(p,index) && damage>=8 && point.SquaredDistance(CourierCourse.Normal(p,LooseStone(p,index)))<=within)
                Modify(p,index).RockDestroyed=true;
            // Rock obstructions, unlike ore deposits or bodies of water, may be cleared by explosives.
            if(p.Terrain[index]!=1 || p.Kind==PlanetKind.Desert || damage<8 ||
                point.SquaredDistance(CourierCourse.Normal(p,HexGrid.ToWorld(cell.X,cell.Y)))>within)return;
            var change=Modify(p,index);
            change.RockDamage=Math.Min(BoulderHealth,change.RockDamage+(int)damage);
            if(change.RockDamage<BoulderHealth)return;
            change.RockDestroyed=true;
            p.Terrain[index]=0;p.SceneryTopology++;p.RouteTerrainHash=null;p.RouteStructuralTerrainHash=null;
        }
    }
}