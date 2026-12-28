using UnityEngine;

namespace RocketSim.Unity
{
    // The launch site in metres: tower at 0, rocket at 40.
    internal static class LaunchTowerView
    {
        private const float Rocket = 40, Height = 104;
        private static readonly Color Light = new Color(.93f, .95f, .97f), Steel = new Color(.62f, .68f, .75f), Dark = new Color(.23f, .28f, .35f), Orange = new Color(.95f, .45f, .16f), Blue = new Color(.2f, .4f, .6f);

        public static Transform Create()
        {
            var mesh = new ShapeMesh("Lanceerplatform en toren");
            Pad(mesh); WaterTower(mesh, -72); Bunker(mesh, 96); Tower(mesh);
            mesh.Apply();
            return mesh.Transform;
        }

        private static void Pad(ShapeMesh mesh)
        {
            // Concrete feet reach into the ground, so nothing seems to float.
            Box(mesh, -36, -7, 62, -.2f, new Color(.4f, .45f, .52f)); Box(mesh, -38, -1.8f, 64, 0, new Color(.72f, .76f, .8f)); Box(mesh, -38, -2.2f, 64, -1.8f, Dark);
            // Flame trench and warning stripes below the rocket.
            Box(mesh, Rocket - 6, -7, Rocket + 6, -1.8f, new Color(.13f, .15f, .19f));
            for (int i = 0; i < 10; i++)
            {
                float x = Rocket - 12 + i * 2.4f;
                mesh.Quad(new Vector2(x, -1.4f), new Vector2(x + .8f, -.3f), new Vector2(x + 2, -.3f), new Vector2(x + 1.2f, -1.4f), i % 2 == 0 ? new Color(.98f, .77f, .2f) : Dark);
            }
            for (int i = 0; i < 9; i++) Box(mesh, -33 + i * 7, -6.6f, -32.4f + i * 7, -2.4f, new Color(.33f, .38f, .45f));
            foreach (float x in new[] { -34f, 60f }) { Bar(mesh, x, 0, x, 15, .28f, Dark); Box(mesh, x - 2.4f, 14.6f, x + 2.4f, 17.4f, Dark); for (int i = -1; i <= 1; i++) mesh.Disc(x + i * 1.5f, 16, .62f, 1, new Color(1, .95f, .7f), 10); }
        }

        private static void Tower(ShapeMesh mesh)
        {
            const float left = -9, right = 9; int floors = 10; float floor = Height / floors;
            Box(mesh, -13, 0, 13, 5, Dark); Box(mesh, -13, 4.2f, 13, 5, Orange); Box(mesh, -2.6f, 0, 2.6f, 3.6f, new Color(.5f, .57f, .65f));
            Box(mesh, -2.4f, 5, 2.4f, Height, new Color(.35f, .41f, .49f)); Box(mesh, -2.4f, 5, -1.6f, Height, new Color(.47f, .54f, .62f));
            for (int i = 0; i < floors; i++)
            {
                float low = 5 + i * (Height - 5) / floors, high = 5 + (i + 1) * (Height - 5) / floors; var color = i % 2 == 0 ? Orange : Light; var shade = Color.Lerp(color, Dark, .28f);
                Bar(mesh, left, low, right, high, .32f, shade); Bar(mesh, right, low, left, high, .32f, shade);
                Bar(mesh, left, low, left, high, .75f, color); Bar(mesh, right, low, right, high, .75f, shade);
                Box(mesh, left - 1.4f, high - .5f, right + 1.4f, high + .3f, Steel);
            }
            // Lift cabin, roof crane and lightning rod.
            Box(mesh, -2, 40, 2, 45, new Color(.98f, .77f, .2f)); Box(mesh, -1.3f, 41.8f, 1.3f, 44, new Color(.2f, .42f, .6f));
            Box(mesh, -11, Height, 11, Height + 2.4f, Dark); Box(mesh, -5, Height + 2.4f, 5, Height + 7, Light); Box(mesh, -5, Height + 5.8f, 5, Height + 7, Blue);
            Bar(mesh, -4, Height + 8, 27, Height + 8, .7f, Orange); Bar(mesh, -4, Height + 8, 0, Height + 14, .3f, Steel); Bar(mesh, 0, Height + 14, 26, Height + 8.4f, .2f, Steel); Bar(mesh, 24, Height + 8, 24, Height + 1, .12f, Dark);
            Bar(mesh, 0, Height + 7, 0, Height + 27, .25f, Light); mesh.Disc(0, Height + 27, .8f, 1, new Color(1, .28f, .22f), 10);
            Arm(mesh, 23, false); Arm(mesh, 46, false); Arm(mesh, 66, true);
        }

