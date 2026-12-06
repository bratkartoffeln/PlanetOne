using System;

namespace PlanetOne.Core
{
    /// <summary>Scaled two-body Kepler orbits. Angles are radians, radii are semi-major axes.</summary>
    public static class OrbitalMotion
    {
        public const double Tau = Math.PI * 2;
        public const double AuKm=149597870.7, EarthRadiusKm=6371;
        public const double SolarGM=132712440041.279419, EarthGM=398600.435507; // JPL DE440, km³/s²
        // One clock for all orbits. A test particle at 1 AU around one solar mass
        // completes a year in 7200 simulation seconds.
        public static readonly double ClockRate=Tau*Math.Sqrt(AuKm*AuKm*AuKm/SolarGM)/7200;

        // A sidereal turn of the catalogue Earth takes ten real minutes at normal play speed.
        public const double RealSecondsPerEarthRotation = 600;
        public static readonly double CelestialRate = SolarBody.Get(399).SpinPeriodSeconds/RealSecondsPerEarthRotation;
        public static readonly double CelestialSecondsPerGameSecond = CelestialRate/Definitions.GameplayRate;

        public static double PeriodSeconds(double semiMajorKm,double combinedGM)
        {return Tau*Math.Sqrt(semiMajorKm*semiMajorKm*semiMajorKm/combinedGM)/ClockRate;}

        private static double WorldGM(PlanetState body)
        {return EarthGM*PlanetEnvironment.MassEarths(body);}

        public static double PeriodFor(PlanetState body,PlanetState parent)
        {
            double centralGM=parent==null?StellarReference.MassSolar*SolarGM:WorldGM(parent);
            return PeriodSeconds(body.OrbitSemiMajorAxisKm,centralGM+WorldGM(body));
        }

        public static double PericentreHillKm(PlanetState parent)
        {
            double nearestStar=parent.OrbitSemiMajorAxisKm*(1-parent.OrbitEccentricity);
            return nearestStar*Math.Pow(WorldGM(parent)/(3*SolarGM*StellarReference.MassSolar),1.0/3);
        }

        public static double InitialAxisKm(PlanetState body,PlanetState parent)
        {
            // Satellite layout slots 2..3 occupy 2/9..1/3 of the parent's
            // pericentre Hill sphere. The tactical chart expands these local orbits.
            return parent==null ? body.OrbitRadius*AuKm/PlanetEnvironment.UnitsPerAu :
                body.OrbitRadius/9*PericentreHillKm(parent);
        }

        public static bool FitsSatelliteOrbit(PlanetState moon,PlanetState parent)
        {
            double moonRadius=EarthRadiusKm*PlanetEnvironment.RadiusEarths(moon);
            double contact=moonRadius+EarthRadiusKm*PlanetEnvironment.RadiusEarths(parent);
            double fluidRoche=2.44*moonRadius*Math.Pow(WorldGM(parent)/WorldGM(moon),1.0/3);
            return moon.OrbitSemiMajorAxisKm*(1-moon.OrbitEccentricity)>Math.Max(contact,fluidRoche) &&
                moon.OrbitSemiMajorAxisKm*(1+moon.OrbitEccentricity)<.40*PericentreHillKm(parent);
        }

        public static double ChartBoundary(GameState state)
        {
            double extent=200;
            foreach(var p in state.Planets)
            {
                double outer=p.OrbitRadius*(1+p.OrbitEccentricity);
                if(p.ParentId>0)
                {
                    var host=state.Planets.Find(body=>body.Id==p.ParentId);
                    outer+=host.OrbitRadius*(1+host.OrbitEccentricity);
                }
                extent=Math.Max(extent,Math.Ceiling(outer*1.15));
            }
            return extent;
        }

        public static double Normalize(double angle)
        { double value = angle % Tau; return value < 0 ? value + Tau : value; }

        public static double EccentricAnomaly(double meanAnomaly, double eccentricity)
        {
            double mean = Normalize(meanAnomaly), eccentric = mean;
            // e <= 0.6 is validated on load. Newton converges rapidly in that range.
            for (int i = 0; i < 12; i++)
            {
                double correction = (eccentric - eccentricity * Math.Sin(eccentric) - mean) /
                    (1 - eccentricity * Math.Cos(eccentric));
                eccentric -= correction;
                if (Math.Abs(correction) < 1e-13) break;
            }
            return eccentric;
        }

        public static SimPoint PositionAtMeanAnomaly(PlanetState planet, double meanAnomaly)
        {
            double eccentric = EccentricAnomaly(meanAnomaly, planet.OrbitEccentricity);
            double x = planet.OrbitRadius * (Math.Cos(eccentric) - planet.OrbitEccentricity);
            double y = planet.OrbitRadius * Math.Sqrt(1 - planet.OrbitEccentricity * planet.OrbitEccentricity) * Math.Sin(eccentric);
            if(planet.Solar?.RetrogradeOrbit==true)y=-y;
            double c = Math.Cos(planet.OrbitPeriapsis), s = Math.Sin(planet.OrbitPeriapsis);
            return new SimPoint(x * c - y * s, x * s + y * c);
        }

        public static SimPoint Position(PlanetState planet, double seconds)
        { return PositionAtMeanAnomaly(planet, planet.OrbitPhase + (seconds % planet.OrbitPeriodSeconds) * Tau / planet.OrbitPeriodSeconds); }
    }
}
