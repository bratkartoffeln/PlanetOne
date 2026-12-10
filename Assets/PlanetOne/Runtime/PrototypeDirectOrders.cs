using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public enum WorldPointerAction { Default, Move, Attack, Blocked, Context, Repair, WorkshopService, Resupply }

    public sealed partial class PrototypeController
    {
        private struct PointerTarget {public long Id;public int Owner;public bool Building;}
        private Vector2? pointerPreview;
        private bool pointerPreviewControl;
        internal void PreviewWorldPointer(Vector2? point,bool control=false){pointerPreview=point;pointerPreviewControl=control;}
        private void OnApplicationFocus(bool focused)
        {if(!focused&&!PrototypeSmokeRunner.IsRequested)Cursor.visible=true;}

        public Rect UnitSelectionScreenRect(long id,bool space)
        {
            Transform view;var views=space?shipViews:unitViews;
            if(!views.TryGetValue(id,out view)||view==null||!view.gameObject.activeInHierarchy)return new Rect();
            var parts=view.GetComponent<UnitSelectionGeometry>();
            if(parts==null)parts=view.gameObject.AddComponent<UnitSelectionGeometry>();
            Bounds bounds;if(!parts.TryBounds(out bounds))return new Rect();
            Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=-new Vector2(float.MaxValue,float.MaxValue);
            for(int i=0;i<8;i++)
            {
                var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                var screen=ModelScreen(view,corner);if(screen.z<=0)return new Rect();
                min=Vector2.Min(min,screen);max=Vector2.Max(max,screen);
            }
            var center=(min+max)*.5f;var size=Vector2.Max(max-min+Vector2.one*12,Vector2.one*28);
            return new Rect(center-size*.5f,size);
        }
        private bool PickModel(Transform view,Ray ray,ref float nearest)
        {
            var geometry=view.GetComponent<UnitSelectionGeometry>();
            if(geometry==null)geometry=view.gameObject.AddComponent<UnitSelectionGeometry>();
            if(openPlanetId==0)return geometry.Intersect(ray,ref nearest);
            var frame=view.GetComponent<ColonyModelAnchor>().Frame;
            if(Vector3.Dot(frame.MultiplyPoint3x4(view.position),-sceneCamera.transform.forward)<0)return false;
            var inverse=frame.inverse;
            return geometry.Intersect(new Ray(inverse.MultiplyPoint3x4(ray.origin),inverse.MultiplyVector(ray.direction)),ref nearest);
        }
        private PointerTarget PickSpaceShip(Vector2 point)
        {
            var marker=PickStrategicUnit(point);
            if(marker!=null)return new PointerTarget{Id=marker.Members[0],Owner=marker.Owner};
            var ray=sceneCamera.ScreenPointToRay(point);
            var exact=new PointerTarget();var nearby=new PointerTarget();
            float depth=float.MaxValue,best=float.MaxValue;
            foreach(var s in simulation.State.Ships)
            {
                if(!visibleShipIds.Contains(s.Id) || !shipViews.TryGetValue(s.Id,out var view) || !view.gameObject.activeInHierarchy)continue;
                var bounds=UnitSelectionScreenRect(s.Id,true);
                if(bounds.width==0 || !bounds.Contains(point))continue;
                if(PickModel(view,ray,ref depth))exact=new PointerTarget{Id=s.Id,Owner=s.OwnerId};
                float distance=(bounds.center-point).sqrMagnitude;
                if(distance<best){best=distance;nearby=new PointerTarget{Id=s.Id,Owner=s.OwnerId};}
            }
            return exact.Id!=0?exact:nearby;
        }
        private PointerTarget PointerTargetAtScreen(Vector2 point)
        {
            if(openPlanetId==0)return PickSpaceShip(point);
            var marker=PickStrategicUnit(point);
            if(marker!=null)return new PointerTarget{Id=marker.Members[0],Owner=marker.Owner};
            var target=new PointerTarget();
            var planet=simulation.FindPlanet(openPlanetId);
            var ray=sceneCamera.ScreenPointToRay(point);
            float depth=SurfaceHit(ray,out var ground)?ground.distance+.025f:sceneCamera.farClipPlane;
            foreach(var u in planet.Units)
                if(!u.Destroyed && unitViews.TryGetValue(u.Id,out var view) && view.gameObject.activeInHierarchy &&
                    PickModel(view,ray,ref depth))
                    target=new PointerTarget{Id=u.Id,Owner=u.OwnerId};
            if(target.Id!=0)return target;
            if(ground.collider==null)return target;
            var grid=GeodesicGrid.ForPlacement(planet);
            var pointOnGlobe=ground.point.normalized;
            int field=grid.Nearest(new GlobeDirection(pointOnGlobe.x,pointOnGlobe.y,pointOnGlobe.z));
            foreach(var building in planet.Buildings)
            {
                if(building.Destroyed)continue;
                var position=SurfaceSite.Position(building.X,building.Y,building.Site);
                if(grid.Nearest(PlanetGeography.Direction(planet,position.X,position.Y/HexGrid.RowHeight))==field &&
                    simulation.CanSeeEntity(planet,PlayerFactionId,building.Id))
                    return new PointerTarget{Id=building.Id,Owner=GameSimulation.BuildingOwner(planet,building),Building=true};
            }
            var cell=SurfaceCellAtScreen(point);
            foreach(var u in planet.Units)
            {
                if(u.Destroyed || !unitViews.TryGetValue(u.Id,out var view) || !view.gameObject.activeInHierarchy)continue;
                var at=HexGrid.FromWorld(view.position.x,view.position.z);
                if(at.Equals(cell))return new PointerTarget{Id=u.Id,Owner=u.OwnerId};
            }
            return target;
        }
        public WorldPointerAction PointerActionAtScreen(Vector2 point,bool control=false)
        {
            if(!IsWorldPoint(point)||placingRoad||removingRoad||placement.HasValue)return WorldPointerAction.Default;
            if(control)return WorldPointerAction.Context;
            var actors=openPlanetId==0?selectedShips:selectedUnits;if(actors.Count==0)return WorldPointerAction.Default;
            var target=PointerTargetAtScreen(point);
            if(openPlanetId!=0 && target.Id!=0)
            {
                var planet=simulation.FindPlanet(openPlanetId);
                var building=target.Building?planet.Buildings.Find(b=>b.Id==target.Id):null;
                var vehicle=target.Building?null:planet.Units.Find(u=>u.Id==target.Id);
                bool damaged=building!=null ? building.Built && !building.Deconstructing && building.Health<Definitions.BuildingHealth(building.Kind)
                    : vehicle!=null && vehicle.Layer==TargetLayer.Ground && Definitions.Producer(vehicle.Kind)==BuildingKind.VehicleFactory &&
                      vehicle.Health<Definitions.Get(vehicle.Kind).Health;
                bool repairTeam=actors.TrueForAll(id=>planet.Units.Exists(u=>u.Id==id && !u.Destroyed && Definitions.CanRepair(u.Kind)));
                if(repairTeam && building!=null && building.Kind==BuildingKind.MilitaryDepot && building.Built && !building.Deconstructing &&
                    (target.Owner==PlayerFactionId || simulation.HasAccess(PlayerFactionId,target.Owner,planet.Id,AccessRight.Supply)))
                    return WorldPointerAction.Resupply;
                if(damaged && (target.Owner==PlayerFactionId || simulation.HasAccess(PlayerFactionId,target.Owner,planet.Id,AccessRight.Repair)) &&
                    repairTeam &&
                    actors.Exists(id=>id!=target.Id))return WorldPointerAction.Repair;
                if(building!=null && building.Kind==BuildingKind.Workshop &&
                    planet.Units.Exists(u=>actors.Contains(u.Id) && simulation.CanUseWorkshop(planet,u,building)))return WorldPointerAction.WorkshopService;
            }
            if(target.Id!=0&&target.Owner!=PlayerFactionId)
            {
                if(!simulation.AtWar(PlayerFactionId,target.Owner))return WorldPointerAction.Blocked;
                bool armed=openPlanetId==0
                    ?simulation.State.Ships.Exists(s=>actors.Contains(s.Id)&&CanOrderShipAttack(s))
                    :simulation.FindPlanet(openPlanetId).Units.Exists(u=>actors.Contains(u.Id)&&Definitions.Get(u.Kind).Damage>0);
                return armed?WorldPointerAction.Attack:WorldPointerAction.Blocked;
            }
            if(openPlanetId!=0)
            {
                var planet=simulation.FindPlanet(openPlanetId);var cell=SurfaceCellAtScreen(point);
                if(cell.X<0||cell.Y<0||cell.X>=planet.Width||cell.Y>=planet.Height)return WorldPointerAction.Blocked;
            }
            return WorldPointerAction.Move;
        }
        public bool IssueDefaultOrderAtScreen(Vector2 point)
        {
            var action=PointerActionAtScreen(point);
            if(action==WorldPointerAction.Default||action==WorldPointerAction.Context)return false;
            if(action==WorldPointerAction.Blocked){Notify("Hier ist kein direkter Auftrag möglich. Strg + Rechtsklick öffnet weitere Aktionen.");return false;}
            if(action==WorldPointerAction.Move)
            {
                if(openPlanetId==0)return RequestShipMoveAtScreen(point);
                return RequestGroupMove(selectedUnits,GroundFieldAtScreen(point));
            }
            var target=PointerTargetAtScreen(point);bool accepted=false;
            if(action==WorldPointerAction.Repair || action==WorldPointerAction.WorkshopService || action==WorldPointerAction.Resupply)
            {
                var planet=simulation.FindPlanet(openPlanetId);
                var station=planet.Buildings.Find(b=>b.Id==target.Id);
                foreach(var unit in planet.Units)
                {
                    if(!selectedUnits.Contains(unit.Id) || unit.Id==target.Id)continue;
                    if(action==WorldPointerAction.WorkshopService && !simulation.CanUseWorkshop(planet,unit,station))continue;
                    var order=action==WorldPointerAction.Repair?CommandKind.RepairTarget:
                        action==WorldPointerAction.Resupply?CommandKind.ResupplyUnit:CommandKind.WorkshopService;
                    accepted=RequestUnitOrder(unit.Id,order,0,0,target.Id)||accepted;
                }
                return accepted;
            }
            if(openPlanetId==0)return RequestFleetAttack(selectedShips,target.Id);
            var cell=SurfaceCellAtScreen(point);var ground=simulation.FindPlanet(openPlanetId);
            foreach(long id in selectedUnits)
            {
                var unit=ground.Units.Find(u=>u.Id==id);
                if(unit!=null&&Definitions.Get(unit.Kind).Damage>0)accepted=RequestUnitOrder(id,CommandKind.AttackTarget,cell.X,cell.Y,target.Id)||accepted;
            }
            return accepted;
        }
        internal int DrawnUnitSelectionFrames {get;private set;}
        internal int DrawnGroupBadges {get;private set;}
        private sealed class UnitControlGroups
        {
            public readonly Dictionary<int,List<long>> Members=new Dictionary<int,List<long>>();
            private readonly Dictionary<long,int> numbers=new Dictionary<long,int>();
            public int Number(long id)=>numbers.TryGetValue(id,out var number)?number:0;
            public void Clear(){Members.Clear();numbers.Clear();}
            public void Assign(int number,List<long> selection)
            {
                if(Members.TryGetValue(number,out var old))
                    foreach(long id in old)numbers.Remove(id);
                foreach(long id in selection)numbers[id]=number;
                foreach(var group in Members)
                    if(group.Key!=number)group.Value.RemoveAll(id=>Number(id)==number);
                Members[number]=new List<long>(selection);
            }
        }
        internal void UseControlGroup(int number,bool assign)
        {
            bool space=openPlanetId==0;
            var groups=space?shipGroups:controlGroups;
            var selection=space?selectedShips:selectedUnits;
            if(assign){groups.Assign(number,selection);return;}
            if(!groups.Members.TryGetValue(number,out var members))return;
            selection.Clear();
            foreach(long id in members){if(space)SelectShip(id,true);else SelectUnit(id,true);}
        }
        private static readonly string[] GroupLabels={"","1","2","1·2","3","1·3","2·3","1·2·3"};
        private GUIStyle groupNumberStyle;
        private void DrawGroupedFrame(Rect frame,int mask,float scale)
        {
            DrawTargetBrackets(frame,Cyan);DrawnUnitSelectionFrames++;
            if(mask==0)return;
            DrawnGroupBadges++;
            if(groupNumberStyle==null)groupNumberStyle=new GUIStyle(GUI.skin.label)
                {alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()};
            groupNumberStyle.fontSize=Mathf.Max(8,Mathf.RoundToInt(12/scale));
            groupNumberStyle.normal.textColor=Cyan;
            string label=GroupLabels[mask];
            var badge=new Rect(frame.xMax-5/scale,frame.yMax-3/scale,(9+6*label.Length)/scale,15/scale);
            GUI.DrawTexture(badge,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.035f,.09f,.12f,.96f),0,3/scale);
            GUI.Label(badge,label,groupNumberStyle);
        }
        private void DrawUnitSelectionFrames(float scale)
        {
            if(Event.current.type!=EventType.Repaint)return;
            DrawnUnitSelectionFrames=0;DrawnGroupBadges=0;
            var selection=openPlanetId==0?selectedShips:selectedUnits;
            if(selection.Count==0)return;
            var groups=openPlanetId==0?shipGroups:controlGroups;
            if(StrategicZoom)
            {
                float gap=3/scale;
                for(int i=0;i<markerCount;i++)
                {
                    var m=strategicMarkers[i];
                    if(m.Layer!=MarkerLayer.Unit)continue;
                    bool selected=false;int mask=0;
                    foreach(long id in m.Members)
                    {
                        if(!selection.Contains(id))continue;
                        selected=true;
                        int number=groups.Number(id);if(number>0)mask|=1<<(number-1);
                    }
                    var r=m.DrawBounds;
                    if(selected)DrawGroupedFrame(Rect.MinMaxRect(r.xMin-gap,r.yMin-gap,r.xMax+gap,r.yMax+gap),mask,scale);
                }
                return;
            }
            foreach(long id in selection)
            {
                var rect=UnitSelectionScreenRect(id,openPlanetId==0);if(rect.width==0||!sceneCamera.pixelRect.Overlaps(rect))continue;
                int number=groups.Number(id);
                DrawGroupedFrame(new Rect(rect.x/scale,(Screen.height-rect.yMax)/scale,rect.width/scale,rect.height/scale),
                    number>0?1<<(number-1):0,scale);
            }
        }
        private void DrawWorldPointer(float scale)
        {
            bool preview=pointerPreview.HasValue;
            if(!preview&&!Application.isFocused)return;
            var point=preview?pointerPreview.Value:(Vector2)Input.mousePosition;
            bool control=preview?pointerPreviewControl:Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);
            var action=PointerActionAtScreen(point,control);
            // A hidden automated player never changes the working desktop's operating-system pointer.
            if(!preview&&!PrototypeSmokeRunner.IsRequested)Cursor.visible=action==WorldPointerAction.Default;
            if(action==WorldPointerAction.Default)return;
            var center=new Vector2(point.x/scale,(Screen.height-point.y)/scale);float r=10/scale;
            Color color=action==WorldPointerAction.Attack?Danger:action==WorldPointerAction.Blocked?Amber:Cyan;
            if(action==WorldPointerAction.Repair || action==WorldPointerAction.WorkshopService)
            { DrawWrenchSymbol(center,color,1.35f/scale); return; }
            if(action==WorldPointerAction.Context)
            {
                for(int i=0;i<3;i++)Fill(new Rect(center.x-r,center.y-r+i*6/scale,r*2,2/scale),color);
                return;
            }
            for(int i=0;i<28;i++)
            {
                float a=i*Mathf.PI*2/28,b=(i+1)*Mathf.PI*2/28;
                DrawMapLine(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*r,color,1.5f/scale);
            }
            if(action==WorldPointerAction.Blocked){DrawMapLine(center+new Vector2(-r,-r)*.7f,center+new Vector2(r,r)*.7f,color,2/scale);return;}
            for(int i=0;i<4;i++)
            {
                var direction=new Vector2(Mathf.Cos(i*Mathf.PI*.5f),Mathf.Sin(i*Mathf.PI*.5f));
                DrawMapLine(center+direction*(action==WorldPointerAction.Attack?r*.45f:r),center+direction*(r+5/scale),color,2/scale);
            }
            Fill(new Rect(center.x-1/scale,center.y-1/scale,2/scale,2/scale),color);
        }
    }
    public sealed class UnitSelectionGeometry:MonoBehaviour
    {
        private MeshRenderer[] parts;
        private void Awake(){parts=GetComponentsInChildren<MeshRenderer>(true);}
        internal bool Intersect(Ray ray,ref float nearest)
        {
            bool found=false;
            foreach(var part in parts)
            {
                if(part==null || !part.enabled || !part.gameObject.activeInHierarchy || !part.bounds.IntersectRay(ray,out float distance) || distance>nearest)continue;
                var t=part.transform;
                var local=new Ray(t.InverseTransformPoint(ray.origin),t.worldToLocalMatrix.MultiplyVector(ray.direction).normalized);
                if(!part.localBounds.IntersectRay(local,out float localDistance))continue;
                distance=Vector3.Dot(t.TransformPoint(local.GetPoint(localDistance))-ray.origin,ray.direction);
                if(distance>=0 && distance<nearest){nearest=distance;found=true;}
            }
            return found;
        }
        internal bool TryBounds(out Bounds bounds)
        {
            bounds=new Bounds();bool found=false;
            foreach(var part in parts)
            {
                if(part==null||!part.enabled||!part.gameObject.activeInHierarchy)continue;
                if(!found){bounds=part.bounds;found=true;}else bounds.Encapsulate(part.bounds);
            }
            return found;
        }
    }
}
