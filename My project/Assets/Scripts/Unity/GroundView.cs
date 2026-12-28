using System;
using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;
using Terrain = RocketSim.Core.Terrain;

namespace RocketSim.Unity
{
    // Draws the ground from close by up to far in space: grass, desert, moving sea or moon.
    internal sealed class GroundView
    {
        private struct Drop { public double S; public float Y, Side, Rise, Size, Age, Life; }
        private struct Ripple { public double S; public float Age, Strength; }
        private const double PatchStep = 100;
        private const int MaxColumns = 720;
        private static readonly Color GrassTop = new Color(.4f, .66f, .3f), DesertTop = new Color(.92f, .76f, .48f), MoonTop = new Color(.74f, .75f, .79f), SeaTop = new Color(.1f, .36f, .56f),
            GrassSoil = new Color(.43f, .3f, .2f), DesertSoil = new Color(.74f, .54f, .32f), MoonSoil = new Color(.5f, .51f, .56f), SeaDeep = new Color(.05f, .22f, .4f),
            GrassRock = new Color(.24f, .17f, .12f), DesertRock = new Color(.42f, .28f, .17f), MoonRock = new Color(.2f, .2f, .24f), SeaBottom = new Color(.02f, .08f, .19f);
        private readonly double unitsPerMeter;
        private readonly Transform root;
        private readonly ShapeMesh sea, soil, small, detail, water, spray;
        private readonly List<Drop> drops = new List<Drop>();
        private readonly List<Ripple> ripples = new List<Ripple>();
        private double patch, detailPatch = double.NaN, time;
        private bool patchIsEarth, patchIsWide;
        private float waveStep;

        public GroundView(double unitsPerMeter)
        {
            this.unitsPerMeter = unitsPerMeter;
            root = new GameObject("Grond").transform;
            sea = Layer("Diepe zee", .002f, 0); soil = Layer("Bodem", 0, 0); small = Layer("Gras en stenen", -.004f, 0); detail = Layer("Begroeiing", -.005f, 0); water = Layer("Zee", -.25f, 5); spray = Layer("Opspattend water", -.26f, 6);
        }
        private ShapeMesh Layer(string name, float depth, int order)
        {
            var layer = new ShapeMesh(name, order);
            layer.Transform.SetParent(root, false); layer.Transform.localPosition = new Vector3(0, 0, depth);
            return layer;
        }

        // The centre is relative to the camera, in view units; zoom is half the height of the view.
        public void Update(bool visible, bool earth, double centerX, double centerY, double radius, double spin, float zoom, float aspect, float seconds, double seaTime)
        {
            time = seaTime; Animate(seconds);
            float halfHeight = (float)(zoom / unitsPerMeter);
            // Far away the whole planet is small and its picture is enough.
            float rim = 1 - Blend(halfHeight, 2 * radius, 8 * radius);
            double distance = Math.Sqrt(centerX * centerX + centerY * centerY) / unitsPerMeter, reach = halfHeight * Math.Sqrt(1 + aspect * aspect);
            visible &= rim > 0 && distance - radius < reach * 1.1 + 500;
            root.gameObject.SetActive(visible);
            if (!visible) return;
            double angle = Math.Atan2(centerX, -centerY) - spin; angle = Math.Atan2(Math.Sin(angle), Math.Cos(angle));
            double camera = -angle * radius, place = Math.Round(camera / PatchStep) * PatchStep, turn = spin - place / radius;
            root.localPosition = new Vector3((float)(centerX - Math.Sin(turn) * radius * unitsPerMeter), (float)(centerY + Math.Cos(turn) * radius * unitsPerMeter), -.09f);
            root.localRotation = Quaternion.Euler(0, 0, (float)(turn * 180 / Math.PI)); root.localScale = new Vector3((float)unitsPerMeter, (float)unitsPerMeter, 1);
            // Small things fade away one after another while zooming out.
            float grass = 1 - Blend(halfHeight, 350, 900), trees = 1 - Blend(halfHeight, 2500, 7000); bool wide = halfHeight > 700;
            small.Fade(grass); detail.Fade(trees);
            patch = place;
            if (trees <= 0) detailPatch = double.NaN;
            else if (place != detailPatch || earth != patchIsEarth || wide != patchIsWide) { detailPatch = place; patchIsEarth = earth; patchIsWide = wide; DrawDetail(earth, radius); }
            DrawSurface(earth, reach > radius ? Math.PI * radius : Math.Max(120, Math.Asin(reach / radius) * radius + PatchStep), halfHeight, radius, rim);
            DrawSpray();
        }

