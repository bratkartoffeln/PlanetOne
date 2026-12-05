using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    // Dual of an icosahedral triangular lattice projected onto the unit sphere.
    // Shared face edges use the same vertex IDs, including the twelve five-way vertices.
    public sealed class GeodesicGrid
    {
        private static readonly Dictionary<int,GeodesicGrid> catalogue = new Dictionary<int,GeodesicGrid>();
        private static readonly GlobeDirection[] vertices = MakeVertices();
        private static readonly int[] triangles = {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        private readonly GlobeDirection[] centers;
        private readonly int[,,] ids;
        private readonly int[,] neighbours;
        private readonly int[] degrees;
        private readonly GlobeDirection[] normals=new GlobeDirection[20];
        private readonly GlobeDirection[] edgesB=new GlobeDirection[20], edgesC=new GlobeDirection[20];
        public int Frequency {get;}
        public int Count => centers.Length;
        public GlobeDirection Center(int id) => centers[id];
        public int Degree(int id) => degrees[id];
        public int Neighbor(int id,int direction) => neighbours[id,direction];
        public static GlobeDirection Corner(int face,int corner) => vertices[triangles[face*3+corner]];

        private readonly Dictionary<(int,int),int[]> atlasMaps=new Dictionary<(int,int),int[]>();
        internal int[] AtlasMap(PlanetState p)
        {
            var size=(p.Width,p.Height);
            lock(atlasMaps)
            {
                if(atlasMaps.TryGetValue(size,out var map))return map;
                map=new int[p.Width*p.Height];
                for(int i=0;i<map.Length;i++)
                {
                    int row=i/p.Width;
                    map[i]=Nearest(PlanetGeography.Direction(p,i%p.Width+(row&1)*.5,row));
                }
                atlasMaps.Add(size,map);return map;
            }
        }

        private readonly Dictionary<(int,int),int[][]> surveyMaps=new Dictionary<(int,int),int[][]>();
        internal int[][] SurveyMap(PlanetState p)
        {
            var size=(p.Width,p.Height);
            lock(surveyMaps)
            {
                if(surveyMaps.TryGetValue(size,out var map))return map;
                var lists=new List<int>[p.Width*p.Height];
                for(int id=0;id<Count;id++)
                {
                    var c=SurfaceSite.Cell(p,Center(id));int index=c.Y*p.Width+c.X;
                    if(lists[index]==null)lists[index]=new List<int>(2);
                    lists[index].Add(id);
                }
                map=new int[lists.Length][];
                for(int i=0;i<map.Length;i++)map[i]=lists[i]?.ToArray()??Array.Empty<int>();
                surveyMaps.Add(size,map);return map;
            }
        }

        public static GeodesicGrid For(PlanetState p)
        {
            int frequency=Math.Max(1,(int)Math.Round(Math.Sqrt((p.Width*(double)p.Height-2)/10)));
            lock(catalogue)
            {
                if(!catalogue.TryGetValue(frequency,out var grid))
                    catalogue.Add(frequency,grid=new GeodesicGrid(frequency));
                return grid;
            }
        }

        private static GlobeDirection[] MakeVertices()
        {
            double t=(1+Math.Sqrt(5))/2;
            return new[]{Unit(-1,t,0),Unit(1,t,0),Unit(-1,-t,0),Unit(1,-t,0),
                Unit(0,-1,t),Unit(0,1,t),Unit(0,-1,-t),Unit(0,1,-t),
                Unit(t,0,-1),Unit(t,0,1),Unit(-t,0,-1),Unit(-t,0,1)};
        }

        internal static GlobeDirection Unit(double x,double y,double z)
        {
            double length=Math.Sqrt(x*x+y*y+z*z);
            return new GlobeDirection(x/length,y/length,z/length);
        }
        internal static double Dot(GlobeDirection a,GlobeDirection b) => a.X*b.X+a.Y*b.Y+a.Z*b.Z;
        private static GlobeDirection Minus(GlobeDirection a,GlobeDirection b) =>
            new GlobeDirection(a.X-b.X,a.Y-b.Y,a.Z-b.Z);

        private GeodesicGrid(int f)
        {
            Frequency=f;
            centers=new GlobeDirection[10*f*f+2];
            degrees=new int[Count];neighbours=new int[Count,6];ids=new int[20,f+1,f+1];
            // Only boundary points need inter-face deduplication. Use exact integer edge weights.
            var boundary=new Dictionary<(int,int,int),int>();
            int count=0;
            for(int face=0;face<20;face++)
            {
                int va=triangles[face*3],vb=triangles[face*3+1],vc=triangles[face*3+2];
                var a=vertices[va];var b=vertices[vb];var c=vertices[vc];
                normals[face]=Unit(a.X+b.X+c.X,a.Y+b.Y+c.Y,a.Z+b.Z+c.Z);
                edgesB[face]=Minus(b,a);edgesC[face]=Minus(c,a);
                for(int i=0;i<=f;i++)for(int j=0;j<=f-i;j++)
                {
                    int k=f-i-j,id;
                    if(i==0 || j==0 || k==0)
                    {
                        int first=i==0?va:j==0?va:vb,second=i==0?vc:j==0?vb:vc;
                        int weight=i==0?j:j==0?i:j;
                        if(weight==0)second=first;
                        if(weight==f){first=second;weight=0;}
                        var key=first<=second?(first,second,weight):(second,first,f-weight);
                        if(!boundary.TryGetValue(key,out id))boundary.Add(key,id=count++);
                    }
                    else id=count++;
                    ids[face,i,j]=id;
                    centers[id]=Unit(k*a.X+i*b.X+j*c.X,k*a.Y+i*b.Y+j*c.Y,k*a.Z+i*b.Z+j*c.Z);
                }
                for(int i=0;i<f;i++)for(int j=0;j<f-i;j++)
                {
                    int u=ids[face,i,j],v=ids[face,i+1,j],w=ids[face,i,j+1];
                    Link(u,v);Link(u,w);Link(v,w);
                }
            }
        }

        private void Link(int a,int b)
        {
            for(int n=0;n<degrees[a];n++)if(neighbours[a,n]==b)return;
            neighbours[a,degrees[a]++]=b;neighbours[b,degrees[b]++]=a;
        }

        public int Nearest(GlobeDirection direction)
        {
            int face=0;double best=Dot(direction,normals[0]);
            for(int n=1;n<20;n++)
            {
                double d=Dot(direction,normals[n]);
                if(d>best){face=n;best=d;}
            }
            var a=Corner(face,0);var b=edgesB[face];var c=edgesC[face];
            double scale=Dot(normals[face],a)/best;
            var delta=new GlobeDirection(direction.X*scale-a.X,direction.Y*scale-a.Y,direction.Z*scale-a.Z);
            double u=Dot(delta,b),v=Dot(delta,c),factor=Frequency/(.75*Dot(b,b));
            int i=(int)Math.Floor((u-v*.5)*factor),j=(int)Math.Floor((v-u*.5)*factor);
            best=double.MaxValue;int cell=0;
            for(int x=Math.Max(0,i-1);x<=Math.Min(Frequency,i+2);x++)
            for(int y=Math.Max(0,j-1);y<=Math.Min(Frequency-x,j+2);y++)
            {
                int id=ids[face,x,y];double dist=direction.SquaredDistance(centers[id]);
                if(dist<best){best=dist;cell=id;}
            }
            return cell;
        }
    }
}
