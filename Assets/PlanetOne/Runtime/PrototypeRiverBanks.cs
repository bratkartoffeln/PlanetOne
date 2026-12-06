using System;
using System.Collections;
using System.Collections.Generic;
using PlanetOne.Core;
using UnityEngine;

namespace PlanetOne.Runtime
{
    public sealed partial class PrototypeController
    {
        private const int RiverDivisions=4;
        private const int RiverVertices=(RiverDivisions+1)*(RiverDivisions+2)/2;
        private int[] riverTriangles,riverVertexStart;

        private sealed class RiverMeshData
        {
            public Vector3[] Ground,Water;
            public Vector4[] Chart,WaterChart;
            public Vector2[] Woodland;
            public float[] Height;
            public int[] Owners,Indices;
        }

        private static int RiverVertex(int i,int j)=>i*(RiverDivisions+1)-i*(i-1)/2+j;

        private static void RiverTriangle(int start,float u,float v,out int a,out int b,out int c,out Vector3 weights)
        {
            float x=Mathf.Clamp01(u)*RiverDivisions,y=Mathf.Clamp01(v)*RiverDivisions;
            int i=Mathf.Min((int)x,RiverDivisions-1),j=Mathf.Min((int)y,RiverDivisions-1-i);
            x-=i;y-=j;
            a=start+RiverVertex(i,j);b=start+RiverVertex(i+1,j);c=start+RiverVertex(i,j+1);
            if(x+y<=1 || i+j==RiverDivisions-1)weights=new Vector3(1-x-y,x,y);
            else {a=start+RiverVertex(i+1,j+1);weights=new Vector3(x+y-1,1-y,1-x);}
        }

        // A compact kernel reconstructs a continuous channel from saved navigation samples.
        // Include dry banks and lake mouths, and sample their nearest chart images at cuts.
        private static List<Vector3> RiverSamples(PlanetState p,int cell)
        {
            var origin=HexGrid.ToWorld(cell%p.Width,cell/p.Width);
            var cells=new List<int>{cell};
            int first=0;
            for(int ring=0;ring<3;ring++)
            {
                int end=cells.Count;
                for(;first<end;first++)
                {
                    int here=cells[first];
                    for(int d=0;d<6;d++)
                    {
                        var n=PlanetGrid.Neighbor(p,here%p.Width,here/p.Width,d);
                        int next=n.Y*p.Width+n.X;
                        if(!cells.Contains(next))cells.Add(next);
                    }
                }
            }
            var samples=new List<Vector3>(cells.Count);
            foreach(int index in cells)
            {
                var point=PlanetGrid.SurfaceImage(p.Width,p.Height,origin,HexGrid.ToWorld(index%p.Width,index/p.Width),out _);
                int terrain=p.Terrain[index];
                samples.Add(new Vector3((float)point.X,(float)point.Y,terrain==Waterways.River?2:Waterways.IsWater(terrain)?1:0));
            }
            return samples;
        }

