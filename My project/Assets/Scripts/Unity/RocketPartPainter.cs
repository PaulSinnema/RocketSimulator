using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    // One set of part pictures for the builder, the menu and the flight.
    internal static class RocketPartPainter
    {
        private const int Shroud = 100;
        private static readonly Dictionary<int, Texture2D> pictures = new Dictionary<int, Texture2D>();
        private static readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
        private static readonly Color Clear = new Color(0, 0, 0, 0), Dark = new Color(.16f, .19f, .23f), Orange = new Color(.95f, .45f, .16f), Blue = new Color(.2f, .4f, .6f);

        // Bottom centre of the rocket is at basePoint; zoom is pixels per metre.
        public static void DrawParts(List<BuildPart> parts, Vector2 basePoint, float zoom)
        {
            RocketLayout.Fit(parts);
            // Side boosters are drawn on both sides, behind the rocket.
            foreach (var mirror in new RocketDesignEditor(parts, false).Mirrors())
            {
                var rect = PartRect(mirror.Key, basePoint, zoom); rect.x += (float)(mirror.Value - mirror.Key.X) * zoom;
                GUI.DrawTexture(rect, Picture(mirror.Key.Kind, Variant(mirror.Key)));
            }
            foreach (var part in parts) if (RocketLayout.IsPair(part.Kind)) GUI.DrawTexture(PartRect(part, basePoint, zoom), Picture(part.Kind, part.Value));
            foreach (var part in parts) if (!RocketLayout.IsPair(part.Kind)) GUI.DrawTexture(PartRect(part, basePoint, zoom), Picture(part.Kind, Variant(part)));
            // A separator reaches around the engine that stands on it.
            foreach (var separator in parts)
            {
                if (separator.Kind != PartKind.Separator) continue;
                var engine = parts.Find(p => p.Kind == PartKind.Engine && Mathf.Abs((float)(p.X - separator.X)) < .01f && Mathf.Abs((float)(p.Bottom - separator.Top)) < .01f);
                if (engine == null) continue;
                float width = ShroudWidth(engine.Value) * zoom, height = (float)engine.Height * zoom;
                GUI.DrawTexture(new Rect(basePoint.x + (float)engine.X * zoom - width / 2, basePoint.y - (float)engine.Top * zoom, width, height), Picture((PartKind)Shroud, engine.Value));
            }
        }

        // A covered parachute is a straight box, so the part above fits on it.
        private static int Variant(BuildPart part) => part.Kind == PartKind.Parachute && part.Covered ? 1 : part.Value;

        public static Rect PartRect(BuildPart part, Vector2 basePoint, float zoom) => new Rect(
            basePoint.x + (float)(part.X - part.Width / 2) * zoom, basePoint.y - (float)part.Top * zoom, (float)part.Width * zoom, (float)part.Height * zoom);

        // Adds the parts of a section to a flying rocket, in metres.
        public static void AddSprites(Transform root, RocketSection section, float bottom)
        {
            foreach (var part in section.Parts)
                // Legs move, so they are drawn by LegsView.
                if (part.Kind != PartKind.Legs) AddSprite(root, part, 0, bottom, RocketLayout.IsPair(part.Kind) ? 0 : 1);
            if (section.CoveredEngine >= 0)
                AddSprite(root, "Trapmantel", (PartKind)Shroud, section.CoveredEngine, bottom + (float)(section.Height + RocketLayout.HeightOf(PartKind.Engine, section.CoveredEngine) / 2), 3, ShroudWidth(section.CoveredEngine));
        }
        public static void AddBooster(Transform root, SideBooster booster, float x, float bottom)
        {
            foreach (var part in booster.Parts) AddSprite(root, part, x, bottom, 0);
        }
        private static void AddSprite(Transform root, BuildPart part, float x, float bottom, int order) =>
            AddSprite(root, RocketLayout.NameOf(part.Kind, part.Value), part.Kind, Variant(part), bottom + (float)(part.Bottom + part.Height / 2), order, (float)part.Width, x);
        private static void AddSprite(Transform root, string name, PartKind kind, int value, float y, int order, float width, float x = 0)
        {
            int key = (int)kind * 100 + value;
            if (!sprites.TryGetValue(key, out var sprite) || sprite == null)
            {
                var picture = Picture(kind, value);
                sprites[key] = sprite = Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(.5f, .5f), picture.height / Height(kind, value));
            }
            var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(x, y, 0);
            go.transform.localScale = new Vector3(width / Width(kind, value), 1, 1);
            var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = order;
        }

        private static float ShroudWidth(int engine) => Mathf.Max(4.7f, (float)RocketDesign.Engines[engine].Width + .4f);
        private static float Width(PartKind kind, int value) => (int)kind == Shroud ? ShroudWidth(value) : (float)RocketLayout.WidthOf(kind, value);
        private static float Height(PartKind kind, int value) => (float)RocketLayout.HeightOf((int)kind == Shroud ? PartKind.Engine : kind, value);

        // Pictures are drawn once, lit from the left.
        public static Texture2D Picture(PartKind kind, int value)
        {
            int key = (int)kind * 100 + value;
            if (pictures.TryGetValue(key, out var picture) && picture != null) return picture;
            float width = Width(kind, value), height = Height(kind, value);
            float density = Mathf.Clamp(520 / Mathf.Max(width, height), 24, 64);
            int columns = Mathf.RoundToInt(width * density), rows = Mathf.RoundToInt(height * density);
            var pixels = new Color32[columns * rows];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                    pixels[row * columns + column] = Pixel(kind, value, (column + .5f) / columns * width - width / 2, (row + .5f) / rows * height, width, height, density);
            picture = new Texture2D(columns, rows, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            picture.SetPixels32(pixels); picture.Apply(true);
            pictures[key] = picture;
            return picture;
        }

        // Colour at x metres from the centre and y metres above the bottom.
        private static Color Pixel(PartKind kind, int value, float x, float y, float width, float height, float density)
        {
            switch (kind)
            {
                case PartKind.Tank: return Tank(value, x, y, height, density);
                case PartKind.Engine: return RocketDesign.Engines[value].Solid ? SolidBooster(x, y, width, height, density) : Engine(x, y, width, height, density, RocketDesign.Engines[value].SeaLevel < 1);
                case PartKind.Capsule: return Capsule(x, y, height, density);
                case PartKind.Nose: return Nose(x, y, width, height, density);
                case PartKind.HeatShield: return HeatShield(x, y, width, height, density);
                case PartKind.Parachute: return Parachute(value == 1, x, y, width, height, density);
                case PartKind.Fins: return Fins(value, x, y, height, density);
                case PartKind.SideSeparator: return SideSeparator(x, y, width, height, density);
                case PartKind.FuelLine: return FuelLine(x, y, width, height, density);
                case PartKind.Thruster: return Thruster(x, y, height, density);
                case PartKind.Legs: return FoldedLegs(x, y, height, density);
                case PartKind.Separator: return Separator(x, y, width, height, density);
                default: return Truss(x, y, width, height, density);
            }
        }

        private static Color Tank(int value, float x, float y, float height, float density)
        {
            float half = 2.25f, fromEnd = Mathf.Min(y, height - y);
            if (fromEnd < .2f) half -= .2f - Mathf.Sqrt(Mathf.Max(0, .04f - (.2f - fromEnd) * (.2f - fromEnd)));
            var color = new Color(.87f, .9f, .93f);
            if (y < .55f) color = Blue;
            float band = height * .74f;
            if (Mathf.Abs(y - band) < .24f) color = Orange;
            else if (height > 6 && Mathf.Abs(y - band + .5f) < .08f) color = Dark;
            // Dark roll markings make long tanks look less bare.
            if (value >= 3 && y > height * .82f && y < height * .9f && x < 0) color = Dark;
            int sheets = Mathf.Max(1, Mathf.RoundToInt(height / 3.4f)); float sheet = height / sheets, seam = Mathf.Abs(Mathf.Repeat(y + sheet / 2, sheet) - sheet / 2);
            if (seam < .035f && fromEnd > .1f) color *= .72f;
            else if (Mathf.Abs(seam - .16f) < .035f && Mathf.Abs(Mathf.Repeat(x, .3f) - .15f) < .035f) color *= .78f;
            if (Mathf.Abs(x - 1.25f) < .13f && fromEnd > .5f) color = Color.Lerp(color, new Color(.55f, .6f, .66f), .8f) * (x < 1.22f ? 1.12f : .85f);
            if (fromEnd < .13f) color *= .8f;
            return Solid(color, x, half, density);
        }

        private static Color Engine(float x, float y, float width, float height, float density, bool vacuum)
        {
            float level = y / height;
            if (level > .86f)
            {
                var plate = new Color(.56f, .6f, .65f);
                if (Mathf.Abs(Mathf.Repeat(x, .34f) - .17f) < .05f && level > .91f && level < .95f) plate *= .6f;
                return Solid(plate, x, width * (level > .95f ? .4f : .33f), density);
            }
            if (level > .58f)
            {
                // Combustion chamber with pipes on both sides.
                var chamber = Solid(new Color(.5f, .47f, .44f) * (Mathf.Repeat(y, .32f) < .06f ? .7f : 1), x, width * Mathf.Lerp(.15f, .21f, Mathf.Sin((level - .58f) / .28f * Mathf.PI)), density);
                float pipe = Mathf.Abs(Mathf.Abs(x) - width * (.26f + .03f * Mathf.Sin(level * 22)));
                if (chamber.a < .5f && pipe < width * .025f) return Shade(new Color(.72f, .5f, .32f), (pipe / (width * .025f)) * Mathf.Sign(x));
                return chamber;
            }
            // Vacuum engines have a wide bell with a blue edge.
            float open = 1 - level / .58f, half = width * Mathf.Lerp(.13f, .5f, Mathf.Pow(open, vacuum ? .42f : .62f));
            var metal = Color.Lerp(new Color(.62f, .43f, .3f), new Color(.29f, .32f, .37f), Mathf.Clamp01(open * 1.8f));
            if (Mathf.Repeat(y, .42f) < .07f) metal *= 1.35f;
            if (vacuum) metal = Color.Lerp(metal, new Color(.45f, .5f, .58f), .55f);
            if (vacuum && y > .3f && y < .75f) metal = new Color(.25f, .6f, .85f);
            if (y < .16f) metal = new Color(.72f, .76f, .8f);
            return Solid(metal, x, half, density);
        }

        // Solid booster: ribbed white segments above a short nozzle.
        private static Color SolidBooster(float x, float y, float width, float height, float density)
        {
            const float skirt = 1.7f;
            if (y < skirt)
            {
                float open = 1 - y / skirt; var metal = y < .14f ? new Color(.72f, .76f, .8f) : new Color(.33f, .35f, .39f) * (Mathf.Repeat(y, .4f) < .07f ? 1.3f : 1);
                return Solid(metal, x, width * Mathf.Lerp(.22f, .4f, open), density);
            }
            float up = y - skirt, body = height - skirt, piece = body / 4, seam = Mathf.Abs(Mathf.Repeat(up + piece / 2, piece) - piece / 2);
            var color = new Color(.93f, .94f, .95f);
            if (up < .7f) color = Dark;
            else if (seam < .16f) color = new Color(.55f, .6f, .66f);
            else if (up > body * .86f) color = Orange;
            else if (Mathf.Abs(up - body * .62f) < .5f && Mathf.Repeat(x - up * .9f, 1.1f) < .55f) color = Orange;
            if (Mathf.Abs(seam - .2f) < .035f) color *= .75f;
            float half = width / 2, fromTop = height - y; if (fromTop < .2f) half -= .2f - Mathf.Sqrt(Mathf.Max(0, .04f - (.2f - fromTop) * (.2f - fromTop)));
            return Solid(color, x, half, density);
        }

        // White ribbed clamps, like the separator between two stages.
        private static Color SideSeparator(float x, float y, float width, float height, float density)
        {
            float outward = Mathf.Abs(x) - 2.15f; if (outward < 0) return Clear;
            float span = width / 2 - 2.15f, fromEnd = Mathf.Min(y, height - y);
            var color = new Color(.97f, .98f, 1);
            if (outward > span - .16f || fromEnd < .16f) color = new Color(.8f, .84f, .88f);
            else { float rib = Mathf.Repeat(y, .34f) / .34f; color *= .55f + .45f * Mathf.Sin(rib * Mathf.PI); }
            if (x > 0) color *= .82f;
            color.a = Mathf.Clamp01((width / 2 - Mathf.Abs(x)) * density + .5f) * Mathf.Clamp01(fromEnd * density + .5f);
            return color;
        }

        // An orange hose with a coupling at both ends.
        private static Color FuelLine(float x, float y, float width, float height, float density)
        {
            float outward = Mathf.Abs(x) - 2.1f; if (outward < 0) return Clear;
            float span = width / 2 - 2.1f, middle = height * (.5f + .16f * Mathf.Sin(outward / span * Mathf.PI)), away = Mathf.Abs(y - middle);
            bool coupling = outward < .16f || outward > span - .16f; float half = coupling ? .36f : .2f;
            var color = coupling ? Dark : Shade(Mathf.Repeat(outward, .16f) < .04f ? Orange * .75f : Orange, -(y - middle) / half * .9f);
            color.a = Mathf.Clamp01((half - away) * density + .5f) * Mathf.Clamp01((width / 2 - Mathf.Abs(x)) * density + .5f);
            return color;
        }

        // A block with three small nozzles: up, down and outward.
        private static Color Thruster(float x, float y, float height, float density)
        {
            float outward = Mathf.Abs(x) - 2.1f, up = y - height / 2; if (outward < 0) return Clear;
            float block = Mathf.Min(.42f - outward, .3f - Mathf.Abs(up));
            float along = Mathf.Abs(up) - .3f, bell = along > 0 && along < .32f ? .09f + .3f * along - Mathf.Abs(outward - .22f) : -1;
            float side = outward - .42f, nozzle = side > 0 && side < .36f ? .09f + .3f * side - Mathf.Abs(up) : -1;
            float inside = Mathf.Max(block, Mathf.Max(bell, nozzle));
            var color = block >= Mathf.Max(bell, nozzle) ? Mathf.Abs(up) < .07f ? Orange : new Color(.9f, .93f, .96f) : new Color(.38f, .42f, .48f);
            if (x > 0) color *= .8f;
            color.a = Mathf.Clamp01(inside * density + .5f);
            return color;
        }

        private static Color FoldedLegs(float x, float y, float height, float density)
        {
            float outward = Mathf.Abs(x) - 2.2f; if (outward < 0) return Clear;
            float half = Mathf.Lerp(.42f, .2f, y / height), away = Mathf.Abs(outward - .42f);
            var color = y < .5f ? Dark : y > height - .45f ? Orange : new Color(.86f, .89f, .93f);
            if (y > .5f && Mathf.Abs(Mathf.Repeat(y, 1.3f) - .65f) < .05f) color *= .7f;
            if (y < .5f) half = .62f;
            color = Shade(color, Mathf.Clamp((outward - .42f) / half * Mathf.Sign(x), -1, 1));
            color.a = Mathf.Clamp01((half - away) * density + .5f) * Mathf.Clamp01((height - y) * density + .5f);
            return color;
        }

        private static Color Capsule(float x, float y, float height, float density)
        {
            float level = y / height, half = Mathf.Lerp(2.15f, (float)RocketLayout.CapsuleTopWidth / 2, Mathf.Pow(Mathf.Clamp01((level - .12f) / .88f), 1.5f));
            var color = new Color(.9f, .89f, .84f);
            if (level < .07f) color = Dark;
            else if (level > .94f) color = new Color(.5f, .55f, .6f);
            else if (level > .1f && level < .14f) color = Orange;
            else if (Mathf.Abs(level - .42f) < .006f || Mathf.Abs(level - .8f) < .006f) color *= .7f;
            var result = Solid(color, x, half, density);
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * .525f, distance = Mathf.Sqrt((x - cx) * (x - cx) + (y - height * .61f) * (y - height * .61f));
                if (distance > .44f) continue;
                var glass = Color.Lerp(new Color(.05f, .13f, .22f), new Color(.3f, .62f, .85f), Mathf.Clamp01(.5f + (y - height * .61f - x + cx)));
                result = Color.Lerp(distance < .31f ? glass : new Color(.4f, .45f, .5f), result, Mathf.Clamp01((distance - .42f) * density + .5f));
            }
            // Door.
            if (level > .19f && level < .38f && Mathf.Abs(Mathf.Abs(x) - .55f) < .03f || (Mathf.Abs(level - .19f) < .005f || Mathf.Abs(level - .38f) < .005f) && Mathf.Abs(x) < .55f) result = Darken(result, .65f);
            return result;
        }

        private static Color Nose(float x, float y, float width, float height, float density)
        {
            float level = y / height, half = width / 2 * Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(level, 1.7f)), .85f);
            var color = level > .8f ? Orange : new Color(.86f, .89f, .92f);
            if (y < .16f || Mathf.Abs(level - .4f) < .035f / height) color *= .75f;
            return Solid(color, x, half, density);
        }

        private static Color HeatShield(float x, float y, float width, float height, float density)
        {
            float side = x / (width / 2), lower = height * .55f * side * side;
            var color = Color.Lerp(new Color(.2f, .11f, .08f), new Color(.55f, .33f, .2f), y / height);
            if (y > height * .8f) color = new Color(.5f, .54f, .58f);
            else if (Mathf.Repeat(x + 4, .42f) < .05f) color *= .6f;
            var result = Solid(color, x, width / 2, density);
            result.a *= Mathf.Clamp01((y - lower) * density + .5f);
            return result;
        }

        private static Color Parachute(bool covered, float x, float y, float width, float height, float density)
        {
            float half = covered ? width / 2 : width / 2 * Mathf.Sqrt(Mathf.Max(0, 1 - .8f * Mathf.Pow(y / height, 3)));
            bool stripe = Mathf.Repeat(Mathf.Asin(Mathf.Clamp(x / half, -1, 1)) * 2.2f + .5f, 2) < 1;
            var color = y < .16f ? new Color(.4f, .45f, .5f) : stripe ? Orange : new Color(.95f, .95f, .93f);
            return Solid(color, x, half, density);
        }

        private static Color Fins(int value, float x, float y, float height, float density)
        {
            float span = (float)RocketLayout.FinWidth(value), outward = (Mathf.Abs(x) - 2.25f) / span;
            if (outward < 0 || outward > 1) return Clear;
            float top = height * (1 - .72f * outward), low = .3f * outward;
            var color = Color.Lerp(new Color(.34f, .52f, .7f), new Color(.2f, .33f, .48f), x > 0 ? .75f : outward * .5f);
            if (top - y < .22f) color = Orange * (x > 0 ? .8f : 1);
            else if (outward < .1f || Mathf.Abs(y - 1.1f) < .035f) color *= .7f;
            color.a = Mathf.Clamp01((top - y) * density * .5f + .5f) * Mathf.Clamp01((y - low) * density + .5f);
            return color;
        }

        // White line with ribs.
        private static Color Separator(float x, float y, float width, float height, float density)
        {
            float fromEnd = Mathf.Min(y, height - y);
            var color = new Color(.97f, .98f, 1);
            if (fromEnd > .15f) { float rib = Mathf.Repeat(x + 9, .36f) / .36f; color *= .58f + .42f * Mathf.Sin(rib * Mathf.PI); }
            else if (fromEnd > .11f) color *= .6f;
            color.a = 1;
            return Solid(color, x, width / 2, density);
        }

        // Open white frame around the engine above a separator.
        private static Color Truss(float x, float y, float width, float height, float density)
        {
            float half = width / 2, bay = width / 3, u = Mathf.Repeat(x + half, bay) / bay, level = y / height;
            float slope = Mathf.Min(Mathf.Abs(u - level), Mathf.Abs(u - 1 + level)) * bay;
            float edge = Mathf.Min(Mathf.Min(half - Mathf.Abs(x), Mathf.Abs(u < .5f ? u : 1 - u) * bay), Mathf.Min(y, height - y));
            float cover = Mathf.Max(Mathf.Clamp01((.09f - slope) * density + .5f), Mathf.Clamp01((.13f - edge) * density + .5f));
            var color = Shade(new Color(.95f, .97f, 1), x / half); color.a = cover;
            return color;
        }

        // A round body with half the given width, lit from the left.
        private static Color Solid(Color color, float x, float half, float density)
        {
            if (half <= 0) return Clear;
            var shaded = Shade(color, Mathf.Clamp(x / half, -1, 1));
            shaded.a = Mathf.Clamp01((half - Mathf.Abs(x)) * density + .5f);
            return shaded;
        }
        private static Color Shade(Color color, float side)
        {
            float front = Mathf.Sqrt(Mathf.Max(0, 1 - side * side)), light = Mathf.Max(0, front * .86f - side * .5f);
            var shaded = Darken(color, .38f + .68f * light);
            return Color.Lerp(shaded, Color.white, .45f * Mathf.Pow(light, 26));
        }
        private static Color Darken(Color color, float factor) => new Color(Mathf.Clamp01(color.r * factor), Mathf.Clamp01(color.g * factor), Mathf.Clamp01(color.b * factor), color.a > 0 ? color.a : 1);
    }
}
