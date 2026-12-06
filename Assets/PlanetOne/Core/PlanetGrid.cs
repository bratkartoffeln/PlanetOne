using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    // Periodic odd-row atlas. At each chart end the two sides of the last row
    // fold onto each other. Every cell retains its six directed edges.
    public static class PlanetGrid
    {
        public const int BuildRadius = 5;
        public const int MaximumDimension = 1024;

        public static GridCell Dimensions(PlanetKind kind, bool moon)
        {
            double radius = moon ? .28 : PlanetEnvironment.RadiusEarths(kind);
            return Dimensions(radius);
        }

        public static GridCell Dimensions(PlanetState p)
        {return p.Solar==null?Dimensions(p.Kind,p.ParentId>=0):Dimensions(PlanetEnvironment.RadiusEarths(p));}

        private static readonly Dictionary<double,GridCell> sizes=new Dictionary<double,GridCell>();
        private static GridCell Dimensions(double radius)
        {
            lock(sizes)
            {
                if(sizes.TryGetValue(radius,out var value))return value;
                var old=PreviousDimensions(radius);
                int area=5*old.X*old.Y;
                // Keep both chart edges even and choose the factor pair nearest
                // the previous aspect ratio. This gives five times the exact area.
                double target=Math.Sqrt(area*(double)old.Y/old.X),best=double.MaxValue;
                value=new GridCell(old.X,5*old.Y);
                for(int rows=2;rows*rows<=area;rows+=2)
                    if(area%(2*rows)==0 && Math.Abs(rows-target)<best)
                    {best=Math.Abs(rows-target);value=new GridCell(area/rows,rows);}
                sizes.Add(radius,value);return value;
            }
        }

        private static GridCell PreviousDimensions(double radius)
        {
            int width = 2 * (int)Math.Round(16 + 8 * Math.Log(1 + radius, 2));
            int height = 2 * (int)Math.Round(width / (4 * HexGrid.RowHeight));
            int cols = 2 * (int)Math.Round(width * Math.Sqrt(3) / 2);
            int rows = 2 * (int)Math.Round(3.0 * width * height / (2 * cols));
            // The previous atlas is approximately sqrt(3):1. Transposing it and
            // tripling the shorter side preserves that aspect and triples area exactly.
            return new GridCell(3 * rows, cols);
        }

        internal static double AtlasAreaScale(PlanetState p)
        {
            var old=PreviousDimensions(p.Solar!=null?PlanetEnvironment.RadiusEarths(p):
                p.ParentId>=0?.28:PlanetEnvironment.RadiusEarths(p.Kind));
            if(p.Width*p.Height==5*old.X*old.Y)return 15;
            return p.Width==old.X && p.Height==old.Y?3:1;
        }

        public static double SurfaceRadius(PlanetState p)=>NavigationRadius(p)*Math.Sqrt(5);

        internal static double NavigationRadius(PlanetState p)
        {
            // Expand physical terrain area while preserving the address of every saved terrain sample.
            var old=PreviousDimensions(p.Solar!=null?PlanetEnvironment.RadiusEarths(p):
                p.ParentId>=0?.28:PlanetEnvironment.RadiusEarths(p.Kind));
            int area=p.Width*p.Height,previousArea=old.X*old.Y;
            return area==5*previousArea?old.Y*Math.Sqrt(15)*.25:
                p.Width==old.X && p.Height==old.Y?old.Y*Math.Sqrt(3)*.25:p.Width*.25;
        }

        public static GridCell Neighbor(int width, int height, int x, int y, int direction)
        {
            var n = HexGrid.Neighbor(x, y, direction);
            if (n.Y < 0 || n.Y >= height) return new GridCell(width - 1 - x, y);
            return new GridCell((n.X + width) % width, n.Y);
        }

        public static GridCell Neighbor(PlanetState p, int x, int y, int direction)
        { return Neighbor(p.Width, p.Height, x, y, direction); }

        // A sample slightly outside the zigzag rim (e.g. wheels, piers or normals)
        // lies on the opposite chart. Continue through the shared physical edge.
        public static void FoldSurfaceSample(PlanetState p,ref double wx,ref double row)
        { FoldSurfaceSample(p.Width,p.Height,ref wx,ref row); }

        private static void FoldSurfaceSample(int width,int height,ref double wx,ref double row)
        {
            if(row>=0 && row<=height-1)return;
            int edge=row<0?0:height-1;
            double rim=RimDepth(wx,edge);
            double outside=Math.Abs(row-edge)-rim;
            if(outside<=0)return;
            wx=width-1+(edge&1)-wx;
            row+=row<0?2*outside:-2*outside;
        }

        private static double RimDepth(double x,int row)
        {
            double col=x-(row&1)*.5;
            return (2.0/3)*(1-Math.Abs(col-Math.Round(col)));
        }

        // A short displacement can straddle two remote coordinates in the atlas.
        // Unfold against the actual zigzag boundary before interpolating or taking a tangent.
        public static SimPoint SurfaceImage(int width,int height,SimPoint from,SimPoint to,out bool reflected)
        {
            reflected=false;
            if(width<=0 || height<=0)return to;
            double dx=NearestLongitude(to.X-from.X,width),dy=to.Y-from.Y;
            var result=new SimPoint(from.X+dx,to.Y);
            double best=dx*dx+dy*dy;
            for(int side=0;side<2;side++)
            {
                int row=side==0?0:height-1;
                double rim=(row+(side==0?-1:1)*RimDepth(to.X,row))*HexGrid.RowHeight;
                double z=2*rim-to.Y;
                if((z-from.Y)*(z-from.Y)>=best)continue;
                dx=NearestLongitude(width-1+(row&1)-to.X-from.X,width);
                double squared=dx*dx+(z-from.Y)*(z-from.Y);
                if(squared>=best)continue;
                best=squared;result=new SimPoint(from.X+dx,z);reflected=true;
            }
            return result;
        }

        public static SimPoint SurfaceLerp(PlanetState p,SimPoint from,SimPoint to,double t)
        { return SurfaceLerp(p.Width,p.Height,from,to,t); }

        internal static SimPoint SurfaceLerp(int width,int height,SimPoint from,SimPoint to,double t)
        {
            if(t<=0)return from;
            if(t>=1)return to;
            var end=SurfaceImage(width,height,from,to,out bool reflected);
            double x=from.X+(end.X-from.X)*t,z=from.Y+(end.Y-from.Y)*t;
            if(!reflected && Math.Abs(end.X-to.X)<1e-8)return new SimPoint(x,z);
            return CanonicalPoint(width,height,new SimPoint(x,z));
        }

        public static SimPoint CanonicalPoint(int width,int height,SimPoint point)
        {
            double x=point.X,row=point.Y/HexGrid.RowHeight;
            FoldSurfaceSample(width,height,ref x,ref row);
            var cell=HexGrid.FromWorld(x,row*HexGrid.RowHeight);
            x+=((cell.X%width+width)%width-cell.X);
            return new SimPoint(x,row*HexGrid.RowHeight);
        }

        public static bool IsCut(GridCell a, GridCell b)
        { return HexGrid.Steps(a.X, a.Y, b.X, b.Y) > 1; }

        public static bool HasCut(List<GridCell> path)
        {
            if (path != null) for (int i = 1; i < path.Count; i++)
                if (IsCut(path[i-1], path[i])) return true;
            return false;
        }

        public static SimPoint EdgePosition(int width, int height, GridCell a, GridCell b, double t)
        {
            var start = HexGrid.ToWorld(a.X, a.Y);
            var end = HexGrid.ToWorld(b.X, b.Y);
            if (IsCut(a,b) && width > 0)
            {
                if (t >= .5) return EdgeHalf(width, height, b, a, 1-t);
                return EdgeHalf(width, height, a, b, t);
            }
            return new SimPoint(start.X + (end.X-start.X)*t, start.Y + (end.Y-start.Y)*t);
        }

        internal static SimPoint EdgeHalf(int width, int height, GridCell from, GridCell to, double t,bool pairedEdge=true)
        {
            var start = HexGrid.ToWorld(from.X, from.Y);
            // Prefer a longitude crossing at a corner. The two folded directions
            // otherwise lead to the same cell but meet at different physical points.
            for (int d=0; d<6; d++)
            {
                if (!Neighbor(width,height,from.X,from.Y,d).Equals(to)) continue;
                var raw = HexGrid.Neighbor(from.X,from.Y,d);
                if(pairedEdge && (raw.Y<0 || raw.Y>=height))
                {
                    if(from.Y==to.Y && Math.Abs(from.X-to.X)==width-1)continue;
                    int paired=raw.Y<0?(from.X<to.X?4:5):(from.X<to.X?1:2);
                    if(d!=paired)continue;
                }
                var end = HexGrid.ToWorld(raw.X,raw.Y);
                t = Math.Min(.49999, t);
                return new SimPoint(start.X+(end.X-start.X)*t,start.Y+(end.Y-start.Y)*t);
            }
            return start;
        }

        private static double NearestLongitude(double delta, int width)
        { return delta>width*.5 ? delta-width : delta < -width*.5 ? delta+width : delta; }

        // Unfold the closest copy of a target into the observer's tangent chart.
        // mirrorRow is the row of the chart boundary crossed by this sight line.
        public static SimPoint Image(PlanetState p, SimPoint from, SimPoint to, out int mirrorRow)
        {
            double dx=NearestLongitude(to.X-from.X,p.Width), dy=to.Y-from.Y;
            double best=dx*dx+dy*dy;
            mirrorRow=-1;
            var result=new SimPoint(from.X+dx,to.Y);
            for(int side=0;side<2;side++)
            {
                int row=side==0?0:p.Height-1;
                double edge=(side==0?-.5:p.Height-.5)*HexGrid.RowHeight;
                double py=2*edge-to.Y;
                dy=py-from.Y;
                if(dy*dy>=best)continue;
                dx=NearestLongitude(p.Width-1+(row&1)-to.X-from.X,p.Width);
                double squared=dx*dx+dy*dy;
                if(squared>=best)continue;
                result=new SimPoint(from.X+dx,py);best=squared;mirrorRow=row;
            }
            return result;
        }

        public static double Distance(PlanetState p,double ax,double ay,double bx,double by)
        {
            var a=HexGrid.ToWorld(ax,ay);
            var b=Image(p,a,HexGrid.ToWorld(bx,by),out _);
            return Math.Sqrt((b.X-a.X)*(b.X-a.X)+(b.Y-a.Y)*(b.Y-a.Y));
        }

        public static GridCell SightCell(PlanetState p, double wx, double wz, int pole)
        {
            var c=HexGrid.FromWorld(wx,wz);
            if((c.Y<0 || c.Y>=p.Height) && pole>=0)
            {
                double edge=(pole==0?-.5:p.Height-.5)*HexGrid.RowHeight;
                c=HexGrid.FromWorld(p.Width-1+(pole&1)-wx,2*edge-wz);
                c.Y=Math.Max(0,Math.Min(p.Height-1,c.Y));
            }
            c.X=(c.X%p.Width+p.Width)%p.Width;
            return c;
        }

        public static bool MayShorten(int width,int height, GridCell from, GridCell to)
        {
            int direct = HexGrid.Steps(from.X,from.Y,to.X,to.Y);
            if (Math.Abs(from.X-to.X) > width/2) return true;
            int pole = Math.Min(from.Y+to.Y, 2*(height-1)-from.Y-to.Y);
            return pole+1 < direct && Within(width,height,from.X,from.Y,to.X,to.Y,direct-1);
        }

        public static bool Adjacent(PlanetState p, GridCell a, GridCell b)
        {
            if (HexGrid.Adjacent(a,b)) return true;
            for (int d = 0; d < 6; d++)
            {
                var n = Neighbor(p, a.X, a.Y, d);
                if (b.X == n.X && b.Y == n.Y) return true;
            }
            return false;
        }

        private static int BeltSteps(int width, int x, int y, int tx, int ty)
        {
            int dx = tx - x;
            int wrapped = dx > 0 ? tx - width : tx + width;
            return Math.Min(HexGrid.Steps(x, y, tx, ty), HexGrid.Steps(x, y, wrapped, ty));
        }

        public static bool Within(int width, int height, int x, int y, int tx, int ty, int limit)
        {
            if (BeltSteps(width, x, y, tx, ty) <= limit) return true;
            for (int side = 0; side < 2; side++)
            {
                int row = side == 0 ? 0 : height - 1;
                if (Math.Abs(y - row) + 1 + Math.Abs(ty - row) > limit) continue;
                for (int offset = -limit; offset <= limit; offset++)
                {
                    int edge = (x + offset + width) % width;
                    if (BeltSteps(width, x, y, edge, row) + 1 +
                        BeltSteps(width, width - 1 - edge, row, tx, ty) <= limit) return true;
                }
            }
            return false;
        }

        public static bool CanExpand(PlanetState p,int faction,int x,int y,SurfaceSite site)
        {
            if(site==null && !p.Buildings.Exists(b=>b.Site!=null && !b.Site.AutomaticApproach))
                return CanExpand(p.Width,p.Height,p.Buildings,p.OwnerId,faction,x,y);
            var point=SurfaceSite.Position(x,y,site);
            var normal=PlanetGeography.Direction(p,point.X,point.Y/HexGrid.RowHeight);
            var grid=site!=null && !site.AutomaticApproach?GeodesicGrid.ForPlacement(p):GeodesicGrid.For(p);
            var anchors=new HashSet<int>();
            foreach(var b in p.Buildings)
            {
                if(!b.Built || b.Deconstructing || b.Destroyed || GameSimulation.BuildingOwner(p,b)!=faction)continue;
                var origin=SurfaceSite.Position(b.X,b.Y,b.Site);
                anchors.Add(grid.Nearest(PlanetGeography.Direction(p,origin.X,origin.Y/HexGrid.RowHeight)));
            }
            var queue=new Queue<(int id,int steps)>();
            int source=grid.Nearest(normal);
            var seen=new HashSet<int>{source};queue.Enqueue((source,0));
            while(queue.Count>0)
            {
                var cell=queue.Dequeue();
                if(anchors.Contains(cell.id))return true;
                if(cell.steps==BuildRadius)continue;
                for(int d=0;d<grid.Degree(cell.id);d++)
                {
                    int next=grid.Neighbor(cell.id,d);
                    if(seen.Add(next))queue.Enqueue((next,cell.steps+1));
                }
            }
            return false;
        }

        public static bool CanExpand(int width, int height, IEnumerable<BuildingState> buildings,
            int planetOwner, int faction, int x, int y)
        {
            foreach (var b in buildings)
            {
                int owner = b.OwnerId == 0 ? planetOwner : b.OwnerId;
                if (owner == faction && b.Built && !b.Deconstructing && !b.Destroyed &&
                    Within(width, height, b.X, b.Y, x, y, BuildRadius)) return true;
            }
            return false;
        }
    }
}
