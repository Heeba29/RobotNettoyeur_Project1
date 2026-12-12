using System;
using UnityEngine;

namespace RobotNettoyeur
{
    public enum RobotState { Idle, Cleaning, CliffReflex, ReturnToDock, Charging, ResumeTrip, Realign }

    public struct TrialResult
    {
        public string scenario;
        public string strategy;
        public int seed;
        public float coverage;      // 0..100
        public float time;          // secondes simulées
        public float battery;       // % final
        public float distance;      // m
        public int returns;         // retours à la base
        public int charges;         // recharges terminées
        public int resumes;         // reprises effectuées
        public int falls;           // chutes (doit rester 0)
        public bool dead;           // batterie à 0 % loin de la base (doit rester faux)
        public float t50;           // temps pour atteindre 50 % (-1 si jamais)
        public float t80;
        public int cleanCells;
        public float finalX, finalZ;
    }

    /// <summary>
    /// Diagramme : Capteurs -> ICleaningStrategy -> Drive/Rigidbody -> CoverageGrid ; Battery -> DockReturn.
    /// Toute la logique tourne dans FixedUpdate à pas fixe : le temps simulé est (pas x 0,02 s),
    /// donc indépendant de Time.timeScale et de la fréquence d'affichage.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class RobotController : MonoBehaviour
    {
        public RobotSensors sensors;
        public CoverageGrid grid;
        public float batteryCapacityMeters = 120f;

        public RobotBattery Battery { get; private set; }
        public RobotState State { get; private set; }
        public bool TrialRunning { get; private set; }
        public float SimTime { get; private set; }
        public float Distance { get { return distance; } }
        public int Returns { get; private set; }
        public int Charges { get; private set; }
        public int Resumes { get; private set; }
        public int Falls { get; private set; }
        public bool BatteryDied { get; private set; }
        public string StrategyName { get { return strategy != null ? strategy.Name : "-"; } }
        public int Seed { get { return seed; } }
        public Vector3 DockPosition { get; set; }
        public float FloorY { get; set; }

        public event Action<RobotController> TrialFinished;

        Rigidbody rb;
        ICleaningStrategy strategy;
        int seed;
        float duration;
        int steps;
        float distance;
        float strategyOdo;      // odomètre vu par la stratégie : ne compte pas le trajet retour / reprise
        float yaw;              // gyro, + = gauche
        float lastYawDeg;
        Vector2 lastPos2;
        bool bumperFlag;
        bool lowFlag, guardFlag;
        float t50 = -1f, t80 = -1f;

        // anti-chute
        RobotState reflexPrev;
        float reflexBack;
        int reflexClear;
        bool sawLeft, sawRight;
        bool pendingCliffEvent;
        int pendingCliffSide;

        // retour / reprise
        readonly TrailGraph trail = new TrailGraph();
        readonly DockReturn dockReturn = new DockReturn();
        int resumeNode;
        float resumeYaw;

        const float ReflexSpeed = 0.15f;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (sensors == null) sensors = GetComponent<RobotSensors>();
            State = RobotState.Idle;
        }

        // ------------------------------------------------------------------ pare-chocs (capteur de collision)
        void OnCollisionEnter(Collision c) { CheckBumper(c); }
        void OnCollisionStay(Collision c) { CheckBumper(c); }

        void CheckBumper(Collision c)
        {
            // Pare-chocs à l'AVANT : on ne retient que les contacts dont la normale s'oppose au cap (hors sol).
            // Un contact sur le côté (robot rond, qui tourne sur place) ne compte pas.
            Vector3 fwd = rb.rotation * Vector3.forward;
            for (int i = 0; i < c.contactCount; i++)
            {
                Vector3 n = c.GetContact(i).normal;
                if (Mathf.Abs(n.y) >= 0.5f) continue;
                if (n.x * fwd.x + n.z * fwd.z < -0.35f) { bumperFlag = true; return; }
            }
        }

