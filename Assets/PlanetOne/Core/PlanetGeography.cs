using System;

namespace PlanetOne.Core
{
    // A unit direction identifies a place independent of the two hemisphere charts.
    public readonly struct GlobeDirection
    {
        public readonly double X,Y,Z;
        public GlobeDirection(double x,double y,double z){X=x;Y=y;Z=z;}
        public double SquaredDistance(GlobeDirection other)
        {
            double x=X-other.X,y=Y-other.Y,z=Z-other.Z;
            return x*x+y*y+z*z;
        }
    }

    public sealed class PlanetGeography
    {
        private readonly PlanetKind kind;
        private readonly double phase;
        private readonly bool earth;
        private readonly GlobeDirection[] basins;
        private readonly GlobeDirection landing;
        private readonly double clearingRadius;
        private readonly Island[] islands;

        public PlanetGeography(PlanetState p,int seed)
        {
            kind=p.Kind;
            earth=p.SolarCatalogueId==399;
            if(kind==PlanetKind.Cratered || kind==PlanetKind.Volcanic || kind==PlanetKind.Hothouse)
            {
                var rng=new Random(p.SolarCatalogueId==0?p.Id:p.SolarCatalogueId);
                basins=new GlobeDirection[kind==PlanetKind.Cratered?36:14];
                for(int i=0;i<basins.Length;i++)
                {
                    double y=2*rng.NextDouble()-1, lon=rng.NextDouble()*2*Math.PI, r=Math.Sqrt(1-y*y);
                    basins[i]=new GlobeDirection(r*Math.Sin(lon),y,r*Math.Cos(lon));
                }
            }
            phase=(unchecked((uint)seed*1664525u+(uint)p.Id*1013904223u)%65521)*.00031;
            landing=Direction(p,8,6);
            clearingRadius=Math.Min(1.7,49.0/p.Width);
            if(kind==PlanetKind.Ocean)
            {
                islands=new[]{new Island(p,8,6,8.8,7.3),new Island(p,p.Width*.46,p.Height*.54,3.7,3.1),
                    new Island(p,p.Width*.72,p.Height*.29,4.4,2.4),new Island(p,p.Width*.82,p.Height*.46,2.4,2.9),
                    new Island(p,p.Width*.62,p.Height*.77,4.1,3),new Island(p,p.Width*.27,p.Height*.78,3.6,2.2),
                    new Island(p,0,p.Height*.56,3,2.5)};
            }
        }

        // The odd-row chart wraps in x. Its zigzag end edges meet their reflected partners at the equator.
        public static GlobeDirection Direction(PlanetState p,double wx,double row)
        {
            PlanetGrid.FoldSurfaceSample(p,ref wx,ref row);
            double t=(row+.5)/p.Height;
            double top=((p.Height-1)&1)*.5-.5;
            double origin=-.5+(top+.5)*Clamp01(t),b=2*t-1;
            if(row<0 || row>p.Height-1)
            {
                int edge=row>0?p.Height-1:0;
                double col=wx-(edge&1)*.5;
                double halfRow=(2.0/3)*(1-Math.Abs(col-Math.Round(col)));
                double cap=Clamp01(Math.Abs(row-edge)/halfRow);
                double mid=(edge+.5)/p.Height;
                origin=Lerp(Lerp(-.5,top,mid),row>0?top:-.5,cap);
                b=Lerp(2*mid-1,row>0?1:-1,cap);
            }
            double wrap=(wx-origin)/p.Width,strip=4*(wrap-Math.Floor(wrap));
            double side=strip<2?1:-1,a=strip<2?strip-1:3-strip;
            double r,angle;
            if(Math.Abs(a)>Math.Abs(b)){r=a;angle=Math.PI*.25*b/a;}
            else if(b!=0){r=b;angle=Math.PI*.5-Math.PI*.25*a/b;}
            else return new GlobeDirection(0,side,0);
            double blend=Smooth((Math.Abs(r)-.38)/.52);
            double u=Lerp(a*Math.Sqrt(1-b*b*.5),r*Math.Cos(angle),blend);
            double v=Lerp(b*Math.Sqrt(1-a*a*.5),r*Math.Sin(angle),blend);
            double radius=Math.Sqrt(u*u+v*v);
            double arc=1.2*Math.Asin(radius/Math.Sqrt(2))+.8*Math.Atan(radius);
            double lift=Math.Sin(arc)/radius;
            return new GlobeDirection(-v*lift,side*Math.Cos(arc),u*lift);
        }

