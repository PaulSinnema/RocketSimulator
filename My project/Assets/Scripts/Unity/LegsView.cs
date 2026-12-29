using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    // Landing legs that fold out, in metres above the bottom of the rocket.
    internal sealed class LegsView
    {
        private static readonly Color Light = new Color(.9f, .93f, .96f), Shaded = new Color(.62f, .67f, .74f), Dark = new Color(.2f, .24f, .29f), Orange = new Color(.95f, .45f, .16f);
        private readonly ShapeMesh mesh = new ShapeMesh("Landingspoten", 2);
        // Edge of the body, height, side, and whether the leg reaches the ground when it is out.
        private readonly List<(float Edge, float Bottom, int Side, bool Lowest)> legs = new List<(float, float, int, bool)>();
        private float open, drawn = -1;

        public LegsView(Transform root) { mesh.Transform.SetParent(root, false); }
        // Only the lowest legs of a section fold out, not those of the pieces beside it.
        public void Add(RocketPiece piece, float x, float bottom)
        {
            var standing = piece.Parts.FindAll(p => p.Part.Kind == PartKind.Legs && p.Part.Rotation == 0); double low = double.MaxValue;
            foreach (var part in standing) low = Mathf.Min((float)low, (float)part.Bottom);
            foreach (var part in standing)
            {
                int side = part.Part.Mirror ? -1 : 1;
                legs.Add((x + (float)part.X - side * (float)RocketLayout.Cell / 2, bottom + (float)part.Bottom, side, piece is RocketSection && part.Bottom < low + .1));
            }
        }
        public void Update(bool wanted, float seconds)
        {
            open = Mathf.MoveTowards(open, wanted ? 1 : 0, seconds / .9f);
            if (legs.Count == 0 || open == drawn) return;
            drawn = open; mesh.Clear();
            float swing = Mathf.SmoothStep(0, 1, open);
            foreach (var leg in legs) Leg(leg.Edge, leg.Side, leg.Bottom, leg.Lowest ? swing : 0);
            mesh.Apply();
        }

        private void Leg(float edge, int side, float bottom, float swing)
        {
            var hinge = new Vector2(edge + side * .3f, bottom + .6f); var folded = new Vector2(edge + side * .37f, bottom + 5.8f);
            var foot = new Vector2(edge + side * (2.35f + .28f * bottom), -(float)RocketController.LegReach + .25f);
            // The tip swings outward and down around the hinge.
            float start = Mathf.Atan2(folded.y - hinge.y, side * (folded.x - hinge.x)), end = Mathf.Atan2(foot.y - hinge.y, side * (foot.x - hinge.x));
            float angle = Mathf.Lerp(start, end, swing), length = Mathf.Lerp((folded - hinge).magnitude, (foot - hinge).magnitude, swing);
            var tip = hinge + new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle)) * length;
            var color = side < 0 ? Light : Shaded;
            if (swing > .02f) Bar(new Vector2(edge + side * .05f, bottom + 4.6f), Vector2.Lerp(hinge, tip, .62f), .13f, .13f, Dark);
            Bar(hinge, tip, .42f, .22f, color); Bar(Vector2.Lerp(hinge, tip, .5f), Vector2.Lerp(hinge, tip, .58f), .36f, .34f, Orange);
            mesh.Disc(hinge.x, hinge.y, .5f, 1, Dark, 12);
            float flat = Mathf.Lerp(.5f, 1.1f, swing);
            mesh.Quad(tip + new Vector2(-flat, -.25f), tip + new Vector2(-flat * .7f, .16f), tip + new Vector2(flat * .7f, .16f), tip + new Vector2(flat, -.25f), Dark);
        }
        private void Bar(Vector2 a, Vector2 b, float startHalf, float endHalf, Color color)
        {
            var along = (b - a).normalized; var across = new Vector2(-along.y, along.x);
            mesh.Quad(a - across * startHalf, a + across * startHalf, b + across * endHalf, b - across * endHalf, color);
        }
    }
}
