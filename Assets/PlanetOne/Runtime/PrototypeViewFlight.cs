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
        private const float TransferFraming=1.85f,TransferLegSeconds=1.55f,TransferZoomSpeed=.12f;
        private float crossingSeconds;
        private float returnSpaceZoom=24,flightSurfaceZoom;
        private Vector3 returnSpaceFocus;
        private float orbitRadius,orbitLogSpan,groundLogSpan,midpointWeight;
        private float flightProgress,flightSpan,legDuration,legPace,flightSideWidth;
        private Quaternion flightLandingBearing;
        private bool renderingFlightSystem;
        private const int FlightLayer=26;
        private int flightOriginalMask;
        private readonly System.Collections.Generic.List<Renderer> flightRenderers=new System.Collections.Generic.List<Renderer>();
        internal bool RenderingFlightSystem => renderingFlightSystem;
        internal float OrbitImageOpacity => 1-FlightEase((FlightPhase-FlightHandoff)/FlightBlend);
        private float FlightPhase => flightDestination==0?1-flightProgress:flightProgress;
        private double lastFlightTime;
        private RenderTexture flightImage;
        private bool skipFlight;
        private const float FlightDuration=2.55f,FlightHandoff=.36f,FlightBlend=.28f,GlobeZoom=24f;
        public bool IsViewTransitioning {get{return viewFlightActive;}}
        public double LastFlightSurfaceBuildMilliseconds {get;private set;}
        public double LastFlightBuildSliceMilliseconds {get{return surfaceBuildSliceMilliseconds;}}
        public float ViewTransitionProgress {get{return viewFlightActive?flightProgress:1;}}
        private long flightBuilding;
        public bool BeginViewFlight(int destination)=>BeginViewFlight(destination,0);
        private bool BeginViewFlight(int destination,long building)
        {
            if(viewFlightActive || destination==openPlanetId)return false;
            if(destination!=0 && (simulation.FindPlanet(destination)==null || !simulation.IsPlanetKnown(PlayerFactionId,destination)))return false;
            flightBuilding=building;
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
            var world=simulation.FindPlanet(flightPlanet);
            var arrival=surfaceFocus+launchCameraOffset;
            if(destination!=0)
            {
                var site=LandingSite(world);
                arrival=new Vector3((float)site.X,0,(float)site.Y);
            }
            var basis=destination==0 && carriedBasis.HasValue?carriedBasis.Value:SurfaceBasis(world,arrival);
            float altitude=Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,23,flightSurfaceZoom));
            flightLandingBearing=basis*Quaternion.Euler(Mathf.Lerp(surfacePitch,90,altitude),surfaceYaw+HexHeadingOffset,0);
            float angle=Quaternion.Angle(SystemCameraRotation,planetViews[flightPlanet].rotation*flightLandingBearing);
            legDuration=(transferTarget==0?FlightDuration:TransferLegSeconds)+angle/190f;
            legPace=1;flightSideWidth=SideWidth;
            flightProgress=0;flightSpan=FlightSpanAt(0);lastFlightTime=Time.unscaledTimeAsDouble;
            skipFlight=false;viewFlightSwitched=false;viewFlightActive=true;
        }
        private static float FlightEase(float t){t=Mathf.Clamp01(t);return t*t*t*(t*(t*6-15)+10);}
        private float GroundApproach
        {
            get
            {
                if(!viewFlightActive)return 1;
                return FlightEase(Mathf.InverseLerp(FlightHandoff,1,FlightPhase));
            }
        }
        private Quaternion FlightBearing()
        {
            var surface=planetViews[flightPlanet].rotation*flightLandingBearing;
            return Quaternion.Slerp(SystemCameraRotation,surface,FlightEase(Mathf.InverseLerp(.08f,.96f,FlightPhase)));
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
            float delta=Mathf.Min((float)(now-lastFlightTime),.05f);
            float step=delta/legDuration;
            lastFlightTime=now;
            if(surfaceBuildSteps==null || viewFlightSwitched && flightDestination==0)
            {
                legPace=Mathf.MoveTowards(legPace,1,delta*2.5f);
                flightProgress=skipFlight?1:Mathf.Min(1,flightProgress+step*legPace);
                return;
            }
            // Only a late build slows the approach to a handoff. Keep advancing
            // toward it, including while colony contents are populated after reveal.
            float limit=viewFlightSwitched?1:FlightHandoff*(.32f+.68f*terrainPreparation);
            float remaining=Mathf.Max(0,limit-flightProgress);
            float pace=Mathf.Clamp01(remaining/.10f);
            legPace=Mathf.MoveTowards(legPace,pace,delta*2.5f);
            flightProgress+=Mathf.Min(remaining,step*legPace);
        }

        // Render the live system from the same bearing, centre and angular scale as
        // the relief camera. The two globes stay registered throughout the dissolve.
        private void RenderFlightSystem()
        {
            var viewport=sceneCamera.pixelRect;
            if(flightImage==null)
            {
                flightImage=RenderTexture.GetTemporary(Mathf.Max(1,Mathf.RoundToInt(viewport.width)),
                    Mathf.Max(1,Mathf.RoundToInt(viewport.height)),24);
                flightOriginalMask=sceneCamera.cullingMask;
                spaceRoot.gameObject.SetActive(true);
            }
            spaceRoot.GetComponentsInChildren(true,flightRenderers);
            foreach(var renderer in flightRenderers)renderer.gameObject.layer=FlightLayer;
            var body=planetViews[flightPlanet];
            var rotation=body.rotation*sceneCamera.transform.rotation;
            var localCenter=Vector3.ProjectOnPlane(sceneCamera.transform.position,sceneCamera.transform.forward);
            var center=body.position+body.rotation*(localCenter*(orbitRadius/globeRadius));
            float size=flightSpan*orbitRadius;
            var position=center-rotation*Vector3.forward*Mathf.Max(300,size*3);
            renderingFlightSystem=true;
            try
            {
                sceneCamera.ResetCullingMatrix();
                sceneCamera.orthographic=true;sceneCamera.nearClipPlane=.1f;
                sceneCamera.transform.SetPositionAndRotation(position,rotation);
                sceneCamera.orthographicSize=size;sceneCamera.cullingMask=1<<FlightLayer;
                UpdateOrbitLineWidths();
                spaceBackdropCamera.transform.SetPositionAndRotation(position-center*.6f,rotation);
                spaceBackdropCamera.nearClipPlane=1;
                planetPointRoot.gameObject.SetActive(false);
                systemSun.transform.rotation=Quaternion.Euler(48,-35,0);
                Shader.SetGlobalVector("_ColonySkySun",Vector4.zero);Shader.SetGlobalFloat("_SkyDaylight",0);
                SetFlightExposure(1);
                RenderWorldTo(flightImage,viewport.width/viewport.height);
            }
            finally
            {
                renderingFlightSystem=false;
                sceneCamera.cullingMask=flightOriginalMask & ~(1<<FlightLayer);
                UpdateCamera();
            }
        }

        private void UpdateViewFlight()
        {
            if(!viewFlightActive)return;
            if(crossingBetweenWorlds){AdvanceWorldCrossing();return;}
            AdvanceFlightClock();
            flightSpan=FlightSpanAt(flightProgress);
            AimFlightCamera();
            if(!viewFlightSwitched && flightProgress>=(flightDestination==0?1-FlightHandoff:FlightHandoff) && surfaceBuildSteps==null)
            {
                ReleaseFlightImage();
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
            if(openPlanetId==flightPlanet && FlightPhase>=FlightHandoff && FlightPhase<FlightHandoff+FlightBlend)
                RenderFlightSystem();
            else ReleaseFlightImage();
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
                long arrivalBuilding=flightBuilding;
                EndViewFlight();
                if(openPlanetId!=0 && arrivalBuilding!=0)SelectBuilding(arrivalBuilding);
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

        private PlanetOne.Core.SimPoint LandingSite(PlanetOne.Core.PlanetState world)
        {
            var target=flightBuilding==0?null:world.Buildings.Find(b=>b.Id==flightBuilding && ListedBuilding(world,b));
            if(target==null)target=world.Buildings.Find(b=>b.Kind==PlanetOne.Core.BuildingKind.Headquarters);
            return target==null?PlanetOne.Core.HexGrid.ToWorld(8,6):PlanetOne.Core.SurfaceSite.Position(target.X,target.Y,target.Site);
        }
        private void EndViewFlight()
        {
            flightBuilding=0;
            if(viewFlightActive)SetFlightExposure(0);
            if(transferTarget!=0){returnSpaceFocus=savedSystemFocus;returnSpaceZoom=savedSystemZoom;}
            crossingBetweenWorlds=false;transferTarget=0;
            ReleaseFlightImage();viewFlightActive=false;
        }

        private void ReleaseFlightImage()
        {
            if(flightImage==null)return;
            RenderTexture.ReleaseTemporary(flightImage);flightImage=null;
            sceneCamera.cullingMask=flightOriginalMask;
            spaceRoot.gameObject.SetActive(openPlanetId==0);
            flightRenderers.Clear();
        }

        private void DrawFlightImage(float scale)
        {
            if(flightImage==null || Event.current.type!=EventType.Repaint)return;
            float opacity=OrbitImageOpacity;
            var view=WorldViewport;
            var rect=new Rect(view.x/scale,(Screen.height-view.yMax)/scale,view.width/scale,view.height/scale);
            var original=GUI.color;
            GUI.color=new Color(1,1,1,opacity);
            GUI.DrawTextureWithTexCoords(rect,flightImage,new Rect(0,0,1,1),opacity<.99999f);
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
