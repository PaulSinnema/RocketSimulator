using RocketSim.Core;
using UnityEngine;

namespace RocketSim.Unity
{
    public sealed partial class SimulationManager
    {
        private static readonly GameDifficulty[] DifficultyChoices = { GameDifficulty.Easy, GameDifficulty.Medium, GameDifficulty.Hard };
        private static readonly string[] DifficultyNames = { "Makkelijk", "Gemiddeld", "Moeilijk" };
        private static readonly string[] DifficultyDetails = {
            "+25% brandstof\nMeer marge bij hitte en landing",
            "Normale brandstof\nNormale marge bij hitte en landing",
            "-15% brandstof\nMinder marge bij hitte en landing" };

        private void DrawMainMenu()
        {
            // Upright phones get the rocket below the buttons.
            bool upright = Screen.height > Screen.width; float width = upright ? 760 : 1100, height = upright ? 1240 : 640;
            var oldMatrix = GUI.matrix;
            var background = UiTheme.Background; background.a = .84f;
            UiTheme.Fill(new Rect(0, 0, Screen.width, Screen.height), background);
            float scale = Mathf.Min(Screen.width / width, Screen.height / height);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - width * scale) / 2, (Screen.height - height * scale) / 2, 0), Quaternion.identity, Vector3.one * scale);
            GUI.enabled = !launchWarningOpen;

            GUI.Label(new Rect(50, 48, 660, 54), "RAKETSIMULATOR", UiTheme.Title);
            UiTheme.Fill(new Rect(52, 106, 90, 4), UiTheme.Accent);
            GUI.Label(new Rect(50, 122, 660, 26), "Ontwerp je raket, kies je moeilijkheid en vlieg naar de maan.", UiTheme.Body);
            DrawDifficultyCards();
            DrawMenuButtons();
            DrawRocketSummary(upright ? new Rect(50, 620, 660, 570) : new Rect(750, 48, 300, 544));

            GUI.enabled = true;
            if (launchWarningOpen) DrawLaunchWarning(new Rect(0, 0, width, height));
            GUI.matrix = oldMatrix;
        }

        private void DrawDifficultyCards()
        {
            GUI.Label(new Rect(50, 182, 660, 24), "MOEILIJKHEID", UiTheme.Heading);
            for (int i = 0; i < DifficultyChoices.Length; i++)
            {
                bool selected = DifficultyChoices[i] == selectedDifficulty;
                var card = new Rect(50 + i * 225, 214, 210, 130);
                if (GUI.Button(card, "", selected ? UiTheme.Selected : GUI.skin.button))
                {
                    selectedDifficulty = DifficultyChoices[i];
                    PlayerPrefs.SetInt("RocketDifficulty", (int)selectedDifficulty);
                }
                GUI.Label(new Rect(card.x + 16, card.y + 14, 178, 24), DifficultyNames[i], UiTheme.Heading);
                GUI.Label(new Rect(card.x + 16, card.y + 46, 178, 78), DifficultyDetails[i], UiTheme.Body);
            }
            GUI.Label(new Rect(50, 354, 660, 20), "De keuze geldt voor een nieuwe vlucht.", UiTheme.Small);
        }

        private void DrawMenuButtons()
        {
            float y = 404;
            if (flightStarted)
            {
                if (GUI.Button(new Rect(50, y, 660, 58), "Doorgaan met vlucht", UiTheme.LargePrimary)) showMainMenu = false;
                y += 72;
            }
            if (GUI.Button(new Rect(50, y, 322, 58), flightStarted ? "Nieuwe vlucht" : "Start vlucht", flightStarted ? UiTheme.LargeButton : UiTheme.LargePrimary))
            {
                if (DesignWarnings(savedDesign).Count > 0) launchWarningOpen = true;
                else StartDesignedFlight();
            }
            if (GUI.Button(new Rect(388, y, 322, 58), "Ontwerp raket", UiTheme.LargeButton)) OpenRocketBuilder();
        }

        private void DrawRocketSummary(Rect panel)
        {
            GUI.Box(panel, "");
            GUI.Label(new Rect(panel.x + 20, panel.y + 14, 260, 24), "JOUW RAKET", UiTheme.Heading);
            float total = (float)savedDesign.TotalHeight;
            RocketDesignEditor.Bounds(savedDesign.Rocket, out int left, out int bottom, out int right, out int top);
            float zoom = Mathf.Min(Mathf.Min((panel.height - 154) / ((top - bottom) * Cell), (panel.width - 30) / ((right - left) * Cell)), 24), middle = panel.y + 40 + (panel.height - 144) / 2;
            RocketPartPainter.DrawParts(savedDesign.Rocket, new Vector2(panel.center.x - (left + right) / 2f * Cell * zoom, middle + (bottom + top) / 2f * Cell * zoom), zoom);
            double mass = savedDesign.TotalMass(DifficultySettings.For(selectedDifficulty).FuelMultiplier);
            UiTheme.Fill(new Rect(panel.x + 20, panel.yMax - 92, panel.width - 40, 1), new Color(.25f, .37f, .49f));
            GUI.Label(new Rect(panel.x + 20, panel.yMax - 82, 260, 70),
                $"Hoogte: {total:F1} m\nMassa: {mass / 1000:F0} t\nTrappen: {savedDesign.Stages.Count}", UiTheme.Body);
        }

        private void DrawLaunchWarning(Rect screen)
        {
            // Larger than the menu, so the edges of a wide window are covered too.
            UiTheme.Fill(new Rect(-4000, -4000, 9000, 9000), new Color(0, 0, 0, .55f));
            var box = new Rect(screen.center.x - 235, screen.center.y - 165, 470, 330);
            UiTheme.Fill(new Rect(box.x + 3, box.y + 3, box.width - 6, box.height - 6), UiTheme.Background);
            GUI.Box(box, "");
            GUI.Label(new Rect(box.x + 28, box.y + 22, 414, 26), "WAARSCHUWINGEN", UiTheme.Heading);
            GUI.Label(new Rect(box.x + 28, box.y + 60, 414, 185), string.Join("\n", DesignWarnings(savedDesign)), UiTheme.Body);
            if (GUI.Button(new Rect(box.x + 28, box.yMax - 72, 200, 48), "Aanpassen", UiTheme.Primary)) { launchWarningOpen = false; OpenRocketBuilder(); }
            if (GUI.Button(new Rect(box.x + 242, box.yMax - 72, 200, 48), "Toch lanceren")) { launchWarningOpen = false; StartDesignedFlight(); }
        }
    }
}
