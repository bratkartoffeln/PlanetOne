using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private bool viewFlightActive,viewFlightSwitched,switchingFlight;
        private int flightDestination,flightPlanet;
        private float flightStarted,flightStartZoom,returnSpaceZoom=24,flightSurfaceZoom=6.2f;
        private RenderTexture flightImage;
        private bool skipFlight;
        private Vector3 flightStartFocus,returnSpaceFocus,flightSurfaceFocus;
        private const float FlightDuration=1.8f,FlightHandoff=.42f,FlightBlend=.16f,GlobeZoom=24f;
        public bool IsViewTransitioning {get{return viewFlightActive;}}
        public double LastFlightSurfaceBuildMilliseconds {get;private set;}
        public double LastFlightBuildSliceMilliseconds {get{return surfaceBuildSliceMilliseconds;}}
        public float ViewTransitionProgress {get{return viewFlightActive?Mathf.Clamp01((Time.unscaledTime-flightStarted)/FlightDuration):1;}}
        public bool BeginViewFlight(int destination)
        {
            if(viewFlightActive || destination==openPlanetId)return false;
            if(destination!=0 && (simulation.FindPlanet(destination)==null || !simulation.IsPlanetKnown(PlayerFactionId,destination)))return false;
            if(openPlanetId!=0 && destination!=0){SetView(destination);return true;}
            if(destination!=0)CancelPlanetFocus();
            CloseCommandMenu();CancelPlacement();CancelSpacePan();militaryTargetMode=null;spaceMoveTargetMode=false;
            flightDestination=destination;flightPlanet=destination==0?openPlanetId:destination;
            flightStartFocus=openPlanetId==0?spaceFocus:surfaceFocus;flightStartZoom=openPlanetId==0?spaceZoom:surfaceZoom;
            if(destination!=0)
            {
                returnSpaceFocus=spaceFocus;returnSpaceZoom=spaceZoom;
                surfaceBuildSteps=PrepareSurfaceTerrain(simulation.FindPlanet(destination),true);
                surfaceBuildSliceMilliseconds=0;LastFlightSurfaceBuildMilliseconds=0;
            }
            skipFlight=false;viewFlightSwitched=false;viewFlightActive=true;flightStarted=Time.unscaledTime;
            return true;
        }
        private static float FlightEase(float t){t=Mathf.Clamp01(t);return t*t*t*(t*(t*6-15)+10);}
        private Vector3 FlightPlanetPosition()
        {Transform view;return planetViews.TryGetValue(flightPlanet,out view)?view.position:spaceFocus;}
        private float FlightCloseZoom()
        {
            // Match the projected diameter of the colony at its globe zoom.
            return planetViews.TryGetValue(flightPlanet,out var view)?view.localScale.x*.65f:.5f;
        }

        private void UpdateViewFlight()
        {
            if(!viewFlightActive)return;
            float t=skipFlight?1:ViewTransitionProgress;
            bool landing=flightDestination!=0;
            if(!viewFlightSwitched)
            {
                float approach=FlightEase(t/FlightHandoff);
                if(landing)
                {
                    spaceFocus=Vector3.Lerp(flightStartFocus,FlightPlanetPosition(),approach);
                    spaceZoom=Mathf.Lerp(flightStartZoom,FlightCloseZoom(),approach);
                    SetFlightExposure(approach);
                }
                else
                {
                    surfaceFocus=flightStartFocus;
                    surfaceZoom=Mathf.Lerp(flightStartZoom,GlobeZoom,approach);
                }
                UpdateCamera();
                if(t<FlightHandoff)return;
                // Keep the live orbital camera on the moving planet until its terrain exists.
                if(surfaceBuildSteps!=null){HoldAtHandoff();return;}
                var viewport=sceneCamera.pixelRect;
                flightImage=RenderTexture.GetTemporary(Mathf.Max(1,Mathf.RoundToInt(viewport.width)),
                    Mathf.Max(1,Mathf.RoundToInt(viewport.height)),24);
                RenderWorldTo(flightImage);
                switchingFlight=true;
                try{SetView(flightDestination);}
                finally{switchingFlight=false;}
                viewFlightSwitched=true;
                flightSurfaceFocus=surfaceFocus;flightSurfaceZoom=surfaceZoom;
                HoldAtHandoff();t=skipFlight?1:FlightHandoff;
            }
            if(surfaceBuildSteps!=null){HoldAtHandoff();t=FlightHandoff;}
            float progress=FlightEase((t-FlightHandoff-FlightBlend)/(1-FlightHandoff-FlightBlend));
            if(landing)
            {
                surfaceZoom=Mathf.Lerp(GlobeZoom,flightSurfaceZoom,progress);
                surfaceFocus=flightSurfaceFocus;
            }
            else
            {
                spaceFocus=Vector3.Lerp(FlightPlanetPosition(),returnSpaceFocus,progress);
                spaceZoom=Mathf.Lerp(FlightCloseZoom(),returnSpaceZoom,progress);
                SetFlightExposure(1-progress);
            }
            UpdateCamera();
            if(t>=FlightHandoff+FlightBlend)ReleaseFlightImage();
            if(t>=1)EndViewFlight();
        }

        private void HoldAtHandoff(){flightStarted=Time.unscaledTime-FlightDuration*FlightHandoff;}

        private void FinishViewFlight()
        {
            if(!viewFlightActive)return;
            skipFlight=true;UpdateViewFlight();
        }

        private void SetFlightExposure(float amount)
        {
            if(celestialMaterials.TryGetValue(flightPlanet,out var material))material.SetFloat("_FlightExposure",amount);
        }

        private void EndViewFlight()
        {
            if(viewFlightActive)SetFlightExposure(0);
            ReleaseFlightImage();viewFlightActive=false;
        }

        private void ReleaseFlightImage()
        {
            if(flightImage==null)return;
            RenderTexture.ReleaseTemporary(flightImage);flightImage=null;
        }

        private void DrawFlightImage(float scale)
        {
            if(flightImage==null || Event.current.type!=EventType.Repaint)return;
            float opacity=1-FlightEase((ViewTransitionProgress-FlightHandoff)/FlightBlend);
            var view=WorldViewport;
            var rect=new Rect(view.x/scale,(Screen.height-view.yMax)/scale,view.width/scale,view.height/scale);
            var original=GUI.color;
            GUI.color=new Color(1,1,1,opacity);
            GUI.DrawTexture(rect,flightImage,ScaleMode.StretchToFill,opacity<.99999f);
            GUI.color=original;
        }

        private void DrawViewFlight(float width,float height)
        {
            if(!viewFlightActive)return;
            var planet=simulation.FindPlanet(flightPlanet);
            string label=(flightDestination==0?"Rückkehr ins Sonnensystem":"Anflug auf "+(planet==null?"Planet":planet.Name));
            float w=bodyStyle.CalcSize(new GUIContent(label)).x+48;
            w+=48;
            var panel=new Rect((width-w)/2,height-BottomHeight-65,w,48);DrawPanel(panel);LabelFitted(new Rect(panel.x+24,panel.y+10,w-48,TextLineHeight),label,bodyStyle);
        }
    }
}
