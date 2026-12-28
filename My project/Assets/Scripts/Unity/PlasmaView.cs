using System;
using System.Collections.Generic;
using UnityEngine;

namespace RocketSim.Unity
{
    // Burning air around a falling body: flat, bright layers like the rest of the game.
    internal static class PlasmaView
    {
        private static readonly Color[] Layers = { new Color(.62f, .1f, .42f, .4f), new Color(.93f, .2f, .12f, .62f), new Color(1, .5f, .1f, .85f), new Color(1, .8f, .28f, .95f), new Color(1, .97f, .82f, 1) };

        // The hull is given in metres; flow is the direction in which the body moves.
        public static void Draw(ShapeMesh mesh, List<Vector2> hull, Vector2 flow, float intensity, float time)
        {
            mesh.Clear();
            var side = new Vector2(-flow.y, flow.x);
            float front = float.MinValue, back = float.MaxValue, left = float.MaxValue, right = float.MinValue;
            foreach (var point in hull)
            {
                float along = Vector2.Dot(point, flow), across = Vector2.Dot(point, side);
                front = Mathf.Max(front, along); back = Mathf.Min(back, along); left = Mathf.Min(left, across); right = Mathf.Max(right, across);
            }
            float half = (right - left) / 2, middle = (left + right) / 2, strength = Mathf.Sqrt(Mathf.Clamp01(intensity)), grow = .45f + .55f * strength;
            float tail = (12 + 1.1f * half + .35f * (front - back) + 38 * strength) * grow;
            for (int i = 0; i < Layers.Length; i++)
            {
                float outside = 1 - i / (float)Layers.Length; var color = Layers[i]; color.a *= Mathf.Clamp01(strength * 1.6f);
                Flame(mesh, flow, side, front, back, middle, half + 3.6f * outside * grow, (1.1f + 4.2f * outside) * grow, tail * (.3f + .7f * outside), color, time, i);
            }
            Sparks(mesh, flow, side, front, middle, half + 2.5f, tail * 1.25f + front - back, strength, time);
        }

        // One layer: round in front, flickering tongues behind.
        private static void Flame(ShapeMesh mesh, Vector2 flow, Vector2 side, float front, float back, float middle, float half, float nose, float tail, Color color, float time, int seed)
        {
            const int bow = 14, rows = 26;
            var tip = flow * (front + nose) + side * middle; int previous = mesh.Vertex(tip.x, tip.y, color); mesh.Vertex(tip.x, tip.y, color);
            for (int i = 1; i <= bow + rows; i++)
            {
                float along, width, sway = 0, fade = 1;
                if (i <= bow) { float a = i / (float)bow * Mathf.PI / 2; along = front - nose * .6f + nose * 1.6f * Mathf.Cos(a); width = half * Mathf.Sin(a); }
                else
                {
                    float t = (i - bow) / (float)rows, start = front - nose * .6f; along = Mathf.Lerp(start, back - tail, t);
                    float behind = Mathf.Clamp01((back + (front - back) * .25f - along) / (tail + (front - back) * .25f));
                    width = half * Mathf.Pow(Mathf.Max(0, 1 - behind), .75f) * (1 + .13f * behind * Mathf.Sin(along * .55f + time * 23 + seed * 2.1f));
                    sway = half * .28f * behind * Mathf.Sin(along * .16f + time * 9 + seed * 1.3f); fade = 1 - .75f * behind * behind;
                }
                var c = color; c.a *= fade; var center = flow * along + side * (middle + sway);
                float ragged = 1 + .06f * Mathf.Sin(i * 2.7f + time * 31 + seed);
                var a1 = center - side * (width * ragged); var b1 = center + side * (width / ragged);
                int next = mesh.Vertex(a1.x, a1.y, c); mesh.Vertex(b1.x, b1.y, c);
                mesh.Triangle(previous, next, previous + 1); mesh.Triangle(previous + 1, next, next + 1); previous = next;
            }
        }

        private static void Sparks(ShapeMesh mesh, Vector2 flow, Vector2 side, float front, float middle, float half, float length, float strength, float time)
        {
            int count = (int)(26 * strength);
            for (int i = 0; i < count; i++)
            {
                float seed = Mathf.Repeat(Mathf.Sin(i * 12.99f) * 437.5f, 1), life = Mathf.Repeat(time * (1.1f + seed) + seed * 7, 1);
                float across = (Mathf.Repeat(seed * 57.3f, 1) * 2 - 1) * half * (1 + .7f * life), size = (.35f + .5f * seed) * (1 - life);
                var center = flow * (front - life * length) + side * (middle + across); var along = flow * size * 3.2f; var wide = side * size * .55f;
                mesh.Quad(center + along, center + wide, center - along, center - wide, new Color(1, .86f, .5f, .95f * (1 - life * life)));
            }
        }
    }
}
