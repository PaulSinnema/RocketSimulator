using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // Building on the squares of the grid; two parts never share a square.
    public sealed class RocketDesignEditor
    {
        private const int MaximumShift = 8;
        public List<BuildPart> Parts { get; }
        public RocketDesignEditor(IEnumerable<BuildPart> parts) { Parts = CopyOf(parts); RocketLayout.Fit(Parts); }

        public static List<BuildPart> CopyOf(IEnumerable<BuildPart> parts)
        {
            var copy = new List<BuildPart>();
            foreach (var part in parts) copy.Add(part.Copy());
            return copy;
        }
        public bool Has(PartKind kind) => Parts.Exists(p => p.Kind == kind);
        // The capsule, otherwise the computer of a rover, or null.
        public static BuildPart ControlOf(List<BuildPart> parts) => parts.Find(p => p.Kind == PartKind.Capsule) ?? parts.Find(p => p.Kind == PartKind.Cabin);

        public void Take(ICollection<BuildPart> parts) { Parts.RemoveAll(parts.Contains); RocketLayout.Fit(Parts); }

        // The nearest free place, as a shift in squares; false when everything around is taken.
        public bool FindPlace(List<BuildPart> dragged, out int columns, out int rows)
        {
            columns = rows = 0; double nearest = double.MaxValue;
            for (int x = -MaximumShift; x <= MaximumShift; x++)
                for (int y = -MaximumShift; y <= MaximumShift; y++)
                {
                    double distance = x * x + y * y;
                    if (distance >= nearest || !IsFree(dragged, x, y)) continue;
                    nearest = distance; columns = x; rows = y;
                }
            return nearest < double.MaxValue;
        }
        private bool IsFree(List<BuildPart> dragged, int columns, int rows)
        {
            Move(dragged, columns, rows);
            bool free = !dragged.Exists(d => Parts.Exists(d.Overlaps));
            Move(dragged, -columns, -rows);
            return free;
        }
        public static void Move(List<BuildPart> parts, int columns, int rows) { foreach (var part in parts) { part.Column += columns; part.Row += rows; } }

        public bool Place(List<BuildPart> dragged)
        {
            if (!FindPlace(dragged, out int columns, out int rows)) return false;
            Move(dragged, columns, rows); Parts.AddRange(dragged); RocketLayout.Fit(Parts);
            return true;
        }

        // A quarter turn clockwise around the middle of the parts.
        public static void Turn(List<BuildPart> parts)
        {
            Bounds(parts, out int left, out int bottom, out int right, out int top);
            RocketLayout.TurnRight(parts);
            Bounds(parts, out int newLeft, out int newBottom, out int newRight, out int newTop);
            Move(parts, (int)Math.Floor((left + right - newLeft - newRight) / 2.0), (int)Math.Floor((bottom + top - newBottom - newTop) / 2.0));
        }
        public static void Bounds(List<BuildPart> parts, out int left, out int bottom, out int right, out int top)
        {
            left = bottom = int.MaxValue; right = top = int.MinValue;
            foreach (var part in parts)
            { left = Math.Min(left, part.Column); right = Math.Max(right, part.EndColumn); bottom = Math.Min(bottom, part.Row); top = Math.Max(top, part.EndRow); }
        }

        // All parts that hold on to each other. A fuel line does not keep pieces together.
        public static List<BuildPart> Connected(List<BuildPart> grid, BuildPart start)
        {
            var found = new List<BuildPart> { start };
            for (int i = 0; i < found.Count; i++)
            {
                var part = found[i];
                if (part.Kind == PartKind.FuelLine && i > 0) continue;
                foreach (var other in grid) if (!found.Contains(other) && other.AttachedTo(part)) found.Add(other);
            }
            return found;
        }
        // The rocket that flies: the parts with the capsule, otherwise the largest group.
        public static List<BuildPart> MainRocket(List<BuildPart> grid)
        {
            var control = ControlOf(grid);
            if (control != null) return Connected(grid, control);
            var largest = new List<BuildPart>(); var seen = new HashSet<BuildPart>();
            foreach (var part in grid)
            {
                if (seen.Contains(part) || part.Kind == PartKind.FuelLine) continue;
                var group = Connected(grid, part); seen.UnionWith(group);
                if (group.Count > largest.Count) largest = group;
            }
            return largest.Count > 0 || grid.Count == 0 ? largest : new List<BuildPart> { grid[0] };
        }
        // Groups of parts that are not attached to the rocket.
        public static List<List<BuildPart>> LooseGroups(List<BuildPart> grid, List<BuildPart> rocket)
        {
            var rest = grid.FindAll(p => !rocket.Contains(p)); var groups = new List<List<BuildPart>>();
            while (rest.Count > 0) { var group = Connected(rest, rest[0]); groups.Add(group); rest.RemoveAll(group.Contains); }
            return groups;
        }
    }
}
