using UnityEngine;

namespace RobotNettoyeur
{
    /// <summary>
    /// Les capteurs du robot : 3 rayons courts vers l'avant (murs), 2 rayons vers le bas (vide).
    /// Le pare-chocs est géré par RobotController (collisions). Chaque capteur ne donne qu'un bool ou une distance.
    /// </summary>
    public class RobotSensors : MonoBehaviour
    {
        public float rayHeight = 0.05f;          // hauteur des rayons murs au-dessus du sol
        public float cliffAngle = 35f;           // les 2 capteurs de vide sont à +/- 35 degrés
        public float cliffForward = 0.24f;       // distance du capteur de vide au centre du robot
        public float cliffRayHeight = 0.06f;
        public float cliffRayLength = 0.25f;
        public float cliffThreshold = 0.115f;    // sol à plus de ~5 cm sous le niveau normal = vide

        public void Sample(Rigidbody rb, ref SensorReadings r)
        {
            Vector3 p = rb.position;
            Quaternion q = rb.rotation;

            // layer "Ignore Raycast" (le robot) est exclu de DefaultRaycastLayers : le robot ne se voit pas lui-même.
            Vector3 o = p + Vector3.up * rayHeight;
            Vector3 fwd = q * Vector3.forward;
            Vector3 dl = q * (Quaternion.Euler(0f, -RobotSpecs.SideRayAngleDeg, 0f) * Vector3.forward);
            Vector3 dr = q * (Quaternion.Euler(0f, RobotSpecs.SideRayAngleDeg, 0f) * Vector3.forward);
            r.wallCenter = WallRay(o, fwd);
            r.wallLeft = WallRay(o, dl);
            r.wallRight = WallRay(o, dr);

            Vector3 cl = q * (Quaternion.Euler(0f, -cliffAngle, 0f) * Vector3.forward);
            Vector3 cr = q * (Quaternion.Euler(0f, cliffAngle, 0f) * Vector3.forward);
            r.cliffLeft = Void(p + cl * cliffForward + Vector3.up * cliffRayHeight);
            r.cliffRight = Void(p + cr * cliffForward + Vector3.up * cliffRayHeight);
        }

        static float WallRay(Vector3 origin, Vector3 dir)
        {
            RaycastHit hit;
            float len = RobotSpecs.Radius + RobotSpecs.SensorRange;
            if (Physics.Raycast(origin, dir, out hit, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return Mathf.Max(0f, hit.distance - RobotSpecs.Radius);
            return float.PositiveInfinity;
        }

        bool Void(Vector3 origin)
        {
            RaycastHit hit;
            if (!Physics.Raycast(origin, Vector3.down, out hit, cliffRayLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            return hit.distance > cliffThreshold;
        }
    }
}
