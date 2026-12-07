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
                CheckDockApproaches(p,b,model);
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
                    Require(terrain.Raycast(camera.ScreenPointToRay(start),out var hit,Camera.main.farClipPlane),"Grab touches real terrain at zoom "+zoom);
                    var initial=camera.transform.rotation;
                    Require(controller.BeginSurfacePan(start),"Right button captures off-centre terrain");
                    float slip=0;
                    foreach(var offset in new[]{new Vector2(48,-23),new Vector2(-32,26),Vector2.zero})
                    {
                        controller.ContinueSpacePan(start+offset);
                        SettleGlobeGrab();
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
            Require(terrainFar.Raycast(cameraFar.ScreenPointToRay(inner),out var edge,Camera.main.farClipPlane) &&
                !terrainFar.Raycast(cameraFar.ScreenPointToRay(outer),out _,Camera.main.farClipPlane) && controller.BeginSurfacePan(inner),
                "Long grab begins near the limb and ends outside the disc");
            var pose=cameraFar.transform.rotation;
            controller.ContinueSpacePan(outer);SettleGlobeGrab();
            Require(Quaternion.Angle(pose,cameraFar.transform.rotation)>20,"Crossing the silhouette continues rotating the globe");
            controller.ContinueSpacePan(inner);SettleGlobeGrab();controller.EndSpacePan(inner);
            Require(Vector2.Distance(cameraFar.WorldToScreenPoint(edge.point),inner)<.65f,"Re-entering the disc restores the same visible landmark");

            foreach(int id in new[]{1,2,3,5,6,7})
            {
                var world=game.FindPlanet(id);
                controller.SetView(id);controller.ResetCameraView();controller.CloseContextPanel();
                CheckTerrainJoins(world,GameObject.Find("Durchgehendes Relief").GetComponent<MeshFilter>().sharedMesh,true);
                if(world.Kind==PlanetKind.Ocean || PlanetEnvironment.Airborne(world))
                {
                    var shell=GameObject.Find(world.Kind==PlanetKind.Ocean?"Ozean":"Wolkendecke unter den Stationen");
                    CheckTerrainJoins(world,shell.GetComponent<MeshFilter>().sharedMesh,false);
                }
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
                    Require(clouds.Raycast(Camera.main.ScreenPointToRay(start),out var contact,Camera.main.farClipPlane) && controller.BeginSurfacePan(start),
                        "Grab lands on the visible clouds beneath the station");
                    controller.ContinueSpacePan(end);SettleGlobeGrab();
                    Require(Vector2.Distance(Camera.main.WorldToScreenPoint(contact.point),end)<.65f,"Cloud landmark follows the hand");
                    controller.EndSpacePan(end);
                }
                yield return null;yield return Capture("surface-landscape-"+world.Kind+".png");
                Require(captureFailure==null,"Landscape captured on "+world.Kind);
            }
        }

        private void SettleGlobeGrab()
        {
            for(int i=0;i<45;i++)controller.AdvanceGlobeGrab(1f/60);
        }

        private void CheckTerrainJoins(PlanetState p,Mesh mesh,bool solid)
        {
            var points=mesh.vertices;var normals=mesh.normals;
            var attributes=new System.Collections.Generic.List<Vector4>();mesh.GetUVs(0,attributes);
            float maxGap=0,maxNormal=0,maxAttribute=0,low=float.MaxValue,high=float.MinValue;
            int edges=0;
            // Identify actual referenced edge samples by their atlas coordinates.
            // A river fan has more vertices than a dry fan and an ocean has no dry faces.
            var seen=new System.Collections.Generic.Dictionary<(int,int),int>();
            var used=new bool[points.Length];foreach(int index in mesh.triangles)used[index]=true;
            const int quarter=16,sixth=24;
            int period=quarter*p.Width;
            for(int i=0;i<points.Length;i++)
            {
                if(!used[i])continue;
                int x=Mathf.RoundToInt(attributes[i].x*quarter),row=Mathf.RoundToInt(attributes[i].y*sixth/(float)HexGrid.RowHeight);
                bool wrap=x<=quarter/2 || x>=period-quarter;
                int end=row<0?0:p.Height-1,offset=((x-8*(end&1))%16+16)%16;
                int rim=16-System.Math.Min(offset,16-offset);
                bool fold=row==-rim || row==sixth*(p.Height-1)+rim;
                if(!wrap && !fold)continue;
                x=(x%period+period)%period;
                if(fold)x=System.Math.Min(x,(quarter*(p.Width-1+(end&1))-x+period)%period);
                if(seen.TryGetValue((x,row),out int previous))
                {
                    if(Mathf.Abs(attributes[i].x-attributes[previous].x)<.1f)continue;
                    Compare(i,previous);edges++;
                    low=Mathf.Min(low,attributes[i].z);high=Mathf.Max(high,attributes[i].z);
                }
                else seen.Add((x,row),i);
            }
            Require((!solid || edges>p.Width) && maxGap<.00002f && maxNormal<.00002f && maxAttribute<.00002f,
                mesh.name+" on "+p.Name+": "+edges+" chart edge pairs, maximum position/normal/material gap "+
                maxGap.ToString("G3")+"/"+maxNormal.ToString("G3")+"/"+maxAttribute.ToString("G3"));
            if(solid && !PlanetEnvironment.Airborne(p))
                Require(high-low>.38f,"Geography crosses the joins at varying elevations on "+p.Name+" (range "+(high-low).ToString("F2")+")");
            void Compare(int i,int j)
            {
                maxGap=Mathf.Max(maxGap,Vector3.Distance(points[i],points[j]));
                maxNormal=Mathf.Max(maxNormal,Vector3.Distance(normals[i],normals[j]));
                maxAttribute=Mathf.Max(maxAttribute,Mathf.Abs(attributes[i].z-attributes[j].z),Mathf.Abs(attributes[i].w-attributes[j].w));
            }
        }

        private void CheckDockApproaches(PlanetState p,BuildingState building,Transform model)
        {
            var cell=new GridCell(building.X,building.Y);
            var trip=new ShipmentState(p){TargetId=building.Id,
                Phase=ShipmentPhase.Unloading};
            var rig=model.GetComponent<ColonyActivity>();
            var dock=rig.LoadingPoint;
            Vector3 Physical(Vector3 chart)=>controller.ProjectSurface(chart);
            Vector3 expected=Physical(new Vector3((float)dock.X,0,(float)dock.Y)).normalized;
            float worst=0;
            for(int d=0;d<6;d++)
            {
                var previous=PlanetGrid.Neighbor(p,cell.X,cell.Y,d);
                trip.Path.Clear();trip.Path.Add(previous);trip.Path.Add(cell);trip.DistanceTravelled=1;
                Vector3 arriving=Physical(controller.ShipmentRoadPosition(trip));
                var following=PlanetGrid.Neighbor(p,cell.X,cell.Y,(d+2)%6);
                trip.Path.Clear();trip.Path.Add(cell);trip.Path.Add(following);
                trip.Phase=ShipmentPhase.Returning;trip.DistanceTravelled=0;
                var leaving=Physical(controller.ShipmentRoadPosition(trip));
                Require((arriving-leaving).magnitude<.001f && (leaving.normalized-expected).magnitude<.0001f,
                    "Unloading and a different departure edge use the same physical bay");
                for(int sample=1;sample<=50;sample++)
                {
                    trip.DistanceTravelled=sample/50.0;
                    var next=Physical(controller.ShipmentRoadPosition(trip));
                    worst=Mathf.Max(worst,Vector3.Distance(leaving,next));leaving=next;
                }
                trip.Phase=ShipmentPhase.Unloading;
            }
            Require(worst<.20f,"Continuous movement out of all six sides of the warehouse at "+cell.X+","+cell.Y+" (max "+worst+")");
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
