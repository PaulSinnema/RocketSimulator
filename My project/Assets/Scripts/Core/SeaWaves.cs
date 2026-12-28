using System;

namespace RocketSim.Core
{
    // The waves of the sea, the same for the drawing and for everything that floats.
    public static class SeaWaves
    {
        // Length, speed of the phase and height. Long waves travel faster, as on a real sea.
        private static readonly (double Length, double Speed, double Height)[] Waves = { (83, .86, .85), (37, -1.29, .45), (15, 2.03, .18) };

        // Waves shorter than the given length are left out.
        public static double Height(double place, double time, double shortest = 0)
        {
            double height = 0;
            foreach (var wave in Waves) if (wave.Length >= shortest) height += wave.Height * Math.Sin(2 * Math.PI * place / wave.Length - wave.Speed * time);
            return height;
        }
        // How fast the water rises, and how steep it is to the right.
        public static (double Rise, double Slope) Motion(double place, double time)
        {
            double rise = 0, slope = 0;
            foreach (var wave in Waves)
            {
                double turn = 2 * Math.PI / wave.Length, cos = wave.Height * Math.Cos(turn * place - wave.Speed * time);
                rise -= wave.Speed * cos; slope += turn * cos;
            }
            return (rise, slope);
        }
        // The sea is calmer near the beach.
        public static double Strength(double place) => .3 + .7 * Terrain.Smooth(-EarthSurface.CoastDistance(place) / 400);
    }
}
