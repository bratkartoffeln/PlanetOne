using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const float BridgeClearance=.48f;

        private void BuildSurveyBoat(Transform root,Color faction)
        {
            for(int side=-1;side<=1;side+=2)
            {
                var hull=Part(root,"Schwimmer",new Vector3(side*.16f,.035f,.015f),
                    new Vector3(.14f,.13f,.84f),Hull,PrimitiveType.Sphere);
                ArmourPanel(root,"Scheuerleiste",hull.localPosition+Vector3.up*.034f,new Vector3(.13f,.035f,.54f),faction);
            }
            ArmourPanel(root,"Arbeitsdeck",Vector3.up*.095f,new Vector3(.38f,.06f,.55f),Steel);
            ArmourPanel(root,"Steuerhaus",new Vector3(0,.175f,.055f),new Vector3(.22f,.12f,.25f),Canopy);
            ArmourPanel(root,"Kajütdach",new Vector3(0,.245f,.055f),new Vector3(.25f,.025f,.28f),faction);
            Rod(root,"Peilantenne",new Vector3(0,.12f,-.15f),new Vector3(0,.30f,-.15f),.018f,Trim);
            Part(root,"Backbordlicht",new Vector3(-.175f,.13f,.1f),Vector3.one*.034f,Color.red,PrimitiveType.Sphere);
            Part(root,"Steuerbordlicht",new Vector3(.175f,.13f,.1f),Vector3.one*.034f,Color.green,PrimitiveType.Sphere);
        }

        private void BuildCoastalYard(Transform root)
        {
            ArmourPanel(root,"Kai",new Vector3(0,.035f,-.12f),new Vector3(.95f,.10f,.72f),Steel);
            ColonyHall(root,new Vector3(-.12f,.21f,-.20f),new Vector3(.54f,.30f,.38f),Hull);
            for(int side=-1;side<=1;side+=2)
            {
                ArmourPanel(root,"Anlegesteg",new Vector3(side*.32f,.035f,.40f),new Vector3(.14f,.10f,.72f),Trim);
                Rod(root,"Dalben",new Vector3(side*.32f,-.18f,.66f),new Vector3(side*.32f,.13f,.66f),.06f,Steel);
            }
            Rod(root,"Werftkran",new Vector3(.32f,.08f,-.19f),new Vector3(.32f,.66f,-.19f),.085f,Industrial);
            Rod(root,"Ausleger",new Vector3(.32f,.63f,-.19f),new Vector3(.12f,.63f,.41f),.065f,Industrial);
            Rod(root,"Lasthaken",new Vector3(.12f,.63f,.41f),new Vector3(.12f,.38f,.41f),.018f,Steel);
        }

        private void BuildRiverBridge(Transform root)
        {
            ArmourPanel(root,"Brückendeck",Vector3.up*(BridgeClearance-.04f),new Vector3(.49f,.08f,.85f),Steel);
            for(int side=-1;side<=1;side+=2)
            {
                for(int end=-1;end<=1;end+=2)
                {
                    var support=new Vector3(side*.25f,0,end*.40f);
                    Rod(root,"Brückenpfeiler",support-Vector3.up*.25f,support+Vector3.up*.54f,.065f,Trim);
                }
                Rod(root,"Geländer",new Vector3(side*.25f,.57f,-.42f),new Vector3(side*.25f,.57f,.42f),.028f,Industrial);
                var a=new Vector3(0,BridgeClearance-.04f,side*.42f);
                var b=new Vector3(0,.025f,side*.91f);
                var ramp=ArmourPanel(root,side<0?"Uferauffahrt A":"Uferauffahrt B",(a+b)*.5f,new Vector3(.49f,.07f,(b-a).magnitude),Steel);
                ramp.localRotation=Quaternion.LookRotation(b-a);
            }
        }

        private void FitBridgeBanks(Transform root,int x,int y,SurfaceSite site)
        {
            int axis=Waterways.BridgeAxis(surfacePlanet,x,y,site);
            if(axis<0)return;
            var frame=ColonyModelFrame(root.position,Quaternion.identity,false,false);
            var center=new GridCell(x,y);
            Vector3 Bank(int direction)
            {
                var cell=PlanetGrid.Neighbor(surfacePlanet,x,y,direction);
                var at=PlanetGrid.EdgePosition(surfacePlanet.Width,surfacePlanet.Height,center,cell,.92);
                return frame.inverse.MultiplyPoint3x4(TerrainPoint(new Vector3((float)at.X,0,(float)at.Y)));
            }
            int facing=(Waterways.BridgeAxis(surfacePlanet,x,y)-(int)((site?.Yaw??0)/60)+6)%6;
            Vector3 positive=Bank(facing),negative=Bank((facing+3)%6);
            root.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(positive-negative,Vector3.up));
            for(int side=-1;side<=1;side+=2)
            {
                var ramp=root.Find(side<0?"Uferauffahrt A":"Uferauffahrt B");
                var start=new Vector3(0,BridgeClearance-.04f,side*.42f);
                var end=root.InverseTransformPoint(side<0?negative:positive);
                end.y-=.016f;
                ramp.localPosition=(start+end)*.5f;ramp.localRotation=Quaternion.LookRotation(end-start);
                ramp.localScale=new Vector3(.49f,.07f,(end-start).magnitude);
            }
        }

        private void LiftToBridgeDeck(Transform view)
        {
            var p=surfacePlanet;
            foreach(var bridge in p.Buildings)
            {
                if(!Waterways.OpenBridge(bridge))continue;
                var origin=HexGrid.ToWorld(bridge.X,bridge.Y);
                var pos=PlanetGrid.SurfaceImage(p.Width,p.Height,origin,new SimPoint(view.position.x,view.position.z),out _);
                float dx=(float)(pos.X-origin.X),dz=(float)(pos.Y-origin.Y);
                if(dx*dx+dz*dz>1)continue;
                if(!buildingViews.TryGetValue(bridge.Id,out var root))continue;
                var frame=root.GetComponent<ColonyModelAnchor>().Frame;
                var chart=view.position;
                var foot=TerrainPoint(chart);
                var chartFoot=frame.inverse.MultiplyPoint3x4(foot);
                var up=frame.inverse.MultiplyVector(foot.normalized);
                foreach(Transform section in root)
                {
                    if(section.name!="Brückendeck" && section.name!="Uferauffahrt A" && section.name!="Uferauffahrt B")continue;
                    var local=section.InverseTransformPoint(chartFoot);
                    var rise=section.worldToLocalMatrix.MultiplyVector(up);
                    if(rise.y<=.0001f)continue;
                    float lift=(.5f-local.y)/rise.y;
                    var contact=local+rise*lift;
                    if(Mathf.Abs(contact.x)>.52f || Mathf.Abs(contact.z)>.51f)continue;
                    chart.y=Mathf.Max(chart.y,ReliefHeight(chart.x,chart.z)+lift);
                    view.position=chart;
                    return;
                }
                return;
            }
        }
    }
}
