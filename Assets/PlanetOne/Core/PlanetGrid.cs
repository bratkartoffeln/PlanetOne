using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    // Periodic odd-row atlas. At each chart end the two sides of the last row
    // fold onto each other. Every cell retains its six directed edges.
    public static class PlanetGrid
    {
        public const int BuildRadius = 5;

        public static GridCell Dimensions(PlanetKind kind, bool moon)
        {
            double radius = moon ? .28 : PlanetEnvironment.RadiusEarths(kind);
            int width = 2 * (int)Math.Round(16 + 8 * Math.Log(1 + radius, 2));
            return new GridCell(width, 2 * (int)Math.Round(width / (4 * HexGrid.RowHeight)));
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
        {
            if(row>=0 && row<=p.Height-1)return;
            int edge=row<0?0:p.Height-1;
            double col=wx-(edge&1)*.5;
            double rim=(2.0/3)*(1-Math.Abs(col-Math.Round(col)));
            double outside=Math.Abs(row-edge)-rim;
            if(outside<=0)return;
            wx=p.Width-1+(edge&1)-wx;
            row+=row<0?2*outside:-2*outside;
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

        private static SimPoint EdgeHalf(int width, int height, GridCell from, GridCell to, double t)
        {
            var start = HexGrid.ToWorld(from.X, from.Y);
            for (int d=0; d<6; d++)
            {
                if (!Neighbor(width,height,from.X,from.Y,d).Equals(to)) continue;
                var raw = HexGrid.Neighbor(from.X,from.Y,d);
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
