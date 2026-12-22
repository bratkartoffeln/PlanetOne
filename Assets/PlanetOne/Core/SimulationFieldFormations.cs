using System.Collections.Generic;

namespace PlanetOne.Core
{
    // Planning a selection does not consume command IDs. The first accepted
    // enqueue supplies its ID to the other commands from that same selection.
    internal sealed class FieldMoveBatch { internal long Id; }

    internal sealed class FieldFormation
    {
        internal UnitState Guide;
        internal long Topology;
        internal List<SimPoint> Course;
        internal SimPoint Start;
    }

    public sealed partial class GameSimulation
    {
        private static void RememberGroupFieldCourse(UnitState u,CargoRoutes map)
        {
            var group=u.Formation;
            if(group==null || group.Guide!=u)return;
            group.Start=GroundUnitPosition(u);
            group.Course=new List<SimPoint>(u.FieldCourse);
            group.Topology=map.StructuralTopology;
        }

        private bool TryGroupFieldCourse(PlanetState p,CargoRoutes map,UnitState u,FieldNetwork network,SimPoint from)
        {
            if(u.FieldGroupId==0)return false;
            if(u.Formation==null)
            {
                var peer=p.Units.Find(other=>other.FieldGroupId==u.FieldGroupId && other.OwnerId==u.OwnerId && other.Formation!=null);
                u.Formation=peer?.Formation??new FieldFormation();
            }
            var group=u.Formation;
            if(group.Topology!=map.StructuralTopology)
            {
                group.Guide=null;group.Course=null;group.Topology=map.StructuralTopology;
            }
            if(group.Course==null)
            {
                if(group.Guide!=null && group.Guide!=u && !group.Guide.Destroyed && group.Guide.Formation==group &&
                    fieldRequests.ContainsKey(group.Guide.Id))
                {
                    u.Status="Wartet auf Gruppenroute";return true;
                }
                group.Guide=u;
                return false;
            }
            // The common corridor survives arrival, loss or reassignment of the
            // guide. Joining and leaving it must be legal for this particular unit.
            if(group.Guide==u || fieldRequests.ContainsKey(u.Id))return false;
            var goal=PlanetGeography.SurfacePoint(p,FieldStand(p,GeodesicGrid.ForPlacement(p),u.GroundField.Value,u.InfantrySlot));
            bool Clear(SimPoint a,SimPoint b)
            {
                if(!VehicleLegClear(p,map,u,CourierCourse.Normal(p,a),CourierCourse.Normal(p,b)))return false;
                foreach(var other in p.Units)
                {
                    if(other==u || other.Destroyed || other.Layer!=TargetLayer.Ground || other.Kind==UnitKind.SurveyBoat ||
                        other.Order!=UnitOrder.Hold || other.OwnerId!=u.OwnerId && !CanSeeEntity(p,u.OwnerId,other.Id))continue;
                    var parked=GroundUnitPosition(other);
                    if(FootSoldier(other))
                    {
                        if(FootSoldier(u) && PhysicalSweepGap(p,a,b,parked,parked)<GroundUnitRadius(u.Kind)+GroundUnitRadius(other.Kind)-GroundTrafficTolerance)return false;
                    }
                    else if(EntersOccupiedField(p,a,b,parked))return false;
                }
                return true;
            }
            var corridor=group.Course;
            var course=new List<SimPoint>{goal};
            if(!Clear(from,goal))
            {
                // Courses are stored destination first. Rejoin ahead when a
                // vehicle has already cleared the gate or paused for traffic.
                int leave=corridor.Count>1?1:0;
                if(!Clear(corridor[leave],goal))
                {
                    if(leave==0 || !Clear(corridor[0],goal))return false;
                    leave=0;
                }
                int join=u.FieldRetryTick>0?leave:corridor.Count-1;
                while(join<corridor.Count && !Clear(from,corridor[join]))join++;
                bool viaStart=join==corridor.Count;
                if(viaStart)
                {
                    join--;
                    if(!Clear(from,group.Start) || !Clear(group.Start,corridor[join]))return false;
                }
                for(int i=leave;i<=join;i++)
                {
                    if(i>leave && !Clear(corridor[i],corridor[i-1]))return false;
                    if(!course[course.Count-1].Equals(corridor[i]))course.Add(corridor[i]);
                }
                if(viaStart)course.Add(group.Start);
            }
            u.FieldCourse=course;u.FieldCourseTopology=map.VehicleTopology(u);
            return true;
        }
    }
}
