using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private sealed class OrderArrow
        {
            public SimCommand Command;
            public long Tick, Sequence;
            public bool Attack, Space, Returning;
            public List<SimPoint> Forecast;
            public List<SimPoint> Updating;
            public IEnumerator<SimPoint> Samples;
            public long ForecastTick;
        }
        private readonly Dictionary<long,OrderArrow> orderArrows=new Dictionary<long,OrderArrow>();
        private readonly List<long> expiredOrderArrows=new List<long>();
        private GameSimulation arrowSimulation;
        private int nextForecastShip;
        internal Vector2? DrawnAttackTipPixel {get;private set;}
        public int ActiveOrderArrowCount {get{return orderArrows.Count;}}
        internal int VisibleOrderArrowCount {get;private set;}

        private void TrackOrderArrow(SimCommand command)
        {
            if(arrowSimulation!=simulation){orderArrows.Clear();arrowSimulation=simulation;}
            bool space=command.Kind==CommandKind.MoveShipPosition||command.Kind==CommandKind.AttackShip || command.Kind==CommandKind.FlyShip || command.Kind==CommandKind.GuardPlanet || command.Kind==CommandKind.PatrolShip;
            bool ground=command.Kind==CommandKind.MoveUnit||command.Kind==CommandKind.PatrolUnit||command.Kind==CommandKind.AttackTarget||command.Kind==CommandKind.AttackPosition;
            if(command.ActorId==0)return;
            orderArrows.Remove(command.ActorId);
            if(!space&&!ground)return;
            orderArrows[command.ActorId]=new OrderArrow{Command=command,Space=space,
                Attack=command.Kind==CommandKind.AttackTarget || command.Kind==CommandKind.AttackPosition || command.Kind==CommandKind.AttackShip,
                Tick=simulation.State.Tick,Sequence=simulation.CombatPresentationSequence};
        }

        private void DrawOrderArrows(float scale)
        {
            VisibleOrderArrowCount=0;
            if(Event.current.type==EventType.Repaint)DrawnAttackTipPixel=null;
            if(arrowSimulation!=simulation){orderArrows.Clear();arrowSimulation=simulation;return;}
            if(openPlanetId==0 && Event.current.type==EventType.Repaint)
            {
                foreach(long id in selectedShips)
                {
                    var ship=simulation.State.Ships.Find(s=>s.Id==id && !s.Destroyed && !s.Consumed && s.Order==ShipOrder.Patrol);
                    if(ship==null)continue;
                    if(!orderArrows.TryGetValue(id,out var arrow))
                    {
                        // Loaded patrols have a live route even though their original click is gone.
                        TrackOrderArrow(new SimCommand{Kind=CommandKind.PatrolShip,ActorId=id,X=(int)ship.GoalX,Y=(int)ship.GoalY});
                        arrow=orderArrows[id];
                    }
                    if(arrow.Command.Kind==CommandKind.PatrolShip && arrow.Returning!=ship.PatrolReturning)
                    {
                        arrow.Samples?.Dispose();arrow.Samples=null;arrow.Updating=null;arrow.Forecast=null;
                        arrow.Returning=ship.PatrolReturning;
                    }
                }
                AdvanceForecasts();
            }
            if(openPlanetId!=0 && Event.current.type==EventType.Repaint)
                foreach(long id in selectedUnits)
                {
                    if(orderArrows.ContainsKey(id))continue;
                    var unit=surfacePlanet.Units.Find(u=>u.Id==id && !u.Destroyed && u.Patrol!=null);
                    if(unit!=null)TrackOrderArrow(new SimCommand{Kind=CommandKind.PatrolUnit,PlanetId=openPlanetId,ActorId=id,X=unit.GoalX,Y=unit.GoalY,GroundField=unit.GroundField});
                }
            expiredOrderArrows.Clear();
            foreach(var entry in orderArrows)
            {
                var arrow=entry.Value;var command=arrow.Command;Vector3 start,end;Vector3? groundTarget=null;bool active=true,visible=true;
                var result=simulation.State.CommandResults.Find(r=>r.CommandId==command.Id);
                if(result!=null&&!result.Success){expiredOrderArrows.Add(entry.Key);continue;}
                if(arrow.Space)
                {
                    var ship=simulation.State.Ships.Find(s=>s.Id==entry.Key&&!s.Destroyed&&!s.Consumed);
                    if(ship==null){expiredOrderArrows.Add(entry.Key);continue;}
                    bool orbit=command.Kind==CommandKind.FlyShip || command.Kind==CommandKind.GuardPlanet;
                    active=arrow.Attack?ship.Order==ShipOrder.Attack&&ship.CombatTargetId==command.TargetId:
                        orbit?ship.TargetPlanetId==command.PlanetId && (ship.Order==ShipOrder.Fly || ship.Order==ShipOrder.Guard && !simulation.AtPlanetDock(ship,command.PlanetId)):
                        command.Kind==CommandKind.PatrolShip?ship.Order==ShipOrder.Patrol:ship.Order==ShipOrder.MovePosition;
                    start=SpacePosition(ship.FlightPosition);end=SpacePosition(command.X,command.Y);
                    if(arrow.Attack)
                    {
                        var target=simulation.State.Ships.Find(s=>s.Id==command.TargetId&&!s.Destroyed&&!s.Consumed);
                        active&=target!=null;
                        visible=target!=null&&simulation.IsShipVisible(PlayerFactionId,target);
                        if(visible)end=CombatPosition(0,target.X,target.Y,target.Id,target.Altitude);
                    }
                }
                else
                {
                    var planet=simulation.FindPlanet(command.PlanetId);
                    var unit=planet==null?null:planet.Units.Find(u=>u.Id==entry.Key&&!u.Destroyed);
                    if(unit==null){expiredOrderArrows.Add(entry.Key);continue;}
                    active=arrow.Attack?(unit.Order==UnitOrder.Attack&&unit.TargetId==command.TargetId||unit.Order==UnitOrder.Bombard):unit.Order==UnitOrder.Move;
                    start=SurfacePosition(unit.X,.3f,unit.Y);end=SurfacePosition(command.X,.3f,command.Y);
                    int? goalField=command.GroundField;
                    if(command.Kind==CommandKind.PatrolUnit && result?.Success!=false && !simulation.State.PendingCommands.Exists(c=>c.Id==command.Id))
                    {
                        active=unit.Patrol!=null;
                        end=SurfacePosition(unit.GoalX,.3f,unit.GoalY);goalField=unit.GroundField;
                    }
                    if(goalField.HasValue)
                    {
                        var field=GeodesicGrid.ForPlacement(planet).Center(goalField.Value);
                        var point=PlanetGeography.SurfacePoint(planet,field);
                        end=new Vector3((float)point.X,.3f+ReliefHeight((float)point.X,(float)point.Y),(float)point.Y);
                    }
                    if(arrow.Attack&&command.TargetId!=0)
                    {
                        var target=planet.Units.Find(u=>u.Id==command.TargetId&&!u.Destroyed);
                        var building=planet.Buildings.Find(b=>b.Id==command.TargetId&&!b.Destroyed);
                        active&=target!=null||building!=null;
                        visible=simulation.CanSeeEntity(planet,PlayerFactionId,command.TargetId);
                        if(visible&&target!=null)groundTarget=CombatPosition(planet.Id,target.X,target.Y,target.Id);
                        else if(visible&&building!=null)groundTarget=CombatPosition(planet.Id,building.X,building.Y,building.Id);
                    }
                }
                foreach(var fact in simulation.CombatPresentationEvents)
                    if(arrow.Attack&&fact.Sequence>arrow.Sequence&&fact.SourceId==entry.Key&&
                        fact.Kind!=CombatVisualKind.Explosion&&(command.TargetId==0||fact.TargetId==command.TargetId))active=false;
                // Keep the immediate click feedback while its validated command is queued.
                if(!active&&simulation.State.Tick>arrow.Tick){expiredOrderArrows.Add(entry.Key);continue;}
                if(!visible||arrow.Space!=(openPlanetId==0)||!arrow.Space&&command.PlanetId!=openPlanetId)continue;
                if(!(arrow.Space?selectedShips:selectedUnits).Contains(entry.Key))continue;
                VisibleOrderArrowCount++;
                Transform view;
                if((arrow.Space?shipViews:unitViews).TryGetValue(entry.Key,out view)&&view!=null)
                    start=arrow.Space?view.position:view.position+Vector3.up*.15f;
                var color=arrow.Attack?new Color(1,.16f,.12f,.3f):new Color(.2f,1,.38f,.28f);
                if(arrow.Space)
                {
                    if(Event.current.type!=EventType.Repaint)continue;
                    var path=arrow.Forecast??arrow.Updating;
                    DrawForecast(start,path,color,scale,arrow.Forecast!=null,arrow.Attack?(Vector3?)end:null);
                }
                else
                {
                    var origin=view!=null && view.TryGetComponent<ColonyModelAnchor>(out var anchor)
                        ?anchor.Frame.MultiplyPoint3x4(start):ProjectSurface(start);
                    DrawBallisticOrderArrow(origin,groundTarget??ProjectSurface(end),color,scale);
                }
            }
            foreach(long id in expiredOrderArrows)orderArrows.Remove(id);
        }

        private void AdvanceForecasts()
        {
            if(selectedShips.Count==0 || orderArrows.Count==0)return;
            // Round-robin work in small chunks so a fleet order never spends a whole
            // render frame computing hundreds of seconds of future orbital positions.
            long until=System.Diagnostics.Stopwatch.GetTimestamp()+System.Diagnostics.Stopwatch.Frequency/500;
            int idle=0;
            do
            {
                if(nextForecastShip>=selectedShips.Count)nextForecastShip=0;
                long id=selectedShips[nextForecastShip++];
                if(!orderArrows.TryGetValue(id,out var arrow) || !arrow.Space ||
                    arrow.Samples==null && arrow.Forecast!=null && simulation.State.Tick-arrow.ForecastTick<10)
                {idle++;continue;}
                if(arrow.Samples==null)
                {
                    var ship=simulation.State.Ships.Find(s=>s.Id==id);
                    arrow.Updating=new List<SimPoint>();
                    arrow.Samples=simulation.PredictFlight(ship,arrow.Command,PlayerFactionId).GetEnumerator();
                }
                for(int i=0;i<4;i++)
                {
                    if(!arrow.Samples.MoveNext())
                    {
                        arrow.Samples.Dispose();arrow.Samples=null;
                        arrow.Forecast=arrow.Updating;arrow.Updating=null;arrow.ForecastTick=simulation.State.Tick;break;
                    }
                    var point=arrow.Samples.Current;
                    var path=arrow.Updating;
                    if(path.Count==0 || (path[path.Count-1]-point).LengthSquared>1e-10)path.Add(point);
                }
                idle=0;
            }while(idle<selectedShips.Count && System.Diagnostics.Stopwatch.GetTimestamp()<until);
        }

        private void DrawForecast(Vector3 start,List<SimPoint> path,Color color,float scale,bool complete,Vector3? attackTarget)
        {
            int samples=path?.Count??0;
            if(samples<2 && !attackTarget.HasValue)return;
            int nearest=0;
            float best=float.MaxValue;
            for(int i=0;i<samples;i++)
            {
                var point=SpacePosition(path[i]);
                float d=(point-start).sqrMagnitude;
                if(d<best){nearest=i;best=d;}else break;
            }
            var previous=WorldScreen(start);
            var origin=new Vector2(previous.x,Screen.height-previous.y)/scale;
            var tipScreen=WorldScreen(attackTarget??SpacePosition(path[samples-1]));
            var tip=new Vector2(tipScreen.x,Screen.height-tipScreen.y)/scale;
            var approach=origin;
            int last=Mathf.Max(nearest,samples-1)+(attackTarget.HasValue?1:0);
            for(int i=nearest+1;i<=last;i++)
            {
                var next=i==last?tipScreen:WorldScreen(SpacePosition(path[i]));
                var a=new Vector2(previous.x,Screen.height-previous.y)/scale;
                var b=new Vector2(next.x,Screen.height-next.y)/scale;
                if((tip-a).sqrMagnitude>=196/(scale*scale))approach=a;
                if(IsWorldPoint(previous) && IsWorldPoint(next))
                {
                    DrawMapLine(a,b,color,3/scale);
                    if(i==last && (complete || attackTarget.HasValue))
                    {
                        DrawArrowHead(b,origin,approach,color,scale);
                        if(attackTarget.HasValue)DrawnAttackTipPixel=new Vector2(b.x*scale,Screen.height-b.y*scale);
                    }
                }
                previous=next;
            }
        }
        private void DrawArrowHead(Vector2 previous,Vector2 origin,Vector2 approach,Color color,float scale)
        {
            var bearing=previous-origin;
            float length=Mathf.Min(14/scale,bearing.magnitude*.65f);
            if(length<1/scale)return;
            var direction=previous-approach;
            if(Vector2.Dot(direction,bearing)<=0)direction=bearing;
            direction.Normalize();
            var side=new Vector2(-direction.y,direction.x);
            DrawMapLine(previous,previous-direction*length+side*(length*.5f),color,4/scale);
            DrawMapLine(previous,previous-direction*length-side*(length*.5f),color,4/scale);
        }
        // Interpolate on the globe, so the ground trace stays on the great circle
        // between the endpoints even when the movement crosses a chart seam.
        internal static Vector3 GroundOrderArc(Vector3 from,Vector3 to,float height,float t)
        {
            if(t<=0)return from;
            if(t>=1)return to;
            var up=Vector3.Slerp(from.normalized,to.normalized,t);
            return up*(Mathf.Lerp(from.magnitude,to.magnitude,t)+4*height*t*(1-t));
        }

        private void DrawBallisticOrderArrow(Vector3 from,Vector3 to,Color color,float scale)
        {
            float height=Mathf.Clamp(Vector3.Distance(from,to)*.22f,.65f,8);
            Vector2 previous=Vector2.zero,approach=Vector2.zero;bool previousVisible=false;
            var tipPixel=SurfacePixel(to);
            var tip=new Vector2(tipPixel.x,Screen.height-tipPixel.y)/scale;
            for(int i=0;i<=40;i++)
            {
                float t=i/40f;
                var screen=SurfacePixel(GroundOrderArc(from,to,height,t));
                var point=new Vector2(screen.x/scale,(Screen.height-screen.y)/scale);
                bool visible=screen.z>0&&IsWorldPoint(screen);
                if(i>0&&visible&&previousVisible)DrawMapLine(previous,point,color,3/scale);
                if(i==0 || (tip-point).sqrMagnitude>=196/(scale*scale))approach=point;
                previous=point;previousVisible=visible;
            }
            if(!previousVisible)return;
            DrawArrowHead(previous,approach,approach,color,scale);
        }
    }
}