        // ------------------------------------------------------------------ pose
        public void PlaceAt(Vector3 position, float yawDeg)
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            Vector3 p = new Vector3(position.x, FloorY + 0.004f, position.z);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = p;
            rb.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yawDeg, 0f));
            Physics.SyncTransforms();
            lastPos2 = new Vector2(p.x, p.z);
            lastYawDeg = yawDeg;
        }

        public void ParkAtDock()
        {
            Abort();
            PlaceAt(DockPosition, 0f);
        }

        // ------------------------------------------------------------------ essai
        public void BeginTrial(ICleaningStrategy strat, int trialSeed, float durationSeconds, float startBatteryPercent, float startYawDeg)
        {
            strategy = strat;
            seed = trialSeed;
            strategy.Reset(trialSeed);
            duration = durationSeconds;

            float yaw0 = startYawDeg;
            if (float.IsNaN(yaw0)) yaw0 = new System.Random(unchecked(trialSeed * 31 + 17)).Next(0, 360);
            PlaceAt(DockPosition, yaw0);

            Battery = new RobotBattery(batteryCapacityMeters);
            Battery.SetPercent(startBatteryPercent);
            Battery.LowBattery += OnLowBattery;

            grid.ResetClean();
            trail.Clear(new Vector2(DockPosition.x, DockPosition.z));

            steps = 0; SimTime = 0f; distance = 0f; strategyOdo = 0f; yaw = 0f;
            Returns = Charges = Resumes = Falls = 0;
            BatteryDied = false;
            lowFlag = guardFlag = false;
            t50 = t80 = -1f;
            pendingCliffEvent = false; bumperFlag = false;
            lastPos2 = new Vector2(DockPosition.x, DockPosition.z);
            lastYawDeg = yaw0;
            State = RobotState.Cleaning;
            TrialRunning = true;
        }

        public void Abort()
        {
            TrialRunning = false;
            State = RobotState.Idle;
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        }

        void OnLowBattery() { lowFlag = true; }

        public TrialResult Snapshot(string scenarioName)
        {
            TrialResult t = new TrialResult();
            t.scenario = scenarioName;
            t.strategy = StrategyName;
            t.seed = seed;
            t.coverage = grid.Coverage01 * 100f;
            t.time = SimTime;
            t.battery = Battery != null ? Battery.Percent : 0f;
            t.distance = distance;
            t.returns = Returns; t.charges = Charges; t.resumes = Resumes; t.falls = Falls;
            t.dead = BatteryDied;
            t.t50 = t50; t.t80 = t80;
            t.cleanCells = grid.CleanCount;
            Vector3 p = rb != null ? rb.position : Vector3.zero;
            t.finalX = p.x; t.finalZ = p.z;
            return t;
        }

        // ------------------------------------------------------------------ boucle de simulation
        void FixedUpdate()
        {
            if (!TrialRunning) return;
            float dt = Time.fixedDeltaTime;
            steps++;
            SimTime = steps * dt;

            Vector3 p = rb.position;
            Vector2 p2 = new Vector2(p.x, p.z);

            if (p.y < FloorY - 0.30f) { HandleFall(); return; }

            // odométrie, batterie (baisse avec la distance), gyroscope
            float moved = (p2 - lastPos2).magnitude;
            lastPos2 = p2;
            if (moved < 0.2f)
            {
                distance += moved;
                if (State == RobotState.Cleaning || (State == RobotState.CliffReflex && reflexPrev == RobotState.Cleaning)) strategyOdo += moved;
                if (State != RobotState.Charging) Battery.Drain(moved);
            }
            float yRaw = rb.rotation.eulerAngles.y;
            yaw -= Mathf.DeltaAngle(lastYawDeg, yRaw) * Mathf.Deg2Rad;
            lastYawDeg = yRaw;

            // brosse
            if (State != RobotState.Charging && State != RobotState.Idle) grid.Mark(p2);
            if (t50 < 0f && grid.Coverage01 >= 0.5f) t50 = SimTime;
            if (t80 < 0f && grid.Coverage01 >= 0.8f) t80 = SimTime;

            // capteurs
            SensorReadings r = new SensorReadings();
            r.dt = dt; r.time = SimTime; r.odometer = strategyOdo; r.yaw = yaw;
            r.bumper = bumperFlag; bumperFlag = false;
            sensors.Sample(rb, ref r);
            bool cliffNow = r.cliffLeft || r.cliffRight;

            // batterie vide loin de la base : arrêt (ne doit jamais arriver grâce au garde-fou)
            if (Battery.IsEmpty && State != RobotState.Charging && State != RobotState.Idle)
            {
                BatteryDied = true;
                State = RobotState.Idle;
            }

            // LE VIDE L'EMPORTE SUR TOUT : réflexe prioritaire sur la stratégie et sur le retour
            if (cliffNow && State != RobotState.Charging && State != RobotState.Idle && State != RobotState.CliffReflex)
            {
                reflexPrev = State;
                reflexBack = 0f; reflexClear = 0;
                sawLeft = false; sawRight = false;
                State = RobotState.CliffReflex;
            }

            switch (State)
            {
                case RobotState.Cleaning: StepCleaning(p2, r, dt); break;
                case RobotState.CliffReflex: StepReflex(p2, r, dt, cliffNow); break;
                case RobotState.ReturnToDock: StepFollow(p2, dt, true); break;
                case RobotState.Charging: StepCharging(dt); break;
                case RobotState.ResumeTrip: StepFollow(p2, dt, false); break;
                case RobotState.Realign: StepRealign(r); break;
                default: Drive(0f, 0f); break;
            }

            if (SimTime >= duration) FinishTrial();
        }

        void StepCleaning(Vector2 p2, SensorReadings r, float dt)
        {
            trail.TryAdd(p2);

            // garde-fou : retour assez tôt pour toujours avoir de quoi rentrer (même si > 15 %)
            if (steps % 25 == 0)
            {
                float back = trail.DistanceToDock(trail.Last) + (p2 - trail.Position(trail.Last)).magnitude;
                guardFlag = Battery.RangeMeters <= back * 1.3f + 1.5f;
            }
            if (lowFlag || guardFlag)
            {
                BeginReturn(r.yaw);
                Drive(0f, 0f);
                return;
            }

            r.cliffEvent = pendingCliffEvent;
            r.cliffEventSide = pendingCliffSide;
            pendingCliffEvent = false;

            DriveCommand c = strategy.Decide(r);
            Drive(Mathf.Clamp(c.forward, -RobotSpecs.CruiseSpeed, RobotSpecs.CruiseSpeed),
                  Mathf.Clamp(c.turn, -RobotSpecs.MaxTurnRate, RobotSpecs.MaxTurnRate));
        }

        void StepReflex(Vector2 p2, SensorReadings r, float dt, bool cliffNow)
        {
            if (reflexPrev == RobotState.Cleaning) trail.TryAdd(p2);
            if (r.cliffLeft) sawLeft = true;
            if (r.cliffRight) sawRight = true;
            Drive(-ReflexSpeed, 0f);
            reflexBack += ReflexSpeed * dt;
            reflexClear = cliffNow ? 0 : reflexClear + 1;
            if ((reflexClear >= 3 && reflexBack >= 0.06f) || reflexBack >= 0.30f)
            {
                if (reflexPrev == RobotState.Cleaning)
                {
                    pendingCliffEvent = true;
                    pendingCliffSide = (sawLeft && sawRight) ? 0 : (sawLeft ? -1 : 1);
                }
                State = reflexPrev;
                Drive(0f, 0f);
            }
        }

        void BeginReturn(float currentYaw)
        {
            resumeNode = trail.Last;
            resumeYaw = currentYaw;
            dockReturn.Begin(trail, trail.PathToDock(resumeNode));
            State = RobotState.ReturnToDock;
            Returns++;
        }

        void StepFollow(Vector2 p2, float dt, bool toDock)
        {
            DriveCommand c;
            bool arrived = dockReturn.Step(p2, rb.rotation.eulerAngles.y, dt, RobotSpecs.CruiseSpeed, out c);
            if (arrived)
            {
                Drive(0f, 0f);
                State = toDock ? RobotState.Charging : RobotState.Realign;
                if (!toDock) Resumes++;
                return;
            }
            Drive(c.forward, c.turn);
        }

        void StepCharging(float dt)
        {
            Drive(0f, 0f);
            Battery.Charge(dt);
            if (Battery.IsFull)
            {
                Charges++;
                lowFlag = false; guardFlag = false;
                System.Collections.Generic.List<int> path = trail.PathToDock(resumeNode);
                path.Reverse();
                dockReturn.Begin(trail, path);
                State = RobotState.ResumeTrip;
            }
        }

        void StepRealign(SensorReadings r)
        {
            float err = StrategyUtil.Wrap(resumeYaw - r.yaw);
            if (Mathf.Abs(err) < 0.04f)
            {
                Drive(0f, 0f);
                State = RobotState.Cleaning;
                return;
            }
            DriveCommand c = StrategyUtil.Rotate(err);
            Drive(0f, c.turn);
        }

        void HandleFall()
        {
            Falls++;
            PlaceAt(DockPosition, 0f);
            trail.Clear(new Vector2(DockPosition.x, DockPosition.z));
            State = RobotState.Cleaning;
            lowFlag = guardFlag = false;
        }

        void FinishTrial()
        {
            TrialRunning = false;
            Drive(0f, 0f);
            if (Battery != null) Battery.LowBattery -= OnLowBattery;
            State = RobotState.Idle;
            if (TrialFinished != null) TrialFinished(this);
        }

        // ------------------------------------------------------------------ roues (Drive)
        void Drive(float forward, float turnLeft)
        {
            Vector3 f = rb.rotation * Vector3.forward;
            f.y = 0f;
            f.Normalize();
            Vector3 v = rb.linearVelocity;
            rb.linearVelocity = new Vector3(f.x * forward, v.y, f.z * forward);
            rb.angularVelocity = new Vector3(0f, -turnLeft, 0f); // Unity : +Y = sens horaire, donc gauche = négatif
        }
    }

    /// <summary>Stratégie de test : ligne droite de longueur donnée, puis arrêt (utilisée pour le test de couverture à la main).</summary>
    public sealed class ScriptedLineStrategy : ICleaningStrategy
    {
        readonly float length;
        public ScriptedLineStrategy(float lengthMeters) { length = lengthMeters; }
        public string Name { get { return "LigneDroite"; } }
        public void Reset(int seed) { }
        public DriveCommand Decide(SensorReadings s)
        {
            if (s.odometer >= length) return DriveCommand.Stop;
            return new DriveCommand(RobotSpecs.CruiseSpeed, 0f);
        }
    }
}
