using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // A stack of parts beside the rocket. The same stack hangs on the other side.
    public sealed class SideBooster
    {
        // Positions from the middle of the booster and from the bottom of its section.
        public List<BuildPart> Parts { get; } = new List<BuildPart>();
        public double Bottom { get; }
        public double Height { get; }
        public double DryMass { get; }
        public double Fuel { get; }
        // Only an engine at the bottom can fire; -1 without one.
        public int Engine { get; } = -1;

        public SideBooster(List<BuildPart> stack, double sectionBottom)
        {
            Bottom = stack[0].Bottom - sectionBottom; Height = stack[stack.Count - 1].Top - stack[0].Bottom;
            if (stack[0].Kind == PartKind.Engine) Engine = stack[0].Value;
            foreach (var part in stack)
            {
                Parts.Add(new BuildPart { Kind = part.Kind, Value = part.Value, Bottom = part.Bottom - sectionBottom, FitWidth = part.FitWidth, Covered = part.Covered });
                DryMass += RocketLayout.DryMassOf(part.Kind, part.Value); Fuel += RocketDesign.FuelOf(part);
            }
        }
    }

    // The parts of a rocket up to and including one separator; positions start at (0,0).
    public sealed class RocketSection
    {
        public List<BuildPart> Parts { get; } = new List<BuildPart>();
        public double Height { get; private set; }
        public double DryMass { get; private set; }
        public double Fuel { get; private set; }
        public int Fins { get; private set; }
        // Only an engine at the very bottom can fire; -1 without one.
        public int Engine { get; private set; } = -1;
        // Engine of the next section, covered by the separator of this one; -1 without one.
        public int CoveredEngine { get; internal set; } = -1;
        public int EngineCount { get; private set; }
        public SideBooster Booster { get; internal set; }
        public int Thrusters => Parts.FindAll(p => p.Kind == PartKind.Thruster).Count;
        public bool FuelLine => Has(PartKind.FuelLine) && Booster != null;
        public bool HasSeparator => Has(PartKind.Separator);
        public bool Has(PartKind kind) => Parts.Exists(p => p.Kind == kind);

        internal void Add(BuildPart part, List<BuildPart> sideParts)
        {
            var placed = new BuildPart { Kind = part.Kind, Value = part.Value, Bottom = Height, FitWidth = part.FitWidth, Covered = part.Covered };
            if (part.Kind == PartKind.Engine) { EngineCount++; if (Parts.Count == 0) Engine = part.Value; }
            Fuel += RocketDesign.FuelOf(part);
            Parts.Add(placed); DryMass += RocketLayout.DryMassOf(part.Kind, part.Value);
            foreach (var side in sideParts)
            {
                Parts.Add(new BuildPart { Kind = side.Kind, Value = side.Value, Bottom = Height + side.Bottom - part.Bottom });
                if (side.Kind == PartKind.Fins) Fins += side.Value;
                DryMass += RocketLayout.DryMassOf(side.Kind, side.Value);
            }
            Height = placed.Top;
        }
    }

    // A flight-ready view of the parts on the builder grid. Any combination of parts is allowed.
    public sealed class RocketDesign
    {
        public readonly struct TankSpec
        {
            public readonly string Name;
            public readonly double Dry, Fuel, Height;
            public TankSpec(string name, double dry, double fuel, double height)
            { Name = name; Dry = dry; Fuel = fuel; Height = height; }
        }
        public readonly struct EngineSpec
        {
            public readonly string Name;
            public readonly double Dry, Thrust, Isp, Height, Width, SeaLevel, Fuel;
            // Solid boosters carry their own fuel and cannot be switched off.
            public bool Solid => Fuel > 0;
            public EngineSpec(string name, double dry, double thrust, double isp, double height, double width, double seaLevel = 1, double fuel = 0)
            { Name = name; Dry = dry; Thrust = thrust; Isp = isp; Height = height; Width = width; SeaLevel = seaLevel; Fuel = fuel; }
        }
        public static readonly TankSpec[] Tanks = {
            new TankSpec("Tank XS", 500, 7000, 3), new TankSpec("Tank S", 1000, 15000, 5),
            new TankSpec("Tank M", 2000, 30000, 8), new TankSpec("Tank L", 4000, 60000, 13),
            new TankSpec("Tank XL", 8000, 120000, 22), new TankSpec("Tank XXL", 15000, 220000, 34)
        };
        public static readonly EngineSpec[] Engines = {
            new EngineSpec("Vonk", 650, 400000, 315, 3, 2.2),
            new EngineSpec("Reiziger", 1200, 900000, 380, 4, 3.2),
            new EngineSpec("Atlas", 3500, 2000000, 350, 5, 4),
            new EngineSpec("Titan", 7000, 5000000, 340, 6, 5.2),
            new EngineSpec("Nova", 12000, 9000000, 330, 7, 6),
            new EngineSpec("Zephyr", 900, 700000, 460, 5, 4.4, .3),
            new EngineSpec("Vaste booster", 4500, 2600000, 265, 16, 4.5, 1, 60000)
        };
        public static double FuelOf(BuildPart part) => part.Kind == PartKind.Tank ? Tanks[part.Value].Fuel : part.Kind == PartKind.Engine ? Engines[part.Value].Fuel : 0;
        public static readonly string[] NoseNames = { "Geen neuskegel", "Korte neuskegel", "Slanke neuskegel" };
        public static readonly double[] NoseHeights = { 0, 3, 5 };
        public static readonly double[] NoseMasses = { 0, 250, 400 };
        public const double CapsuleMass = 4000;
        public static readonly string[] FinNames = { "Geen vinnen", "Kleine vinnen", "Grote vinnen" };

        // The whole grid, including loose parts.
        public List<BuildPart> Parts { get; }
        // The parts on the grid that fly, from bottom to top.
        public List<BuildPart> Rocket { get; }
        public List<RocketSection> Stages { get; } = new List<RocketSection>();
        // What remains after the last separation.
        public RocketSection Top { get; private set; } = new RocketSection();
        private readonly bool pointed;

        public RocketDesign(IEnumerable<BuildPart> grid)
        {
            var editor = new RocketDesignEditor(grid);
            RocketLayout.Fit(editor.Parts);
            Parts = editor.Parts; Rocket = editor.MainRocket();
            var body = editor.MainStack();
            pointed = body.Count > 0 && body[body.Count - 1].Kind == PartKind.Nose;
            int start = body.FindLastIndex(p => p.Kind == PartKind.Separator) + 1;
            // Without a separator above them, the last engine and tanks stay attached.
            int end = Math.Max(start, body.FindLastIndex(p => p.Kind == PartKind.Tank || p.Kind == PartKind.Engine) + 1);
            var section = new RocketSection();
            for (int i = 0; i < body.Count; i++)
            {
                var sideParts = editor.SidePartsOf(body[i]);
                double sectionBottom = body[i].Bottom - section.Height;
                section.Add(body[i], sideParts);
                foreach (var side in sideParts)
                {
                    var stack = section.Booster == null && side.Kind == PartKind.SideSeparator ? editor.SideStackOf(side) : null;
                    if (stack != null) section.Booster = new SideBooster(stack, sectionBottom);
                }
                if (body[i].Kind != PartKind.Separator && i != end - 1) continue;
                if (i + 1 < body.Count && body[i].Kind == PartKind.Separator && body[i + 1].Kind == PartKind.Engine) section.CoveredEngine = body[i + 1].Value;
                Stages.Add(section); section = new RocketSection();
            }
            Top = section;
        }

        public static RocketDesign CreateDefault() => new RocketDesign(RocketLayout.Stack(
            (PartKind.Engine, 3), (PartKind.Fins, 1), (PartKind.Tank, 5), (PartKind.Separator, 0),
            (PartKind.Engine, 1), (PartKind.Tank, 3), (PartKind.Separator, 0),
            (PartKind.HeatShield, 0), (PartKind.Capsule, 0), (PartKind.Parachute, 0)));

        // The flight model needs a mass and a length above zero.
        public double TopMass => Math.Max(1, Top.DryMass);
        public double TopHeight => Math.Max(.01, Top.Height);
        public bool HeatShield => Top.Parts.Count > 0 && Top.Parts[0].Kind == PartKind.HeatShield;
        public bool Parachute => Top.Has(PartKind.Parachute);
        // Height of the parachute above the bottom of the last section.
        public double ParachuteTop => Top.Parts.Find(p => p.Kind == PartKind.Parachute)?.Top ?? Top.Height;
        public double TotalHeight { get { double height = Top.Height; foreach (var stage in Stages) height += stage.Height; return height; } }
        public double TotalMass(double fuelMultiplier)
        {
            double mass = Top.DryMass;
            foreach (var stage in Stages)
            {
                mass += stage.DryMass + stage.Fuel * fuelMultiplier;
                if (stage.Booster != null) mass += 2 * (stage.Booster.DryMass + stage.Booster.Fuel * fuelMultiplier);
            }
            return mass;
        }

        // Whether a capsule is still attached when this stage is the lowest one.
        public bool HasCapsuleFrom(int stage)
        {
            for (int i = stage; i < Stages.Count; i++) if (Stages[i].Has(PartKind.Capsule)) return true;
            return Top.Has(PartKind.Capsule);
        }
        public bool CanSeparate(int stage) => stage < Stages.Count && Stages[stage].HasSeparator && (stage < Stages.Count - 1 || Top.Parts.Count > 0);

        public List<RocketStage> BuildStages(double fuelMultiplier)
        {
            if (!(fuelMultiplier > 0) || double.IsInfinity(fuelMultiplier)) throw new ArgumentException("Ongeldige brandstofinstelling.");
            var result = new List<RocketStage>();
            foreach (var stage in Stages)
            {
                var built = new RocketStage(stage.DryMass, stage.Fuel * fuelMultiplier, 1, CreateEngine(stage.Engine),
                    (pointed ? .3 : .48) + stage.Fins * .04, 15.9, stage.Height, stage.Fins * .25)
                    { Thrusters = stage.Thrusters, HasLegs = stage.Has(PartKind.Legs), FuelLine = stage.FuelLine };
                if (stage.Booster != null)
                {
                    var side = stage.Booster; bool sharp = side.Parts[side.Parts.Count - 1].Kind == PartKind.Nose;
                    built.Boosters = new RocketStage(2 * side.DryMass, 2 * side.Fuel * fuelMultiplier, 2, CreateEngine(side.Engine), sharp ? .2 : .4, 31.8, side.Height);
                    built.BoosterBottom = side.Bottom;
                }
                result.Add(built);
            }
            return result;
        }

        // A stage without an engine gets one that is never switched on.
        private static RocketEngine CreateEngine(int engine) => engine < 0 ? new RocketEngine(1, 1) :
            new RocketEngine(Engines[engine].Thrust, Engines[engine].Isp, Engines[engine].SeaLevel, Engines[engine].Solid);

        // Things that may go wrong in flight; none of them blocks a launch.
        public List<string> Warnings(double fuelMultiplier)
        {
            var warnings = new List<string>();
            if (Rocket.Count == 0) return warnings;
            if (!HasCapsuleFrom(0)) warnings.Add("Geen capsule: niet te besturen");
            var lowest = Stages.Count > 0 ? Stages[0] : null; var booster = lowest?.Booster;
            bool boosterFires = booster != null && booster.Engine >= 0 && booster.Fuel > 0;
            if (!boosterFires && (lowest == null || lowest.Engine < 0)) warnings.Add("Geen motor onderaan");
            else if (!boosterFires && lowest.Fuel <= 0) warnings.Add("Geen brandstof bij de onderste motor");
            else
            {
                double thrust = boosterFires ? 2 * Engines[booster.Engine].Thrust * Engines[booster.Engine].SeaLevel : 0;
                if (lowest.Engine >= 0 && (lowest.Fuel > 0 || lowest.FuelLine)) thrust += Engines[lowest.Engine].Thrust * Engines[lowest.Engine].SeaLevel;
                if (thrust <= TotalMass(fuelMultiplier) * RocketEngine.StandardGravity) warnings.Add("Te weinig stuwkracht om op te stijgen");
            }
            foreach (var stage in Stages)
            {
                if (stage.Has(PartKind.SideSeparator) && stage.Booster == null) warnings.Add("Zijkoppeling zonder booster");
                if (stage.Has(PartKind.FuelLine) && stage.Booster == null) warnings.Add("Brandstofleiding zonder booster");
                if (stage.Booster != null && stage.Booster.Engine < 0 && !stage.FuelLine) warnings.Add("Zijbooster heeft geen motor");
            }
            for (int i = 0; i < Stages.Count; i++)
            {
                if (i > 0 && Stages[i].Engine < 0) warnings.Add("Trap " + (i + 1) + " heeft geen motor");
                if (Stages[i].EngineCount > (Stages[i].Engine >= 0 ? 1 : 0)) warnings.Add("Trap " + (i + 1) + " heeft een geblokkeerde motor: zet er een trap onder");
            }
            if (Stages.Count > 0 && !Stages[Stages.Count - 1].HasSeparator && Top.Parts.Count > 0) warnings.Add("Geen trap onder de capsule: die komt niet los");
            if (!HeatShield) warnings.Add("Geen hitteschild");
            if (!Parachute) warnings.Add("Geen parachute");
            return warnings;
        }
    }
}
