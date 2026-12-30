using UnityEngine;

namespace RocketSim.Unity
{
    // Engine flames as flat cartoon shapes with hard edges, in the orange of the game. Everything is in metres on the rocket.
    internal static class ExhaustView
    {
        private const int Rows = 44;
        private static readonly Color[] Warm = { new Color(.8f, .2f, .1f), new Color(.96f, .44f, .13f), new Color(1, .74f, .24f), new Color(1, .97f, .84f) };
        // Vacuum engines burn blue.
        private static readonly Color[] Cold = { new Color(.12f, .27f, .62f), new Color(.2f, .5f, .92f), new Color(.5f, .82f, 1), new Color(.95f, .99f, 1) };
        // How far the flame reaches, in metres: like real rockets about eighteen times the width of the nozzle at full power.
        public static float LengthOf(float half, float power, float air) => half * (10 + 26 * power) * (1.25f - .25f * air);

        // One flat cloud of smoke with round lumps, light above and darker below; x and y from -1 to 1.
        private static readonly Vector3[] Lumps = { new Vector3(0, .02f, .62f), new Vector3(-.5f, -.12f, .42f), new Vector3(.48f, -.16f, .44f), new Vector3(-.26f, .42f, .44f), new Vector3(.32f, .4f, .4f), new Vector3(.04f, -.46f, .44f) };
        public static Color Puff(float x, float y)
        {
            float Inside(float px, float py) { float best = -1; foreach (var lump in Lumps) best = Mathf.Max(best, lump.z - Mathf.Sqrt((px - lump.x) * (px - lump.x) + (py - lump.y) * (py - lump.y))); return best; }
            float shade = Inside(x + .1f, y - .2f) < 0 ? .74f : Inside(x + .05f, y - .1f) < 0 ? .87f : 1;
            return new Color(shade, Mathf.Lerp(1, shade, .93f), Mathf.Lerp(1, shade, .82f), Mathf.Clamp01(Inside(x, y) * 16));
        }

        // Air runs from 0 in space to 1 at sea level; ground is the distance to the surface along the flame.
        public static void Draw(ShapeMesh mesh, Vector2 place, Vector2 back, float half, float power, float air, bool blue, float ground, Vector2 along, float time, int seed)
        {
            var side = new Vector2(-back.y, back.x); var layers = blue ? Cold : Warm;
            float length = LengthOf(half, power, air) * (1 + .05f * Mathf.Sin(time * 31 + seed)), spread = Mathf.Lerp(4.2f, 1.45f, air);
            for (int i = 0; i < layers.Length; i++)
            {
                // Without air the gas spreads out wide and thin.
                float outside = 1 - i / (float)layers.Length; var color = layers[i]; color.a = Mathf.Lerp(.3f + .22f * i, 1, air);
                Tongue(mesh, place, back, side, half * (.22f + .78f * outside), length * (.3f + .7f * outside), Mathf.Lerp(1, spread, outside), ground, color, time, seed + i * 1.7f);
                if (ground < length * (.3f + .7f * outside)) Splash(mesh, place + back * ground, -back, along, Mathf.Min(length - ground, half * 16) * (.25f + .45f * outside), half * (.2f + .75f * outside), color, time, seed + i);
            }
            // Bright bands across the core, only in the air.
            for (int i = 0; i < 5 && air > .15f && power > .3f; i++)
            {
                float at = half * (2 + 2.7f * i + .12f * Mathf.Sin(time * 27 + i)), wide = half * (.46f - .06f * i), tall = half * (.75f - .09f * i);
                if (at + tall > ground) break;
                var middle = place + back * at; mesh.Quad(middle - back * tall, middle - side * wide, middle + back * tall, middle + side * wide, Color.white);
            }
            Flakes(mesh, place, back, side, half, length, ground, layers, time, seed);
            Sparks(mesh, place, back, side, half, Mathf.Min(length * 1.15f, ground), power, layers[2], time, seed);
        }

