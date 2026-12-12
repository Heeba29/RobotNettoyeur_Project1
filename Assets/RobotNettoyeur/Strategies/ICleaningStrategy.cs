namespace RobotNettoyeur
{
    /// <summary>Patron "Stratégie" : une stratégie décide du mouvement suivant à partir des seuls capteurs.</summary>
    public interface ICleaningStrategy
    {
        string Name { get; }
        /// <summary>Réinitialise la stratégie ; la graine rend tous les choix aléatoires reproductibles.</summary>
        void Reset(int seed);
        DriveCommand Decide(SensorReadings sensors);
    }
}
