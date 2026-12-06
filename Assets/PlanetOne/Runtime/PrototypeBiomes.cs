using PlanetOne.Core;
using UnityEngine;
namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        public void StartPlanetEnvironmentFixture()
        {
            OpenWorldFixture(PlanetEnvironmentFixture.Create());
        }
        public void StartSolarTestMap()
        {
            OpenWorldFixture(GameSimulation.CreateSolarTestMap(251126));
        }
        private void OpenWorldFixture(GameSimulation fixture)
        {
            if(!simulation.State.SpaceTestFixture && !simulation.State.MilitaryTestFixture && !simulation.State.InvasionTestFixture)priorSession=simulation;
            simulation=fixture;foodRates.Clear();controlGroups.Clear();shipGroups.Clear();
            showingSpacePanel=false;showingMilitary=false;BuildSpace();SetView(0);Notify(simulation.State.LastMessage);
        }
        private readonly System.Collections.Generic.Dictionary<int,Material> biomeMaterials=new System.Collections.Generic.Dictionary<int,Material>();
        private bool AtmosphereSurface {get {var p=simulation.FindPlanet(openPlanetId);return p!=null && PlanetEnvironment.Airborne(p);}}
        private Material BiomeMaterial(PlanetState p)
        {
            PlanetKind kind=p.Kind;int key=p.Solar==null?(int)kind:p.SolarCatalogueId;
            Material material;if(biomeMaterials.TryGetValue(key,out material))return material;
            material=new Material(Resources.Load<Shader>("BiomeTerrain"));
            material.SetTexture("_MainTex",Resources.Load<Texture2D>("BiomeSurfaceAtlas"));
            material.SetTexture("_RockTex",Resources.Load<Texture2D>("SurfaceAtlas"));
            material.SetFloat("_Biome",(float)kind);
            int mapId=SurfaceMapId(p);
            if(mapId!=0)
            {
                string map=mapId==299?"VenusGround":mapId==606?"TitanGround":mapId.ToString();
                material.SetTexture("_WorldMap",Resources.Load<Texture2D>("Sol/"+map));
                material.SetFloat("_Solar",1);
            }
            biomeMaterials[key]=material;return material;
        }
        private Color BiomeRadarColor(PlanetKind kind,float height,float slope)
        {
            Color color=kind==PlanetKind.Ice?new Color(.65f,.8f,.9f):kind==PlanetKind.Desert?new Color(.65f,.4f,.17f):kind==PlanetKind.GasGiant?new Color(.64f,.52f,.36f):new Color(.16f,.35f,.18f);
            switch(kind)
            {
                case PlanetKind.Hothouse: case PlanetKind.HazyMoon: color=new Color(.58f,.40f,.20f);break;
                case PlanetKind.Volcanic: color=new Color(.69f,.54f,.26f);break;
                case PlanetKind.Cratered: color=new Color(.47f,.45f,.42f);break;
                case PlanetKind.ColdDesert: color=new Color(.67f,.33f,.19f);break;
                case PlanetKind.FracturedIce: color=new Color(.70f,.74f,.72f);break;
                case PlanetKind.IceGiant: color=new Color(.25f,.57f,.74f);break;
            }
            if(Waterways.WetWorld(kind) && height<=0)color=new Color(.025f,.19f,.35f);
            return color*Mathf.Clamp(.65f+height*.12f+slope,.4f,1.3f);
        }
        private void BuildFloatingPlatform(Transform root)
        {
            var deck=Part(root,"Schwebendes Fundament",new Vector3(0,-.07f,0),new Vector3(1.12f,.10f,1.12f),Steel,PrimitiveType.Cylinder);
            for(int i=0;i<4;i++) {
                float a=(45+i*90)*Mathf.Deg2Rad;var offset=new Vector3(Mathf.Sin(a)*.45f,-.27f,Mathf.Cos(a)*.45f);
                Part(root,"Stabilisator",offset,new Vector3(.22f,.25f,.22f),Hull,PrimitiveType.Cylinder);
                Part(root,"Antrieb",offset-Vector3.up*.16f,new Vector3(.14f,.13f,.14f),Cyan,PrimitiveType.Sphere);
            }
        }
        private void BuildAirVehicle(Transform root,UnitKind kind,Color color,bool courier)
        {
            HullPart(root,new Vector3(0,.18f,0),new Vector3(.43f,.20f,.64f),Hull);
            ArmourPanel(root,courier?"Frachtcontainer":"Geschützte Flugkapsel",new Vector3(0,.32f,0),new Vector3(.29f,.22f,.40f),courier?Industrial:color);
            HullPart(root,new Vector3(0,.265f,.23f),new Vector3(.22f,.12f,.24f),Canopy);
            for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2) {
                var at=new Vector3(side*.34f,.15f,end*.23f);
                Rod(root,"Ausleger",new Vector3(0,.18f,end*.16f),at,.055f,Steel);
                Part(root,"Schwebetriebwerk",at,new Vector3(.24f,.06f,.24f),Steel,PrimitiveType.Cylinder);
                  Part(root,"Düsenkragen",at+Vector3.up*.057f,new Vector3(.19f,.019f,.19f),Hull,PrimitiveType.Cylinder);
                Part(root,"Antrieb",at-Vector3.up*.08f,new Vector3(.15f,.10f,.15f),Cyan,PrimitiveType.Sphere);
            }
            if(!courier && kind==UnitKind.MobileWorkshop)WorkshopBody(root,color);
            else if(!courier && kind==UnitKind.Engineer)Rod(root,"Werkzeugarm",new Vector3(0,.35f,.1f),new Vector3(0,.36f,.58f),.045f,Steel);
            else if(!courier)
            {
                var turret=new GameObject("Turret").transform;turret.SetParent(root,false);turret.localPosition=new Vector3(0,.39f,.05f);
                HullPart(turret,Vector3.zero,new Vector3(.24f,.12f,.22f),color);
                Rod(turret,"Geschütz",new Vector3(0,.02f,.05f),new Vector3(0,.03f,.53f),.045f,Steel);
                var muzzle=new GameObject("MuzzlePosition").transform;muzzle.SetParent(turret,false);muzzle.localPosition=new Vector3(0,.03f,.53f);
            }
        }
    }
    public sealed class OwnedBiomeMaterial:MonoBehaviour
    {
        public Material Material;
        private void OnDestroy(){if(Material!=null)Destroy(Material);}
    }
}
