using System;

namespace RocketSim.Core
{
    // Hills, dunes and craters. Every place always has the same height.
    public static class Terrain
    {
        private const double PadFlat = 500, PadSlope = 900, CoastSlope = 1500, CraterCell = 1400;

        // Height of the ground above the radius of the body, in metres.
        public static double Height(CelestialBody body, DoubleVector2 relative)
        {
            if (EarthSurface.IsEarth(body)) return EarthHeight(EarthSurface.Distance(body, relative));
            return IsMoon(body) ? MoonHeight(EarthSurface.Distance(body, relative)) : 0;
        }
        public static bool IsMoon(CelestialBody body) => body.Name == "Maan" || body.Name == "Moon";

        public static double EarthHeight(double s)
        {
            double coast = EarthSurface.CoastDistance(s), pad = Smooth((Math.Abs(s) - PadFlat) / PadSlope);
            if (coast <= 0 || pad <= 0) return 0;
            double sand = EarthSurface.Sand(s, 300);
            double desert = sand <= 0 ? 0 : 75 * Math.Pow(Noise(s / 420, 1), 1.5) + 16 * Noise(s / 120, 2);
            double grass = sand >= 1 ? 0 : 230 * Math.Pow(Noise(s / 850, 3), 1.7) + 42 * Noise(s / 230, 4) + 3 * Noise(s / 60, 5);
            // The beach rises slowly out of the sea; the hills start further inland.
            return pad * (5 * (1 - Math.Exp(-coast / 90)) + Smooth(coast / CoastSlope) * (grass + (desert - grass) * sand));
        }
        // Depth of the sea floor, sloping down from the beach.
        public static double SeaDepth(double s)
        {
            double away = Math.Max(0, -EarthSurface.CoastDistance(s));
            return 55 * (1 - Math.Exp(-away / 900)) + 3500 * (1 - Math.Exp(-away / 40000));
        }
        public static double MoonHeight(double s)
        {
            double height = 60 + 230 * Math.Pow(Noise(s / 900, 6), 1.8) + 30 * Noise(s / 190, 7);
            // Each cell may hold one crater: a bowl with a raised rim.
            double cell = Math.Floor(s / CraterCell);
            if (Chance(cell, 8) < .7)
            {
                double radius = 70 + 230 * Chance(cell, 9), middle = (cell + .5) * CraterCell + (Chance(cell, 10) - .5) * (CraterCell - 3.2 * radius), away = Math.Abs(s - middle) / radius;
                if (away < 1) height += radius * (.05 - .21 * (1 - away * away));
                else if (away < 1.6) height += radius * .05 * (1 - Smooth((away - 1) / .6));
            }
            return Math.Max(2, height);
        }

        // Whether a point moves through the ground during a step.
        public static bool Hit(CelestialBody body, DoubleVector2 start, DoubleVector2 end, out double fraction)
        {
            double from = Height(body, start), to = Height(body, end);
            if (from == 0 && to == 0) return CollisionManager.IntersectSurface(start, end, body.RadiusMeters, out fraction);
            double before = start.Magnitude - body.RadiusMeters - from, after = end.Magnitude - body.RadiusMeters - to;
            fraction = 0;
            if (after > 0) return false;
            if (before <= 1e-6) return after < before - 1e-9;
            fraction = before / (before - after);
            return true;
        }

        public static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        public static double Noise(double x, int salt)
        {
            double cell = Math.Floor(x), a = Chance(cell, salt), b = Chance(cell + 1, salt);
            return a + (b - a) * Smooth(x - cell);
        }
        private static double Chance(double cell, int salt)
        {
            unchecked
            {
                uint h = (uint)((long)cell * 374761393L + salt * 668265263L); h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (double)0x1000000;
            }
        }
    }
}
