using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RobotNettoyeur
{
    public enum RunMode { Idle, Single, Batch, Test }

    public class TrialSpec
    {
        public string strategyName;
        public Func<ICleaningStrategy> factory;   // pour les stratégies de test
        public int seed;
        public float duration = 600f;
        public float startBattery = 100f;
        public float startYaw = float.NaN;
        public Scenario scenario = Scenario.Loft;
        public float timeScale = 5f;
        public Action<TrialResult> onDone;

        public ICleaningStrategy Create()
        {
            return factory != null ? factory() : StrategyFactory.Create(strategyName);
        }
    }

    /// <summary>
    /// Chef d'orchestre : construit la scène, lance les essais, l'expérience (4 stratégies x 5 graines x 10 min simulées
    /// à timeScale 5), les tests d'acceptation, et exporte le CSV.
    /// </summary>
    public class SimulationManager : MonoBehaviour
    {
        public static SimulationManager Instance { get; private set; }

        // paramètres de l'expérience
        public float experimentDuration = 600f;
        public float experimentTimeScale = 5f;
        public int[] seeds = { 1, 2, 3, 4, 5 };
        public string csvSeparator = ",";

        public RobotController Robot { get; private set; }
        public CoverageGrid Grid { get; private set; }
        public EnvironmentInfo Env { get; private set; }
        public Scenario CurrentScenario { get; private set; }
        public RunMode Mode { get; private set; }
        public CameraRig Rig { get; private set; }
        public readonly List<TrialResult> Results = new List<TrialResult>();
        public readonly List<string> TestLog = new List<string>();
        public string LastCsvPath = "";
        public string Status = "";
        public int QueueIndex { get { return qi; } }
        public int QueueCount { get { return queue != null ? queue.Count : 0; } }
        public bool UpperVisible { get; private set; }

        public string SelectedStrategy = "Rows";
        public int SelectedSeed = 1;
        public float UiTimeScale = 5f;

        List<TrialSpec> queue;
        int qi;
        TrialSpec current;
        bool finishedPending;
        GameObject dockPad;
        Transform envParent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (FindFirstObjectByType<SimulationManager>() == null)
                new GameObject("Simulation").AddComponent<SimulationManager>();
        }

        // ------------------------------------------------------------------ initialisation
        void Awake()
        {
            Instance = this;
            Application.runInBackground = true;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            Physics.queriesHitBackfaces = true;      // murs en plans simples : on les voit des deux côtés
            Physics.autoSyncTransforms = false;
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 0.5f;

            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject c = new GameObject("Main Camera");
                c.tag = "MainCamera";
                cam = c.AddComponent<Camera>();
                if (FindFirstObjectByType<AudioListener>() == null) c.AddComponent<AudioListener>();
            }
            Rig = cam.GetComponent<CameraRig>();
            if (Rig == null) Rig = cam.gameObject.AddComponent<CameraRig>();
            Rig.cam = cam;

            if (FindFirstObjectByType<Light>() == null)
            {
                GameObject l = new GameObject("Directional Light");
                Light li = l.AddComponent<Light>();
                li.type = LightType.Directional;
                li.intensity = 1.1f;
                l.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            }

            envParent = new GameObject("World").transform;
            Robot = EnvironmentBuilder.BuildRobot(transform);
            Robot.TrialFinished += OnRobotTrialFinished;
            Rig.target = Robot.transform;

            UpperVisible = false;
            LoadScenario(Scenario.Loft);
            gameObject.AddComponent<SimulationPanel>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ scénarios
        public void LoadScenario(Scenario s)
        {
            if (Env != null && Env.root != null) DestroyImmediate(Env.root);
            if (Grid != null) Grid.DestroyOverlay();
            if (dockPad != null) DestroyImmediate(dockPad);

            EnvironmentInfo e = null;
            switch (s)
            {
                case Scenario.Loft: e = EnvironmentBuilder.BuildLoft(envParent); break;
                case Scenario.EmptyRoom: e = EnvironmentBuilder.BuildEmptyRoom(envParent, 4f, 4f); break;
                case Scenario.StairRoom: e = EnvironmentBuilder.BuildStairRoom(envParent); break;
            }
            if (e == null)
            {
                Status = "Modèle introuvable : repli sur la salle vide.";
                s = Scenario.EmptyRoom;
                e = EnvironmentBuilder.BuildEmptyRoom(envParent, 4f, 4f);
            }
            Env = e;
            CurrentScenario = s;
            Physics.SyncTransforms();

            Grid = new CoverageGrid();
            Grid.Build(e.gridBounds, e.dockHint, e.floorY, 0.55f);
            Grid.CreateOverlay(e.root.transform);

            Robot.grid = Grid;
            Robot.FloorY = e.floorY;
            Robot.DockPosition = Grid.DockPosition;
            Robot.ParkAtDock();
            dockPad = EnvironmentBuilder.BuildDockPad(e.root.transform, Grid.DockPosition);

            SetUpperVisible(UpperVisible);
            Rig.view = new Bounds(e.gridBounds.center, new Vector3(e.gridBounds.size.x + 0.5f, 1f, e.gridBounds.size.z + 0.5f));
            Status = e.description + " : " + Grid.FreeCount + " cases libres (" + Grid.FreeAreaM2.ToString("0.0", CultureInfo.InvariantCulture) + " m²)";
        }

        public void SetUpperVisible(bool v)
        {
            UpperVisible = v;
            if (Env == null) return;
            foreach (Renderer r in Env.upperLevel) if (r != null) r.enabled = v;
        }

        // ------------------------------------------------------------------ files d'essais
        public void RunSingle()
        {
            if (Mode != RunMode.Idle) return;
            TrialSpec t = new TrialSpec();
            t.strategyName = SelectedStrategy; t.seed = SelectedSeed;
            t.duration = experimentDuration; t.timeScale = UiTimeScale; t.scenario = CurrentScenario;
            BeginQueue(new List<TrialSpec> { t }, RunMode.Single);
        }

        public void RunExperiment()
        {
            if (Mode != RunMode.Idle) return;
            List<TrialSpec> q = new List<TrialSpec>();
            foreach (string name in StrategyFactory.Names)
                foreach (int sd in seeds)
                {
                    TrialSpec t = new TrialSpec();
                    t.strategyName = name; t.seed = sd; t.duration = experimentDuration;
                    t.timeScale = UiTimeScale; t.scenario = CurrentScenario;
                    q.Add(t);
                }
            Results.Clear();
            BeginQueue(q, RunMode.Batch);
        }

        void BeginQueue(List<TrialSpec> q, RunMode mode)
        {
            queue = q; qi = -1; Mode = mode; finishedPending = false;
            Advance();
        }

        public void Stop()
        {
            Robot.Abort();
            queue = null; current = null; Mode = RunMode.Idle; finishedPending = false;
            Time.timeScale = 1f;
            Status = "Arrêté.";
        }

        void Advance()
        {
            qi++;
            if (queue == null || qi >= queue.Count) { FinishQueue(); return; }
            current = queue[qi];
            if (current.scenario != CurrentScenario) LoadScenario(current.scenario);
            Time.timeScale = current.timeScale;
            Robot.BeginTrial(current.Create(), current.seed, current.duration, current.startBattery, current.startYaw);
            Status = "Essai " + (qi + 1) + "/" + queue.Count + " : " + Robot.StrategyName + ", graine " + current.seed;
        }

        void FinishQueue()
        {
            RunMode was = Mode;
            queue = null; current = null; Mode = RunMode.Idle;
            Time.timeScale = 1f;
            if (was == RunMode.Batch || was == RunMode.Single)
            {
                string path = SaveCsv();
                Status = "Terminé. CSV : " + path;
            }
        }

        void OnRobotTrialFinished(RobotController r) { finishedPending = true; }

        void Update()
        {
            if (Grid != null) Grid.FlushTexture();
            if (!finishedPending) return;
            finishedPending = false;
            if (current == null) return;
            TrialResult res = Robot.Snapshot(Env != null ? CurrentScenario.ToString() : "?");
            if (Mode != RunMode.Test || current.onDone == null) Results.Add(res);
            if (current.onDone != null) current.onDone(res);
            Advance();
        }

        // ------------------------------------------------------------------ CSV : une ligne par essai
        public string SaveCsv()
        {
            string dir = Application.isEditor ? Directory.GetParent(Application.dataPath).FullName : Application.persistentDataPath;
            string path = Path.Combine(dir, "results.csv");
            try
            {
                StringBuilder sb = new StringBuilder();
                string s = csvSeparator;
                sb.AppendLine("strategie" + s + "graine" + s + "couverture_pct" + s + "temps_s" + s + "batterie_pct" + s +
                              "distance_m" + s + "retours_base" + s + "recharges" + s + "chutes" + s + "batterie_vide" + s + "t50_s" + s + "t80_s" + s + "scenario");
                foreach (TrialResult t in Results)
                {
                    sb.AppendLine(t.strategy + s + t.seed + s + F(t.coverage, "0.00") + s + F(t.time, "0.00") + s + F(t.battery, "0.0") + s +
                                  F(t.distance, "0.0") + s + t.returns + s + t.charges + s + t.falls + s + (t.dead ? 1 : 0) + s +
                                  (t.t50 >= 0 ? F(t.t50, "0.0") : "") + s + (t.t80 >= 0 ? F(t.t80, "0.0") : "") + s + t.scenario);
                }
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                LastCsvPath = path;
            }
            catch (Exception ex)
            {
                LastCsvPath = "Erreur d'écriture : " + ex.Message;
            }
            return LastCsvPath;
        }

        static string F(float v, string fmt) { return v.ToString(fmt, CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ tests d'acceptation
        void Log(string line) { TestLog.Add(line); Debug.Log("[Test] " + line); }
        static string Pass(bool ok) { return ok ? "OK" : "ÉCHEC"; }

        /// <summary>Couverture d'une salle carrée vide vs calcul à la main (1 % près).</summary>
        public void TestEmptyRoom()
        {
            if (Mode != RunMode.Idle) return;
            TestLog.Clear();
            const float L = 2.6f;
            TrialSpec t = new TrialSpec();
            t.factory = () => new ScriptedLineStrategy(L);
            t.strategyName = "LigneDroite"; t.seed = 0; t.duration = 12f; t.timeScale = 5f;
            t.startYaw = 90f; t.scenario = Scenario.EmptyRoom;
            t.onDone = res =>
            {
                float room = 16f;
                float swath = L * RobotSpecs.BrushWidth + Mathf.PI * RobotSpecs.BrushRadius * RobotSpecs.BrushRadius;
                float expected = swath / room * 100f;
                bool okFree = Grid.FreeCount == 1600;
                bool okCov = Mathf.Abs(res.coverage - expected) <= 1f;
                Log("Salle 4 x 4 m : cases libres = " + Grid.FreeCount + " (attendu 1600) -> " + Pass(okFree));
                Log("Ligne de " + L.ToString("0.0", CultureInfo.InvariantCulture) + " m, brosse 36 cm : surface = " +
                    swath.ToString("0.000", CultureInfo.InvariantCulture) + " m² -> attendu " + expected.ToString("0.00", CultureInfo.InvariantCulture) +
                    " %, mesuré " + res.coverage.ToString("0.00", CultureInfo.InvariantCulture) + " % -> " + Pass(okCov));
            };
            BeginQueue(new List<TrialSpec> { t }, RunMode.Test);
        }

        /// <summary>Même graine => même trajet et même couverture.</summary>
        public void TestSeed()
        {
            if (Mode != RunMode.Idle) return;
            TestLog.Clear();
            TrialResult first = new TrialResult();
            List<TrialSpec> q = new List<TrialSpec>();
            for (int k = 0; k < 2; k++)
            {
                int kk = k;
                TrialSpec t = new TrialSpec();
                t.strategyName = "RandomBounce"; t.seed = 7; t.duration = 60f; t.timeScale = 10f; t.scenario = Scenario.Loft;
                t.onDone = res =>
                {
                    if (kk == 0) { first = res; return; }
                    bool same = res.cleanCells == first.cleanCells && Mathf.Abs(res.distance - first.distance) < 0.01f &&
                                Mathf.Abs(res.finalX - first.finalX) < 0.01f && Mathf.Abs(res.finalZ - first.finalZ) < 0.01f;
                    Log("Graine 7, 2 passages : cases " + first.cleanCells + " / " + res.cleanCells + ", distance " +
                        first.distance.ToString("0.00", CultureInfo.InvariantCulture) + " / " + res.distance.ToString("0.00", CultureInfo.InvariantCulture) +
                        " m -> " + Pass(same));
                };
                q.Add(t);
            }
            BeginQueue(q, RunMode.Test);
        }

        /// <summary>Résultats comparables à timeScale 1 et 5 (2 % près).</summary>
        public void TestTimeScale()
        {
            if (Mode != RunMode.Idle) return;
            TestLog.Clear();
            float cov1 = 0f;
            List<TrialSpec> q = new List<TrialSpec>();
            float[] scales = { 1f, 5f };
            for (int k = 0; k < 2; k++)
            {
                int kk = k;
                TrialSpec t = new TrialSpec();
                t.strategyName = "RandomBounce"; t.seed = 3; t.duration = 30f; t.timeScale = scales[k]; t.scenario = Scenario.Loft;
                t.onDone = res =>
                {
                    if (kk == 0) { cov1 = res.coverage; return; }
                    float d = Mathf.Abs(res.coverage - cov1);
                    Log("timeScale 1 : " + cov1.ToString("0.00", CultureInfo.InvariantCulture) + " %, timeScale 5 : " +
                        res.coverage.ToString("0.00", CultureInfo.InvariantCulture) + " % (écart " + d.ToString("0.00", CultureInfo.InvariantCulture) + ") -> " + Pass(d <= 2f));
                };
                q.Add(t);
            }
            BeginQueue(q, RunMode.Test);
        }

        /// <summary>Sous 15 % : retour à la base, recharge, reprise ; jamais à 0 % loin de la base.</summary>
        public void TestBattery()
        {
            if (Mode != RunMode.Idle) return;
            TestLog.Clear();
            TrialSpec t = new TrialSpec();
            t.strategyName = "RandomBounce"; t.seed = 1; t.duration = 240f; t.timeScale = 10f;
            t.startBattery = 22f; t.scenario = Scenario.Loft;
            t.onDone = res =>
            {
                bool ok = res.returns >= 1 && res.charges >= 1 && res.resumes >= 1 && !res.dead && res.falls == 0;
                Log("Départ à 22 % : retours " + res.returns + ", recharges " + res.charges + ", reprises " + res.resumes +
                    ", batterie vide loin de la base : " + (res.dead ? "OUI" : "non") + " -> " + Pass(ok));
            };
            BeginQueue(new List<TrialSpec> { t }, RunMode.Test);
        }

        /// <summary>Aucune chute dans l'escalier, quelle que soit la stratégie.</summary>
        public void TestStairs()
        {
            if (Mode != RunMode.Idle) return;
            TestLog.Clear();
            List<TrialSpec> q = new List<TrialSpec>();
            foreach (string name in StrategyFactory.Names)
            {
                TrialSpec t = new TrialSpec();
                t.strategyName = name; t.seed = 1; t.duration = 150f; t.timeScale = 10f; t.scenario = Scenario.StairRoom;
                t.onDone = res =>
                {
                    Log(res.strategy + " : chutes = " + res.falls + ", couverture " + res.coverage.ToString("0.0", CultureInfo.InvariantCulture) + " % -> " + Pass(res.falls == 0));
                };
                q.Add(t);
            }
            BeginQueue(q, RunMode.Test);
        }
    }
}
