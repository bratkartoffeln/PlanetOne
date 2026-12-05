using System;

namespace PlanetOne.Core
{
    // Natural Earth 1:110m public-domain land polygons, rasterized at 2 degrees per sample.
    internal static class EarthCoasts
    {
        private const int Width=180, Height=90;
        private static readonly byte[] mask=Convert.FromBase64String(
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAP//7//wAAAA"+
            "AAAAAAAAAAAAAAAAAAB//////8AA/wDwAAHgAAAAAAAAAAAGfb9////wAB/AAAAAA+AAAAAAAAAAD/v/4f///4AAYAAA8ADf4AGAAAAAAAHm"+
            "D/wAf//wAAAAAGAAf/gAHYAAAAAAH+v/8AP//gAAAAAcDf///+H4AAgH+AU//3/wP//gAAD8AOHf//////wBg/////79n4H/8AAAP/mP////"+
            "//////8///////B+H/gmAA//////////////M////////4H8A+AB+/////////////Af/////4/4B4AAAP7/////////////A//////gHkBw"+
            "AAAP7///////////PwADgH///gP+AAAAEN5/////////8EYAAHgB///8H+AAAAOCz/////////4B8AAQAB////v/gAAAfD//////////0B4A"+
            "AAABf///v/wAAAfv///////////AgAAAAAf/////QAAAH///////////9AAAAAAAH////88AAAH///////////+AAAAAAAH/////IAAAB///"+
            "/H//////7AAAAAAAD////8AAAAB//7+P//////zgAAAAAAH////gAAAAfjvzOH/////+nAAAAAAAH////AAAAAfCf//H/////+GAAAAAAAD/"+
            "//+AAAAAfA7f/H////+sEAAAAAAAB///8AAAAAe/Tf/n/////mMAAAAAAAB///8AAAAAP+AD///////F4AAAAAAAAf//wAAAAAf/zB//////"+
            "/jgAAAAAAAAf//gAAAAAf//////////gAAAAAAAAAP/AwAAAAB/////f/////gAAAAAAAAAF+A8AAAAD///+///////AAAAAAAAAAG+AIAAA"+
            "AD///+/8H///+gAAAAAAAAAC+B4AAAAH////f/D///8gAAAAABAAAAeOOAAAAH////f+B/z+gAAAAAAAAAAAP8P4AAAH////v+A/B+ggAAAA"+
            "AAAAAAD+AAAAAH////n4A+B/BgAAAAAAAAAAAfAAAAAH/////gAcA/AgAAAAAAAAAAADAAAAAH////+QAcAfgoAAAAAAAAAAABD/AAAD////"+
            "/wAMAXB4AAAAAAAAAAAA//AAAB/////gAOASCYAAAAAAAAAAAAH/gAAA/////gAGAYCYAAAAAAAAAAAAH/8AAAaP///AAABsGAAAAAAAAAAA"+
            "AAP/8AAAAD//+AAAA8+EAAAAAAAAAAAAf/+AAAAD//8AAAAc/0AAAAAAAAAAAAf//wAAAD//4AAAAM9xoAAAAAAAAAAAf//+AAAB//wAAAAG"+
            "du/GAAAAAAAAAAf///AAAB//gAAAAHBQPtAAAAAAAAAAP///gAAA//wAAAAB4AHwgAAAAAAAAAP///AAAA//wAAAAADYCYYAAAAAAAAAH//+"+
            "AAAA//wAAAAAABzAAAAAAAAAAAH//+AAAA//xgAAAAAHzAAAAAAAAAAAD//+AAAB//zgAAAAAP7gBAAAAAAAAAA//8AAAB//ngAAAAAf/gAC"+
            "AAAAAAAAA//8AAAA//DgAAAAB//wAAAAAAAAAAA//8AAAA//HAAAAAH//4CAAAAAAAAAA//wAAAAf/HAAAAAP//4AAAAAAAAAAA//AAAAAf+"+
            "CAAAAAP//8AAAAAAAAAAA//AAAAAf8AAAAAAH//+AAAAAAAAAAA/+AAAAAP8AAAAAAH//+AAAAAAAAAAA/8AAAAAH4AAAAAAH//8AAAAAAAA"+
            "AAA/8AAAAAHwAAAAAAHwf8AAAAAAAAAAB/gAAAAAAAAAAAAACAP4AIAAAAAAAAB/gAAAAAAAAAAAAAAAH4AGAAAAAAAAB+AAAAAAAAAAAAAA"+
            "AAAAAOAAAAAAAAD6AAAAAAAAAAAAAAAAAwAcAAAAAAAAD4AAAAAAAAAAAAAAAAAQA4AAAAAAAAD4AAAAAAAAAAAAAAAAAABgAAAAAAAAD4AA"+
            "AAAAAAAAAAAAAAAAAAAAAAAAAADwAAAAAAAAAACAAAAAAAAAAAAAAAAADxgAAAAAAAAAAAAAAAAAAAAAAAAAAABwAAAAAAAAAAAAAAAAAAAA"+
            "AAAAAAAAA4AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"+
            "AAAAAAAAAAAAAAAAAAAAAAgAAAAAAAAAAAAAAAAAAAAAAAAAAAAGAAAAAAAAAMAAAEIAQAAAAAAAAAAAAMAAAAAAAAD/8D/////gAAAAAAAA"+
            "AAA+AAAAAEsH//+///////wAAAAAAAPAD+AAAA//////9////////wAAAAPgP///AAAH///////////////gAAD//////8AAAf//////////"+
            "////8AAD//////+AAgf///////////////8AAM//////8BDw////////////////8AAB///////9D/////////////////4AAAf/////////"+
            "/////////////////g//////////////////////////////////////////////////////////////////////////////////////////");

        private static int Land(int x,int y)
        {
            int index=Math.Max(0,Math.Min(Height-1,y))*Width+(x+Width)%Width;
            return (mask[index/8]>>(7-index%8))&1;
        }

        private const double MeridianDegrees=45;

        public static GlobeDirection DirectionAt(double longitude,double latitude)
        {
            double lon=(longitude+MeridianDegrees)*Math.PI/180,lat=latitude*Math.PI/180;
            return new GlobeDirection(Math.Cos(lat)*Math.Sin(lon),Math.Sin(lat),-Math.Cos(lat)*Math.Cos(lon));
        }

        public static double Coverage(GlobeDirection n)
        {
            double x=(Math.Atan2(n.X,-n.Z)/(2*Math.PI)+.5-MeridianDegrees/360)*Width-.5;
            double y=(.5-Math.Asin(Math.Max(-1,Math.Min(1,n.Y)))/Math.PI)*Height-.5;
            int ix=(int)Math.Floor(x),iy=(int)Math.Floor(y);
            double u=x-ix,v=y-iy;
            return (Land(ix,iy)*(1-u)+Land(ix+1,iy)*u)*(1-v)+(Land(ix,iy+1)*(1-u)+Land(ix+1,iy+1)*u)*v;
        }
    }
}
