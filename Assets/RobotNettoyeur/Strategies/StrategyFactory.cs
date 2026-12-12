using System;

namespace RobotNettoyeur
{
    public static class StrategyFactory
    {
        public static readonly string[] Names = { "RandomBounce", "Spiral", "WallFollow", "Rows" };

        public static ICleaningStrategy Create(string name)
        {
            switch (name)
            {
                case "RandomBounce": return new RandomBounceStrategy();
                case "Spiral": return new SpiralStrategy();
                case "WallFollow": return new WallFollowStrategy();
                case "Rows": return new RowsStrategy();
                default: throw new ArgumentException("Stratégie inconnue : " + name);
            }
        }
    }
}
