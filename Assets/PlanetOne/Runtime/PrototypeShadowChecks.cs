using System.Collections;
using System.IO;
using PlanetOne.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunShadowChecks()
        {
            if(!controller.HasActiveSession)controller.RequestNewSession(0,"3003");
            controller.SetMenuVisible(false);controller.StartMilitaryFixture();controller.SetSimulationPaused(true);
            var p=controller.Simulation.FindPlanet(1);
            var headquarters=p.Buildings.Find(b=>b.Kind==BuildingKind.Headquarters);
            p.Buildings.RemoveAll(b=>b!=headquarters);p.Units.Clear();
            controller.SetView(0);controller.SetView(1);controller.SelectBuilding(0);controller.CloseContextPanel();
            yield return null;yield return null;
            var model=System.Array.Find(FindObjectsByType<ColonyModelAnchor>(FindObjectsSortMode.None),a=>a.name==Definitions.Get(BuildingKind.Headquarters).Name);
            var parts=model.GetComponentsInChildren<Renderer>();
            var casters=System.Array.FindAll(parts,r=>r.shadowCastingMode!=ShadowCastingMode.Off && r.enabled);
            var frame=model.Frame;
            var projected=frame.MultiplyPoint3x4(model.transform.position);
            Require(casters.Length>0 && System.Array.TrueForAll(casters,r=>r.bounds.Contains(projected)),
                "Unselected building has physical globe-space shadow bounds");
            controller.SetSurfaceFocus(model.transform.position);
            var light=GameObject.Find("Sonnenlicht").GetComponent<Light>();
            var up=projected.normalized;
            var tangent=Vector3.Cross(up,Mathf.Abs(up.y)>.9f?Vector3.right:Vector3.up).normalized;
            var sunny=Quaternion.LookRotation(-(up*.72f+tangent*.69f).normalized);
            var zooms=new[]{3f,4.2f,6.2f};
            for(int i=0;i<zooms.Length;i++)
            {
                controller.SetColonyZoom(zooms[i]);
                yield return null;
                light.transform.rotation=sunny;
                var camera=Camera.main;
                float depth=camera.WorldToViewportPoint(projected).z;
                Require(QualitySettings.shadowDistance>depth && camera.nearClipPlane<depth,
                    "Shadow range includes the visible terrain at zoom "+i);
                string withCaster=Path.Combine(outputDirectory,"shadow-unselected-"+i+".png");
                string withoutCaster=Path.Combine(outputDirectory,"shadow-disabled-"+i+".png");
                controller.CaptureWorld(withCaster);
                var modes=new ShadowCastingMode[casters.Length];
                for(int j=0;j<casters.Length;j++){modes[j]=casters[j].shadowCastingMode;casters[j].shadowCastingMode=ShadowCastingMode.Off;}
                try{controller.CaptureWorld(withoutCaster);}
                finally{for(int j=0;j<casters.Length;j++)casters[j].shadowCastingMode=modes[j];}
                int pixels=DarkenedPixels(withCaster,withoutCaster);
                Require(pixels>(i==2?20:100),"Real building shadows darken "+pixels+" pixels while unselected at zoom "+zooms[i]);
                if(i==2)
                {
                    var terrain=GameObject.Find("Durchgehendes Relief").GetComponent<Renderer>();
                    Require(terrain.shadowCastingMode==ShadowCastingMode.Off && terrain.receiveShadows,
                        "Wide terrain avoids its self-shadow aliasing while still receiving object shadows");
                    light.shadows=LightShadows.None;
                    try{controller.CaptureWorld(Path.Combine(outputDirectory,"shadow-sun-disabled-wide.png"));}
                    finally{light.shadows=LightShadows.Soft;}
                }
            }
            controller.SetColonyZoom(3);controller.SetOrbitCamera(controller.CameraYaw+5,50);
            yield return null;
            light.transform.rotation=sunny;
            var turned=Path.Combine(outputDirectory,"shadow-turned-unselected.png");
            var turnedClean=Path.Combine(outputDirectory,"shadow-turned-disabled.png");
            controller.CaptureWorld(turned);
            var turnedModes=new ShadowCastingMode[casters.Length];
            for(int j=0;j<casters.Length;j++){turnedModes[j]=casters[j].shadowCastingMode;casters[j].shadowCastingMode=ShadowCastingMode.Off;}
            try{controller.CaptureWorld(turnedClean);}
            finally{for(int j=0;j<casters.Length;j++)casters[j].shadowCastingMode=turnedModes[j];}
            Require(DarkenedPixels(turned,turnedClean)>100,"Unselected building keeps casting shadows after camera rotation");
            controller.SelectBuilding(headquarters.Id);yield return null;
            var marker=System.Array.Find(FindObjectsByType<LineRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None),line=>line.name=="Auswahl");
            Require(marker.shadowCastingMode==ShadowCastingMode.Off && !marker.receiveShadows,
                "Selection outline has no influence on the light's shadow map");
            Require(System.Array.TrueForAll(casters,r=>r.bounds.Contains(projected)),
                "Selecting the building preserves its physical shadow bounds");
            light.transform.rotation=sunny;
            controller.CaptureWorld(Path.Combine(outputDirectory,"shadow-selected.png"));
        }

        private static int DarkenedPixels(string shadow,string clean)
        {
            var a=new Texture2D(2,2,TextureFormat.RGB24,false);
            var b=new Texture2D(2,2,TextureFormat.RGB24,false);
            try
            {
                a.LoadImage(File.ReadAllBytes(shadow));b.LoadImage(File.ReadAllBytes(clean));
                var before=a.GetPixels32();var after=b.GetPixels32();int count=0;
                for(int i=0;i<before.Length;i++)
                {
                    var x=before[i];var y=after[i];
                    if(y.r+y.g+y.b-x.r-x.g-x.b>18)count++;
                }
                return count;
            }
            finally{Destroy(a);Destroy(b);}
        }
    }
}
