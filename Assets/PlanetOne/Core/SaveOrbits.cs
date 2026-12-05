namespace PlanetOne.Core
{
    public static partial class SaveCodec
    {
        private static double LegacyPeriod(PlanetState body)
        {
            return body.ParentId<0?7200*System.Math.Pow(body.OrbitRadius/10,1.5):
                16200*System.Math.Pow(body.OrbitRadius/3,1.5);
        }

        private static void MigratePhysicalOrbits(GameState state,bool tickOnly)
        {
            Require(state.Planets!=null,"Umlaufbahnen fehlen.");
            double seconds=state.Tick*Definitions.TickSeconds+(tickOnly?0:state.Accumulator);
            foreach(var p in state.Planets)
            {
                Require(p!=null && System.Enum.IsDefined(typeof(PlanetKind),p.Kind) && Finite(p.OrbitRadius) &&
                    p.OrbitRadius>0 && Finite(p.OrbitPeriodSeconds) && p.OrbitPeriodSeconds>0 &&
                    System.Math.Abs(p.OrbitPeriodSeconds/LegacyPeriod(p)-1)<1e-9,"Ungültige alte Umlaufbahn.");
                if(p.ParentId<0)p.OrbitSemiMajorAxisKm=OrbitalMotion.InitialAxisKm(p,null);
            }
            foreach(var p in state.Planets)
            {
                var host=p.ParentId<0?null:state.Planets.Find(b=>b.Id==p.ParentId);
                Require(p.ParentId==-1 || host!=null && host.ParentId==-1,"Bezugskörper fehlt.");
                if(host!=null)p.OrbitSemiMajorAxisKm=OrbitalMotion.InitialAxisKm(p,host);
                double old=p.OrbitPeriodSeconds;
                double period=OrbitalMotion.PeriodFor(p,host);
                double correction=(seconds%old)/old-(seconds%period)/period;
                p.OrbitPhase=OrbitalMotion.Normalize(p.OrbitPhase+OrbitalMotion.Tau*correction);
                p.OrbitPeriodSeconds=period;
            }
            state.Version=21;
        }

        private static void MigrateMoonPeriods(GameState state)
        {
            Require(state.Planets!=null,"Umlaufbahnen fehlen.");
            double seconds=state.Tick*Definitions.TickSeconds+state.Accumulator;
            foreach(var p in state.Planets)
            {
                Require(p!=null,"Himmelskörper fehlt.");
                if(p.ParentId<0)continue;
                double period=LegacyPeriod(p);
                if(p.OrbitPeriodSeconds==period)continue;
                double oldPeriod=21600*System.Math.Pow(p.OrbitRadius/3,1.5);
                Require(Finite(p.OrbitPeriodSeconds) && Finite(oldPeriod) && oldPeriod>0 &&
                    System.Math.Abs(p.OrbitPeriodSeconds/oldPeriod-1)<1e-9,"Ungültige alte Mondumlaufzeit.");
                double phaseAtLoad=p.OrbitPhase+(seconds%p.OrbitPeriodSeconds)*OrbitalMotion.Tau/p.OrbitPeriodSeconds;
                p.OrbitPhase=OrbitalMotion.Normalize(phaseAtLoad-(seconds%period)*OrbitalMotion.Tau/period);
                p.OrbitPeriodSeconds=period;
            }
            state.Version=20;
        }

        private static void MigrateOrbits(GameState state)
        {
            Require(state.Planets != null && state.Tick >= 0, "Umlaufbahnen fehlen.");
            double seconds = state.Tick * Definitions.TickSeconds;
            foreach (var planet in state.Planets)
            {
                Require(planet != null && Finite(planet.OrbitRadius) && planet.OrbitRadius > 0 &&
                    Finite(planet.OrbitPeriodSeconds) && planet.OrbitPeriodSeconds > 0 && Finite(planet.OrbitPhase), "Ungültige alte Umlaufbahn.");
                double currentAngle = OrbitalMotion.Normalize(planet.OrbitPhase + seconds * OrbitalMotion.Tau / planet.OrbitPeriodSeconds);
                planet.OrbitPeriodSeconds = LegacyPeriod(planet);
                planet.OrbitPhase = OrbitalMotion.Normalize(currentAngle - (seconds % planet.OrbitPeriodSeconds) * OrbitalMotion.Tau / planet.OrbitPeriodSeconds);
                // A circle is the e=0 Kepler special case: loading never teleports a world or its cargo.
                planet.OrbitEccentricity = 0;
                planet.OrbitPeriapsis = 0;
            }
            state.Version = 9;
        }
    }
}
