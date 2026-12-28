using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // A place where dragged parts click onto another part.
    public sealed class SnapPlace
    {
        public double X, Bottom;
        // The part that moves up to make room, or null at the end of a stack.
        public BuildPart Above;
    }

    // Free building: parts lie anywhere on the grid and click onto each other.
    public sealed class RocketDesignEditor
    {
        private const double Touching = .01, SideReach = 4.2, JoinDistance = 10;
        public List<BuildPart> Parts { get; }

        public RocketDesignEditor(IEnumerable<BuildPart> parts, bool copy = true) { Parts = copy || !(parts is List<BuildPart> own) ? CopyOf(parts) : own; }

        public static List<BuildPart> CopyOf(IEnumerable<BuildPart> parts)
        {
            var copy = new List<BuildPart>();
            foreach (var part in parts) copy.Add(part.Copy());
            return copy;
        }

        public bool HasCapsule => Parts.Exists(p => p.Kind == PartKind.Capsule);

        // All connected parts from bottom to top; side parts are not included.
        public List<BuildPart> StackOf(BuildPart part)
        {
            if (RocketLayout.IsPair(part.Kind)) part = HolderOf(part);
            var stack = new List<BuildPart>();
            if (part == null) return stack;
            for (var p = part; p != null; p = Below(p)) stack.Insert(0, p);
            for (var p = Above(part); p != null; p = Above(p)) stack.Add(p);
            return stack;
        }

        // Takes one part, with everything on its sides, off the grid; the parts above it move down.
        public List<BuildPart> Take(BuildPart part)
        {
            var taken = WithSides(new List<BuildPart> { part });
            if (!RocketLayout.IsPair(part.Kind))
            {
                var above = Above(part);
                if (above != null && Below(part) != null) MoveUp(above, -part.Height);
            }
            Parts.RemoveAll(taken.Contains);
            AlignFins();
            return taken;
        }

        public List<BuildPart> TakeStack(BuildPart part)
        {
            var taken = WithSides(StackOf(part));
            if (!taken.Contains(part)) taken.Add(part);
            Parts.RemoveAll(taken.Contains);
            return taken;
        }

        // Takes several parts; they keep their places relative to each other. The grabbed part comes first.
        public List<BuildPart> TakeParts(IEnumerable<BuildPart> selection, BuildPart grabbed)
        {
            var ordered = new List<BuildPart>(selection); var taken = new List<BuildPart>();
            ordered.Sort((a, b) => b.Bottom.CompareTo(a.Bottom));
            foreach (var part in ordered) if (Parts.Contains(part)) taken.AddRange(Take(part));
            // Side parts cannot connect to other parts, so a body part goes first.
            var first = !RocketLayout.IsPair(grabbed.Kind) ? grabbed : taken.Find(p => !RocketLayout.IsPair(p.Kind)) ?? grabbed;
            taken.Remove(first); taken.Insert(0, first);
            return taken;
        }

        // Finds the nearest joint for dragged parts, or null when they are clear of all others.
        public SnapPlace FindSnap(List<BuildPart> dragged, double pointerY, double reach)
        {
            if (dragged[0].Kind == PartKind.Fins) return FindFinSnap(dragged[0], pointerY, reach);
            if (RocketLayout.IsPair(dragged[0].Kind)) return FindSideSnap(dragged[0]);
            var booster = FindBoosterSnap(dragged, pointerY, reach);
            if (booster != null) return booster;
            Bounds(dragged, out double x, out double bottom, out double top);
            SnapPlace best = null; double closest = double.MaxValue; bool overlap = false;
            void Try(BuildPart part, double joint, double edge, SnapPlace place)
            {
                double distance = Math.Min(Math.Abs(edge - joint), Math.Abs(pointerY - joint)) + Math.Abs(x - part.X) * .1;
                if (distance < closest) { closest = distance; best = place; }
            }
            foreach (var part in Parts)
            {
                if (RocketLayout.IsPair(part.Kind) || Math.Abs(part.X - x) > SideReach) continue;
                overlap |= bottom < part.Top - Touching && top > part.Bottom + Touching;
                Try(part, part.Top, bottom, new SnapPlace { X = part.X, Bottom = part.Top, Above = Above(part) });
                if (Below(part) == null) Try(part, part.Bottom, top, new SnapPlace { X = part.X, Bottom = part.Bottom - (top - bottom) });
            }
            return overlap || closest <= reach ? best : null;
        }

        // Puts dragged parts on the grid, at a joint or loose where they are now.
        public void Place(List<BuildPart> dragged, SnapPlace place)
        {
            if (place != null)
            {
                Bounds(dragged, out double x, out double bottom, out double top);
                // A new side part replaces the same kind at that place.
                if (dragged.Count == 1 && RocketLayout.IsPair(dragged[0].Kind))
                    Parts.RemoveAll(p => p.Kind == dragged[0].Kind && Near(p.X, place.X) && Math.Abs(p.Bottom - place.Bottom) < p.Height - Touching);
                if (place.Above != null) MoveUp(place.Above, top - bottom);
                foreach (var part in dragged) { part.X += place.X - x; part.Bottom += place.Bottom - bottom; }
            }
            Parts.AddRange(dragged);
            AlignFins();
        }

        // The rocket that flies: the stack with the capsule, otherwise the largest one.
        public List<BuildPart> MainRocket() => WithSides(MainStack());
        public List<BuildPart> MainStack()
        {
            var rocket = new List<BuildPart>(); bool hasCapsule = false; var boosters = Mirrors();
            foreach (var part in Parts)
            {
                if (RocketLayout.IsPair(part.Kind) || Below(part) != null || boosters.ContainsKey(part)) continue;
                var stack = StackOf(part);
                bool capsule = stack.Exists(p => p.Kind == PartKind.Capsule);
                if (capsule && !hasCapsule || capsule == hasCapsule && stack.Count > rocket.Count) { rocket = stack; hasCapsule = capsule; }
            }
            return rocket;
        }

        // The parts of side boosters, with the place of the same part on the other side of the rocket.
        public Dictionary<BuildPart, double> Mirrors()
        {
            var mirrors = new Dictionary<BuildPart, double>();
            foreach (var separator in Parts)
            {
                var stack = separator.Kind == PartKind.SideSeparator ? SideStackOf(separator) : null;
                if (stack != null) foreach (var part in stack) mirrors[part] = 2 * separator.X - part.X;
            }
            return mirrors;
        }
        // The stack that touches a side separator, or null.
        public List<BuildPart> SideStackOf(BuildPart separator)
        {
            double middle = Middle(separator);
            foreach (int side in new[] { 1, -1 })
            {
                var part = Parts.Find(p => CanHangAside(p.Kind) && Near(p.X, separator.X + side * RocketLayout.SideOffset) && p.Bottom < middle && p.Top > middle);
                if (part != null && HolderOf(separator) != null) return StackOf(part);
            }
            return null;
        }
        private static bool CanHangAside(PartKind kind) => kind == PartKind.Tank || kind == PartKind.Engine || kind == PartKind.Nose;

        // Closes gaps above separators, so everything is connected before the launch.
        public void JoinSeparators()
        {
            foreach (var separator in Parts.FindAll(p => p.Kind == PartKind.Separator))
            {
                if (Above(separator) != null) continue;
                var own = StackOf(separator); BuildPart nearest = null;
                foreach (var part in Parts)
                    if (!RocketLayout.IsPair(part.Kind) && Below(part) == null && !own.Contains(part) && Math.Abs(part.X - separator.X) <= SideReach &&
                        part.Bottom >= separator.Bottom && part.Bottom - separator.Top <= JoinDistance && (nearest == null || part.Bottom < nearest.Bottom)) nearest = part;
                if (nearest == null) continue;
                double x = separator.X - nearest.X, y = separator.Top - nearest.Bottom;
                foreach (var part in WithSides(StackOf(nearest))) { part.X += x; part.Bottom += y; }
            }
        }

        private static bool Near(double a, double b) => Math.Abs(a - b) < Touching;
        private BuildPart BodyAt(double x, Func<BuildPart, double> edge, double y) => Parts.Find(p => !RocketLayout.IsPair(p.Kind) && Near(p.X, x) && Near(edge(p), y));
        private BuildPart Above(BuildPart part) => BodyAt(part.X, p => p.Bottom, part.Top);
        private BuildPart Below(BuildPart part) => BodyAt(part.X, p => p.Top, part.Bottom);
        private static double Middle(BuildPart part) => part.Bottom + part.Height / 2;
        // The body part that a side part hangs on.
        private BuildPart HolderOf(BuildPart side) => Parts.Find(p => !RocketLayout.IsPair(p.Kind) && Near(p.X, side.X) && Middle(side) >= p.Bottom && Middle(side) < p.Top && CanHold(p, side.Kind));
        private static bool CanHold(BuildPart body, PartKind side) => body.Kind == PartKind.Tank || side == PartKind.Thruster && body.Kind == PartKind.Capsule;
        public List<BuildPart> SidePartsOf(BuildPart body) => Parts.FindAll(p => RocketLayout.IsPair(p.Kind) && HolderOf(p) == body);

        // Adds side parts and the boosters that hang on them.
        private List<BuildPart> WithSides(List<BuildPart> stack)
        {
            var all = new List<BuildPart>(stack);
            for (int i = 0; i < all.Count; i++)
            {
                var more = RocketLayout.IsPair(all[i].Kind) ? all[i].Kind == PartKind.SideSeparator ? SideStackOf(all[i]) : null : SidePartsOf(all[i]);
                if (more != null) foreach (var part in more) if (!all.Contains(part)) all.Add(part);
            }
            return all;
        }

        private void MoveUp(BuildPart lowest, double distance)
        {
            var upper = new List<BuildPart>();
            for (var p = lowest; p != null; p = Above(p)) upper.Add(p);
            foreach (var part in WithSides(upper)) part.Bottom += distance;
        }

        // Fins belong at the lowest tank of a stage, also after tanks were inserted below.
        private void AlignFins()
        {
            foreach (var part in Parts)
            {
                if (part.Kind != PartKind.Fins) continue;
                var tank = HolderOf(part);
                if (tank == null) continue;
                part.Bottom = tank.Bottom;
                for (var below = Below(tank); below != null && below.Kind == PartKind.Tank; below = Below(below)) part.Bottom = below.Bottom;
            }
        }

        private SnapPlace FindFinSnap(BuildPart fins, double pointerY, double reach)
        {
            SnapPlace best = null; double closest = double.MaxValue; var boosters = Mirrors();
            foreach (var tank in Parts)
            {
                if (tank.Kind != PartKind.Tank || boosters.ContainsKey(tank) || Math.Abs(tank.X - fins.X) > SideReach || Below(tank)?.Kind == PartKind.Tank) continue;
                double distance = Math.Min(Math.Abs(fins.Bottom - tank.Bottom), Math.Abs(pointerY - tank.Bottom));
                var stack = StackOf(tank);
                bool onStack = pointerY > stack[0].Bottom && pointerY < stack[stack.Count - 1].Top;
                if (distance < closest && (onStack || distance <= reach)) { closest = distance; best = new SnapPlace { X = tank.X, Bottom = tank.Bottom }; }
            }
            return best;
        }

        // Other side parts slide freely along a tank; thrusters also fit on the capsule.
        private SnapPlace FindSideSnap(BuildPart side)
        {
            SnapPlace best = null; double closest = 1.5; var boosters = Mirrors(); double middle = Middle(side);
            foreach (var body in Parts)
            {
                if (!CanHold(body, side.Kind) || boosters.ContainsKey(body) || Math.Abs(body.X - side.X) > SideReach) continue;
                double low = body.Bottom + side.Height / 2, high = body.Top - side.Height / 2;
                if (body.Kind == PartKind.Capsule) { low = body.Bottom + 1.2; high = body.Bottom + 2.2; }
                // Taller than the tank: level with its bottom.
                if (high < low) low = high = Math.Min(low, body.Top - .1);
                double place = Math.Max(low, Math.Min(high, middle)), distance = Math.Abs(place - middle);
                if (distance < closest) { closest = distance; best = new SnapPlace { X = body.X, Bottom = place - side.Height / 2 }; }
            }
            return best;
        }

        // A place beside the rocket, at a side separator or at the end of a booster that already hangs there.
        private SnapPlace FindBoosterSnap(List<BuildPart> dragged, double pointerY, double reach)
        {
            if (!dragged.TrueForAll(p => CanHangAside(p.Kind))) return null;
            Bounds(dragged, out double x, out double bottom, out double top);
            foreach (var separator in Parts)
            {
                if (separator.Kind != PartKind.SideSeparator || HolderOf(separator) == null || Math.Abs(Math.Abs(x - separator.X) - RocketLayout.SideOffset) > 2.4) continue;
                var stack = SideStackOf(separator); double middle = Middle(separator);
                if (stack == null)
                {
                    if (middle < bottom - reach || middle > top + reach) continue;
                    double half = Math.Min(separator.Height, top - bottom) / 2;
                    return new SnapPlace { X = separator.X + (x < separator.X ? -1 : 1) * RocketLayout.SideOffset, Bottom = Math.Max(middle + half - (top - bottom), Math.Min(middle - half, bottom)) };
                }
                // Both sides belong to the same booster, so the nearest joint counts on either side.
                SnapPlace best = null; double closest = double.MaxValue; bool overlap = false;
                foreach (var part in stack)
                {
                    overlap |= bottom < part.Top - Touching && top > part.Bottom + Touching;
                    double upper = Math.Min(Math.Abs(bottom - part.Top), Math.Abs(pointerY - part.Top)), lower = Math.Min(Math.Abs(top - part.Bottom), Math.Abs(pointerY - part.Bottom));
                    if (upper < closest) { closest = upper; best = new SnapPlace { X = part.X, Bottom = part.Top, Above = Above(part) }; }
                    if (Below(part) == null && lower < closest) { closest = lower; best = new SnapPlace { X = part.X, Bottom = part.Bottom - (top - bottom) }; }
                }
                if (overlap || closest <= reach) return best;
            }
            return null;
        }

        // Position and height of the connected parts around the first dragged part.
        public static void Bounds(List<BuildPart> dragged, out double x, out double bottom, out double top)
        {
            var first = dragged[0]; x = first.X; bottom = first.Bottom; top = first.Top;
            for (bool grown = true; grown;)
            {
                grown = false;
                foreach (var part in dragged)
                {
                    if (RocketLayout.IsPair(part.Kind) || !Near(part.X, first.X)) continue;
                    if (Near(part.Top, bottom)) { bottom = part.Bottom; grown = true; }
                    if (Near(part.Bottom, top)) { top = part.Top; grown = true; }
                }
            }
        }
    }
}
