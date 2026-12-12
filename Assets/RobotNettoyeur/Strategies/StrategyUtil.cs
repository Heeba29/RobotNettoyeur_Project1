using System;

namespace RobotNettoyeur
{
    public static class StrategyUtil
    {
        public const float Pi = 3.14159265f;

        public static float Wrap(float a)
        {
            while (a > Pi) a -= 2f * Pi;
            while (a < -Pi) a += 2f * Pi;
            return a;
        }

        public static float Clamp(float v, float lo, float hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }

        /// <summary>Obstacle juste devant (pare-chocs ou rayons très courts).</summary>
        public static bool Blocked(SensorReadings s)
        {
            return s.bumper || s.wallCenter < 0.06f || s.wallLeft < 0.085f || s.wallRight < 0.085f;
        }

        public static bool FrontClear(SensorReadings s)
        {
            return !s.bumper && s.wallCenter > 0.12f && s.wallLeft > 0.14f && s.wallRight > 0.14f;
        }

        /// <summary>Rotation sur place vers une erreur de cap (err &gt; 0 : la cible est à gauche).</summary>
        public static DriveCommand Rotate(float err)
        {
            float mag = Clamp(Math.Abs(err) * 3f, 0.5f, RobotSpecs.MaxTurnRate);
            return new DriveCommand(0f, err > 0f ? mag : -mag);
        }
    }
}
