using System.Collections.Generic;
using UnityEngine;

namespace RobotNettoyeur
{
    /// <summary>
    /// Suit un chemin de la TrailGraph (retour à la base ou reprise du nettoyage).
    /// Utilise uniquement la pose odométrique du robot et la mémoire de trajet, pas la géométrie de la maison.
    /// </summary>
    public class DockReturn
    {
        TrailGraph graph;
        List<int> path;
        int idx;
        float stuckTimer;
        float bestDist;

        public void Begin(TrailGraph g, List<int> nodes)
        {
            graph = g;
            path = nodes;
            idx = 0;
            stuckTimer = 0f;
            bestDist = float.PositiveInfinity;
        }

        /// <summary>Retourne true à l'arrivée sur le dernier noeud du chemin.</summary>
        public bool Step(Vector2 pos, float yawDeg, float dt, float speed, out DriveCommand cmd)
        {
            cmd = DriveCommand.Stop;
            if (path == null || path.Count == 0) return true;

            while (idx < path.Count - 1 && (graph.Position(path[idx]) - pos).magnitude < 0.12f) idx++;

            Vector2 target = graph.Position(path[idx]);
            Vector2 delta = target - pos;
            float dist = delta.magnitude;
            if (idx == path.Count - 1 && dist < 0.10f) return true;

            // anti-blocage : sans progrès pendant 3 s, on saute à la miette suivante
            if (dist < bestDist - 0.05f) { bestDist = dist; stuckTimer = 0f; }
            else
            {
                stuckTimer += dt;
                if (stuckTimer > 3f)
                {
                    if (idx < path.Count - 1) idx++;
                    stuckTimer = 0f;
                    bestDist = float.PositiveInfinity;
                }
            }

            float desiredDeg = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg; // 0 = +Z, positif vers +X (comme Unity)
            float errRight = Mathf.DeltaAngle(yawDeg, desiredDeg) * Mathf.Deg2Rad; // + : la cible est à droite
            float turnLeft = -Mathf.Clamp(3f * errRight, -RobotSpecs.MaxTurnRate, RobotSpecs.MaxTurnRate);
            float fwd;
            if (Mathf.Abs(errRight) > 0.5f)
            {
                fwd = 0f;
                if (Mathf.Abs(turnLeft) < 0.8f) turnLeft = turnLeft < 0f ? -0.8f : 0.8f;
            }
            else fwd = speed * Mathf.Cos(errRight);
            cmd = new DriveCommand(fwd, turnLeft);
            return false;
        }
    }
}
