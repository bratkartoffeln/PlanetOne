using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private bool supplyOverlay,planningSupply;
        private long supplyStart;
        private List<GridCell> supplyPreview;
        private string supplyError;
        private readonly List<Rect> supplyLabelRects=new List<Rect>();
        internal bool SupplyOverlayVisible {get{return supplyOverlay;}}
        internal bool SupplyPlanning {get{return planningSupply;}}
        internal Transform CourierView(long id){Transform view;return shipmentViews.TryGetValue(id,out view)?view:null;}
        public void ToggleSupplyOverlay(){supplyOverlay=!supplyOverlay;}
        public void BeginSupplyConnection()
        {
            CancelPlacement();if(openPlanetId==0||AtmosphereSurface)return;
            planningSupply=true;supplyStart=selectedBuildingId;
            Notify(supplyStart==0?"Startgebäude anklicken · Esc: abbrechen":"Zielgebäude oder neuen Bauplatz anklicken · Esc: abbrechen");
        }
        internal bool SelectSupplyEndpoint(int x,int y)
        {
            var p=simulation.FindPlanet(openPlanetId);if(!planningSupply||p==null)return false;
            if(supplyStart==0)
            {
                var b=p.Buildings.Find(v=>v.X==x&&v.Y==y&&!v.Destroyed&&GameSimulation.BuildingOwner(p,v)==PlayerFactionId);
                if(b==null){Notify("Ein eigenes Startgebäude wählen.");return false;}
                supplyStart=b.Id;supplyError=null;return true;
            }
            var path=simulation.PlanSupplyConnection(p.Id,PlayerFactionId,supplyStart,x,y,out supplyError);
            if(path==null){Notify(supplyError);return false;}
            bool accepted=SubmitIntent(new SimCommand{Kind=CommandKind.ConnectSupply,PlanetId=p.Id,ActorId=supplyStart,X=x,Y=y});
            if(accepted){planningSupply=false;supplyPreview=null;supplyStart=0;}
            return accepted;
        }
        private void DrawSupplyControls()
        {
            if(GUILayout.Button(supplyOverlay?"Logistikansicht aus · L":"Logistikansicht · L",buttonStyle,GUILayout.MinHeight(UiRowHeight())))ToggleSupplyOverlay();
            if(supplyOverlay)DrawRoadRemoval();
        }
        private void DrawRoadRemoval()
        {
            if(AtmosphereSurface || !GUILayout.Button(removingRoad?"Straßenrückbau beenden":"Straßenabschnitt abreißen",buttonStyle))return;
            bool start=!removingRoad;CancelPlacement();removingRoad=start;
            if(start)Notify("Straßenfeld anklicken · Esc zum Beenden");
        }
        private bool HandleSupplyPointer(int x,int y)
        {
            if(!planningSupply)return false;
            PreviewSupplyEndpoint(x,y);
            if(Input.GetMouseButtonDown(0))SelectSupplyEndpoint(x,y);
            return true;
        }
        internal bool PreviewSupplyEndpoint(int x,int y)
        {
            hoverX=x;hoverY=y;
            if(supplyPreview!=null)supplyCurves.Remove(supplyPreview);
            supplyPreview=supplyStart==0?null:simulation.PlanSupplyConnection(openPlanetId,PlayerFactionId,supplyStart,x,y,out supplyError);
            return supplyPreview!=null;
        }
        private void SupplySegment(Vector3 a,Vector3 b,Color color,float scale,bool arrow=false)
        {
            var x=WorldScreen(a);var y=WorldScreen(b);if(x.z<=0||y.z<=0)return;
            var from=new Vector2(x.x/scale,(Screen.height-x.y)/scale);var to=new Vector2(y.x/scale,(Screen.height-y.y)/scale);
            DrawMapLine(from,to,color,1.5f/scale);
            if(arrow&&(to-from).sqrMagnitude>100)
            {
                var tip=Vector2.Lerp(from,to,.62f);var direction=(to-from).normalized;var side=new Vector2(-direction.y,direction.x);
                DrawMapLine(tip,tip-direction*6/scale+side*3/scale,color,1.5f/scale);
                DrawMapLine(tip,tip-direction*6/scale-side*3/scale,color,1.5f/scale);
            }
        }
        private readonly Dictionary<List<GridCell>,List<Vector3>> supplyCurves=new Dictionary<List<GridCell>,List<Vector3>>();
        private readonly Dictionary<(long,long),List<GridCell>> requestedSupplyPaths=new Dictionary<(long,long),List<GridCell>>();
        private long supplyCacheTick=-1;
        private PlanetState supplyCachePlanet;
        private List<GridCell> DisplaySupplyPath(PlanetState p,long from,long to)
        {
            if(!requestedSupplyPaths.TryGetValue((from,to),out var path))
                requestedSupplyPaths[(from,to)]=path=simulation.SupplyPath(p.Id,from,to);
            return path;
        }

        private void SupplyLine(List<GridCell> path,Color color,float scale,ShipmentState trip=null)
        {
            if(path==null || path.Count<2)return;
            if(!supplyCurves.TryGetValue(path,out var points))
            {
                var route=trip??new ShipmentState(surfacePlanet){Path=path,Airborne=AtmosphereSurface};
                points=new List<Vector3>((path.Count-1)*6+1);supplyCurves[path]=points;
                for(int sample=0;sample<=(path.Count-1)*6;sample++)
                {
                    double distance=sample/6.0;
                    var center=GameSimulation.CourierPathPosition(route,distance,0);
                    var chart=ShipmentRoadPosition(route,distance,center,true);
                    var ground=TerrainPoint(chart);
                    points.Add(ground+ground.normalized*(AtmosphereSurface?.55f:.07f));
                }
            }
            var prev=SurfacePixel(points[0]);float untilTip=14;
            for(int i=1;i<points.Count;i++)
            {
                var next=SurfacePixel(points[i]);
                if(prev.z>0 && next.z>0)
                {
                    var a=new Vector2(prev.x,Screen.height-prev.y);var b=new Vector2(next.x,Screen.height-next.y);
                    var delta=b-a;float length=delta.magnitude;
                    DrawMapLine(a/scale,b/scale,color,1.5f/scale);
                    if(trip!=null && length>.01f)
                    {
                        var dir=delta/length;var side=new Vector2(-dir.y,dir.x);
                        while(untilTip<=length)
                        {
                            var tip=a+dir*untilTip;
                            DrawMapLine(tip/scale,(tip-dir*6+side*3)/scale,color,1.5f/scale);
                            DrawMapLine(tip/scale,(tip-dir*6-side*3)/scale,color,1.5f/scale);
                            untilTip+=46;
                        }
                        untilTip-=length;
                    }
                }
                prev=next;
            }
        }
        private void SupplyLabel(Vector3 position,string text,Color color,float scale)
        {
            var screen=WorldScreen(position);if(screen.z<=0||!IsWorldPoint(screen))return;
            var size=smallStyle.CalcSize(new GUIContent(text));
            var rect=new Rect(screen.x/scale-size.x*.5f-4,(Screen.height-screen.y)/scale-size.y-10,size.x+8,size.y+4);
            for(int i=0;i<8&&supplyLabelRects.Exists(other=>other.Overlaps(rect));i++)rect.y-=rect.height+3;
            if(supplyLabelRects.Exists(other=>other.Overlaps(rect))||rect.y<64/scale)return;
            supplyLabelRects.Add(rect);color.a=1;
            Fill(rect,new Color(.03f,.06f,.07f,.7f));
            var old=GUI.color;GUI.color=color;GUI.Label(new Rect(rect.x+4,rect.y+2,size.x,size.y),text,smallStyle);GUI.color=old;
        }
        private void DrawSupplyNetwork(float scale)
        {
            if(Event.current.type!=EventType.Repaint || openPlanetId==0 || surfacePlanet==null)return;
            if(!supplyOverlay && !planningSupply && selectedBuildingId==0 && !showTerrainLabels && surfacePlanet.Shipments.Count==0)return;
            if(supplyCacheTick!=simulation.State.Tick || supplyCachePlanet!=surfacePlanet)
            {
                supplyCacheTick=simulation.State.Tick;supplyCachePlanet=surfacePlanet;
                supplyCurves.Clear();requestedSupplyPaths.Clear();
            }
            supplyLabelRects.Clear();
            if(openPlanetId==0)return;var p=simulation.FindPlanet(openPlanetId);if(p.OwnerId!=PlayerFactionId)return;
            int waiting=0,moving=0,pending=0;
            foreach(var shipment in p.Shipments)
            {
                var source=p.Buildings.Find(b=>b.Id==shipment.SourceId);var target=p.Buildings.Find(b=>b.Id==shipment.TargetId);
                if(source==null||GameSimulation.BuildingOwner(p,source)!=PlayerFactionId)continue;
                bool trafficWait=shipment.Traffic!=null && shipment.Traffic.WaitTicks>8 && !shipment.RouteBlocked;
                if(shipment.RouteBlocked || trafficWait)waiting++;else moving++;
                bool relevant=supplyOverlay||shipment.SourceId==selectedBuildingId||shipment.TargetId==selectedBuildingId||shipment.HomeId==selectedBuildingId && selectedBuildingId!=0;
                Color color=trafficWait?new Color(1,.55f,.2f,.85f):new Color(.3f,.9f,.8f,.65f);
                if(relevant)
                {
                    SupplyLine(shipment.Path,color,scale,shipment);
                    var at=shipmentViews.TryGetValue(shipment.Id,out var model)?model.position:ShipmentRoadPosition(shipment);
                    string label=GameSimulation.IsConstructionVehicle(shipment)?"Baufahrzeug":shipment.ApproachingSource?"Leer zur Abholung":shipment.Phase==ShipmentPhase.Returning?"Rückfahrt zum Parkplatz":shipment.Amount>0?shipment.Amount+" "+Definitions.ResourceName(shipment.Resource):"Leerfahrt";
                    if(showTerrainLabels)SupplyLabel(at,label+(trafficWait?" · wartet":""),color,scale);
                }
                if(shipment.Phase==ShipmentPhase.Loading&&!shipment.ApproachingSource || shipment.Phase==ShipmentPhase.Unloading &&
                    shipmentViews.TryGetValue(shipment.Id,out var unloadingModel) && AtRenderedBerth(shipment,unloadingModel))
                {
                    var b=shipment.Phase==ShipmentPhase.Loading?source:target;
                    if(b!=null)
                    {
                        float progress=Mathf.Clamp01((float)(shipment.PhaseProgress/Definitions.TransferSeconds));
                        if(showTerrainLabels)SupplyLabel(BuildingPosition(b,.6f),(shipment.Phase==ShipmentPhase.Loading?"↑ Lädt ":"↓ Entlädt ")+shipment.Amount,Amber,scale);
                        var screen=WorldScreen(BuildingPosition(b,.25f+.25f*(shipment.Phase==ShipmentPhase.Loading?progress:1-progress)));
                        if(screen.z>0&&IsWorldPoint(screen))Fill(new Rect(screen.x/scale-4,(Screen.height-screen.y)/scale-4,8,8),Amber);
                    }
                }
            }
            foreach(var delivery in p.Deliveries)
                if(supplyOverlay||delivery.SourceId==selectedBuildingId||delivery.TargetId==selectedBuildingId)
                {
                    var origin=p.Buildings.Find(b=>b.Id==delivery.SourceId);
                    if(origin==null||GameSimulation.BuildingOwner(p,origin)!=PlayerFactionId)continue;
                    pending++;
                    var path=DisplaySupplyPath(p,delivery.SourceId,delivery.TargetId);
                    SupplyLine(path,new Color(1,.65f,.25f,.4f),scale);
                }
            if(selectedBuildingId!=0&&!supplyOverlay)
            {
                var hq=p.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters&&GameSimulation.BuildingOwner(p,b)==PlayerFactionId);
                if(hq!=null&&p.Buildings.Exists(b=>b.Id==selectedBuildingId&&GameSimulation.BuildingOwner(p,b)==PlayerFactionId))SupplyLine(DisplaySupplyPath(p,hq.Id,selectedBuildingId),new Color(.3f,.8f,.85f,.3f),scale);
            }
            if(planningSupply)
            {
                SupplyLine(supplyPreview,new Color(.3f,1,.5f,.9f),scale);
                if(supplyStart!=0&&supplyPreview==null)
                {
                    var b=p.Buildings.Find(v=>v.Id==supplyStart);
                    if(b!=null)SupplySegment(BuildingPosition(b,.2f),SurfacePosition(hoverX,.2f,hoverY),new Color(1,.25f,.2f,.8f),scale);
                }
            }
            if(supplyOverlay||planningSupply)
            {
                var viewport=WorldViewport;
                GUI.Label(new Rect(viewport.x/scale+12,(Screen.height-viewport.yMax)/scale+12,650,30),planningSupply?
                    (supplyStart==0?"VERBINDUNG · Startgebäude wählen":supplyError??"VERBINDUNG · Zielgebäude oder Bauplatz wählen"):
                    "LOGISTIK · "+moving+" aktiv · "+waiting+" warten · "+pending+" Lieferungen offen · L: aus",smallStyle);
            }
        }
    }
}
