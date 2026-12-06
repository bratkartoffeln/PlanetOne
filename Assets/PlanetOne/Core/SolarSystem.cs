using System;
using System.Collections.Generic;

namespace PlanetOne.Core
{
    // Fixed campaign catalogue. Distances are physical; MapAxis only expands a moon's tactical orbit.
    public sealed class SolarBody
    {
        public readonly int Id, Parent, CatalogueId;
        public readonly string Name;
        public readonly PlanetKind Kind;
        public readonly double RadiusKm, GM, AxisKm, MapAxis, Eccentricity, Periapsis, MeanAnomaly, Tilt, SpinDays;
        public double SpinPeriodSeconds => SpinDays*86400/OrbitalMotion.ClockRate;
        public readonly bool RetrogradeOrbit;
        public readonly double OrbitInclination,AscendingNode;

        private SolarBody(int id,int parent,int catalogue,string name,PlanetKind kind,double radius,double gm,
            double axisKm,double mapAxis,double eccentricity,double periapsis,double anomaly,double tilt,double spinDays,bool retrograde,double inclination=0,double node=0)
        {
            Id=id; Parent=parent; CatalogueId=catalogue; Name=name; Kind=kind; RadiusKm=radius; GM=gm;
            AxisKm=axisKm; MapAxis=mapAxis; Eccentricity=eccentricity;
            Periapsis=periapsis*Math.PI/180; MeanAnomaly=anomaly*Math.PI/180; Tilt=tilt; SpinDays=spinDays;
            RetrogradeOrbit=retrograde;OrbitInclination=inclination;AscendingNode=node;
        }

        // JPL J2000 mean planetary elements; the campaign uses the existing coplanar orbit model.
        private static SolarBody Planet(int id,int code,string name,PlanetKind kind,double radius,double gm,
            double au,double e,double longitude,double peri,double tilt,double spin)
        {
            return new SolarBody(id,-1,code,name,kind,radius,gm,au*OrbitalMotion.AuKm,au*PlanetEnvironment.UnitsPerAu,
                e,peri,longitude-peri,tilt,spin,false);
        }

        private static SolarBody Moon(int id,int host,int code,string name,PlanetKind kind,double radius,double gm,
            double km,double chart,double e,double peri,double anomaly,double inclination,double node,bool retrograde=false)
        {
            return new SolarBody(id,host,code,name,kind,radius,gm,km,chart,e,peri,anomaly,0,0,retrograde,inclination,node);
        }

        // Moons with mean diameter >= 1,500 km, including Earth's Moon.
        internal static readonly SolarBody[] Worlds={
            Planet(2,199,"Merkur",PlanetKind.Cratered,2439.4,22031.87,.38709927,.20563593,252.2503,77.4578,.034,58.646),
            Planet(3,299,"Venus",PlanetKind.Hothouse,6051.8,324858.59,.72333566,.00677672,181.9791,131.6025,177.36,243.025),
            Planet(1,399,"Erde",PlanetKind.Temperate,6371,398600.435507,1.00000261,.01671123,100.4646,102.9377,23.44,.99727),
            Moon(9,1,301,"Mond",PlanetKind.Cratered,1737.4,4902.80012,384400,1.25,.0549,83.35,134.96,5.15,125.08),
            Planet(4,499,"Mars",PlanetKind.ColdDesert,3389.5,42828.38,1.52371034,.09339410,-4.5534,-23.9436,25.19,1.02596),
            Planet(5,599,"Jupiter",PlanetKind.GasGiant,69911,126686531.9,5.202887,.04838624,34.3964,14.7285,3.13,.41354),
            Moon(10,5,501,"Io",PlanetKind.Volcanic,1821.5,5959.915,421800,2.4,.004,49.1,330.9,0,0),
            Moon(11,5,502,"Europa",PlanetKind.FracturedIce,1560.8,3202.712,671100,3.8,.009,229,345.4,.5,184),
            Moon(12,5,503,"Ganymed",PlanetKind.FracturedIce,2631.2,9887.833,1070400,6.1,.001,256.8,324.8,.2,58.5),
            Moon(13,5,504,"Kallisto",PlanetKind.Cratered,2410.3,7179.2834,1882700,10.7,.007,352.9,87.4,.3,309.1),
            Planet(6,699,"Saturn",PlanetKind.GasGiant,58232,37931206.2,9.53667594,.05386179,49.9542,92.5989,26.73,.444),
            Moon(14,6,605,"Rhea",PlanetKind.Cratered,763.5,153.942,527200,3,.001,178,31.5,.3,133.7),
            Moon(15,6,606,"Titan",PlanetKind.HazyMoon,2574.76,8978.137,1221900,6.95,.029,156.9,11.7,.3,78.6),
            Planet(7,799,"Uranus",PlanetKind.IceGiant,25362,5793951.3,19.18916464,.04725744,313.2381,170.9543,97.77,.71833),
            Moon(16,7,703,"Titania",PlanetKind.FracturedIce,788.9,226.9,436298,2.6,.002,213.5,68.1,.1,29.5,true),
            Moon(17,7,704,"Oberon",PlanetKind.Cratered,761.4,205.3,583511,3.48,.002,209,143.6,.1,76.8,true),
            Planet(8,899,"Neptun",PlanetKind.IceGiant,24622,6835099.97,30.06992276,.00859048,-55.1200,44.9648,28.32,.67125),
            Moon(18,8,801,"Triton",PlanetKind.FracturedIce,1352.6,1428.495,354800,2.4,.00002,177.7,63,157.3,177.7,true)
        };

        private static readonly Dictionary<int,SolarBody> catalogue=BuildIndex();
        private static Dictionary<int,SolarBody> BuildIndex()
        {
            var index=new Dictionary<int,SolarBody>();
            foreach(var body in Worlds)index.Add(body.CatalogueId,body);
            return index;
        }
        public static SolarBody Get(int catalogueId)
        {return catalogueId!=0 && catalogue.TryGetValue(catalogueId,out var body)?body:null;}
    }
}
