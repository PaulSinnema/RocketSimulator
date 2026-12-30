using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    public sealed partial class SimulationManager
    {
        // Parts that follow the pointer, square by square.
        private sealed class PartDrag
        {
            public List<BuildPart> Parts;
            // Pointer in metres at the start, and the squares moved since then.
            public Vector2 Start;
            public int Columns, Rows;
            public bool IsNew;
            // The grid before the drag, to restore when it is cancelled.
            public List<BuildPart> Before;
        }
        private const float MinBuilderZoom = 2, MaxBuilderZoom = 60, StartBuilderZoom = 14;
        private const float Cell = (float)RocketLayout.Cell;
        private static readonly Color GridColor = new Color(.045f, .07f, .105f);
        private static readonly string[] PartTabs = { "Tanks", "Motoren", "Capsule", "Zijkant", "Rover" };
        private int partCategory;
        private RocketDesignEditor builder;
        private PartDrag partDrag;
        private readonly List<BuildPart> selectedParts = new List<BuildPart>();
        // The part under the pointer, before it is clear whether it is tapped or dragged.
        private BuildPart pressedPart;
        private bool panningBuilder, resetBuilderView, selectingParts, pointerMoved, allSelected;
        private Vector2 pressPoint, lastBuilderPointer, lastTap;
        private float lastTapTime = -1, builderScale = 1;
        // Metres in the middle of the visible grid, and pixels per metre.
        private Vector2 builderCenter;
        private float builderZoom = StartBuilderZoom;
        private Rect builderGrid, builderTrash, builderPalette;

        // The grid starts empty until a rocket has been built and saved.
        private void OpenRocketBuilder()
        {
            ResetBuilder(hasOwnDesign ? savedDesign.Parts : new List<BuildPart>());
            showBuilder = true;
        }
        private void CloseRocketBuilder()
        {
            partDrag = null; pressedPart = null; panningBuilder = selectingParts = false; showBuilder = false; selectedParts.Clear();
        }

        private Vector2 ToGrid(double x, double y) => new Vector2(
            builderGrid.center.x + ((float)x - builderCenter.x) * builderZoom, builderGrid.center.y - ((float)y - builderCenter.y) * builderZoom);
        private Vector2 ToMeters(Vector2 point) => new Vector2(
            builderCenter.x + (point.x - builderGrid.center.x) / builderZoom, builderCenter.y - (point.y - builderGrid.center.y) / builderZoom);
        private Rect GridRect(BuildPart part) => RocketPartPainter.PartRect(part, ToGrid(0, 0), builderZoom);
        private BuildPart PartAt(Vector2 pointer)
        {
            var exact = builder.Parts.Find(p => GridRect(p).Contains(pointer));
            if (exact != null) return exact;
            // Small parts get a larger area to grab, most of all for a finger.
            float extra = Compact ? 9 : 3;
            return builder.Parts.Find(p => { var rect = GridRect(p); return new Rect(rect.x - extra, rect.y - extra, rect.width + 2 * extra, rect.height + 2 * extra).Contains(pointer); });
        }

        private void ShowAllParts(float minimumZoom)
        {
            float left = -10, right = 15, low = 0, high = 30;
            if (builder.Parts.Count > 0)
            {
                RocketDesignEditor.Bounds(builder.Parts, out int firstColumn, out int firstRow, out int endColumn, out int endRow);
                left = firstColumn * Cell; right = endColumn * Cell; low = firstRow * Cell; high = endRow * Cell;
            }
            float fit = Mathf.Min((builderGrid.height - 40) / (high - low), (builderGrid.width - 40) / (right - left));
            builderZoom = Mathf.Clamp(Mathf.Max(minimumZoom, fit), MinBuilderZoom, 24);
            float visible = builderGrid.height / builderZoom;
            // Too tall for the window: start at the top.
            builderCenter = new Vector2((left + right) / 2, visible >= high - low ? (low + high) / 2 : high + 20 / builderZoom - visible / 2);
        }
        private void ZoomBuilder(float factor, Vector2 pointer)
        {
            var before = ToMeters(pointer);
            builderZoom = Mathf.Clamp(builderZoom * factor, MinBuilderZoom, MaxBuilderZoom);
            builderCenter += before - ToMeters(pointer);
        }

        private void DrawRocketBuilder()
        {
            var matrix = GUI.matrix;
            builderScale = Compact ? CompactScale : Mathf.Min(Screen.width / 1100f, Screen.height / 720f);
            float width = Screen.width / builderScale, height = Screen.height / builderScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(builderScale, builderScale, 1));
            Rect toolbar, status;
            if (!Compact)
            {
                builderPalette = new Rect(12, 12, 290, height - 24); toolbar = new Rect(314, 12, width - 326, 50); status = new Rect(314, height - 70, width - 498, 58);
                builderGrid = new Rect(314, 72, width - 326, height - 154); builderTrash = new Rect(width - 172, height - 70, 160, 58);
            }
            else if (width > height)
            {
                builderPalette = new Rect(4, 4, 172, height - 8); toolbar = new Rect(180, 4, width - 184, 40); status = new Rect(180, height - 44, width - 184, 40);
                builderGrid = new Rect(180, 48, width - 184, height - 96); builderTrash = builderPalette;
            }
            else
            {
                builderPalette = new Rect(4, height - 190, width - 8, 186); toolbar = new Rect(4, 4, width - 8, 76); status = new Rect(4, height - 234, width - 8, 40);
                builderGrid = new Rect(4, 84, width - 8, height - 322); builderTrash = builderPalette;
            }
            if (resetBuilderView) { ShowAllParts(Compact ? 7 : StartBuilderZoom); resetBuilderView = false; }
            int control = GUIUtility.GetControlID(0x291e, FocusType.Passive);
            var design = new RocketDesign(builder.Parts);

            // The grid fills the window; the panels are drawn over it.
            UiTheme.Fill(new Rect(0, 0, width, height), GridColor);
            DrawGridLines(width, height);
            RocketPartPainter.DrawParts(builder.Parts, ToGrid(0, 0), builderZoom);
            DrawLooseParts(design);
            DrawDraggedParts();
            DrawPalette(builderPalette, control);
            DrawBuilderToolbar(toolbar, design);
            DrawBuilderStatus(status, design);
            HandleBuilderPointer(control);
            GUI.matrix = matrix;
        }

        private void DrawGridLines(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            int step = builderZoom * Cell >= 9 ? 1 : 5;
            var low = ToMeters(new Vector2(0, height)); var high = ToMeters(new Vector2(width, 0));
            for (int x = Mathf.CeilToInt(low.x / Cell / step) * step; x * Cell <= high.x; x += step)
                UiTheme.Fill(new Rect(ToGrid(x * Cell, 0).x, 0, 1, height), new Color(1, 1, 1, x % 5 == 0 ? .24f : .13f));
            for (int y = Mathf.CeilToInt(low.y / Cell / step) * step; y * Cell <= high.y; y += step)
            {
                float line = ToGrid(0, y * Cell).y;
                UiTheme.Fill(new Rect(0, line, width, 1), new Color(1, 1, 1, y == 0 ? .7f : y % 5 == 0 ? .24f : .13f));
                if (y % 10 == 0 && line > builderGrid.y + 12 && line <= builderGrid.yMax) GUI.Label(new Rect(builderGrid.x + 4, line - 16, 60, 16), y * RocketLayout.Cell + " m", UiTheme.Small);
            }
        }

        // Orange edges around parts that are not attached to the rocket.
        private void DrawLooseParts(RocketDesign design)
        {
            if (Event.current.type != EventType.Repaint || design.Rocket.Count == design.Parts.Count) return;
            foreach (var part in design.Parts) if (!design.Rocket.Contains(part)) UiTheme.Outline(GridRect(part), new Color(1f, .74f, .34f, .7f), 1);
        }

        private void DrawPalette(Rect panel, int control)
        {
            GUI.Box(panel, "");
            bool tall = panel.height > panel.width; float edge = Compact ? 5 : 10, gap = Compact ? 4 : 6, top = edge;
            if (!Compact) { GUI.Label(new Rect(panel.x + 14, panel.y + 10, 260, 28), "RAKETBOUWWERF", UiTheme.Heading); top = 44; }
            int tabsPerRow = !tall ? PartTabs.Length : Compact ? 2 : 3, tabRows = (PartTabs.Length + tabsPerRow - 1) / tabsPerRow; float tabWidth = (panel.width - 2 * edge - (tabsPerRow - 1) * 3) / tabsPerRow, tabHeight = 30;
            for (int i = 0; i < PartTabs.Length; i++)
                if (GUI.Button(new Rect(panel.x + edge + i % tabsPerRow * (tabWidth + 3), panel.y + top + i / tabsPerRow * (tabHeight + 3), tabWidth, tabHeight), PartTabs[i], i == partCategory ? UiTheme.Selected : GUI.skin.button)) partCategory = i;
            top += tabRows * (tabHeight + 3) + gap;
            var items = PaletteItems(); float hint = Compact ? 0 : 88;
            int perRow = tall ? 2 : 4, lines = Compact ? 8 / perRow : (items.Count + perRow - 1) / perRow;
            float cardWidth = (panel.width - 2 * edge - (perRow - 1) * gap) / perRow, cardHeight = Mathf.Min(150, (panel.height - top - hint - edge) / lines - gap), text = Compact ? 13 : 18;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var card = new Rect(panel.x + edge + i % perRow * (cardWidth + gap), panel.y + top + i / perRow * (cardHeight + gap), cardWidth, cardHeight);
                bool available = !RocketLayout.IsControl(item.Kind) || !builder.Has(item.Kind);
                bool hover = available && partDrag == null && card.Contains(Event.current.mousePosition);
                UiTheme.Fill(card, hover ? new Color(.15f, .25f, .35f) : new Color(.09f, .145f, .205f));
                if (hover) UiTheme.Outline(card, UiTheme.Accent, 1);
                float partWidth = item.Columns * Cell, partHeight = item.Rows * Cell, room = cardHeight - 2 * text - 10, zoom = Mathf.Min((cardWidth - 16) / partWidth, room / partHeight);
                GUI.DrawTexture(new Rect(card.center.x - partWidth * zoom / 2, card.y + 5 + (room - partHeight * zoom) / 2, partWidth * zoom, partHeight * zoom), RocketPartPainter.Picture(item));
                var style = Compact ? UiTheme.Tiny : UiTheme.Centered;
                GUI.Label(new Rect(card.x, card.yMax - 2 * text - 2, card.width, text), RocketLayout.NameOf(item.Kind, item.Value), style);
                GUI.Label(new Rect(card.x, card.yMax - text - 2, card.width, text), available ? PartDetails(item.Kind, item.Value) : "maximaal 1", style);
                if (!available) UiTheme.Fill(card, new Color(.05f, .08f, .125f, .65f));
                if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !card.Contains(Event.current.mousePosition)) continue;
                if (!available) { builderMessage = "Je mag er maar een van gebruiken."; Event.current.Use(); continue; }
                // On a phone the part floats above the finger, so it stays visible.
                var pointer = ToMeters(Event.current.mousePosition); float lift = Compact ? 45 / builderZoom : 0;
                item.Column = Mathf.RoundToInt(pointer.x / Cell - item.Columns / 2f); item.Row = Mathf.RoundToInt((pointer.y + lift) / Cell - (Compact ? 0 : item.Rows / 2f));
                selectedParts.Clear();
                StartPartDrag(new PartDrag { Parts = new List<BuildPart> { item }, Start = pointer, IsNew = true, Before = RocketDesignEditor.CopyOf(builder.Parts) });
                GUIUtility.hotControl = control; Event.current.Use();
            }
            if (partDrag != null && builderTrash.Contains(Event.current.mousePosition) && Compact) UiTheme.Outline(panel, UiTheme.Warning, 3);
            if (Compact) return;
            GUI.Label(new Rect(panel.x + 14, panel.yMax - hint + 2, panel.width - 28, hint - 6), partCategory == 4
                ? "Bouw de bodem met frames, zet er wielen onder en de computer erop. Op de grond rijd je met Q en E."
                : partCategory == 3
                ? "Zet deze tegen de zijkant van een tank. Booster: zijscheider tegen de tank, daarnaast een tank en daaronder een motor. Links en rechts mag, maar hoeft niet."
                : "Onderdelen die elkaar raken zitten vast. Een motor alleen recht onder een tank. Slepen over leeg raster: bewegen. Dubbelklik: alles kiezen. R: draaien. Ctrl + slepen: kader.", UiTheme.Small);
        }
        private List<BuildPart> PaletteItems()
        {
            var items = new List<BuildPart>();
            void Add(PartKind kind, int first, int end) { for (int i = first; i < end; i++) items.Add(new BuildPart { Kind = kind, Value = i }); }
            if (partCategory == 0) Add(PartKind.Tank, 0, RocketDesign.Tanks.Length);
            else if (partCategory == 1)
            {
                Add(PartKind.Engine, 0, RocketDesign.Engines.Length);
                Add(PartKind.Separator, 0, 1);
            }
            else if (partCategory == 2)
            {
                Add(PartKind.Capsule, 0, 1);
                Add(PartKind.HeatShield, 0, 1); Add(PartKind.Parachute, 0, 1);
                Add(PartKind.Nose, 1, RocketDesign.NoseNames.Length);
            }
            else if (partCategory == 4)
            {
                Add(PartKind.Cabin, 0, 1); Add(PartKind.Wheel, 0, 1);
                foreach (int size in new[] { 0, 2, 3, 1, 4, 5 }) Add(PartKind.Frame, size, size + 1);
            }
            else
            {
                Add(PartKind.SideSeparator, 0, 1); Add(PartKind.FuelLine, 0, 1); Add(PartKind.Legs, 0, 1);
                Add(PartKind.Fins, 1, RocketDesign.FinNames.Length);
            }
            return items;
        }
        private static string PartDetails(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Tank: return (RocketDesign.Tanks[value].Fuel / 1000).ToString("F0") + " t brandstof";
                case PartKind.Engine: return (RocketDesign.Engines[value].Thrust / 1000).ToString("F0") + (RocketDesign.Engines[value].SeaLevel < 1 ? " kN in ruimte" : " kN");
                case PartKind.SideSeparator: return "los met X";
                case PartKind.FuelLine: return "booster voedt raket";
                case PartKind.Wheel: return "rijden met Q en E";
                case PartKind.Legs: return "uitklappen met G";
                case PartKind.Capsule: return RocketDesign.CapsuleMass.ToString("F0") + " kg";
                case PartKind.Cabin: return "om te besturen";
                case PartKind.Frame: return RocketLayout.DryMassOf(kind, value).ToString("F0") + " kg";
                case PartKind.Nose: return RocketDesign.NoseMasses[value].ToString("F0") + " kg";
                case PartKind.Fins: return "stabieler";
                case PartKind.HeatShield: return "tegen hitte";
                case PartKind.Parachute: return "voor de landing";
                default: return "koppelt los met X";
            }
        }

        private void DrawBuilderToolbar(Rect panel, RocketDesign design)
        {
            GUI.Box(panel, "");
            bool twoRows = panel.height > 60; int count = 0; float x = panel.x + 8, unit = (panel.width - 16) / 758;
            // Equal buttons on a phone, otherwise in one row with the given widths.
            Rect Next(float width)
            {
                if (!Compact) { var rect = new Rect(x, panel.y + 8, width * unit, 34); x += (width + 4) * unit; return rect; }
                int perRow = twoRows ? 4 : 8; float size = (panel.width - 6) / perRow; int i = count++;
                return new Rect(panel.x + 4 + i % perRow * size, panel.y + 4 + i / perRow * 35, size - 3, 32);
            }
            if (!Compact)
            {
                if (GUI.Button(Next(32), "-")) ZoomBuilder(.8f, builderGrid.center);
                if (GUI.Button(Next(32), "+")) ZoomBuilder(1.25f, builderGrid.center);
            }
            if (GUI.Button(Next(72), "Draaien", selectedParts.Count > 0 ? UiTheme.Selected : GUI.skin.button)) TurnSelection();
            if (GUI.Button(Next(56), "Weg")) DeleteSelection();
            if (GUI.Button(Next(82), Compact ? "Passend" : "Alles tonen")) ShowAllParts(MinBuilderZoom);
            if (GUI.Button(Next(80), Compact ? "Leeg" : "Leegmaken")) ResetBuilder(new List<BuildPart>());
            if (GUI.Button(Next(80), "Voorbeeld")) ResetBuilder(RocketDesign.CreateDefault().Parts);
            if (GUI.Button(Next(78), "Annuleren")) CloseRocketBuilder();
            GUI.enabled = design.Rocket.Count > 0;
            if (GUI.Button(Next(104), Compact ? "Opslaan" : "Opslaan, terug")) SaveBuilder();
            if (GUI.Button(Next(102), Compact ? "Start" : "Lanceren", UiTheme.Primary)) { SaveBuilder(); StartDesignedFlight(); }
            GUI.enabled = true;
        }
        private void SaveBuilder()
        {
            SaveRocketDesign(new RocketDesign(builder.Parts));
            CloseRocketBuilder();
        }
        private void ResetBuilder(List<BuildPart> parts)
        {
            builder = new RocketDesignEditor(parts); selectedParts.Clear(); partDrag = null; pressedPart = null; builderMessage = null; resetBuilderView = true;
        }

        private void DrawBuilderStatus(Rect panel, RocketDesign design)
        {
            if (!Compact) GUI.Box(panel, "");
            string message = builderMessage ?? (builder.Parts.Count == 0 ? "Het raster is leeg. Sleep onderdelen hierheen." : $"Hoogte: {design.TotalHeight:F1} m  |  Trappen: {design.Stages.Count}");
            if (selectedParts.Count > 0 && builderMessage == null) message = selectedParts.Count + (Compact ? " gekozen: slepen of Draaien" : " gekozen: sleep ze samen, R = draaien, Delete = weggooien");
            int loose = builder.Parts.Count - design.Rocket.Count;
            if (loose > 0) message += $"  |  {loose} los (staat ernaast)";
            float side = Compact ? 6 : 14, first = Compact ? 1 : 7;
            GUI.Label(new Rect(panel.x + side, panel.y + first, panel.width - 2 * side, 18), message, UiTheme.Small);
            if (Compact) return;
            bool over = partDrag != null && builderTrash.Contains(Event.current.mousePosition);
            GUI.Box(builderTrash, "", UiTheme.Danger);
            if (over) UiTheme.Outline(builderTrash, UiTheme.Warning, 3);
            GUI.Label(builderTrash, over ? "Loslaten = weggooien" : "PRULLENBAK", UiTheme.Centered);
        }

        private void HandleBuilderPointer(int control)
        {
            var e = Event.current; var pointer = e.mousePosition;
            switch (e.GetTypeForControl(control))
            {
                case EventType.ScrollWheel:
                    if (!builderGrid.Contains(pointer)) break;
                    ZoomBuilder(e.delta.y > 0 ? .88f : 1 / .88f, pointer); e.Use(); break;
                case EventType.MouseDown:
                    if (GUIUtility.hotControl != 0 || !builderGrid.Contains(pointer) || pinching) break;
                    PressBuilder(e, pointer); GUIUtility.hotControl = control; e.Use(); break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != control) break;
                    pointerMoved |= (pointer - pressPoint).magnitude > (Compact ? 8 : 5);
                    if (!pinching) DragBuilder(pointer);
                    e.Use(); break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != control) break;
                    GUIUtility.hotControl = 0;
                    if (!pinching) ReleaseBuilder(pointer);
                    pressedPart = null; panningBuilder = selectingParts = false; e.Use(); break;
                case EventType.KeyDown:
                    HandleBuilderKey(e); break;
                case EventType.Repaint:
                    if (partDrag == null) break;
                    if (GUIUtility.hotControl != control) { CancelPartDrag(); break; }
                    // Scroll along when a part is held near the edge of the grid.
                    if (!builderGrid.Contains(pointer)) break;
                    float speed = 250 / builderZoom * Time.unscaledDeltaTime;
                    if (pointer.y < builderGrid.y + 20) builderCenter.y += speed;
                    else if (pointer.y > builderGrid.yMax - 20) builderCenter.y -= speed;
                    break;
            }
        }
        private void PressBuilder(Event e, Vector2 pointer)
        {
            bool again = e.button == 0 && Time.unscaledTime - lastTapTime < .4f && (pointer - lastTap).magnitude < 25;
            lastTapTime = again ? -1 : Time.unscaledTime; lastTap = pressPoint = lastBuilderPointer = pointer; pointerMoved = allSelected = false; builderMessage = null;
            pressedPart = e.button == 0 ? PartAt(pointer) : null;
            if (again && builder.Parts.Count > 0)
            {
                selectedParts.Clear(); selectedParts.AddRange(builder.Parts); allSelected = true; sounds.Play(Sound.PartPickup, .5f);
            }
            else if (pressedPart != null && e.control)
            {
                if (!selectedParts.Remove(pressedPart)) selectedParts.Add(pressedPart);
                pressedPart = null; return;
            }
            if (pressedPart != null) return;
            if (e.button == 0 && e.control) selectingParts = true; else panningBuilder = true;
        }
        private void DragBuilder(Vector2 pointer)
        {
            if (panningBuilder && pointerMoved) builderCenter += ToMeters(lastBuilderPointer) - ToMeters(pointer);
            if (pointerMoved) lastBuilderPointer = pointer;
            if (pressedPart != null && pointerMoved)
            {
                // Tapped parts stay behind until the pointer really moves.
                if (!selectedParts.Contains(pressedPart)) { selectedParts.Clear(); selectedParts.Add(pressedPart); }
                var before = RocketDesignEditor.CopyOf(builder.Parts); var parts = new List<BuildPart>(selectedParts);
                builder.Take(parts); pressedPart = null;
                StartPartDrag(new PartDrag { Parts = parts, Start = ToMeters(pressPoint), Before = before });
            }
            if (partDrag != null) MoveDraggedParts(pointer);
        }
        private void ReleaseBuilder(Vector2 pointer)
        {
            if (partDrag != null) { FinishPartDrag(pointer); return; }
            if (selectingParts) { SelectParts(pointer); return; }
            if (pointerMoved || allSelected) return;
            // A tap chooses one part, or nothing.
            if (pressedPart != null) { selectedParts.Clear(); selectedParts.Add(pressedPart); }
            else if (panningBuilder) selectedParts.Clear();
        }
        private void SelectParts(Vector2 pointer)
        {
            var area = Between(pressPoint, pointer);
            foreach (var part in builder.Parts)
                if (area.Overlaps(GridRect(part)) && !selectedParts.Contains(part)) selectedParts.Add(part);
        }
        private static Rect Between(Vector2 a, Vector2 b) => new Rect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        private void HandleBuilderKey(Event e)
        {
            if (e.keyCode == KeyCode.R) TurnSelection();
            else if (partDrag != null) return;
            else if (e.keyCode == KeyCode.Escape) selectedParts.Clear();
            else if (e.keyCode == KeyCode.A && e.control) { selectedParts.Clear(); selectedParts.AddRange(builder.Parts); }
            else if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) DeleteSelection();
            else return;
            e.Use();
        }
        private void DeleteSelection()
        {
            if (selectedParts.Count == 0) { builderMessage = "Kies eerst een onderdeel, of dubbelklik voor alles."; return; }
            builder.Take(selectedParts); selectedParts.Clear();
            builderMessage = "Verwijderd."; sounds.Play(Sound.PartRemove, .7f);
        }
        // Turns the dragged or the chosen parts a quarter to the right.
        private void TurnSelection()
        {
            if (partDrag != null) { RocketDesignEditor.Turn(partDrag.Parts); return; }
            if (selectedParts.Count == 0) { builderMessage = "Kies eerst een onderdeel, of dubbelklik voor alles."; return; }
            var parts = new List<BuildPart>(selectedParts); builderMessage = null;
            builder.Take(parts); RocketDesignEditor.Turn(parts); builder.Place(parts);
            sounds.Play(Sound.PartSnap, .6f);
        }

        private void StartPartDrag(PartDrag drag) { sounds.Play(Sound.PartPickup, .5f); partDrag = drag; builderMessage = null; }
        private void MoveDraggedParts(Vector2 pointer)
        {
            var moved = ToMeters(pointer) - partDrag.Start; int columns = Mathf.RoundToInt(moved.x / Cell), rows = Mathf.RoundToInt(moved.y / Cell);
            RocketDesignEditor.Move(partDrag.Parts, columns - partDrag.Columns, rows - partDrag.Rows);
            partDrag.Columns = columns; partDrag.Rows = rows;
        }
        private void CancelPartDrag()
        {
            builder = new RocketDesignEditor(partDrag.Before); selectedParts.Clear(); partDrag = null;
        }
        private void FinishPartDrag(Vector2 pointer)
        {
            if (builderTrash.Contains(pointer) || builderPalette.Contains(pointer))
            {
                sounds.Play(Sound.PartRemove, .7f);
                if (!partDrag.IsNew) builderMessage = "Verwijderd.";
                selectedParts.Clear(); partDrag = null; return;
            }
            if (!builderGrid.Contains(pointer)) { CancelPartDrag(); return; }
            MoveDraggedParts(pointer);
            var parts = partDrag.Parts;
            if (!builder.Place(parts)) { CancelPartDrag(); builderMessage = "Daar is geen plek."; return; }
            bool attached = builder.Parts.Exists(p => !parts.Contains(p) && parts.Exists(p.AttachedTo));
            sounds.Play(attached ? Sound.PartSnap : Sound.PartDrop, .7f);
            if (partDrag.IsNew) { selectedParts.Clear(); selectedParts.Add(parts[0]); }
            partDrag = null;
        }

        private void DrawDraggedParts()
        {
            if (Event.current.type != EventType.Repaint) return;
            var pointer = Event.current.mousePosition;
            if (partDrag == null)
            {
                foreach (var part in selectedParts) UiTheme.Outline(GridRect(part), UiTheme.Accent, 2);
                if (selectingParts)
                {
                    var area = Between(pressPoint, pointer);
                    UiTheme.Fill(area, new Color(.25f, .72f, 1f, .14f)); UiTheme.Outline(area, UiTheme.Accent, 1);
                    return;
                }
                var hovered = !Compact && !panningBuilder && builderGrid.Contains(pointer) ? PartAt(pointer) : null;
                if (hovered == null) return;
                UiTheme.Outline(GridRect(hovered), UiTheme.Accent, 1);
                GUI.Label(new Rect(pointer.x + 14, pointer.y + 12, 150, 24), RocketLayout.NameOf(hovered.Kind, hovered.Value), UiTheme.Tooltip);
                return;
            }
            MoveDraggedParts(pointer);
            // The free place where the parts will land.
            if (builderGrid.Contains(pointer) && builder.FindPlace(partDrag.Parts, out int columns, out int rows))
                foreach (var part in partDrag.Parts)
                {
                    var place = GridRect(part); place.x += columns * Cell * builderZoom; place.y -= rows * Cell * builderZoom;
                    UiTheme.Fill(place, new Color(.25f, .72f, 1f, .16f)); UiTheme.Outline(place, UiTheme.Accent, 2);
                }
            RocketPartPainter.DrawParts(partDrag.Parts, ToGrid(0, 0), builderZoom);
        }
    }
}
