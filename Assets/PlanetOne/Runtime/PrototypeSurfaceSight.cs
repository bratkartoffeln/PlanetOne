using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const int FogSamples=4;
        private struct FogTap { public int A,B,C; public byte WeightA,WeightB; }
        private Texture2D surfaceSight;
        // Unknown = 0, surveyed = 1, live = 2.
        private byte[] surveyCells;
        private int[] sightSources;
        private bool[] liveCells;
        private Color32[] sightPixels;
        private FogTap[] fogTaps;
        private bool[] fogRegions;
        private readonly System.Collections.Generic.List<int> activeFogPixels=new System.Collections.Generic.List<int>();
        private bool sightDirty=true;
        private long sightTick=-1;
        private int sightFaction;
        private float nextSightUpdate;

        private static FogTap FogSample(PlanetState p,GeodesicGrid grid,float wx,float row)
        {
            var n=PlanetGeography.Direction(p,wx,row);
            int a=grid.Nearest(n),b=-1,c=-1;
            double da=n.SquaredDistance(grid.Center(a)),db=double.MaxValue,dc=double.MaxValue;
            for(int i=0;i<grid.Degree(a);i++)
            {
                int next=grid.Neighbor(a,i);double d=n.SquaredDistance(grid.Center(next));
                if(d<db){c=b;dc=db;b=next;db=d;}else if(d<dc){c=next;dc=d;}
            }
            double spacing=grid.Center(a).SquaredDistance(grid.Center(b));
            float Weight(double d)
            {
                float v=Mathf.Clamp01((.80f-Mathf.Sqrt((float)(d/spacing)))/.44f);
                return v*v*(3-2*v);
            }
            float wa=Weight(da),wb=Weight(db),wc=Weight(dc),scale=255/(wa+wb+wc);
            int first=Mathf.RoundToInt(wa*scale);
            return new FogTap{A=a,B=b,C=c,WeightA=(byte)first,WeightB=(byte)Mathf.Min(255-first,Mathf.RoundToInt(wb*scale))};
        }

        private System.Collections.IEnumerator PrepareSurfaceSight(PlanetState p)
        {
            fogRegions=null;activeFogPixels.Clear();
            int width=p.Width*FogSamples,height=p.Height*FogSamples;
            surfaceSight=new Texture2D(width,height,TextureFormat.RGBA32,false,true)
                {name="Sensornebel auf Waben",filterMode=FilterMode.Bilinear,wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp};
            sightPixels=new Color32[width*height];fogTaps=new FogTap[width*height];
            var grid=GeodesicGrid.For(p);
            surveyCells=new byte[grid.Count];sightSources=new int[grid.Count];liveCells=new bool[p.Width*p.Height];
            for(int i=0;i<grid.Count;i++)
            {
                var point=PlanetGeography.SurfacePoint(p,grid.Center(i));
                var cell=HexGrid.FromWorld(point.X,point.Y);
                sightSources[i]=Mathf.Clamp(cell.Y,0,p.Height-1)*p.Width+(cell.X+p.Width)%p.Width;
                if((i&255)==255){terrainPreparation=.08f*(i+1)/grid.Count;yield return null;}
            }
            for(int i=0;i<sightPixels.Length;i++)sightPixels[i]=new Color32(0,0,0,255);
            terrainPreparation=.25f;
            Shader.SetGlobalTexture("_ColonySight",surfaceSight);
            Shader.SetGlobalVector("_ColonySize",new Vector4(p.Width,p.Height,1f/p.Width,1f/p.Height));
            sightDirty=true;
        }

        private void RefreshSurfaceSight(PlanetState p)
        {
            if(!sightDirty && sightFaction==PlayerFactionId && (sightTick==simulation.State.Tick ||
                !simulation.State.Paused && Time.unscaledTime<nextSightUpdate))return;
            nextSightUpdate=Time.unscaledTime+.55f;
            bool changed=sightDirty || sightFaction!=PlayerFactionId;sightDirty=false;
            sightTick=simulation.State.Tick;sightFaction=PlayerFactionId;
            var survey=GameSimulation.SurveyFor(p,PlayerFactionId);
            simulation.ReadGroundVisibility(p,PlayerFactionId,liveCells);
            if(depositViews!=null)for(int i=0;i<depositViews.Length;i++)
                if(depositViews[i]!=null)depositViews[i].SetActive(liveCells[i] || survey!=null && survey.Contains(i));
            for(int id=0;id<surveyCells.Length;id++)
            {
                byte state=liveCells[sightSources[id]]?(byte)2:survey!=null && survey.Surveyed(id)?(byte)1:(byte)0;
                changed|=state!=surveyCells[id];surveyCells[id]=state;
            }
            if(!changed)return;
            var warm=PrepareFogRegions(p);
            while(warm.MoveNext()){}
            foreach(int i in activeFogPixels)
            {
                var t=fogTaps[i];
                int third=255-t.WeightA-t.WeightB;
                int live=(surveyCells[t.A]==2?t.WeightA:0)+(surveyCells[t.B]==2?t.WeightB:0)+(surveyCells[t.C]==2?third:0);
                int known=(surveyCells[t.A]>0?t.WeightA:0)+(surveyCells[t.B]>0?t.WeightB:0)+(surveyCells[t.C]>0?third:0);
                sightPixels[i]=new Color32((byte)live,(byte)known,0,(byte)(255-known+(known-live)/4));
            }
            surfaceSight.SetPixels32(sightPixels);surfaceSight.Apply(false);
        }

        private System.Collections.IEnumerator PrepareFogRegions(PlanetState p)
        {
            var survey=GameSimulation.SurveyFor(p,PlayerFactionId);
            var grid=GeodesicGrid.For(p);
            // Only a narrow neighbourhood of a discovered cell can contribute
            // to the fog texture. Most of a large new globe is still unknown.
            if(fogRegions==null || fogRegions.Length!=liveCells.Length)fogRegions=new bool[liveCells.Length];
            int prepared=0;
            for(int i=0;i<liveCells.Length;i++)
            {
                if(!liveCells[i] && (survey==null || !survey.Contains(i)))continue;
                int x=i%p.Width,y=i/p.Width;
                for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)
                {
                    int cy=y+dy,cx=x+dx;
                    if(cy<0 || cy>=p.Height){cx=p.Width-1-cx;cy=Mathf.Clamp(cy,0,p.Height-1);}
                    cx=(cx+p.Width)%p.Width;
                    int region=cy*p.Width+cx;if(fogRegions[region])continue;
                    fogRegions[region]=true;
                    for(int sy=0;sy<FogSamples;sy++)for(int sx=0;sx<FogSamples;sx++)
                    {
                        int px=cx*FogSamples+sx,py=cy*FogSamples+sy;
                        int index=py*surfaceSight.width+px;
                        fogTaps[index]=FogSample(p,grid,(px+.5f)/FogSamples-.5f,(py+.5f)/FogSamples-.5f);
                        activeFogPixels.Add(index);
                    }
                    if(++prepared%16==0)yield return null;
                }
            }
        }

        private void ClearSurfaceSight()
        {
            if(surfaceSight!=null)Destroy(surfaceSight);
            fogRegions=null;activeFogPixels.Clear();
            surfaceSight=null;surveyCells=null;sightSources=null;liveCells=null;sightPixels=null;fogTaps=null;
        }
    }
}