        private static float ChannelHeight(List<Vector3> samples,Vector4 chart,out float influence)
        {
            float sum=0,wet=0,nearest=4;
            foreach(var sample in samples)
            {
                float dx=chart.x-sample.x,dy=chart.y-sample.y,dist=dx*dx+dy*dy;
                if(sample.z==2)nearest=Mathf.Min(nearest,dist);
                float w=Mathf.Max(0,1-dist/2.56f);
                w=w*w*w;sum+=w;
                if(sample.z>0)wet+=w;
            }
            float channel=Mathf.Clamp((.41f-wet/Mathf.Max(.001f,sum))*4.2f,-1,.82f);
            influence=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,2.4f,nearest));
            return Mathf.Lerp(chart.z,channel,influence);
        }

        private IEnumerator RefineRiverBanks(PlanetState p,RiverMeshData data)
        {
            int cells=p.Width*p.Height,refined=0;
            var near=new bool[cells];
            for(int cell=0;cell<cells;cell++)
            {
                if(p.Terrain[cell]!=Waterways.River)continue;
                near[cell]=true;
                for(int d=0;d<6;d++)
                {
                    var n=PlanetGrid.Neighbor(p,cell%p.Width,cell/p.Width,d);
                    near[n.Y*p.Width+n.X]=true;
                    for(int k=0;k<6;k++)
                    {
                        var m=PlanetGrid.Neighbor(p,n.X,n.Y,k);
                        near[m.Y*p.Width+m.X]=true;
                    }
                }
            }
            foreach(bool include in near)if(include)refined++;
            int next=data.Ground.Length,total=next+refined*6*RiverVertices;
            Array.Resize(ref data.Ground,total);Array.Resize(ref data.Water,total);
            Array.Resize(ref data.Chart,total);Array.Resize(ref data.WaterChart,total);
            Array.Resize(ref data.Owners,total);Array.Resize(ref data.Height,total);
            if(data.Woodland!=null)Array.Resize(ref data.Woodland,total);
            int[] coarse=data.Indices;
            int triangleCount=cells*6+refined*6*(RiverDivisions*RiverDivisions-1);
            data.Indices=new int[triangleCount*3];riverTriangles=new int[triangleCount];riverVertexStart=new int[cells*6];
            var edges=new Dictionary<(int,int,int),int>();
            int at=0;
            for(int cell=0;cell<cells;cell++)
            {
                var samples=near[cell]?RiverSamples(p,cell):null;
                for(int face=cell*6;face<(cell+1)*6;face++)
                {
                    int a=coarse[3*face],b=coarse[3*face+1],c=coarse[3*face+2];
                    void Triangle(int x,int y,int z)
                    {
                        riverTriangles[at/3]=face;
                        data.Indices[at++]=x;data.Indices[at++]=y;data.Indices[at++]=z;
                    }
                    if(samples==null){riverVertexStart[face]=-1;Triangle(a,b,c);continue;}
                    int start=next;riverVertexStart[face]=start;
                    for(int i=0;i<=RiverDivisions;i++)for(int j=0;j<=RiverDivisions-i;j++,next++)
                    {
                        float u=i/(float)RiverDivisions,v=j/(float)RiverDivisions,w=1-u-v;
                        var chart=data.Chart[a]*w+data.Chart[b]*u+data.Chart[c]*v;
                        var water=data.Water[a]*w+data.Water[b]*u+data.Water[c]*v;
                        float h=ChannelHeight(samples,chart,out float river);
                        data.Ground[next]=data.Ground[a]*w+data.Ground[b]*u+data.Ground[c]*v+water.normalized*((h-chart.z)*ReliefScale);
                        data.Water[next]=water;data.Height[next]=h;chart.z=h;data.Chart[next]=chart;
                        data.WaterChart[next]=new Vector4(chart.x,chart.y,river,-h);
                        if(data.Woodland!=null)data.Woodland[next]=data.Woodland[a]*w+data.Woodland[b]*u+data.Woodland[c]*v;
                        int owner=next;
                        if(i==RiverDivisions || j==RiverDivisions || i+j==0)
                            owner=data.Owners[i==RiverDivisions?b:j==RiverDivisions?c:a];
                        else if(i==0 || j==0 || i+j==RiverDivisions)
                        {
                            int left=data.Owners[i+j==RiverDivisions?b:a],right=data.Owners[j==0?b:c],t=j==0?i:j;
                            var key=left<right?(left,right,t):(right,left,RiverDivisions-t);
                            if(!edges.TryGetValue(key,out owner)){owner=next;edges.Add(key,next);}
                        }
                        data.Owners[next]=owner;
                    }
                    for(int i=0;i<RiverDivisions;i++)for(int j=0;j<RiverDivisions-i;j++)
                    {
                        int x=start+RiverVertex(i,j),y=start+RiverVertex(i+1,j),z=start+RiverVertex(i,j+1);
                        Triangle(x,y,z);
                        if(i+j<RiverDivisions-1)Triangle(start+RiverVertex(i+1,j+1),z,y);
                    }
                }
                if(cell%64==63 || near[cell] && cell%4==0)yield return null;
            }
        }
    }
}
