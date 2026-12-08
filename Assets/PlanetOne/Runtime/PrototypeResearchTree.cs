using System;
using UnityEngine;
using PlanetOne.Core;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private static readonly ResearchBranch[] TreeRows={ResearchBranch.Logistics,ResearchBranch.Fleet,
            ResearchBranch.Industry,ResearchBranch.Ground,ResearchBranch.Fortifications};
        private static readonly Color[] TreeColors={new Color32(120,200,223,255),new Color32(168,159,224,255),
            new Color32(225,176,107,255),new Color32(131,190,162,255),new Color32(218,154,132,255)};
        private static readonly string[] TreeColumns={"Grundlagen","Erschließung","Verarbeitung","Spezialisierung","Entdeckung"};
        private static readonly Color TreeBackdrop=new Color32(14,28,37,255),TreeCard=new Color32(23,39,50,255),
            TreeOutline=new Color32(68,91,105,255),TreeDone=new Color32(121,207,177,255);
        private readonly Rect[] researchCards=new Rect[Definitions.Technologies.Length];
        private readonly int[] researchColumns=new int[Definitions.Technologies.Length];
        private Texture2D researchSymbols;
        private GUIStyle researchText;
        private float researchWidth=1480;
        private float researchZoom=1,researchScroll,researchPressX,researchPressScroll;
        private bool researchFit=true,researchDragged;
        internal Rect ResearchViewport {get;private set;}
        internal Technology ResearchSelection => (Technology)selectedTechnology;
        internal bool ResearchTreeOpen => hasSession && panelOpen && showingSpacePanel && spacePanelTab==1;

        private void CloseResearchTree()
        {
            CloseContextPanel();
            commandDismissFrame=Time.frameCount;
        }

        private void DrawResearchTree(float width,float height)
        {
            // Use the ordinary HUD for resources, pause and game speed. The graph owns world input.
            DrawPresentationTop(width);
            float margin=20,top=TopHeight+12;
            Rect window=new Rect(margin,top,width-2*margin,height-top-16);
            DrawPanel(window);
            Rect header=new Rect(window.x+16,top+9,window.width-32,76);
            var research=simulation.State.Factions.Find(f=>f.Id==PlayerFactionId).Research;
            bool spectral=research.IsRevealed(Technology.SpectralAnalysis);
            researchWidth=spectral?1809:1480;
            if(!research.IsRevealed((Technology)selectedTechnology))selectedTechnology=(int)Technology.Transport;
            var lab=ResearchLaboratory(research);
            if(researchSymbols==null)
            {
                researchSymbols=Resources.Load<Texture2D>("ResearchSymbols");
                foreach(var tech in Definitions.Technologies)researchColumns[(int)tech.Id]=ResearchDepth(tech);
            }
            float symbol=46;
            ResearchIcon(new Rect(header.x,header.y+10,symbol,symbol),-1,Cyan);
            GUI.Label(new Rect(header.x+58,header.y,header.width-530,42),"Forschungsbaum",titleStyle);
            string site=lab==null?"Labor erforderlich":"Labor · "+simulation.FindPlanet(lab.PlanetId).Name;
            GUI.Label(new Rect(header.x+58,header.y+42,header.width-430,30),site+"     ·     "+research.Completed.Count+" von "+(Definitions.Technologies.Length-(spectral?0:1))+" erforscht",smallStyle);
            Rect graph=new Rect(window.x+8,header.yMax+31,window.width-16,0);
            float footerHeight=Mathf.Max(158,FontUnitSize(16)*8+28);
            graph.height=window.yMax-footerHeight-24-graph.y;
            float controls=header.xMax-294;
            float unit=researchFit?graph.width/researchWidth:researchZoom;
            if(Button(new Rect(controls,header.y+8,38,38),"−",false))SetResearchZoom(unit/1.2f);
            if(Button(new Rect(controls+42,header.y+8,38,38),"+",false))SetResearchZoom(unit*1.2f);
            if(Button(new Rect(controls+86,header.y+8,156,38),"Alles einpassen",researchFit))FitResearchTree();
            if(HudButton(new Rect(header.xMax-42,header.y+8,40,38),"",HudIcon.Close,false,"Forschungsbaum schließen"))
            {CloseResearchTree();return;}
            TreeText(new Rect(header.x,header.yMax,header.width*.21f,30),"←  Voraussetzungen",smallStyle.fontSize,Cyan);
            TreeText(new Rect(header.x+header.width*.21f,header.yMax,header.width*.35f,30),"→  Aufbauende Technologien",smallStyle.fontSize,Amber);
            GUI.Label(new Rect(header.xMax-333,header.yMax,333,30),"Mausrad oder Ziehen zum Verschieben",smallStyle);
            float span=researchWidth*unit;
            ResearchViewport=graph;
            researchScroll=Mathf.Clamp(researchScroll,0,Mathf.Max(0,span-graph.width));
            LayoutResearchCards(unit,graph.height,research);
            if(GUI.enabled)HandleResearchPointer(Event.current,graph);
            GUI.BeginGroup(graph);
            if(Event.current.type==EventType.Repaint)PaintResearchGraph(unit,graph.height,research);
            GUI.EndGroup();
            if(span>graph.width+.5f)
                researchScroll=GUI.HorizontalScrollbar(new Rect(graph.x,graph.yMax+2,graph.width,18),researchScroll,graph.width,0,span);
            DrawResearchDetails(new Rect(header.x,window.yMax-footerHeight,header.width,footerHeight-8),research,lab);
        }

        private static int ResearchDepth(TechnologyDefinition d)
        {
            int depth=0;
            foreach(var p in d.Prerequisites)depth=Math.Max(depth,1+ResearchDepth(Definitions.Technologies[(int)p]));
            return depth;
        }
        internal void FitResearchTree(){researchFit=true;researchScroll=0;}
        internal void SetResearchZoom(float value)
        {researchFit=false;researchZoom=Mathf.Clamp(value,.65f,2.4f);}

        private void LayoutResearchCards(float scale,float height,ResearchState research)
        {
            float rowHeight=(height-40)/5;
            float cardHeight=Mathf.Clamp(rowHeight-13,40,Mathf.Min(88,65*scale+8));
            foreach(var d in Definitions.Technologies)
            {
                int id=(int)d.Id,row=Array.IndexOf(TreeRows,d.Branch);
                if(!research.IsRevealed(d.Id)){researchCards[id]=Rect.zero;continue;}
                researchCards[id]=new Rect((162+researchColumns[id]*329)*scale,
                    36+(row+.5f)*rowHeight-cardHeight/2,288*scale,cardHeight);
            }
        }
        private void HandleResearchPointer(Event e,Rect viewport)
        {
            int control=GUIUtility.GetControlID("PlanetOne.ResearchGraph".GetHashCode(),FocusType.Passive);
            bool inside=viewport.Contains(e.mousePosition);
            switch(e.GetTypeForControl(control))
            {
                case EventType.ScrollWheel:
                    if(!inside)return;
                    float wheel=Mathf.Abs(e.delta.x)>Mathf.Abs(e.delta.y)?e.delta.x:e.delta.y;
                    ScrollResearchTo(researchScroll+wheel*30);e.Use();break;
                case EventType.MouseDown:
                    if(!inside || e.button!=0)return;
                    GUIUtility.hotControl=control;BeginResearchDrag(e.mousePosition.x);e.Use();break;
                case EventType.MouseDrag:
                    if(GUIUtility.hotControl!=control)return;
                    DragResearchTo(e.mousePosition.x);
                    e.Use();break;
                case EventType.MouseUp:
                    if(GUIUtility.hotControl!=control || e.button!=0)return;
                    GUIUtility.hotControl=0;
                    EndResearchDrag(e.mousePosition);
                    e.Use();break;
            }
        }
        internal void BeginResearchDrag(float x){researchPressX=x;researchPressScroll=researchScroll;researchDragged=false;}
        internal void DragResearchTo(float x)
        {
            float delta=x-researchPressX;
            if(Mathf.Abs(delta)>4)researchDragged=true;
            if(researchDragged)ScrollResearchTo(researchPressScroll-delta);
        }
        internal void ScrollResearchTo(float x)
        {researchScroll=researchFit?0:Mathf.Clamp(x,0,Mathf.Max(0,researchWidth*researchZoom-ResearchViewport.width));}
        internal void EndResearchDrag(Vector2 position)
        {
            if(researchDragged || !ResearchViewport.Contains(position))return;
            Vector2 point=position-ResearchViewport.position+Vector2.right*researchScroll;
            foreach(var d in Definitions.Technologies)
                if(researchCards[(int)d.Id].Contains(point)){SelectResearch(d.Id);return;}
        }
        internal Rect VisibleResearchCard(Technology id)
        {Rect r=researchCards[(int)id];r.x-=researchScroll;return r;}

        private void PaintResearchGraph(float scale,float height,ResearchState research)
        {
            float total=researchWidth*scale;
            Fill(new Rect(-researchScroll,0,total,height),TreeBackdrop);
            int caption=Mathf.RoundToInt(Mathf.Min(FontUnitSize(15)*scale,20));
            for(int i=0;i<(research.IsRevealed(Technology.SpectralAnalysis)?5:4);i++)
                TreeText(new Rect((162+329*i)*scale-researchScroll,0,280*scale,30),TreeColumns[i].ToUpperInvariant(),caption,Muted,true);
            float step=(height-40)/5;
            for(int row=0;row<TreeRows.Length;row++)
            {
                float y=36+row*step;
                Fill(new Rect(-researchScroll+14,y,total-28,1),new Color(.14f,.22f,.26f));
                Fill(new Rect(16*scale-researchScroll,y+step*.5f-9,3,18),TreeColors[row]);
                TreeText(new Rect(27*scale-researchScroll,y,129*scale,step),Definitions.ResearchBranchNames[(int)TreeRows[row]],caption,Ink,true);
            }
            for(int pass=0;pass<2;pass++)
                foreach(var d in Definitions.Technologies)
                    for(int i=0;i<d.Prerequisites.Length;i++)
                    {
                        if(!research.IsRevealed(d.Id))continue;
                        var from=d.Prerequisites[i];
                        bool outgoing=selectedTechnology==(int)from,incoming=selectedTechnology==(int)d.Id;
                        if((outgoing || incoming)!=(pass==1))continue;
                        DrawResearchLink(from,d,i,incoming?Cyan:outgoing?Amber:TreeOutline,pass==1?2.5f:1.6f,scale);
                    }
            foreach(var d in Definitions.Technologies)
            {
                if(!research.IsRevealed(d.Id))continue;
                Rect r=VisibleResearchCard(d.Id);var tint=TreeColors[Array.IndexOf(TreeRows,d.Branch)];
                bool selected=selectedTechnology==(int)d.Id,active=research.Active==(int)d.Id,done=research.Completed.Contains(d.Id);
                bool locked=!done && simulation.ResearchError(PlayerFactionId,d.Id)!=null;
                TreeBox(r,selected?Cyan:TreeOutline,selected?new Color32(23,49,56,255):TreeCard,selected?2:1);
                float icon=Mathf.Min(38*scale,r.height-12),ix=r.x+9*scale;
                Rect ir=new Rect(ix,r.center.y-icon/2,icon,icon);
                TreeBox(ir,tint,TreeBackdrop,1);ResearchIcon(new Rect(ir.x+4,ir.y+4,icon-8,icon-8),(int)d.Id,tint);
                float tx=ir.xMax+9*scale,tw=r.xMax-tx-5;
                int font=Mathf.RoundToInt(Mathf.Min(FontUnitSize(17)*scale,r.height*.37f));
                TreeText(new Rect(tx,r.y+2,tw,r.height*.55f),d.Name,font,Ink,true,true);
                string state=done?"Erforscht":active?(research.Paid?"In Arbeit":"Wartet auf Material"):locked?"Gesperrt":"Verfügbar";
                TreeText(new Rect(tx,r.y+r.height*.54f,tw,r.height*.42f),state,Mathf.Min(font,caption),done?TreeDone:locked?Muted:active?Cyan:Amber);
                if(active)Fill(new Rect(r.x+3,r.yMax-4,(r.width-6)*Mathf.Clamp01((float)(research.Progress/d.Seconds)),2),research.Paid?Cyan:Amber);
            }
        }
        private void DrawResearchLink(Technology from,TechnologyDefinition to,int port,Color color,float weight,float scale)
        {
            Rect a=VisibleResearchCard(from),b=VisibleResearchCard(to.Id);
            if(to.Prerequisites.Length==2 && VisibleResearchCard(to.Prerequisites[0]).center.y>VisibleResearchCard(to.Prerequisites[1]).center.y)port=1-port;
            float ay=a.center.y,by=b.center.y+(port-(to.Prerequisites.Length-1)*.5f)*Mathf.Min(19,b.height*.32f);
            float turn=b.x-(10+Mathf.Abs(Array.IndexOf(TreeRows,to.Branch)-Array.IndexOf(TreeRows,Definitions.Technologies[(int)from].Branch))*5)*scale;
            if(researchColumns[(int)to.Id]-researchColumns[(int)from]>1)turn-=12*scale;
            float radius=Mathf.Min(7*scale,Mathf.Abs(ay-by)/2,(b.x-turn-6)*.8f);
            float direction=Mathf.Sign(by-ay);
            Fill(new Rect(a.xMax,ay-weight/2,turn-radius-a.xMax,weight),color);
            Vector2 start=new Vector2(turn-radius,ay),end=new Vector2(turn,ay+direction*radius);
            ResearchBend(start,new Vector2(turn,ay),end,color,weight);
            Fill(new Rect(turn-weight/2,Mathf.Min(ay,by)+radius,weight,Mathf.Max(0,Mathf.Abs(ay-by)-2*radius)),color);
            ResearchBend(new Vector2(turn,by-direction*radius),new Vector2(turn,by),new Vector2(turn+radius,by),color,weight);
            Fill(new Rect(turn+radius,by-weight/2,b.x-turn-radius-2,weight),color);
            for(int i=0;i<6;i++)Fill(new Rect(b.x-7+i,by-(6-i)*.65f,1.15f,(6-i)*1.3f),color);
        }
        private void ResearchBend(Vector2 start,Vector2 corner,Vector2 end,Color color,float width)
        {
            if(start==end)return;
            for(int i=0;i<=8;i++)
            {
                float t=i/8f;
                var p=Vector2.Lerp(Vector2.Lerp(start,corner,t),Vector2.Lerp(corner,end,t),t);
                Fill(new Rect(p.x-width/2,p.y-width/2,width,width),color);
            }
        }
        private static void TreeBox(Rect r,Color edge,Color face,float border)
        {
            GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,edge,0,6);
            GUI.DrawTexture(new Rect(r.x+border,r.y+border,r.width-2*border,r.height-2*border),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,face,0,5);
        }
        private void ResearchIcon(Rect rect,int index,Color tint)
        {
            if(researchSymbols==null)return;
            Color old=GUI.color;GUI.color=tint;
            if(index==(int)Technology.SpectralAnalysis)GUI.DrawTexture(rect,HudSymbol(HudIcon.Spectrum));
            else GUI.DrawTextureWithTexCoords(rect,researchSymbols,new Rect((index<0?10:index)/16f,0,1/16f,1));
            GUI.color=old;
        }
        private void TreeText(Rect rect,string text,int font,Color tint,bool bold=false,bool fit=false)
        {
            if(researchText==null)researchText=new GUIStyle(GUIStyle.none){alignment=TextAnchor.MiddleLeft,wordWrap=true};
            researchText.fontSize=Mathf.Max(10,font);researchText.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            researchText.normal.textColor=tint;
            var content=new GUIContent(text);
            if(fit)while(researchText.fontSize>10 && researchText.CalcSize(content).x>rect.width)researchText.fontSize--;
            GUI.Label(rect,content,researchText);
        }
        private void DrawResearchDetails(Rect area,ResearchState r,BuildingState lab)
        {
            var d=Definitions.Technologies[selectedTechnology];
            bool active=r.Active==selectedTechnology,done=r.Completed.Contains(d.Id);
            Fill(new Rect(area.x,area.y,area.width,1),TreeOutline);
            float gap=18,x=area.x+4,y=area.y+10,unit=area.width/100;
            float first=30*unit,second=22*unit,third=28*unit;
            ResearchIcon(new Rect(x,y+3,38,38),selectedTechnology,TreeColors[Array.IndexOf(TreeRows,d.Branch)]);
            GUI.Label(new Rect(x+46,y,first-50,60),d.Name,headingStyle);
            GUI.Label(new Rect(x,y+59,first-gap,area.height-70),d.Benefit,bodyStyle);
            x+=first;GUI.Label(new Rect(x,y,second-gap,34),"Voraussetzungen",smallStyle);
            float lineY=y+32;
            if(d.Prerequisites.Length==0)GUI.Label(new Rect(x,lineY,second-gap,50),"Grundtechnologie",bodyStyle);
            foreach(var p in d.Prerequisites)
            {
                bool known=r.Completed.Contains(p);
                string line=(known?"Erforscht · ":"Fehlt · ")+Definitions.Technologies[(int)p].Name;
                float h=bodyStyle.CalcHeight(new GUIContent(line),second-gap)+3;
                TreeText(new Rect(x,lineY,second-gap,h),line,bodyStyle.fontSize,known?TreeDone:Amber);
                lineY+=h;
            }
            x+=second;GUI.Label(new Rect(x,y,third-gap,34),"Versuchsmaterial · "+d.Seconds+" s",smallStyle);
            string costs=GoodsText(d.Cost);float costHeight=bodyStyle.CalcHeight(new GUIContent(costs),third-gap)+4;
            GUI.Label(new Rect(x,y+32,third-gap,costHeight),costs,bodyStyle);
            if(!done && lab!=null)
            {
                var shortage=new int[Definitions.ResourceCount];
                for(int i=0;i<shortage.Length;i++)shortage[i]=Math.Max(0,d.Cost[i]-lab.Inventory[i]+lab.ReservedOutgoing[i]);
                string supply=active && r.Paid?"Proben verbraucht":Array.Exists(shortage,v=>v>0)?"Fehlt im Labor: "+GoodsText(shortage):"Proben im Labor vorhanden";
                GUI.Label(new Rect(x,y+32+costHeight,third-gap,area.height-costHeight-48),supply,smallStyle);
            }
            x+=third;float remaining=area.xMax-x;
            bool canOrder=lab!=null && simulation.ResearchError(PlayerFactionId,d.Id)==null && (r.Active<0 || active && lab.Id!=r.LaboratoryId);
            string caption=done?"Erforscht":lab==null?"Labor erforderlich":active && lab.Id==r.LaboratoryId?"In Auftrag":
                active?"Hier fortsetzen":simulation.ResearchError(PlayerFactionId,d.Id)!=null?"Vorarbeiten fehlen":r.Active>=0?"Labor belegt":"Forschung beauftragen";
            bool enabled=GUI.enabled;GUI.enabled=enabled && canOrder;
            if(Button(new Rect(x,y+6,remaining,UiRowHeight(48)),caption,canOrder))SubmitResearch(lab);
            GUI.enabled=enabled;
            if(r.Active>=0)
            {
                var project=Definitions.Technologies[r.Active];
                string progress=project.Name+" · "+Mathf.FloorToInt((float)(100*r.Progress/project.Seconds))+" %";
                if(!r.Paid || (r.Status??"").StartsWith("Forschung pausiert"))progress+="\n"+r.Status;
                GUI.Label(new Rect(x,y+60,remaining,area.height-76),progress,smallStyle);
            }
        }
        internal bool SubmitResearch(BuildingState lab)
        {return RequestSpaceOrder(CommandKind.StartResearch,target:lab.Id,planet:lab.PlanetId,value:selectedTechnology);}
    }
}
