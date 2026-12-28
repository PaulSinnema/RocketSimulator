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
        private const string DesignKey = "RocketDesignV1";

        // Index in the design of the lowest stage that is still attached.
        private int CurrentStage => activeDesign.Stages.Count - rocket.Stages.Count;
        private bool HasCapsule => activeDesign.HasCapsuleFrom(CurrentStage);

        private void LoadRocketDesign()
        {
            SavedRocket saved = null;
            try { saved = JsonUtility.FromJson<SavedRocket>(PlayerPrefs.GetString(DesignKey, "")); }
            catch (Exception) { /* A damaged save counts as no save. */ }
            if (saved != null && saved.Parts != null) UpdateOldParts(saved.Parts);
            hasOwnDesign = saved != null && saved.Parts != null && saved.Parts.Count > 0 && saved.Parts.TrueForAll(p => RocketLayout.Exists(p.Kind, p.Value));
            savedDesign = hasOwnDesign ? new RocketDesign(saved.Parts) : RocketDesign.CreateDefault();
        }
        // Older saves have three capsules and payload (kind 5, 2 metres high).
        private static void UpdateOldParts(List<BuildPart> parts)
        {
            parts.RemoveAll(p => p == null);
            foreach (var payload in parts.FindAll(p => (int)p.Kind == 5))
            {
                parts.Remove(payload);
                foreach (var part in parts) if (Math.Abs(part.X - payload.X) < .01 && part.Bottom > payload.Bottom + 1.9) part.Bottom -= 2;
            }
            foreach (var part in parts) if (part.Kind == PartKind.Capsule) part.Value = 0;
        }
        private void SaveRocketDesign(RocketDesign design)
        {
            savedDesign = design; hasOwnDesign = true;
            PlayerPrefs.SetString(DesignKey, JsonUtility.ToJson(new SavedRocket { Parts = design.Parts })); PlayerPrefs.Save();
        }
        private List<string> DesignWarnings(RocketDesign design) => design.Warnings(DifficultySettings.For(selectedDifficulty).FuelMultiplier);

        private RocketSection LowestSection => rocket.Stages.Count > 0 ? activeDesign.Stages[CurrentStage] : activeDesign.Top;
        private bool CanToggleEngine => rocket.HasWorkingEngine && rocket.State != ContactState.Crashed && rocket.State != ContactState.BurnedUp;
        private void ToggleEngine()
        {
            if (CanToggleEngine) rocket.SetEngines(!rocket.EnginesOn);
        }
        // Clicking a lowest engine or a booster engine switches them on or off.
        private void HandleEngineClick()
        {
            var e = Event.current;
            if (showMap || !CanToggleEngine) return;
            var center = view.WorldToScreenPoint(rocketVisual.position);
            float metersPerPixel = (float)(2 * view.orthographicSize / Mathf.Max(1, view.pixelHeight) / UnitsPerMeter), margin = 10 * metersPerPixel;
            var world = view.ScreenToWorldPoint(new Vector3(e.mousePosition.x, Screen.height - e.mousePosition.y, center.z));
            var point = rocketVisual.InverseTransformPoint(world);
            bool Over(int engine, float x, double bottom) => engine >= 0 && Mathf.Abs(point.x - x) < RocketDesign.Engines[engine].Width / 2 + margin &&
                point.y > bottom - margin && point.y < bottom + RocketDesign.Engines[engine].Height + margin;
            bool over = Over(LowestSection.Engine, 0, 0);
            if (rocket.Boosters != null) foreach (int side in new[] { -1, 1 }) over |= Over(LowestSection.Booster.Engine, side * (float)RocketLayout.SideOffset, LowestSection.Booster.Bottom);
            if (!over) return;
            if (e.type == EventType.Repaint) GUI.Label(new Rect(e.mousePosition.x + 14, e.mousePosition.y + 10, 130, 24), rocket.EnginesOn ? "Klik: motor uit" : "Klik: motor aan", UiTheme.Tooltip);
            if (e.type == EventType.MouseDown && e.button == 0) { ToggleEngine(); e.Use(); }
        }
    }
}
