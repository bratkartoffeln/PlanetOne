using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    public sealed partial class GameSimulation
    {
        internal static SimPoint DirectGroundPosition(PlanetState planet,UnitState unit,int segment,double fraction)
        {
            var path=unit.Path;
            var a=HexGrid.ToWorld(path[segment].X,path[segment].Y);
            var b=HexGrid.ToWorld(path[segment+1].X,path[segment+1].Y);
            var leg=new SurfaceLeg(planet,a,b);
            if(unit.SurfacePath && leg.Curved)return leg.Point(fraction);
            if(unit.RoundedPath && path.Count>2)
            {
                // The entry, control point and exit all lie inside the waypoint hex.
                // This preserves the planned gate crossings and the straight sections between bends.
                const double lead=.48;
                double length=Distance(a.X,a.Y,b.X,b.Y);
                bool entering=fraction>=.5;
                int corner=entering?segment+1:segment;
                double offset=(entering?fraction-1:fraction)*length;
                if(corner>0 && corner<path.Count-1 && Math.Abs(offset)<lead)
                {
                    var center=entering?b:a;
                    var before=HexGrid.ToWorld(path[corner-1].X,path[corner-1].Y);
                    var after=HexGrid.ToWorld(path[corner+1].X,path[corner+1].Y);
                    if(unit.SurfacePath && (new SurfaceLeg(planet,before,center).Curved || new SurfaceLeg(planet,center,after).Curved))
                        return leg.Point(fraction);
                    var entry=GroundLerp(center,before,lead/Distance(center.X,center.Y,before.X,before.Y));
                    var exit=GroundLerp(center,after,lead/Distance(center.X,center.Y,after.X,after.Y));
                    double t=(offset+lead)/(2*lead);
                    return GroundLerp(GroundLerp(entry,center,t),GroundLerp(center,exit,t),t);
                }
            }
            return GroundLerp(a,b,fraction);
        }
        private bool GroundSegmentClear(PlanetState p,UnitState unit,SimPoint from,SimPoint to,bool traffic,bool localSurface=false)
        {
            var end=localSurface?PlanetGrid.SurfaceImage(p.Width,p.Height,from,to,out _):to;
            int steps=Math.Max(1,(int)Math.Ceiling(Distance(from.X,from.Y,end.X,end.Y)*8));
            var previous=HexGrid.FromWorld(from.X,from.Y);
            for(int i=1;i<=steps;i++)
            {
                var point=localSurface?PlanetGrid.SurfaceLerp(p,from,to,i/(double)steps):GroundLerp(from,to,i/(double)steps);var cell=HexGrid.FromWorld(point.X,point.Y);
                if(!GateEdgeOpen(p,previous,cell,unit.Kind==UnitKind.SurveyBoat) || !CanTraverse(p,unit.OwnerId,unit.Kind,cell.X,cell.Y,unit.Id))return false;
                previous=cell;
            }
            if(traffic){var probe=UnitAgent(unit);probe.Position=from;if(GroundBlocker(p,probe,end,true)!=null)return false;}
            return true;
        }
        private bool SurfaceLegClear(PlanetState p,UnitState unit,SimPoint from,SimPoint to)
        {
            var leg=new SurfaceLeg(p,from,to);
            if(!leg.Curved)return GroundSegmentClear(p,unit,from,to,true);
            if(leg.Ambiguous)return false;
            var probe=UnitAgent(unit);
            int steps=Math.Max(1,(int)Math.Ceiling(leg.Length*8));
            var previous=from;
            for(int i=1;i<=steps;i++)
            {
                var point=leg.Point(i/(double)steps);
                if(!GroundSegmentClear(p,unit,previous,point,false,true))return false;
                probe.Position=previous;
                if(GroundBlocker(p,probe,PlanetGrid.SurfaceImage(p.Width,p.Height,previous,point,out _),true)!=null)return false;
                previous=point;
            }
            return true;
        }

        private List<GridCell> StraightenGroundPath(PlanetState p,UnitState unit,List<GridCell> path)
        {
            if(path==null||path.Count<3)return path;
            var result=new List<GridCell>{path[0]};int at=0;
            while(at<path.Count-1)
            {
                int next=path.Count-1;var from=HexGrid.ToWorld(path[at].X,path[at].Y);
                while(next>at+1 && !SurfaceLegClear(p,unit,from,HexGrid.ToWorld(path[next].X,path[next].Y)))next--;
                result.Add(path[next]);at=next;
            }
            return result;
        }
        private bool CenterGroundUnit(PlanetState p,UnitState unit)
        {
            var cell=HexGrid.CellAt(unit.X,unit.Y);var to=HexGrid.ToWorld(cell.X,cell.Y);var from=GroundUnitPosition(unit);
            if(FootSoldier(unit) && p.Units.Exists(other=>other!=unit && !other.Destroyed && FootSoldier(other) && other.Layer==TargetLayer.Ground &&
                HexGrid.CellAt(other.X,other.Y).Equals(cell)))
            {
                cell=InfantryExit(p,unit,cell,from);to=HexGrid.ToWorld(cell.X,cell.Y);
            }
            double length=Distance(from.X,from.Y,to.X,to.Y);
            if(length<.000001){unit.X=cell.X;unit.Y=cell.Y;unit.RecenterToCell=false;return true;}
            var next=GroundLerp(from,to,Math.Min(1,Definitions.GroundSpeed(unit)*Definitions.TickSeconds/length));
            var agent=UnitAgent(unit);GroundAgent blocker;
            if(GroundMoveFree(p,agent,next,out blocker))
            {
                RecordGroundMove(p,agent,next);
                SetGroundUnitPosition(unit,next);unit.Status="Zentriert sich vor dem neuen Auftrag";
                if(Distance(next.X,next.Y,to.X,to.Y)<.000001){unit.X=cell.X;unit.Y=cell.Y;unit.RecenterToCell=false;}
            }
            else {GroundWait(p,agent,blocker);unit.Status="Wartet auf freie Zellmitte";}
            return false;
        }
    }
}
