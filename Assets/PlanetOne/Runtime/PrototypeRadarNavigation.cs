using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private Rect radarOuterRect,radarMapRect;
        private float radarExtent;
        private bool radarDragging;
        private Vector2 radarDragStart;
        private Vector3 radarFocusStart;
        internal Rect RadarMapRect {get{return radarMapRect;}}
        internal Vector2[] RadarViewport {get;private set;}
        private Vector2 WorldOnRadar(Vector3 world)
        {
            if(openPlanetId==0)return radarMapRect.center+new Vector2(world.x,-world.z)/(radarExtent*SpaceDistanceScale)*new Vector2(radarMapRect.width,radarMapRect.height)*.42f;
            var p=simulation.FindPlanet(openPlanetId);
            return new Vector2(radarMapRect.x+world.x/p.Width*radarMapRect.width,radarMapRect.yMax-world.z/(p.Height*(float)PlanetOne.Core.HexGrid.RowHeight)*radarMapRect.height);
        }
        private Vector3 RadarDelta(Vector2 delta)
        {
            if(openPlanetId==0)return new Vector3(delta.x/radarMapRect.width,0,-delta.y/radarMapRect.height)*(radarExtent*SpaceDistanceScale/.42f);
            var p=simulation.FindPlanet(openPlanetId);return new Vector3(delta.x/radarMapRect.width*p.Width,0,-delta.y/radarMapRect.height*p.Height*(float)PlanetOne.Core.HexGrid.RowHeight);
        }
        internal bool BeginRadarDrag(Vector2 guiPoint)
        {
            if(!radarMapRect.Contains(guiPoint)||settingsOpen||menuOpen||viewFlightActive)return false;
            radarDragging=true;radarDragStart=guiPoint;radarFocusStart=openPlanetId==0?spaceFocus:surfaceFocus;return true;
        }
        internal void ContinueRadarDrag(Vector2 guiPoint)
        {
            if(!radarDragging)return;var focus=radarFocusStart+RadarDelta(guiPoint-radarDragStart);
            if(openPlanetId==0)SetSpaceFocus(focus);else SetSurfaceFocus(focus);UpdateCamera();
        }
        internal void EndRadarDrag(){radarDragging=false;}
        private Matrix4x4 radarCamera;
        private Rect radarPixels,radarArea;
        private MeshCollider radarTerrain;
        private readonly Vector2[] globeOutline=new Vector2[32];
        private void UpdateGlobeRadar(Rect map)
        {
            var viewport=sceneCamera.pixelRect;
            var cameraMatrix=sceneCamera.projectionMatrix*sceneCamera.worldToCameraMatrix;
            RadarViewport=globeOutline;
            if(radarTerrain==reliefCollider && radarCamera==cameraMatrix && radarPixels==viewport && radarArea==map)return;
            radarTerrain=reliefCollider;radarCamera=cameraMatrix;radarPixels=viewport;radarArea=map;
            var center=viewport.center;
            for(int i=0;i<globeOutline.Length;i++)
            {
                float t=(i%8)*.25f-1;int side=i/8;
                var dir=side==0?new Vector2(t,-1):side==1?new Vector2(1,t):side==2?new Vector2(-t,1):new Vector2(-1,-t);
                dir=Vector2.Scale(dir,viewport.size*.5f);
                if(!SurfaceHit(sceneCamera.ScreenPointToRay(center+dir),out var hit))
                {
                    // When a screen edge looks into space, follow it to the limb.
                    if(!SurfaceHit(sceneCamera.ScreenPointToRay(center),out hit)){globeOutline[i]=WorldOnRadar(surfaceFocus);continue;}
                    float low=0,high=1;
                    for(int j=0;j<9;j++)
                    {
                        float mid=(low+high)*.5f;
                        if(SurfaceHit(sceneCamera.ScreenPointToRay(center+dir*mid),out var found)){low=mid;hit=found;}
                        else high=mid;
                    }
                }
                var coords=hit.textureCoord;
                globeOutline[i]=WorldOnRadar(new Vector3(coords.x,0,coords.y));
            }
        }
        private void DrawRadarViewport(Rect outer,Rect map,float extent)
        {
            radarOuterRect=outer;radarMapRect=map;radarExtent=extent;
            var e=Event.current;
            if(e.button==0&&e.type==EventType.MouseDown&&BeginRadarDrag(e.mousePosition))e.Use();
            if(radarDragging&&e.type==EventType.MouseDrag){ContinueRadarDrag(e.mousePosition);e.Use();}
            if(radarDragging&&e.button==0&&e.type==EventType.MouseUp){ContinueRadarDrag(e.mousePosition);EndRadarDrag();e.Use();}
            if(HasPlanetTerrain)
            {
                UpdateGlobeRadar(map);
                GUI.BeginGroup(map);
                for(int i=0;i<RadarViewport.Length;i++)
                {
                    Vector2 a=RadarViewport[i],b=RadarViewport[(i+1)%RadarViewport.Length];
                    if(Mathf.Abs(a.x-b.x)<map.width*.5f && Mathf.Abs(a.y-b.y)<map.height*.5f)
                        DrawMapLine(a-map.position,b-map.position,new Color(.85f,1,1,.9f),1.5f);
                }
                GUI.EndGroup();return;
            }
            var viewport=WorldViewport;var corners=new[]{new Vector2(viewport.xMin,viewport.yMin),new Vector2(viewport.xMax,viewport.yMin),new Vector2(viewport.xMax,viewport.yMax),new Vector2(viewport.xMin,viewport.yMax)};
            var plane=new Plane(Vector3.up,Vector3.zero);var points=new Vector2[4];
            for(int i=0;i<4;i++)
            {
                var ray=sceneCamera.ScreenPointToRay(corners[i]);float distance;
                points[i]=WorldOnRadar(plane.Raycast(ray,out distance)?ray.GetPoint(distance):(openPlanetId==0?spaceFocus:surfaceFocus));
            }
            RadarViewport=points;
            GUI.BeginGroup(map);
            for(int i=0;i<4;i++)DrawMapLine(points[i]-map.position,points[(i+1)%4]-map.position,new Color(.85f,1,1,.9f),1.5f);
            GUI.EndGroup();
        }
    }
}
