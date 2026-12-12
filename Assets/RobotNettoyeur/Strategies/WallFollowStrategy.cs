using System;

namespace RobotNettoyeur
{
    /// <summary>Suivi de mur, mur à droite : on avance jusqu'à un obstacle, puis on le longe à distance constante.</summary>
    public sealed class WallFollowStrategy : ICleaningStrategy
    {
        enum Mode { Seek, Follow, Pivot }

        // Distance lue par le rayon avant-droit (40 degrés) quand le flanc du robot est à ~3 cm du mur.
        const float TargetRight = 0.145f;

        Mode mode;
        float pivotDir = 1f;
        float lostTime;

        public string Name { get { return "WallFollow"; } }

        public void Reset(int seed)
        {
            mode = Mode.Seek;
            pivotDir = 1f;
            lostTime = 0f;
        }

        public DriveCommand Decide(SensorReadings s)
        {
            if (mode == Mode.Seek)
            {
                if (StrategyUtil.Blocked(s) || s.cliffEvent) { StartPivot(s); }
                else if (s.wallRight < 0.25f) { mode = Mode.Follow; }
                else return new DriveCommand(RobotSpecs.CruiseSpeed, 0f);
            }

            if (mode == Mode.Pivot)
            {
                if (StrategyUtil.FrontClear(s) && !s.cliffEvent) mode = Mode.Follow;
                else return new DriveCommand(0f, pivotDir * 2.0f);
            }

            // Mode.Follow
            if (s.bumper || s.cliffEvent || s.wallCenter < 0.08f || s.wallLeft < 0.10f)
            {
                StartPivot(s);
                return new DriveCommand(0f, pivotDir * 2.0f);
            }

            if (float.IsInfinity(s.wallRight))
            {
                // mur perdu (angle sortant) : arc vers la droite ; si le mur ne revient pas, on repart en ligne droite
                lostTime += s.dt;
                if (lostTime > 3.5f) { mode = Mode.Seek; lostTime = 0f; return new DriveCommand(RobotSpecs.CruiseSpeed, 0f); }
                return new DriveCommand(0.2f, -0.55f);
            }
            lostTime = 0f;

            float e = s.wallRight - TargetRight;
            float turn = StrategyUtil.Clamp(-8f * e, -1.5f, 1.5f);
            float fwd = RobotSpecs.CruiseSpeed * (1f - 0.5f * Math.Min(1f, Math.Abs(e) / 0.1f));
            return new DriveCommand(fwd, turn);
        }

        void StartPivot(SensorReadings s)
        {
            mode = Mode.Pivot;
            if (s.cliffEvent && s.cliffEventSide != 0) pivotDir = s.cliffEventSide > 0 ? 1f : -1f;
            else pivotDir = 1f; // obstacle devant : pivoter à gauche pour garder le mur à droite
        }
    }
}
