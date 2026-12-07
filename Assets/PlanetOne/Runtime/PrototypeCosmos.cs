using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private Texture2D celestialAtlas;
        private Transform nebulaView;
        private readonly Dictionary<int,Material> celestialMaterials=new Dictionary<int,Material>();
        private Material atmosphereMaterial,coronaMaterial;
        private int selectedPlanetId=1;
        private float lastPlanetClick;
        private int lastClickedPlanet;
        public int SelectedPlanetId {get{return selectedPlanetId;}}
        public const float OrbitLinePixels=1.25f;
        private static readonly Color OrbitColor=new Color(.13f,.27f,.36f);
        private Material knownOrbitMaterial,unknownOrbitMaterial;
        private float lastOrbitWidth=-1;
        private void UpdateOrbitLineWidths()
        {
            if(sceneCamera==null || sceneCamera.pixelHeight<=0 || openPlanetId!=0 && !renderingFlightSystem)return;
            float width=OrbitLinePixels*2*sceneCamera.orthographicSize/sceneCamera.pixelHeight;
            if(width==lastOrbitWidth)return;
            lastOrbitWidth=width;
            foreach(var orbit in orbitViews.Values)
            {
                if(orbit==null)continue;
                orbit.widthMultiplier=width;
                orbit.textureScale=new Vector2(1/(12*width),1);
            }
        }
        public float OrbitScreenWidth(int planetId)
        {
            return orbitViews.TryGetValue(planetId,out var orbit) && orbit!=null
                ? orbit.widthMultiplier*sceneCamera.pixelHeight/(2*sceneCamera.orthographicSize):0;
        }
        internal Transform CelestialView(int id){return planetViews[id];}
        public bool SelectPlanet(int id)
        {
            if(simulation.FindPlanet(id)==null || !simulation.IsPlanetKnown(PlayerFactionId,id))return false;
            if(focusedPlanetId!=0 && focusedPlanetId!=id)CancelPlanetFocus();
            CloseCommandMenu();selectedAsteroidId=0;selectedPlanetId=id;selectedShips.Clear();contextOpen=true;panelOpen=false;
            showingSpacePanel=false;showingDiplomacy=false;presentationSection=0;return true;
        }
        public bool OpenSelectedPlanet(){if(!SelectPlanet(selectedPlanetId))return false;return BeginViewFlight(selectedPlanetId);}
        private static int SurfaceMapId(PlanetState p)
        {
            if(p.SolarCatalogueId!=0)return p.SolarCatalogueId;
            switch(p.Kind)
            {
                case PlanetKind.Cratered:return 199;
                case PlanetKind.Hothouse:return 299;
                case PlanetKind.ColdDesert:return 499;
                case PlanetKind.Volcanic:return 501;
                case PlanetKind.FracturedIce:return 502;
                case PlanetKind.HazyMoon:return 606;
                case PlanetKind.IceGiant:return 799;
                default:return 0;
            }
        }

        private Transform CreateCelestial(PlanetState p,Transform parent,Vector3 position,float diameter)
        {
            if(celestialAtlas==null)celestialAtlas=Resources.Load<Texture2D>("CelestialAtlas");
            Material material;
            if(!celestialMaterials.TryGetValue(p.Id,out material))
            {
                material=new Material(Resources.Load<Shader>("CelestialSurface"));material.SetTexture("_MainTex",celestialAtlas);
                celestialMaterials[p.Id]=material;
            }
            material.SetFloat("_WeatherSeed",p.Kind==PlanetKind.Temperate?1+((uint)(simulation.State.Seed^p.Id)%997)*.031f:0);
            bool legacy=p.Kind==PlanetKind.Rocky || p.Kind==PlanetKind.GasGiant;
            material.SetTexture("_MainTex",legacy?celestialAtlas:Resources.Load<Texture2D>("PlanetBiomeAtlas"));
            material.SetFloat("_Row",p.Kind==PlanetKind.Rocky?0:p.Kind==PlanetKind.GasGiant?1:p.Kind==PlanetKind.Desert?3:p.Kind==PlanetKind.Temperate?2:p.Kind==PlanetKind.Ocean?1:0);
            int map=SurfaceMapId(p);
            material.SetFloat("_WholeMap",map==0?0:1);
            if(map!=0)
            {
                material.SetTexture("_MainTex",Resources.Load<Texture2D>("Sol/"+map));
                material.SetFloat("_Row",PlanetEnvironment.HasAtmosphere(p.Kind)?1:0);
            }
            var body=MakePrimitive(PrimitiveType.Sphere,"Himmelskörper",parent,position,Vector3.one*diameter,Color.white);
            body.GetComponent<Renderer>().sharedMaterial=material;
            var rings=AddPlanetRings(p,body);
            var bounds=RingBoundsKm(p.SolarCatalogueId);
            material.SetVector("_Rings",rings==null?Vector4.zero:new Vector4(bounds.x,bounds.y,p.SolarCatalogueId,(float)p.Solar.RadiusKm));
            if(rings!=null)material.SetTexture("_RingMap",ringMaterials[p.SolarCatalogueId].mainTexture);
            if(PlanetEnvironment.HasAtmosphere(p.Kind))
            {
                if(atmosphereMaterial==null){atmosphereMaterial=new Material(Resources.Load<Shader>("AtmosphereGlow"));atmosphereMaterial.color=new Color(0.08f,0.35f,0.7f,0.65f);}
                var shell=MakePrimitive(PrimitiveType.Sphere,"Atmosphäre",body,Vector3.zero,Vector3.one*1.055f,Color.white);var renderer=shell.GetComponent<Renderer>();renderer.sharedMaterial=atmosphereMaterial;
                if(p.Solar!=null){var sky=new MaterialPropertyBlock();sky.SetColor("_Color",SolarAirColor(p));renderer.SetPropertyBlock(sky);}
            }
            return body;
        }
        private static Color SolarAirColor(PlanetState p)
        {
            if(p.Kind==PlanetKind.Hothouse || p.Kind==PlanetKind.HazyMoon)return new Color(.90f,.61f,.26f,.75f);
            if(p.Kind==PlanetKind.ColdDesert)return new Color(.74f,.43f,.28f,.42f);
            if(p.Kind==PlanetKind.IceGiant)return new Color(.25f,.68f,.84f,.72f);
            return p.Kind==PlanetKind.GasGiant?new Color(.83f,.62f,.42f,.66f):new Color(.23f,.58f,.91f,.74f);
        }

        private readonly Dictionary<int,Mesh> ringMeshes=new Dictionary<int,Mesh>();
        private readonly Dictionary<int,Material> ringMaterials=new Dictionary<int,Material>();

        private static Vector2 RingBoundsKm(int catalogueId)
        {
            switch(catalogueId)
            {
                case 599:return new Vector2(100000,226000);
                case 699:return new Vector2(67900,136800);
                case 799:return new Vector2(37800,51700);
                case 899:return new Vector2(40900,63100);
                default:return Vector2.zero;
            }
        }

        private Transform AddPlanetRings(PlanetState planet,Transform parent)
        {
            int id=planet.SolarCatalogueId;
            var bounds=RingBoundsKm(id);
            if(bounds.y==0)return null;
            float inner=bounds.x,outer=bounds.y;
            if(!ringMeshes.TryGetValue(id,out var mesh))
            {
                const int segments=256;
                var vertices=new Vector3[(segments+1)*2];var uv=new Vector2[vertices.Length];var indices=new int[segments*6];
                float diameter=(float)(2*PlanetEnvironment.RadiusEarths(planet)*OrbitalMotion.EarthRadiusKm);
                for(int s=0;s<=segments;s++)
                {
                    float angle=2*Mathf.PI*s/segments;var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    int v=s*2;
                    vertices[v]=radial*(inner/diameter);vertices[v+1]=radial*(outer/diameter);
                    uv[v]=new Vector2(0,.5f);uv[v+1]=new Vector2(1,.5f);
                    if(s==segments)break;
                    int t=s*6;indices[t]=v;indices[t+1]=v+2;indices[t+2]=v+1;
                    indices[t+3]=v+1;indices[t+4]=v+2;indices[t+5]=v+3;
                }
                mesh=new Mesh{name=planet.Name+"ringe",vertices=vertices,uv=uv,triangles=indices};
                mesh.RecalculateBounds();ringMeshes.Add(id,mesh);
                var material=new Material(Resources.Load<Shader>("SaturnRing"));
                material.SetFloat("_PlanetId",id);
                material.SetVector("_BandKm",new Vector4(inner,outer,0,0));
                if(id==699)material.mainTexture=Resources.Load<Texture2D>("Sol/SaturnRing");
                ringMaterials.Add(id,material);
            }
            var ring=new GameObject(mesh.name);ring.layer=parent.gameObject.layer;ring.transform.SetParent(parent,false);
            ring.AddComponent<MeshFilter>().sharedMesh=mesh;
            ring.AddComponent<MeshRenderer>().sharedMaterial=ringMaterials[id];
            return ring.transform;
        }

        private void CreateStarCorona(Transform star)
        {
            if(coronaMaterial==null){coronaMaterial=new Material(Resources.Load<Shader>("AtmosphereGlow"));coronaMaterial.color=new Color(1,0.36f,0.035f,0.8f);coronaMaterial.SetFloat("_Star",1);}
            var glow=MakePrimitive(PrimitiveType.Sphere,"Korona",star,Vector3.zero,Vector3.one*1.9f,Color.white);glow.GetComponent<Renderer>().sharedMaterial=coronaMaterial;
        }
        private float PlanetScreenRadius(int id)
        {return planetViews[id].localScale.x*0.5f*sceneCamera.pixelHeight/(sceneCamera.orthographicSize*2);}
        private void DrawPlanetNameplates(float scale)
        {
            foreach(var p in simulation.State.Planets)
            {
                if(!simulation.IsPlanetKnown(PlayerFactionId,p.Id))continue;
                var screen=sceneCamera.WorldToScreenPoint(planetViews[p.Id].position);
                if(!sceneCamera.pixelRect.Contains(screen))continue;
                if(p.Solar!=null && p.ParentId>0 && p.Id!=selectedPlanetId)
                {
                    var host=sceneCamera.WorldToScreenPoint(planetViews[p.ParentId].position);
                    if(Vector2.Distance(screen,host)<40*scale)continue;
                }
                float radius=PlanetScreenRadius(p.Id)/scale,x=screen.x/scale,y=(Screen.height-screen.y)/scale;
                if(p.Id==selectedPlanetId && selectedShips.Count==0)DrawTargetBrackets(new Rect(x-radius-7,y-radius-7,radius*2+14,radius*2+14),Cyan);
                string name=p.Name.ToUpperInvariant();float labelWidth=centerStyle.CalcSize(new GUIContent(" "+name+" ")).x;
                var label=new Rect(x-labelWidth/2,y+radius+9,labelWidth,22);Fill(label,new Color(0.015f,0.035f,0.05f,0.9f));
                GUI.Label(label,name,centerStyle);
            }
        }
        private void DrawTargetBrackets(Rect r,Color color)
        {
            float arm=Mathf.Min(14,r.width*0.22f);
            foreach(float x in new[]{r.x,r.xMax})foreach(float y in new[]{r.y,r.yMax})
            {Fill(new Rect(x==r.x?x:x-arm,y,arm,2),color);Fill(new Rect(x,y==r.y?y:y-arm,2,arm),color);}
        }
    }
}
