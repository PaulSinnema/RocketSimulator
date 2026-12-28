using System;

namespace RocketSim.Core
{
    public enum Ground { Grass, Desert, Ocean }

    // What lies around the earth. Distances are metres along the surface, to the right of the launch pad.
    public static class EarthSurface
    {
        // Right edge in kilometres of every region, starting at the far side of the earth.
        private static readonly (double EndKm, Ground Ground)[] Regions = {
            (-17000, Ground.Ocean), (-13500, Ground.Grass), (-8500, Ground.Ocean), (-6000, Ground.Grass), (-2800, Ground.Desert),
            (-60, Ground.Grass), (-59.8, Ground.Desert), (-25, Ground.Ocean), (-24.8, Ground.Desert), (4, Ground.Grass), (4.2, Ground.Desert),
            (5200, Ground.Ocean), (7800, Ground.Desert), (9500, Ground.Grass), (14500, Ground.Ocean), (16000, Ground.Desert), (18500, Ground.Grass), (double.MaxValue, Ground.Ocean) };

        public static bool IsEarth(CelestialBody body) => body.Name == "Aarde" || body.Name == "Earth";

        public static double Distance(CelestialBody body, DoubleVector2 relative)
        {
            double angle = Math.Atan2(relative.Y, relative.X) - body.RotationRadians;
            return -Math.Atan2(Math.Sin(angle), Math.Cos(angle)) * body.RadiusMeters;
        }
        public static Ground At(double meters)
        {
            foreach (var region in Regions) if (meters < region.EndKm * 1000) return region.Ground;
            return Ground.Ocean;
        }
        // Metres to the nearest coast; negative at sea.
        public static double CoastDistance(double meters)
        {
            double nearest = double.MaxValue;
            for (int i = 1; i < Regions.Length; i++)
                if ((Regions[i].Ground == Ground.Ocean) != (Regions[i - 1].Ground == Ground.Ocean)) nearest = Math.Min(nearest, Math.Abs(Regions[i - 1].EndKm * 1000 - meters));
            return At(meters) == Ground.Ocean ? -nearest : nearest;
        }
        // Share of sand, from 0 (grass) to 1 (desert or beach), averaged over the given width.
        public static double Sand(double meters, double width) => Math.Max(Desert(meters, width), 1 - Terrain.Smooth(CoastDistance(meters) / Math.Max(120, width / 2)));
        public static double Desert(double meters, double width)
        {
            double left = meters - width / 2, right = meters + width / 2, start = double.MinValue, land = 0, sand = 0;
            foreach (var region in Regions)
            {
                double end = region.EndKm * 1000, part = Math.Min(right, end) - Math.Max(left, start); start = end;
                if (part <= 0 || region.Ground == Ground.Ocean) continue;
                land += part; if (region.Ground == Ground.Desert) sand += part;
            }
            return land > 0 ? Terrain.Smooth(sand / land) : 1;
        }
        public static bool IsWater(CelestialBody body, DoubleVector2 relative) => IsEarth(body) && At(Distance(body, relative)) == Ground.Ocean;
    }
}
