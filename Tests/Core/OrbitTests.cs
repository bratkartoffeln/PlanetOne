using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using PlanetOne.Core;

internal static class OrbitTests
{
    public static void Register(Action<string,Action> run)
    {
        run("Kepler ellipse has its central body at a focus and closes after one period", Ellipse);
        run("Kepler motion sweeps equal areas in equal times and speeds up at periapsis", EqualAreas);
        run("Planet and moon periods match gravitational masses, astronomical reference periods and stable satellite distances", Periods);
        run("Kepler state preserves pause and exact save-load continuation", Continuation);
        run("Actual v8 migration preserves every non-orbital value and current world positions", Migration);
        run("Legacy and linked worlds retain positions at load and use the new orbital clock", MoonRate);
        run("Half-speed gameplay retains live and saved sky phases in both systems",HalfSpeedSky);
        run("Invalid eccentricity and inconsistent orbital periods are rejected", InvalidOrbits);
    }
    private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    private static double Distance(SimPoint a,SimPoint b){double x=a.X-b.X,y=a.Y-b.Y;return Math.Sqrt(x*x+y*y);}
    private static void Ellipse()
    {
        var p=GameSimulation.CreateDefault().FindPlanet(1);p.OrbitEccentricity=0.35;p.OrbitPhase=0;p.OrbitPeriapsis=0;
        var near=OrbitalMotion.Position(p,0);var far=OrbitalMotion.Position(p,p.OrbitPeriodSeconds/2);
        Check(Math.Abs(near.X-p.OrbitRadius*(1-p.OrbitEccentricity))<1e-10 && Math.Abs(far.X+p.OrbitRadius*(1+p.OrbitEccentricity))<1e-10,"Incorrect ellipse focus");
        Check(Distance(near,OrbitalMotion.Position(p,p.OrbitPeriodSeconds))<1e-10,"Orbit does not close");
        for(int i=0;i<100;i++)
        {var v=OrbitalMotion.Position(p,i*p.OrbitPeriodSeconds/100);double a=p.OrbitRadius,b=a*Math.Sqrt(1-p.OrbitEccentricity*p.OrbitEccentricity),x=v.X+a*p.OrbitEccentricity;Check(Math.Abs(x*x/(a*a)+v.Y*v.Y/(b*b)-1)<1e-10,"Position is off ellipse");}
    }
    private static double SweptArea(PlanetState p,double start,double duration)
    {
        double area=0;var previous=OrbitalMotion.Position(p,start);
        for(int i=1;i<=1024;i++){var next=OrbitalMotion.Position(p,start+duration*i/1024);area+=(previous.X*next.Y-next.X*previous.Y)/2;previous=next;}
        return area;
    }
    private static void EqualAreas()
    {
        var p=GameSimulation.CreateDefault().FindPlanet(1);p.OrbitEccentricity=0.45;p.OrbitPhase=0;
        double areaNear=SweptArea(p,0,100),areaFar=SweptArea(p,p.OrbitPeriodSeconds/2,100);
        Check(Math.Abs(areaNear/areaFar-1)<1e-7,"Area speed is not constant");
        double near=Distance(OrbitalMotion.Position(p,0),OrbitalMotion.Position(p,1));
        double far=Distance(OrbitalMotion.Position(p,p.OrbitPeriodSeconds/2),OrbitalMotion.Position(p,p.OrbitPeriodSeconds/2+1));
        Check(near>far*2,"Periapsis is not faster");
    }
    private static void Periods()
    {
        // Independent Sun-Earth and Earth-Moon reference periods in ordinary days.
        Check(Math.Abs(OrbitalMotion.PeriodSeconds(149597870.7,OrbitalMotion.SolarGM+OrbitalMotion.EarthGM)*OrbitalMotion.ClockRate/86400-365.256)<.01,"One-AU year");
        Check(Math.Abs(OrbitalMotion.PeriodSeconds(384400,OrbitalMotion.EarthGM+4902.800118)*OrbitalMotion.ClockRate/86400-27.3)<.1,"Lunar month");
        var home=GameSimulation.CreateDefault();
        var khepri=home.FindPlanet(3);var nereid=home.FindPlanet(khepri.ParentId);
        Check(Math.Abs(khepri.OrbitSemiMajorAxisKm-648549)<1 && Math.Abs(nereid.OrbitPeriodSeconds/khepri.OrbitPeriodSeconds-10.4944)<.0001,"Khepri year/month calibration");
        var linked=GameSimulation.CreateJumpScenario(305);
        foreach(var game in new[]{home,GameSimulation.CreateReferenceScenario(),linked,linked.OtherSystem})
        foreach(var body in game.State.Planets)
        {
            var host=game.FindPlanet(body.ParentId);
            double gm=398600.435507*PlanetEnvironment.MassEarths(body.Kind)+(host==null?132712440041.279419:398600.435507*PlanetEnvironment.MassEarths(host.Kind));
            double period=body.OrbitPeriodSeconds*OrbitalMotion.ClockRate,axis=body.OrbitSemiMajorAxisKm;
            Check(Math.Abs(period*period*gm/(4*Math.PI*Math.PI*axis*axis*axis)-1)<1e-10,"Mass or unit mismatch on "+body.Name);
            if(host==null)continue;
            Check(OrbitalMotion.FitsSatelliteOrbit(body,host) && host.OrbitPeriodSeconds/body.OrbitPeriodSeconds>6,"Unstable satellite "+body.Name);
            const double seconds=123.45;
            var at=game.PhysicalOrbitPositionKmAt(body.Id,seconds);var center=game.PhysicalOrbitPositionKmAt(host.Id,seconds);
            var chart=OrbitalMotion.Position(body,seconds);
            Check(Math.Abs((at.X-center.X)/axis-chart.X/body.OrbitRadius)+Math.Abs((at.Y-center.Y)/axis-chart.Y/body.OrbitRadius)<1e-10,"Chart and physical ephemeris disagree");
        }
    }
    private static void Continuation()
    {
        var a=GameSimulation.CreateDefault();a.State.Tick=987654;a.State.Paused=true;
        var before=a.GetOrbitPosition(1);a.Advance(80);Check(Distance(before,a.GetOrbitPosition(1))==0,"Paused orbit moved");
        var b=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(a.State)));a.State.Paused=b.State.Paused=false;
        a.Step(200);b.Step(200);Check(SaveCodec.ToJson(a.State)==SaveCodec.ToJson(b.State),"Continuation diverged");
        foreach(var p in a.State.Planets)Check(Distance(a.GetOrbitPosition(p.Id),b.GetOrbitPosition(p.Id))==0,"Position changed on load");
    }
    private static string RawJson(GameState state)
    {using(var stream=new MemoryStream()){new DataContractJsonSerializer(typeof(GameState)).WriteObject(stream,state);return Encoding.UTF8.GetString(stream.ToArray());}}
    private static SimPoint OldPosition(GameState s,PlanetState p)
    {double angle=p.OrbitPhase+s.Tick*Definitions.TickSeconds*OrbitalMotion.Tau/p.OrbitPeriodSeconds;var point=new SimPoint(Math.Cos(angle)*p.OrbitRadius,Math.Sin(angle)*p.OrbitRadius);if(p.ParentId>=0){var parent=OldPosition(s,s.Planets.Find(v=>v.Id==p.ParentId));point.X+=parent.X;point.Y+=parent.Y;}return point;}
    private static void Migration()
    {
        string json=File.ReadAllText("Tests/Core/Fixtures/prototype-v8.json");GameState old;
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))old=(GameState)new DataContractJsonSerializer(typeof(GameState)).ReadObject(stream);
        Check(old.Version==8,"Fixture is not v8");var migrated=SaveCodec.FromJson(json);var game=new GameSimulation(migrated);
        foreach(var p in old.Planets)Check(Distance(OldPosition(old,p),game.GetOrbitPosition(p.Id))<1e-8,"Migration teleported "+p.Name);
        var comparison=SaveCodec.FromJson(SaveCodec.ToJson(migrated));comparison.Version=old.Version;comparison.Asteroids=null;comparison.AsteroidBelts=null;
        for(int i=0;i<old.Planets.Count;i++)
        {var p=comparison.Planets[i];p.OrbitSemiMajorAxisKm=0;p.Kind=old.Planets[i].Kind;p.OrbitPhase=old.Planets[i].OrbitPhase;p.OrbitPeriodSeconds=old.Planets[i].OrbitPeriodSeconds;p.OrbitEccentricity=old.Planets[i].OrbitEccentricity;p.OrbitPeriapsis=old.Planets[i].OrbitPeriapsis;}
        foreach(var planet in comparison.Planets){Check(planet.Trails.Count==0,"Migration invented trail wear");planet.Trails=null;
            // V8 had no exploration ledger. Initialization may only import cells covered now.
            foreach(var faction in migrated.Factions)
            {
                var survey=GameSimulation.SurveyFor(planet,faction.Id);
                for(int y=0;y<planet.Height;y++)for(int x=0;x<planet.Width;x++)
                    Check((survey!=null && survey.Contains(y*planet.Width+x))==game.IsCellVisible(planet,faction.Id,x,y),"Migration invented terrain history");
            }
            planet.Surveys=null;
        }
        Check(PlanetEnvironmentTests.WithEmptyHydrogenSlots(RawJson(old))==RawJson(comparison),"Migration changed goods, ships, orders or another non-orbital value");
    }
    private static void HalfSpeedSky()
    {
        var original=GameSimulation.CreateJumpScenario(56);
        foreach(var system in new[]{original,original.OtherSystem})
        {
            system.State.Tick=12345;system.State.Accumulator=.025;system.State.CelestialEpochTick=120;
            system.State.CelestialOffsetSeconds=null; // Actual pre-1.0.53 JSON omits the new field.
        }
        var game=new GameSimulation(SaveCodec.FromJson(RawJson(original.State)));
        double oldTime=6+(12345*Definitions.TickSeconds+.025-6)*OrbitalMotion.CelestialRate;
        foreach(var system in new[]{game,game.OtherSystem})
            Check(Math.Abs(system.CurrentCelestialSeconds-oldTime)<1e-10,"The saved sky jumped on load.");
        game.Advance(10);
        Check(game.State.Tick==12445 && game.OtherSystem.State.Tick==12445,"Wrong number of gameplay ticks.");
        foreach(var system in new[]{game,game.OtherSystem})
            Check(Math.Abs(system.CurrentCelestialSeconds-oldTime-10*OrbitalMotion.CelestialRate)<1e-9,"Orbit or rotation rate changed.");
        var loaded=new GameSimulation(SaveCodec.FromJson(SaveCodec.ToJson(game.State)));
        Check(loaded.CurrentCelestialSeconds==game.CurrentCelestialSeconds && loaded.OtherSystem.CurrentCelestialSeconds==game.OtherSystem.CurrentCelestialSeconds,
            "Repeated loading rebased a calibrated clock.");
    }

    private static void MoonRate()
    {
        foreach(int version in new[]{19,20})
        {
            var old=GameSimulation.CreateJumpScenario(41);
            double now=987654*Definitions.TickSeconds+.037;
            foreach(var system in new[]{old,old.OtherSystem})
            {
                system.State.Version=version;system.State.Tick=987654;system.State.Accumulator=.037;
                foreach(var p in system.State.Planets)
                {
                    p.OrbitSemiMajorAxisKm=0;
                    p.OrbitPeriodSeconds=p.ParentId<0?7200*Math.Pow(p.OrbitRadius/10,1.5):
                        (version==19?21600:16200)*Math.Pow(p.OrbitRadius/3,1.5);
                }
            }
            var loaded=new GameSimulation(SaveCodec.FromJson(RawJson(old.State)));
            foreach(var system in new[]{old,old.OtherSystem})
            {
                var current=system==old?loaded:loaded.OtherSystem;
                foreach(var p in system.State.Planets)
                {
                    Check(Distance(system.OrbitPositionAt(p.Id,now),current.OrbitPositionAt(p.Id,now))<1e-9,"Migration displaced "+p.Name);
                    if(p.ParentId>=0)Check(current.FindPlanet(p.Id).OrbitPeriodSeconds<p.OrbitPeriodSeconds/5,"Old moon rate retained");
                }
            }
        }
    }
    private static void InvalidOrbits()
    {
        foreach(double axisKm in new[]{10000.0,1000000.0})
        {
            var game=GameSimulation.CreateDefault();var moon=game.FindPlanet(3);
            moon.OrbitSemiMajorAxisKm=axisKm;moon.OrbitPeriodSeconds=OrbitalMotion.PeriodFor(moon,game.FindPlanet(moon.ParentId));
            bool rejected=false;try{SaveCodec.ToJson(game.State);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"Accepted satellite outside physical bounds at "+axisKm+" km");
        }
        foreach(int kind in new[]{0,1,2})
        {var game=GameSimulation.CreateDefault();var p=game.FindPlanet(1);if(kind==0)p.OrbitEccentricity=1;else if(kind==1)p.OrbitPeriodSeconds*=2;else p.OrbitPeriapsis=double.NaN;bool rejected=false;try{SaveCodec.ToJson(game.State);}catch(InvalidDataException){rejected=true;}Check(rejected,"Malformed orbit accepted");}
    }
}
