using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private bool viewFlightActive,viewFlightSwitched,switchingFlight;
        private int flightDestination,flightPlanet,transferTarget,transferSource;
        private bool crossingBetweenWorlds;
        private float transferElapsed,savedSystemZoom,terrainPreparation;
        private Vector3 savedSystemFocus;
        private const float TransferFraming=1.85f,TransferLegSeconds=1.10f,TransferZoomSpeed=.12f;
        private float crossingSeconds;
        private float returnSpaceZoom=24,flightSurfaceZoom;
        private Vector3 returnSpaceFocus;
        private float orbitRadius,orbitLogSpan,groundLogSpan,midpointWeight;
        private float flightProgress,flightSpan,imageSpan;
        private double lastFlightTime;
        private RenderTexture flightImage;
        private bool skipFlight;
        private const float FlightDuration=1.8f,FlightHandoff=.42f,FlightBlend=.16f,GlobeZoom=24f;
        public bool IsViewTransitioning {get{return viewFlightActive;}}
        public double LastFlightSurfaceBuildMilliseconds {get;private set;}
        public double LastFlightBuildSliceMilliseconds {get{return surfaceBuildSliceMilliseconds;}}
        public float ViewTransitionProgress {get{return viewFlightActive?flightProgress:1;}}
        public bool BeginViewFlight(int destination)
        {
            if(viewFlightActive || destination==openPlanetId)return false;
            if(destination!=0 && (simulation.FindPlanet(destination)==null || !simulation.IsPlanetKnown(PlayerFactionId,destination)))return false;
            if(openPlanetId!=0 && destination!=0)
            {
                CancelPlanetFocus();
                transferSource=openPlanetId;transferTarget=destination;
                savedSystemFocus=returnSpaceFocus;savedSystemZoom=returnSpaceZoom;
                returnSpaceFocus=planetViews[transferSource].position;
                returnSpaceZoom=TransferFraming*planetViews[transferSource].localScale.x*.5f;
                destination=0;
            }
            StartFlightLeg(destination,false);
            return true;
        }

        private void StartFlightLeg(int destination,bool terrainPrepared)
        {
            if(destination!=0)CancelPlanetFocus();
            CloseCommandMenu();CancelPlacement();CancelSpacePan();militaryTargetMode=null;spaceMoveTargetMode=false;
            if(!terrainPrepared)terrainPreparation=0;
            flightDestination=destination;flightPlanet=destination==0?openPlanetId:destination;
            if(destination!=0)
            {
                returnSpaceFocus=spaceFocus;returnSpaceZoom=spaceZoom;
                if(!terrainPrepared)
                {
                    surfaceBuildSteps=PrepareSurfaceTerrain(simulation.FindPlanet(destination),true);
                    surfaceBuildSliceMilliseconds=0;LastFlightSurfaceBuildMilliseconds=0;
                }
            }
            orbitRadius=planetViews[flightPlanet].localScale.x*.5f;
            flightSurfaceZoom=destination==0?surfaceZoom:DefaultColonyZoom;
            float radius=ColonyRadius(simulation.FindPlanet(flightPlanet));
            orbitLogSpan=Mathf.Log(returnSpaceZoom/orbitRadius);
            groundLogSpan=Mathf.Log(SurfaceOrthoSize(simulation.FindPlanet(flightPlanet),flightSurfaceZoom)/radius);
            // Give most of the frame to the globe at the handoff, even from a distant system view.
            midpointWeight=Mathf.Clamp(Mathf.InverseLerp(orbitLogSpan,groundLogSpan,Mathf.Log(1.30f)),.15f,.85f);
            flightProgress=0;flightSpan=FlightSpanAt(0);lastFlightTime=Time.unscaledTimeAsDouble;
            skipFlight=false;viewFlightSwitched=false;viewFlightActive=true;
        }
        private static float FlightEase(float t){t=Mathf.Clamp01(t);return t*t*t*(t*(t*6-15)+10);}
        private float GroundApproach
        {
            get
            {
                if(!viewFlightActive)return 1;
                float phase=flightDestination!=0?flightProgress:1-flightProgress;
                return FlightEase(Mathf.InverseLerp(FlightHandoff+FlightBlend,1,phase));
            }
        }
        private Vector3 FlightPlanetPosition()
        {Transform view;return planetViews.TryGetValue(flightPlanet,out view)?view.position:spaceFocus;}
        // Orthographic half-height in planet radii. Both scenes and the outgoing image
        // follow this same scale curve through the handoff in either direction.
        private float FlightSpanAt(float progress)
        {
            float phase=flightDestination!=0?progress:1-progress;
            float u=FlightEase(phase);
            float weight=midpointWeight*u/(midpointWeight*u+(1-midpointWeight)*(1-u));
            float logSpan=Mathf.Lerp(orbitLogSpan,groundLogSpan,weight);
            if(transferTarget!=0)logSpan-=TransferZoomSpeed*phase*(1-phase)*(1-phase);
            return Mathf.Exp(logSpan);
        }

        // The chord fixes both target centers. The quadratic term provides a
        // projected ballistic arc with no sharp corner or change of target.
        private Vector3 FlightArc(Vector3 from,Vector3 to,float t)
        {
            var chord=to-from;
            var up=SystemCameraRotation*Vector3.up;
            var side=Vector3.ProjectOnPlane(up,chord);
            return Vector3.Lerp(from,to,t)+side*(.56f*chord.magnitude*t*(1-t));
        }

        private void AimFlightCamera()
        {
            float phase=flightDestination!=0?flightProgress:1-flightProgress;
            if(openPlanetId==0)
            {
                float centered=FlightEase(phase/FlightHandoff);
                spaceZoom=orbitRadius*flightSpan;
                // Keep the remaining pan proportional to the shrinking visible field.
                float offset=(1-centered)*Mathf.Min(1,spaceZoom/returnSpaceZoom);
                spaceFocus=transferTarget!=0?FlightPlanetPosition():FlightArc(FlightPlanetPosition(),returnSpaceFocus,offset);
                SetFlightExposure(centered);
            }
            else
            {
                surfaceZoom=Mathf.Lerp(GlobeZoom,flightSurfaceZoom,GroundApproach);
            }
            UpdateCamera();
        }

        private void AdvanceFlightClock()
        {
            double now=Time.unscaledTimeAsDouble;
            float step=Mathf.Min((float)(now-lastFlightTime),.075f)/(transferTarget==0?FlightDuration:TransferLegSeconds);
            lastFlightTime=now;
            if(surfaceBuildSteps==null || viewFlightSwitched && flightDestination==0)
            {
                flightProgress=skipFlight?1:Mathf.Min(1,flightProgress+step);
                return;
            }
            // Only a late build slows the approach to a handoff. Keep advancing
            // toward it, including while colony contents are populated after reveal.
            float limit=viewFlightSwitched?1:FlightHandoff*(.32f+.68f*terrainPreparation);
            const float lead=.10f;
            float regular=Mathf.Min(step,Mathf.Max(0,limit-lead-flightProgress));
            flightProgress+=regular;
            flightProgress+=Mathf.Max(0,limit-flightProgress)*(1-Mathf.Exp(-(step-regular)/lead));
        }

        private void CaptureFlightImage()
        {
            var viewport=sceneCamera.pixelRect;
            flightImage=RenderTexture.GetTemporary(Mathf.Max(1,Mathf.RoundToInt(viewport.width)),
                Mathf.Max(1,Mathf.RoundToInt(viewport.height)),24);
            // The retreat reveals more sky. Capture that margin before switching scenes.
            imageSpan=Mathf.Max(flightSpan,FlightSpanAt(FlightHandoff+FlightBlend));
            float oldSize=sceneCamera.orthographicSize;
            try
            {
                sceneCamera.orthographicSize=oldSize*(imageSpan/flightSpan);
                RenderWorldTo(flightImage);
            }
            finally{sceneCamera.orthographicSize=oldSize;}
        }

        private void UpdateViewFlight()
        {
            if(!viewFlightActive)return;
            if(crossingBetweenWorlds){AdvanceWorldCrossing();return;}
            AdvanceFlightClock();
            flightSpan=FlightSpanAt(flightProgress);
            AimFlightCamera();
            if(!viewFlightSwitched && flightProgress>=FlightHandoff && surfaceBuildSteps==null)
            {
                if(flightProgress<FlightHandoff+FlightBlend)CaptureFlightImage();
                switchingFlight=true;
                try{SetView(flightDestination);}
                finally{switchingFlight=false;}
                viewFlightSwitched=true;
                if(transferTarget!=0 && flightDestination==0)
                {
                    terrainPreparation=0;
                    surfaceBuildSteps=PrepareSurfaceTerrain(simulation.FindPlanet(transferTarget),true);
                    surfaceBuildSliceMilliseconds=0;LastFlightSurfaceBuildMilliseconds=0;
                }
                AimFlightCamera();
            }
            if(flightProgress>=FlightHandoff+FlightBlend)ReleaseFlightImage();
            if(flightProgress>=1 && viewFlightSwitched && (surfaceBuildSteps==null || transferTarget!=0 && flightDestination==0))
            {
                if(transferTarget!=0 && flightDestination==0)
                {
                    crossingBetweenWorlds=true;transferElapsed=0;
                    var separation=Vector3.Distance(planetViews[transferSource].position,planetViews[transferTarget].position);
                    crossingSeconds=Mathf.Clamp(.95f+.24f*Mathf.Log(1+separation/Mathf.Max(.01f,spaceZoom)),1,2.4f);
                    return;
                }
                if(flightDestination==0){spaceZoom=returnSpaceZoom;spaceFocus=returnSpaceFocus;}
                EndViewFlight();
                UpdateCamera();
            }
        }

        private void AdvanceWorldCrossing()
        {
            double now=Time.unscaledTimeAsDouble;
            float step=Mathf.Min((float)(now-lastFlightTime),.075f)/crossingSeconds;
            lastFlightTime=now;
            // Keep approaching while the terrain loads. The two endpoints share their
            // live orbital positions and the framing of the adjoining flight legs.
            float limit=surfaceBuildSteps==null?1:.18f+.81f*terrainPreparation;
            float remaining=Mathf.Max(0,limit-transferElapsed);
            if(surfaceBuildSteps!=null)step*=Mathf.Clamp01(remaining/.12f);
            transferElapsed=skipFlight?limit:transferElapsed+Mathf.Min(step,remaining);
            float progress=transferElapsed;
            var source=planetViews[transferSource];var target=planetViews[transferTarget];
            float t=FlightEase(progress);
            spaceFocus=FlightArc(source.position,target.position,t);
            float lift=TransferZoomSpeed*crossingSeconds/TransferLegSeconds*progress*(1-progress);
            spaceZoom=TransferFraming*.5f*Mathf.Exp(Mathf.Lerp(Mathf.Log(source.localScale.x),Mathf.Log(target.localScale.x),t)+lift);
            UpdateCamera();
            if(progress<1 || surfaceBuildSteps!=null)return;
            crossingBetweenWorlds=false;
            bool finish=skipFlight;
            StartFlightLeg(transferTarget,true);
            skipFlight=finish;
        }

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
            if(transferTarget!=0){returnSpaceFocus=savedSystemFocus;returnSpaceZoom=savedSystemZoom;}
            crossingBetweenWorlds=false;transferTarget=0;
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
            float crop=Mathf.Min(1,flightSpan/imageSpan);
            float margin=(1-crop)*.5f;
            GUI.DrawTextureWithTexCoords(rect,flightImage,new Rect(margin,margin,crop,crop),opacity<.99999f);
            GUI.color=original;
        }

        private void DrawViewFlight(float width,float height)
        {
            if(!viewFlightActive)return;
            var planet=simulation.FindPlanet(transferTarget!=0?transferTarget:flightPlanet);
            string label=(flightDestination==0 && transferTarget==0?"Rückkehr ins Sonnensystem":"Anflug auf "+(planet==null?"Planet":planet.Name));
            float w=bodyStyle.CalcSize(new GUIContent(label)).x+48;
            w+=48;
            var panel=new Rect((width-w)/2,height-BottomHeight-65,w,48);DrawPanel(panel);LabelFitted(new Rect(panel.x+24,panel.y+10,w-48,TextLineHeight),label,bodyStyle);
        }
    }
}
