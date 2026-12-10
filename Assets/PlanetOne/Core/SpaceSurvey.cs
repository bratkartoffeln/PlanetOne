using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract,Serializable]
    public sealed class SpaceSurvey
    {
        [DataMember] public int Faction;
        [DataMember] public HashSet<long> Cells=new HashSet<long>();
        private HashSet<long> footprints;
        private static int Cell(double value)=>(int)Math.Floor(value/2);
        private static long Key(int x,int y,int z)=>((long)(x&0xfffff)<<40)|((long)(y&0xfffff)<<20)|(uint)(z&0xfffff);
        internal bool Contains(SimPoint p)=>Cells.Contains(Key(Cell(p.X),Cell(p.Y),Cell(p.Z)));
        internal void Remember(SimPoint p)=>Cells.Add(Key(Cell(p.X),Cell(p.Y),Cell(p.Z)));
        internal void Explore(SimPoint p,int range)
        {
            int x=Cell(p.X),y=Cell(p.Y),z=Cell(p.Z);
            if(footprints==null)footprints=new HashSet<long>();
            if(!footprints.Add(Key(x,y,z)|((long)range<<60)))return;
            int extent=range/2;
            for(int dz=-extent;dz<=extent;dz++)for(int dy=-extent;dy<=extent;dy++)for(int dx=-extent;dx<=extent;dx++)
                if(4*(dx*dx+dy*dy+dz*dz)<=range*range)Cells.Add(Key(x+dx,y+dy,z+dz));
        }
    }

    public sealed partial class GameState
    {
        [DataMember(EmitDefaultValue=false)] public List<SpaceSurvey> SpaceSurveys;
    }

    public sealed partial class GameSimulation
    {
        private void RecordSpaceSurvey(int faction)
        {
            if(State.SpaceSurveys==null)State.SpaceSurveys=new List<SpaceSurvey>();
            var map=State.SpaceSurveys.Find(m=>m.Faction==faction);
            if(map==null)
            {
                map=new SpaceSurvey{Faction=faction};State.SpaceSurveys.Add(map);
                foreach(var seen in State.SpaceSightings)
                    if(seen.FactionId==faction)map.Remember(new SimPoint(seen.X,seen.Y,seen.Altitude));
            }
            foreach(var p in State.Planets)
                if(SharesSensors(faction,p.OwnerId))map.Explore(GetOrbitPosition(p.Id),6);
            foreach(var s in State.Ships)
                if(!s.Destroyed && !s.Consumed && SharesSensors(faction,s.OwnerId))
                    map.Explore(s.FlightPosition,(int)Definitions.Ships[(int)s.Kind].Sight);
        }
    }
}
