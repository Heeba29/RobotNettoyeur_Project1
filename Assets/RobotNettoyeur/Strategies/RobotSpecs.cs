namespace RobotNettoyeur
{
    /// <summary>
    /// Caractéristiques propres au robot (son "firmware"). Ce ne sont pas des
    /// informations sur la maison : un vrai robot connaît sa taille et sa vitesse.
    /// </summary>
    public static class RobotSpecs
    {
        public const float Radius = 0.175f;       // rayon du corps (m)
        public const float Height = 0.09f;        // hauteur du corps (m)
        public const float BrushRadius = 0.18f;   // rayon nettoyé sous le robot (m)
        public const float BrushWidth = 0.36f;    // largeur nettoyée (m)
        public const float CruiseSpeed = 0.30f;   // vitesse de croisière (m/s)
        public const float MaxTurnRate = 2.5f;    // vitesse de rotation max (rad/s)
        public const float SensorRange = 0.30f;   // portée des rayons murs, mesurée depuis le bord du robot (m)
        public const float SideRayAngleDeg = 40f; // angle des rayons latéraux avant (degrés)
    }
}
