using System.Collections;
using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator RunWallChecks()
        {
            controller.StartMilitaryFixture();controller.SetSimulationPaused(true);controller.SetView(1);controller.CloseContextPanel();
            var sim=controller.Simulation;var planet=sim.FindPlanet(1);var ring=new List<BuildingState>();
            // Explicit geometry fixture; never injected into a normal game economy.
            for(int i=0;i<6;i++)
            {
                var cell=HexGrid.Neighbor(22,16,i);var kind=i==0?BuildingKind.Gate:BuildingKind.Wall;
                var b=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=kind,X=cell.X,Y=cell.Y,Built=true,Health=Definitions.BuildingHealth(kind)};
                planet.Buildings.Add(b);ring.Add(b);
            }
            var focus=HexGrid.ToWorld(22,16);controller.SetSurfaceFocus(new Vector3((float)focus.X,0,(float)focus.Y));yield return null;yield return null;
            foreach(var b in ring)
            {
                var view=controller.ConstructionView(b.Id);int arms=0;
                foreach(var child in view.GetComponentsInChildren<Transform>())if(child.name=="Verbundene Mauer")
                {
                    arms++;Require(child.Find("Mauerfeld").localScale.x<=.12f,"Connected fortification remains narrower than a building");
                    var light=child.Find("Lichtleiste auf der Mauerkrone");
                    Require(light!=null && light.localPosition.y>child.Find("Mauerabschluss").localPosition.y &&
                        light.localScale.z>light.localScale.x,"A longitudinal lamp is centred above this wall span");
                }
                Require(arms==2&&view.Find("Fundament")==null && view.Find("Mauerpfeiler")==null,"Each ring segment connects both neighbours without a broad building foundation");
            }
            yield return Capture("connected-walls-gate.png");Require(captureFailure==null,"Closed wall ring and aligned gate captured");
            var removed=ring[2];planet.Buildings.Remove(removed);yield return null;yield return null;
            var adjacent=controller.ConstructionView(ring[1].Id);int remaining=0;
            foreach(var child in adjacent.GetComponentsInChildren<Transform>())if(child.name=="Verbundene Mauer")remaining++;
            Require(remaining==1,"Removing a neighbour rebuilds the adjacent wall connection");
            foreach(var kind in new[]{BuildingKind.GunTower,BuildingKind.AntiTankTower,BuildingKind.FlakTower,BuildingKind.ArtilleryTower})
            {
                var tower=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=kind,X=removed.X,Y=removed.Y,Built=true,Health=Definitions.BuildingHealth(kind)};
                planet.Buildings.Add(tower);yield return null;yield return null;
                var view=controller.ConstructionView(tower.Id);
                var collar=view.Find("Maueranschluss");var weapon=view.Find("Turret");
                Require(collar.Find("Verbundene Mauer/Mauerfeld")!=null && weapon!=null,"Wall meets the fixed base of "+kind);
                var axis=view.GetComponent<ColonyModelAnchor>().Frame;
                Vector3 basePoint=axis.MultiplyPoint3x4(view.position),up=axis.MultiplyVector(Vector3.up);
                var movingParts=weapon.GetComponentsInChildren<MeshRenderer>();
                var block=new MaterialPropertyBlock();
                // Renderer.bounds is the authoring chart. Measure the shader-transformed
                // vertices in the tower's tangent frame, within its actual swept radius.
                float underside=float.MaxValue,sweep=0;
                for(int yaw=0;yaw<360;yaw+=15)
                {
                    weapon.localRotation=Quaternion.Euler(0,yaw,0);
                    foreach(var part in movingParts)
                    foreach(var vertex in part.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        Vector3 offset=axis.MultiplyPoint3x4(part.transform.TransformPoint(vertex))-basePoint;
                        underside=Mathf.Min(underside,Vector3.Dot(offset,up));
                        sweep=Mathf.Max(sweep,Vector3.ProjectOnPlane(offset,up).magnitude);
                    }
                }
                float wallTop=float.MinValue,crown=float.MinValue;
                foreach(var wall in new[]{collar,controller.ConstructionView(ring[1].Id),controller.ConstructionView(ring[3].Id)})
                foreach(var panel in wall.GetComponentsInChildren<MeshRenderer>())
                {
                    panel.GetPropertyBlock(block);
                    var frame=block.GetMatrix("_ColonyModelFrame");
                    foreach(var vertex in panel.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        Vector3 offset=frame.MultiplyPoint3x4(panel.transform.TransformPoint(vertex))-basePoint;
                        if(Vector3.ProjectOnPlane(offset,up).magnitude>sweep+.01f)continue;
                        float level=Vector3.Dot(offset,up);
                        wallTop=Mathf.Max(wallTop,level);
                        if(wall==collar && panel.name=="Mauerabschluss")crown=Mathf.Max(crown,level);
                    }
                }
                Require(movingParts.Length>0 && crown>float.MinValue && underside>wallTop,"Rotating assembly clears both adjacent walls through 360 degrees: "+kind+" ("+(underside-wallTop).ToString("F3")+")");
                float gap=underside-crown;
                Require(gap>0 && gap<=.12f,"Turntable sits just above the connected wall crown: "+kind+" ("+gap.ToString("F3")+")");
                if(kind==BuildingKind.AntiTankTower)
                {
                    float zoom=Camera.main.orthographicSize;
                    controller.SetSurfaceFocus(view.position);Camera.main.orthographicSize=1.4f;
                    controller.CaptureWorld(System.IO.Path.Combine(outputDirectory,"tower-wall-clearance.png"));
                    controller.SetSurfaceFocus(new Vector3((float)focus.X,0,(float)focus.Y));Camera.main.orthographicSize=zoom;
                }
                planet.Buildings.Remove(tower);yield return null;
            }
            controller.PreviewConstructionAtCell(BuildingKind.Wall,removed.X,removed.Y);yield return null;
            int previewArms=0;foreach(var child in controller.PlacementPreviewView.GetComponentsInChildren<Transform>())if(child.name=="Verbundene Mauer")previewArms++;
            Require(previewArms==2,"Wall placement preview connects the actual neighbouring segments");
            yield return Capture("connected-wall-preview.png");Require(captureFailure==null,"Connected wall preview captured");controller.EndConstructionPreview();

            var grid=GeodesicGrid.ForPlacement(planet);
            int field=grid.Nearest(PlanetGeography.Direction(planet,15,12));
            var site=SurfaceSite.Snap(planet,grid.Center(field),120,out var centerCell);
            for(int i=0;i<2;i++)
            {
                var fit=SurfaceSite.Snap(planet,grid.Center(grid.Neighbor(field,i)),60,out var n);
                var kind=i==0?BuildingKind.Gate:BuildingKind.GunTower;
                planet.Buildings.Add(new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=kind,X=n.X,Y=n.Y,Site=fit,
                    Built=true,Health=Definitions.BuildingHealth(kind)});
            }
            controller.PreviewConstructionAtCell(BuildingKind.Wall,centerCell.X,centerCell.Y,site);
            var preview=controller.PlacementPreviewView;
            Require(preview.GetComponentsInChildren<ColonyWallSpan>().Length==2 && preview.Find("Mauerpfeiler")==null,
                "A rotated geodesic preview reaches its actual gate and tower neighbours");
            controller.EndConstructionPreview();
            var snapped=new BuildingState{Id=sim.State.NextEntityId++,PlanetId=1,Kind=BuildingKind.Wall,
                X=centerCell.X,Y=centerCell.Y,Site=site,Built=true,Health=Definitions.BuildingHealth(BuildingKind.Wall)};
            planet.Buildings.Add(snapped);yield return null;yield return null;
            var snappedView=controller.ConstructionView(snapped.Id);
            Require(snappedView.GetComponentsInChildren<ColonyWallSpan>().Length==2 && snappedView.Find("Mauerpfeiler")==null,
                "The built rotated wall has both geodesic connections and no raised centre pillar");
            Require(controller.PreviewConstructionAtCell(BuildingKind.Gate,centerCell.X,centerCell.Y,site),
                "A gate preview accepts a finished neighbouring wall segment");
            Require(controller.PreviewConstructionAtCell(BuildingKind.GunTower,centerCell.X,centerCell.Y,site),
                "A tower preview accepts the existing friendly wall: "+sim.ValidatePlacement(1,BuildingKind.GunTower,centerCell.X,centerCell.Y,1,site));
            controller.EndConstructionPreview();
            int buildingCount=planet.Buildings.Count;
            controller.RequestConstruction(1,BuildingKind.GunTower,centerCell.X,centerCell.Y,site);
            controller.SetSimulationPaused(false);sim.Step();controller.SetSimulationPaused(true);yield return null;yield return null;
            Require(planet.Buildings.Count==buildingCount && snapped.Kind==BuildingKind.GunTower && !snapped.Built &&
                controller.ConstructionView(snapped.Id).Find("Turret")!=null,"The order converts the wall to one paid tower construction site");
            yield return Capture("tower-on-wall.png");
        }
    }
}
