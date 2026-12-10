using System.Collections;
using System.IO;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private Texture2D CaptureSkyFrame(string name)
        {
            string path=Path.Combine(outputDirectory,name+".png");
            controller.CaptureWorld(path);
            var image=new Texture2D(2,2);
            image.LoadImage(File.ReadAllBytes(path));
            return image;
        }

        private static float SkyLuminance(Texture2D frame,Camera sky,Vector3 position)
        {
            var uv=sky.WorldToViewportPoint(position);
            float x=.5f+(uv.x-.5f)*sky.aspect*frame.height/frame.width;
            return frame.GetPixelBilinear(x,uv.y).grayscale;
        }

        private float SurveyBrightness(string name)
        {
            var frame=CaptureSkyFrame(name);float light=0;
            for(int y=-5;y<=5;y++)for(int x=-5;x<=5;x++)
                light+=frame.GetPixel(frame.width/2+x*7,frame.height/2+y*7).grayscale;
            Destroy(frame);return light/121;
        }

        private float GridContrast(string label)
        {
            float setting=Shader.GetGlobalFloat("_PlanetOneGrid");
            Texture2D grid=null,plain=null;
            try
            {
                Shader.SetGlobalFloat("_PlanetOneGrid",1);grid=CaptureSkyFrame(label+"-grid");
                Shader.SetGlobalFloat("_PlanetOneGrid",0);plain=CaptureSkyFrame(label+"-plain");
                float sum=0;int samples=0;
                for(int y=grid.height/3;y<grid.height*2/3;y+=3)
                    for(int x=grid.width/3;x<grid.width*2/3;x+=3)
                    {sum+=Mathf.Abs(plain.GetPixel(x,y).grayscale-grid.GetPixel(x,y).grayscale);samples++;}
                return sum/samples;
            }
            finally{Shader.SetGlobalFloat("_PlanetOneGrid",setting);if(grid!=null)Destroy(grid);if(plain!=null)Destroy(plain);}
        }

        private IEnumerator CheckSurveyRendering()
        {
            var game=controller.Simulation;var world=game.FindPlanet(1);
            var map=GameSimulation.SurveyFor(world,1);
            int x=world.Width/2,y=world.Height/2;
            while(x<world.Width-2 && (world.Terrain[y*world.Width+x]!=0 || map.Contains(y*world.Width+x)))x++;
            Require(x<world.Width-2,"An unexplored terrain hex is available for the render comparison");
            var site=HexGrid.ToWorld(x,y);
            controller.SetSurfaceFocus(new Vector3((float)site.X,0,(float)site.Y));controller.SetColonyZoom(3);
            var normal=PrototypeController.GlobeNormal(world,(float)site.X,y);
            long start=game.State.Tick,noon=start,night=start;
            float high=-2,low=2;
            for(int i=0;i<32;i++)
            {
                game.State.Tick=start+(long)(i*PlanetEnvironment.RotationSeconds(world.Kind)/32/(Definitions.TickSeconds*OrbitalMotion.CelestialSecondsPerGameSecond));
                yield return null;
                float elevation=Vector3.Dot(normal,controller.ColonySunDirection);
                if(elevation>high){high=elevation;noon=game.State.Tick;}
                if(elevation<low){low=elevation;night=game.State.Tick;}
            }
            Color Coverage()
            {
                var mask=(Texture2D)Shader.GetGlobalTexture("_ColonySight");
                return mask.GetPixelBilinear(((float)site.X+.5f)/world.Width,(y+.5f)/world.Height);
            }
            game.State.Tick=noon;yield return null;
            Require(Coverage().g<.02f && Coverage().r<.02f,"Unexplored terrain has neither survey history nor sensor coverage");
            float unknownGrid=GridContrast("unexplored");
            float dayLight=SurveyBrightness("survey-unknown-day");
            game.State.Tick=night;yield return null;
            float nightLight=SurveyBrightness("survey-unknown-night");
            Require(dayLight>nightLight+.05f,"Same unexplored terrain at noon and night: "+dayLight.ToString("F3")+" / "+nightLight.ToString("F3"));
            game.State.Tick=noon;
            var scout=InvasionFixture.AddUnit(game,1,1,UnitKind.Infantry,x-1,y);
            var foreign=InvasionFixture.AddBuilding(game,1,BuildingKind.Warehouse,x+1,y);foreign.OwnerId=2;
            controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);yield return null;
            Require(Coverage().r>.98f && Coverage().g>.98f && controller.ConstructionView(foreign.Id).gameObject.activeInHierarchy,
                "A scout uncovers the terrain and the foreign depot");
            float live=SurveyBrightness("survey-live");
            world.Units.Remove(scout);
            controller.SetSimulationPaused(false);game.Step();controller.SetSimulationPaused(true);yield return null;
            Require(Coverage().r>.98f && Coverage().g>.98f && controller.ConstructionView(foreign.Id).gameObject.activeInHierarchy,
                "Surveyed ground and foreign depot remain visible after scout departure");
            float remembered=SurveyBrightness("survey-remembered");
            float knownGrid=GridContrast("explored");
            Require(knownGrid>.0003f && unknownGrid<knownGrid*.06f,"Grid contrast on explored and unknown ground: "+knownGrid+" / "+unknownGrid);
            Require(Mathf.Abs(live-remembered)<.06f,"Losing live sight preserves the brightness of surveyed terrain");
            controller.SetColonyZoom(24);yield return new WaitForEndOfFrame();
            Require(Shader.GetGlobalFloat("_SurveyDetail")<.01f,"Fine survey hatching fades at globe scale");
            controller.CaptureWorld(Path.Combine(outputDirectory,"survey-globe.png"));
        }

        private IEnumerator RunSkyChecks()
        {
            controller.SetMenuVisible(false);controller.StartPlanetEnvironmentFixture();controller.SetSimulationPaused(true);
            controller.SetView(0);controller.SetOrbitCamera(47,64);controller.SetSpaceFocus(Vector3.zero);
            yield return null;
            var camera=Camera.main;
            Vector2 cursor=camera.ViewportToScreenPoint(new Vector3(.72f,.66f,0));
            var ray=camera.ScreenPointToRay(cursor);
            var plane=new Plane(Vector3.up,controller.SpaceFocus);
            Require(plane.Raycast(ray,out float distance),"Off-centre cursor reaches the orbital plane");
            var anchor=ray.GetPoint(distance);float oldZoom=camera.orthographicSize;
            controller.ZoomSystemWheel(3,cursor);
            Require(camera.orthographicSize==oldZoom,"A wheel impulse starts without jumping");
            yield return null;
            float firstStep=camera.orthographicSize;
            Require(firstStep<oldZoom && firstStep>oldZoom*Mathf.Pow(.90f,3),"Orbital zoom accelerates through an intermediate scale");
            yield return null;
            Require(camera.orthographicSize<firstStep,"Orbital zoom continues after wheel input stops");
            float reversal=camera.orthographicSize;
            controller.ZoomSystemWheel(-1,cursor);
            yield return null;
            Require(camera.orthographicSize>reversal,"Reverse scroll immediately turns the zoom around");
            yield return new WaitForSecondsRealtime(1.3f);
            Require(Mathf.Abs(camera.orthographicSize-reversal/.85f)<.004f &&
                Vector2.Distance(cursor,camera.WorldToScreenPoint(anchor))<.1f,"Zoom settles on the requested scale and keeps the off-centre anchor");
            oldZoom=camera.orthographicSize;controller.ZoomSystemWheel(1,cursor);
            yield return new WaitForSecondsRealtime(1.3f);
            Require(Mathf.Abs(camera.orthographicSize-oldZoom*.90f)<.004f,"One inward system notch reduces the zoom scale by ten percent");
            CheckStarCoverage();
            controller.SetView(1);controller.SetOrbitCamera(-72,43);
            controller.SetColonyZoom(6*.92f);float fineSurfaceSize=camera.orthographicSize;
            controller.SetColonyZoom(6);controller.ZoomColonyWheel(1);
            yield return new WaitForSecondsRealtime(1.3f);
            Require(Mathf.Abs(camera.orthographicSize-fineSurfaceSize)<.004f,"One inward terrain notch reduces the zoom setting by eight percent");
            controller.SetColonyZoom(6);
            yield return null;
            cursor=camera.ViewportToScreenPoint(new Vector3(.69f,.55f,0));
            Require(controller.SurfaceNavigationHit(camera.ScreenPointToRay(cursor),out var terrain),"Terrain anchor found away from the screen centre");
            anchor=terrain.point;float drift=0;
            foreach(float steps in new[]{-14f,14f})
            {
                var previousSize=camera.orthographicSize;
                controller.ZoomColonyWheel(steps,cursor);
                float until=Time.realtimeSinceStartup+1.1f;
                do
                {
                    yield return null;
                    drift=Mathf.Max(drift,Vector2.Distance(cursor,camera.WorldToScreenPoint(anchor)));
                }while(Time.realtimeSinceStartup<until);
                Require(steps<0 ? camera.orthographicSize>previousSize : camera.orthographicSize<previousSize,"Terrain zoom reaches the requested direction");
            }
            Require(drift<.25f,"Terrain anchor stays at the cursor through globe and tactical zoom, max "+drift.ToString("F3")+" px");
            var phases=CheckSkyPhases();while(phases.MoveNext())yield return phases.Current;
        }

        private void CheckStarCoverage()
        {
            var view=new GameObject("Sternfilter-Prüfkamera").AddComponent<Camera>();
            view.CopyFrom(controller.SpaceBackdropCamera);view.enabled=false;view.fieldOfView=12;
            var sky=controller.SpaceBackdropCamera;
            view.transform.position=sky.transform.position;
            view.transform.LookAt(controller.BackgroundStarPositions[100]);
            var rotation=view.transform.rotation;
            var nebula=GameObject.Find("Sternennebel").GetComponent<Renderer>();
            var rt=RenderTexture.GetTemporary(192,192,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            var pixels=new Texture2D(12,12,TextureFormat.RGBAFloat,false,true);
            var previous=RenderTexture.active;bool visible=nebula.enabled;
            try
            {
                nebula.enabled=false;view.targetTexture=rt;view.rect=new Rect(0,0,1,1);view.aspect=1;
                view.backgroundColor=Color.black;view.clearFlags=CameraClearFlags.SolidColor;
                float minimum=float.MaxValue,maximum=0;
                for(int i=0;i<=8;i++)
                {
                    float angle=Mathf.Atan(i/8f*2*Mathf.Tan(6*Mathf.Deg2Rad)/192)*Mathf.Rad2Deg;
                    view.transform.rotation=rotation*Quaternion.Euler(angle,angle,0);view.Render();
                    RenderTexture.active=rt;pixels.ReadPixels(new Rect(90,90,12,12),0,0,false);pixels.Apply(false);
                    float flux=0;foreach(var pixel in pixels.GetPixels())flux+=pixel.grayscale;
                    minimum=Mathf.Min(minimum,flux);maximum=Mathf.Max(maximum,flux);
                }
                Require(maximum>.01f && minimum/maximum>.94f,"Stellar light over nine subpixel camera positions, min/max = "+(minimum/maximum).ToString("F3"));
            }
            finally
            {
                RenderTexture.active=previous;view.targetTexture=null;nebula.enabled=visible;
                RenderTexture.ReleaseTemporary(rt);Destroy(view.gameObject);Destroy(pixels);
            }
        }

        private IEnumerator CheckSkyPhases()
        {
            var game=controller.Simulation;
            var moon=game.FindPlanet(3);var parent=game.FindPlanet(moon.ParentId);
            controller.SetView(parent.Id);controller.SetColonyZoom(24);yield return null;
            var sky=controller.SpaceBackdropCamera;
            // Put a natural body beyond this faction's tactical knowledge in this fixture.
            var distant=game.FindPlanet(7);distant.OwnerId=0;
            game.State.SpaceSightings.RemoveAll(s=>s.FactionId==1 && s.PlanetId==distant.Id);
            game.State.SpaceSurveys?.RemoveAll(s=>s.Faction==1);
            yield return null;
            Require(!game.IsPlanetKnown(1,distant.Id) && GameObject.Find("Wandelsterne").transform.Find(distant.Name).GetComponent<Renderer>().enabled,
                "An uncatalogued planet appears in the natural sky without granting strategic intelligence");
            var disc=GameObject.Find("Wandelsterne").transform.Find(moon.Name);
            float kmToSky=500f/(float)OrbitalMotion.AuKm;
            float physicalMoonRadius=(float)(PlanetEnvironment.RadiusEarths(moon)*OrbitalMotion.EarthRadiusKm);
            Require(Mathf.Abs(disc.localScale.x/(2*physicalMoonRadius*kmToSky)-2)<.001f &&
                Mathf.Abs(GameObject.Find("Sonnenscheibe").transform.localScale.x/(2*StellarReference.RadiusKm*kmToSky)-2)<.001f,
                "Moon and central star are drawn at twice their physical diameters");
            var start=game.State.Tick;
            var moonPose=controller.CelestialView(moon.Id);
            var priorPosition=moonPose.position;
            controller.SetSimulationPaused(false);
            game.Advance((Definitions.TickSeconds-game.State.Accumulator)*.75/controller.GameplaySecondsPerRealSecond);
            controller.SetSimulationPaused(true);yield return null;
            double seconds=game.CurrentCelestialSeconds;
            var expected=game.OrbitPositionAt(moon.Id,seconds);
            Require(game.State.Tick==start && Vector3.Distance(priorPosition,moonPose.position)>.0000001f &&
                Vector3.Distance(PrototypeController.SpacePosition(expected.X,expected.Y),moonPose.position)<.00001f &&
                Quaternion.Angle(disc.rotation,PrototypeController.PlanetAxialRotation(moon.Id,seconds,moon.Kind))<.05f,
                "The moon follows its moving parent and rotates between simulation ticks while the terrain is open");
            var terrain=GameObject.Find("Durchgehendes Relief").GetComponent<MeshCollider>();
            float[] phases={.025f,.18f,.50f,.975f};string[] names={"new","crescent","quarter","full"};
            // Phase repeats with the moon's motion relative to the sun as seen from its parent.
            double phasePeriod=1/System.Math.Abs(1/moon.OrbitPeriodSeconds-1/parent.OrbitPeriodSeconds);
            float darkness=0,crescent=0,quarter=0;
            for(int phase=0;phase<phases.Length;phase++)
            {
                float best=2;long when=start;
                for(int i=0;i<400;i++)
                {
                    long tick=start+(long)(i*phasePeriod/200/(Definitions.TickSeconds*OrbitalMotion.CelestialSecondsPerGameSecond));
                    double t=game.CelestialSeconds(tick*Definitions.TickSeconds);
                    var pos=PrototypeController.SkyPosition(game.PhysicalOrbitPositionKmAt(moon.Id,t));
                    var host=PrototypeController.SkyPosition(game.PhysicalOrbitPositionKmAt(parent.Id,t));
                    float fraction=.5f+.5f*Vector3.Dot((host-pos).normalized,(controller.StarView.position-pos).normalized);
                    float error=Mathf.Abs(fraction-phases[phase]);
                    if(error<best){best=error;when=tick;}
                }
                Require(best<.035f,"Orbital geometry supplies the requested "+names[phase]+" moon phase");
                game.State.Tick=when;yield return null;
                var moonModel=controller.CelestialView(moon.Id);
                Require(disc.GetComponent<Renderer>().enabled && Quaternion.Angle(disc.rotation,moonModel.rotation)<.05f &&
                    Vector3.Angle(disc.position-sky.transform.position,PrototypeController.SkyPosition(game.PhysicalOrbitPositionKmAt(moon.Id,game.CurrentCelestialSeconds))-sky.transform.position)<.05f,
                    "Sky moon shares its live orbital direction and axial orientation in phase "+names[phase]);
                // Pick a camera bearing with the whole disc clear of the terrain and screen edges.
                bool visible=false;
                for(int y=0;y<parent.Height && !visible;y++)for(int x=0;x<parent.Width && !visible;x++)
                {
                    var site=HexGrid.ToWorld(x,y);
                    controller.SetSurfaceFocus(new Vector3((float)site.X,0,(float)site.Y));
                    var v=sky.WorldToViewportPoint(disc.position);
                    if(v.z<=0 || v.x<.08f || v.x>.92f || v.y<.09f || v.y>.91f)continue;
                    float dx=(v.x-.5f)*sky.aspect;
                    visible=Mathf.Sqrt(dx*dx+(v.y-.5f)*(v.y-.5f))>.49f &&
                        !terrain.Raycast(Camera.main.ViewportPointToRay(v),out _,Camera.main.farClipPlane);
                }
                Require(visible,"The "+names[phase]+" moon is visible beside its parent planet");
                // Resolve the lunar phases through a telescope with the same sky camera and materials.
                var pose=sky.transform.rotation;var fov=sky.fieldOfView;int mask=Camera.main.cullingMask;
                sky.transform.LookAt(disc.position);sky.fieldOfView=3;Camera.main.cullingMask=0;
                var frame=CaptureSkyFrame("moon-"+names[phase]);
                float center=SkyLuminance(frame,sky,disc.position);
                float radius=disc.localScale.x*.5f;
                var physicalMoon=game.PhysicalOrbitPositionKmAt(moon.Id,game.CurrentCelestialSeconds);
                var incidence=(controller.StarView.position-PrototypeController.SkyPosition(physicalMoon)).normalized;
                var tangent=Vector3.ProjectOnPlane(incidence,(sky.transform.position-disc.position).normalized).normalized;
                float bright=SkyLuminance(frame,sky,disc.position+tangent*radius*.80f);
                float dark=SkyLuminance(frame,sky,disc.position-tangent*radius*.80f);
                Destroy(frame);
                sky.transform.rotation=pose;sky.fieldOfView=fov;Camera.main.cullingMask=mask;
                if(phase==0)
                {
                    darkness=center;
                    Require(center>.028f,"The nearly new moon retains visible reflected light at disc centre");
                }
                if(phase==1)crescent=bright-dark;
                if(phase==2)quarter=bright-dark;
                if(phase==3)Require(center>darkness+.12f && crescent>.035f && quarter>.07f,
                    "Rendered new/full centres "+darkness.ToString("F3")+"/"+center.ToString("F3")+
                    ", sunward crescent/quarter limb contrasts "+crescent.ToString("F3")+"/"+quarter.ToString("F3"));
            }
            game.State.Tick=start;yield return null;
            // Centre each disc with identical projection and isolate its pixels from the sky.
            // Compare at the exact same orbital time in both real colony views.
            float moonDistance=Vector3.Distance(disc.position,sky.transform.position);
            int moonWidth=MeasureSkyDisc(moon.Name,"khepri-from-nereid");
            controller.SetView(moon.Id);yield return null;
            var at=game.PhysicalOrbitPositionKmAt(moon.Id,game.CurrentCelestialSeconds);
            var expectedSun=controller.CelestialView(moon.Id).InverseTransformDirection(-PrototypeController.SkyPosition(at).normalized);
            Require(Vector3.Angle(expectedSun,controller.ColonySunDirection)<.05f,"The moon's surface is lit from its physical heliocentric position");
            int parentWidth=MeasureSkyDisc(parent.Name,"nereid-from-khepri");
            float parentDistance=Vector3.Distance(GameObject.Find("Wandelsterne").transform.Find(parent.Name).position,sky.transform.position);
            float expectedRatio=(float)(PlanetEnvironment.RadiusEarths(parent)/PlanetEnvironment.RadiusEarths(moon))*moonDistance/parentDistance;
            Require(moonWidth>8 && Mathf.Abs(parentWidth/(float)moonWidth/expectedRatio-1)<.06f,
                "Telescope diameters at the same instant: moon "+moonWidth+" px, parent "+parentWidth+" px, expected ratio "+expectedRatio.ToString("F2"));
        }

        private int MeasureSkyDisc(string bodyName,string capture)
        {
            var sky=controller.SpaceBackdropCamera;
            var disc=GameObject.Find("Wandelsterne").transform.Find(bodyName).GetComponent<Renderer>();
            var foreground=Camera.main;int mask=foreground.cullingMask;
            var pose=sky.transform.rotation;var flags=foreground.clearFlags;float fov=sky.fieldOfView;
            Texture2D frame=null,empty=null;
            try
            {
                foreground.cullingMask=0;foreground.clearFlags=CameraClearFlags.Depth;
                sky.transform.LookAt(disc.transform.position);sky.fieldOfView=3;
                frame=CaptureSkyFrame(capture);
                disc.enabled=false;empty=CaptureSkyFrame(capture+"-sky");
                int first=frame.width,last=-1;
                for(int x=0;x<frame.width;x++)
                {
                    Color delta=frame.GetPixel(x,frame.height/2)-empty.GetPixel(x,frame.height/2);
                    if(Mathf.Max(Mathf.Abs(delta.r),Mathf.Abs(delta.g),Mathf.Abs(delta.b))<.015f)continue;
                    first=Mathf.Min(first,x);last=x;
                }
                return last-first+1;
            }
            finally
            {
                disc.enabled=true;sky.transform.rotation=pose;sky.fieldOfView=fov;foreground.cullingMask=mask;foreground.clearFlags=flags;
                if(frame!=null)Destroy(frame);if(empty!=null)Destroy(empty);
            }
        }
    }
}
