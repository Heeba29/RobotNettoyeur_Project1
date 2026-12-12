using System;

namespace RobotNettoyeur
{
    /// <summary>
    /// Batterie : elle baisse avec la DISTANCE parcourue. Le modèle est exprimé en mètres de autonomie.
    /// Diagramme : Battery --LowBattery--> DockReturn.
    /// </summary>
    public class RobotBattery
    {
        public const float LowThresholdPercent = 15f;

        public float CapacityMeters { get; private set; }
        public float ChargePercentPerSecond = 5f;   // 15 % -> 100 % en ~17 s simulées

        float charge;
        bool lowFired;

        /// <summary>Déclenché une fois quand la charge passe sous 15 %.</summary>
        public event Action LowBattery;

        public RobotBattery(float capacityMeters)
        {
            CapacityMeters = capacityMeters;
            charge = capacityMeters;
        }

        public float Percent { get { return 100f * charge / CapacityMeters; } }
        public float RangeMeters { get { return charge; } }
        public bool IsEmpty { get { return charge <= 0.0001f; } }
        public bool IsFull { get { return charge >= CapacityMeters - 0.0001f; } }

        public void SetPercent(float percent)
        {
            charge = CapacityMeters * Math.Max(0f, Math.Min(100f, percent)) / 100f;
            lowFired = false;
        }

        public void Drain(float meters)
        {
            if (meters <= 0f) return;
            charge = Math.Max(0f, charge - meters);
            if (!lowFired && Percent <= LowThresholdPercent)
            {
                lowFired = true;
                if (LowBattery != null) LowBattery();
            }
        }

        public void Charge(float dt)
        {
            charge = Math.Min(CapacityMeters, charge + CapacityMeters * ChargePercentPerSecond / 100f * dt);
            if (Percent > LowThresholdPercent + 1f) lowFired = false;
        }
    }
}
