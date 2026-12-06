using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private Mesh hexMesh;

        public GridCell SurfaceCellAtScreen(Vector2 point)
        {
            return GlobePick(point);
        }

        internal Vector2 FieldScreenPoint(GlobeDirection at)
        {
            var n=new Vector3((float)at.X,(float)at.Y,(float)at.Z);
            var ray=new Ray(n*(maximumSurfaceRadius+8),-n);
            return SurfaceHit(ray,out var hit)?(Vector2)SurfacePixel(hit.point):new Vector2(-1,-1);
        }

        public Vector2 SurfaceScreenPoint(double x,double y)
        {return SurfacePixel(TerrainPoint(SurfacePosition(x,0,y)));}

        public bool IsSurfacePointVisible(double x,double y,float height=0)
        {
            if(reliefCollider==null)return false;
            var at=SurfacePosition(x,height,y);var point=height==0?TerrainPoint(at):ProjectSurface(at);
            var screen=SurfacePixel(point);
            if(screen.z<=0 || !sceneCamera.pixelRect.Contains(screen))return false;
            var ray=sceneCamera.ScreenPointToRay(screen);
            if(!SurfaceHit(ray,out var hit))return height>0;
            float depth=Vector3.Dot(point-ray.origin,ray.direction);
            return height==0?Mathf.Abs(hit.distance-depth)<.00015f:hit.distance+.001f>=depth;
        }

        public float SurfaceElevation(double x,double y){return SurfacePosition(x,0,y).y;}

        // Batch smoke tests render the real scene without a window or desktop input.
        // IMGUI is not part of Camera.Render; this is deliberately a world-render proof.
        public void CaptureWorld(string path)
        {
            var target = RenderTexture.GetTemporary(1440, 900, 24);
            var previous=RenderTexture.active;
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                RenderWorldTo(target);
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();
                System.IO.File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Destroy(pixels);
            }
        }

        private void RenderWorldTo(RenderTexture target,float aspect=0)
        {
            var previous=RenderTexture.active;
            void Render(Camera camera)
            {
                var oldTarget=camera.targetTexture;var oldRect=camera.rect;float oldAspect=camera.aspect;
                try
                {
                    camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);
                    camera.aspect=aspect>0?aspect:target.width/(float)target.height;
                    camera.Render();
                }
                finally
                {
                    camera.targetTexture=oldTarget;camera.rect=oldRect;
                    camera.ResetAspect();
                    if(!Mathf.Approximately(camera.aspect,oldAspect))camera.aspect=oldAspect;
                }
            }
            try
            {
                if(spaceBackdropCamera!=null)Render(spaceBackdropCamera);
                Render(sceneCamera);
            }
            finally{RenderTexture.active=previous;}
        }

        private Vector3 SurfacePosition(double x, float height, double y)
        {
            var point = HexGrid.ToWorld(x, y);
            return new Vector3((float)point.X, height+ReliefHeight((float)point.X,(float)point.Y), (float)point.Y);
        }

        private Vector3 BuildingPosition(BuildingState building,float height)
        {
            var p=SurfaceSite.Position(building.X,building.Y,building.Site);
            return new Vector3((float)p.X,height+ReliefHeight((float)p.X,(float)p.Y),(float)p.Y);
        }

        private static Vector3 HexCorner(int corner, float scale)
        {
            float angle = (30 + corner * 60) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (float)HexGrid.Radius * scale;
        }

        private Transform MakeHex(string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            if (hexMesh == null)
            {
                hexMesh = new Mesh { name = "Wabenprisma" };
                var vertices = new Vector3[14];
                vertices[0] = Vector3.up * 0.5f; vertices[7] = Vector3.down * 0.5f;
                for (int i = 0; i < 6; i++)
                { vertices[i + 1] = HexCorner(i, 1) + vertices[0]; vertices[i + 8] = HexCorner(i, 1) + vertices[7]; }
                var triangles = new int[72]; int index = 0;
                for (int i = 0; i < 6; i++)
                {
                    int a = i + 1, b = (i + 1) % 6 + 1;
                    foreach (int v in new[] { 0,b,a, 7,a+7,b+7, a,b,b+7, a,b+7,a+7 }) triangles[index++] = v;
                }
                hexMesh.vertices = vertices; hexMesh.triangles = triangles; hexMesh.RecalculateNormals(); hexMesh.RecalculateBounds();
            }
            var item = new GameObject(name);
            item.transform.SetParent(parent, false); item.transform.localPosition = position; item.transform.localScale = scale;
            item.AddComponent<MeshFilter>().sharedMesh = hexMesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = ArtMaterial(name,color,false);
            return item.transform;
        }

        private Transform MakeHexOutline(string name, Transform parent, Color color, float width)
        {
            var line = MakeLine(name, parent, color, width, true); line.positionCount = 6;
            for (int i = 0; i < 6; i++) line.SetPosition(i, HexCorner(i, 0.96f));
            return line.transform;
        }
    }
}
