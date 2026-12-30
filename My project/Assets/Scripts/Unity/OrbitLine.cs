using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    // Dashed lines on the map. Dashes are measured on the screen, so they look the same at every zoom.
    public sealed partial class SimulationManager
    {
        private const float DashLength = 9, DashGap = 7, PathWidth = 2.5f, PieceLength = 24;
        private float dashPlace;

        // The orbit around the earth without air or engine. Returns false when there is no such orbit.
        private bool DrawOrbit(DoubleVector2 position, DoubleVector2 velocity)
        {
            const double moonRegion = 6.6e7;
            var earth = system.Bodies[1];
            if ((position - system.Bodies[2].Position).Magnitude < moonRegion) return false;
            var arc = OrbitArc.Create(position - earth.Position, velocity - earth.Velocity, earth.Mu, earth.RadiusMeters);
            if (arc == null) return false;
            if (Event.current.type != EventType.Repaint) return true;
            const int parts = 48; dashPlace = 0;
            double from = arc.Start; var start = OnScreen(arc.Point(from));
            for (int i = 1; i <= parts; i++)
            {
                double to = arc.Start + (arc.End - arc.Start) * i / parts; var end = OnScreen(arc.Point(to));
                DrawArc(arc, from, start, to, end, 0); from = to; start = end;
            }
            return true;
        }
        // Splits the visible part until the pieces are short enough to look round.
        private void DrawArc(OrbitArc arc, double from, Vector2 start, double to, Vector2 end, int depth)
        {
            float length = (end - start).magnitude, room = length * (depth < 3 ? .5f : .1f) + 10;
            if (Mathf.Max(start.x, end.x) < -room || Mathf.Min(start.x, end.x) > Screen.width + room || Mathf.Max(start.y, end.y) < -room || Mathf.Min(start.y, end.y) > Screen.height + room) return;
            if (length <= PieceLength || depth >= 32) { DrawDashes(start, end); return; }
            double half = (from + to) / 2; var middle = OnScreen(arc.Point(half));
            DrawArc(arc, from, start, half, middle, depth + 1); DrawArc(arc, half, middle, to, end, depth + 1);
        }
        private void DrawDashedPath(List<DoubleVector2> path)
        {
            if (Event.current.type != EventType.Repaint || path.Count < 2) return;
            dashPlace = 0; var last = OnScreen(path[0]);
            for (int i = 1; i < path.Count; i++) { var next = OnScreen(path[i]); DrawDashes(last, next); last = next; }
        }
        // Continues the dashes of the previous piece; only the part on the screen is drawn.
        private void DrawDashes(Vector2 a, Vector2 b)
        {
            if (!ClipToScreen(ref a, ref b)) return;
            float length = (b - a).magnitude, done = 0; const float period = DashLength + DashGap;
            if (length < .01f) return;
            var along = (b - a) / length;
            while (done < length)
            {
                bool dash = dashPlace < DashLength; float step = Mathf.Min((dash ? DashLength : period) - dashPlace, length - done);
                if (dash) DrawGuiLine(a + along * done, a + along * (done + step), PathWidth);
                done += Mathf.Max(step, .01f); dashPlace += Mathf.Max(step, .01f);
                if (dashPlace >= period) dashPlace = 0;
            }
        }
        private static bool ClipToScreen(ref Vector2 a, ref Vector2 b)
        {
            const float edge = 20; float first = 0, last = 1; var start = a; var delta = b - a;
            bool Keep(float move, float room)
            {
                if (Mathf.Abs(move) < 1e-6f) return room >= 0;
                float part = room / move;
                if (move < 0) first = Mathf.Max(first, part); else last = Mathf.Min(last, part);
                return first <= last;
            }
            if (!Keep(-delta.x, start.x + edge) || !Keep(delta.x, Screen.width + edge - start.x) || !Keep(-delta.y, start.y + edge) || !Keep(delta.y, Screen.height + edge - start.y)) return false;
            a = start + delta * first; b = start + delta * last;
            return true;
        }
        private Vector2 OnScreen(DoubleVector2 point)
        {
            var place = view.WorldToScreenPoint(ToRenderPosition(point)); return new Vector2(place.x, Screen.height - place.y);
        }
    }
}
