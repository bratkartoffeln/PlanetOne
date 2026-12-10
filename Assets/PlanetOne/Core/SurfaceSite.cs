using System;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract,Serializable]
    public sealed class SurfaceSite
    {
        [DataMember] public double OffsetX,OffsetZ,Yaw;

        // Integer scenario orders identify a terrain sample. Their entrances are chosen
        // by the route planner, while the footprint still occupies a geodesic field.
        [DataMember(EmitDefaultValue=false)] public bool AutomaticApproach;

        public static SurfaceSite Snap(PlanetState p,GlobeDirection direction,double yaw,out GridCell cell)
        {
            var grid=GeodesicGrid.ForPlacement(p);
            var center=grid.Center(grid.Nearest(direction));
            var position=PlanetGeography.SurfacePoint(p,center);
            cell=Cell(p,center);
            var origin=HexGrid.ToWorld(cell.X,cell.Y);
            return new SurfaceSite{OffsetX=position.X-origin.X,OffsetZ=position.Y-origin.Y,Yaw=yaw};
        }

        internal static SurfaceSite ForSample(PlanetState p,int x,int y)
        {
            var grid=GeodesicGrid.For(p);
            var origin=HexGrid.ToWorld(x,y);
            var direction=PlanetGeography.Direction(p,origin.X,y);
            int id=grid.Nearest(direction);
            var hosts=grid.SurveyMap(p)[y*p.Width+x];
            if(hosts.Length>0)
            {
                id=hosts[0];
                foreach(int other in hosts)
                    if(grid.Center(other).SquaredDistance(direction)<grid.Center(id).SquaredDistance(direction))id=other;
            }
            var at=PlanetGeography.SurfacePoint(p,grid.Center(id));
            return new SurfaceSite{OffsetX=at.X-origin.X,OffsetZ=at.Y-origin.Y,AutomaticApproach=true};
        }

        internal static SurfaceSite SnapWithinSample(PlanetState p,int x,int y)
        {
            var origin=HexGrid.ToWorld(x,y);
            var site=Snap(p,PlanetGeography.Direction(p,origin.X,y),0,out var cell);
            if(cell.X!=x || cell.Y!=y)return ForSample(p,x,y);
            site.AutomaticApproach=true;
            return site;
        }

        public bool OnGrid(PlanetState p,int x,int y)
        {
            if(double.IsNaN(Yaw) || Yaw<0 || Yaw>=360 || Yaw%60!=0 ||
                double.IsNaN(OffsetX) || double.IsInfinity(OffsetX) || double.IsNaN(OffsetZ) || double.IsInfinity(OffsetZ))return false;
            var at=Position(x,y,this);
            var direction=PlanetGeography.Direction(p,at.X,at.Y/HexGrid.RowHeight);
            var grid=GeodesicGrid.ForPlacement(p);
            return direction.SquaredDistance(grid.Center(grid.Nearest(direction)))<1e-14;
        }

        public static bool TerrainAligned(BuildingKind kind) =>
            kind==BuildingKind.Wall || kind==BuildingKind.Gate || Definitions.IsTower(kind) ||
            kind==BuildingKind.Bridge || kind==BuildingKind.Shipyard;

        public static SimPoint Position(int x,int y,SurfaceSite site)
        {
            var point=HexGrid.ToWorld(x,y);
            return site==null?point:new SimPoint(point.X+site.OffsetX,point.Y+site.OffsetZ);
        }

        internal static GlobeDirection EdgeBerth(GeodesicGrid grid,int field,int side,double radius)
        {
            var n=grid.Center(field);var neighbour=grid.Center(grid.Neighbor(field,side));
            var mid=GeodesicGrid.Unit(n.X+neighbour.X,n.Y+neighbour.Y,n.Z+neighbour.Z);
            var outward=GeodesicGrid.Unit(neighbour.X-n.X,neighbour.Y-n.Y,neighbour.Z-n.Z);
            double clearance=.18/radius;
            return GeodesicGrid.Unit(mid.X+clearance*outward.X,mid.Y+clearance*outward.Y,mid.Z+clearance*outward.Z);
        }

        public static SimPoint DockPoint(PlanetState p,BuildingState building,bool work) =>
            PlanetGeography.SurfacePoint(p,new Footprint(p,building.Kind,building.X,building.Y,building.Site).Dock(building.Kind,work));

        public static GridCell AccessCell(PlanetState p,BuildingState building) =>
            new Footprint(p,building.Kind,building.X,building.Y,building.Site).Approach(p,building.X,building.Y,building.Kind);

        public bool Valid(int x,int y)
        {
            if(double.IsNaN(OffsetX) || double.IsNaN(OffsetZ) || double.IsNaN(Yaw) ||
                Math.Abs(OffsetX)>.50001 || Math.Abs(OffsetZ)>HexGrid.Radius+.00001 || Yaw<0 || Yaw>=360)return false;
            var at=Position(x,y,this);
            return HexGrid.FromWorld(at.X,at.Y).Equals(new GridCell(x,y));
        }

        // Offsets at the foundation are metres in the rigid model's tangent frame.
        internal sealed class Footprint
        {
            public readonly GlobeDirection Normal;
            private readonly GlobeDirection right,forward;
            private readonly double halfWidth,halfDepth,radius;
            public Footprint(PlanetState p,BuildingKind kind,int x,int y,SurfaceSite site)
            {
                var point=Position(x,y,site);
                radius=PlanetGrid.SurfaceRadius(p);
                double row=point.Y/HexGrid.RowHeight;
                Normal=PlanetGeography.Direction(p,point.X,row);
                var a=PlanetGeography.Direction(p,point.X,row-.01);
                var b=PlanetGeography.Direction(p,point.X,row+.01);
                var along=new GlobeDirection(b.X-a.X,b.Y-a.Y,b.Z-a.Z);
                double radial=GeodesicGrid.Dot(along,Normal);
                var f=GeodesicGrid.Unit(along.X-radial*Normal.X,along.Y-radial*Normal.Y,along.Z-radial*Normal.Z);
                var r=new GlobeDirection(Normal.Y*f.Z-Normal.Z*f.Y,Normal.Z*f.X-Normal.X*f.Z,Normal.X*f.Y-Normal.Y*f.X);
                double angle=(site?.Yaw??0)*Math.PI/180,co=Math.Cos(angle),si=Math.Sin(angle);
                right=new GlobeDirection(r.X*co-f.X*si,r.Y*co-f.Y*si,r.Z*co-f.Z*si);
                forward=new GlobeDirection(f.X*co+r.X*si,f.Y*co+r.Y*si,f.Z*co+r.Z*si);
                halfWidth=kind==BuildingKind.Wall?.18:kind==BuildingKind.VehicleFactory || kind==BuildingKind.Warehouse?.44:.37;
                halfDepth=kind==BuildingKind.Wall?.47:kind==BuildingKind.Spaceport?.46:.39;
            }

            internal Footprint(GlobeDirection a,GlobeDirection b,double worldRadius)
            {
                radius=worldRadius;
                Normal=GeodesicGrid.Unit(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
                forward=GeodesicGrid.Unit(b.X-a.X,b.Y-a.Y,b.Z-a.Z);
                right=new GlobeDirection(Normal.Y*forward.Z-Normal.Z*forward.Y,Normal.Z*forward.X-Normal.X*forward.Z,Normal.X*forward.Y-Normal.Y*forward.X);
                halfWidth=.075;halfDepth=radius*Math.Sqrt(a.SquaredDistance(b))*.5;
            }

            public GlobeDirection Offset(double x,double z) => GeodesicGrid.Unit(
                Normal.X+(right.X*x+forward.X*z)/radius,Normal.Y+(right.Y*x+forward.Y*z)/radius,
                Normal.Z+(right.Z*x+forward.Z*z)/radius);

            public SimPoint LocalDirection(GlobeDirection target) =>
                new SimPoint(GeodesicGrid.Dot(target,right),GeodesicGrid.Dot(target,forward));

            public GlobeDirection ClearanceCorner(int corner,double clearance) =>
                Offset((corner%2==0?-1:1)*(halfWidth+clearance),(corner<2?-1:1)*(halfDepth+clearance));

            // Clip the projected segment against the vehicle-expanded rigid footprint.
            public bool Blocks(GlobeDirection a,GlobeDirection b,double clearance)
            {
                double reach=Math.Sqrt(a.SquaredDistance(b))+(1+clearance)/radius;
                if(a.SquaredDistance(Normal)>reach*reach)return false;
                double low=0,high=1;
                bool Clip(GlobeDirection axis,double half)
                {
                    double start=radius*GeodesicGrid.Dot(a,axis),end=radius*GeodesicGrid.Dot(b,axis);
                    double d=end-start;
                    if(Math.Abs(d)<1e-10)return Math.Abs(start)<half;
                    double near=(-half-start)/d,far=(half-start)/d;
                    low=Math.Max(low,Math.Min(near,far));high=Math.Min(high,Math.Max(near,far));
                    return low<high;
                }
                return Clip(right,halfWidth+clearance) && Clip(forward,halfDepth+clearance);
            }

            internal bool LeavesLoadingMargin(GlobeDirection from,GlobeDirection to,double clearance)
            {
                if(!Blocks(from,from,clearance) || Blocks(from,to,.165))return false;
                double x=radius*GeodesicGrid.Dot(from,right),z=radius*GeodesicGrid.Dot(from,forward);
                var axis=Math.Abs(x)-halfWidth>Math.Abs(z)-halfDepth?right:forward;
                double before=GeodesicGrid.Dot(from,axis),after=GeodesicGrid.Dot(to,axis);
                return (after-before)*Math.Sign(before)>0;
            }

            public GlobeDirection LoadingEdge(GlobeDirection berth)
            {
                double x=GeodesicGrid.Dot(berth,right),z=GeodesicGrid.Dot(berth,forward);
                double scale=Math.Min((halfWidth-.035)/Math.Max(1e-10,Math.Abs(x)),(halfDepth-.035)/Math.Max(1e-10,Math.Abs(z)));
                return Offset(x*scale,z*scale);
            }

            public GlobeDirection ClearEdge(GlobeDirection edge)
            {
                const double margin=.255;
                if(!Blocks(edge,edge,margin))return edge;
                double x=GeodesicGrid.Dot(edge,right),z=GeodesicGrid.Dot(edge,forward);
                double scale=Math.Min((halfWidth+margin)/Math.Max(1e-10,Math.Abs(x)),(halfDepth+margin)/Math.Max(1e-10,Math.Abs(z)));
                return Offset(x*scale,z*scale);
            }

            public GlobeDirection ServiceSide(int side,bool outside)
            {
                double gap=outside?.36:.255;
                if(side>=13)return Offset((side%2==0?1:-1)*halfWidth*.75,(side<=14?1:-1)*(halfDepth+gap));
                if(side>=9)return Offset((side<=10?1:-1)*(halfWidth+gap),(side%2==0?1:-1)*halfDepth*.75);
                if(side>=5)return Offset((side==5 || side==6?1:-1)*(halfWidth+gap),(side==5 || side==7?1:-1)*(halfDepth+gap));
                if(side==1 || side==2)return Offset((side==1?1:-1)*(halfWidth+gap),0);
                return Offset(0,(side==3?1:-1)*(halfDepth+gap));
            }

            public GlobeDirection Sample(int i) => Offset((i%3-1)*halfWidth,(i/3-1)*halfDepth);
            public GlobeDirection Entrance(BuildingKind kind) =>
                Offset(kind==BuildingKind.Warehouse?-.17:0,
                    kind==BuildingKind.Workshop || kind==BuildingKind.VehicleFactory || kind==BuildingKind.Spaceport?.75:-.75);

            public GlobeDirection Dock(BuildingKind kind,bool work)
            {
                if(work)return Offset(.30,-.34);
                switch(kind)
                {
                    case BuildingKind.Warehouse:return Offset(-.17,-.478);
                    case BuildingKind.Workshop:return Offset(-.07,.478);
                    case BuildingKind.VehicleFactory:return Offset(0,.392);
                    case BuildingKind.Spaceport:return Offset(.04,.015);
                    default:return Offset(0,-.55);
                }
            }

            public GridCell Approach(PlanetState p,int x,int y,BuildingKind kind)
            {
                var point=Entrance(kind);
                var target=GeodesicGrid.Unit(2*point.X-Normal.X,2*point.Y-Normal.Y,2*point.Z-Normal.Z);
                double best=double.MaxValue;var selected=new GridCell(x,y);
                for(int d=0;d<6;d++)
                {
                    var c=PlanetGrid.Neighbor(p,x,y,d);var at=HexGrid.ToWorld(c.X,c.Y);
                    double score=PlanetGeography.Direction(p,at.X,at.Y/HexGrid.RowHeight).SquaredDistance(target);
                    if(score<best){best=score;selected=c;}
                }
                return selected;
            }

            public bool Overlaps(Footprint other)
            {
                if(Normal.SquaredDistance(other.Normal)*radius*radius>2)return false;
                var delta=new GlobeDirection((Normal.X-other.Normal.X)*radius,(Normal.Y-other.Normal.Y)*radius,(Normal.Z-other.Normal.Z)*radius);
                double Span(Footprint f,GlobeDirection axis) => f.halfWidth*Math.Abs(GeodesicGrid.Dot(f.right,axis))+
                    f.halfDepth*Math.Abs(GeodesicGrid.Dot(f.forward,axis));
                bool Separate(GlobeDirection axis) => Math.Abs(GeodesicGrid.Dot(delta,axis))>=Span(this,axis)+Span(other,axis);
                return !(Separate(right)||Separate(forward)||Separate(other.right)||Separate(other.forward));
            }
        }

        internal static GridCell Cell(PlanetState p,GlobeDirection direction)
        {
            var point=PlanetGeography.SurfacePoint(p,direction);
            var cell=HexGrid.FromWorld(point.X,point.Y);
            return new GridCell((cell.X+p.Width)%p.Width,Math.Max(0,Math.Min(p.Height-1,cell.Y)));
        }
    }
}
