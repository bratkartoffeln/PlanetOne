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
            try
            {
                foreach(int planet in new[]{1,7})
                {
                    controller.SetInterfaceLayout(planet==1?InterfaceLayout.OrbitalBridge:InterfaceLayout.CommandCenter);
                    controller.SetView(0);controller.FocusPlanet(planet,false);controller.CloseContextPanel();
                    yield return null;
                    var focus=controller.SpaceFocus;float zoom=Camera.main.orthographicSize;
                    foreach(bool landing in new[]{true,false})
                    {
                        string leg=(landing?"landing-":"departure-")+planet;
                        Require(landing?controller.OpenSelectedPlanet():controller.HandleShortcut(KeyCode.Tab),"Started "+leg);
                        int frames=0,empty=0;double lowestContrast=255;
                        Texture2D handoff=null;
                        while(controller.IsViewTransitioning)
                        {
                            yield return endOfFrame;
                            float progress=controller.ViewTransitionProgress;
                            if(progress<.38f || progress>.78f)continue;
                            if(handoff==null && progress>=.50f)handoff=ScreenCapture.CaptureScreenshotAsTexture();
                            // Read the presented backbuffer after cameras and IMGUI, well inside the world viewport.
                            Vector2 center=controller.WorldViewport.center;
                            frame.ReadPixels(new Rect((int)center.x-width/2,(int)center.y-height/2,width,height),0,0,false);
                            var rgb=frame.GetRawTextureData<byte>();
                            double sum=0,squares=0;int samples=0;
                            for(int i=0;i<rgb.Length;i+=3*7)
                            {
                                int luminance=(rgb[i]*54+rgb[i+1]*183+rgb[i+2]*19)>>8;
                                sum+=luminance;squares+=luminance*luminance;samples++;
                            }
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
                        Require(frames>=3 && controller.OpenPlanetId==(landing?planet:0),"Sampled real handoff "+leg);
                        File.AppendAllText(Path.Combine(outputDirectory,"flight-frames.txt"),
                            leg+" frames="+frames+" empty="+empty+" minimum contrast="+lowestContrast.ToString("F2")+"\n");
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
            Require(emptyFrames==0,"Every sampled handoff frame shows world detail (empty frames: "+emptyFrames+")");
        }
    }
}