        // Invert the continuous hemisphere projection, independently of chart cuts.
        // Work in one octant where the square-to-disc map is smooth; reflect back
        // afterwards. This gives routes and survey cells the same spherical address.
        public static SimPoint SurfacePoint(PlanetState p,GlobeDirection n)
        {
            double theta=Math.Acos(Math.Min(1,Math.Abs(n.Y)));
            double r=Math.Min(1,theta/1.5);
            for(int i=0;i<4;i++)
            {
                double arc=1.2*Math.Asin(r/Math.Sqrt(2))+.8*Math.Atan(r);
                r=Clamp01(r-(arc-theta)/(1.2/Math.Sqrt(2-r*r)+.8/(1+r*r)));
            }
            double length=Math.Sqrt(n.X*n.X+n.Z*n.Z);
            double u=length>1e-12?r*n.Z/length:0,v=length>1e-12?-r*n.X/length:0;
            bool swapped=Math.Abs(u)<Math.Abs(v);
            double tx=Math.Max(Math.Abs(u),Math.Abs(v)),ty=Math.Min(Math.Abs(u),Math.Abs(v));
            double big=r,small=r*(4/Math.PI)*Math.Atan2(ty,tx);
            SimPoint Octant(double a,double b)
            {
                double blend=Smooth((a-.38)/.52),angle=a>1e-12?Math.PI*.25*b/a:0;
                return new SimPoint(Lerp(a*Math.Sqrt(Math.Max(0,1-b*b*.5)),a*Math.Cos(angle),blend),
                    Lerp(b*Math.Sqrt(Math.Max(0,1-a*a*.5)),a*Math.Sin(angle),blend));
            }
            const double h=1e-5;
            for(int i=0;i<5;i++)
            {
                var value=Octant(big,small);double dx=tx-value.X,dy=ty-value.Y;
                if(Math.Abs(dx)+Math.Abs(dy)<1e-10)break;
                var x=Octant(big+h,small);var y=Octant(big,small+h);
                double xx=(x.X-value.X)/h,xy=(x.Y-value.Y)/h,yx=(y.X-value.X)/h,yy=(y.Y-value.Y)/h;
                double det=xx*yy-xy*yx;
                big=Clamp01(big+(dx*yy-dy*yx)/det);
                small=Clamp01(small+(dy*xx-dx*xy)/det);
            }
            double a0=Math.Sign(u)*(swapped?small:big),b0=Math.Sign(v)*(swapped?big:small);
            double t=(b0+1)*.5,row=t*p.Height-.5;
            double origin=-.5+((p.Height-1)&1)*.5*t;
            double wx=origin+p.Width*.25*(n.Y>=0?1+a0:3-a0);
            if(row<0 || row>p.Height-1)
            {
                int edge=row<0?0:p.Height-1;
                double col=wx-(edge&1)*.5;
                row=edge+(row-edge)*(4.0/3)*(1-Math.Abs(col-Math.Round(col)));
            }
            return PlanetGrid.CanonicalPoint(p.Width,p.Height,new SimPoint(wx,row*HexGrid.RowHeight));
        }

        private static double Clamp01(double v){return Math.Max(0,Math.Min(1,v));}
        private static double Smooth(double v){v=Clamp01(v);return v*v*(3-2*v);}
        private static double Lerp(double a,double b,double t){return a+(b-a)*t;}

        // Smooth value noise sampled in the embedding space, so neither longitude nor a chart edge restarts it.
        private static double Lattice(int x,int y,int z)
        {
            unchecked
            {
                uint h=(uint)x*0x85ebca6bu^(uint)y*0xc2b2ae35u^(uint)z*0x9e3779b9u;
                h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;h^=h>>16;
                return (h&0xffffffu)/16777215.0;
            }
        }

        private double Noise(GlobeDirection n,double scale,double offset)
        {
            double x=n.X*scale+phase+offset,y=n.Y*scale-phase*.71,z=n.Z*scale+offset*.53;
            int ix=(int)Math.Floor(x),iy=(int)Math.Floor(y),iz=(int)Math.Floor(z);
            double u=Smooth(x-ix),v=Smooth(y-iy),w=Smooth(z-iz);
            double Row(int yy,int zz)=>Lerp(Lattice(ix,yy,zz),Lattice(ix+1,yy,zz),u);
            return Lerp(Lerp(Row(iy,iz),Row(iy+1,iz),v),Lerp(Row(iy,iz+1),Row(iy+1,iz+1),v),w);
        }

        private readonly struct Island
        {
            private readonly GlobeDirection center,east;
            private readonly double along,across;
            public Island(PlanetState p,double x,double y,double width,double height)
            {
                center=Direction(p,x,y);
                var e=Direction(p,x+.1,y);
                double dx=e.X-center.X,dy=e.Y-center.Y,dz=e.Z-center.Z;
                double step=Math.Sqrt(dx*dx+dy*dy+dz*dz);
                east=new GlobeDirection(dx/step,dy/step,dz/step);
                double areaScale=PlanetGrid.AtlasAreaScale(p);
                along=1/(Math.Pow(step*10*width,2)*areaScale);
                across=1/(center.SquaredDistance(Direction(p,x,y+.1))*100*height*height*areaScale);
            }
            public double Level(GlobeDirection n)
            {
                double eastward=(n.X-center.X)*east.X+(n.Y-center.Y)*east.Y+(n.Z-center.Z)*east.Z;
                return 1-center.SquaredDistance(n)*across-eastward*eastward*(along-across);
            }
        }

