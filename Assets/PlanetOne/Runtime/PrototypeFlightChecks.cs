using System;
using System.Collections;
using System.IO;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunFlightVisibilityChecks()
        {
            controller.StartPlanetEnvironmentFixture();
            controller.SetSimulationPaused(true);
            string state=SaveCodec.ToJson(controller.Simulation.State);
            var endOfFrame=new WaitForEndOfFrame();
            const int width=240,height=144;
            var frame=new Texture2D(width,height,TextureFormat.RGB24,false);
            int emptyFrames=0;
            float longestCameraPause=0,longestImagePause=0,largestReversal=0;
            try
            {
                foreach(int planet in new[]{1,7})
                {
                    controller.SetInterfaceLayout(planet==1?InterfaceLayout.OrbitalBridge:InterfaceLayout.CommandCenter);
                    controller.SetView(0);controller.FocusPlanet(planet,false);controller.CloseContextPanel();
                    yield return null;
                    var focus=controller.SpaceFocus;float zoom=Camera.main.orthographicSize;
                    var orbitalBearing=Camera.main.transform.rotation;
                    foreach(bool landing in new[]{true,false})
                    {
                        if(!landing && planet==7)controller.SetColonyZoom(24);
                        string leg=(landing?"landing-":"departure-")+planet;
                        Require(landing?controller.OpenSelectedPlanet():controller.HandleShortcut(KeyCode.Tab),"Started "+leg);
                        int frames=0,empty=0,matchedFrames=0;double lowestContrast=255;
                        Texture2D handoff=null;
                        float lastSpan=0,cameraPause=0,imagePause=0,maxCameraPause=0,maxImagePause=0,reversal=0;
                        var previousLuma=new byte[(width*height+6)/7];
                        float orbitRadius=controller.CelestialView(planet).localScale.x*.5f;
                        float groundRadius=PrototypeController.ColonyRadius(controller.Simulation.FindPlanet(planet));
                        while(controller.IsViewTransitioning)
                        {
                            yield return endOfFrame;
                            float progress=controller.ViewTransitionProgress;
                            if(progress<.38f || progress>.78f)continue;
                            if(controller.OpenPlanetId==planet && progress>=(landing?.42f:.38f) && progress<=(landing?.58f:.42f))
                            {
                                var bearing=controller.CelestialView(planet).rotation*Camera.main.transform.rotation;
                                var map=controller.CelestialView(planet).GetComponent<Renderer>().sharedMaterial.mainTexture;
                                if(Quaternion.Angle(orbitalBearing,bearing)<.1f && Shader.GetGlobalTexture("_GroundOrbitMap")==map &&
                                    Shader.GetGlobalFloat("_GroundOrbitBlend")>.999f)matchedFrames++;
                            }
                            if(handoff==null && progress>=.50f)handoff=ScreenCapture.CaptureScreenshotAsTexture();
                            // Read the presented backbuffer after cameras and IMGUI, well inside the world viewport.
                            Vector2 center=controller.WorldViewport.center;
                            frame.ReadPixels(new Rect((int)center.x-width/2,(int)center.y-height/2,width,height),0,0,false);
                            var rgb=frame.GetRawTextureData<byte>();
                            float radius=controller.OpenPlanetId==0?orbitRadius:groundRadius;
                            float span=Camera.main.orthographicSize/radius;
                            double sum=0,squares=0,difference=0;int samples=0;
                            for(int i=0;i<rgb.Length;i+=3*7)
                            {
                                int luminance=(rgb[i]*54+rgb[i+1]*183+rgb[i+2]*19)>>8;
                                difference+=Math.Abs(luminance-previousLuma[samples]);
                                previousLuma[samples]=(byte)luminance;
                                sum+=luminance;squares+=luminance*luminance;samples++;
                            }
                            if(frames>0)
                            {
                                float change=Mathf.Log(span/lastSpan)*(landing?-1:1);
                                reversal=Mathf.Max(reversal,-change);
                                cameraPause=Mathf.Abs(change)<.00015f?cameraPause+Time.unscaledDeltaTime:0;
                                imagePause=difference/samples<.015?imagePause+Time.unscaledDeltaTime:0;
                                maxCameraPause=Mathf.Max(maxCameraPause,cameraPause);
                                maxImagePause=Mathf.Max(maxImagePause,imagePause);
                            }
                            lastSpan=span;
                            double mean=sum/samples;
                            double contrast=Math.Sqrt(Math.Max(0,squares/samples-mean*mean));
                            if(contrast<lowestContrast)
                            {
                                lowestContrast=contrast;
                                // Keep one diagnostic image per leg, including a failed handoff.
                                if(contrast<2 || frames==0)
                                    File.WriteAllBytes(Path.Combine(outputDirectory,"flight-"+leg+".png"),frame.EncodeToPNG());
                            }
                            if(contrast<2)empty++;
                            frames++;
                        }
                        if(handoff!=null)
                        {
                            File.WriteAllBytes(Path.Combine(outputDirectory,"handoff-"+leg+".png"),handoff.EncodeToPNG());
                            Destroy(handoff);
                        }
                        Require(matchedFrames>0,"Planet orientation and albedo agree at the "+leg+" handoff");
                        Require(frames>=3 && controller.OpenPlanetId==(landing?planet:0),"Sampled real handoff "+leg);
                        File.AppendAllText(Path.Combine(outputDirectory,"flight-frames.txt"),
                            leg+" frames="+frames+" empty="+empty+" minimum contrast="+lowestContrast.ToString("F2")+
                            " camera pause ms="+(1000*maxCameraPause).ToString("F1")+" image pause ms="+(1000*maxImagePause).ToString("F1")+
                            " reverse log zoom="+reversal.ToString("F5")+"\n");
                        longestCameraPause=Mathf.Max(longestCameraPause,maxCameraPause);
                        longestImagePause=Mathf.Max(longestImagePause,maxImagePause);
                        largestReversal=Mathf.Max(largestReversal,reversal);
                        emptyFrames+=empty;
                    }
                    Require(Vector3.Distance(focus,controller.SpaceFocus)<.001f && Mathf.Abs(zoom-Camera.main.orthographicSize)<.001f,
                        "Departure restores the original system framing");
                }
            }
            finally{Destroy(frame);}
            Require(controller.BeginViewFlight(1),"Start a flight before replacing the view");
            yield return null;
            controller.SetView(0);
            Require(!controller.IsViewTransitioning && controller.OpenPlanetId==0,"A direct view change cancels pending terrain preparation");
            Require(controller.BeginViewFlight(7) && controller.HandleShortcut(KeyCode.Escape),"Fast-forward a fresh landing during preparation");
            while(controller.IsViewTransitioning)yield return null;
            Require(controller.OpenPlanetId==7 && controller.HasPlanetTerrain,"Fast-forward waits for the destination terrain");
            Require(controller.HandleShortcut(KeyCode.Tab) && controller.HandleShortcut(KeyCode.Escape) && controller.OpenPlanetId==0,
                "Fast-forward the return to the solar system");
            Require(SaveCodec.ToJson(controller.Simulation.State)==state,"Camera flights preserve the paused game");
            Require(longestCameraPause<.05f && longestImagePause<.05f && largestReversal<.0015f,
                "Handoffs maintain visible forward motion (camera pause "+longestCameraPause+"s, image pause "+longestImagePause+"s, reversal "+largestReversal+")");
            Require(emptyFrames==0,"Every sampled handoff frame shows world detail (empty frames: "+emptyFrames+")");
        }
    }
}
