using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const int FogSamples=8;
        private struct FogTap { public int A,B,C; public byte WeightA,WeightB; }
        private Texture2D surfaceSight;
        // Unknown = 0, surveyed = 1, live = 2.
        private byte[] surveyCells;
        private Color32[] sightPixels;
        private FogTap[] fogTaps;
        private bool sightDirty=true;
        private long sightTick=-1;
        private int sightFaction;
        private float nextSightUpdate;

        private static int SensorIndex(PlanetState p,int x,int y)
        {
            if(y<0 || y>=p.Height){x=p.Width-1-x;y=Mathf.Clamp(y,0,p.Height-1);}
            return y*p.Width+(x+p.Width)%p.Width;
        }

        private static float FogWeight(float x,float z)
        {
            // Overlapping discs on a triangular lattice round the exposed hex
            // corners. Neighbours in the same visibility state have no inner seam.
            float u=Mathf.Clamp01((.74f-Mathf.Sqrt(x*x+z*z))/.40f);
            return u*u*(3-2*u);
        }

        private static FogTap FogSample(PlanetState p,float wx,float row)
        {
            int y=Mathf.FloorToInt(row);float v=row-y;
            float shifted=wx-(y&1)*.5f;
            int x=Mathf.FloorToInt(shifted);float u=shifted-x;
            int upper=x+(y&1);
            int a=x,b=x+1,c=upper,ya=y,yb=y,yc=y+1;
            if(u<v*.5f){b=upper-1;yb=y+1;}
            else if(u>1-v*.5f){a=upper+1;ya=y+1;}
            float wa=FogWeight(wx-a-(ya&1)*.5f,(row-ya)*RowHeight);
            float wb=FogWeight(wx-b-(yb&1)*.5f,(row-yb)*RowHeight);
            float wc=FogWeight(wx-c-(yc&1)*.5f,(row-yc)*RowHeight);
            float inv=255/(wa+wb+wc);
            int first=Mathf.RoundToInt(wa*inv);
            return new FogTap{A=SensorIndex(p,a,ya),B=SensorIndex(p,b,yb),C=SensorIndex(p,c,yc),
                WeightA=(byte)first,WeightB=(byte)Mathf.Min(255-first,Mathf.RoundToInt(wb*inv))};
        }

        private System.Collections.IEnumerator PrepareSurfaceSight(PlanetState p)
        {
            int width=p.Width*FogSamples,height=p.Height*FogSamples;
            surfaceSight=new Texture2D(width,height,TextureFormat.RGBA32,false,true)
                {name="Sensornebel auf Waben",filterMode=FilterMode.Bilinear,wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp};
            sightPixels=new Color32[width*height];fogTaps=new FogTap[width*height];
            surveyCells=new byte[p.Width*p.Height];
            for(int y=0;y<height;y++)
            {
                for(int x=0;x<width;x++)
                    fogTaps[y*width+x]=FogSample(p,(x+.5f)/FogSamples-.5f,(y+.5f)/FogSamples-.5f);
                if((y&7)==7)yield return null;
            }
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
            for(int y=0;y<p.Height;y++)for(int x=0;x<p.Width;x++)
            {
                bool visible=simulation.IsCellVisible(p,PlayerFactionId,x,y);int i=y*p.Width+x;
                byte state=visible?(byte)2:survey!=null && survey.Contains(i)?(byte)1:(byte)0;
                changed|=state!=surveyCells[i];surveyCells[i]=state;
                if(depositViews!=null && depositViews[i]!=null)depositViews[i].SetActive(state!=0);
            }
            if(!changed)return;
            for(int i=0;i<fogTaps.Length;i++)
            {
                var t=fogTaps[i];
                int third=255-t.WeightA-t.WeightB;
                int live=(surveyCells[t.A]==2?t.WeightA:0)+(surveyCells[t.B]==2?t.WeightB:0)+(surveyCells[t.C]==2?third:0);
                int known=(surveyCells[t.A]>0?t.WeightA:0)+(surveyCells[t.B]>0?t.WeightB:0)+(surveyCells[t.C]>0?third:0);
                sightPixels[i]=new Color32((byte)live,(byte)known,0,(byte)(255-known+(known-live)/4));
            }
            surfaceSight.SetPixels32(sightPixels);surfaceSight.Apply(false);
        }

        private void ClearSurfaceSight()
        {
            if(surfaceSight!=null)Destroy(surfaceSight);
            surfaceSight=null;surveyCells=null;sightPixels=null;fogTaps=null;
        }
    }
}
