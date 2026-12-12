using System;

namespace RobotNettoyeur
{
    /// <summary>
    /// Allers et retours en rangées (boustrophédon). Cap tenu au gyroscope ; décalage latéral mesuré à l'odomètre.
    /// Si les deux côtés sont bloqués, retombe un moment sur du rebond aléatoire puis recommence des rangées.
    /// </summary>
    public sealed class RowsStrategy : ICleaningStrategy
    {
        enum Mode { Init, Straight, TurnToLateral, Shift, TurnToReverse, Fallback, FallbackTurn }

        const float RowSpacing = 0.32f;     // un peu moins que BrushWidth (0,36) : léger recouvrement
        const float FallbackLength = 5f;

        Random rng = new Random(1);
        Mode mode;
        float rowYaw, lateralYaw, shiftStart, fallbackStart, target;
        int fails;

        public string Name { get { return "Rows"; } }

        public void Reset(int seed)
        {
            rng = new Random(unchecked(seed * 15485863 + 3));
            mode = Mode.Init;
            fails = 0;
        }

        public DriveCommand Decide(SensorReadings s)
        {
            bool hit = StrategyUtil.Blocked(s) || s.cliffEvent;

            if (mode == Mode.Init)
            {
                rowYaw = s.yaw;
                lateralYaw = s.yaw + (rng.Next(2) == 0 ? 1f : -1f) * StrategyUtil.Pi / 2f;
                mode = Mode.Straight;
            }

            switch (mode)
            {
                case Mode.Straight:
                    if (hit) { mode = Mode.TurnToLateral; return DriveCommand.Stop; }
                    return Hold(rowYaw, s, RobotSpecs.CruiseSpeed);

                case Mode.TurnToLateral:
                {
                    float err = StrategyUtil.Wrap(lateralYaw - s.yaw);
                    if (Math.Abs(err) < 0.04f) { mode = Mode.Shift; shiftStart = s.odometer; return DriveCommand.Stop; }
                    return StrategyUtil.Rotate(err);
                }

                case Mode.Shift:
                {
                    float traveled = s.odometer - shiftStart;
                    if (hit)
                    {
                        // décalage bloqué : mur, meuble ou vide. On inverse le sens latéral si on n'a pas bougé.
                        fails++;
                        if (traveled < 0.05f) lateralYaw += StrategyUtil.Pi;
                        if (fails >= 3) { BeginFallback(s); return DriveCommand.Stop; }
                        rowYaw += StrategyUtil.Pi;
                        mode = Mode.TurnToReverse;
                        return DriveCommand.Stop;
                    }
                    if (traveled >= RowSpacing)
                    {
                        fails = 0;
                        rowYaw += StrategyUtil.Pi;
                        mode = Mode.TurnToReverse;
                        return DriveCommand.Stop;
                    }
                    return Hold(lateralYaw, s, RobotSpecs.CruiseSpeed * 0.8f);
                }

                case Mode.TurnToReverse:
                {
                    float err = StrategyUtil.Wrap(rowYaw - s.yaw);
                    if (Math.Abs(err) < 0.04f) { mode = Mode.Straight; return DriveCommand.Stop; }
                    return StrategyUtil.Rotate(err);
                }

                case Mode.FallbackTurn:
                {
                    float err = StrategyUtil.Wrap(target - s.yaw);
                    if (Math.Abs(err) < 0.04f)
                    {
                        if (StrategyUtil.Blocked(s)) { PickFallbackTarget(s); return DriveCommand.Stop; }
                        mode = Mode.Fallback;
                        return DriveCommand.Stop;
                    }
                    return StrategyUtil.Rotate(err);
                }

                default: // Fallback : ligne droite aléatoire
                    if (hit) { PickFallbackTarget(s); return DriveCommand.Stop; }
                    if (s.odometer - fallbackStart >= FallbackLength)
                    {
                        rowYaw = s.yaw;
                        lateralYaw = s.yaw + (rng.Next(2) == 0 ? 1f : -1f) * StrategyUtil.Pi / 2f;
                        fails = 0;
                        mode = Mode.Straight;
                        return DriveCommand.Stop;
                    }
                    return new DriveCommand(RobotSpecs.CruiseSpeed, 0f);
            }
        }

        static DriveCommand Hold(float headingTarget, SensorReadings s, float speed)
        {
            float err = StrategyUtil.Wrap(headingTarget - s.yaw);
            return new DriveCommand(speed, StrategyUtil.Clamp(2f * err, -1f, 1f));
        }

        void BeginFallback(SensorReadings s)
        {
            fallbackStart = s.odometer;
            PickFallbackTarget(s);
        }

        void PickFallbackTarget(SensorReadings s)
        {
            float mag = 0.8f + (float)rng.NextDouble() * 1.8f;
            float sign;
            if (s.cliffEvent && s.cliffEventSide != 0) sign = s.cliffEventSide > 0 ? 1f : -1f;
            else if (s.wallLeft < s.wallRight - 0.02f) sign = -1f;
            else if (s.wallRight < s.wallLeft - 0.02f) sign = 1f;
            else sign = rng.Next(2) == 0 ? 1f : -1f;
            target = s.yaw + sign * mag;
            mode = Mode.FallbackTurn;
        }
    }
}