        // Walkway to the rocket; the highest one has a white room for the crew.
        private static void Arm(ShapeMesh mesh, float y, bool room)
        {
            float end = Rocket - 4.2f;
            Box(mesh, 9, y, end, y + .7f, Steel); Box(mesh, 9, y + 3.4f, end, y + 3.9f, Light);
            for (float x = 9; x < end - 2; x += 4.3f) { Bar(mesh, x, y + .5f, x + 4.1f, y + 3.6f, .18f, Orange); Bar(mesh, x, y + .5f, x, y + 3.6f, .16f, Steel); }
            Bar(mesh, 9.5f, y - 6, 21, y, .3f, Dark);
            if (room) { Box(mesh, end - 7, y - .4f, end, y + 5.2f, Light); Box(mesh, end - 7, y + 4.4f, end, y + 5.2f, Blue); for (int i = 0; i < 3; i++) mesh.Disc(end - 5.6f + i * 2.1f, y + 2.5f, .62f, 1, new Color(.18f, .42f, .62f), 10); }
            else { Box(mesh, end - 1.2f, y - .4f, end, y + 4.3f, Orange); }
        }

        private static void WaterTower(ShapeMesh mesh, float x)
        {
            Foot(mesh, x - 9, x + 9);
            for (int i = -1; i <= 1; i++) Bar(mesh, x + i * 6.5f, 0, x + i * 4, 30, .5f, i == 0 ? Dark : Steel);
            Bar(mesh, x - 6, 6, x + 4.8f, 20, .22f, Steel); Bar(mesh, x + 6, 6, x - 4.8f, 20, .22f, Steel);
            mesh.Disc(x, 36, 9.5f, .86f, new Color(.8f, .85f, .9f), 26); mesh.Disc(x - 2.4f, 38, 5.6f, .8f, Light, 20); Box(mesh, x - 9.4f, 34.8f, x + 9.4f, 37, Blue); mesh.Disc(x, 44.4f, 1.6f, .7f, Orange, 12);
        }

        private static void Bunker(ShapeMesh mesh, float x)
        {
            Foot(mesh, x - 1.5f, x + 31.5f);
            mesh.Quad(new Vector2(x, 0), new Vector2(x + 3, 7), new Vector2(x + 27, 7), new Vector2(x + 30, 0), new Color(.78f, .82f, .86f)); Box(mesh, x + 3, 6.2f, x + 27, 7.4f, Blue);
            for (int i = 0; i < 4; i++) Box(mesh, x + 5 + i * 5.4f, 3, x + 9 + i * 5.4f, 5.2f, i == 1 ? new Color(1, .86f, .45f) : new Color(.2f, .4f, .56f));
            Bar(mesh, x + 22, 7, x + 22, 13, .25f, Dark); mesh.Disc(x + 23, 15, 3.4f, .8f, Light, 16); mesh.Disc(x + 23.8f, 15.4f, 2.3f, .75f, Steel, 14); Bar(mesh, x + 23.5f, 15.2f, x + 27, 17, .14f, Dark);
        }

        private static void Foot(ShapeMesh mesh, float left, float right)
        {
            Box(mesh, left + .8f, -4.5f, right - .8f, -.8f, new Color(.4f, .45f, .52f)); Box(mesh, left, -1.1f, right, .35f, new Color(.72f, .76f, .8f)); Box(mesh, left, -1.4f, right, -1.1f, Dark);
        }
        private static void Box(ShapeMesh mesh, float left, float bottom, float right, float top, Color color) =>
            mesh.Quad(new Vector2(left, bottom), new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom), color);
        private static void Bar(ShapeMesh mesh, float x, float y, float endX, float endY, float half, Color color)
        {
            var a = new Vector2(x, y); var b = new Vector2(endX, endY); var along = (b - a).normalized; var side = new Vector2(-along.y, along.x) * half;
            mesh.Quad(a - side, a + side, b + side, b - side, color);
        }
    }
}
