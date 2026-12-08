using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        internal const float MarkerDiameter=28.8f;
        private readonly Dictionary<Color32,Texture2D> markerDiscs=new Dictionary<Color32,Texture2D>();
        private enum MarkerLayer { Logistics, Dock, Unit, Headquarters }
        private sealed class StrategicMarker
        {
            public Vector2 Pixel;
            public Vector2 Anchor;
            public Rect DrawBounds;
            public int Owner;
            public HudIcon Icon;
            public MarkerLayer Layer;
            public readonly List<long> Members=new List<long>();
        }
        private readonly List<StrategicMarker> strategicMarkers=new List<StrategicMarker>();
        private int markerCount,strategicMarkerFrame=-1,markerPlanet;
        private GameSimulation markerSession;
        private GUIStyle markerNumber;
        private bool StrategicZoom => !viewFlightActive && sceneCamera.orthographicSize>=.75f*(openPlanetId==0
            ? sceneCamera.pixelHeight*.008f : surfacePlanet!=null?SurfaceOrthoSize(surfacePlanet,12f):float.PositiveInfinity);

        private Texture2D MarkerDisc(Color32 team)
        {
            if(markerDiscs.TryGetValue(team,out var texture))return texture;
            // Bake both edges together. Two separately rasterized rounded GUI
            // rectangles can change the apparent ring thickness as they move.
            const int size=96;
            var pixels=new Color32[size*size];
            var fill=new Color(.035f,.07f,.10f,.98f);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                var offset=new Vector2(x+.5f-size*.5f,y+.5f-size*.5f);
                float depth=MarkerDiameter*(.5f-offset.magnitude/size);
                var color=Color.Lerp(team,fill,Mathf.SmoothStep(0,1,depth-1.6f));
                color.a*=Mathf.SmoothStep(0,1,depth);
                pixels[y*size+x]=color;
            }
            texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Einheitenmarker",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(false,true);markerDiscs.Add(team,texture);
            return texture;
        }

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
            Vector2 projected=pixel;
            if(layer==MarkerLayer.Headquarters)
            {
                // Keep the command centre clickable when a fleet of parked units
                // projects onto the same few pixels. A leader retains its location.
                for(int attempt=0;attempt<16;attempt++)
                {
                    bool overlap=false;
                    for(int i=0;i<markerCount;i++)
                        if((strategicMarkers[i].Pixel-(Vector2)pixel).sqrMagnitude<MarkerDiameter*MarkerDiameter*1.6f){overlap=true;break;}
                    if(!overlap && sceneCamera.pixelRect.Contains(pixel))break;
                    float angle=attempt*Mathf.PI/4;
                    pixel=(Vector3)(projected+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*MarkerDiameter*(1.5f+attempt/8));
                }
            }
            for(int i=0;i<markerCount;i++)
            {
                var group=strategicMarkers[i];
                if(layer==MarkerLayer.Dock || layer==MarkerLayer.Headquarters || group.Owner!=owner || group.Layer!=layer ||
                    (group.Pixel-(Vector2)pixel).sqrMagnitude>MarkerDiameter*MarkerDiameter)continue;
                group.Members.Add(id);
                if(group.Icon!=icon)group.Icon=layer==MarkerLayer.Logistics?HudIcon.Supply:openPlanetId==0?HudIcon.Fleet:HudIcon.Units;
                return;
            }
            if(markerCount==strategicMarkers.Count)strategicMarkers.Add(new StrategicMarker());
            var marker=strategicMarkers[markerCount++];
            marker.Members.Clear();marker.Members.Add(id);marker.Owner=owner;marker.Pixel=pixel;marker.Anchor=projected;marker.Layer=layer;marker.Icon=icon;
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
            foreach(var building in planet.Buildings)
                if(building.Kind==BuildingKind.Headquarters && !building.Destroyed && GameSimulation.BuildingOwner(planet,building)==PlayerFactionId &&
                    buildingViews.TryGetValue(building.Id,out var model))
                    AddMarker(model,building.Id,PlayerFactionId,HudIcon.Headquarters,MarkerLayer.Headquarters);
        }

        private long lastHeadquartersClick;
        private float headquartersClickTime;
        private bool ClickHeadquartersMarker(Vector2 pixel)
        {
            if(!StrategicZoom)return false;
            GatherStrategicMarkers();
            for(int i=markerCount-1;i>=0;i--)
            {
                var marker=strategicMarkers[i];
                if(marker.Layer!=MarkerLayer.Headquarters || (marker.Pixel-pixel).sqrMagnitude>MarkerDiameter*MarkerDiameter*.25f)continue;
                long id=marker.Members[0];
                bool twice=lastHeadquartersClick==id && Time.unscaledTime-headquartersClickTime<=ListDoubleClickSeconds;
                lastHeadquartersClick=twice?0:id;headquartersClickTime=Time.unscaledTime;
                SelectBuilding(id);
                if(twice && buildingViews.TryGetValue(id,out var model))FlyToHeadquarters(model.position);
                return true;
            }
            lastHeadquartersClick=0;return false;
        }

        internal Rect StrategicUnitRect(long id,bool headquarters=false)
        {
            if(!StrategicZoom)return Rect.zero;
            GatherStrategicMarkers();
            for(int i=0;i<markerCount;i++)
            {
                var m=strategicMarkers[i];
                if(m.Layer==(headquarters?MarkerLayer.Headquarters:MarkerLayer.Unit) && m.Members.Contains(id))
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
            markerNumber.fontSize=Mathf.Max(8,Mathf.RoundToInt(13.2f/scale));
            markerNumber.normal.textColor=Color.white;
            for(int i=0;i<markerCount;i++)
            {
                var m=strategicMarkers[i];
                var center=new Vector2(m.Pixel.x,Screen.height-m.Pixel.y)/scale;
                var rect=new Rect(center.x-radius,center.y-radius,radius*2,radius*2);
                Color edge=DiplomaticColor(m.Owner);
                GUI.color=Color.white;
                if(m.Layer==MarkerLayer.Headquarters && m.Anchor!=m.Pixel)
                    DrawMapLine(new Vector2(m.Anchor.x,Screen.height-m.Anchor.y)/scale,center,edge,1/scale);
                GUI.DrawTexture(rect,MarkerDisc(edge));
                GUI.color=edge;
                GUI.DrawTexture(new Rect(center.x-radius*.72f,center.y-radius*.72f,radius*1.44f,radius*1.44f),HudSymbol(m.Icon));
                var bounds=rect;
                GUI.color=Color.white;
                if(m.Members.Count>1)
                {
                    string count=m.Members.Count.ToString();
                    var badge=new Rect(rect.xMax-6/scale,rect.y-3.6f/scale,Mathf.Max(14,7*count.Length+4)*1.2f/scale,16.8f/scale);
                    GUI.DrawTexture(badge,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.06f,.12f,.16f),0,4/scale);
                    GUI.Label(badge,count,markerNumber);
                    bounds.xMax=badge.xMax;bounds.yMin=badge.yMin;
                }
                m.DrawBounds=bounds;
            }
            GUI.color=previous;
        }
    }
}