        private double Belt(GlobeDirection n)
        {
            return Math.Sin(6*n.X+3*n.Z+phase+1.1*Math.Sin(3*n.Y-2*n.Z))+.54*Math.Sin(8*n.Y-5*n.Z+phase);
        }
        private double Wilderness(GlobeDirection n)
        {
            return Smooth((Math.Sqrt(n.SquaredDistance(landing))-clearingRadius)/.28);
        }

        private double BasinRelief(GlobeDirection n)
        {
            double relief=0;
            for(int i=0;i<basins.Length;i++)
            {
                double radius=.07+.038*(i%6),distance=n.SquaredDistance(basins[i])/(radius*radius);
                if(distance>2.25)continue;
                double r=Math.Sqrt(distance);
                if(kind==PlanetKind.Cratered)
                    relief+=.8*(1-Smooth(Math.Abs(r-.84)/.48))-.84*(1-Smooth(r/.78));
                else
                    relief+=(kind==PlanetKind.Hothouse?1.8:2.5)*(1-Smooth(r/1.5))-.98*(1-Smooth(r/.32));
            }
            return relief;
        }

        public double Elevation(GlobeDirection n)
        {
            if(PlanetEnvironment.Airborne(kind))return 3;
            if(kind==PlanetKind.Ocean)
            {
                double shore=-4;
                foreach(var island in islands)shore=Math.Max(shore,island.Level(n));
                // Broad headlands and smaller inlets cut into the same shoreline on both charts.
                double coastalShape=.85*(Noise(n,6,8)-.5)+.24*(Noise(n,14,19)-.5);
                return Math.Max(-1.6,(shore+coastalShape)*1.65);
            }
            double broad=Noise(n,2.1,3),detail=Noise(n,9,13);
            if(earth)
            {
                double continent=EarthCoasts.Coverage(n)-.48;
                double ridges=1/(1+85*Math.Pow(Noise(n,5.6,23)-.5,2));
                return continent*2.8+.65*(broad-.5)+.22*detail+
                    Smooth(continent*2)*(.72*ridges*Smooth((broad-.4)*3)+.19*(Noise(n,38,7)-.5));
            }
            if(basins!=null)return .43+.60*broad+.13*detail+BasinRelief(n);
            if(kind==PlanetKind.FracturedIce)
            {
                double crack=1-Smooth(Math.Abs(Belt(n)+.30*(detail-.5))/.18);
                return .56+.72*broad+.17*detail-1.10*crack;
            }
            if(kind==PlanetKind.HazyMoon)
                return .45+.62*broad+.24*Math.Sin(22*n.X+8*n.Z+3*broad)+.08*detail;
            if(kind==PlanetKind.Desert || kind==PlanetKind.ColdDesert)
            {
                double belt=Belt(n);
                double dunes=.5+.5*Math.Sin(n.X*18+n.Y*8+3*broad);
                double canyon=(1-Smooth((Math.Abs(belt)-.08)/.40))*Wilderness(n);
                return .32+.72*broad+.28*dunes+.12*detail-1.55*canyon;
            }
            double height=kind==PlanetKind.Temperate?1.12:kind==PlanetKind.Ice?1.65:1.9;
            double fold=Noise(n,2.7,23)-.50;
            double ridge=1/(1+48*fold*fold);
            double highlands=Smooth((broad-.25)/.57);
            return .06+1.18*broad+height*ridge*(.16+.84*highlands)+.16*detail+
                (.08+.15*highlands)*(Noise(n,36,13)-.5);
        }

        public double Moisture(GlobeDirection n)
        {
            double latitude=Math.Abs(n.Y);
            double desertBelt=Math.Exp(-Math.Pow((latitude-.45)/.15,2));
            return Clamp01(.37+.62*Noise(n,4.4,5)-.49*desertBelt+.12*(1-latitude));
        }

        public double Woodland(GlobeDirection n)
        {
            double warmth=1-Smooth((Math.Abs(n.Y)-.79)/.16);
            return warmth*Smooth((Moisture(n)-.19)/.55)*(.48+.52*Noise(n,10,14))*Wilderness(n);
        }

        public int Terrain(GlobeDirection n)
        {
            if(kind==PlanetKind.Ocean)return Elevation(n)<=0?4:0;
            if(PlanetEnvironment.Airborne(kind))return 0;
            if(earth && Elevation(n)<=0)return Waterways.Lake;
            if(basins!=null)return Math.Abs(BasinRelief(n))*Wilderness(n)>.53?1:0;
            if(kind==PlanetKind.FracturedIce)return Math.Abs(Belt(n))<.10*Wilderness(n)?1:0;
            if(kind==PlanetKind.Temperate)return Woodland(n)>.59?PlanetEnvironment.Woodland:0;
            double wild=Wilderness(n);
            if(wild<=0)return 0;
            double belt=Belt(n);
            bool blocked=kind==PlanetKind.Desert || kind==PlanetKind.ColdDesert?Math.Abs(belt)<.095*wild:
                belt*wild>(kind==PlanetKind.Ice?1.16:1.02);
            return blocked?1:0;
        }
    }
}
