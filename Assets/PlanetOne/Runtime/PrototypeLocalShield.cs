using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private Material localShieldMaterial;
        private MaterialPropertyBlock shieldTint;

        private void UpdateLocalShield(PlanetState planet,BuildingState building,Transform generator,bool visible)
        {
            var dome=generator.Find("Schildkuppel");
            bool active=visible && building.Built && building.Operational && !building.Destroyed;
            if(!active)
            {
                if(dome!=null && dome.gameObject.activeSelf)dome.gameObject.SetActive(false);
                return;
            }
            if(dome==null)
            {
                var anchor=MarkerAnchor(SurfaceSite.Position(building.X,building.Y,building.Site));
                dome=new GameObject("Schildkuppel").transform;
                dome.SetParent(generator,false);
                dome.SetPositionAndRotation(anchor,Quaternion.identity);
                var mesh=BuildLocalShield(planet,anchor);
                dome.gameObject.AddComponent<OwnedSurfaceMesh>().Mesh=mesh;
                dome.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=dome.gameObject.AddComponent<MeshRenderer>();
                if(localShieldMaterial==null)localShieldMaterial=new Material(Resources.Load<Shader>("LocalShield"));
                renderer.sharedMaterial=localShieldMaterial;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }
            if(!dome.gameObject.activeSelf)dome.gameObject.SetActive(true);
            if(shieldTint==null)shieldTint=new MaterialPropertyBlock();
            shieldTint.SetColor("_Color",GameSimulation.BuildingOwner(planet,building)==PlayerFactionId?Cyan:Danger);
            dome.GetComponent<MeshRenderer>().SetPropertyBlock(shieldTint);
        }

        private Mesh BuildLocalShield(PlanetState planet,Vector3 anchor)
        {
            const int sectors=64,levels=12;
            float radius=anchor.magnitude,angle=(float)GameSimulation.ShieldAngle(planet);
            Vector3 normal=anchor.normalized;
            Vector3 east=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up).normalized;
            Vector3 north=Vector3.Cross(normal,east);
            var points=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<sectors;i++)
            {
                float azimuth=i*(2*Mathf.PI/sectors);
                var tangent=east*Mathf.Cos(azimuth)+north*Mathf.Sin(azimuth);
                Vector3 Direction(float arc)=>normal*Mathf.Cos(arc)+tangent*Mathf.Sin(arc);
                float GroundRadius(Vector3 dir)
                {
                    var ray=new Ray(dir*(maximumSurfaceRadius+8),-dir);
                    return SurfaceNavigationHit(ray,out var hit)?hit.point.magnitude:radius;
                }
                float rimRadius=GroundRadius(Direction(angle));
                void Vertex(Vector3 dir,float height,bool rim)
                {
                    points.Add(dir*height-anchor);
                    uv.Add(rim?Vector2.right:Vector2.zero);
                }
                // A narrow ground band and the canopy share exactly the same circumference.
                var inner=Direction(angle-Mathf.Min(.045f/radius,angle*.025f));
                Vertex(inner,GroundRadius(inner)+.045f,true);
                Vertex(Direction(angle),rimRadius+.045f,true);
                for(int j=0;j<levels;j++)
                {
                    float elevation=j*(Mathf.PI*.5f/levels),rise=Mathf.Sin(elevation);
                    var dir=Direction(angle*Mathf.Cos(elevation));
                    Vertex(dir,Mathf.Lerp(rimRadius,radius,rise)+.04f+radius*angle*.65f*rise,false);
                }
            }
            int peak=points.Count;
            points.Add(normal*(.04f+radius*angle*.65f));uv.Add(Vector2.zero);
            for(int i=0;i<sectors;i++)
            {
                int a=i*(levels+2),b=((i+1)%sectors)*(levels+2);
                for(int j=0;j<=levels;j++)
                {
                    if(j==1)continue; // Independent vertices keep the band crisp.
                    triangles.Add(a+j);triangles.Add(b+j);triangles.Add(a+j+1);
                    triangles.Add(a+j+1);triangles.Add(b+j);triangles.Add(b+j+1);
                }
                triangles.Add(a+levels+1);triangles.Add(b+levels+1);triangles.Add(peak);
            }
            var mesh=new Mesh{name="Lokaler Schild auf der Kugeloberfläche"};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }
    }
}
