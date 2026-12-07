using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private int focusedPlanetId,pendingPlanetFocusId;
        private bool planetFocusAnimating;
        private float planetFocusStarted;
        private Vector3 planetFocusFrom;
        private const float PlanetFocusDuration=.9f;
        public int FocusedPlanetId {get{return focusedPlanetId;}}
        public bool IsPlanetFocusTransitioning {get{return planetFocusAnimating || pendingPlanetFocusId!=0;}}

        // The selected object and the tracked camera target are presentation state only.
        public bool FocusPlanet(int id,bool animate=true)
        {
            if(simulation.FindPlanet(id)==null || !simulation.IsPlanetKnown(PlayerFactionId,id) || viewFlightActive)return false;
            if(openPlanetId!=0)return NavigateToPlanet(id);
            if(!SelectPlanet(id))return false;
            CancelSpacePan();focusedPlanetId=id;pendingPlanetFocusId=0;
            planetFocusFrom=spaceFocus;planetFocusStarted=Time.unscaledTime;planetFocusAnimating=animate;
            UpdatePlanetFocus();return true;
        }

        public bool NavigateToPlanet(int id)
        {
            if(simulation.FindPlanet(id)==null || !simulation.IsPlanetKnown(PlayerFactionId,id) || viewFlightActive)return false;
            if(openPlanetId==0)return FocusPlanet(id);
            // Return through the existing atmospheric flight before approaching the other world.
            if(!BeginViewFlight(0))return false;
            SelectPlanet(id);pendingPlanetFocusId=id;focusedPlanetId=0;planetFocusAnimating=false;return true;
        }

        private int lastListWorld,delayedListWorld,landingAfterReturn;
        private double listClickTime;
        private const double ListDoubleClickSeconds=.35;

        internal bool ClickWorldListEntry(int id)
        {
            if(viewFlightActive || !simulation.IsPlanetKnown(PlayerFactionId,id))return false;
            double now=Time.unscaledTimeAsDouble;
            bool twice=id==lastListWorld && now-listClickTime<=ListDoubleClickSeconds;
            lastListWorld=twice?0:id;listClickTime=now;delayedListWorld=0;
            if(twice)
            {
                if(openPlanetId==id)return true;
                if(openPlanetId==0)return SelectPlanet(id) && BeginViewFlight(id);
                if(!NavigateToPlanet(id))return false;
                landingAfterReturn=id;
                return true;
            }
            // Some HUDs replace the list on selection. Keep the row under the
            // pointer until the double-click window closes in those layouts.
            if(openPlanetId!=0 || panelOpen){delayedListWorld=id;return true;}
            return NavigateToPlanet(id);
        }

        public void CancelPlanetFocus()
        {focusedPlanetId=0;pendingPlanetFocusId=0;planetFocusAnimating=false;landingAfterReturn=0;delayedListWorld=0;}
        private void ResetPlanetFocus(){CancelPlanetFocus();}

        private void UpdatePlanetFocus()
        {
            if(viewFlightActive)return;
            if(delayedListWorld!=0 && Time.unscaledTimeAsDouble-listClickTime>ListDoubleClickSeconds)
            {
                int selected=delayedListWorld;delayedListWorld=0;
                if(!menuOpen && !settingsOpen)NavigateToPlanet(selected);
                return;
            }
            if(landingAfterReturn!=0 && openPlanetId==0)
            {
                int selected=landingAfterReturn;landingAfterReturn=0;
                if(SelectPlanet(selected))BeginViewFlight(selected);
                return;
            }
            if(pendingPlanetFocusId!=0)
            {
                int pending=pendingPlanetFocusId;pendingPlanetFocusId=0;
                if(openPlanetId==0)FocusPlanet(pending);
                return;
            }
            if(focusedPlanetId==0)return;
            if(openPlanetId!=0 || simulation.FindPlanet(focusedPlanetId)==null || !simulation.IsPlanetKnown(PlayerFactionId,focusedPlanetId))
            {CancelPlanetFocus();return;}
            Vector3 target=planetViews[focusedPlanetId].position;
            float progress=planetFocusAnimating?Mathf.Clamp01((Time.unscaledTime-planetFocusStarted)/PlanetFocusDuration):1;
            spaceFocus=Vector3.Lerp(planetFocusFrom,target,FlightEase(progress));
            if(progress>=1)planetFocusAnimating=false;
            UpdateCamera();
        }
    }
}