        // Height of the sea at a place, without waves too short to draw; ripples run away from every splash.
        public float WaveHeight(double s)
        {
            float height = (float)(SeaWaves.Strength(s) * SeaWaves.Height(s, time, waveStep * 3));
            foreach (var ripple in ripples)
            {
                float away = Mathf.Abs((float)(s - ripple.S)), front = ripple.Age * 14;
                if (away > front + 25) continue;
                float fade = Mathf.Exp(-ripple.Age * .32f) * Mathf.Clamp01((front + 25 - away) / 25) * Mathf.Exp(-Mathf.Max(0, front - away) / 45);
                height += ripple.Strength * 1.5f * fade * Mathf.Sin((away - front) * .22f);
            }
            return height;
        }
        public void Splash(double s, float strength)
        {
            strength = Mathf.Clamp(strength, .15f, 2.2f);
            ripples.Add(new Ripple { S = s, Strength = strength });
            int count = (int)(110 + 170 * strength);
            for (int i = 0; i < count; i++)
            {
                float side = UnityEngine.Random.Range(-1f, 1f), rise = UnityEngine.Random.Range(.25f, 1f);
                drops.Add(new Drop { S = s + side * 3, Side = side * (5 + 15 * strength), Rise = rise * (9 + 19 * strength) * (1.15f - .5f * Mathf.Abs(side)), Size = UnityEngine.Random.Range(.18f, .6f) * (.7f + .6f * strength), Life = 7 });
            }
        }
        // Foam next to something that floats and moves.
        public void Foam(double s, float amount)
        {
            if (UnityEngine.Random.value > amount || drops.Count > 900) return;
            drops.Add(new Drop { S = s + UnityEngine.Random.Range(-4f, 4f), Side = UnityEngine.Random.Range(-2f, 2f), Rise = UnityEngine.Random.Range(1f, 3.5f), Size = UnityEngine.Random.Range(.2f, .55f), Life = 2 });
        }
        public void Clear() { drops.Clear(); ripples.Clear(); }

