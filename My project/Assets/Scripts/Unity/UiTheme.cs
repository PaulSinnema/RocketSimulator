using System.Collections.Generic;
using UnityEngine;

namespace RocketSim.Unity
{
    // Shared look of all menus, panels and buttons.
    internal static class UiTheme
    {
        public static readonly Color Background = new Color(.025f, .04f, .07f);
        public static readonly Color Accent = new Color(.25f, .72f, 1f);
        public static readonly Color Warning = new Color(1f, .74f, .34f);
        private static readonly Color Muted = new Color(.62f, .71f, .8f);
        private static GUISkin skin;
        // Colours as textures: a tinted white texture becomes too light in a build with linear colours.
        private static readonly Dictionary<Color32, Texture2D> fills = new Dictionary<Color32, Texture2D>();

        public static GUIStyle Primary { get; private set; }
        public static GUIStyle LargePrimary { get; private set; }
        public static GUIStyle LargeButton { get; private set; }
        public static GUIStyle Selected { get; private set; }
        public static GUIStyle Danger { get; private set; }
        public static GUIStyle Title { get; private set; }
        public static GUIStyle Heading { get; private set; }
        public static GUIStyle Body { get; private set; }
        public static GUIStyle Small { get; private set; }
        public static GUIStyle WarningText { get; private set; }
        public static GUIStyle Centered { get; private set; }
        public static GUIStyle Tiny { get; private set; }
        public static GUIStyle Value { get; private set; }
        public static GUIStyle Tooltip { get; private set; }

        // Call at the start of every OnGUI.
        public static void Apply()
        {
            if (skin == null) Build();
            GUI.skin = skin;
        }

        public static void Fill(Rect rect, Color color)
        {
            Color32 key = color;
            if (!fills.TryGetValue(key, out var texture) || texture == null)
            {
                texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                texture.SetPixel(0, 0, color); texture.Apply(); fills[key] = texture;
            }
            GUI.DrawTexture(rect, texture);
        }

        public static void Outline(Rect rect, Color color, float width)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, width), color);
            Fill(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
            Fill(new Rect(rect.x, rect.y, width, rect.height), color);
            Fill(new Rect(rect.xMax - width, rect.y, width, rect.height), color);
        }

        // Checkbox in the style of the buttons.
        public static bool Toggle(Rect rect, bool on, string text)
        {
            float size = rect.height - 4;
            if (GUI.Button(rect, "", GUIStyle.none)) on = !on;
            var box = new Rect(rect.x, rect.y + 2, size, size);
            Fill(box, on ? Accent : new Color(.12f, .19f, .27f)); Outline(box, new Color(.35f, .5f, .64f), 1);
            if (on) Fill(new Rect(box.x + size * .3f, box.y + size * .3f, size * .4f, size * .4f), Color.white);
            GUI.Label(new Rect(box.xMax + 8, rect.y, rect.width - size - 8, rect.height), text);
            return on;
        }

        public static void Bar(Rect rect, float part, Color color)
        {
            Fill(rect, new Color(.12f, .19f, .27f));
            Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(part), rect.height), color);
        }

        private static void Build()
        {
            skin = Object.Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            skin.button = Button(new Color(.12f, .19f, .27f), new Color(.25f, .37f, .49f), new Color(.9f, .95f, 1f));
            skin.box = new GUIStyle { border = Edges(11), padding = Edges(8), alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            skin.box.normal.background = Rounded(new Color(.05f, .08f, .125f, .97f), new Color(.17f, .26f, .36f));
            skin.box.normal.textColor = Color.white;
            Primary = Button(new Color(.08f, .45f, .75f), new Color(.35f, .75f, 1f), Color.white);
            LargePrimary = new GUIStyle(Primary) { fontSize = 18 };
            LargeButton = new GUIStyle(skin.button) { fontSize = 18 };
            Selected = Button(new Color(.09f, .29f, .43f), Accent, Color.white);
            Danger = Button(new Color(.33f, .12f, .14f), new Color(.78f, .32f, .32f), new Color(1f, .87f, .85f));
            Title = Text(42, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            Heading = Text(15, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(.6f, .84f, 1f));
            Body = Text(15, FontStyle.Normal, TextAnchor.UpperLeft, new Color(.85f, .9f, .95f));
            Small = Text(12, FontStyle.Normal, TextAnchor.UpperLeft, Muted);
            WarningText = Text(12, FontStyle.Bold, TextAnchor.UpperLeft, Warning);
            Value = Text(13, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
            Tooltip = new GUIStyle(skin.box) { fontSize = 12, alignment = TextAnchor.MiddleCenter, padding = Edges(2) };
            skin.label = Text(13, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(.85f, .9f, .95f));
            Tiny = Text(10, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(.85f, .9f, .95f));
            Centered = Text(12, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(.85f, .9f, .95f));
        }

        private static GUIStyle Text(int size, FontStyle weight, TextAnchor anchor, Color color)
        {
            var style = new GUIStyle { fontSize = size, fontStyle = weight, alignment = anchor, wordWrap = true };
            style.normal.textColor = color;
            return style;
        }

        private static GUIStyle Button(Color fill, Color edge, Color text)
        {
            var style = new GUIStyle { border = Edges(11), padding = new RectOffset(6, 6, 2, 2), alignment = TextAnchor.MiddleCenter, fontSize = 13, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
            style.normal.background = Rounded(fill, edge); style.normal.textColor = text;
            style.hover.background = Rounded(Color.Lerp(fill, Color.white, .12f), Color.Lerp(edge, Color.white, .35f)); style.hover.textColor = Color.white;
            style.active.background = Rounded(Color.Lerp(fill, Color.black, .3f), edge); style.active.textColor = text;
            return style;
        }

        private static RectOffset Edges(int size) => new RectOffset(size, size, size, size);

        // Small rounded square, stretched with GUIStyle.border.
        private static Texture2D Rounded(Color fill, Color edge)
        {
            const int size = 32; const float radius = 8, line = 1.4f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius));
                    float dy = Mathf.Max(0, Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius));
                    float inside = radius - Mathf.Sqrt(dx * dx + dy * dy);
                    var color = Color.Lerp(edge, fill, Mathf.Clamp01(inside - line + .5f));
                    color.a *= Mathf.Clamp01(inside + .5f);
                    texture.SetPixel(x, y, color);
                }
            texture.Apply();
            return texture;
        }
    }
}
