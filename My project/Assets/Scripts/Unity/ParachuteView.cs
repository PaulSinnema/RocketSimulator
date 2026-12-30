using UnityEngine;

namespace RocketSim.Unity
{
    // Open parachute in metres; (0,0) is the middle of the holder.
    internal sealed class ParachuteView
    {
        private const int Gores = 8, Columns = 5, Rows = 14;
        private static readonly Color Orange = new Color(.95f, .45f, .16f), White = new Color(.96f, .96f, .94f), Blue = new Color(.2f, .4f, .6f), Rope = new Color(.86f, .9f, .94f), Inside = new Color(.36f, .16f, .1f);
        private readonly ShapeMesh mesh = new ShapeMesh("Parachutedoek", 4);
        private float half, skirt, dome, opening;
        public Transform Transform => mesh.Transform;

        // Inflation runs from a thin trailing canopy to a full one.
        // Straps run from both ends of the holder to the main line; corner is the right end.
        public void Draw(float inflation, float time, Vector2 corner)
        {
            float full = Mathf.Clamp01(inflation), flutter = Mathf.Sin(time * 9) * .06f * (1 - full) + Mathf.Sin(time * 1.7f) * .015f;
            half = Mathf.Lerp(1.6f, 17, full) * (1 + flutter); skirt = Mathf.Lerp(19, 24, full); dome = Mathf.Lerp(9, 13.5f, full) * (1 - flutter); opening = half * .17f;
            mesh.Clear();
            var knot = new Vector2(0, 5); var up = new Vector2(0, half * .06f);
            // The far side: ropes and the dark inside.
            for (int i = 1; i < Gores; i++) Line(knot, Rim(Angle(i), -1), .05f, Rope * .62f);
            for (int i = 0; i < 40; i++)
            {
                float a = -Mathf.PI / 2 + Mathf.PI * i / 40, b = a + Mathf.PI / 40;
                mesh.Quad(Rim(a, -1), Rim(a, 1) + up, Rim(b, 1) + up, Rim(b, -1), Mathf.Abs(a) < .75f ? Inside : Inside * .8f + new Color(0, 0, 0, .2f));
            }
            for (int gore = 0; gore < Gores; gore++)
                for (int column = 0; column < Columns; column++)
                    for (int row = 0; row < Rows; row++)
                    {
                        float left = (float)column / Columns, right = (float)(column + 1) / Columns, low = (float)row / Rows, high = (float)(row + 1) / Rows;
                        var color = row == 1 ? Blue : gore % 2 == 0 ? Orange : White;
                        mesh.Quad(Cloth(gore, left, low), Cloth(gore, left, high), Cloth(gore, right, high), Cloth(gore, right, low), Shade(color, Angle(gore + .5f)));
                    }
            // Seams, the front ropes and the cap.
            for (int i = 1; i < Gores; i++)
                for (int row = 0; row < Rows; row++) Line(Cloth(i, 0, (float)row / Rows), Cloth(i, 0, (float)(row + 1) / Rows), .055f, new Color(.16f, .19f, .23f, .55f));
            for (int i = 0; i <= Gores; i++) Line(knot, Rim(Angle(i), 1), .07f, Rope);
            var ring = new Vector2(0, 2.4f); Line(corner, ring, .09f, Rope); Line(-corner, ring, .09f, Rope); Line(Vector2.zero, knot, .13f, Rope);
            foreach (var hook in new[] { corner, -corner, Vector2.zero }) mesh.Disc(hook.x, hook.y, .16f, 1, new Color(.16f, .19f, .23f), 10);
            mesh.Disc(ring.x, ring.y, .22f, 1, new Color(.16f, .19f, .23f), 10); mesh.Disc(knot.x, knot.y, .4f, 1, new Color(.16f, .19f, .23f), 12);
            mesh.Disc(0, skirt + dome - .05f, half * .1f, .3f, new Color(.16f, .19f, .23f), 16);
            mesh.Apply();
        }
        private static float Angle(float gore) => -Mathf.PI / 2 + Mathf.PI * gore / Gores;
        // A point on the edge of the opening; side 1 is the near edge.
        private Vector2 Rim(float angle, float side) => new Vector2(half * Mathf.Sin(angle), skirt + side * opening * Mathf.Cos(angle));
        private Vector2 Cloth(int gore, float across, float up)
        {
            float angle = Angle(gore + across), rise = up * Mathf.PI / 2, wide = Mathf.Cos(rise);
            // Between two ropes the cloth bulges and its edge curves up.
            float bulge = Mathf.Sin(across * Mathf.PI);
            float x = half * wide * Mathf.Sin(angle) * (1 + .035f * bulge * Mathf.Abs(Mathf.Sin(angle)));
            return new Vector2(x, skirt + dome * Mathf.Sin(rise) + opening * Mathf.Cos(angle) * wide * wide + .06f * half * bulge * (1 - up) * (1 - up));
        }
        // Three flat tones with light from the upper left, like the rest of the game.
        private static Color Shade(Color color, float angle)
        {
            float light = Mathf.Cos(angle + .65f), tone = light > .8f ? 1.04f : light > .3f ? .9f : .72f;
            return new Color(Mathf.Clamp01(color.r * tone), Mathf.Clamp01(color.g * tone), Mathf.Clamp01(color.b * tone), 1);
        }
        private void Line(Vector2 a, Vector2 b, float thick, Color color)
        {
            var along = (b - a).normalized; var across = new Vector2(-along.y, along.x) * thick;
            mesh.Quad(a - across, a + across, b + across, b - across, color);
        }
    }
}
