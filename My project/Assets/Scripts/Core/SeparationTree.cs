using System.Collections.Generic;

namespace RocketSim.Core
{
    // Finds out which parts of a rocket fall away together.
    internal sealed class SeparationTree
    {
        public sealed class Piece
        {
            public List<BuildPart> Parts = new List<BuildPart>();
            // Pieces beside this one, each with everything that hangs on it.
            public readonly List<List<BuildPart>> Sides = new List<List<BuildPart>>();
            public bool FuelLine;
        }
        // From the lowest piece up to the one that stays.
        public readonly List<Piece> Chain = new List<Piece>();
        // Groups of parts that are attached without a separator, and groups of separators.
        private readonly List<List<BuildPart>> bodies = new List<List<BuildPart>>(), joints = new List<List<BuildPart>>();
        private readonly HashSet<List<BuildPart>> visited = new HashSet<List<BuildPart>>();

        public SeparationTree(List<BuildPart> rocket)
        {
            var lines = rocket.FindAll(p => p.Kind == PartKind.FuelLine);
            Group(rocket.FindAll(p => p.Kind != PartKind.FuelLine && !IsJoint(p)), bodies); Group(rocket.FindAll(IsJoint), joints);
            List<BuildPart> next = null;
            foreach (var body in bodies)
                if (next == null || Rank(body) > Rank(next)) next = body;
            // Only separators.
            if (next == null && joints.Count > 0) { next = joints[0]; joints.RemoveAt(0); }
            while (next != null) next = AddPiece(next);
            foreach (var line in lines) AddFuelLine(line);
        }
        private static bool IsJoint(BuildPart part) => part.Kind == PartKind.Separator || part.Kind == PartKind.SideSeparator;
        // The piece with the capsule stays, otherwise the highest one.
        private static int Rank(List<BuildPart> body)
        {
            int top = int.MinValue, control = 0;
            foreach (var part in body) { top = System.Math.Max(top, part.EndRow); control = System.Math.Max(control, part.Kind == PartKind.Capsule ? 2 : part.Kind == PartKind.Cabin ? 1 : 0); }
            return top + control * 1000000;
        }
        private static void Group(List<BuildPart> parts, List<List<BuildPart>> groups)
        {
            while (parts.Count > 0)
            {
                var group = new List<BuildPart> { parts[0] }; parts.RemoveAt(0);
                for (int i = 0; i < group.Count; i++)
                {
                    var part = group[i]; group.AddRange(parts.FindAll(p => p.AttachedTo(part))); parts.RemoveAll(p => p.AttachedTo(part));
                }
                groups.Add(group);
            }
        }
        private static bool Touch(List<BuildPart> a, List<BuildPart> b) => a.Exists(p => b.Exists(p.AttachedTo));

        // Adds a piece above the chain so far and returns the piece below it, or null.
        private List<BuildPart> AddPiece(List<BuildPart> body)
        {
            var piece = new Piece(); visited.Add(body);
            List<BuildPart> below = null; double heaviest = 0; var children = Children(body, piece.Parts);
            foreach (var child in children)
            {
                double mass = 0; bool under = false;
                foreach (var part in child)
                {
                    mass += RocketLayout.DryMassOf(part.Kind, part.Value) + (part.Kind == PartKind.Tank ? RocketDesign.Tanks[part.Value].Fuel : 0);
                    under |= part.Kind == PartKind.Separator && body.Exists(p => p.AttachedTo(part) && p.Row >= part.EndRow);
                }
                if (under && mass > heaviest) { below = child; heaviest = mass; }
            }
            foreach (var child in children) if (child != below) piece.Sides.Add(WithRest(child));
            Chain.Insert(0, piece);
            return below;
        }
        // The groups behind the separators of a group, together with those separators. Own parts get the separators that hold nothing.
        private List<List<BuildPart>> Children(List<BuildPart> body, List<BuildPart> own)
        {
            var found = new List<List<BuildPart>>(); var children = new List<List<BuildPart>>();
            var near = joints.FindAll(j => Touch(j, body)); joints.RemoveAll(near.Contains);
            foreach (var joint in near)
                foreach (var other in bodies)
                    if (!visited.Contains(other) && Touch(joint, other)) { visited.Add(other); found.Add(other); children.Add(new List<BuildPart>(other)); }
            own.AddRange(body.FindAll(p => !own.Contains(p)));
            foreach (var joint in near)
            {
                int holder = found.FindIndex(b => Touch(joint, b));
                (holder < 0 ? own : children[holder]).AddRange(joint);
            }
            return children;
        }
        private List<BuildPart> WithRest(List<BuildPart> child)
        {
            var own = new List<BuildPart>();
            foreach (var next in Children(child, own)) own.AddRange(WithRest(next));
            return own;
        }
        private void AddFuelLine(BuildPart line)
        {
            foreach (var piece in Chain)
            {
                var side = piece.Sides.Find(s => s.Exists(line.AttachedTo)); bool core = piece.Parts.Exists(line.AttachedTo);
                if (side == null && !core) continue;
                piece.FuelLine |= side != null && core; (side ?? piece.Parts).Add(line);
                return;
            }
        }
    }
}
