using System;
using System.Collections.Generic;
using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    public sealed partial class SimulationManager
    {
        [Serializable]
        private sealed class SavedRocket { public List<BuildPart> Parts = new List<BuildPart>(); }

        private RocketDesign savedDesign, activeDesign;
        private bool showBuilder, hasOwnDesign;
        private string builderMessage;
        [Serializable]
        private sealed class OldRocket { public List<OldPart> Parts = new List<OldPart>(); }
        private const string DesignKey = "RocketDesignV2", OldDesignKey = "RocketDesignV1";

        // Index in the design of the lowest stage that is still attached.
        private int CurrentStage => activeDesign.Stages.Count - rocket.Stages.Count;
        private bool HasCapsule => activeDesign.HasCapsuleFrom(CurrentStage);

        private void LoadRocketDesign()
        {
            List<BuildPart> parts = null;
            try
            {
                parts = JsonUtility.FromJson<SavedRocket>(PlayerPrefs.GetString(DesignKey, ""))?.Parts;
                if (parts == null) { var old = JsonUtility.FromJson<OldRocket>(PlayerPrefs.GetString(OldDesignKey, ""))?.Parts; if (old != null) parts = OldDesign.Convert(old); }
            }
            catch (Exception) { /* A damaged save counts as no save. */ }
            // Parts that no longer exist, such as the steering thrusters, are left out.
            parts?.RemoveAll(p => p == null || !RocketLayout.Exists(p.Kind, p.Value));
            hasOwnDesign = parts != null && parts.Count > 0 && parts.TrueForAll(p => p.Rotation >= 0 && p.Rotation < 4);
            savedDesign = hasOwnDesign ? new RocketDesign(parts) : RocketDesign.CreateDefault();
        }
        private void SaveRocketDesign(RocketDesign design)
        {
            savedDesign = design; hasOwnDesign = true;
            PlayerPrefs.SetString(DesignKey, JsonUtility.ToJson(new SavedRocket { Parts = design.Parts })); PlayerPrefs.Save();
        }
        private List<string> DesignWarnings(RocketDesign design) => design.Warnings(DifficultySettings.For(selectedDifficulty).FuelMultiplier);

        private RocketSection LowestSection => rocket.Stages.Count > 0 ? activeDesign.Stages[CurrentStage] : activeDesign.Top;
        // Engines that were clicked, and the ones that really burn.
        private readonly HashSet<PlacedPart> chosenEngines = new HashSet<PlacedPart>(), burningEngines = new HashSet<PlacedPart>();
        private bool EngineChosen => AttachedEngines(false).Exists(a => chosenEngines.Contains(a.Part));
        private bool CanToggleEngine => AttachedEngines(false).Count > 0 && rocket.State != ContactState.Crashed && rocket.State != ContactState.BurnedUp;
        private string EngineButtonText => rocket.EnginesOn ? "Motor uit" : rocket.State == ContactState.Flying ? "Motor starten" : "Opstijgen";
        // The first start takes the space bar or the button; after that a click works at once.
        private bool enginesStarted;
        // Starts the chosen engines, or stops all of them.
        private void ToggleEngine()
        {
            if (!CanToggleEngine) return;
            if (rocket.EnginesOn) { rocket.SetEngines(false); return; }
            if (!EngineChosen) { ShowHint("Klik eerst op een motor om hem te kiezen."); return; }
            burningEngines.Clear(); burningEngines.UnionWith(chosenEngines);
            StartEngines();
        }
        private void StartEngines()
        {
            RocketDesign.ChooseEngines(LowestSection, rocket.Stages[0], burningEngines);
            // Without gas nothing would happen.
            if (rocket.Engine.Throttle <= 0) rocket.Engine.Throttle = 1;
            rocket.SetEngines(true); enginesStarted |= rocket.EnginesOn;
            if (!rocket.EnginesOn) ShowHint("Geen brandstof voor deze motor.");
        }
        // Before the start a click only chooses. During the flight it switches this engine off or on.
        private void ChooseEngine(PlacedPart engine)
        {
            sounds.Play(Sound.PartSnap, .6f);
            if (!enginesStarted || rocket.State != ContactState.Flying) { if (!chosenEngines.Remove(engine)) chosenEngines.Add(engine); return; }
            if (!rocket.EnginesOn) burningEngines.Clear();
            if (burningEngines.Remove(engine)) { RocketDesign.ChooseEngines(LowestSection, rocket.Stages[0], burningEngines); return; }
            chosenEngines.Add(engine); burningEngines.Add(engine); StartEngines();
        }
        private string flightHint;
        private float hintEnd;
        private void ShowHint(string text) { flightHint = text; hintEnd = Time.unscaledTime + 3; }
        private void DrawHint(float width, float top)
        {
            string text = Time.unscaledTime < hintEnd ? flightHint : !showMap && CanToggleEngine && !rocket.EnginesOn && !EngineChosen ? "Klik op een motor om hem te kiezen, daarna " + (Compact ? "START." : "spatie of Opstijgen.") : null;
            if (text == null) return;
            float size = Mathf.Min(width - 12, 400); GUI.Label(new Rect((width - size) / 2, top, size, 26), text, UiTheme.Tooltip);
        }

        // Engines of the lowest stage, with their middle in metres on the rocket. Optionally only the ones that burn.
        private List<(PlacedPart Part, Vector2 Place)> AttachedEngines(bool onlyBurning)
        {
            var engines = new List<(PlacedPart, Vector2)>();
            if (rocket.Stages.Count == 0) return engines;
            var section = LowestSection;
            if (!onlyBurning || rocket.Engine.Enabled) foreach (var engine in section.Engines) if (!onlyBurning || burningEngines.Contains(engine)) engines.Add((engine, new Vector2((float)engine.X, (float)engine.Middle)));
            if (rocket.Boosters != null && (!onlyBurning || rocket.Boosters.Engine.Enabled))
                foreach (var side in section.Sides) foreach (var engine in side.Engines) if (!onlyBurning || burningEngines.Contains(engine)) engines.Add((engine, new Vector2((float)(side.X + engine.X), (float)(side.Bottom + engine.Middle))));
            return engines;
        }
        private Vector2 enginePress;
        // Clicking an engine chooses it, or not any more. A green mark shows a chosen engine.
        private void HandleEngineClick(bool overPanel)
        {
            if (showMap || !CanToggleEngine) return;
            var e = Event.current; float mark = Compact ? 5 * CompactScale : 6, nearest = float.MaxValue; PlacedPart picked = null;
            foreach (var engine in AttachedEngines(false))
            {
                var part = engine.Part.Part; var middle = ToScreen(engine.Place); bool chosen = chosenEngines.Contains(engine.Part);
                float reach = Mathf.Max(part.Columns, part.Rows) * Cell / 2 / MetersPerPixel + (Compact ? 12 * CompactScale : 8), distance = (e.mousePosition - middle).magnitude;
                if (distance < reach && distance < nearest) { nearest = distance; picked = engine.Part; }
                if (e.type != EventType.Repaint || burningEngines.Contains(engine.Part) && rocket.EnginesOn) continue;
                if (chosen) UiTheme.Fill(new Rect(middle.x - mark, middle.y - mark, 2 * mark, 2 * mark), new Color(.25f, .85f, .4f));
            }
            if (overPanel) return;
            if (e.type == EventType.MouseDown && e.button == 0) enginePress = e.mousePosition;
            if (picked == null) return;
            if (e.type == EventType.Repaint && !Compact) GUI.Label(new Rect(e.mousePosition.x + 14, e.mousePosition.y + 10, 150, 24), enginesStarted && rocket.State == ContactState.Flying ? "Klik: motor aan of uit" : chosenEngines.Contains(picked) ? "Klik: niet kiezen" : "Klik: motor kiezen", UiTheme.Tooltip);
            // A swipe is not a click.
            if (e.type == EventType.MouseUp && e.button == 0 && (e.mousePosition - enginePress).magnitude < (Compact ? 8 * CompactScale : 6)) { ChooseEngine(picked); e.Use(); }
        }
        private float MetersPerPixel => (float)(2 * view.orthographicSize / Mathf.Max(1, view.pixelHeight) / UnitsPerMeter);
        // A place in metres on the rocket, in GUI pixels.
        private Vector2 ToScreen(Vector2 place)
        {
            var point = view.WorldToScreenPoint(rocketVisual.TransformPoint(place)); return new Vector2(point.x, Screen.height - point.y);
        }
    }
}
