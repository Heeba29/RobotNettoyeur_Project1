using System;

namespace RobotNettoyeur
{
    /// <summary>Ligne droite jusqu'à l'obstacle, puis rotation aléatoire (graine) et on repart.</summary>
    public sealed class RandomBounceStrategy : ICleaningStrategy
    {
        Random rng = new Random(1);
        bool turning;
        float target;

        public string Name { get { return "RandomBounce"; } }

        public void Reset(int seed)
        {
            rng = new Random(unchecked(seed * 7919 + 13));
            turning = false;
            target = 0f;
        }

        public DriveCommand Decide(SensorReadings s)
        {
            if (!turning)
            {
                if (!(StrategyUtil.Blocked(s) || s.cliffEvent))
                    return new DriveCommand(RobotSpecs.CruiseSpeed, 0f);
                StartTurn(s);
            }

            float err = StrategyUtil.Wrap(target - s.yaw);
            if (Math.Abs(err) < 0.04f)
            {
                if (StrategyUtil.Blocked(s))
                {
                    StartTurn(s);
                    err = StrategyUtil.Wrap(target - s.yaw);
                }
                else
                {
                    turning = false;
                    return new DriveCommand(RobotSpecs.CruiseSpeed, 0f);
                }
            }
            return StrategyUtil.Rotate(err);
        }

        void StartTurn(SensorReadings s)
        {
            float mag = 0.5f + (float)rng.NextDouble() * 2.0f; // 0,5 à 2,5 rad
            float sign;
            if (s.cliffEvent && s.cliffEventSide != 0)
                sign = s.cliffEventSide > 0 ? 1f : -1f;          // on s'éloigne du capteur qui a vu le vide
            else if (s.wallLeft < s.wallRight - 0.02f)
                sign = -1f;                                       // obstacle à gauche -> tourner à droite
            else if (s.wallRight < s.wallLeft - 0.02f)
                sign = 1f;
            else
                sign = rng.Next(2) == 0 ? 1f : -1f;
            target = s.yaw + sign * mag;
            turning = true;
        }
    }
}
