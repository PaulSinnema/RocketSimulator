using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    public sealed partial class SimulationManager
    {
        // Parts that follow the pointer.
        private sealed class PartDrag
        {
            public List<BuildPart> Parts;
            public Vector2 Pointer;
            public bool IsNew;
            // The grid before the drag, to restore when it is cancelled.
            public List<BuildPart> Before;
        }
        private const float MinBuilderZoom = 3, MaxBuilderZoom = 60, StartBuilderZoom = 14;
        private static readonly Color GridColor = new Color(.045f, .07f, .105f);
        private static readonly string[] PartTabs = { "Tanks", "Motoren", "Capsule", "Zijkant" };
        private int partCategory;
        private RocketDesignEditor builder;
        private PartDrag partDrag;
        private readonly List<BuildPart> selectedParts = new List<BuildPart>();
        private bool panningBuilder, resetBuilderView, selectingParts;
        private Vector2 selectionStart;
        private Vector2 lastBuilderPointer;
        // Metres in the middle of the visible grid, and pixels per metre.
        private Vector2 builderCenter;
        private float builderZoom = StartBuilderZoom;
        private Rect builderGrid, builderTrash;

        // The grid starts empty until a rocket has been built and saved.
        private void OpenRocketBuilder()
        {
            builder = new RocketDesignEditor(hasOwnDesign ? savedDesign.Parts : new List<BuildPart>());
            showBuilder = true; builderMessage = null; resetBuilderView = true; selectedParts.Clear();
        }
        private void CloseRocketBuilder()
        {
            partDrag = null; panningBuilder = selectingParts = false; showBuilder = false; selectedParts.Clear();
        }

        private Vector2 ToGrid(double x, double y) => new Vector2(
            builderGrid.center.x + ((float)x - builderCenter.x) * builderZoom, builderGrid.center.y - ((float)y - builderCenter.y) * builderZoom);
        private Vector2 ToMeters(Vector2 point) => new Vector2(
            builderCenter.x + (point.x - builderGrid.center.x) / builderZoom, builderCenter.y - (point.y - builderGrid.center.y) / builderZoom);
        private Rect GridRect(BuildPart part) => RocketPartPainter.PartRect(part, ToGrid(0, 0), builderZoom);
        private double SnapReach => Mathf.Clamp(24 / builderZoom, 1, 4);

        private bool Hit(BuildPart part, Vector2 pointer)
        {
            // The body between a pair of side parts is not part of them.
            if (RocketLayout.IsPair(part.Kind) && Mathf.Abs(ToMeters(pointer).x - (float)part.X) < RocketLayout.BodyWidth / 2) return false;
            var rect = GridRect(part);
            // Thin parts get a larger area to grab.
            float extra = Mathf.Max(0, 12 - rect.height) / 2;
            return new Rect(rect.x, rect.y - extra, rect.width, rect.height + 2 * extra).Contains(pointer);
        }
        private BuildPart PartAt(Vector2 pointer)
        {
            BuildPart picked = null; var mirrors = builder.Mirrors();
            foreach (var part in builder.Parts)
                // The copy of a side booster can be grabbed too.
                if ((Hit(part, pointer) || mirrors.TryGetValue(part, out double x) && Hit(part, pointer + new Vector2((float)(part.X - x) * builderZoom, 0))) && (picked == null || part.Height < picked.Height)) picked = part;
            return picked;
        }

        private void ShowAllParts(float minimumZoom)
        {
            float left = -10, right = 10, low = 0, high = 30;
            for (int i = 0; i < builder.Parts.Count; i++)
            {
                var part = builder.Parts[i]; float half = (float)part.Width / 2;
                left = i == 0 ? (float)part.X - half : Mathf.Min(left, (float)part.X - half); right = i == 0 ? (float)part.X + half : Mathf.Max(right, (float)part.X + half);
                low = i == 0 ? (float)part.Bottom : Mathf.Min(low, (float)part.Bottom); high = i == 0 ? (float)part.Top : Mathf.Max(high, (float)part.Top);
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
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 720f);
            float width = Screen.width / scale, height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            builderGrid = new Rect(314, 72, width - 326, height - 154);
            builderTrash = new Rect(width - 172, height - 70, 160, 58);
            if (resetBuilderView) { ShowAllParts(StartBuilderZoom); resetBuilderView = false; }
            int control = GUIUtility.GetControlID(0x291e, FocusType.Passive);
            var design = new RocketDesign(builder.Parts);

            // The grid fills the window; the panels are drawn over it.
            UiTheme.Fill(new Rect(0, 0, width, height), GridColor);
            DrawGridLines(width, height);
            RocketPartPainter.DrawParts(builder.Parts, ToGrid(0, 0), builderZoom);
            if (design.Rocket.Count < builder.Parts.Count) DrawFlyingLabel(design.Rocket[0]);
            DrawPalette(new Rect(12, 12, 290, height - 24), control);
            DrawBuilderToolbar(new Rect(314, 12, width - 326, 50), design);
            DrawBuilderStatus(new Rect(314, height - 70, width - 498, 58), design);
            HandleBuilderPointer(control);
            DrawDraggedParts();
            GUI.matrix = matrix;
        }

        private void DrawGridLines(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            int step = builderZoom >= 9 ? 1 : 5;
            var low = ToMeters(new Vector2(0, height)); var high = ToMeters(new Vector2(width, 0));
            for (int x = Mathf.CeilToInt(low.x / step) * step; x <= high.x; x += step)
                UiTheme.Fill(new Rect(ToGrid(x, 0).x, 0, 1, height), new Color(.3f, .5f, .7f, x % 5 == 0 ? .26f : .1f));
            for (int y = Mathf.CeilToInt(low.y / step) * step; y <= high.y; y += step)
            {
                float line = ToGrid(0, y).y;
                UiTheme.Fill(new Rect(0, line, width, 1), new Color(.3f, .5f, .7f, y == 0 ? .8f : y % 5 == 0 ? .26f : .1f));
                if (y % 10 == 0) GUI.Label(new Rect(builderGrid.x + 4, line - 16, 60, 16), y + " m", UiTheme.Small);
            }
        }

        // With several stacks on the grid, show which one is the rocket.
        private void DrawFlyingLabel(BuildPart lowest)
        {
            var point = ToGrid(lowest.X, lowest.Bottom);
            if (builderGrid.Contains(point)) GUI.Label(new Rect(point.x - 80, point.y + 4, 160, 18), "Deze raket vliegt", UiTheme.Centered);
        }

        private void DrawPalette(Rect panel, int control)
        {
            GUI.Box(panel, "");
            GUI.Label(new Rect(panel.x + 14, panel.y + 10, 260, 28), "RAKETBOUWWERF", UiTheme.Heading);
            for (int i = 0; i < PartTabs.Length; i++)
                if (GUI.Button(new Rect(panel.x + 10 + i * 68, panel.y + 44, 65, 30), PartTabs[i], i == partCategory ? UiTheme.Selected : GUI.skin.button)) partCategory = i;
            var items = PaletteItems();
            const float top = 84, hint = 88;
            float cardHeight = Mathf.Min(150, (panel.height - top - hint) / ((items.Count + 1) / 2) - 8);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var card = new Rect(panel.x + 10 + i % 2 * 137, panel.y + top + i / 2 * (cardHeight + 8), 132, cardHeight);
                bool available = item.Kind != PartKind.Capsule || !builder.HasCapsule;
                bool hover = available && partDrag == null && card.Contains(Event.current.mousePosition);
                UiTheme.Fill(card, hover ? new Color(.15f, .25f, .35f) : new Color(.09f, .145f, .205f));
                if (hover) UiTheme.Outline(card, UiTheme.Accent, 1);
                float partWidth = (float)item.Width, partHeight = (float)item.Height;
                // Of a pair only the right one is shown, which is much larger.
                float shown = RocketLayout.IsPair(item.Kind) ? partWidth / 2 - 2.05f : partWidth, share = shown / partWidth;
                float zoom = Mathf.Min(100 / shown, (cardHeight - 52) / partHeight);
                GUI.DrawTextureWithTexCoords(new Rect(card.center.x - shown * zoom / 2, card.y + 8 + (cardHeight - 52 - partHeight * zoom) / 2, shown * zoom, partHeight * zoom),
                    RocketPartPainter.Picture(item.Kind, item.Value), new Rect(1 - share, 0, share, 1));
                GUI.Label(new Rect(card.x, card.yMax - 40, card.width, 18), RocketLayout.NameOf(item.Kind, item.Value), UiTheme.Centered);
                GUI.Label(new Rect(card.x, card.yMax - 22, card.width, 18), available ? PartDetails(item.Kind, item.Value) : "maximaal 1", UiTheme.Centered);
                if (!available) UiTheme.Fill(card, new Color(.05f, .08f, .125f, .65f));
                if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !card.Contains(Event.current.mousePosition)) continue;
                if (!available) { builderMessage = "Je mag maar een capsule gebruiken."; Event.current.Use(); continue; }
                var pointer = ToMeters(Event.current.mousePosition);
                item.X = pointer.x; item.Bottom = pointer.y - item.Height / 2;
                StartPartDrag(new PartDrag { Parts = new List<BuildPart> { item }, Pointer = pointer, IsNew = true, Before = RocketDesignEditor.CopyOf(builder.Parts) }, control);
            }
            GUI.Label(new Rect(panel.x + 14, panel.yMax - hint + 6, panel.width - 28, hint - 8), partCategory == 3 ? "Alles hier komt vanzelf aan beide kanten van een tank. Booster maken: eerst een zijkoppeling op de tank, daarna een tank, motor of vaste booster ernaast slepen." : "Onderdelen klikken aan elkaar vast. Sleep over het lege raster of Ctrl + klik: meer selecteren. Shift + slepen: hele raket. Muiswiel: zoomen, rechts slepen: schuiven.", UiTheme.Small);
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
            else
            {
                Add(PartKind.SideSeparator, 0, 1); Add(PartKind.FuelLine, 0, 1); Add(PartKind.Thruster, 0, 1); Add(PartKind.Legs, 0, 1);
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
                case PartKind.SideSeparator: return "voor boosters, los met X";
                case PartKind.FuelLine: return "booster voedt raket";
                case PartKind.Thruster: return "J L U O: duwen";
                case PartKind.Legs: return "uitklappen met G";
                case PartKind.Capsule: return RocketDesign.CapsuleMass.ToString("F0") + " kg";
                case PartKind.Nose: return RocketDesign.NoseMasses[value].ToString("F0") + " kg";
                case PartKind.Fins: return "per paar";
                case PartKind.HeatShield: return "tegen hitte";
                case PartKind.Parachute: return "voor de landing";
                default: return "koppelt los met X";
            }
        }

        private void DrawBuilderToolbar(Rect panel, RocketDesign design)
        {
            GUI.Box(panel, "");
            float x = panel.x + 8, y = panel.y + 8;
            Rect Next(float width) { var rect = new Rect(x, y, width, 34); x += width + 5; return rect; }
            if (GUI.Button(Next(34), "-")) ZoomBuilder(.8f, builderGrid.center);
            if (GUI.Button(Next(34), "+")) ZoomBuilder(1.25f, builderGrid.center);
            if (GUI.Button(Next(92), "Alles tonen")) ShowAllParts(MinBuilderZoom);
            if (GUI.Button(Next(88), "Leegmaken")) ResetBuilder(new List<BuildPart>());
            if (GUI.Button(Next(84), "Voorbeeld")) ResetBuilder(RocketDesign.CreateDefault().Parts);
            x = panel.xMax - 8 - 346;
            if (GUI.Button(Next(84), "Annuleren")) CloseRocketBuilder();
            GUI.enabled = design.Rocket.Count > 0;
            if (GUI.Button(Next(130), "Opslaan en terug")) SaveBuilder();
            if (GUI.Button(Next(122), DesignWarnings(design).Count > 0 ? "Toch lanceren" : "Lanceren", UiTheme.Primary)) { SaveBuilder(); StartDesignedFlight(); }
            GUI.enabled = true;
        }
        private void SaveBuilder()
        {
            builder.JoinSeparators();
            SaveRocketDesign(new RocketDesign(builder.Parts));
            CloseRocketBuilder();
        }
        private void ResetBuilder(List<BuildPart> parts)
        {
            builder = new RocketDesignEditor(parts); selectedParts.Clear(); builderMessage = null; resetBuilderView = true;
        }

        private void DrawBuilderStatus(Rect panel, RocketDesign design)
        {
            GUI.Box(panel, "");
            string message = builderMessage ?? (design.Rocket.Count == 0 ? "Het raster is leeg. Sleep onderdelen hierheen." :
                $"Hoogte: {design.TotalHeight:F1} m  |  Trappen: {design.Stages.Count}");
            if (selectedParts.Count > 0) message = selectedParts.Count + " geselecteerd: sleep ze samen, Delete = weggooien";
            int loose = builder.Parts.Count - design.Rocket.Count;
            if (loose > 0) message += $"  |  {loose} los (vliegt niet mee)";
            GUI.Label(new Rect(panel.x + 14, panel.y + 7, panel.width - 28, 18), message, UiTheme.Small);
            string warning = string.Join("  |  ", DesignWarnings(design));
            GUI.Label(new Rect(panel.x + 14, panel.y + 25, panel.width - 28, 31), warning, UiTheme.WarningText);
            bool over = partDrag != null && builderTrash.Contains(Event.current.mousePosition);
            GUI.Box(builderTrash, "", UiTheme.Danger);
            if (over) UiTheme.Outline(builderTrash, UiTheme.Warning, 3);
            GUI.Label(builderTrash, over ? "Loslaten = weggooien" : "PRULLENBAK", UiTheme.Centered);
        }

        private void StartPartDrag(PartDrag drag, int control)
        {
            sounds.Play(Sound.PartPickup, .5f);
            partDrag = drag; builderMessage = null; GUIUtility.hotControl = control; Event.current.Use();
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
                    if (GUIUtility.hotControl != 0 || !builderGrid.Contains(pointer)) break;
                    var part = e.button == 0 ? PartAt(pointer) : null;
                    if (part != null && e.control)
                    {
                        if (!selectedParts.Remove(part)) selectedParts.Add(part);
                        e.Use(); break;
                    }
                    if (part != null)
                    {
                        var before = RocketDesignEditor.CopyOf(builder.Parts);
                        // Grabbed at the copy on the other side: carry it from there.
                        double shift = !Hit(part, pointer) && builder.Mirrors().TryGetValue(part, out double mirror) ? mirror - part.X : 0;
                        var taken = e.shift ? builder.TakeStack(part) : selectedParts.Contains(part) ? builder.TakeParts(selectedParts, part) : builder.Take(part);
                        if (!selectedParts.Contains(part)) { selectedParts.Clear(); foreach (var moved in taken) moved.X += shift; }
                        StartPartDrag(new PartDrag { Parts = taken, Pointer = ToMeters(pointer), Before = before }, control);
                        break;
                    }
                    if (e.button == 0)
                    {
                        if (!e.control) selectedParts.Clear();
                        selectingParts = true; selectionStart = pointer; builderMessage = null;
                    }
                    else panningBuilder = true;
                    lastBuilderPointer = pointer; GUIUtility.hotControl = control; e.Use(); break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != control) break;
                    if (selectingParts) lastBuilderPointer = pointer;
                    if (panningBuilder) { builderCenter += ToMeters(lastBuilderPointer) - ToMeters(pointer); lastBuilderPointer = pointer; }
                    e.Use(); break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != control) break;
                    GUIUtility.hotControl = 0; panningBuilder = false;
                    if (selectingParts) SelectParts(pointer);
                    if (partDrag != null) FinishPartDrag(pointer);
                    e.Use(); break;
                case EventType.KeyDown:
                    if (partDrag == null) HandleBuilderKey(e);
                    break;
                case EventType.Repaint:
                    if (partDrag == null) break;
                    if (GUIUtility.hotControl != control) { CancelPartDrag(); break; }
                    // Scroll along when a part is held near the top or bottom of the grid.
                    if (!builderGrid.Contains(pointer)) break;
                    float speed = 350 / builderZoom * Time.unscaledDeltaTime;
                    if (pointer.y < builderGrid.y + 30) builderCenter.y += speed;
                    else if (pointer.y > builderGrid.yMax - 30) builderCenter.y -= speed;
                    break;
            }
        }
        private void SelectParts(Vector2 pointer)
        {
            selectingParts = false;
            var area = Between(selectionStart, pointer);
            foreach (var part in builder.Parts)
                if (area.Overlaps(GridRect(part)) && !selectedParts.Contains(part)) selectedParts.Add(part);
        }
        private static Rect Between(Vector2 a, Vector2 b) => new Rect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        private void HandleBuilderKey(Event e)
        {
            if (e.keyCode == KeyCode.Escape) selectedParts.Clear();
            else if (e.keyCode == KeyCode.A && e.control) { selectedParts.Clear(); selectedParts.AddRange(builder.Parts); }
            else if ((e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) && selectedParts.Count > 0)
            {
                builder.TakeParts(selectedParts, selectedParts[0]); selectedParts.Clear();
                builderMessage = "Verwijderd."; sounds.Play(Sound.PartRemove, .7f);
            }
            else return;
            e.Use();
        }
        private void MoveDraggedParts(Vector2 pointer)
        {
            var meters = ToMeters(pointer); var delta = meters - partDrag.Pointer;
            foreach (var part in partDrag.Parts) { part.X += delta.x; part.Bottom += delta.y; }
            partDrag.Pointer = meters;
        }
        private void CancelPartDrag()
        {
            builder = new RocketDesignEditor(partDrag.Before); selectedParts.Clear(); partDrag = null;
        }
        private void FinishPartDrag(Vector2 pointer)
        {
            if (builderTrash.Contains(pointer))
            {
                sounds.Play(Sound.PartRemove, .7f);
                if (!partDrag.IsNew) builderMessage = "Verwijderd.";
                selectedParts.Clear(); partDrag = null; return;
            }
            if (!builderGrid.Contains(pointer)) { CancelPartDrag(); return; }
            MoveDraggedParts(pointer);
            var place = builder.FindSnap(partDrag.Parts, partDrag.Pointer.y, SnapReach);
            builder.Place(partDrag.Parts, place);
            sounds.Play(place != null ? Sound.PartSnap : Sound.PartDrop, .7f);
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
                    var area = Between(selectionStart, pointer);
                    UiTheme.Fill(area, new Color(.25f, .72f, 1f, .14f)); UiTheme.Outline(area, UiTheme.Accent, 1);
                    return;
                }
                var hovered = !panningBuilder && builderGrid.Contains(pointer) ? PartAt(pointer) : null;
                if (hovered == null) return;
                UiTheme.Outline(GridRect(hovered), UiTheme.Accent, 1);
                GUI.Label(new Rect(pointer.x + 14, pointer.y + 12, 150, 24), RocketLayout.NameOf(hovered.Kind, hovered.Value), UiTheme.Tooltip);
                return;
            }
            MoveDraggedParts(pointer);
            var place = builderGrid.Contains(pointer) ? builder.FindSnap(partDrag.Parts, partDrag.Pointer.y, SnapReach) : null;
            RocketPartPainter.DrawParts(partDrag.Parts, ToGrid(0, 0), builderZoom);
            foreach (var part in partDrag.Parts)
            {
                UiTheme.Outline(GridRect(part), place != null ? UiTheme.Accent : new Color(1, 1, 1, .5f), 1);
            }
            if (place == null) return;
            // Mark the place where the parts will click on.
            RocketDesignEditor.Bounds(partDrag.Parts, out _, out double bottom, out double top);
            var corner = ToGrid(place.X - RocketLayout.BodyWidth / 2, place.Bottom);
            float width = (float)RocketLayout.BodyWidth * builderZoom, height = (float)(top - bottom) * builderZoom;
            if (place.Above == null) UiTheme.Outline(new Rect(corner.x, corner.y - height, width, height), UiTheme.Accent, 2);
            UiTheme.Fill(new Rect(corner.x - 14, corner.y - 2, width + 28, 4), UiTheme.Accent);
        }
    }
}
