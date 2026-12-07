using System.Collections;
using System.IO;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator CheckNightSkyAndInertia()
        {
            controller.SetSimulationPaused(true);
            var game=controller.Simulation;
            var world=game.FindPlanet(1);
            var hq=world.Buildings.Find(building=>building.Kind==BuildingKind.Headquarters);
            var tank=InvasionFixture.AddUnit(game,1,1,UnitKind.Tank,hq.X+1,hq.Y);
            var infantry=InvasionFixture.AddUnit(game,1,1,UnitKind.Infantry,hq.X,hq.Y+1);
            controller.SetView(1);controller.CloseContextPanel();controller.SetColonyZoom(24);
            var camera=Camera.main;
            var start=camera.pixelRect.center;
            var end=start+new Vector2(62,24);
            var terrain=GameObject.Find("Durchgehendes Relief").GetComponent<MeshCollider>();
            Require(terrain.Raycast(camera.ScreenPointToRay(start),out var landmark,Camera.main.farClipPlane) && controller.BeginSurfacePan(start),
                "A real terrain landmark starts the inertial drag");
            var sky=controller.SpaceBackdropCamera;
            var skyBefore=sky.transform.rotation;
            controller.ContinueSpacePan(end);controller.AdvanceGlobeGrab(1f/60);
            float first=Vector2.Distance(start,camera.WorldToScreenPoint(landmark.point));
            Require(first>.2f && first<Vector2.Distance(start,end)*.4f,"Mouse drag starts with a weighted first frame");
            controller.AdvanceGlobeGrab(1f/60);var released=(Vector2)camera.WorldToScreenPoint(landmark.point);
            controller.EndSpacePan(end);SettleGlobeGrab();
            var settled=(Vector2)camera.WorldToScreenPoint(landmark.point);
            Require(Vector2.Distance(settled,released)>2 && Vector2.Distance(settled,end)<5.7f,
                "Releasing in motion coasts and settles within six pixels of the intended landmark");
            Require(Quaternion.Angle(skyBefore,sky.transform.rotation)>1,"The star field turns with the hand");
            Require(controller.BeginSurfacePan(start),"A second drag acquires a new landmark");
            controller.ContinueSpacePan(end);controller.AdvanceGlobeGrab(1f/60);
            controller.ContinueSpacePan(end);controller.AdvanceGlobeGrab(1f/60);
            var stopped=camera.transform.rotation;controller.EndSpacePan(end);SettleGlobeGrab();
            Require(Quaternion.Angle(stopped,camera.transform.rotation)<.05f,"Stationary mouse release holds the displayed pose");

            var site=HexGrid.ToWorld(hq.X,hq.Y);
            controller.SetSurfaceFocus(new Vector3((float)site.X,0,(float)site.Y));controller.SetColonyZoom(3);
            var normal=PrototypeController.GlobeNormal(world,(float)site.X,hq.Y);
            var fixedPose=camera.transform.rotation;
            long initial=game.State.Tick,brightest=initial,darkest=initial;
            float high=-2,low=2,maxSunError=0;
            var sunlight=GameObject.Find("Sonnenlicht").transform;
            for(int i=0;i<48;i++)
            {
                // Sample two spin periods in this paused test fixture. Advance no economic orders.
                game.State.Tick=initial+(long)(i*PlanetEnvironment.RotationSeconds(world.Kind)/24/(Definitions.TickSeconds*OrbitalMotion.CelestialSecondsPerGameSecond));
                yield return null;
                var toStar=(controller.StarView.position-controller.CelestialView(world.Id).position).normalized;
                var sunInCamera=sky.transform.InverseTransformDirection(toStar);
                maxSunError=Mathf.Max(maxSunError,Vector3.Angle(camera.transform.TransformDirection(sunInCamera),-sunlight.forward));
                float elevation=Vector3.Dot(normal,controller.ColonySunDirection);
                if(elevation>high){high=elevation;brightest=game.State.Tick;}
                if(elevation<low){low=elevation;darkest=game.State.Tick;}
            }
            Require(maxSunError<.05f,"Maximum angle between the sky sun and terrain light over two rotations: "+maxSunError.ToString("F3")+" degrees");
            Require(high>.18f && low<-.18f && Quaternion.Angle(fixedPose,camera.transform.rotation)<.05f,
                "The moving sky brings day and night to the same fixed colony");
            var courtyard=controller.ConstructionView(hq.Id).GetComponentInChildren<Light>(true);
            var headlights=controller.UnitView(tank.Id).GetComponentInChildren<Light>(true);
            var helmet=controller.UnitView(infantry.Id).GetComponentInChildren<Light>(true);
            var drawn=new WaitForEndOfFrame();
            game.State.Tick=brightest;yield return null;yield return drawn;
            Require(!courtyard.enabled && !headlights.enabled && !helmet.enabled,"Daylight extinguishes colony lamps");
            controller.CaptureWorld(Path.Combine(outputDirectory,"colony-day.png"));
            var nightGlass=System.Array.Find(controller.ConstructionView(hq.Id).GetComponentsInChildren<MeshRenderer>(),r=>r.name=="Nachtleuchten");
            Require(nightGlass!=null && nightGlass.GetComponent<MeshFilter>().sharedMesh.vertexCount==12,
                "Headquarters has three facade lights on the rendered building");
            var daySky=sky.transform.rotation;
            game.State.Tick=darkest;yield return null;yield return drawn;
            Require(courtyard.enabled && headlights.enabled && helmet.enabled && headlights.type==LightType.Spot &&
                helmet.type==LightType.Spot && courtyard.type==LightType.Point,"Night lights the courtyard, vehicle headlights and helmet lamps");
            Require(Quaternion.Angle(daySky,sky.transform.rotation)>10 && camera.transform.rotation==fixedPose,
                "Axial rotation moves the sky past the stationary camera");
            var lit=Path.Combine(outputDirectory,"colony-night.png");
            controller.CaptureWorld(lit);
            nightGlass.enabled=false;
            var noGlass=CaptureSkyFrame("colony-night-windows-off");
            nightGlass.enabled=true;
            var withGlass=CaptureSkyFrame("colony-night-windows-on");
            var windows=withGlass.GetPixels32();var background=noGlass.GetPixels32();int luminous=0;
            for(int i=0;i<windows.Length;i++)
                if(windows[i].r>background[i].r+16 && windows[i].g>background[i].g+12)luminous++;
            Destroy(withGlass);Destroy(noGlass);Require(luminous>4,"Visible night windows brighten "+luminous+" pixels on the headquarters");
            // Render identical geometry twice. Only these three real light sources change.
            courtyard.enabled=headlights.enabled=helmet.enabled=false;
            var unlit=Path.Combine(outputDirectory,"colony-night-control.png");
            controller.CaptureWorld(unlit);
            var a=new Texture2D(2,2);var b=new Texture2D(2,2);
            a.LoadImage(File.ReadAllBytes(lit));b.LoadImage(File.ReadAllBytes(unlit));
            var on=a.GetPixels32();var off=b.GetPixels32();int brighter=0;
            for(int i=0;i<on.Length;i+=4)
                if(on[i].r+on[i].g+on[i].b>off[i].r+off[i].g+off[i].b+18)brighter++;
            Destroy(a);Destroy(b);
            Require(brighter>50,"Night lighting brightens rendered surfaces ("+brighter+" quarter-sampled pixels)");

            game.State.Tick=initial;yield return null;controller.SetColonyZoom(24);
            var neighbour=PrototypeController.SkyPosition(game.PhysicalOrbitPositionKmAt(2,game.CurrentCelestialSeconds));
            var marker=GameObject.Find("Wandelsterne").transform.Find(game.FindPlanet(2).Name);
            Require(Vector3.Angle(marker.position-sky.transform.position,neighbour-sky.transform.position)<.05f &&
                !GameObject.Find("Wandelsterne").transform.Find(world.Name).GetComponent<Renderer>().enabled,
                "Sky marker follows the current relative orbit and excludes the observer");
            bool occulted=false,flare=false;
            for(int y=1;y<world.Height && !(flare&&occulted);y+=2)
            for(int x=0;x<world.Width && !(flare&&occulted);x+=2)
            {
                var cell=HexGrid.ToWorld(x,y);
                controller.SetSurfaceFocus(new Vector3((float)cell.X,0,(float)cell.Y));
                var sun=sky.WorldToViewportPoint(controller.StarView.position);
                if(sun.z<=0 || sun.x<=.02f || sun.x>=.98f || sun.y<=.02f || sun.y>=.98f)continue;
                yield return drawn;
                if(controller.ColonyFlareVisibility>.2f && !flare)
                {
                    var frame=CaptureSkyFrame("colony-sun-flare");
                    float disc=SkyLuminance(frame,sky,controller.StarView.position);
                    Destroy(frame);
                    Require(disc>.60f,"Rendered solar disc occupies the projected light-source direction ("+disc.ToString("F2")+")");
                    flare=true;
                }
                if(terrain.Raycast(camera.ViewportPointToRay(sun),out _,Camera.main.farClipPlane) && controller.ColonyFlareVisibility==0)occulted=true;
            }
            Require(occulted && flare,"The sun appears beside the limb and terrain occludes its lens flare");
            controller.SetSurfaceFocus(new Vector3((float)site.X,0,(float)site.Y));
            var terrainPixel=controller.SurfaceScreenPoint(hq.X,hq.Y);
            Vector3 star=System.Array.Find(controller.BackgroundStarPositions,s=>{
                var v=sky.WorldToViewportPoint(s);
                return v.z>0 && v.x>.08f && v.x<.19f && v.y>.18f && v.y<.82f && !terrain.Raycast(camera.ViewportPointToRay(v),out _,Camera.main.farClipPlane);
            });
            Require(star!=Vector3.zero,"A real background star is visible beside the colony globe");
            var from=(Vector2)sky.WorldToScreenPoint(star);
            controller.SetSimulationPaused(false);game.Step(400);controller.SetSimulationPaused(true);
            yield return null;
            var to=(Vector2)sky.WorldToScreenPoint(star);
            float motion=Vector2.Distance(from,to);
            Require(motion>3 && Vector2.Distance(terrainPixel,controller.SurfaceScreenPoint(hq.X,hq.Y))<.1f,
                "A background star moves "+motion.ToString("F1")+" px in twenty gameplay seconds at a fixed terrain landmark");
            yield return null;yield return null;
            Require(Vector2.Distance(to,sky.WorldToScreenPoint(star))<.05f,"Pausing holds the rendered sky fixed");
        }
    }
}
