using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // A part of the rocket, with its middle beside the axis and its lower edge above the bottom of its section.
    public sealed class PlacedPart
    {
        public BuildPart Part;
        public double X, Bottom;
        public double Middle => Bottom + Part.Rows * RocketLayout.Cell / 2;
        // Turns a direction of the unturned part, such as (0,1) for its top, into one of the rocket (right, forward).
        public DoubleVector2 Turn(double right, double up)
        {
            if (Part.Mirror) right = -right;
            for (int i = 0; i < Part.Rotation; i++) { double old = right; right = up; up = -old; }
            return new DoubleVector2(right, up);
        }
    }

    // Parts that stay together until they are separated.
    public class RocketPiece
    {
        public List<PlacedPart> Parts { get; } = new List<PlacedPart>();
        public double Height { get; protected set; }
        public double DryMass { get; private set; }
        public double Fuel { get; private set; }
        // Mass with full tanks times the distance beside the axis.
        internal double Moment { get; private set; }
        // Furthest edges beside the axis.
        public double Left { get; private set; }
        public double Right { get; private set; }
        public List<PlacedPart> Engines => Parts.FindAll(p => p.Part.Kind == PartKind.Engine);
        public bool Pointed => Has(PartKind.Nose);
        public bool Has(PartKind kind) => Count(kind) > 0;
        public int Count(PartKind kind) => Parts.FindAll(p => p.Part.Kind == kind).Count;

        internal void Add(IEnumerable<BuildPart> parts, double axis, double bottom)
        {
            foreach (var part in parts)
            {
                double x = part.X - axis, half = part.Columns * RocketLayout.Cell / 2;
                Parts.Add(new PlacedPart { Part = part, X = x, Bottom = part.Bottom - bottom });
                double dry = RocketLayout.DryMassOf(part.Kind, part.Value), fuel = part.Kind == PartKind.Tank ? RocketDesign.Tanks[part.Value].Fuel : 0;
                DryMass += dry; Fuel += fuel; Moment += (dry + fuel) * x;
                Left = Parts.Count == 1 ? x - half : Math.Min(Left, x - half); Right = Parts.Count == 1 ? x + half : Math.Max(Right, x + half);
            }
        }
        internal double CenterX => DryMass + Fuel > 0 ? Moment / (DryMass + Fuel) : 0;
        // Corners, wheels and feet that can touch the ground, from the axis and the bottom of this piece.
        internal List<TouchPoint> TouchPoints()
        {
            var touch = new List<TouchPoint>(); double low = double.MaxValue;
            foreach (var part in Parts) if (part.Part.Kind == PartKind.Legs) low = Math.Min(low, part.Bottom);
            foreach (var part in Parts)
            {
                var kind = part.Part.Kind; double height = part.Part.Height / 2, wide = kind == PartKind.Engine ? part.Part.Width / 2 : RocketLayout.ColumnsOf(kind) * RocketLayout.Cell / 2;
                if (kind == PartKind.FuelLine) continue;
                if (kind == PartKind.Wheel) { touch.Add(new TouchPoint(part.X, part.Middle, RocketLayout.Cell / 2)); continue; }
                double narrow = kind == PartKind.Nose ? 0 : kind == PartKind.Capsule ? RocketLayout.CapsuleTopWidth / 2 : wide;
                foreach (int side in new[] { -1, 1 })
                {
                    var bottom = part.Turn(side * wide, -height); var top = part.Turn(side * narrow, height);
                    touch.Add(new TouchPoint(part.X + bottom.X, part.Middle + bottom.Y)); touch.Add(new TouchPoint(part.X + top.X, part.Middle + top.Y));
                }
                if (kind != PartKind.Legs || part.Part.Rotation != 0 || part.Bottom > low + .1) continue;
                // The same place as the drawn foot.
                int outward = part.Part.Mirror ? -1 : 1;
                touch.Add(new TouchPoint(part.X + outward * (2.35 + .28 * part.Bottom - RocketLayout.Cell / 2), -RocketController.LegReach, 0, true));
            }
            return touch;
        }

        // All engines burn together, so they act as one. A piece without an engine gets one that is never switched on.
        internal RocketEngine CreateEngine(out DoubleVector2 push) => Combine(Engines, out push) ?? new RocketEngine(1, 1);
        // Null without engines.
        internal static RocketEngine Combine(List<PlacedPart> engines, out DoubleVector2 push)
        {
            double thrust = 0, flow = 0, seaLevel = 0; push = new DoubleVector2(0, 0);
            foreach (var engine in engines)
            {
                var spec = RocketDesign.Engines[engine.Part.Value];
                thrust += spec.Thrust; flow += spec.Thrust / spec.Isp; seaLevel += spec.Thrust * spec.SeaLevel; push += engine.Turn(0, 1) * spec.Thrust;
            }
            if (thrust <= 0) { push = new DoubleVector2(0, 1); return null; }
            push /= thrust;
            return new RocketEngine(thrust, thrust / flow, seaLevel / thrust);
        }
    }

    // Parts beside a section, held by a side separator.
    public sealed class SidePiece : RocketPiece
    {
        // Middle beside the axis, and height above the bottom of the section.
        public double X { get; }
        public double Bottom { get; }
        internal SidePiece(List<BuildPart> parts, double axis, double sectionBottom)
        {
            double left = double.MaxValue, right = double.MinValue, bottom = double.MaxValue, top = double.MinValue;
            foreach (var part in parts)
            {
                if (part.Kind != PartKind.SideSeparator)
                { left = Math.Min(left, part.Column); right = Math.Max(right, part.EndColumn); }
                bottom = Math.Min(bottom, part.Bottom); top = Math.Max(top, part.Top);
            }
            double middle = (left + right) / 2 * RocketLayout.Cell;
            X = middle - axis; Bottom = bottom - sectionBottom; Height = top - bottom;
            Add(parts, middle, bottom);
        }
    }

    // The parts of a rocket up to and including one separator.
    public sealed class RocketSection : RocketPiece
    {
        public List<SidePiece> Sides { get; } = new List<SidePiece>();
        // Engines of the next section inside the open frame of this separator.
        public List<PlacedPart> CoveredEngines { get; } = new List<PlacedPart>();
        // The engines of this section take the fuel of the side pieces first.
        public bool FuelLine { get; internal set; }
        // Whether a separator lets go of this section.
        public bool Separates { get; internal set; }
        public int Fins { get { int size = 0; foreach (var part in Parts) if (part.Part.Kind == PartKind.Fins) size += part.Part.Value; return size; } }
        public double SideFuel { get { double fuel = 0; foreach (var side in Sides) fuel += side.Fuel; return fuel; } }
        public bool SideEngines => Sides.Exists(s => s.Engines.Count > 0);
        internal RocketSection(IEnumerable<BuildPart> parts, double axis, double bottom, double top) { Add(parts, axis, bottom); Height = Math.Max(.01, top - bottom); }
    }

    // A flight-ready view of the parts on the builder grid. Any combination of parts is allowed.
    public sealed class RocketDesign
    {
        public readonly struct TankSpec
        {
            public readonly string Name;
            public readonly double Dry, Fuel;
            // Height in squares of the grid.
            public readonly int Rows;
            public TankSpec(string name, double dry, double fuel, int rows)
            { Name = name; Dry = dry; Fuel = fuel; Rows = rows; }
        }
        public readonly struct EngineSpec
        {
            public readonly string Name;
            public readonly double Dry, Thrust, Isp, Width, SeaLevel;
            public readonly int Rows;
            public EngineSpec(string name, double dry, double thrust, double isp, int rows, double width, double seaLevel = 1)
            { Name = name; Dry = dry; Thrust = thrust; Isp = isp; Rows = rows; Width = width; SeaLevel = seaLevel; }
        }
        public static readonly TankSpec[] Tanks = {
            new TankSpec("Tank XS", 500, 7000, 2), new TankSpec("Tank S", 1000, 15000, 3),
            new TankSpec("Tank M", 2000, 30000, 5), new TankSpec("Tank L", 4000, 60000, 9),
            new TankSpec("Tank XL", 8000, 120000, 15), new TankSpec("Tank XXL", 15000, 220000, 23)
        };
        public static readonly EngineSpec[] Engines = {
            new EngineSpec("Vonk", 650, 400000, 315, 2, 2.2),
            new EngineSpec("Reiziger", 1200, 900000, 380, 3, 3.1),
            new EngineSpec("Atlas", 3500, 2000000, 350, 3, 3.7),
            new EngineSpec("Titan", 7000, 5000000, 340, 4, 4.3),
            new EngineSpec("Nova", 12000, 9000000, 330, 5, 4.5),
            new EngineSpec("Zephyr", 900, 700000, 460, 3, 4.2, .3)
        };
        public static readonly string[] NoseNames = { "Geen neuskegel", "Korte neuskegel", "Slanke neuskegel" };
        public static readonly double[] NoseMasses = { 0, 250, 400 };
        public const double CapsuleMass = 4000;
        public static readonly string[] FinNames = { "Geen vinnen", "Kleine vinnen", "Grote vinnen" };

        // The whole grid, including loose parts.
        public List<BuildPart> Parts { get; }
        // The parts on the grid that fly, from bottom to top.
        public List<BuildPart> Rocket { get; }
        public List<RocketSection> Stages { get; } = new List<RocketSection>();
        // What remains after the last separation.
        public RocketSection Top { get; }

        public RocketDesign(IEnumerable<BuildPart> grid)
        {
            Parts = RocketDesignEditor.CopyOf(grid);
            RocketLayout.Fit(Parts);
            Rocket = RocketDesignEditor.MainRocket(Parts);
            // The capsule points up at the launch.
            var flying = RocketDesignEditor.CopyOf(Rocket); var capsule = flying.Find(p => p.Kind == PartKind.Capsule);
            while (capsule != null && capsule.Rotation != 0) RocketLayout.TurnRight(flying);
            RocketLayout.Fit(flying);

            var tree = new SeparationTree(flying); var chain = tree.Chain;
            var root = chain.Count > 0 ? chain[chain.Count - 1].Parts : new List<BuildPart>();
            var main = capsule ?? (chain.Count == 0 ? null : chain[0].Parts.Find(p => p.Kind == PartKind.Engine) ?? chain[0].Parts.Find(p => !RocketLayout.IsSide(p.Kind)) ?? chain[0].Parts[0]);
            double axis = main?.X ?? 0;
            // Without a separator above them, the last engine and tanks stay attached.
            double limit = double.MinValue;
            foreach (var part in root) if (part.Kind == PartKind.Tank || part.Kind == PartKind.Engine) limit = Math.Max(limit, part.Top);
            var top = root.FindAll(p => p.Bottom >= limit - .01);
            double topBottom = top.Count > 0 ? Lowest(top) : Highest(root), above = topBottom;
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                var piece = chain[i]; bool last = i == chain.Count - 1;
                var parts = last ? root.FindAll(p => !top.Contains(p)) : piece.Parts;
                if (last && parts.Count == 0 && piece.Sides.Count == 0) continue;
                double bottom = parts.Count > 0 ? Math.Min(Lowest(parts), above) : above;
                var section = new RocketSection(parts, axis, bottom, above) { Separates = !last };
                foreach (var side in piece.Sides) section.Sides.Add(new SidePiece(side, axis, bottom));
                section.FuelLine = piece.FuelLine;
                if (i + 1 < chain.Count)
                    foreach (var engine in chain[i + 1].Parts)
                        if (engine.Kind == PartKind.Engine && parts.Exists(p => p.Kind == PartKind.Separator && engine.AttachedTo(p)))
                            section.CoveredEngines.Add(new PlacedPart { Part = engine, X = engine.X - axis, Bottom = engine.Bottom - bottom });
                Stages.Insert(0, section); above = bottom;
            }
            Top = new RocketSection(top, axis, topBottom, top.Count > 0 ? Highest(top) : topBottom);
        }
        private static double Lowest(List<BuildPart> parts) { double low = double.MaxValue; foreach (var part in parts) low = Math.Min(low, part.Bottom); return low; }
        private static double Highest(List<BuildPart> parts) { double high = 0; for (int i = 0; i < parts.Count; i++) high = i == 0 ? parts[i].Top : Math.Max(high, parts[i].Top); return high; }

        public static RocketDesign CreateDefault() => new RocketDesign(RocketLayout.Stack(
            (PartKind.Engine, 3), (PartKind.Fins, 1), (PartKind.Tank, 5), (PartKind.Separator, 0),
            (PartKind.Engine, 1), (PartKind.Tank, 3), (PartKind.Separator, 0),
            (PartKind.HeatShield, 0), (PartKind.Capsule, 0), (PartKind.Parachute, 0)));

        // The flight model needs a mass and a length above zero.
        public double TopMass => Math.Max(1, Top.DryMass);
        public double TopHeight => Math.Max(.01, Top.Height);
        public bool HeatShield => Top.Parts.Exists(p => p.Part.Kind == PartKind.HeatShield && p.Bottom < .01);
        public bool Parachute => Top.Has(PartKind.Parachute);
        // Place of the parachute beside the axis and above the bottom of the last section.
        public DoubleVector2 ParachutePlace
        {
            get
            {
                var pack = Top.Parts.Find(p => p.Part.Kind == PartKind.Parachute);
                return pack == null ? new DoubleVector2(0, Top.Height) : new DoubleVector2(pack.X, pack.Middle) + pack.Turn(0, RocketLayout.Cell / 2);
            }
        }
        public double TotalHeight { get { double height = Top.Height; foreach (var stage in Stages) height += stage.Height; return height; } }
        public double TotalMass(double fuelMultiplier)
        {
            double mass = Top.DryMass;
            foreach (var stage in Stages)
            {
                mass += stage.DryMass + stage.Fuel * fuelMultiplier;
                foreach (var side in stage.Sides) mass += side.DryMass + side.Fuel * fuelMultiplier;
            }
            return mass;
        }

        // Whether a capsule is still attached when this stage is the lowest one.
        public bool HasCapsuleFrom(int stage)
        {
            for (int i = stage; i < Stages.Count; i++) if (Stages[i].Has(PartKind.Capsule)) return true;
            return Top.Has(PartKind.Capsule);
        }
        public bool CanSeparate(int stage) => stage < Stages.Count && Stages[stage].Separates;

        public List<RocketStage> BuildStages(double fuelMultiplier)
        {
            if (!(fuelMultiplier > 0) || double.IsInfinity(fuelMultiplier)) throw new ArgumentException("Ongeldige brandstofinstelling.");
            var result = new List<RocketStage>(); bool pointed = Top.Pointed || Stages.Exists(s => s.Pointed);
            foreach (var stage in Stages)
            {
                var engine = stage.CreateEngine(out var push);
                var built = new RocketStage(Math.Max(1, stage.DryMass), stage.Fuel * fuelMultiplier, 1, engine,
                    (pointed ? .3 : .48) + stage.Fins * .02, 15.9, stage.Height, stage.Fins * .125)
                    { Push = push, Touch = stage.TouchPoints(), CenterX = stage.CenterX, HasLegs = stage.Has(PartKind.Legs), FuelLine = stage.FuelLine };
                if (stage.Sides.Count > 0) built.Boosters = BuildSides(stage, fuelMultiplier, built);
                result.Add(built);
            }
            return result;
        }
        // Lets only the chosen engines of a stage work.
        public static void ChooseEngines(RocketSection section, RocketStage stage, ICollection<PlacedPart> chosen)
        {
            var engine = RocketPiece.Combine(section.Engines.FindAll(chosen.Contains), out var push); stage.Choose(engine, push);
            if (stage.Boosters == null) return;
            var beside = new List<PlacedPart>();
            foreach (var side in section.Sides) beside.AddRange(side.Engines.FindAll(chosen.Contains));
            engine = RocketPiece.Combine(beside, out push); stage.Boosters.Choose(engine, push);
        }
        // The pieces beside a stage share their fuel and burn as one engine.
        private static RocketStage BuildSides(RocketSection section, double fuelMultiplier, RocketStage stage)
        {
            var all = new RocketPiece(); double height = 0, drag = 0, dry = 0;
            foreach (var side in section.Sides)
            {
                all.Parts.AddRange(side.Parts); dry += side.DryMass; drag += side.Pointed ? .2 : .4; height = Math.Max(height, side.Height);
                stage.BoosterBottom = Math.Min(stage.BoosterBottom, side.Bottom);
                stage.SidePieces.Add(new SideShare(side.X, side.Bottom, side.Height, side.DryMass, section.SideFuel > 0 ? side.Fuel / section.SideFuel : 0, side.Pointed ? .2 : .4));
            }
            var engine = all.CreateEngine(out var push); double moment = 0, mass = 0; var touch = new List<TouchPoint>();
            foreach (var side in section.Sides)
            {
                moment += side.Moment + side.X * (side.DryMass + side.Fuel); mass += side.DryMass + side.Fuel;
                foreach (var point in side.TouchPoints()) if (!point.Leg) touch.Add(point.Moved(side.X, side.Bottom));
            }
            return new RocketStage(dry, section.SideFuel * fuelMultiplier, 1, engine, drag, 15.9, height) { Push = push, Touch = touch, CenterX = moment / mass };
        }

        // Things that may go wrong in flight; none of them blocks a launch.
        public List<string> Warnings(double fuelMultiplier)
        {
            var warnings = new List<string>();
            if (Rocket.Count == 0) return warnings;
            if (!HasCapsuleFrom(0)) warnings.Add("Geen capsule: niet te besturen");
            if (Rocket.Exists(p => p.Kind == PartKind.Capsule) && Parts.FindAll(p => p.Kind == PartKind.Engine).Count > Rocket.FindAll(p => p.Kind == PartKind.Engine).Count) warnings.Add("Losse motor: zet hem recht onder een tank");
            var lowest = Stages.Count > 0 ? Stages[0] : null;
            bool sideFires = lowest != null && lowest.SideEngines && lowest.SideFuel > 0, coreFires = lowest != null && lowest.Engines.Count > 0 && (lowest.Fuel > 0 || lowest.FuelLine && lowest.SideFuel > 0);
            if (Rocket.Exists(p => p.Kind == PartKind.Wheel)) { /* A rover needs no engine. */ }
            else if (lowest == null || lowest.Engines.Count == 0 && !lowest.SideEngines) warnings.Add("Geen motor onderaan");
            else if (!sideFires && !coreFires) warnings.Add("Geen brandstof bij de onderste motor");
            else
            {
                double lift = 0;
                foreach (var piece in lowest.Sides) if (sideFires) lift += Lift(piece);
                if (coreFires) lift += Lift(lowest);
                if (lift <= TotalMass(fuelMultiplier) * RocketEngine.StandardGravity) warnings.Add("Te weinig stuwkracht om op te stijgen");
            }
            foreach (var stage in Stages) if (stage.Sides.Count > 0 && !stage.SideEngines && !stage.FuelLine) warnings.Add("Zijstuk heeft geen motor");
            for (int i = 1; i < Stages.Count; i++) if (Stages[i].Engines.Count == 0 && !Stages[i].SideEngines) warnings.Add("Trap " + (i + 1) + " heeft geen motor");
            if (Stages.Count > 0 && !Stages[Stages.Count - 1].Separates && Top.Parts.Count > 0) warnings.Add("Geen trap onder de capsule: die komt niet los");
            if (!HeatShield) warnings.Add("Geen hitteschild");
            if (!Parachute) warnings.Add("Geen parachute");
            return warnings;
        }
        // Upward thrust at sea level.
        private static double Lift(RocketPiece piece)
        {
            double lift = 0;
            foreach (var engine in piece.Engines) { var spec = Engines[engine.Part.Value]; lift += spec.Thrust * spec.SeaLevel * engine.Turn(0, 1).Y; }
            return lift;
        }
    }
}
