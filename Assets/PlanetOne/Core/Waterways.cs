using System;

namespace PlanetOne.Core
{
    public static class Waterways
    {
        public const int Lake = 4;
        public const int River = 5;
        public static bool IsWater(int terrain) { return terrain==Lake || terrain==River; }
        public static bool WetWorld(PlanetKind kind) { return kind==PlanetKind.Temperate || kind==PlanetKind.Ocean; }

        // Grow the channel through adjacent hexes. Joining a chain of isolated noise minima
        // does not guarantee a usable shipping lane on a coarse colony map.
        internal static void Generate(PlanetState p,int seed)
        {
            if(p.Kind!=PlanetKind.Temperate)return;
            if(p.SolarCatalogueId==399)
            {
                // Approximate large rivers on the coarse colony grid. Preserve the mapped coastlines.
                RiverOnEarth(p,new[]{new SimPoint(101,28),new SimPoint(105,29),new SimPoint(111,30),new SimPoint(117,31),new SimPoint(122,31)});
                RiverOnEarth(p,new[]{new SimPoint(-74,-5),new SimPoint(-66,-4),new SimPoint(-58,-3),new SimPoint(-50,-1)});
                return;
            }
            var random=new Random(unchecked(seed*397+p.Id));
            int first=p.Width/2,second=p.Width*4/5;
            int y1=p.Height/2+random.Next(-1,2),y2=p.Height*2/3+random.Next(-2,3);
            double phase=random.NextDouble()*2*Math.PI;
            var stream=new GridCell(6+random.Next(4),12+random.Next(2));
            void Reach(int x,int y)
            {
                while(stream.X!=x || stream.Y!=y)
                {
                    int best=int.MaxValue;var next=stream;
                    for(int d=0;d<6;d++)
                    {
                        var n=PlanetGrid.Neighbor(p,stream.X,stream.Y,d);
                        int distance=HexGrid.Steps(n.X,n.Y,x,y);
                        if(distance<best){best=distance;next=n;}
                    }
                    stream=next;
                    p.Terrain[stream.Y*p.Width+stream.X]=River;
                }
            }
            int source=stream.X,sourceY=stream.Y;
            p.Terrain[sourceY*p.Width+source]=River;
            for(int x=source+1;x<=second;x++)
            {
                double t=x<=first?(x-source)/(double)(first-source):(x-first)/(double)(second-first);
                double baseline=x<=first?sourceY+(y1-sourceY)*t:y1+(y2-y1)*t;
                double meander=1.65*Math.Sin(Math.PI*t)*Math.Sin(5*t+phase);
                int y=(int)Math.Round(baseline+meander);
                Reach(x,x<=16?Math.Max(12,y):y);
            }
            void Basin(int cx,int cy,double rx,double ry)
            {
                for(int y=cy-(int)ry-1;y<=cy+ry+1;y++)
                    for(int x=cx-(int)rx-1;x<=cx+rx+1;x++)
                    {
                        if(x<0 || y<0 || x>=p.Width || y>=p.Height)continue;
                        double dx=(x-cx+((y&1)-(cy&1))*.5)/rx,dy=(y-cy)/ry;
                        double edge=1+.14*Math.Sin(3*Math.Atan2(dy,dx)+phase);
                        if(dx*dx+dy*dy<edge)p.Terrain[y*p.Width+x]=Lake;
                    }
            }
            Basin(first,y1,3.8,2.4);Basin(second,y2,5.1,3.2);
        }

        private static void RiverOnEarth(PlanetState p,SimPoint[] course)
        {
            for(int leg=0;leg<course.Length-1;leg++)
            {
                var a=course[leg];var b=course[leg+1];
                for(int sample=0;sample<=4;sample++)
                {
                    double t=sample*.25,lon=(a.X+(b.X-a.X)*t)*Math.PI/180,lat=(a.Y+(b.Y-a.Y)*t)*Math.PI/180;
                    var site=new GlobeDirection(Math.Cos(lat)*Math.Sin(lon),Math.Sin(lat),Math.Cos(lat)*Math.Cos(lon));
                    double nearest=double.MaxValue;int cell=0;
                    for(int y=0;y<p.Height;y++)for(int x=0;x<p.Width;x++)
                    {
                        double d=site.SquaredDistance(PlanetGeography.Direction(p,x+.5*(y&1),y));
                        if(d<nearest){nearest=d;cell=y*p.Width+x;}
                    }
                    if(p.Terrain[cell]!=Lake && cell!=6*p.Width+8 && cell!=5*p.Width+10)p.Terrain[cell]=River;
                }
            }
        }

        public static int ShoreDirection(PlanetState p,int x,int y)
        {
            for(int d=0;d<6;d++)
            {
                var cell=PlanetGrid.Neighbor(p,x,y,d);
                if(IsWater(p.Terrain[cell.Y*p.Width+cell.X]))return d;
            }
            return -1;
        }

        public static int BridgeAxis(PlanetState p,int x,int y)
        {
            if(p.Terrain[y*p.Width+x]!=River)return -1;
            for(int d=0;d<3;d++)
            {
                var a=PlanetGrid.Neighbor(p,x,y,d);
                var b=PlanetGrid.Neighbor(p,x,y,d+3);
                if(!PlanetEnvironment.BlocksGround(p.Terrain[a.Y*p.Width+a.X]) &&
                    !PlanetEnvironment.BlocksGround(p.Terrain[b.Y*p.Width+b.X]))return d;
            }
            return -1;
        }

        public static bool OpenBridge(BuildingState b)
        {return b!=null && b.Kind==BuildingKind.Bridge && b.Built && !b.Destroyed && !b.Deconstructing;}
    }
}
