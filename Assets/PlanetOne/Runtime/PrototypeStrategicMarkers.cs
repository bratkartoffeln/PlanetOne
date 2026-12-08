using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        internal const float MarkerDiameter=24f;
        private enum MarkerLayer { Logistics, Dock, Unit }
        private sealed class StrategicMarker
        {
            public Vector2 Pixel;
            public int Owner;
            public HudIcon Icon;
            public MarkerLayer Layer;
            public readonly List<long> Members=new List<long>();
        }
        private readonly List<StrategicMarker> strategicMarkers=new List<StrategicMarker>();
        private int markerCount,strategicMarkerFrame=-1,markerPlanet;
        private GameSimulation markerSession;
        private GUIStyle markerNumber;
        private bool StrategicZoom => !viewFlightActive && (openPlanetId==0
            ? sceneCamera.orthographicSize>=sceneCamera.pixelHeight*.008f : surfaceZoom>=12f);

        private void AddMarker(Transform view,long id,int owner,HudIcon icon,MarkerLayer layer)
        {
            if(view==null || !view.gameObject.activeInHierarchy)return;
            Vector3 pixel;
            if(openPlanetId==0)pixel=sceneCamera.WorldToScreenPoint(view.position);
            else
            {
                var anchor=view.GetComponent<ColonyModelAnchor>();
                if(anchor==null)return;
                var point=anchor.Frame.MultiplyPoint3x4(view.position);
                if(Vector3.Dot(point,-sceneCamera.transform.forward)<=0)return;
                pixel=SurfacePixel(point);
            }
            if(pixel.z<=0 || !sceneCamera.pixelRect.Contains(pixel))return;
            for(int i=0;i<markerCount;i++)
            {
                var group=strategicMarkers[i];
                if(layer==MarkerLayer.Dock || group.Owner!=owner || group.Layer!=layer ||
                    (group.Pixel-(Vector2)pixel).sqrMagnitude>MarkerDiameter*MarkerDiameter)continue;
                group.Members.Add(id);
                if(group.Icon!=icon)group.Icon=layer==MarkerLayer.Logistics?HudIcon.Supply:openPlanetId==0?HudIcon.Fleet:HudIcon.Units;
                return;
            }
            if(markerCount==strategicMarkers.Count)strategicMarkers.Add(new StrategicMarker());
            var marker=strategicMarkers[markerCount++];
            marker.Members.Clear();marker.Members.Add(id);marker.Owner=owner;marker.Pixel=pixel;marker.Layer=layer;marker.Icon=icon;
        }

        private void GatherStrategicMarkers()
        {
            if(strategicMarkerFrame==Time.frameCount && markerSession==simulation && markerPlanet==openPlanetId)return;
            strategicMarkerFrame=Time.frameCount;markerSession=simulation;markerPlanet=openPlanetId;markerCount=0;
            if(openPlanetId==0)
            {
                foreach(long id in visibleDocks)
                {
                    var port=simulation.FindBuilding(id);
                    if(port!=null && cargoDocks.TryGetValue(id,out var dock))
                        AddMarker(dock,id,GameSimulation.BuildingOwner(simulation.FindPlanet(port.PlanetId),port),HudIcon.Supply,MarkerLayer.Dock);
                }
                foreach(var ship in simulation.State.Ships)
                {
                    if(!visibleShipIds.Contains(ship.Id) || !shipViews.TryGetValue(ship.Id,out var model))continue;
                    var icon=ship.Kind==ShipKind.SurveyShip?HudIcon.Spectrum:ship.Kind==ShipKind.Freighter?HudIcon.Supply:
                        ship.Kind==ShipKind.OrbitalYard?HudIcon.Build:ship.Kind==ShipKind.ColonyShip?HudIcon.Planet:HudIcon.Fleet;
                    AddMarker(model,ship.Id,ship.OwnerId,icon,MarkerLayer.Unit);
                }
                return;
            }
            var planet=simulation.FindPlanet(openPlanetId);
            foreach(var trip in visibleCouriers)
            {
                if(!shipmentViews.TryGetValue(trip.Id,out var model))continue;
                var source=planet.Buildings.Find(b=>b.Id==trip.SourceId);
                int owner=source==null?planet.OwnerId:GameSimulation.BuildingOwner(planet,source);
                AddMarker(model,trip.Id,owner,trip.Phase>=ShipmentPhase.BuilderOutbound?HudIcon.Build:HudIcon.Supply,MarkerLayer.Logistics);
            }
            foreach(var unit in planet.Units)
            {
                if(unit.Destroyed || !unitViews.TryGetValue(unit.Id,out var model))continue;
                var icon=unit.Kind==UnitKind.MobileWorkshop || unit.Kind==UnitKind.Engineer?HudIcon.Build:
                    unit.Kind==UnitKind.SurveyBoat?HudIcon.Fleet:unit.Kind==UnitKind.Infantry || unit.Kind==UnitKind.AntiTank?HudIcon.Infantry:HudIcon.Tank;
                AddMarker(model,unit.Id,unit.OwnerId,icon,MarkerLayer.Unit);
            }
        }

        internal Rect StrategicUnitRect(long id)
        {
            if(!StrategicZoom)return Rect.zero;
            GatherStrategicMarkers();
            for(int i=0;i<markerCount;i++)
            {
                var m=strategicMarkers[i];
                if(m.Layer==MarkerLayer.Unit && m.Members.Contains(id))
                    return new Rect(m.Pixel-Vector2.one*(MarkerDiameter*.5f),Vector2.one*MarkerDiameter);
            }
            return Rect.zero;
        }
        private StrategicMarker PickStrategicUnit(Vector2 pixel)
        {
            if(!StrategicZoom)return null;
            GatherStrategicMarkers();
            for(int i=markerCount-1;i>=0;i--)
            {
                var m=strategicMarkers[i];
                if(m.Layer==MarkerLayer.Unit && (m.Pixel-pixel).sqrMagnitude<=MarkerDiameter*MarkerDiameter*.25f)return m;
            }
            return null;
        }
        private bool SelectStrategicGroup(Vector2 pixel,bool additive)
        {
            var group=PickStrategicUnit(pixel);
            if(group==null || group.Owner!=PlayerFactionId || group.Members.Count<2)return false;
            if(!additive)(openPlanetId==0?selectedShips:selectedUnits).Clear();
            foreach(long id in group.Members)
            {
                if(openPlanetId==0)SelectShip(id,true);else SelectUnit(id,true);
            }
            return true;
        }
        private void DrawStrategicMarkers(float scale)
        {
            if(!StrategicZoom || Event.current.type!=EventType.Repaint)return;
            GatherStrategicMarkers();
            var previous=GUI.color;
            float radius=MarkerDiameter/(2*scale);
            if(markerNumber==null)markerNumber=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()};
            markerNumber.fontSize=Mathf.Max(8,Mathf.RoundToInt(11/scale));
            markerNumber.normal.textColor=Color.white;
            for(int i=0;i<markerCount;i++)
            {
                var m=strategicMarkers[i];
                var center=new Vector2(m.Pixel.x,Screen.height-m.Pixel.y)/scale;
                var rect=new Rect(center.x-radius,center.y-radius,radius*2,radius*2);
                Color edge=DiplomaticColor(m.Owner);
                GUI.color=Color.white;
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,edge,0,radius);
                float inset=1.6f/scale;
                GUI.DrawTexture(new Rect(rect.x+inset,rect.y+inset,rect.width-2*inset,rect.height-2*inset),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.035f,.07f,.10f,.98f),0,radius);
                GUI.color=edge;
                GUI.DrawTexture(new Rect(center.x-radius*.72f,center.y-radius*.72f,radius*1.44f,radius*1.44f),HudSymbol(m.Icon));
                if(m.Members.Count<=1)continue;
                GUI.color=Color.white;
                var badge=new Rect(rect.xMax-5/scale,rect.y-3/scale,Mathf.Max(14,7*m.Members.Count.ToString().Length+4)/scale,14/scale);
                GUI.DrawTexture(badge,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.06f,.12f,.16f),0,4/scale);
                GUI.Label(badge,m.Members.Count.ToString(),markerNumber);
            }
            GUI.color=previous;
        }
    }
}
