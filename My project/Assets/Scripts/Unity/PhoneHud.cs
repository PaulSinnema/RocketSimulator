using System;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    // The flight on a small screen: few numbers and large buttons.
    public sealed partial class SimulationManager
    {
        private void DrawPhoneHud(float width, float height)
        {
            bool wide = width > height; const float size = 62, gap = 6;
            DrawPhoneNumbers(new Rect(6, 6, 158, 124));
            DrawPhoneBar(new Rect(170, 6, width - 176, wide ? 40 : 76), wide ? 7 : 4);

            // Steering on the left, engine on the right.
            float low = height - size - 8;
            HoldButton(Pad.Left, new Rect(8, low, size, size), "<", HasCapsule || DrivenRover != null); HoldButton(Pad.Right, new Rect(8 + size + gap, low, size, size), ">", HasCapsule || DrivenRover != null);
            float x = width - size - 8;
            HoldButton(Pad.More, new Rect(x, low - size - gap, size, size), "GAS +", true); HoldButton(Pad.Less, new Rect(x, low, size, size), "GAS -", true);
            x -= size + 24 + gap;
            GUI.enabled = CanToggleEngine;
            if (PhoneButton(new Rect(x, low, size + 24, size), rocket.EnginesOn ? "MOTOR UIT" : "START", rocket.EnginesOn ? UiTheme.Selected : UiTheme.Primary)) ToggleEngine();
            GUI.enabled = rocket.CanLetGo && (rocket.Boosters != null || activeDesign.CanSeparate(CurrentStage));
            if (PhoneButton(new Rect(x, low - 42 - gap, size + 24, 42), rocket.Boosters != null ? "ZIJSTUK LOS" : "TRAP LOS", UiTheme.Danger)) SeparateStage();
            GUI.enabled = rocket.CanToggleLegs;
            if (LowestSection.Has(PartKind.Legs) && PhoneButton(new Rect(8, low - 42 - gap, 2 * size + gap, 42), rocket.LegsOut ? "POTEN IN" : "POTEN UIT", rocket.LegsOut ? UiTheme.Selected : GUI.skin.button)) ToggleLegs();
            GUI.enabled = true;
            DrawHint(width, wide ? 52 : 160);
            if (showMap && navigateToMoon) DrawLunarInfo(wide ? new Rect(170, 52, 330, 172) : new Rect(6, 160, width - 12, 172));
        }

        private void DrawPhoneNumbers(Rect panel)
        {
            var row = Panel(panel, null); row.y -= 4; row.x -= 5; row.width += 10; row.height = 18;
            void Line(string label, string value) { GUI.Label(row, label, UiTheme.Small); GUI.Label(row, value, UiTheme.Value); row.y += 18; }
            void Part(string label, double part, Color color) { GUI.Label(row, label, UiTheme.Small); UiTheme.Bar(new Rect(row.x + 66, row.y + 5, row.width - 66, 8), (float)part, color); row.y += 17; }
            var earth = system.Bodies[1]; var nearest = rocket.HeightAbove(system.Bodies[2]) < 1000000 ? system.Bodies[2] : earth;
            double altitude = Math.Max(0, rocket.HeightAboveGround(nearest)), speed = (rocket.Velocity - CollisionManager.SurfaceVelocity(nearest, rocket.Position - nearest.Position)).Magnitude;
            var section = LowestSection; double full = (section.Fuel + (rocket.Boosters != null ? section.SideFuel : 0)) * DifficultySettings.For(activeDifficulty).FuelMultiplier;
            Line("Hoogte", altitude < 10000 ? $"{altitude:F0} m" : $"{altitude / 1000:F1} km"); Line("Snelheid", $"{speed:F0} m/s");
            Part("Brandstof", full > 0 ? (rocket.FuelKg + (rocket.Boosters?.FuelKg ?? 0)) / full : 0, UiTheme.Accent);
            Part("Gas", rocket.Engine.Throttle, UiTheme.Accent); Part("Romp", rocket.HeatLoad / rocket.BurnUpHeatLoad, UiTheme.Warning);
            bool shield = rocket.HasHeatShield && rocket.Stages.Count == 0; Line(shield ? "Hitteschild" : "Romp", Degrees(shield ? rocket.ShieldTemperature : rocket.HullTemperature));
            if (rocket.State == ContactState.Flying || rocket.State == ContactState.Grounded) return;
            var text = new Rect(panel.x, panel.yMax + 4, panel.width, 24); GUI.Label(text, "Raket " + StatusText(rocket.State), UiTheme.Tooltip);
        }

        private void DrawPhoneBar(Rect bar, int perRow)
        {
            int count = 0; float size = bar.width / perRow;
            Rect Next() { int i = count++; return new Rect(bar.x + i % perRow * size, bar.y + i / perRow * 38, size - 4, 34); }
            if (PhoneButton(Next(), "<<", GUI.skin.button)) SetSpeedIndex(speedIndex - 1);
            var speed = Next(); GUI.Box(speed, ""); GUI.Label(speed, speedLabels[speedIndex], UiTheme.Centered); Block(speed);
            if (PhoneButton(Next(), ">>", GUI.skin.button)) SetSpeedIndex(speedIndex + 1);
            if (PhoneButton(Next(), "Kaart", showMap ? UiTheme.Selected : GUI.skin.button)) ToggleMap();
            if (showMap) { if (PhoneButton(Next(), "Maan", navigateToMoon ? UiTheme.Selected : GUI.skin.button)) ToggleMoonNavigation(); }
            else if (HasRovers ? PhoneButton(Next(), DrivenRover != null ? "Rover" : "Raket", UiTheme.Selected) : PhoneButton(Next(), "Volgen", followRocket ? UiTheme.Selected : GUI.skin.button)) { if (HasRovers) SwitchVehicle(); else FollowStage(-1); }
            if (PhoneButton(Next(), "Reset", GUI.skin.button)) ResetSimulationState();
            if (PhoneButton(Next(), "Menu", GUI.skin.button)) showMainMenu = true;
        }

        private bool PhoneButton(Rect rect, string text, GUIStyle style) { Block(rect); return GUI.Button(rect, text, style); }
        // Works as long as a finger is on it; several at once is possible.
        private void HoldButton(Pad pad, Rect rect, string text, bool usable)
        {
            Block(rect); pads[(int)pad] = usable ? new Rect(rect.x * hudScale, rect.y * hudScale, rect.width * hudScale, rect.height * hudScale) : default;
            GUI.enabled = usable; GUI.Box(rect, "", IsHeld(pad) ? UiTheme.Selected : GUI.skin.button); GUI.Label(rect, text, UiTheme.Centered); GUI.enabled = true;
        }
    }
}
