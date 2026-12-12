using System;

namespace RobotNettoyeur
{
    /// <summary>Spirale d'Archimède vers l'extérieur ; à l'obstacle : rotation aléatoire, ligne droite, nouvelle spirale.</summary>
    public sealed class SpiralStrategy : ICleaningStrategy
    {
        enum Mode { Spiral, Escape, Straight }

        const float StartRadius = 0.12f;
        const float Spacing = 0.32f;      // un peu moins que la largeur de brosse : léger recouvrement
        const float SpiralSpeed = 0.25f;
        const float MaxSpiralRadius = 2.5f;
        const float StraightLength = 3.0f;

        Random rng = new Random(1);
        Mode mode;
        float radius;
        float target;
        float straightStart;

        public string Name { get { return "Spiral"; } }

        public void Reset(int seed)
        {
            rng = new Random(unchecked(seed * 104729 + 7));
            mode = Mode.Spiral;
            radius = StartRadius;
            target = 0f;
            straightStart = 0f;
        }

        public DriveCommand Decide(SensorReadings s)
        {
            bool hit = StrategyUtil.Blocked(s) || s.cliffEvent;

            if (mode == Mode.Spiral)
            {
                if (hit) { StartEscape(s); }
                else
                {
                    float w = SpiralSpeed / radius;
                    if (w > RobotSpecs.MaxTurnRate) w = RobotSpecs.MaxTurnRate;
                    radius += Spacing * w * s.dt / (2f * StrategyUtil.Pi);
                    if (radius > MaxSpiralRadius) { mode = Mode.Straight; straightStart = s.odometer; }
                    return new DriveCommand(SpiralSpeed, w);
                }
            }

            if (mode == Mode.Escape)
            {
                float err = StrategyUtil.Wrap(target - s.yaw);
                if (Math.Abs(err) < 0.04f)
                {
                    if (StrategyUtil.Blocked(s)) { StartEscape(s); err = StrategyUtil.Wrap(target - s.yaw); }
                    else { mode = Mode.Straight; straightStart = s.odometer; }
                }
                if (mode == Mode.Escape) return StrategyUtil.Rotate(err);
            }

            // Mode.Straight
            if (hit) { StartEscape(s); return StrategyUtil.Rotate(StrategyUtil.Wrap(target - s.yaw)); }
            if (s.odometer - straightStart >= StraightLength) { mode = Mode.Spiral; radius = StartRadius; }
            return new DriveCommand(RobotSpecs.CruiseSpeed, 0f);
        }

        void StartEscape(SensorReadings s)
        {
            float mag = 0.6f + (float)rng.NextDouble() * 1.8f;
            float sign;
            if (s.cliffEvent && s.cliffEventSide != 0) sign = s.cliffEventSide > 0 ? 1f : -1f;
            else if (s.wallLeft < s.wallRight - 0.02f) sign = -1f;
            else if (s.wallRight < s.wallLeft - 0.02f) sign = 1f;
            else sign = rng.Next(2) == 0 ? 1f : -1f;
            target = s.yaw + sign * mag;
            mode = Mode.Escape;
        }
    }
}
