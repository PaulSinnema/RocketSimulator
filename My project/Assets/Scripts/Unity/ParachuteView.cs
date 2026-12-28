using UnityEngine;

namespace RocketSim.Unity
{
    // Open parachute in metres; its lines come together at (0,0).
    internal static class ParachuteView
    {
        public static Transform Create()
        {
            var mesh = new ShapeMesh("Parachute", 2);
            var orange = new Color(.95f, .45f, .16f); var white = new Color(.95f, .96f, .97f);
            const int gores = 8, steps = 14;
            for (int i = 0; i <= gores; i++)
            {
                float x = -35 + i * 70f / gores;
                mesh.Quad(new Vector2(-.3f, -.4f), new Vector2(x - .16f, 40), new Vector2(x + .16f, 40), new Vector2(.3f, -.4f), new Color(.8f, .86f, .92f, .9f));
            }
            for (int i = 0; i < gores; i++)
                for (int step = 0; step < steps; step++)
                {
                    // Every coloured strip narrows towards the top of the canopy.
                    float a = Mathf.PI / 2 * step / steps, b = Mathf.PI / 2 * (step + 1) / steps, left = -1 + 2f * i / gores, right = left + 2f / gores;
                    var color = i % 2 == 0 ? orange : white; float light = i < 2 ? 1 : i < 5 ? .94f : .8f; color = new Color(color.r * light, color.g * light, color.b * light);
                    mesh.Quad(new Vector2(35 * left * Mathf.Cos(a), 40 + 24 * Mathf.Sin(a)), new Vector2(35 * left * Mathf.Cos(b), 40 + 24 * Mathf.Sin(b)),
                        new Vector2(35 * right * Mathf.Cos(b), 40 + 24 * Mathf.Sin(b)), new Vector2(35 * right * Mathf.Cos(a), 40 + 24 * Mathf.Sin(a)), color);
                }
            for (int i = 0; i < gores; i++) mesh.Disc(-35 + (i + .5f) * 70f / gores, 40, 4.4f, .45f, i % 2 == 0 ? new Color(.7f, .3f, .1f) : new Color(.68f, .72f, .77f), 14);
            mesh.Apply();
            return mesh.Transform;
        }
    }
}
