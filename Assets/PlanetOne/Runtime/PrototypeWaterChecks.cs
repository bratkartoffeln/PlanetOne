using System;
using System.Collections;
using System.IO;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        // Use the rendered water as the pixel mask so a nearby bank or a bridge
        // does not turn a legitimate land-grid pixel into a false positive.
        private void CheckRiverGrid()
        {
            var water=GameObject.Find("Ozean").GetComponent<Renderer>();
            var setting=Shader.GetGlobalFloat("_PlanetOneGrid");
            Texture2D on=null,off=null,dry=null;
            try
            {
                Shader.SetGlobalFloat("_PlanetOneGrid",1);on=CaptureSkyFrame("river-grid-on");
                Shader.SetGlobalFloat("_PlanetOneGrid",0);off=CaptureSkyFrame("river-grid-off");
                water.enabled=false;dry=CaptureSkyFrame("river-water-mask");
                var a=on.GetPixels32();var b=off.GetPixels32();var c=dry.GetPixels32();
                int waterPixels=0,gridPixels=0;
                int Difference(Color32 s,Color32 t)=>Math.Abs(s.r-t.r)+Math.Abs(s.g-t.g)+Math.Abs(s.b-t.b);
                for(int y=2;y<on.height-2;y+=2)for(int x=2;x<on.width-2;x+=2)
                {
                    int i=y*on.width+x;
                    if(Difference(b[i],c[i])<42 || Difference(b[i-1],c[i-1])<42 ||
                        Difference(b[i+1],c[i+1])<42 || Difference(b[i-on.width],c[i-on.width])<42 ||
                        Difference(b[i+on.width],c[i+on.width])<42)continue;
                    waterPixels++;if(Difference(a[i],b[i])>5)gridPixels++;
                }
                Require(waterPixels>500 && gridPixels<waterPixels*.002,
                    "River pixels unaffected by the construction grid: "+waterPixels+" sampled, "+gridPixels+" changed");
            }
            finally
            {
                Shader.SetGlobalFloat("_PlanetOneGrid",setting);water.enabled=true;
                if(on!=null)Destroy(on);if(off!=null)Destroy(off);if(dry!=null)Destroy(dry);
            }
        }

        private IEnumerator RunWaterChecks()
        {
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-referenceSave");
            Require(index>=0 && index+1<args.Length,"Waterway production save supplied");
            File.Copy(args[index+1],controller.ActiveSavePath,true);
            Require(controller.LoadGame(),"Loaded the paid coastal production run");
            controller.SetSimulationPaused(true);controller.SetMenuVisible(false);controller.SetView(1);
            controller.CloseContextPanel();
            var game=controller.Simulation;var p=game.FindPlanet(1);
            var bridge=p.Buildings.Find(b=>b.Kind==BuildingKind.Bridge && b.Built);
            var yard=p.Buildings.Find(b=>b.Kind==BuildingKind.Shipyard && b.Built);
            var boat=p.Units.Find(u=>u.Kind==UnitKind.SurveyBoat);
            Require(bridge!=null && yard!=null && boat!=null,"Completed bridge, coastal yard and boat in the saved colony");
            var point=HexGrid.ToWorld(bridge.X,bridge.Y);
            controller.SetSurfaceFocus(new Vector3((float)point.X,0,(float)point.Y));
            controller.SetOrbitCamera(-35,55);controller.SetColonyZoom(3);
            // Photograph at local noon with paused ships and buildings.
            var normal=PrototypeController.GlobeNormal(p,(float)point.X,bridge.Y);
            long start=game.State.Tick,noon=start;float best=-2;
            for(int i=0;i<24;i++)
            {
                game.State.Tick=start+(long)(i*PlanetEnvironment.RotationSeconds(p.Kind)/24/(Definitions.TickSeconds*OrbitalMotion.CelestialSecondsPerGameSecond));
                yield return null;
                float elevation=Vector3.Dot(normal,controller.ColonySunDirection);
                if(elevation>best){best=elevation;noon=game.State.Tick;}
            }
            game.State.Tick=noon;yield return null;
            Require(GameObject.Find("Ozean").GetComponent<Renderer>().sharedMaterial.shader.name=="PlanetOne/OceanSurface" &&
                GameObject.Find("Brückendeck")!=null && GameObject.Find("Werftkran")!=null &&
                controller.UnitView(boat.Id).GetComponentInChildren<MeshRenderer>()!=null,"River water, bridge deck, crane and boat are rendered");
            var waterMesh=GameObject.Find("Ozean").GetComponent<MeshFilter>().sharedMesh;
            var terrainMesh=GameObject.Find("Durchgehendes Relief").GetComponent<MeshFilter>().sharedMesh;
            Require(waterMesh.GetIndexCount(0)<terrainMesh.GetIndexCount(0),
                "Water geometry at the river and lakes: "+waterMesh.GetIndexCount(0)/3+" triangles, full terrain: "+terrainMesh.GetIndexCount(0)/3);
            CheckRiverGrid();
            yield return Capture("river-bridge.png");
            Require(captureFailure==null && ScreenshotExists(Path.Combine(outputDirectory,"river-bridge.png")),"River crossing recorded");
            int lake=0;
            for(;lake<p.Terrain.Length;lake++)
            {
                if(p.Terrain[lake]!=Waterways.Lake)continue;
                bool interior=true;
                for(int d=0;d<6;d++)
                {
                    var n=PlanetGrid.Neighbor(p,lake%p.Width,lake/p.Width,d);
                    if(p.Terrain[n.Y*p.Width+n.X]!=Waterways.Lake)interior=false;
                }
                if(interior)break;
            }
            Require(lake<p.Terrain.Length,"Interior lake cell for a clear view of the hull");
            controller.SetSimulationPaused(false);
            game.Enqueue(new SimCommand{Id=game.NextCommandId(),IssuerId=1,PlanetId=1,Kind=CommandKind.MoveUnit,ActorId=boat.Id,X=lake%p.Width,Y=lake/p.Width});
            game.Step();
            for(int i=0;i<1500 && boat.Order!=UnitOrder.Hold;i++)game.Step();
            controller.SetSimulationPaused(true);
            Require(HexGrid.CellAt(boat.X,boat.Y).Equals(new GridCell(lake%p.Width,lake/p.Width)),"Boat sailed from beneath the bridge to the lake");
            point=HexGrid.ToWorld(boat.X,boat.Y);controller.SetSurfaceFocus(new Vector3((float)point.X,0,(float)point.Y));
            controller.SetOrbitCamera(-35,80);
            normal=PrototypeController.GlobeNormal(p,(float)point.X,lake/p.Width);
            best=-2;start=game.State.Tick;
            for(int i=0;i<24;i++)
            {
                game.State.Tick=start+(long)(i*PlanetEnvironment.RotationSeconds(p.Kind)/24/(Definitions.TickSeconds*OrbitalMotion.CelestialSecondsPerGameSecond));
                yield return null;
                float elevation=Vector3.Dot(normal,controller.ColonySunDirection);
                if(elevation>best){best=elevation;noon=game.State.Tick;}
            }
            game.State.Tick=noon;yield return null;yield return Capture("lake-boat.png");
            var hull=controller.UnitView(boat.Id).gameObject;
            var afloat=CaptureSkyFrame("lake-boat-world");
            hull.SetActive(false);var without=CaptureSkyFrame("lake-boat-water");hull.SetActive(true);
            var pixels=afloat.GetPixels32();var background=without.GetPixels32();int visible=0;
            for(int i=0;i<pixels.Length;i++)
                if(Mathf.Abs(pixels[i].r-background[i].r)+Mathf.Abs(pixels[i].g-background[i].g)+Mathf.Abs(pixels[i].b-background[i].b)>36)visible++;
            Destroy(afloat);Destroy(without);
            Require(visible>450,"Visible boat hull on the lake ("+visible+" contrasting pixels)");
            point=HexGrid.ToWorld(yard.X,yard.Y);controller.SetSurfaceFocus(new Vector3((float)point.X,0,(float)point.Y));
            game.State.Tick=start;yield return null;
            Require(controller.SelectBuilding(yard.Id),"Coastal shipyard opens its production catalogue");
            yield return null;yield return Capture("coastal-yard.png");
            Require(captureFailure==null && ScreenshotExists(Path.Combine(outputDirectory,"lake-boat.png")) &&
                ScreenshotExists(Path.Combine(outputDirectory,"coastal-yard.png")),"Boat and production catalogue recorded");
        }
    }
}
