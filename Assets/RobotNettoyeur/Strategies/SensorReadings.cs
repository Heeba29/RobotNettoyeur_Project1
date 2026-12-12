namespace RobotNettoyeur
{
    /// <summary>
    /// TOUT ce qu'une stratégie a le droit de savoir. Aucune référence à Unity,
    /// aux murs, aux meubles ou à la position réelle : seulement des capteurs.
    /// Conventions : yaw et turn sont positifs vers la GAUCHE (sens anti-horaire vu du dessus).
    /// </summary>
    public struct SensorReadings
    {
        public float dt;           // durée du pas de simulation (s)
        public float time;         // temps simulé écoulé depuis le début de l'essai (s)

        public bool bumper;        // pare-chocs : contact latéral détecté (bool)

        // 3 rayons courts vers l'avant : distance libre mesurée depuis le bord du robot (m).
        // +Infinity = rien détecté dans la portée.
        public float wallLeft;
        public float wallCenter;
        public float wallRight;

        // 2 rayons vers le bas : true = vide détecté (escalier, bord de marche)
        public bool cliffLeft;
        public bool cliffRight;

        // Le réflexe anti-chute vient de s'exécuter (le robot a reculé). side : -1 = capteur gauche, +1 = droit, 0 = les deux.
        public bool cliffEvent;
        public int cliffEventSide;

        public float odometer;     // distance parcourue (codeurs de roues), m
        public float yaw;          // cap relevé au gyroscope, radians, cumulatif, 0 au début de l'essai

        public bool Cliff { get { return cliffLeft || cliffRight; } }
    }

    /// <summary>Ordre donné aux roues : vitesse avant (m/s) et rotation (rad/s, + = gauche).</summary>
    public struct DriveCommand
    {
        public float forward;
        public float turn;

        public DriveCommand(float forward, float turn)
        {
            this.forward = forward;
            this.turn = turn;
        }

        public static DriveCommand Stop { get { return new DriveCommand(0f, 0f); } }
    }
}