        private void Animate(float seconds)
        {
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var ripple = ripples[i]; ripple.Age += seconds; ripples[i] = ripple;
                if (ripple.Age > 14) ripples.RemoveAt(i);
            }
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var drop = drops[i]; drop.Age += seconds; drop.Rise -= 9.8f * seconds; drop.Y += drop.Rise * seconds; drop.S += drop.Side * seconds; drops[i] = drop;
                if (drop.Age > drop.Life || drop.Y < -1.5f) drops.RemoveAt(i);
            }
        }

        private static double Wrap(double s, double circumference) => s - circumference * Math.Round(s / circumference);

        // From 0 to 1 between two sizes, evenly for the eye while zooming.
        private static float Blend(double value, double from, double to) => (float)Terrain.Smooth(Math.Log(value / from) / Math.Log(to / from));

        // Drawn hills that keep about the same size on the screen, so the land never suddenly becomes smooth.
        private static double FarHills(double s, double size, double room, bool earth)
        {
            double height = 0, far = Blend(size, 5000, 40000) * (1 + 1.4 * Blend(size, 100000, 1000000));
            if (far <= 0) return 0;
            int middle = (int)Math.Round(Math.Log(size * .3 / 1000, 2));
            for (int i = Math.Max(0, middle - 3); i <= middle + 3; i++)
            {
                double length = 1000 * Math.Pow(2, i), weight = 1 - Terrain.Smooth(Math.Abs(Math.Log(length / (size * .3), 2)) / 3);
                height += weight * .022 * Math.Sqrt(length * size) * Math.Pow(Terrain.Noise(s / length, 20 + i), 1.6) * Terrain.Smooth(room / (.6 * length));
            }
            return far * height * (earth ? Terrain.Smooth(Math.Abs(s) / (.4 * size)) : 1);
        }

        private void DrawSurface(bool earth, double halfWidth, float halfHeight, double radius, float rim)
        {
            // Fixed places for the points, so nothing trembles while moving or zooming.
            double step = Math.Pow(2, Math.Ceiling(Math.Log(2 * halfWidth / MaxColumns, 2))), circumference = 2 * Math.PI * radius; waveStep = (float)step;
            double size = Math.Min(halfHeight, .35 * radius), near = 1 - Blend(halfHeight, 12000, 90000), blur = Math.Max(300, step * 3);
            // Deep ground slowly gives way to the picture of the planet.
            float solid = rim * (1 - Blend(halfHeight, 25000, 500000));
            double turf = Math.Max(2.2, .011 * size), earthLayer = Math.Max(24, .07 * size), bottom = Math.Max(80, Math.Min(2.4 * halfHeight, .9 * radius)), extraDepth = .1 * Math.Max(0, size - 3000);
            sea.Clear(); soil.Clear(); water.Clear();
            bool wasSea = false; int columns = 0;
            for (double at = Math.Floor((patch - halfWidth) / step) * step; at < patch + halfWidth + step; at += step, columns++)
            {
                double s = Wrap(at, circumference), turn = (at - patch) / radius, sin = Math.Sin(turn), cos = Math.Cos(turn), drop = 2 * radius * Math.Sin(turn / 2) * Math.Sin(turn / 2);
                int Point(ShapeMesh mesh, double height, Color color, float alpha) { color.a *= alpha; return mesh.Vertex((float)((radius + height) * sin), (float)(height * cos - drop), color); }

                double coast = earth ? EarthSurface.CoastDistance(s) : circumference / 2 - Math.Abs(s); bool isSea = coast < 0;
                double floor = isSea ? -Terrain.SeaDepth(s) - extraDepth * (1 - Math.Exp(coast / size)) : near * (earth ? Terrain.EarthHeight(s) : Terrain.MoonHeight(s)) + FarHills(s, size, coast, earth);
                float sand = earth ? (float)EarthSurface.Sand(s, blur) : 0, deep = isSea ? 1 - (float)Math.Exp(floor / Math.Max(16, .01 * size)) : 0;
                // Deep down the kinds of rock change over a longer distance than at the surface.
                float rock = earth ? (float)EarthSurface.Desert(s, Math.Max(3000, size)) : 0, below = isSea ? (float)Terrain.Smooth(-coast / Math.Max(600, .8 * size)) : 0;
                var top = Color.Lerp(earth ? Color.Lerp(GrassTop, DesertTop, sand) : MoonTop, SeaTop, deep);
                var upper = Color.Lerp(earth ? Color.Lerp(GrassSoil, DesertSoil, Mathf.Lerp(rock, sand, .4f)) : MoonSoil, SeaDeep, Mathf.Lerp(below, deep, .4f));
                var lower = Color.Lerp(earth ? Color.Lerp(GrassRock, DesertRock, rock) : MoonRock, SeaBottom, below);
                float cover = isSea ? solid : rim, half = .5f * (cover + solid);
                // Flat bands with hard, wavy edges, like the parts and the planets.
                double wavy = .7 + .6 * Terrain.Noise(s / (5 * turf), 40), bend = .75 + .5 * Terrain.Noise(s / (2.5 * earthLayer), 41), curve = .8 + .4 * Terrain.Noise(s / (4 * earthLayer), 42);
                void Edge(double depth, Color above, Color under, float alpha) { Point(soil, Math.Max(-bottom, floor - depth), above, alpha); Point(soil, Math.Max(-bottom, floor - depth), under, alpha); }
                Point(soil, floor, Color.Lerp(top, Color.white, .3f), cover);
                Edge(.3 * turf, Color.Lerp(top, Color.white, .3f), top, cover); Edge(turf * wavy, top, Shade(top, .7f), cover); Edge(turf * (wavy + .3), Shade(top, .7f), upper, cover);
                Edge(.4 * earthLayer * bend, upper, Color.Lerp(upper, lower, .4f), half); Edge(earthLayer * curve, Color.Lerp(upper, lower, .4f), Color.Lerp(upper, lower, .75f), solid); Edge(2.2 * earthLayer * bend, Color.Lerp(upper, lower, .75f), lower, solid);
                Point(soil, -bottom - earthLayer, lower, solid);
                if (columns > 0) for (int row = 0; row < 14; row += 2) Strip(soil, (columns - 1) * 14 + row, columns * 14 + row);
                if (earth)
                {
                    double wave = Math.Max(floor, WaveHeight(at)), back = Math.Max(floor, WaveHeight(at + 21) * .8 + .5); float crest = Mathf.Clamp01(.35f + WaveHeight(at) * .4f);
                    double first = Math.Max(7, turf), second = Math.Max(20, .5 * earthLayer), third = Math.Max(48, earthLayer);
                    void Layer(ShapeMesh mesh, double from, double to, Color color, float alpha) { Point(mesh, Math.Max(floor, from), color, alpha); Point(mesh, Math.Max(floor, to), color, alpha); }
                    Layer(sea, back, -first, SeaTop, rim); Layer(sea, -first, -second, Color.Lerp(SeaTop, SeaDeep, .6f), .5f * (rim + solid)); Layer(sea, -second, -third, SeaDeep, solid); Layer(sea, -third, -bottom, SeaBottom, solid);
                    // Transparent water in front, down to the sea floor, so whatever floats is partly under water.
                    double foam = Math.Min(1, Math.Max(0, wave - floor)), line = wave - (.25 + .5 * crest) * foam; float shallow = 1 - (float)Math.Exp(Math.Min(0, floor) / 6);
                    Layer(water, wave + .35 * foam, line, new Color(.93f, .98f, 1, .5f + .45f * crest), solid); Layer(water, line, line - .9 * foam, new Color(.45f, .78f, .9f, .3f + .3f * shallow), solid);
                    Layer(water, line - .9 * foam, -first, new Color(.16f, .47f, .66f, .25f + .3f * shallow), solid); Layer(water, -first, -second, new Color(.07f, .28f, .48f, .7f), solid);
                    Layer(water, -second, -third, new Color(.03f, .15f, .3f, .85f), solid); Layer(water, -third, -bottom, new Color(.02f, .08f, .19f, .95f), solid);
                    if (columns > 0 && (isSea || wasSea))
                    {
                        for (int row = 0; row < 8; row += 2) Strip(sea, (columns - 1) * 8 + row, columns * 8 + row);
                        if (solid > 0) for (int row = 0; row < 12; row += 2) Strip(water, (columns - 1) * 12 + row, columns * 12 + row);
                    }
                }
                wasSea = isSea;
            }
            sea.Apply(); soil.Apply(); water.Apply();
        }
        private static Color Shade(Color color, float light) => new Color(color.r * light, color.g * light, color.b * light, color.a);
        private static void Strip(ShapeMesh mesh, int a, int b) { mesh.Triangle(a, b, a + 1); mesh.Triangle(a + 1, b, b + 1); }

        private void DrawSpray()
        {
            spray.Clear();
            foreach (var drop in drops)
            {
                float x = (float)(drop.S - patch); if (Mathf.Abs(x) > 6000) continue;
                float left = Mathf.Clamp01((drop.Life - drop.Age) * 2), size = drop.Size * (1 + .25f * drop.Age);
                // Drops stretch in the direction in which they move.
                spray.Disc(x, drop.Y + size * .5f, size, 1 + Mathf.Clamp01(Mathf.Abs(drop.Rise) / 25), new Color(.82f, .94f, 1, .85f * left), 10);
            }
            spray.Apply();
        }

        // Everything depends on its place only, so nothing jumps when the patch moves along.
        private void DrawDetail(bool earth, double radius)
        {
            detail.Clear(); small.Clear();
            double half = patchIsWide ? 15000 : 1800;
            for (double at = Math.Ceiling((patch - half) / 3) * 3; at < patch + half; at += 3)
            {
                double s = Wrap(at, 2 * Math.PI * radius); float kind = Chance(s, 3);
                bool plant = earth && kind < .045f;
                if (patchIsWide && !plant || earth && EarthSurface.At(s) == Ground.Ocean) continue;
                float x = (float)(at - patch), r = Chance(s, 1), q = Chance(s, 2), sand = earth ? (float)EarthSurface.Sand(s, 300) : 1;
                small.Lift = detail.Lift = (float)((earth ? Terrain.EarthHeight(s) : Terrain.MoonHeight(s)) - (double)x * x / (2 * radius));
                if (!earth) { if (kind < .2f) Stone(x, .25f + 1.5f * r * r, new Color(.5f, .51f, .56f), new Color(.8f, .81f, .85f)); continue; }
                // Everything stands in the slope, not above it.
                float slope = (float)(Terrain.EarthHeight(s + 3) - Terrain.EarthHeight(s)) / 3;
                // Grass gets thinner towards the sand.
                bool grassy = Chance(s, 12) >= sand;
                if (grassy && !patchIsWide)
                {
                    float shade = .72f + .35f * q, tall = 1 - .5f * sand;
                    for (int i = 0; i < 3; i++)
                    {
                        float bx = x + i * 1.05f + r, lean = Chance(s, 4 + i) * 1.6f - .8f, height = tall * (1 + 1.9f * Chance(s, 8 + i)), foot = (bx - x) * slope;
                        small.Triangle(new Vector2(bx - .32f, foot - .5f), new Vector2(bx + lean, foot + height), new Vector2(bx + .32f, foot - .5f), new Color(.36f * shade, .63f * shade, .27f * shade));
                    }
                }
                if (grassy && plant && !(s > -70 && s < 80)) Tree(x, 9 + 9 * r, q);
                else if (!grassy && kind < .022f && EarthSurface.CoastDistance(s) > 150) Cactus(x, -.5f, 3.5f + 3 * r, q);
                else if (!grassy && !patchIsWide && kind > .97f) Stone(x, .5f + 1.1f * r, new Color(.62f, .47f, .33f), new Color(.8f, .64f, .45f));
            }
            detail.Apply(); small.Apply();
        }
        private static float Chance(double s, int salt)
        {
            double value = Math.Sin(s * .7391 + salt * 78.233) * 43758.5453; return (float)(value - Math.Floor(value));
        }
        private void Tree(float x, float height, float tone)
        {
            var leaf = Color.Lerp(new Color(.2f, .48f, .24f), new Color(.33f, .58f, .25f), tone); var light = Color.Lerp(leaf, new Color(.75f, .9f, .45f), .3f);
            detail.Quad(new Vector2(x - .5f, -1), new Vector2(x - .35f, height * .5f), new Vector2(x + .35f, height * .5f), new Vector2(x + .5f, -1), new Color(.4f, .27f, .17f));
            if (tone < .5f)
                for (int i = 0; i < 3; i++)
                {
                    float y = height * (.25f + .22f * i), half = height * (.27f - .055f * i);
                    detail.Triangle(new Vector2(x - half, y), new Vector2(x, y + height * .38f), new Vector2(x + half, y), leaf);
                    detail.Triangle(new Vector2(x - half, y), new Vector2(x, y + height * .38f), new Vector2(x - half * .2f, y), light);
                }
            else
            {
                detail.Disc(x - height * .16f, height * .58f, height * .22f, .9f, leaf); detail.Disc(x + height * .17f, height * .6f, height * .21f, .9f, leaf);
                detail.Disc(x, height * .77f, height * .25f, .9f, leaf); detail.Disc(x - height * .07f, height * .82f, height * .15f, .85f, light);
            }
        }
        private void Cactus(float x, float y, float height, float tone)
        {
            var green = new Color(.3f, .52f, .3f); float side = tone < .5f ? -1 : 1;
            Bar(x, y, x, y + height, .5f, green); detail.Disc(x, y + height, .5f, 1, green, 8); Bar(x - .2f, y, x - .2f, y + height, .1f, new Color(.5f, .7f, .42f));
            Bar(x, y + height * .4f, x + side * 1.5f, y + height * .45f, .3f, green); Bar(x + side * 1.5f, y + height * .4f, x + side * 1.5f, y + height * .75f, .3f, green);
            Bar(x, y + height * .6f, x - side * 1.3f, y + height * .63f, .28f, green); Bar(x - side * 1.3f, y + height * .58f, x - side * 1.3f, y + height * .85f, .28f, green);
        }
        private void Bar(float x, float y, float endX, float endY, float half, Color color)
        {
            var along = new Vector2(endX - x, endY - y).normalized; var side = new Vector2(-along.y, along.x) * half; var a = new Vector2(x, y); var b = new Vector2(endX, endY);
            detail.Quad(a - side, a + side, b + side, b - side, color);
        }
        private void Stone(float x, float size, Color dark, Color light)
        {
            small.Disc(x, size * .2f, size, .7f, dark, 6); small.Disc(x - size * .2f, size * .4f, size * .6f, .6f, light, 6);
        }
    }
}
