using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // Saved by number: do not change the values.
    public enum PartKind { Tank = 0, Engine = 1, Fins = 2, Capsule = 3, Nose = 4, HeatShield = 6, Parachute = 7, Separator = 8, SideSeparator = 9, FuelLine = 10, Thruster = 11, Legs = 12 }

    // A part on the builder grid, in metres. Side parts, such as fins, are a pair on both sides of the body.
    [Serializable]
    public sealed class BuildPart
    {
        public PartKind Kind;
        public int Value;
        public double X, Bottom;
        // Set by RocketLayout.Fit: width that matches the part below (0 = own width), and whether a part stands on top.
        [NonSerialized] public double FitWidth;
        [NonSerialized] public bool Covered;
        public double Width => FitWidth > 0 ? FitWidth : RocketLayout.WidthOf(Kind, Value);
        public double Height => RocketLayout.HeightOf(Kind, Value);
        public double Top => Bottom + Height;
        public BuildPart Copy() => new BuildPart { Kind = Kind, Value = Value, X = X, Bottom = Bottom };
    }

    // Sizes and names of the parts, equal to those of the flight model.
    public static class RocketLayout
    {
        public const double BodyWidth = 4.5, CapsuleTopWidth = 3, SideGap = .7;
        // Distance between the middle of the rocket and the middle of a side booster.
        public const double SideOffset = BodyWidth + SideGap;

        // Parts that hang on both sides of the body.
        public static bool IsPair(PartKind kind) => kind == PartKind.Fins || kind == PartKind.SideSeparator || kind == PartKind.FuelLine || kind == PartKind.Thruster || kind == PartKind.Legs;

        public static double FinWidth(int fins) => fins == 1 ? 1 : 1.7;

        public static double WidthOf(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Engine: return RocketDesign.Engines[value].Width;
                case PartKind.Fins: return BodyWidth + 2 * FinWidth(value);
                case PartKind.SideSeparator: case PartKind.FuelLine: return BodyWidth + 2 * SideGap;
                case PartKind.Thruster: return BodyWidth + 1.3;
                case PartKind.Legs: return BodyWidth + 1.8;
                case PartKind.Capsule: return 4.3;
                case PartKind.Parachute: return 3;
                case PartKind.Separator: return 4.7;
                default: return BodyWidth;
            }
        }

        public static double HeightOf(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Tank: return RocketDesign.Tanks[value].Height;
                case PartKind.Engine: return RocketDesign.Engines[value].Height;
                case PartKind.Fins: return 3.2;
                case PartKind.SideSeparator: return 2;
                case PartKind.FuelLine: return 1.2;
                case PartKind.Thruster: return 1.3;
                case PartKind.Legs: return 6;
                case PartKind.Capsule: return 7;
                case PartKind.Nose: return RocketDesign.NoseHeights[value];
                case PartKind.HeatShield: return .5;
                default: return .8;
            }
        }

        public static string NameOf(PartKind kind, int value)
        {
            switch (kind)
            {
                case PartKind.Tank: return RocketDesign.Tanks[value].Name;
                case PartKind.Engine: return RocketDesign.Engines[value].Solid ? RocketDesign.Engines[value].Name : "Motor " + RocketDesign.Engines[value].Name;
                case PartKind.SideSeparator: return "Zijkoppeling";
                case PartKind.FuelLine: return "Brandstofleiding";
                case PartKind.Thruster: return "Stuurraketjes";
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
                case PartKind.Fins: return value * 300;
                case PartKind.Capsule: return RocketDesign.CapsuleMass;
                case PartKind.Nose: return RocketDesign.NoseMasses[value];
                case PartKind.HeatShield: return 600;
                case PartKind.SideSeparator: return 400;
                case PartKind.FuelLine: return 100;
                case PartKind.Thruster: return 500;
                case PartKind.Legs: return 900;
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
                default: return value == 0 && (IsPair(kind) || kind == PartKind.Capsule || kind == PartKind.HeatShield || kind == PartKind.Parachute || kind == PartKind.Separator);
            }
        }

        // Makes nose cones and parachutes as wide as the top of the part below them.
        public static void Fit(List<BuildPart> parts)
        {
            var ordered = new List<BuildPart>(parts);
            ordered.Sort((a, b) => a.Bottom.CompareTo(b.Bottom));
            foreach (var part in ordered)
            {
                part.FitWidth = 0;
                part.Covered = ordered.Exists(p => !IsPair(p.Kind) && Touches(part, p));
                if (part.Kind != PartKind.Nose && part.Kind != PartKind.Parachute) continue;
                var below = ordered.Find(p => !IsPair(p.Kind) && p.Kind != PartKind.Nose && Touches(p, part));
                if (below != null) part.FitWidth = below.Kind == PartKind.Capsule ? CapsuleTopWidth : below.Kind == PartKind.Engine && !RocketDesign.Engines[below.Value].Solid ? below.Width * .8 : below.Width;
            }
        }
        private static bool Touches(BuildPart lower, BuildPart upper) => Math.Abs(lower.X - upper.X) < .01 && Math.Abs(lower.Top - upper.Bottom) < .01;

        // Stacks parts from bottom to top at (0,0); side parts belong to the part after them.
        public static List<BuildPart> Stack(params (PartKind Kind, int Value)[] items)
        {
            var parts = new List<BuildPart>();
            double y = 0;
            foreach (var item in items)
            {
                var part = new BuildPart { Kind = item.Kind, Value = item.Value, Bottom = y };
                parts.Add(part);
                if (!IsPair(item.Kind)) y = part.Top;
            }
            return parts;
        }
    }
}
