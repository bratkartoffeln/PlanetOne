using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public enum WorldPointerAction { Default, Move, Attack, Blocked, Context, Repair, WorkshopService }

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
                var screen=WorldScreen(corner);if(screen.z<=0)return new Rect();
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
            Vector3 at=view.position,anchor=ProjectSurface(at);
            if(Vector3.Dot(anchor,-sceneCamera.transform.forward)<0)return false;
            const float step=.025f;
            var frame=Matrix4x4.identity;
            frame.SetColumn(0,(ProjectSurface(at+Vector3.right*step)-ProjectSurface(at-Vector3.right*step))/(2*step));
            frame.SetColumn(1,(ProjectSurface(at+Vector3.up*step)-anchor)/step);
            frame.SetColumn(2,(ProjectSurface(at+Vector3.forward*step)-ProjectSurface(at-Vector3.forward*step))/(2*step));
            if(Mathf.Abs(frame.determinant)<.00001f)return false;
            var inverse=frame.inverse;
            var direction=inverse.MultiplyVector(ray.direction);float scale=direction.magnitude;
            var chartRay=new Ray(at+inverse.MultiplyVector(ray.origin-anchor),direction/scale);
            float limit=nearest*scale;
            if(!geometry.Intersect(chartRay,ref limit))return false;
            nearest=limit/scale;return true;
        }
        private PointerTarget PickSpaceShip(Vector2 point)
        {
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
            var target=new PointerTarget();
            var planet=simulation.FindPlanet(openPlanetId);
            var ray=sceneCamera.ScreenPointToRay(point);
            float depth=SurfaceHit(ray,out var ground)?ground.distance+.025f:300f;
            foreach(var u in planet.Units)
                if(!u.Destroyed && unitViews.TryGetValue(u.Id,out var view) && view.gameObject.activeInHierarchy &&
                    PickModel(view,ray,ref depth))
                    target=new PointerTarget{Id=u.Id,Owner=u.OwnerId};
            foreach(var b in planet.Buildings)
                if(!b.Destroyed && buildingViews.TryGetValue(b.Id,out var view) && view.gameObject.activeInHierarchy &&
                    simulation.CanSeeEntity(planet,PlayerFactionId,b.Id) && PickModel(view,ray,ref depth))
                    target=new PointerTarget{Id=b.Id,Owner=GameSimulation.BuildingOwner(planet,b),Building=true};
            if(target.Id==0)
            {
                var cell=SurfaceCellAtScreen(point);
                foreach(var u in planet.Units)
                {
                    if(u.Destroyed || !unitViews.TryGetValue(u.Id,out var view) || !view.gameObject.activeInHierarchy)continue;
                    var at=HexGrid.FromWorld(view.position.x,view.position.z);
                    if(at.X==cell.X && at.Y==cell.Y){target=new PointerTarget{Id=u.Id,Owner=u.OwnerId};return target;}
                }
                var b=BuildingAt(planet,cell.X,cell.Y);
                if(b!=null && !b.Destroyed && simulation.CanSeeEntity(planet,PlayerFactionId,b.Id))
                    target=new PointerTarget{Id=b.Id,Owner=GameSimulation.BuildingOwner(planet,b),Building=true};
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
                if(damaged && (target.Owner==PlayerFactionId || simulation.HasAccess(PlayerFactionId,target.Owner,planet.Id,AccessRight.Repair)) &&
                    actors.TrueForAll(id=>planet.Units.Exists(u=>u.Id==id && !u.Destroyed && u.Kind==UnitKind.MobileWorkshop)) &&
                    actors.Exists(id=>id!=target.Id))return WorldPointerAction.Repair;
                if(building!=null && building.Kind==BuildingKind.Workshop &&
                    planet.Units.Exists(u=>actors.Contains(u.Id) && simulation.CanUseWorkshop(planet,u,building)))return WorldPointerAction.WorkshopService;
            }
            if(target.Id!=0&&target.Owner!=PlayerFactionId)
            {
                if(!simulation.AtWar(PlayerFactionId,target.Owner))return WorldPointerAction.Blocked;
                bool armed=openPlanetId==0
                    ?simulation.State.Ships.Exists(s=>actors.Contains(s.Id)&&Definitions.SpaceWeapons[(int)s.Kind].Damage>0)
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
                var cell=SurfaceCellAtScreen(point);bool moved=false;
                foreach(long id in selectedUnits)moved=RequestUnitOrder(id,CommandKind.MoveUnit,cell.X,cell.Y)||moved;
                return moved;
            }
            var target=PointerTargetAtScreen(point);bool accepted=false;
            if(action==WorldPointerAction.Repair || action==WorldPointerAction.WorkshopService)
            {
                var planet=simulation.FindPlanet(openPlanetId);
                var station=planet.Buildings.Find(b=>b.Id==target.Id);
                foreach(var unit in planet.Units)
                {
                    if(!selectedUnits.Contains(unit.Id) || unit.Id==target.Id)continue;
                    if(action==WorldPointerAction.WorkshopService && !simulation.CanUseWorkshop(planet,unit,station))continue;
                    var order=action==WorldPointerAction.Repair?CommandKind.RepairTarget:CommandKind.WorkshopService;
                    accepted=RequestUnitOrder(unit.Id,order,0,0,target.Id)||accepted;
                }
                return accepted;
            }
            if(openPlanetId==0)
            {
                foreach(long id in selectedShips)
                {
                    var ship=simulation.State.Ships.Find(s=>s.Id==id);
                    if(ship!=null&&Definitions.SpaceWeapons[(int)ship.Kind].Damage>0)accepted=RequestInvasionOrder(CommandKind.AttackShip,id,target.Id)||accepted;
                }
            }
            else
            {
                var cell=SurfaceCellAtScreen(point);var planet=simulation.FindPlanet(openPlanetId);
                foreach(long id in selectedUnits)
                {
                    var unit=planet.Units.Find(u=>u.Id==id);
                    if(unit!=null&&Definitions.Get(unit.Kind).Damage>0)accepted=RequestUnitOrder(id,CommandKind.AttackTarget,cell.X,cell.Y,target.Id)||accepted;
                }
            }
            return accepted;
        }
        private void DrawUnitSelectionFrames(float scale)
        {
            foreach(long id in openPlanetId==0?selectedShips:selectedUnits)
            {
                var rect=UnitSelectionScreenRect(id,openPlanetId==0);if(rect.width==0||!sceneCamera.pixelRect.Overlaps(rect))continue;
                DrawTargetBrackets(new Rect(rect.x/scale,(Screen.height-rect.yMax)/scale,rect.width/scale,rect.height/scale),Cyan);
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
