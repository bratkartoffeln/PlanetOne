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
        public double Strength(long now)=>Math.Max(0,Wear-(now-Tick)*Definitions.TickSeconds/1800.0);
    }

    public sealed partial class GameSimulation
    {
        private void RecordGroundTrail(PlanetState p,ShipmentState s,double next,double distance,double lane)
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
                    A=CourierPathPosition(s,begin,lane),Middle=CourierPathPosition(s,begin+.25,lane),B=CourierPathPosition(s,end,lane),
                    Dock=dock?.Id??0,Neighbor=dock==null?0:neighbor.Y*p.Width+neighbor.X,
                    FreeCourse=UsesFreeCourse(s),Work=dock!=null && IsConstructionVehicle(s) && dock.Id==s.TargetId,
                    ApproachA=dock==null?0:(float)((start?begin:last-begin)/approach),
                    ApproachB=dock==null?0:(float)((start?end:last-end)/approach)};
                double min=(Math.Max(from,begin)-begin)*2,max=(Math.Min(next,end)-begin)*2;
                WearStroke(p,s.Path[index],s.Path[index+1],stroke,min,max,distance*(max-min)*.5/(next-from));
            }
        }

        private void WearStroke(PlanetState p,GridCell a,GridCell b,TrailStroke sample,double min,double max,double distance)
        {
            int from=a.Y*p.Width+a.X,to=b.Y*p.Width+b.X;
            if(from>to){int swap=from;from=to;to=swap;}
            var edge=p.Trails.Find(t=>t.From==from && t.To==to);
            if(edge==null){edge=new GroundTrailState{From=from,To=to};p.Trails.Add(edge);}
            if(edge.Strokes==null)edge.Strokes=new List<TrailStroke>();
            bool Close(SimPoint x,SimPoint y)=>Math.Abs(x.X-y.X)<.065 && Math.Abs(x.Y-y.Y)<.065;
            TrailStroke match=null;
            foreach(var stroke in edge.Strokes)
                if(stroke.FreeCourse==sample.FreeCourse && stroke.Dock==sample.Dock && stroke.Work==sample.Work && stroke.Neighbor==sample.Neighbor &&
                    stroke.ApproachA==sample.ApproachA && stroke.ApproachB==sample.ApproachB &&
                    min<=stroke.Max+.00001 && max>=stroke.Min-.00001 &&
                    Close(stroke.A,sample.A) && Close(stroke.B,sample.B) && Close(stroke.Middle,sample.Middle))
                {match=stroke;break;}
            if(match==null)
            {
                if(edge.Strokes.Count>=64)
                {
                    int weakest=0;
                    for(int i=1;i<edge.Strokes.Count;i++)
                        if(edge.Strokes[i].Strength(State.Tick)<edge.Strokes[weakest].Strength(State.Tick))weakest=i;
                    edge.Strokes.RemoveAt(weakest);
                }
                match=sample;match.Min=min;match.Max=max;edge.Strokes.Add(match);
            }
            match.Min=Math.Min(match.Min,min);match.Max=Math.Max(match.Max,max);
            match.Wear=Math.Min(1,match.Strength(State.Tick)+distance*.32);match.Tick=State.Tick;
            edge.Wear=Math.Min(1,edge.Strength(State.Tick)+distance*.12);edge.LastTick=State.Tick;
        }
    }
}
