using System.Collections;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeSmokeRunner
    {
        private IEnumerator CheckPlanetModelsAndGrab()
        {
            var game=controller.Simulation;
            var p=game.FindPlanet(1);
            // Real models, placed by the test fixture at both chart joins and at the pole.
            var sites=new[]{new GridCell(0,0),new GridCell(p.Width-1,p.Height-1),new GridCell(p.Width/4,p.Height/2)};
            var warehouses=new BuildingState[sites.Length];
            for(int i=0;i<sites.Length;i++)
                warehouses[i]=InvasionFixture.AddBuilding(game,p.Id,BuildingKind.Warehouse,sites[i].X,sites[i].Y);
            var tank=InvasionFixture.AddUnit(game,p.Id,1,UnitKind.Tank,1,0);
            controller.SetView(1);controller.CloseContextPanel();
            CheckRigidFrame(controller.UnitView(tank.Id));
            foreach(var b in warehouses)
            {
                var cell=HexGrid.ToWorld(b.X,b.Y);
                controller.SetSurfaceFocus(new Vector3((float)cell.X,0,(float)cell.Y));controller.SetColonyZoom(4);
                var model=controller.ConstructionView(b.Id);
                controller.PreviewConstructionAtCell(b.Kind,b.X,b.Y);
                var real=CheckRigidFrame(model);
                var preview=CheckRigidFrame(controller.PlacementPreviewView);
                Require((real.MultiplyPoint3x4(model.position)-preview.MultiplyPoint3x4(controller.PlacementPreviewView.position)).magnitude<.001f,
                    "Preview and finished foundation coincide at "+b.X+","+b.Y);
                controller.EndConstructionPreview();
                if(b==warehouses[0]){yield return null;yield return Capture("surface-rigid-edge.png");}
                foreach(float zoom in new[]{4f,24f})
                {
                    controller.SetColonyZoom(zoom);
                    var camera=Camera.main;
                    var start=camera.pixelRect.center+new Vector2(18,9);
                    var terrain=GameObject.Find("Durchgehendes Relief").GetComponent<MeshCollider>();
                    Require(terrain.Raycast(camera.ScreenPointToRay(start),out var hit,300),"Grab touches real terrain at zoom "+zoom);
                    var initial=camera.transform.rotation;
                    Require(controller.BeginSurfacePan(start),"Right button captures off-centre terrain");
                    float slip=0;
                    foreach(var offset in new[]{new Vector2(48,-23),new Vector2(-32,26),Vector2.zero})
                    {
                        controller.ContinueSpacePan(start+offset);
                        var pixel=(Vector2)camera.WorldToScreenPoint(hit.point);
                        slip=Mathf.Max(slip,Vector2.Distance(pixel,start+offset));
                    }
                    controller.EndSpacePan(start);
                    Require(slip<.65f && Quaternion.Angle(initial,camera.transform.rotation)<.08f,
                        "Grabbed landmark follows cursor and returns to origin at "+b.X+","+b.Y+" zoom "+zoom+" slip "+slip.ToString("F3")+" px");
                }
            }

            // A long diagonal stroke can leave the disc and come back in the same gesture.
            var cameraFar=Camera.main;
            var terrainFar=GameObject.Find("Durchgehendes Relief").GetComponent<MeshCollider>();
            var centre=cameraFar.pixelRect.center;
            var inner=centre+Vector2.right*(cameraFar.pixelHeight*.30f);
            var outer=centre+new Vector2(cameraFar.pixelHeight*.55f,20);
            Require(terrainFar.Raycast(cameraFar.ScreenPointToRay(inner),out var edge,300) &&
                !terrainFar.Raycast(cameraFar.ScreenPointToRay(outer),out _,300) && controller.BeginSurfacePan(inner),
                "Long grab begins near the limb and ends outside the disc");
            var pose=cameraFar.transform.rotation;
            controller.ContinueSpacePan(outer);
            Require(Quaternion.Angle(pose,cameraFar.transform.rotation)>20,"Crossing the silhouette continues rotating the globe");
            controller.ContinueSpacePan(inner);controller.EndSpacePan(inner);
            Require(Vector2.Distance(cameraFar.WorldToScreenPoint(edge.point),inner)<.65f,"Re-entering the disc restores the same visible landmark");

            foreach(int id in new[]{1,2,3,5,6,7})
            {
                var world=game.FindPlanet(id);
                controller.SetView(id);controller.ResetCameraView();controller.CloseContextPanel();
                var scenery=GameObject.Find("Landschaft · "+PlanetEnvironment.Name(world.Kind));
                if(PlanetEnvironment.Airborne(world))
                    Require(scenery==null && GameObject.Find("Wolkendecke unter den Stationen")!=null,"Gas platforms overlook an uninterrupted cloud layer");
                else
                {
                    var meshes=scenery.GetComponentsInChildren<MeshFilter>();
                    Require(meshes.Length>0 && meshes[0].sharedMesh.vertexCount>20 &&
                        meshes[0].GetComponent<Renderer>().sharedMaterial.shader.name=="PlanetOne/BiomeScenery",
                        "Visible scenery uses a baked spherical detail mesh on "+world.Kind);
                    // Put a sensor near the subject so the capture shows what a player can discover.
                    int target=-1;float best=float.MaxValue;
                    for(int i=0;i<world.Terrain.Length;i++)
                    {
                        bool coast=world.Kind==PlanetKind.Ocean;
                        int x=i%world.Width,y=i/world.Width;
                        if(x<4 || y<4 || x>world.Width-5 || y>world.Height-5)continue;
                        if(coast ? world.Terrain[i]!=0 || world.Terrain[i+1]!=4 : world.Terrain[i]!=1)continue;
                        float dist=(new Vector2(x,y)-new Vector2(world.Width*.53f,world.Height*.60f)).sqrMagnitude;
                        if(dist<best){best=dist;target=i;}
                    }
                    if(target>=0)
                    {
                        int x=target%world.Width,y=target/world.Width;
                        // Observe from nearby traversable land, as in a normal scouting trip.
                        int observer=-1;float score=float.MaxValue;
                        for(int i=0;i<world.Terrain.Length;i++)
                        {
                            int sx=i%world.Width,sy=i/world.Width;
                            if(world.Terrain[i]!=0 || BuildingAt(world,sx,sy)!=null)continue;
                            int steps=HexGrid.Steps(x,y,sx,sy);
                            if(steps>3)continue;
                            float cost=Mathf.Abs(3-steps)*10+Mathf.Abs(sy-y)+Mathf.Abs(sx-x-3);
                            if(cost<score){observer=i;score=cost;}
                        }
                        Require(observer>=0,"Scout can observe the terrain from passable land");
                        InvasionFixture.AddUnit(game,id,1,UnitKind.Engineer,observer%world.Width,observer/world.Width);
                        controller.SetView(id);controller.CloseContextPanel();
                        var c=HexGrid.ToWorld(x,y);
                        controller.SetSurfaceFocus(new Vector3((float)c.X,0,(float)c.Y));
                    }
                }
                controller.SetColonyZoom(world.Kind==PlanetKind.Ocean?8:4);
                if(PlanetEnvironment.Airborne(world))
                {
                    Vector2 start=Camera.main.pixelRect.center+new Vector2(26,12),end=start+new Vector2(55,37);
                    var clouds=GameObject.Find("Wolkendecke unter den Stationen").GetComponent<MeshCollider>();
                    Require(clouds.Raycast(Camera.main.ScreenPointToRay(start),out var contact,300) && controller.BeginSurfacePan(start),
                        "Grab lands on the visible clouds beneath the station");
                    controller.ContinueSpacePan(end);
                    Require(Vector2.Distance(Camera.main.WorldToScreenPoint(contact.point),end)<.65f,"Cloud landmark follows the hand");
                    controller.EndSpacePan(end);
                }
                yield return null;yield return Capture("surface-landscape-"+world.Kind+".png");
                Require(captureFailure==null,"Landscape captured on "+world.Kind);
            }
        }

        private Matrix4x4 CheckRigidFrame(Transform model)
        {
            var frame=model.GetComponent<ColonyModelAnchor>().Frame;
            var block=new MaterialPropertyBlock();
            var parts=model.GetComponentsInChildren<MeshRenderer>();
            bool shared=parts.Length>2;
            foreach(var part in parts)
            {
                part.GetPropertyBlock(block);
                shared&=block.GetFloat("_ColonyRigid")==1 && block.GetMatrix("_ColonyModelFrame")==frame;
            }
            Vector3 x=frame.MultiplyVector(Vector3.right),y=frame.MultiplyVector(Vector3.up),z=frame.MultiplyVector(Vector3.forward);
            Require(shared && Mathf.Abs(x.magnitude-1)<.0001f && Mathf.Abs(y.magnitude-1)<.0001f && Mathf.Abs(z.magnitude-1)<.0001f &&
                Vector3.Dot(Vector3.Cross(x,y),z)>.9999f && Mathf.Abs(Vector3.Dot(x,z))<.0001f,
                "All visible parts retain common scale, handedness and rectangular footprint for "+model.name);
            return frame;
        }
    }
}
