using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    // The pictures of one engine, which swivel around the mounting at its top.
    internal sealed class EngineSprite
    {
        public readonly PlacedPart Engine;
        public readonly SpriteRenderer Glow;
        private readonly Transform body;
        private readonly Vector3 rest, mounting;
        public bool Gone => Glow == null;
        public EngineSprite(PlacedPart engine, Transform body, SpriteRenderer glow)
        {
            Engine = engine; this.body = body; Glow = glow; rest = body.localPosition;
            var top = engine.Turn(0, engine.Part.Height * .43); mounting = rest + new Vector3((float)top.X, (float)top.Y, 0);
        }
        // Radians to the right.
        public void Swivel(float angle)
        {
            var turn = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg); var place = mounting + turn * (rest - mounting);
            body.localPosition = Glow.transform.localPosition = place; body.localRotation = Glow.transform.localRotation = turn;
        }
    }

    // One set of part pictures for the builder, the menu and the flight.
    internal static class RocketPartPainter
    {
        public const string TurningWheel = "Draaiend wiel";
        private const PartKind Shroud = (PartKind)99;
        // Variants of a picture: narrow on top of the capsule, and three looks of a parachute holder.
        private const int Narrow = 10, Closed = 1, Empty = 2, Glow = 20;
        private static readonly Dictionary<int, Texture2D> pictures = new Dictionary<int, Texture2D>();
        private static readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
        private static readonly Color Clear = new Color(0, 0, 0, 0), Dark = new Color(.16f, .19f, .23f), Orange = new Color(.95f, .45f, .16f), Blue = new Color(.2f, .4f, .6f);

        // The origin of the grid is at basePoint; zoom is pixels per metre.
        public static void DrawParts(List<BuildPart> parts, Vector2 basePoint, float zoom)
        {
            RocketLayout.Fit(parts);
            foreach (var part in parts) if (RocketLayout.IsSide(part.Kind)) GUI.DrawTexture(PartRect(part, basePoint, zoom), Picture(part));
            foreach (var part in parts) if (!RocketLayout.IsSide(part.Kind)) GUI.DrawTexture(PartRect(part, basePoint, zoom), Picture(part));
            // A separator reaches around the engine that stands on it.
            foreach (var engine in parts)
                if (engine.Kind == PartKind.Engine && parts.Exists(p => p.Kind == PartKind.Separator && engine.AttachedTo(p))) GUI.DrawTexture(PartRect(engine, basePoint, zoom), Picture(Key(Shroud, engine.Value, engine)));
        }
        public static Rect PartRect(BuildPart part, Vector2 basePoint, float zoom)
        {
            float cell = (float)RocketLayout.Cell * zoom;
            return new Rect(basePoint.x + part.Column * cell, basePoint.y - part.EndRow * cell, part.Columns * cell, part.Rows * cell);
        }

        // Adds the parts of a flying piece, in metres beside the axis and above the bottom of the rocket.
        public static void AddSprites(Transform root, RocketPiece piece, float x, float bottom, List<EngineSprite> engines = null)
        {
            foreach (var part in piece.Parts)
            {
                if (engines != null && part.Part.Kind == PartKind.Engine)
                {
                    // A red-hot layer over the engine, invisible until it gets warm.
                    var glow = AddSprite(root, part, Key(PartKind.Engine, part.Part.Value + Glow, part.Part), x, bottom, 2).GetComponent<SpriteRenderer>(); glow.color = Clear;
                    engines.Add(new EngineSprite(part, AddSprite(root, part, Key(part.Part), x, bottom, 1).transform, glow));
                    continue;
                }
                // Standing legs move, so LegsView draws them.
                if (part.Part.Kind == PartKind.Wheel) { AddSprite(root, part, Key(PartKind.Wheel, 1, part.Part), x, bottom, 0); AddSprite(root, part, Key(PartKind.Wheel, 2, part.Part), x, bottom, 2).name = TurningWheel; }
                else if (part.Part.Kind != PartKind.Legs || part.Part.Rotation != 0) AddSprite(root, part, Key(part.Part), x, bottom, RocketLayout.IsSide(part.Part.Kind) ? 0 : 1);
            }
            if (piece is RocketSection section)
                foreach (var engine in section.CoveredEngines) AddSprite(root, engine, Key(Shroud, engine.Part.Value, engine.Part), x, bottom, 3);
        }
        private static GameObject AddSprite(Transform root, PlacedPart part, int key, float x, float bottom, int order)
        {
            var go = new GameObject(RocketLayout.NameOf(part.Part.Kind, part.Part.Value)); go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(x + (float)part.X, bottom + (float)part.Middle, 0);
            var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = SpriteOf(key); renderer.sortingOrder = order;
            return go;
        }
        private static Sprite SpriteOf(int key)
        {
            if (sprites.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            var picture = Picture(key); Size(key, out float width, out float height);
            return sprites[key] = Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(.5f, .5f), picture.height / (key / 2 % 4 % 2 == 0 ? height : width));
        }
        // An open parachute leaves an empty holder behind.
        public static void EmptyParachutes(Transform root)
        {
            var packed = new List<int>();
            foreach (int key in sprites.Keys) if (KindOf(key) == PartKind.Parachute && (VariantOf(key) % Narrow & Empty) == 0) packed.Add(key);
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>())
                foreach (int key in packed)
                    if (renderer.sprite == sprites[key]) { renderer.sprite = SpriteOf(key + Empty * 8); break; }
        }

        // One number for the kind, the variant, the turn and the mirroring of a picture.
        private static int Key(PartKind kind, int variant, BuildPart part) => (((int)kind * 100 + variant) * 4 + part.Rotation) * 2 + (part.Mirror ? 1 : 0);
        private static int Key(BuildPart part)
        {
            bool narrow = part.Width < RocketLayout.BodyWidth;
            return part.Kind == PartKind.Parachute ? Key(part.Kind, (part.Covered ? Closed : 0) + (narrow ? Narrow : 0), part) : Key(part.Kind, part.Value + (part.Kind == PartKind.Nose && narrow ? Narrow : 0), part);
        }
        private static PartKind KindOf(int key) => (PartKind)(key / 800);
        private static int VariantOf(int key) => key / 8 % 100;
        // Size before turning, in metres.
        private static void Size(int key, out float width, out float height)
        {
            var kind = KindOf(key); width = (float)(RocketLayout.ColumnsOf(kind, VariantOf(key) % Narrow) * RocketLayout.Cell);
            height = (float)RocketLayout.HeightOf(kind == Shroud ? PartKind.Engine : kind, VariantOf(key) % Narrow);
        }

        public static Texture2D Picture(BuildPart part) => Picture(Key(part));
        // Pictures fill the squares of a part. They are drawn once, lit from the left.
        private static Texture2D Picture(int key)
        {
            if (pictures.TryGetValue(key, out var picture) && picture != null) return picture;
            Size(key, out float width, out float height); int turn = key / 2 % 4; bool mirror = key % 2 == 1, upright = turn % 2 == 0;
            float density = Mathf.Clamp(520 / Mathf.Max(width, height), 24, 64);
            int columns = Mathf.RoundToInt((upright ? width : height) * density), rows = Mathf.RoundToInt((upright ? height : width) * density);
            var pixels = new Color32[columns * rows];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    // Turned back to the upright part.
                    float x = (column + .5f) / columns - .5f, y = (row + .5f) / rows - .5f;
                    for (int i = 0; i < turn; i++) { float old = x; x = -y; y = old; }
                    pixels[row * columns + column] = Pixel(KindOf(key), VariantOf(key), (mirror ? -x : x) * width, (y + .5f) * height, width, height, density);
                }
            picture = new Texture2D(columns, rows, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            picture.SetPixels32(pixels); picture.Apply(true);
            pictures[key] = picture;
            return picture;
        }

        // Colour at x metres from the centre and y metres above the bottom.
        private static Color Pixel(PartKind kind, int variant, float x, float y, float width, float height, float density)
        {
            float round = variant >= Narrow ? (float)RocketLayout.CapsuleTopWidth : width; int value = variant % Narrow;
            // Side parts are measured from the middle of the body beside them.
            const float body = (float)RocketLayout.BodyWidth / 2; float beside = body + x + width / 2, reach = 2 * (body + width);
            switch (kind)
            {
                case PartKind.Tank: return Tank(value, x, y, height, density);
                case PartKind.Engine when variant >= Glow: return EngineGlow(x, y, (float)RocketDesign.Engines[value].Width, height, density, RocketDesign.Engines[value].SeaLevel < 1);
                case PartKind.Engine: return Engine(x, y, (float)RocketDesign.Engines[value].Width, height, density, RocketDesign.Engines[value].SeaLevel < 1);
                case PartKind.Capsule: return Capsule(x, y, height, density);
                case PartKind.Nose: return Nose(x, y, round, height, density);
                case PartKind.HeatShield: return HeatShield(x, y, width, height, density);
                case PartKind.Parachute: return (value & Empty) != 0 ? EmptyHolder((value & Closed) != 0, x, y, round, height, density) : Parachute((value & Closed) != 0, x, y, round, height, density);
                case PartKind.Fins: return Fins(value, beside, y, height, density);
                case PartKind.SideSeparator: return SideSeparator(beside, y, reach, height, density);
                case PartKind.FuelLine: return FuelLine(beside, y, reach, height, density);
                case PartKind.Frame: return Frame(x + width / 2, y, width, height, density);
                case PartKind.Cabin: return Computer(x, y, width, height, density);
                case PartKind.Wheel: return Wheel(value, x, y - height / 2, density);
                case PartKind.Legs: return FoldedLegs(beside, y, height, density);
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

        // The hot parts of an engine in white: brightest at the throat.
        private static Color EngineGlow(float x, float y, float width, float height, float density, bool vacuum)
        {
            float level = y / height, heat = level < .58f ? Mathf.Lerp(.5f, 1, level / .58f) : 1 - (level - .58f) / .17f;
            float inside = Engine(x, y, width, height, density, vacuum).a * Mathf.Clamp01(heat);
            // Flat steps instead of a smooth fade.
            return new Color(1, 1, 1, Mathf.Ceil(inside * 5) / 5);
        }

        // White ribbed clamps, like the separator between two stages.
        private static Color SideSeparator(float x, float y, float width, float height, float density)
        {
            float outward = Mathf.Abs(x) - 2.15f; if (outward < 0) return Clear;
            float span = width / 2 - 2.15f, fromEnd = Mathf.Min(y, height - y);
            var color = new Color(.97f, .98f, 1);
            if (outward > span - .16f || fromEnd < .16f) color = new Color(.8f, .84f, .88f);
            else { float rib = Mathf.Repeat(y, .34f) / .34f; color *= .55f + .45f * Mathf.Sin(rib * Mathf.PI); }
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

        // Open steel frame: beams around every square with a cross inside.
        private static Color Frame(float x, float y, float width, float height, float density)
        {
            const float beam = .17f, thin = .075f; float cell = (float)RocketLayout.Cell, u = Mathf.Repeat(x, cell), v = Mathf.Repeat(y, cell);
            float edge = Mathf.Min(Mathf.Min(x, width - x), Mathf.Min(y, height - y)), post = Mathf.Min(u, cell - u), row = Mathf.Min(v, cell - v), inner = Mathf.Min(post, row);
            // Joints on the corners.
            float joint = Mathf.Max(post, row); if (joint < .24f) return joint > .2f ? new Color(.7f, .3f, .1f) : Orange;
            if (edge < beam || inner < beam * .6f) return edge < .04f || edge > beam - .035f && inner > beam * .6f ? new Color(.5f, .55f, .61f) : new Color(.84f, .88f, .92f);
            float cross = Mathf.Min(Mathf.Abs(u - v), Mathf.Abs(u + v - cell)) * .7071f; if (cross > thin + .5f / density) return Clear;
            var color = cross > thin - .025f ? new Color(.42f, .47f, .53f) : new Color(.66f, .71f, .77f); color.a = Mathf.Clamp01((thin - cross) * density + 1);
            return color;
        }

        // Flat computer: a dark case with a screen, lamps and cooling slots.
        private static Color Computer(float x, float y, float width, float height, float density)
        {
            float half = width / 2, edge = Mathf.Min(half - Mathf.Abs(x), Mathf.Min(y, height - y)); if (edge < .04f) return Clear;
            // Steel feet and corners.
            var color = edge < .12f ? new Color(.78f, .82f, .87f) : new Color(.24f, .28f, .34f) * (y > height * .72f ? 1.18f : 1);
            if (edge < .3f && half - Mathf.Abs(x) < .3f) color = Orange;
            float screenX = x + 1.05f, screenY = y - height / 2;
            if (Mathf.Abs(screenX) < .92f && Mathf.Abs(screenY) < .5f)
            {
                // Screen with a grid and a green curve.
                if (Mathf.Abs(screenX) > .85f || Mathf.Abs(screenY) > .43f) color = new Color(.55f, .6f, .66f);
                else
                {
                    color = Mathf.Repeat(screenX + 1, .28f) < .02f || Mathf.Repeat(screenY + 1, .22f) < .02f ? new Color(.08f, .27f, .3f) : new Color(.04f, .15f, .19f);
                    if (Mathf.Abs(screenY - .24f * Mathf.Sin(screenX * 5.2f)) < .05f) color = new Color(.4f, 1, .6f);
                }
            }
            else if (x > .05f && x < 1.05f && Mathf.Abs(screenY) < .42f)
            {
                // Two rows of lamps and keys.
                float u = Mathf.Repeat(x - .05f, .25f) - .125f, v = Mathf.Repeat(screenY + .42f, .28f) - .14f; int column = (int)((x - .05f) / .25f), row = (int)((screenY + .42f) / .28f);
                if (row == 2 ? u * u + v * v < .0055f : Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) < .085f)
                    color = row == 2 ? (column == 0 ? new Color(1, .35f, .25f) : column == 1 ? new Color(1, .8f, .3f) : new Color(.4f, .95f, .5f)) : new Color(.62f, .68f, .75f);
            }
            else if (x > 1.2f && x < 1.88f && Mathf.Abs(screenY) < .42f && Mathf.Repeat(screenY + .42f, .17f) < .09f) color = new Color(.1f, .12f, .15f);
            color.a = Mathf.Clamp01((edge - .04f) * density + .5f);
            return color;
        }

        // Value 1 is only the fork and 2 only the turning wheel; 0 shows both.
        private static Color Wheel(int value, float x, float y, float density)
        {
            float distance = Mathf.Sqrt(x * x + y * y), angle = Mathf.Atan2(y, x); var color = Clear;
            if (value != 2 && Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) < .75f && (Mathf.Abs(x) < .13f && y > 0 || Mathf.Abs(y) < .13f && x < 0)) color = new Color(.62f, .67f, .73f);
            if (value == 1 || distance > .75f) return color;
            if (distance > .5f)
            {
                color = Mathf.Repeat(angle * 14 / (2 * Mathf.PI), 1) < .5f && distance > .66f ? Clear : new Color(.2f, .23f, .27f);
                if (distance < .56f) color = new Color(.12f, .14f, .17f);
            }
            else if (distance > .42f) color = new Color(.85f, .89f, .93f);
            else if (distance < .13f) color = Orange;
            else if (Mathf.Repeat(angle * 6 / (2 * Mathf.PI) + .12f, 1) < .24f) color = new Color(.72f, .77f, .82f);
            else if (value == 0 && color.a > 0) return color;
            else color = new Color(.3f, .34f, .39f);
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

        // A low open tray, or an open frame when something stands on it.
        private static Color EmptyHolder(bool covered, float x, float y, float width, float height, float density)
        {
            float half = width / 2; bool post = covered && Mathf.Repeat(x + half, width / 3 - .08f) < .16f;
            if (y < (float)RocketDesign.HolderHeight || covered && y > height - .16f) return Solid(y > .22f && !covered ? Orange : new Color(.5f, .55f, .6f), x, half, density);
            if (post) return Solid(new Color(.8f, .84f, .88f), x, half, density);
            return covered ? Solid(new Color(.1f, .12f, .15f), x, half - .1f, density) : Clear;
        }

        private static Color Fins(int value, float x, float y, float height, float density)
        {
            float span = value == 1 ? 1.1f : 1.5f, outward = (Mathf.Abs(x) - 2.25f) / span;
            if (outward < 0 || outward > 1) return Clear;
            float top = height * (1 - .72f * outward), low = .3f * outward;
            var color = Color.Lerp(new Color(.34f, .52f, .7f), new Color(.2f, .33f, .48f), outward * .6f);
            if (top - y < .22f) color = Orange;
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
