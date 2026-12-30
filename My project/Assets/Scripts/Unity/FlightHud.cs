using System;
using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    public sealed partial class SimulationManager
    {
        private const float PanelWidth = 330, RowHeight = 22;
        // Panels drawn this frame; clicks on them do not reach the rocket.
        private readonly List<Rect> hudPanels = new List<Rect>();

        private void OnGUI()
        {
            if (rocket == null) return;
            UiTheme.Apply();
            GUI.changed = false;
            DrawScreen();
            // Every pressed button reports a change.
            if (GUI.changed) sounds.Play(Sound.UiClick, .6f);
        }
        private void DrawScreen()
        {
            if (showBuilder) { DrawRocketBuilder(); return; }
            if (showMainMenu) { DrawMainMenu(); return; }
            // Markers use screen pixels, the panels scale with the window.
            if (showMap) { DrawPredictedPath(); DrawMapMarkers(); }
            else DrawVelocityArrow();
            var matrix = GUI.matrix;
            float scale = Compact ? CompactScale : Mathf.Clamp(Mathf.Min(Screen.width / 1400f, Screen.height / 800f), .3f, 4);
            float width = Screen.width / scale, height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            // Panels are kept in screen pixels, for the fingers.
            hudPanels.Clear(); hudScale = scale;
            if (Compact) DrawPhoneHud(width, height);
            else
            {
                DrawFlightPanel();
                DrawStagePanel();
                DrawControlBar(width);
                DrawHelpPanel(height);
                DrawCheats(width, height);
                if (showMap) DrawOrbitalInfo(width - PanelWidth - 12);
                DrawHint(width, 70);
            }
            GUI.matrix = matrix; var pointer = Event.current.mousePosition;
            bool overPanel = hudPanels.Exists(p => p.Contains(pointer));
            HandleEngineClick(overPanel);
        }

        private float hudScale = 1;
        // Keeps clicks and swipes on this area away from the game.
        private void Block(Rect rect) => hudPanels.Add(new Rect(rect.x * hudScale, rect.y * hudScale, rect.width * hudScale, rect.height * hudScale));

        // Draws a panel and returns the area for its rows.
        private Rect Panel(Rect rect, string title)
        {
            GUI.Box(rect, ""); Block(rect);
            if (title == null) return new Rect(rect.x + 14, rect.y + 10, rect.width - 28, RowHeight);
            GUI.Label(new Rect(rect.x + 14, rect.y + 8, rect.width - 28, 24), title, UiTheme.Heading);
            return new Rect(rect.x + 14, rect.y + 36, rect.width - 28, RowHeight);
        }
        private static void Row(ref Rect row, string label, string value)
        {
            GUI.Label(row, label); GUI.Label(row, value, UiTheme.Value); row.y += RowHeight;
        }
        private static void BarRow(ref Rect row, string label, double part, string value, Color color)
        {
            GUI.Label(row, label);
            UiTheme.Bar(new Rect(row.x + 84, row.y + 7, row.width - 154, 8), (float)part, color);
            GUI.Label(row, value, UiTheme.Value); row.y += RowHeight;
        }

        private float flightPanelHeight = 328;
        private void DrawFlightPanel()
        {
            var earth = system.Bodies[1];
            var surfaceVelocity = CollisionManager.SurfaceVelocity(earth, rocket.Position - earth.Position);
            double altitude = Math.Max(0, rocket.HeightAboveGround(rocket.HeightAbove(system.Bodies[2]) < 1000000 ? system.Bodies[2] : earth)), heat = rocket.HeatLoad / rocket.BurnUpHeatLoad;
            double capacity = rocket.Stages.Count > 0 ? activeDesign.Stages[CurrentStage].Fuel * DifficultySettings.For(activeDifficulty).FuelMultiplier : 0;
            var boosters = rocket.Boosters; var section = LowestSection; bool hasLegs = section.Has(PartKind.Legs);
            flightPanelHeight = 328 + (boosters != null ? RowHeight : 0) + (hasLegs ? 36 : 0);
            var row = Panel(new Rect(12, 12, PanelWidth, flightPanelHeight), "VLUCHT");
            Row(ref row, "Status", StatusText(rocket.State));
            Row(ref row, "Ondergrond", GroundText());
            Row(ref row, "Hoogte", altitude < 10000 ? $"{altitude:F0} m" : $"{altitude / 1000:F1} km");
            Row(ref row, "Snelheid", $"{(rocket.Velocity - surfaceVelocity).Magnitude:F1} m/s");
            Row(ref row, "Massa", $"{rocket.MassKg / 1000:F1} t");
            Row(ref row, "Stuwkracht", $"{rocket.CurrentThrust / 1000:F0} kN");
            BarRow(ref row, "Brandstof", capacity > 0 ? rocket.FuelKg / capacity : 0, $"{rocket.FuelKg / 1000:F1} t", UiTheme.Accent);
            if (boosters != null)
            {
                double full = section.SideFuel * DifficultySettings.For(activeDifficulty).FuelMultiplier;
                BarRow(ref row, "Zijstukken", full > 0 ? boosters.FuelKg / full : 0, $"{boosters.FuelKg / 1000:F1} t", UiTheme.Accent);
            }
            BarRow(ref row, "Gas", rocket.Engine.Throttle, $"{rocket.Engine.Throttle * 100:F0}%", UiTheme.Accent);
            BarRow(ref row, "Romp", heat, Degrees(rocket.HullTemperature), UiTheme.Warning);
            Row(ref row, "Hitteschild", ShieldText(earth));
            Row(ref row, "Parachute", !rocket.HasParachute ? "geen" : rocket.ParachuteDeployed ? "open" : rocket.Stages.Count == 0 ? "gereed" : "ingepakt");
            bool hasEngine = rocket.Stages.Count > 0 && (section.Engines.Count > 0 || boosters != null && section.SideEngines);
            GUI.enabled = CanToggleEngine;
            if (GUI.Button(new Rect(row.x, row.y + 6, row.width, 30), !hasEngine ? "Geen motor" : EngineButtonText,
                rocket.EnginesOn ? UiTheme.Selected : UiTheme.Primary)) ToggleEngine();
            GUI.enabled = rocket.CanToggleLegs;
            if (hasLegs && GUI.Button(new Rect(row.x, row.y + 42, row.width, 30), rocket.LegsOut ? "Poten inklappen (G)" : "Poten uitklappen (G)", rocket.LegsOut ? UiTheme.Selected : GUI.skin.button)) ToggleLegs();
            GUI.enabled = true;
        }
        private string GroundText()
        {
            if (rocket.HeightAbove(system.Bodies[2]) < 1000000) return "maan";
            var earth = system.Bodies[1];
            var ground = EarthSurface.At(EarthSurface.Distance(earth, rocket.Position - earth.Position));
            return ground == Ground.Ocean ? "oceaan" : ground == Ground.Desert ? "woestijn" : "gras";
        }
        private static string Degrees(double celsius) => $"{celsius:F0} \u00b0C";
        private string ShieldText(CelestialBody earth)
        {
            if (!rocket.HasHeatShield) return "geen";
            if (rocket.Stages.Count > 0) return "afgedekt";
            if (rocket.HeatShieldRemaining <= 0) return Degrees(rocket.ShieldTemperature) + ", opgebrand";
            double angle = rocket.HeatShieldAngleDegrees(earth);
            string aim = double.IsNaN(angle) ? "" : angle <= RocketController.HeatShieldSafeAngleDegrees ? $", gericht ({angle:F0} gr.)" : $", niet gericht ({angle:F0} gr.)";
            return Degrees(rocket.ShieldTemperature) + aim;
        }

        private void DrawStagePanel()
        {
            int attached = rocket.Stages.Count, detached = system.DetachedStages.Count;
            var row = Panel(new Rect(12, flightPanelHeight + 22, PanelWidth, 72 + attached * RowHeight + (1 + detached) * 32), "TRAPPEN");
            GUI.Label(row, "Brandstof, delta-v en stuwkracht/gewicht", UiTheme.Small); row.y += RowHeight;
            double gravity = system.GravityAt(rocket.Position).Magnitude;
            for (int i = 0; i < attached; i++)
            {
                var stage = rocket.Stages[i]; double upper = rocket.StageUpperMass(i);
                double ratio = gravity > 0 && upper + stage.MassKg > 0 ? StageThrust(stage) / ((upper + stage.MassKg) * gravity) : 0;
                Row(ref row, $"Trap {CurrentStage + i + 1}", $"{(stage.FuelKg + (stage.Boosters?.FuelKg ?? 0)) / 1000:F1} t  |  {stage.RemainingDeltaV(upper):F0} m/s  |  {ratio:F2}");
            }
            row.y += 6; row.height = 27;
            if (GUI.Button(row, "Raket volgen", selectedStage < 0 && followRocket ? UiTheme.Selected : GUI.skin.button)) FollowStage(-1);
            for (int i = 0; i < detached; i++)
            {
                row.y += 32;
                if (GUI.Button(row, $"{detachedNames[i]} {(system.DetachedStages[i].CanDrive ? "besturen" : "volgen")} ({StatusText(system.DetachedStages[i].State)})", selectedStage == i ? UiTheme.Selected : GUI.skin.button)) FollowStage(i);
            }
        }
        private static double StageThrust(RocketStage stage)
        {
            double thrust = stage.Engine.MaximumThrustNewtons > 1 ? stage.Engine.MaximumThrustNewtons * stage.EngineCount : 0;
            return thrust + (stage.Boosters != null && stage.Boosters.Engine.MaximumThrustNewtons > 1 ? stage.Boosters.Engine.MaximumThrustNewtons * stage.Boosters.EngineCount : 0);
        }
        // The rover that is followed gets the steering keys instead of the rocket.
        private DetachedStage DrivenRover => selectedStage >= 0 && selectedStage < system.DetachedStages.Count && system.DetachedStages[selectedStage].CanDrive ? system.DetachedStages[selectedStage] : null;
        private bool HasRovers => system.DetachedStages.Exists(d => d.CanDrive);
        // The next rover, and after the last one the rocket again.
        private void SwitchVehicle()
        {
            for (int i = selectedStage + 1; i < system.DetachedStages.Count; i++) if (system.DetachedStages[i].CanDrive) { FollowStage(i); return; }
            FollowStage(-1);
        }
        // Follows a separated stage, or the rocket for -1.
        private void FollowStage(int stage)
        {
            selectedStage = stage; followRocket = true;
            if (showMap) { mapFollowStage = stage; mapFollowRocket = true; }
        }

        private void DrawControlBar(float width)
        {
            var bar = new Rect(PanelWidth + 24, 12, Mathf.Min(684, width - 2 * PanelWidth - 48), 50);
            bar.x = (width - bar.width) / 2;
            Panel(bar, null);
            float x = bar.x + 8, unit = (bar.width - 16) / 668;
            Rect Next(float size) { var rect = new Rect(x, bar.y + 9, size * unit, 32); x += (size + 6) * unit; return rect; }
            if (GUI.Button(Next(32), "<")) SetSpeedIndex(speedIndex - 1);
            GUI.Label(Next(62), speedLabels[speedIndex], UiTheme.Centered);
            if (GUI.Button(Next(32), ">")) SetSpeedIndex(speedIndex + 1);
            GUI.Label(Next(84), $"{clock.SimulationTimeSeconds / 86400:F2} dagen", UiTheme.Centered);
            if (GUI.Button(Next(92), showMap ? "Sluit kaart" : "Open kaart", showMap ? UiTheme.Selected : GUI.skin.button)) ToggleMap();
            if (GUI.Button(Next(108), "Lanceertoren"))
            {
                if (showMap) ToggleMap();
                cameraZoom = StartZoom; followRocket = false;
                cameraOffset = new Vector2(launchTower.position.x + renderOrigin.x, launchTower.position.y + renderOrigin.y);
            }
            if (GUI.Button(Next(92), "Herstart")) ResetSimulationState();
            if (GUI.Button(Next(118), "Hoofdmenu")) showMainMenu = true;
        }

        private void DrawHelpPanel(float height)
        {
            var row = Panel(new Rect(12, height - 90, PanelWidth, 78), null);
            row.height = 60;
            GUI.Label(row, (HasCapsule ? "Q/E: draaien" : "Geen capsule of computer: draaien kan niet") + "  |  I/K: gas  |  X: " + (rocket.Boosters != null ? "zijstukken los" : "trap los") + (HasRovers ? "\nV: wisselen, Q/E: rover rijden" : rocket.HasWheels ? "\nOp de grond: Q/E = rijden" : "") + "\nKlik op motor: kiezen, spatie: aan/uit  |  F: volgen\nMuiswiel: zoomen  |  WASD of rechts slepen: schuiven", UiTheme.Small);
        }

        private void DrawCheats(float width, float height)
        {
            const float size = 210;
            var button = new Rect(width - size - 12, height - 42, size, 30);
            Block(button);
            if (GUI.Button(button, showCheats ? "Cheats verbergen" : "Cheats", showCheats ? UiTheme.Selected : GUI.skin.button)) showCheats = !showCheats;
            if (!showCheats) return;
            var row = Panel(new Rect(button.x, button.y - 162, size, 154), "CHEATS");
            row.height = 24;
            bool Next(bool on, string text) { on = UiTheme.Toggle(row, on, text); row.y += 27; return on; }
            bool gravity = Next(cheatNoGravity, "Geen zwaartekracht"), drag = Next(cheatNoDrag, "Geen luchtweerstand");
            bool fuel = Next(cheatInfiniteFuel, "Oneindig brandstof"), damage = Next(cheatNoDamage, "Geen schade");
            if (gravity == cheatNoGravity && drag == cheatNoDrag && fuel == cheatInfiniteFuel && damage == cheatNoDamage) return;
            cheatNoGravity = gravity; cheatNoDrag = drag; cheatInfiniteFuel = fuel; cheatNoDamage = damage;
            ApplyCheats();
        }

        private void DrawOrbitalInfo(float x)
        {
            int detached = system.DetachedStages.Count;
            var panel = new Rect(x, 12, PanelWidth, 270 + detached * RowHeight);
            var row = Panel(panel, "BAAN");
            showRocketPath = UiTheme.Toggle(row, showRocketPath, "Raketbaan"); row.y += RowHeight;
            for (int i = 0; i < detached; i++)
            {
                bool visible = !hiddenStagePaths.ContainsKey(i) || !hiddenStagePaths[i];
                hiddenStagePaths[i] = !UiTheme.Toggle(row, visible, $"Baan {detachedNames[i].ToLowerInvariant()}"); row.y += RowHeight;
            }
            bool stageSelected = selectedStage >= 0 && selectedStage < detached;
            var position = stageSelected ? system.DetachedStages[selectedStage].Position : rocket.Position;
            var velocity = stageSelected ? system.DetachedStages[selectedStage].Velocity : rocket.Velocity;
            var prediction = stageSelected && selectedStage < stagePredictions.Count ? stagePredictions[selectedStage] : rocketPrediction;
            var elements = OrbitalMechanics.Calculate(system.Bodies[1], position, velocity);
            Row(ref row, stageSelected ? detachedNames[selectedStage] : "Raket", "t.o.v. aarde, motor uit");
            Row(ref row, "Snelheid", $"{elements.Speed:F0} m/s");
            Row(ref row, "Laagste punt (Pe)", $"{elements.PeriapsisAltitude / 1000:F0} km");
            if (elements.IsClosed)
            {
                Row(ref row, "Hoogste punt (Ap)", $"{elements.ApoapsisAltitude / 1000:F0} km");
                Row(ref row, "Tijd tot Pe / Ap", $"{elements.TimeToPeriapsis / 60:F1} / {elements.TimeToApoapsis / 60:F1} min");
                Row(ref row, "Omlooptijd", $"{elements.Period / 60:F1} min");
                var matrix = GUI.matrix; GUI.matrix = Matrix4x4.identity;
                DrawElementMarker(elements.PeriapsisPosition, elements.TimeToPeriapsis, "Pe");
                DrawElementMarker(elements.ApoapsisPosition, elements.TimeToApoapsis, "Ap");
                GUI.matrix = matrix;
            }
            else GUI.Label(row, "Open baan, ontsnapping mogelijk");
            if (prediction != null && prediction.ImpactBody != null) Row(ref row, "Inslag " + prediction.ImpactBody, $"over {prediction.ImpactSeconds:F0} s");
            if (prediction != null && prediction.MoonEncounterSeconds.HasValue) Row(ref row, "Bij de maan", $"over {prediction.MoonEncounterSeconds.Value / 3600:F1} uur");
            if (GUI.Button(new Rect(panel.x + 14, panel.yMax - 38, panel.width - 28, 28), navigateToMoon ? "Stop maannavigatie" : "Navigeer naar de maan", navigateToMoon ? UiTheme.Selected : UiTheme.Primary))
                ToggleMoonNavigation();
            if (navigateToMoon) DrawLunarInfo(new Rect(x, panel.yMax + 10, PanelWidth, 172));
        }

        private void ToggleMoonNavigation()
        {
            navigateToMoon = !navigateToMoon; lunarPlan = null; lunarPlanLocked = false; lunarBurnDeltaV = 0;
            lunarGeneration++; lunarTask = null; lunarError = null; nextLunarCompute = 0; nextPredictionTime = 0;
        }

        private void DrawLunarInfo(Rect panel)
        {
            var row = Panel(panel, "MAANNAVIGATIE");
            var text = new Rect(row.x, row.y, row.width, 60);
            if (rocket.State != ContactState.Flying) { GUI.Label(text, "Lanceer eerst naar een baan om de aarde.", UiTheme.Body); return; }
            if (lunarPlan == null) { GUI.Label(text, lunarError ?? "Maanroute wordt berekend...", UiTheme.Body); return; }
            if (!lunarPlan.Ready) { GUI.Label(text, lunarPlan.Error, UiTheme.Body); return; }
            double remaining = Math.Max(0, lunarPlan.DeltaV - lunarBurnDeltaV);
            Row(ref row, lunarPlanLocked ? "Houd de startrichting vast" : "Start motor over", lunarPlanLocked ? "motor aan" : $"{Math.Max(0, lunarBurnStartTime - clock.SimulationTimeSeconds):F0} s");
            Row(ref row, "Prograde te gaan", $"{remaining:F0} m/s");
            Row(ref row, "Reistijd", $"{lunarPlan.FlightSeconds / 3600:F1} uur");
            if (rocket.Stages.Count == 0 || rocket.Stages[0].FuelKg <= 0) GUI.Label(row, "Geen werkende trap met brandstof.");
            else if (!lunarPlan.EnoughFuel) GUI.Label(row, $"Te weinig brandstof (genoeg voor {lunarPlan.AvailableBurnSeconds:F0} s).");
            else if (!lunarPlanLocked) Row(ref row, "Vol gas", $"{lunarPlan.BurnSeconds:F1} s");
            else if (remaining < 1) GUI.Label(row, "Manoeuvre voltooid: motor uit.");
            else
            {
                var stage = rocket.Stages[0];
                double exhaust = stage.Engine.SpecificImpulseSeconds * RocketEngine.StandardGravity;
                double flow = stage.Engine.MaximumThrustNewtons * stage.EngineCount / exhaust;
                Row(ref row, "Nog bij vol gas", $"{rocket.MassKg * (1 - Math.Exp(-remaining / exhaust)) / flow:F1} s");
            }
            GUI.Label(new Rect(panel.x + 14, panel.yMax - 44, panel.width - 28, 36), lunarPlan.NumericallyVerified
                ? $"Groen: maanpassage op ~{Math.Max(0, lunarPlan.ClosestApproachMeters - system.Bodies[2].RadiusMeters) / 1000:F0} km hoogte. Kleine koerscorrecties kunnen nodig zijn."
                : "Te weinig brandstof voor een berekende route.", UiTheme.Small);
        }
    }
}
