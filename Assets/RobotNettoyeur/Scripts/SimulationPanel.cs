using System.Globalization;
using UnityEngine;

namespace RobotNettoyeur
{
    /// <summary>Panneau de contrôle et d'affichage des résultats (IMGUI : aucune dépendance de paquet).</summary>
    public class SimulationPanel : MonoBehaviour
    {
        SimulationManager sim;
        Vector2 scroll;
        string seedText = "1";
        Texture2D bg;
        GUIStyle small;
        const float PanelW = 420f;

        void Start()
        {
            sim = SimulationManager.Instance;
            bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.09f, 0.11f, 1f));
            bg.Apply();
        }

        static string P(float v, string f = "0.0") { return v.ToString(f, CultureInfo.InvariantCulture); }

        void Update()
        {
            if (sim != null && sim.Rig != null)
            {
                float scale = Mathf.Max(1f, Screen.height / 800f);
                sim.Rig.panelFraction = Mathf.Clamp(PanelW * scale / Screen.width, 0.2f, 0.6f);
            }
        }

        void OnGUI()
        {
            if (sim == null) return;
            float scale = Mathf.Max(1f, Screen.height / 800f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float h = Screen.height / scale;
            GUI.skin.label.richText = true;
            if (small == null) { small = new GUIStyle(GUI.skin.label); small.fontSize = 11; small.wordWrap = true; }

            GUI.DrawTexture(new Rect(0, 0, PanelW, h), bg);
            GUILayout.BeginArea(new Rect(8, 6, PanelW - 16, h - 12));
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label("<b>Robot nettoyeur</b>  -  projet 12");
            bool idle = sim.Mode == RunMode.Idle;

            // scénario
            GUILayout.Label("Scène");
            GUILayout.BeginHorizontal();
            GUI.enabled = idle;
            if (GUILayout.Toggle(sim.CurrentScenario == Scenario.Loft, "Loft", "Button") && sim.CurrentScenario != Scenario.Loft) sim.LoadScenario(Scenario.Loft);
            if (GUILayout.Toggle(sim.CurrentScenario == Scenario.EmptyRoom, "Salle vide", "Button") && sim.CurrentScenario != Scenario.EmptyRoom) sim.LoadScenario(Scenario.EmptyRoom);
            if (GUILayout.Toggle(sim.CurrentScenario == Scenario.StairRoom, "Escalier", "Button") && sim.CurrentScenario != Scenario.StairRoom) sim.LoadScenario(Scenario.StairRoom);
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            // stratégie / graine
            GUILayout.Label("Stratégie");
            GUILayout.BeginHorizontal();
            GUI.enabled = idle;
            foreach (string n in StrategyFactory.Names)
                if (GUILayout.Toggle(sim.SelectedStrategy == n, n, "Button")) sim.SelectedStrategy = n;
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Graine", GUILayout.Width(50));
            GUI.enabled = idle;
            seedText = GUILayout.TextField(seedText, 6, GUILayout.Width(60));
            int sd; if (int.TryParse(seedText, out sd)) sim.SelectedSeed = sd;
            GUI.enabled = true;
            GUILayout.Label("timeScale ×" + P(sim.UiTimeScale, "0"), GUILayout.Width(90));
            sim.UiTimeScale = Mathf.Round(GUILayout.HorizontalSlider(sim.UiTimeScale, 1f, 20f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUI.enabled = idle;
            if (GUILayout.Button("Essai unique (10 min)")) sim.RunSingle();
            if (GUILayout.Button("Expérience complète (20 essais)")) sim.RunExperiment();
            GUI.enabled = !idle;
            if (GUILayout.Button("Arrêter")) sim.Stop();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            // vues
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(sim.Rig.topView ? "Vue : dessus" : "Vue : suivi")) sim.Rig.topView = !sim.Rig.topView;
            if (GUILayout.Button(sim.UpperVisible ? "Masquer toit/étage" : "Afficher toit/étage")) sim.SetUpperVisible(!sim.UpperVisible);
            GUILayout.EndHorizontal();

            // état en direct
            RobotController r = sim.Robot;
            GUILayout.Space(4);
            GUILayout.Label(sim.Status, small);
            if (r.Battery != null)
            {
                GUILayout.Label("État : " + r.State + "   |   stratégie : " + r.StrategyName + " (graine " + r.Seed + ")", small);
                GUILayout.Label("Temps simulé : " + P(r.SimTime) + " s   |   couverture : <b>" + P(sim.Grid.Coverage01 * 100f, "0.0") + " %</b>   |   batterie : " +
                                P(r.Battery.Percent, "0") + " %", small);
                GUILayout.Label("Distance : " + P(r.Distance) + " m   retours : " + r.Returns + "   recharges : " + r.Charges + "   chutes : " + r.Falls, small);
                Rect bar = GUILayoutUtility.GetRect(10, 12);
                GUI.DrawTexture(bar, Texture2D.grayTexture);
                GUI.color = r.Battery.Percent < 15f ? Color.red : Color.green;
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(r.Battery.Percent / 100f), bar.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (sim.QueueCount > 1) GUILayout.Label("Progression : essai " + (sim.QueueIndex + 1) + " / " + sim.QueueCount, small);

            // tests
            GUILayout.Space(6);
            GUILayout.Label("<b>Points de test</b>");
            GUI.enabled = idle;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Couverture salle vide")) sim.TestEmptyRoom();
            if (GUILayout.Button("Même graine")) sim.TestSeed();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("timeScale 1 vs 5")) sim.TestTimeScale();
            if (GUILayout.Button("Batterie < 15 %")) sim.TestBattery();
            if (GUILayout.Button("Escalier")) sim.TestStairs();
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            foreach (string line in sim.TestLog) GUILayout.Label(line, small);

            // résultats
            GUILayout.Space(6);
            GUILayout.Label("<b>Résultats</b> (" + sim.Results.Count + " essais)");
            if (sim.Results.Count > 0)
            {
                GUILayout.Label("stratégie / graine / couv.% / temps / batt.% / retours", small);
                foreach (TrialResult t in sim.Results)
                    GUILayout.Label(t.strategy + "  #" + t.seed + "   " + P(t.coverage, "0.0") + " %   " + P(t.time, "0") + " s   " +
                                    P(t.battery, "0") + " %   r" + t.returns + (t.falls > 0 ? "   CHUTE!" : ""), small);
                AverageTable();
                if (GUILayout.Button("Enregistrer le CSV")) sim.SaveCsv();
            }
            if (!string.IsNullOrEmpty(sim.LastCsvPath)) GUILayout.Label("CSV : " + sim.LastCsvPath, small);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void AverageTable()
        {
            GUILayout.Space(4);
            GUILayout.Label("Moyennes par stratégie :", small);
            foreach (string n in StrategyFactory.Names)
            {
                float sum = 0f; int c = 0;
                foreach (TrialResult t in sim.Results) if (t.strategy == n) { sum += t.coverage; c++; }
                if (c > 0) GUILayout.Label(n + " : " + P(sum / c, "0.0") + " % (" + c + " essais)", small);
            }
        }
    }
}
