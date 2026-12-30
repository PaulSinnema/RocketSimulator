using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // Saved by number: do not change the values, and do not use 5, 11, 13 and 14 again.
    public enum PartKind { Tank = 0, Engine = 1, Fins = 2, Capsule = 3, Nose = 4, HeatShield = 6, Parachute = 7, Separator = 8, SideSeparator = 9, FuelLine = 10, Legs = 12, Wheel = 15, Frame = 16, Cabin = 17 }

    // A part on the squares of the builder grid. Side parts, such as fins, stand to the right of the body unless they are mirrored.
    [Serializable]
    public sealed class BuildPart
    {
        public PartKind Kind;
        public int Value;
        // The lower left square, and quarter turns clockwise.
        public int Column, Row, Rotation;
        public bool Mirror;
        // Set by RocketLayout.Fit: width that matches the part below (0 = own width), and whether a part stands on top.
        [NonSerialized] public double FitWidth;
        [NonSerialized] public bool Covered;
        public int Columns => Rotation % 2 == 0 ? RocketLayout.ColumnsOf(Kind, Value) : RocketLayout.RowsOf(Kind, Value);
        public int Rows => Rotation % 2 == 0 ? RocketLayout.RowsOf(Kind, Value) : RocketLayout.ColumnsOf(Kind, Value);
        public int EndColumn => Column + Columns;
        public int EndRow => Row + Rows;
        // Middle and lower edge in metres.
        public double X => (Column + Columns / 2.0) * RocketLayout.Cell;
        public double Bottom => Row * RocketLayout.Cell;
        public double Top => EndRow * RocketLayout.Cell;
        // Size of the picture in metres, before turning.
        public double Width => FitWidth > 0 ? FitWidth : RocketLayout.WidthOf(Kind, Value);
        public double Height => RocketLayout.HeightOf(Kind, Value);
        public BuildPart Copy() => new BuildPart { Kind = Kind, Value = Value, Column = Column, Row = Row, Rotation = Rotation, Mirror = Mirror };
        public bool Overlaps(BuildPart other) => Column < other.EndColumn && EndColumn > other.Column && Row < other.EndRow && EndRow > other.Row;

        // Whether another part lies against the whole length (or any piece) of a side: 0 = top, 1 = right, 2 = bottom, 3 = left of the unturned part.
        public bool Meets(BuildPart other, int side, bool whole)
        {
            side = (side + Rotation) % 4;
            bool upright = side % 2 == 0;
            if (upright ? (side == 0 ? other.Row != EndRow : other.EndRow != Row) : side == 1 ? other.Column != EndColumn : other.EndColumn != Column) return false;
            int start = upright ? Column : Row, end = upright ? EndColumn : EndRow, first = upright ? other.Column : other.Row, last = upright ? other.EndColumn : other.EndRow;
            return whole ? first <= start && last >= end : first < end && last > start;
        }
        // Parts that touch are attached. A nose cone only holds on to the part below it, and an engine only to the tank above it and the separator below it.
        public bool AttachedTo(BuildPart other)
        {
            if (other.Kind == PartKind.Nose) return Kind != PartKind.Nose && other.Meets(this, 2, false) && Kind != PartKind.Engine && !RocketLayout.IsSide(Kind);
            if (Kind == PartKind.Nose) return other.AttachedTo(this);
            if (Kind == PartKind.Engine) return other.Kind == PartKind.Tank && Meets(other, 0, true) || other.Kind == PartKind.Separator && Meets(other, 2, true);
            if (other.Kind == PartKind.Engine) return other.AttachedTo(this);
            for (int side = 0; side < 4; side++) if (Meets(other, side, false)) return true;
            return false;
        }
    }

    // Sizes and names of the parts, equal to those of the flight model.
    public static class RocketLayout
    {
        // Size of one square of the grid in metres.
        public const double Cell = 1.5;
        public const int BodyColumns = 3;
        public const double BodyWidth = BodyColumns * Cell, CapsuleTopWidth = 3;

        // Parts that hang on the side of the body.
        public static bool IsSide(PartKind kind) => kind == PartKind.Fins || kind == PartKind.SideSeparator || kind == PartKind.FuelLine || kind == PartKind.Legs || kind == PartKind.Wheel;

        // Saved by number, so new sizes come at the end.
        public static readonly (int Columns, int Rows)[] Frames = { (1, 1), (4, 1), (2, 1), (3, 1), (6, 1), (2, 2) };

        // Parts from which a rocket or rover can be controlled.
        public static bool IsControl(PartKind kind) => kind == PartKind.Capsule || kind == PartKind.Cabin;

        public static int ColumnsOf(PartKind kind, int value) => IsSide(kind) ? 1 : kind == PartKind.Frame ? Frames[value].Columns : BodyColumns;
        public static int RowsOf(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Tank: return RocketDesign.Tanks[value].Rows;
                case PartKind.Engine: return RocketDesign.Engines[value].Rows;
                case PartKind.Fins: return value + 1;
                case PartKind.Legs: return 4;
                case PartKind.Capsule: return 5;
                case PartKind.Frame: return Frames[value].Rows;
                case PartKind.Nose: return value + 1;
                default: return 1;
            }
        }
        public static double WidthOf(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Engine: return RocketDesign.Engines[value].Width;
                case PartKind.Capsule: return 4.3;
                case PartKind.Parachute: return 3;
                default: return ColumnsOf(kind, value) * Cell;
            }
        }
        public static double HeightOf(PartKind kind, int value) => RowsOf(kind, value) * Cell;

        public static string NameOf(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Tank: return RocketDesign.Tanks[value].Name;
                case PartKind.Engine: return "Motor " + RocketDesign.Engines[value].Name;
                case PartKind.SideSeparator: return "Zijscheider";
                case PartKind.FuelLine: return "Brandstofleiding";
                case PartKind.Wheel: return "Roverwiel";
                case PartKind.Frame: return "Frame " + Frames[value].Rows + " x " + Frames[value].Columns;
                case PartKind.Cabin: return "Rovercomputer";
                case PartKind.Legs: return "Landingspoten";
                case PartKind.Fins: return RocketDesign.FinNames[value];
                case PartKind.Capsule: return "Capsule";
                case PartKind.Nose: return RocketDesign.NoseNames[value];
                case PartKind.HeatShield: return "Hitteschild";
                case PartKind.Parachute: return "Parachute";
                default: return "Trap";
            }
        }

        public static double DryMassOf(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Tank: return RocketDesign.Tanks[value].Dry;
                case PartKind.Engine: return RocketDesign.Engines[value].Dry;
                case PartKind.Fins: return value * 150;
                case PartKind.Capsule: return RocketDesign.CapsuleMass;
                case PartKind.Nose: return RocketDesign.NoseMasses[value];
                case PartKind.HeatShield: return 600;
                case PartKind.SideSeparator: return 200;
                case PartKind.FuelLine: return 50;
                case PartKind.Wheel: return 200;
                case PartKind.Frame: return 15 + 85 * Frames[value].Columns * Frames[value].Rows;
                case PartKind.Cabin: return 400;
                case PartKind.Legs: return 450;
                case PartKind.Parachute: return 400;
                default: return 350;
            }
        }

        // Rejects parts from a damaged or newer save.
        public static bool Exists(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Tank: return value >= 0 && value < RocketDesign.Tanks.Length;
                case PartKind.Engine: return value >= 0 && value < RocketDesign.Engines.Length;
                case PartKind.Fins: return value > 0 && value < RocketDesign.FinNames.Length;
                case PartKind.Nose: return value > 0 && value < RocketDesign.NoseNames.Length;
                case PartKind.Frame: return value >= 0 && value < Frames.Length;
                default: return value == 0 && (IsSide(kind) || IsControl(kind) || kind == PartKind.HeatShield || kind == PartKind.Parachute || kind == PartKind.Separator);
            }
        }

        // Turns side parts towards the body they touch, and makes nose cones and parachutes as wide as the part below them.
        public static void Fit(List<BuildPart> parts)
        {
            var ordered = new List<BuildPart>(parts);
            ordered.Sort((a, b) => a.Kind == b.Kind ? 0 : a.Kind == PartKind.Parachute ? -1 : b.Kind == PartKind.Parachute ? 1 : 0);
            foreach (var part in ordered)
            {
                part.FitWidth = 0;
                part.Covered = ordered.Exists(p => !IsSide(p.Kind) && part.Meets(p, 0, true));
                if (IsSide(part.Kind))
                {
                    bool Holds(int side) => ordered.Exists(p => !IsSide(p.Kind) && p.Kind != PartKind.Engine && p.Kind != PartKind.Nose && part.Meets(p, side, false));
                    if (!Holds(part.Mirror ? 1 : 3) && Holds(part.Mirror ? 3 : 1)) part.Mirror = !part.Mirror;
                }
                if (part.Kind != PartKind.Nose && part.Kind != PartKind.Parachute) continue;
                var below = ordered.Find(p => !IsSide(p.Kind) && p.Kind != PartKind.Nose && p.Rotation == part.Rotation && part.Meets(p, 2, true));
                part.FitWidth = below == null ? 0 : below.Kind == PartKind.Capsule ? CapsuleTopWidth : below.Kind == PartKind.Parachute ? below.Width : BodyWidth;
            }
        }

        // Stacks parts from bottom to top; side parts come on both sides of the part after them.
        public static List<BuildPart> Stack(params (PartKind Kind, int Value)[] items)
        {
            var parts = new List<BuildPart>(); int row = 0;
            foreach (var item in items)
            {
                var part = new BuildPart { Kind = item.Kind, Value = item.Value, Row = row };
                parts.Add(part);
                if (!IsSide(item.Kind)) { row = part.EndRow; continue; }
                part.Column = BodyColumns;
                parts.Add(new BuildPart { Kind = item.Kind, Value = item.Value, Row = row, Column = -1, Mirror = true });
            }
            return parts;
        }

        // The same parts a quarter turn clockwise, around the origin.
        public static void TurnRight(List<BuildPart> parts)
        {
            foreach (var part in parts)
            {
                int row = -part.EndColumn; part.Column = part.Row; part.Row = row; part.Rotation = (part.Rotation + 1) % 4;
            }
        }
    }
}
