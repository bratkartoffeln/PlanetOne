using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract,Serializable]
    public sealed class GroundTrailState
    {
        [DataMember] public int From,To;
        [DataMember] public double Wear;
        [DataMember] public long LastTick;
        [DataMember(EmitDefaultValue=false)] public List<TrailStroke> Strokes;
        public double Strength(long tick)
        {return Math.Max(0,Wear-Math.Max(0,tick-LastTick)*Definitions.TickSeconds/1800.0);}
    }

    // One half of a rounded courier leg. Min and Max bound the part already driven.
    [DataContract,Serializable]
    public sealed class TrailStroke
    {
        [DataMember] public SimPoint A,Middle,B;
        [DataMember] public double Min,Max;
        [DataMember(EmitDefaultValue=false)] public long Dock;
        [DataMember(EmitDefaultValue=false)] public int Neighbor;
        [DataMember(EmitDefaultValue=false)] public bool Work;
        [DataMember(EmitDefaultValue=false)] public bool FreeCourse;
        [DataMember(EmitDefaultValue=false)] public float ApproachA,ApproachB;
        [DataMember] public double Wear;
        [DataMember] public long Tick;
        public const int MudPasses=10, AsphaltPasses=51;
        public const double TrafficWindowSeconds=300;
        [DataMember(EmitDefaultValue=false)] public int Passes;
        [DataMember(EmitDefaultValue=false)] public bool Mud;
        [DataMember(EmitDefaultValue=false)] public List<long> RecentPasses;
        public bool Asphalt=>Mud && Passes>=AsphaltPasses;
        public double Strength(long now)=>Asphalt?1:Math.Max(0,Wear-(now-Tick)*Definitions.TickSeconds/1800.0);
        public double RoadStrength(long now)=>Mud?Strength(now):0;

        internal TrailStroke Slice(SimPoint a,SimPoint middle,SimPoint b,double from,double to)
        {
            var copy=(TrailStroke)MemberwiseClone();
            copy.A=a;copy.Middle=middle;copy.B=b;copy.Min=0;copy.Max=1;
            copy.ApproachA=(float)(ApproachA+(ApproachB-ApproachA)*from);
            copy.ApproachB=(float)(ApproachA+(ApproachB-ApproachA)*to);
            if(RecentPasses!=null)copy.RecentPasses=new List<long>(RecentPasses);
            return copy;
        }

        internal void Cross(long tick)
        {
            if(Asphalt)return;
            if(Mud){Passes=Math.Min(AsphaltPasses,Passes+1);return;}
            if(RecentPasses==null)RecentPasses=new List<long>();
            long oldest=tick-(long)(TrafficWindowSeconds/Definitions.TickSeconds);
            RecentPasses.RemoveAll(t=>t<oldest);
            RecentPasses.Add(tick);Passes=RecentPasses.Count;
            if(RecentPasses.Count>=MudPasses){Mud=true;RecentPasses=null;}
        }
    }

    public sealed partial class GameSimulation
    {
        public static bool RoadAtField(PlanetState p,int x,int y,SurfaceSite site,long tick)
        {
            if(!Inside(p,x,y))return false;
            return p.Roads[y*p.Width+x] || ChangeTrailField(p,SurfaceSite.Position(x,y,site),tick,false);
        }

        // Clip the driven curve to the affected surveyed field. Neighbouring portions
        // keep their own surface and traffic history.
        private static bool ChangeTrailField(PlanetState p,SimPoint at,long tick,bool clear)
        {
            if(p.Trails.Count==0)return false;
            var grid=GeodesicGrid.ForPlacement(p);var normal=CourierCourse.Normal(p,at);
            int field=grid.Nearest(normal);
            var n=grid.Center(field);
            double radius=PlanetGrid.SurfaceRadius(p);
            double span=0;
            for(int i=0;i<grid.Degree(field);i++)span=Math.Max(span,Math.Sqrt(n.SquaredDistance(grid.Center(grid.Neighbor(field,i))))*radius);
            bool changed=false;
            foreach(var edge in p.Trails)
            {
                if(edge.Strokes==null)continue;
                for(int i=edge.Strokes.Count-1;i>=0;i--)
                {
                    var s=edge.Strokes[i];
                    if(!clear && s.RoadStrength(tick)<.012)continue;
                    double reach=span+2*(CourierCourse.Distance(p,s.A,s.Middle)+CourierCourse.Distance(p,s.Middle,s.B));
                    if(n.SquaredDistance(CourierCourse.Normal(p,s.Middle))*radius*radius>reach*reach)continue;
                    var a=PlanetGrid.SurfaceImage(p.Width,p.Height,s.Middle,s.A,out _);
                    var b=PlanetGrid.SurfaceImage(p.Width,p.Height,s.Middle,s.B,out _);
                    SimPoint Point(double t)
                    {
                        double u=1-t;
                        return PlanetGrid.CanonicalPoint(p.Width,p.Height,new SimPoint(u*(1-2*t)*a.X+4*u*t*s.Middle.X+t*(2*t-1)*b.X,
                            u*(1-2*t)*a.Y+4*u*t*s.Middle.Y+t*(2*t-1)*b.Y));
                    }
                    bool InsideField(double t)=>grid.Nearest(CourierCourse.Normal(p,Point(t)))==field;
                    int steps=Math.Max(8,(int)Math.Ceiling(reach/Math.Max(.03,span*.1)));
                    bool inside=InsideField(s.Min),hit=inside;
                    double start=s.Min,previous=start;
                    var keep=new List<(double begin,double end)>();
                    for(int j=1;j<=steps;j++)
                    {
                        double t=s.Min+(s.Max-s.Min)*j/steps;bool next=InsideField(t);
                        if(next!=inside)
                        {
                            double l=previous,h=t;
                            for(int k=0;k<12;k++){double m=(l+h)*.5;if(InsideField(m)==inside)l=m;else h=m;}
                            if(!inside)keep.Add((start,Math.Max(start,l-.00001)));
                            else start=Math.Min(s.Max,h+.00001);
                            inside=next;
                        }
                        hit|=next;previous=t;
                    }
                    if(!hit)continue;
                    if(!clear)return true;
                    if(!inside)keep.Add((start,s.Max));
                    edge.Strokes.RemoveAt(i);changed=true;
                    foreach(var part in keep)
                    {
                        if(part.end-part.begin<.00001)continue;
                        var piece=s.Slice(Point(part.begin),Point((part.begin+part.end)*.5),Point(part.end),part.begin,part.end);
                        edge.Strokes.Add(piece);
                    }
                }
            }
            return changed;
        }

        internal void RecordGroundTrail(PlanetState p,ShipmentState s,double next,double distance)
        {
            double from=s.DistanceTravelled;
            if(s.Airborne || next<=from || distance<=0 || s.Path.Count<2)return;
            int last=s.Path.Count-1;
            for(int half=(int)Math.Floor(from*2);half*.5<next && half<last*2;half++)
            {
                double begin=half*.5,end=begin+.5;
                int index=half/2;
                bool start=(begin+end)*.5<=last*.5;
                double approach=last==1?.5:.85;
                bool nearDoor=(start?begin:last-end)<approach && !(start && s.RoadEntryCentered);
                var dock=nearDoor && !UsesEdgeBerths(s)?CourierEndpoint(p,s,start):null;
                var neighbor=s.Path[start?1:last-1];
                var stroke=new TrailStroke{
                    A=CourierPathPosition(s,begin,0),Middle=CourierPathPosition(s,begin+.25,0),B=CourierPathPosition(s,end,0),
                    Dock=dock?.Id??0,Neighbor=dock==null?0:neighbor.Y*p.Width+neighbor.X,
                    FreeCourse=UsesFreeCourse(s),Work=dock!=null && IsConstructionVehicle(s) && dock.Id==s.TargetId,
                    ApproachA=dock==null?0:(float)((start?begin:last-begin)/approach),
                    ApproachB=dock==null?0:(float)((start?end:last-end)/approach)};
                double min=(Math.Max(from,begin)-begin)*2,max=(Math.Min(next,end)-begin)*2;
                WearStroke(p,s.Path[index],s.Path[index+1],stroke,min,max,distance*(max-min)*.5/(next-from),min<.5 && max>=.5);
                if(UsesEdgeBerths(s) && (half==0 && from==0 && !s.RoadEntryCentered || half==last*2-1 && next>=last))
                {
                    bool departure=half==0 && from==0 && !s.RoadEntryCentered;
                    var building=CourierEndpoint(p,s,departure);
                    if(building==null || building.Destroyed)continue;
                    var berth=departure?stroke.A:stroke.B;
                    var shape=new SurfaceSite.Footprint(p,building.Kind,building.X,building.Y,building.Site);
                    var edge=PlanetGeography.SurfacePoint(p,shape.LoadingEdge(CourierCourse.Normal(p,berth)));
                    double length=CourierCourse.Distance(p,edge,berth);
                    if(length<.015 || length>2)continue;
                    var apron=new TrailStroke{A=berth,B=edge,Middle=PlanetGrid.SurfaceLerp(p,berth,edge,.5),FreeCourse=true};
                    WearStroke(p,s.Path[index],s.Path[index+1],apron,0,1,length,true);
                }
            }
        }

        private void WearStroke(PlanetState p,GridCell a,GridCell b,TrailStroke sample,double min,double max,double distance,bool crossing)
        {
            int from=a.Y*p.Width+a.X,to=b.Y*p.Width+b.X;
            if(from>to){int swap=from;from=to;to=swap;}
            var edge=p.Trails.Find(t=>t.From==from && t.To==to);
            if(edge==null){edge=new GroundTrailState{From=from,To=to};p.Trails.Add(edge);}
            if(edge.Strokes==null)edge.Strokes=new List<TrailStroke>();
            bool Close(SimPoint x,SimPoint y)=>Math.Abs(x.X-y.X)<.065 && Math.Abs(x.Y-y.Y)<.065;
            TrailStroke match=null;
            foreach(var stroke in edge.Strokes)
            {
                if(stroke.FreeCourse!=sample.FreeCourse || stroke.Dock!=sample.Dock || stroke.Work!=sample.Work ||
                    stroke.Neighbor!=sample.Neighbor || !Close(stroke.Middle,sample.Middle))continue;
                bool forward=Close(stroke.A,sample.A) && Close(stroke.B,sample.B) &&
                    stroke.ApproachA==sample.ApproachA && stroke.ApproachB==sample.ApproachB;
                bool reverse=!forward && Close(stroke.A,sample.B) && Close(stroke.B,sample.A) &&
                    stroke.ApproachA==sample.ApproachB && stroke.ApproachB==sample.ApproachA;
                if(!forward && !reverse)continue;
                double low=reverse?1-max:min,high=reverse?1-min:max;
                if(low>stroke.Max+.00001 || high<stroke.Min-.00001)continue;
                match=stroke;min=low;max=high;break;
            }
            if(match==null)
            {
                if(edge.Strokes.Count>=64)
                {
                    int weakest=-1;
                    for(int i=0;i<edge.Strokes.Count;i++)
                        if(!edge.Strokes[i].Asphalt && (weakest<0 || edge.Strokes[i].Strength(State.Tick)<edge.Strokes[weakest].Strength(State.Tick)))weakest=i;
                    if(weakest>=0)edge.Strokes.RemoveAt(weakest);
                    else if(edge.Strokes.Count>=4096)return;
                }
                match=sample;match.Min=min;match.Max=max;edge.Strokes.Add(match);
            }
            if(match.Mud && !match.Asphalt && match.Strength(State.Tick)<.012)
            {match.Mud=false;match.Passes=0;match.RecentPasses=null;}
            if(crossing)match.Cross(State.Tick);
            match.Min=Math.Min(match.Min,min);match.Max=Math.Max(match.Max,max);
            match.Wear=Math.Min(1,match.Strength(State.Tick)+distance*.32);match.Tick=State.Tick;
            edge.Wear=Math.Min(1,edge.Strength(State.Tick)+distance*.12);edge.LastTick=State.Tick;
        }
    }
}
