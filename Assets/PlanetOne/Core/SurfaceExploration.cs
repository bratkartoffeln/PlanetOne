using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PlanetOne.Core
{
    [DataContract, Serializable]
    public sealed class SurfaceSurvey
    {
        [DataMember] public int FactionId;
        [DataMember] public byte[] Cells;

        [DataMember(EmitDefaultValue=false)] public byte[] GeographicCells;
        public bool Surveyed(int id) => GeographicCells!=null && (GeographicCells[id>>3] & (1<<(id&7)))!=0;
        internal void RestoreGeography(PlanetState p)
        {
            if(GeographicCells!=null)return;
            var grid=GeodesicGrid.For(p);var mapping=grid.SurveyMap(p);
            GeographicCells=new byte[(grid.Count+7)/8];
            for(int i=0;i<mapping.Length;i++)if(Contains(i))foreach(int id in mapping[i])Discover(id);
        }
        internal void Discover(int id){GeographicCells[id>>3]|=(byte)(1<<(id&7));}

        public bool Contains(int index){return (Cells[index>>3] & (1<<(index&7)))!=0;}

        // Derived only from the last tick. Dropping this cache never drops knowledge.
        internal List<SensorFootprint> Previous;
    }

    internal struct SensorFootprint
    {
        internal double X,Y,Range;
    }

    public sealed partial class GameSimulation
    {
        private readonly Dictionary<PlanetState,List<int>> surveyWalls=new Dictionary<PlanetState,List<int>>();

        public static SurfaceSurvey SurveyFor(PlanetState planet,int faction)
        {
            if(planet.Surveys!=null)
                foreach(var map in planet.Surveys)if(map.FactionId==faction)return map;
            return null;
        }

        private void InitializeSurfaceSurveys()
        {
            foreach(var planet in State.Planets)
                if(planet.Surveys==null)RecordSurfaceSurveys(planet);
                else foreach(var survey in planet.Surveys)survey.RestoreGeography(planet);
        }

        private void RecordSurfaceSurveys(PlanetState planet)
        {
            if(planet.Surveys==null)planet.Surveys=new List<SurfaceSurvey>();
            if(!surveyWalls.TryGetValue(planet,out var walls))
            {walls=new List<int>();surveyWalls.Add(planet,walls);}
            int wallCount=0;bool barriersChanged=false;
            foreach(var b in planet.Buildings)
            {
                if(b.Destroyed || (b.Kind!=BuildingKind.Wall && b.Kind!=BuildingKind.Gate))continue;
                int index=b.Y*planet.Width+b.X;
                if(wallCount==walls.Count){walls.Add(index);barriersChanged=true;}
                else if(walls[wallCount]!=index){walls[wallCount]=index;barriersChanged=true;}
                wallCount++;
            }
            if(wallCount<walls.Count){walls.RemoveRange(wallCount,walls.Count-wallCount);barriersChanged=true;}

            foreach(var faction in State.Factions)
            {
                var map=SurveyFor(planet,faction.Id);
                int count=0;
                foreach(var b in planet.Buildings)
                    if(b.Built && !b.Destroyed && !b.Deconstructing && SharesSensors(faction.Id,BuildingOwner(planet,b)))
                        Sample(b.X,b.Y,Definitions.BuildingSight);
                foreach(var u in planet.Units)
                    if(!u.Destroyed && u.Layer==TargetLayer.Ground && SharesSensors(faction.Id,u.OwnerId))
                        Sample(u.X,u.Y,Definitions.Get(u.Kind).Sight);
                if(map?.Previous!=null && count<map.Previous.Count)map.Previous.RemoveRange(count,map.Previous.Count-count);

                void Sample(double x,double y,double range)
                {
                    if(map==null)
                    {
                        map=new SurfaceSurvey{FactionId=faction.Id,Cells=new byte[(planet.Terrain.Length+7)/8]};
                        planet.Surveys.Add(map);
                    }
                    if(map.Previous==null)map.Previous=new List<SensorFootprint>();
                    var sample=new SensorFootprint{X=x,Y=y,Range=range};
                    int slot=count++;
                    if(slot==map.Previous.Count)map.Previous.Add(sample);
                    else
                    {
                        var old=map.Previous[slot];
                        if(!barriersChanged && x==old.X && y==old.Y && range==old.Range)return;
                        map.Previous[slot]=sample;
                    }
                    ExploreFootprint(planet,map,sample);
                }
            }
        }

        private void ExploreFootprint(PlanetState p,SurfaceSurvey map,SensorFootprint sensor)
        {
            map.RestoreGeography(p);
            var mapping=GeodesicGrid.For(p).SurveyMap(p);
            VisitSensorArea(p,sensor,(x,y,index)=>
            {
                if(map.Contains(index) || !GroundSensorSees(p,sensor.X,sensor.Y,x,y,sensor.Range))return;
                map.Cells[index>>3]|=(byte)(1<<(index&7));
                foreach(int id in mapping[index])map.Discover(id);
            });
        }

        public void ReadGroundVisibility(PlanetState p,int faction,bool[] visible)
        {
            Array.Clear(visible,0,visible.Length);
            var map=SurveyFor(p,faction);
            if(map!=null)for(int i=0;i<visible.Length;i++)visible[i]=map.Contains(i);
            foreach(var u in p.Units)
                if(!u.Destroyed && u.Layer==TargetLayer.Ground && SharesSensors(faction,u.OwnerId))
                    Observe(u.X,u.Y,Definitions.Get(u.Kind).Sight);
            foreach(var b in p.Buildings)
                if(b.Built && !b.Destroyed && !b.Deconstructing && SharesSensors(faction,BuildingOwner(p,b)))
                    Observe(b.X,b.Y,Definitions.BuildingSight);

            void Observe(double sx,double sy,double range)
            {
                VisitSensorArea(p,new SensorFootprint{X=sx,Y=sy,Range=range},(x,y,i)=>
                {if(!visible[i])visible[i]=GroundSensorSees(p,sx,sy,x,y,range);});
            }
        }

        private static void VisitSensorArea(PlanetState p,SensorFootprint sensor,Action<int,int,int> visit)
        {
            var origin=HexGrid.ToWorld(sensor.X,sensor.Y);
            double rows=sensor.Range/HexGrid.RowHeight;
            int first=Math.Max(0,(int)Math.Ceiling(sensor.Y-rows)),last=Math.Min(p.Height-1,(int)Math.Floor(sensor.Y+rows));
            for(int y=first;y<=last;y++)
            {
                ScanRow(y,origin.X);
                // Across a folded end the nearest copy of the observer is mirrored in longitude.
                if(sensor.Y+y+1<=rows)ScanRow(y,p.Width-1-origin.X);
                if(2*p.Height-1-sensor.Y-y<=rows)ScanRow(y,p.Width-1+((p.Height-1)&1)-origin.X);
            }

            void ScanRow(int y,double center)
            {
                center-=(y&1)*.5;
                int lo=(int)Math.Ceiling(center-sensor.Range),hi=(int)Math.Floor(center+sensor.Range);
                for(int col=lo;col<=hi;col++)
                {
                    int x=(col%p.Width+p.Width)%p.Width,index=y*p.Width+x;
                    visit(x,y,index);
                }
            }
        }
    }
}
