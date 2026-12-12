using UnityEngine;

namespace RobotNettoyeur
{
    /// <summary>Vue de dessus (orthographique) ou vue de suivi. Le panneau occupe la partie gauche de l'écran.</summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera cam;
        public bool topView = true;
        public Bounds view;
        public Transform target;
        public float panelFraction = 0.3f;

        void LateUpdate()
        {
            if (cam == null) return;
            cam.rect = new Rect(panelFraction, 0f, 1f - panelFraction, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f);
            cam.farClipPlane = 200f;
            cam.nearClipPlane = 0.05f;

            if (topView)
            {
                cam.orthographic = true;
                float aspect = cam.aspect > 0.01f ? cam.aspect : 1.5f;
                float size = Mathf.Max(view.size.z * 0.5f, view.size.x * 0.5f / aspect) * 1.06f;
                cam.orthographicSize = Mathf.Max(1f, size);
                cam.transform.position = new Vector3(view.center.x, 60f, view.center.z);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else if (target != null)
            {
                cam.orthographic = false;
                cam.fieldOfView = 60f;
                Vector3 back = -target.forward; back.y = 0f;
                if (back.sqrMagnitude < 0.01f) back = Vector3.back;
                back.Normalize();
                Vector3 wanted = target.position + back * 1.6f + Vector3.up * 1.4f;
                cam.transform.position = Vector3.Lerp(cam.transform.position, wanted, 0.08f);
                cam.transform.rotation = Quaternion.LookRotation(target.position + Vector3.up * 0.1f - cam.transform.position, Vector3.up);
            }
        }
    }
}
