using System.Collections;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunSupplyNetworkChecks()
        {
            controller.SetSettingsVisible(false);controller.SetMenuVisible(false);controller.CloseCommandMenu();
            controller.StartPlanetEnvironmentFixture();controller.SetSimulationPaused(true);controller.SetView(1);controller.CloseContextPanel();
            if(controller.SupplyOverlayVisible)controller.ToggleSupplyOverlay();
            yield return null;yield return null;
            var p=controller.Simulation.FindPlanet(1);var hq=p.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            string before=SaveCodec.ToJson(controller.Simulation.State);
            Require(controller.RenderedTrailCount==0 || p.Trails.Exists(t=>t.Strokes!=null && t.Strokes.Exists(s=>s.Mud)),
                "Only frequently used roads are visible in the normal view");
            yield return Capture("supply-normal.png");Require(captureFailure==null,"Uncluttered normal supply view captured");
            Require(controller.HandleShortcut(KeyCode.L)&&controller.SupplyOverlayVisible,"L opens the logistics overlay");
            yield return Capture("supply-overlay.png");Require(captureFailure==null,"Network overlay captured");
            controller.ToggleSupplyOverlay();controller.SelectBuilding(hq.Id);controller.CloseContextPanel();
            yield return Capture("supply-building-selection.png");Require(captureFailure==null,"Selected building supply view captured");
            Require(SaveCodec.ToJson(controller.Simulation.State)==before,"Overlay and selection do not change the shared simulation");
            controller.SelectBuilding(0);
            int tx=-1,ty=-1;
            for(int y=8;y<p.Height && tx<0;y++)for(int x=10;x<p.Width && tx<0;x++)
                if(!p.Roads[y*p.Width+x] && controller.Simulation.ValidatePlacement(1,BuildingKind.SolarPlant,x,y)==null){tx=x;ty=y;}
            Require(tx>=0,"A free building site is reachable across open ground");
            Require(controller.RequestConstruction(1,BuildingKind.SolarPlant,tx,ty),"A paid construction order needs no road");
            AdvanceSeconds(Definitions.TickSeconds);
            var site=p.Buildings.Find(b=>b.X==tx && b.Y==ty);
            Require(site!=null,"Ordered site exists at the chosen destination");
            ShipmentState cargo=null;
            for(int i=0;i<1200 && cargo==null;i++)
            {
                AdvanceSeconds(Definitions.TickSeconds);
                cargo=p.Shipments.Find(s=>s.TargetId==site.Id && s.Amount>0 && s.Phase==ShipmentPhase.InTransit && s.DistanceTravelled>2 && !GameSimulation.GroundCourierDocked(s));
            }
            Require(cargo!=null,"A loaded courier drives to the ordered site");
            var point=GameSimulation.GroundCourierPosition(cargo);controller.SetSurfaceFocus(new Vector3((float)point.X,0,(float)point.Y));
            controller.SelectBuilding(cargo.TargetId);controller.CloseContextPanel();yield return null;yield return null;
            Require(controller.CourierView(cargo.Id)!=null&&controller.CourierView(cargo.Id).Find("Ladebehälter").gameObject.activeInHierarchy,"Actual moving courier shows its real loaded container");
            yield return Capture("supply-live-delivery.png");Require(captureFailure==null,"Selected delivery route and full-size loaded courier captured");
            var driven=new System.Collections.Generic.List<Vector2>();
            for(int i=0;i<1600 && cargo.Phase==ShipmentPhase.InTransit;i++)
            {
                if(i%5==0)
                {
                    var position=controller.ShipmentRoadPosition(cargo);
                    driven.Add(new Vector2(position.x,position.z));
                }
                AdvanceSeconds(Definitions.TickSeconds);
            }
            Require(cargo.Phase==ShipmentPhase.Unloading,"Courier reached the construction apron");
            yield return null;yield return null;
            var unloading=controller.CourierView(cargo.Id);
            var building=controller.ConstructionView(site.Id);
            var bay=building.GetComponent<ColonyActivity>().LoadingPoint;
            Vector3 stop=controller.ShipmentRoadPosition(cargo);
            var door=System.Array.Find(building.GetComponentsInChildren<RollingDoor>(true),v=>v.name=="Motorgitter");
            Require(building.Find("Baustellenausstattung/Materialannahme/Abladepalette").gameObject.activeInHierarchy,
                "The first unloading already has a visible receiving pallet at the site");
            var physicalDoor=building.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(door.transform.position);
            var physicalTruck=unloading.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(unloading.position);
            Require(GameSimulation.UsesEdgeBerths(cargo) && Vector3.Distance(physicalDoor,physicalTruck)>.15f,
                "The courier stops at the building perimeter and leaves the door to the cargo");
            bay=new SimPoint(stop.x,stop.z);
            // Render the measured journey with an established traffic history. The
            // simulation suite separately drives the tenth and fifty-first passages.
            foreach(var edge in p.Trails)if(edge.Strokes!=null)foreach(var strip in edge.Strokes)
            {strip.Mud=true;strip.Passes=TrailStroke.MudPasses;strip.RecentPasses=null;}
            AdvanceSeconds(Definitions.TickSeconds);yield return null;
            var access=controller.WornRoadMesh;
            Require(access!=null,"Completed delivery leaves a trail inside the building hex");
            var trace=access.uv2;
            float widestMiss=0;
            foreach(var position in driven)
            {
                float closest=float.MaxValue;
                for(int i=0;i<trace.Length;i+=2)closest=Mathf.Min(closest,Vector2.Distance(trace[i],position));
                widestMiss=Mathf.Max(widestMiss,closest);
            }
            Require(driven.Count>0 && widestMiss<.20f,"Driven freight positions match the worn road through bends and docking: "+widestMiss);
            bool reachesBay=System.Array.Exists(trace,end=>{
                var at=PlanetGrid.SurfaceImage(p.Width,p.Height,bay,new SimPoint(end.x,end.y),out _);
                return System.Math.Abs(at.X-bay.X)+System.Math.Abs(at.Y-bay.Y)<.001;
            });
            Require(reachesBay,
                "The worn approach includes the truck's actual stopping position");
            var atSite=SurfaceSite.Position(site.X,site.Y,site.Site);
            Vector3 ToWorld(SimPoint q)=>PrototypeController.GlobeNormal(p,(float)q.X,(float)(q.Y/HexGrid.RowHeight))*(float)PlanetGrid.SurfaceRadius(p);
            var centre=ToWorld(atSite);float stopDistance=Vector3.Distance(centre,ToWorld(bay));
            Require(System.Array.Exists(trace,end=>Vector3.Distance(ToWorld(new SimPoint(end.x,end.y)),centre)<stopDistance-.10f),
                "A used loading apron joins the driven road to the building itself");
            var crate=unloading.Find("Ladebehälter");var bed=crate.localPosition;
            AdvanceSeconds(Definitions.TransferSeconds*.5);yield return null;
            Require(unloading.gameObject.activeInHierarchy && crate.gameObject.activeInHierarchy && (crate.localPosition-bed).magnitude>.12f,
                "Unloading at a construction site moves the real cargo model while the courier stays visible");
            var halfway=unloading.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(crate.position);
            AdvanceSeconds(Definitions.TransferSeconds*.3);yield return null;yield return null;
            var nearDoor=unloading.GetComponent<ColonyModelAnchor>().Frame.MultiplyPoint3x4(crate.position);
            Require(Vector3.Distance(nearDoor,physicalDoor)<Vector3.Distance(halfway,physicalDoor),
                "The unloading cargo moves from its drop point towards the real door");
            controller.SetSurfaceFocus(unloading.position);
            Camera.main.orthographicSize=1.6f;controller.CaptureWorld(System.IO.Path.Combine(outputDirectory,"construction-delivery.png"));
            for(int i=0;i<100 && cargo.Phase!=ShipmentPhase.Returning;i++)AdvanceSeconds(Definitions.TickSeconds);
            Require(cargo.Phase==ShipmentPhase.Returning && GameSimulation.CourierDestination(cargo)==cargo.HomeId,"Empty courier returns to its parking depot after construction delivery");
            Require(Vector3.Distance(controller.ShipmentRoadPosition(cargo),stop)<.001f,
                "Unloading and the return route share exactly the same dock");
            AdvanceSeconds(.35);yield return null;yield return null;
            Require(controller.CourierView(cargo.Id)!=null && !crate.gameObject.activeSelf,"Empty return has no container");
            yield return Capture("depot-return.png");
            bool workedAtSite=false;
            for(int i=0;i<120 && !site.Built;i++)
            {
                AdvanceSeconds(1);
                var builder=p.Shipments.Find(s=>s.TargetId==site.Id && s.Phase==ShipmentPhase.Building);
                if(builder==null || workedAtSite)continue;
                yield return null;
                var work=GameSimulation.GroundCourierPosition(builder);
                Vector3 actual=controller.CourierView(builder.Id).position;
                Require(GameSimulation.UsesEdgeBerths(builder) && Vector2.Distance(new Vector2(actual.x,actual.z),new Vector2((float)work.X,(float)work.Y))<.4f,
                    "The crane works at the assigned side of the site");
                workedAtSite=true;
            }
            Require(workedAtSite,"Observed the working construction vehicle");
            Require(site.Built && !p.Roads[ty*p.Width+tx],"Delivered materials and a builder finish the site without road construction");
            foreach(var edge in p.Trails)if(edge.Strokes!=null)foreach(var strip in edge.Strokes)
                if(strip.Mud)strip.Passes=TrailStroke.AsphaltPasses;
            AdvanceSeconds(Definitions.TickSeconds);yield return null;yield return null;
            Require(System.Array.Exists(controller.WornRoadMesh.colors32,c=>c.r==255),"Paved roads use the durable asphalt surface");
            yield return Capture("paved-loading-approaches.png");
            controller.SetView(0);
        }
    }
}
