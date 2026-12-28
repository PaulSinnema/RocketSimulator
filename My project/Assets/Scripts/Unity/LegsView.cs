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
        private readonly List<float> hinges = new List<float>();
        private float open, drawn = -1;

        public LegsView(Transform root) { mesh.Transform.SetParent(root, false); }
        public void Add(RocketSection section, float bottom)
        {
            foreach (var part in section.Parts) if (part.Kind == PartKind.Legs) hinges.Add(bottom + (float)part.Bottom);
        }
        public void Update(bool wanted, float seconds)
        {
            open = Mathf.MoveTowards(open, wanted ? 1 : 0, seconds / .9f);
            if (hinges.Count == 0 || open == drawn) return;
            drawn = open; mesh.Clear();
            float swing = Mathf.SmoothStep(0, 1, open);
            for (int i = 0; i < hinges.Count; i++)
                // Only the lowest legs reach the ground.
                foreach (int side in new[] { -1, 1 }) Leg(side, hinges[i], i == 0 ? swing : 0);
            mesh.Apply();
        }

        private void Leg(int side, float bottom, float swing)
        {
            var hinge = new Vector2(side * 2.55f, bottom + .6f); var folded = new Vector2(side * 2.62f, bottom + 5.8f);
            var foot = new Vector2(side * (4.6f + .28f * bottom), -(float)RocketController.LegReach + .25f);
            // The tip swings outward and down around the hinge.
            float start = Mathf.Atan2(folded.y - hinge.y, side * (folded.x - hinge.x)), end = Mathf.Atan2(foot.y - hinge.y, side * (foot.x - hinge.x));
            float angle = Mathf.Lerp(start, end, swing), length = Mathf.Lerp((folded - hinge).magnitude, (foot - hinge).magnitude, swing);
            var tip = hinge + new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle)) * length;
            var color = side < 0 ? Light : Shaded;
            if (swing > .02f) Bar(new Vector2(side * 2.3f, bottom + 4.6f), Vector2.Lerp(hinge, tip, .62f), .13f, .13f, Dark);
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
