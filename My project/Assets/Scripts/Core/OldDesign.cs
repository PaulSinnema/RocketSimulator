using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // A part as it was saved before the grid had squares, in metres. Side parts were pairs, and side boosters were saved once.
    [Serializable]
    public sealed class OldPart
    {
        public int Kind, Value;
        public double X, Bottom;
        public double Height
        {
            get
            {
                switch (Kind)
                {
                    case 0: return new[] { 3.0, 5, 8, 13, 22, 34 }[Value];
                    case 1: return new[] { 3.0, 4, 5, 6, 7, 5, 16 }[Value];
                    case 3: return 7;
                    case 4: return Value == 1 ? 3 : 5;
                    case 5: return 2;
                    case 6: return .5;
                    default: return .8;
                }
            }
        }
    }

    // Puts an old rocket on the squares.
    public static class OldDesign
    {
        private const int Payload = 5, SolidBooster = 6;
        public static List<BuildPart> Convert(List<OldPart> old)
        {
            var result = new List<BuildPart>();
            old.RemoveAll(p => p == null || !Known(p));
            foreach (var part in old) if (part.Kind == (int)PartKind.Capsule) part.Value = 0;
            var pairs = old.FindAll(p => RocketLayout.IsSide((PartKind)p.Kind)); var body = old.FindAll(p => !pairs.Contains(p));
            body.Sort((a, b) => a.Bottom.CompareTo(b.Bottom));
            var stacks = new List<List<OldPart>>();
            foreach (var part in body)
            {
                var stack = stacks.Find(s => Math.Abs(s[0].X - part.X) < .01 && Math.Abs(s[s.Count - 1].Bottom + s[s.Count - 1].Height - part.Bottom) < .05);
                if (stack == null) stacks.Add(stack = new List<OldPart>());
                stack.Add(part);
            }
            stacks.Sort((a, b) => b.Count.CompareTo(a.Count));
            foreach (var stack in stacks)
            {
                // A stack that hung on a side separator comes on both sides.
                var holder = pairs.Find(p => p.Kind == (int)PartKind.SideSeparator && Math.Abs(Math.Abs(p.X - stack[0].X) - 5.2) < .05 && p.Bottom + 1 > stack[0].Bottom && p.Bottom + 1 < stack[stack.Count - 1].Bottom + stack[stack.Count - 1].Height);
                int column = Squares(stack[0].X - 2.25), row = Squares(stack[0].Bottom);
                if (holder == null) { AddStack(result, stack, pairs, column, row); continue; }
                int middle = Squares(holder.X - 2.25);
                AddStack(result, stack, pairs, middle + 4, row); AddStack(result, stack, pairs, middle - 4, row);
            }
            return result;
        }
        private static int Squares(double meters) => (int)Math.Round(meters / RocketLayout.Cell);
        private static bool Known(OldPart part) => part.Kind == Payload || part.Kind == (int)PartKind.Engine && part.Value == SolidBooster || part.Kind == (int)PartKind.Capsule || RocketLayout.Exists((PartKind)part.Kind, part.Value);

        private static void AddStack(List<BuildPart> result, List<OldPart> stack, List<OldPart> pairs, int column, int row)
        {
            foreach (var old in stack)
            {
                if (old.Kind == Payload) continue;
                int first = row;
                void Add(PartKind kind, int value) { var part = new BuildPart { Kind = kind, Value = value, Column = column, Row = row }; row = part.EndRow; AddFree(result, part); }
                // The solid booster became an engine with a tank.
                if (old.Kind == (int)PartKind.Engine && old.Value == SolidBooster) { Add(PartKind.Engine, 2); Add(PartKind.Tank, 3); }
                else Add((PartKind)old.Kind, old.Value);
                foreach (var pair in pairs)
                {
                    if (Math.Abs(pair.X - old.X) > .01 || pair.Bottom < old.Bottom - .01 || pair.Bottom >= old.Bottom + old.Height) continue;
                    int height = RocketLayout.RowsOf((PartKind)pair.Kind, pair.Value), place = first + Math.Max(0, Math.Min(Squares(pair.Bottom - old.Bottom), row - first - height));
                    foreach (int side in new[] { BodyRight, -1 })
                        AddFree(result, new BuildPart { Kind = (PartKind)pair.Kind, Value = pair.Value, Column = column + side, Row = place, Mirror = side < 0 });
                }
            }
        }
        private const int BodyRight = RocketLayout.BodyColumns;
        private static void AddFree(List<BuildPart> parts, BuildPart part) { if (!parts.Exists(part.Overlaps)) parts.Add(part); }
    }
}