        // One layer: as wide as the nozzle, then wider, and ragged at the end.
        private static void Tongue(ShapeMesh mesh, Vector2 place, Vector2 back, Vector2 side, float half, float length, float spread, float ground, Color color, float time, float seed)
        {
            int previous = -1;
            for (int row = 0; row <= Rows; row++)
            {
                float t = row / (float)Rows, distance = Mathf.Min(length * t, ground); bool last = distance >= ground; t = distance / length;
                float width = half * Mathf.Lerp(.92f, spread, Mathf.SmoothStep(0, 1, t * 3)) * Mathf.Pow(1 - t, .7f) * (1 + .3f * Mathf.Min(1, t * 2) * Mathf.Sin(t * 26 - time * 24 + seed));
                float sway = half * .3f * t * Mathf.Sin(t * 7 - time * 12 + seed); var middle = place + back * distance + side * sway;
                var a = middle - side * width; var b = middle + side * width; int next = mesh.Vertex(a.x, a.y, color); mesh.Vertex(b.x, b.y, color);
                if (previous >= 0) { mesh.Triangle(previous, next, previous + 1); mesh.Triangle(previous + 1, next, next + 1); }
                previous = next;
                if (last) break;
            }
        }

        // On the ground the flame spreads to both sides.
        private static void Splash(ShapeMesh mesh, Vector2 place, Vector2 up, Vector2 along, float reach, float height, Color color, float time, float seed)
        {
            const int steps = 9;
            for (int side = -1; side <= 1; side += 2)
            {
                int previous = -1;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps, tall = height * Mathf.Pow(1 - t, .7f) * (1 + .25f * t * Mathf.Sin(t * 17 - time * 25 + seed * 2));
                    var low = place + along * (side * reach * t); var high = low + up * tall;
                    int next = mesh.Vertex(low.x, low.y, color); mesh.Vertex(high.x, high.y, color);
                    if (previous >= 0) { mesh.Triangle(previous, next, previous + 1); mesh.Triangle(previous + 1, next, next + 1); }
                    previous = next;
                }
            }
        }

        // Pieces that come loose from the end of the flame and shrink.
        private static void Flakes(ShapeMesh mesh, Vector2 place, Vector2 back, Vector2 side, float half, float length, float ground, Color[] layers, float time, int seed)
        {
            for (int i = 0; i < 5; i++)
            {
                float t = Mathf.Repeat(time * 2.2f + i * .2f + seed * .13f, 1), at = length * (.72f + .5f * t), size = half * .5f * (1 - t) * (.7f + .3f * Mathf.Sin(i * 5.1f + seed));
                if (at + size * 2 > ground) continue;
                var middle = place + back * at + side * (half * (.25f + .7f * t) * Mathf.Sin(i * 2.6f + seed));
                for (int layer = 0; layer < 2; layer++)
                {
                    float s = size * (1 - .45f * layer);
                    mesh.Quad(middle - back * s * 1.3f, middle - side * s, middle + back * s * 2, middle + side * s, layers[layer]);
                }
            }
        }

        private static void Sparks(ShapeMesh mesh, Vector2 place, Vector2 back, Vector2 side, float half, float length, float power, Color color, float time, int seed)
        {
            int count = (int)(10 * power);
            for (int i = 0; i < count; i++)
            {
                float start = Mathf.Repeat(Mathf.Sin((i + 1) * 12.9f + seed) * 437.6f, 1), t = Mathf.Repeat(start + time * (1.4f + start), 1), size = half * .13f * (1 - t);
                var middle = place + back * (length * t) + side * (half * (1.1f + .7f * t) * Mathf.Sin(i * 2.4f + seed));
                mesh.Quad(middle - back * size * 2.4f, middle - side * size, middle + back * size * 2.4f, middle + side * size, color);
            }
        }
    }
}
