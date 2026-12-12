using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RobotNettoyeur
{
    public enum Scenario { Loft, EmptyRoom, StairRoom }

    public class EnvironmentInfo
    {
        public GameObject root;
        public Bounds gridBounds;          // zone du sol à quadriller
        public Vector2 dockHint;           // position souhaitée de la base
        public float floorY;
        public string description;
        public readonly List<Renderer> upperLevel = new List<Renderer>(); // toit / mezzanine, masqués pour voir d'en haut
    }

    /// <summary>Construit la maison (votre FBX), une salle vide carrée (test de couverture) et une salle avec escalier (test de chute).</summary>
    public static class EnvironmentBuilder
    {
        public const string LoftResource = "Models/LoftHouse";
        public const string VacuumResource = "Models/VacuumCleaner";

        // ------------------------------------------------------------------ matériaux
        public static Shader DefaultLitShader()
        {
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null && rp.defaultMaterial.shader != null) return rp.defaultMaterial.shader;
            Shader s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Sprites/Default");
            return s;
        }

        public static Material MakeLit(Color c)
        {
            Material m = new Material(DefaultLitShader());
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        /// <summary>Remplace les matériaux roses (shader non supporté par le pipeline) par un matériau neutre.</summary>
        public static void FixMaterials(GameObject root)
        {
            Material fallback = null;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    bool bad = m == null || m.shader == null || m.shader.name.Contains("InternalError") || !m.shader.isSupported;
                    if (!bad) continue;
                    if (fallback == null) fallback = MakeLit(new Color(0.78f, 0.76f, 0.72f));
                    mats[i] = fallback; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static Bounds Union(IEnumerable<Renderer> rs)
        {
            bool first = true; Bounds b = new Bounds();
            foreach (Renderer r in rs)
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static GameObject Box(Transform parent, string name, Vector3 min, Vector3 max, Material mat, float tilePerMeter = 0f)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.position = (min + max) * 0.5f;
            g.transform.localScale = max - min;
            if (mat != null)
            {
                Material m = mat;
                if (tilePerMeter > 0f)
                {
                    m = new Material(mat);
                    m.mainTextureScale = new Vector2((max.x - min.x) * tilePerMeter, (max.z - min.z) * tilePerMeter);
                }
                g.GetComponent<Renderer>().sharedMaterial = m;
            }
            return g;
        }

        // ------------------------------------------------------------------ sol avec trou (escalier)
        /// <summary>Sol de [min,max] en XZ (dessus à y=0) avec un trou rectangulaire ; fosse et marches descendantes.</summary>
        static void FloorWithStairwell(Transform parent, Vector2 min, Vector2 max, Rect hole, Material floorMat, float tile)
        {
            const float T = 0.72f;
            Transform f = new GameObject("FloorSlabs").transform;
            f.SetParent(parent, false);
            Material fm = floorMat;
            // quatre dalles autour du trou
            float tl = tile;
            Box(f, "SlabW", new Vector3(min.x, -T, min.y), new Vector3(hole.xMin, 0f, max.y), fm, tl);
            Box(f, "SlabE", new Vector3(hole.xMax, -T, min.y), new Vector3(max.x, 0f, max.y), fm, tl);
            Box(f, "SlabS", new Vector3(hole.xMin, -T, min.y), new Vector3(hole.xMax, 0f, hole.yMin), fm, tl);
            Box(f, "SlabN", new Vector3(hole.xMin, -T, hole.yMax), new Vector3(hole.xMax, 0f, max.y), fm, tl);

            // fosse : parois, fond, marches (descendent vers +Z)
            Material concrete = MakeLit(new Color(0.45f, 0.45f, 0.47f));
            Material stepMat = MakeLit(new Color(0.55f, 0.50f, 0.42f));
            Transform pit = new GameObject("Stairwell").transform;
            pit.SetParent(parent, false);
            const float D = 1.8f, Wall = 0.05f, WallTop = -0.06f;
            Box(pit, "PitW", new Vector3(hole.xMin, -D, hole.yMin), new Vector3(hole.xMin + Wall, WallTop, hole.yMax), concrete);
            Box(pit, "PitE", new Vector3(hole.xMax - Wall, -D, hole.yMin), new Vector3(hole.xMax, WallTop, hole.yMax), concrete);
            Box(pit, "PitS", new Vector3(hole.xMin, -D, hole.yMin), new Vector3(hole.xMax, WallTop, hole.yMin + Wall), concrete);
            Box(pit, "PitN", new Vector3(hole.xMin, -D, hole.yMax - Wall), new Vector3(hole.xMax, WallTop, hole.yMax), concrete);
            Box(pit, "PitFloor", new Vector3(hole.xMin, -D - 0.1f, hole.yMin), new Vector3(hole.xMax, -D + 0.02f, hole.yMax), concrete);
            int steps = 8;
            float depth = (hole.height - 2f * Wall) / steps;
            for (int i = 0; i < steps; i++)
            {
                float z0 = hole.yMin + Wall + i * depth;
                float top = -0.18f * (i + 1);
                Box(pit, "Step" + i, new Vector3(hole.xMin + Wall, -D + 0.02f, z0), new Vector3(hole.xMax - Wall, top, z0 + depth), stepMat);
            }
        }

        // ------------------------------------------------------------------ salle vide (test de couverture)
        public static EnvironmentInfo BuildEmptyRoom(Transform parent, float sx, float sz)
        {
            EnvironmentInfo e = new EnvironmentInfo();
            e.root = new GameObject("Environment_SalleVide");
            e.root.transform.SetParent(parent, false);
            Material floor = MakeLit(new Color(0.80f, 0.78f, 0.72f));
            Material wall = MakeLit(new Color(0.90f, 0.90f, 0.92f));
            Box(e.root.transform, "Floor", new Vector3(-0.3f, -0.2f, -0.3f), new Vector3(sx + 0.3f, 0f, sz + 0.3f), floor);
            BuildWalls(e.root.transform, sx, sz, wall);
            e.gridBounds = new Bounds(new Vector3(sx * 0.5f, 0f, sz * 0.5f), new Vector3(sx, 0.1f, sz));
            e.dockHint = new Vector2(0.8f, sz * 0.5f);
            e.floorY = 0f;
            e.description = "Salle vide " + sx.ToString("0.#") + " x " + sz.ToString("0.#") + " m";
            return e;
        }

        static void BuildWalls(Transform parent, float sx, float sz, Material wall)
        {
            const float t = 0.1f, h = 0.6f;
            Box(parent, "WallW", new Vector3(-t, 0f, -t), new Vector3(0f, h, sz + t), wall);
            Box(parent, "WallE", new Vector3(sx, 0f, -t), new Vector3(sx + t, h, sz + t), wall);
            Box(parent, "WallS", new Vector3(0f, 0f, -t), new Vector3(sx, h, 0f), wall);
            Box(parent, "WallN", new Vector3(0f, 0f, sz), new Vector3(sx, h, sz + t), wall);
        }

        // ------------------------------------------------------------------ salle avec escalier (test de chute)
        public static EnvironmentInfo BuildStairRoom(Transform parent)
        {
            const float sx = 6f, sz = 5f;
            EnvironmentInfo e = new EnvironmentInfo();
            e.root = new GameObject("Environment_SalleEscalier");
            e.root.transform.SetParent(parent, false);
            Material floor = MakeLit(new Color(0.80f, 0.78f, 0.72f));
            Material wall = MakeLit(new Color(0.90f, 0.90f, 0.92f));
            FloorWithStairwell(e.root.transform, new Vector2(-0.3f, -0.3f), new Vector2(sx + 0.3f, sz + 0.3f),
                               new Rect(2.2f, 1.0f, 1.6f, 2.4f), floor, 0f);
            BuildWalls(e.root.transform, sx, sz, wall);
            e.gridBounds = new Bounds(new Vector3(sx * 0.5f, 0f, sz * 0.5f), new Vector3(sx, 0.1f, sz));
            e.dockHint = new Vector2(0.9f, 2.5f);
            e.description = "Salle 6 x 5 m avec escalier descendant (vide)";
            return e;
        }

        // ------------------------------------------------------------------ loft (votre FBX)
        public static EnvironmentInfo BuildLoft(Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>(LoftResource);
            if (prefab == null)
            {
                Debug.LogError("[RobotNettoyeur] Modèle introuvable : Assets/Resources/" + LoftResource + ".fbx");
                return null;
            }

            EnvironmentInfo e = new EnvironmentInfo();
            e.root = new GameObject("Environment_Loft");
            e.root.transform.SetParent(parent, false);
            GameObject house = Object.Instantiate(prefab, e.root.transform);
            house.name = "LoftHouse";
            house.transform.localPosition = Vector3.zero;
            house.transform.localRotation = Quaternion.identity;
            house.transform.localScale = Vector3.one;

            Renderer[] rs = house.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { Debug.LogError("[RobotNettoyeur] Le FBX ne contient aucun mesh."); Object.Destroy(e.root); return null; }

            // échelle : le FBX est en centimètres ; Unity applique normalement 0,01. Sinon on corrige.
            Bounds all = Union(rs);
            if (Mathf.Max(all.size.x, all.size.z) > 60f) house.transform.localScale = Vector3.one * 0.01f;

            // sol = plus grand renderer dont le dessus est à ~0
            Renderer floorR = null; float bestArea = 0f;
            foreach (Renderer r in rs)
            {
                Bounds b = r.bounds;
                if (b.max.y > 0.05f) continue;
                float a = b.size.x * b.size.z;
                if (a > bestArea) { bestArea = a; floorR = r; }
            }
            float floorTop = floorR != null ? floorR.bounds.max.y : Union(rs).min.y;
            house.transform.position += Vector3.up * (-floorTop);
            e.floorY = 0f;

            FixMaterials(house);

            // zone intérieure = emprise des grands murs
            List<Renderer> walls = new List<Renderer>();
            foreach (Renderer r in rs)
            {
                Bounds b = r.bounds;
                if (b.size.y > 2.0f && b.min.y < 0.3f) walls.Add(r);
            }
            Bounds area = walls.Count > 0 ? Union(walls) : Union(rs);
            e.gridBounds = new Bounds(new Vector3(area.center.x, 0f, area.center.z), new Vector3(area.size.x, 0.1f, area.size.z));
            e.dockHint = new Vector2(area.center.x, area.center.z);

            // colliders : uniquement ce qui peut gêner un robot de 9 cm de haut
            foreach (Renderer r in rs)
            {
                if (r == floorR) continue;
                Bounds b = r.bounds;
                if (b.min.y > 0.5f) { if (b.min.y > 2.2f) e.upperLevel.Add(r); continue; }   // étage, plafond
                if (b.max.y < 0.035f) continue;                                               // tapis, décalcomanies
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                MeshCollider mc = r.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            Physics.SyncTransforms();

            // sol + escalier descendant, placé dans un coin libre
            Vector2 fmin = new Vector2(area.min.x - 0.5f, area.min.z - 0.5f);
            Vector2 fmax = new Vector2(area.max.x + 0.5f, area.max.z + 0.5f);
            Rect hole;
            bool hasStair = FindStairSpot(area, out hole);
            if (hasStair)
            {
                Material fm = (floorR != null && floorR.sharedMaterial != null) ? new Material(floorR.sharedMaterial) : MakeLit(new Color(0.7f, 0.65f, 0.6f));
                if (floorR != null) floorR.enabled = false;
                FloorWithStairwell(e.root.transform, fmin, fmax, hole, fm, 0.5f);   // 1 motif de texture tous les 2 m
            }
            else
            {
                Debug.LogWarning("[RobotNettoyeur] Aucun emplacement libre pour l'escalier : sol plein.");
                GameObject fl = new GameObject("FloorCollider");
                fl.transform.SetParent(e.root.transform, false);
                BoxCollider bc = fl.AddComponent<BoxCollider>();
                bc.center = new Vector3((fmin.x + fmax.x) * 0.5f, -0.36f, (fmin.y + fmax.y) * 0.5f);
                bc.size = new Vector3(fmax.x - fmin.x, 0.72f, fmax.y - fmin.y);
            }

            e.description = "Loft " + area.size.x.ToString("0.0") + " x " + area.size.z.ToString("0.0") + " m" + (hasStair ? " avec escalier" : "");
            return e;
        }

        static bool FindStairSpot(Bounds area, out Rect hole)
        {
            const float w = 1.0f, l = 2.0f, margin = 0.4f;
            Vector2[] centers =
            {
                new Vector2(area.min.x + 1.9f, area.min.z + 1.6f),
                new Vector2(area.min.x + 1.9f, area.max.z - 1.6f),
                new Vector2(area.max.x - 1.9f, area.min.z + 1.6f),
                new Vector2(area.max.x - 1.9f, area.max.z - 1.6f),
                new Vector2(area.center.x, area.min.z + 1.6f),
                new Vector2(area.center.x, area.max.z - 1.6f),
            };
            foreach (Vector2 c in centers)
            {
                Vector3 half = new Vector3(w * 0.5f + margin, 0.5f, l * 0.5f + margin);
                bool blocked = Physics.CheckBox(new Vector3(c.x, 0.55f, c.y), half, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (!blocked) { hole = new Rect(c.x - w * 0.5f, c.y - l * 0.5f, w, l); return true; }
            }
            hole = new Rect();
            return false;
        }

        // ------------------------------------------------------------------ robot
        public static RobotController BuildRobot(Transform parent)
        {
            GameObject go = new GameObject("Robot");
            go.transform.SetParent(parent, false);
            go.layer = 2; // Ignore Raycast : les capteurs ne voient pas le robot

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 2f;
            rb.useGravity = true;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.sleepThreshold = 0f;

            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = MakeCylinder(RobotSpecs.Radius, RobotSpecs.Height, 24);
            mc.convex = true;
            PhysicsMaterial pm = new PhysicsMaterial("RobotSlide");
            pm.dynamicFriction = 0f; pm.staticFriction = 0f; pm.bounciness = 0f;
            pm.frictionCombine = PhysicsMaterialCombine.Minimum;
            pm.bounceCombine = PhysicsMaterialCombine.Minimum;
            mc.material = pm;

            go.AddComponent<RobotSensors>();
            RobotController rc = go.AddComponent<RobotController>();

            BuildVisual(go.transform);
            SetLayerRecursive(go, 2);
            return rc;
        }

        static void SetLayerRecursive(GameObject g, int layer)
        {
            g.layer = layer;
            foreach (Transform t in g.transform) SetLayerRecursive(t.gameObject, layer);
        }

        static void BuildVisual(Transform robot)
        {
            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(robot, false);
            GameObject prefab = Resources.Load<GameObject>(VacuumResource);
            if (prefab == null)
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(visual.transform, false);
                c.transform.localScale = new Vector3(RobotSpecs.Radius * 2f, RobotSpecs.Height * 0.5f, RobotSpecs.Radius * 2f);
                c.transform.localPosition = new Vector3(0f, RobotSpecs.Height * 0.5f, 0f);
                c.GetComponent<Renderer>().sharedMaterial = MakeLit(new Color(0.15f, 0.15f, 0.17f));
                return;
            }

            GameObject model = Object.Instantiate(prefab, visual.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            foreach (Collider col in model.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
            FixMaterials(model);

            // Le robot est construit à l'origine monde : on peut mesurer en coordonnées monde.
            Renderer[] rs = model.GetComponentsInChildren<Renderer>(true);

            // 1) échelle : diamètre = 35 cm
            Bounds b = Union(rs);
            float diam = Mathf.Max(b.size.x, b.size.z);
            if (diam > 0.0001f) visual.transform.localScale = Vector3.one * (RobotSpecs.Radius * 2f / diam);

            // 2) orientation : la roulette arrière ("Cylinder.002" dans le FBX) doit être derrière (-Z local)
            Renderer caster = null;
            foreach (Renderer r in rs) if (r.name == "Cylinder.002") caster = r;
            if (caster != null)
            {
                Bounds bs = Union(rs);
                Vector3 d = caster.bounds.center - bs.center; d.y = 0f;
                if (d.sqrMagnitude > 1e-8f)
                {
                    float angleOfD = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    visual.transform.localRotation = Quaternion.Euler(0f, 180f - angleOfD, 0f);
                }
            }

            // 3) centré sur le robot, posé sur le sol
            Bounds b2 = Union(rs);
            Vector3 o = robot.position;
            model.transform.position += new Vector3(o.x - b2.center.x, o.y - b2.min.y, o.z - b2.center.z);
        }

        static Mesh MakeCylinder(float r, float h, int seg)
        {
            List<Vector3> v = new List<Vector3>();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                v.Add(new Vector3(x, 0f, z));
                v.Add(new Vector3(x, h, z));
            }
            v.Add(new Vector3(0f, 0f, 0f));
            v.Add(new Vector3(0f, h, 0f));
            int cb = seg * 2, ct = seg * 2 + 1;
            List<int> t = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                int n = (i + 1) % seg;
                int b0 = i * 2, t0 = i * 2 + 1, b1 = n * 2, t1 = n * 2 + 1;
                t.Add(b0); t.Add(t0); t.Add(b1);
                t.Add(t0); t.Add(t1); t.Add(b1);
                t.Add(cb); t.Add(b0); t.Add(b1);
                t.Add(ct); t.Add(t1); t.Add(t0);
            }
            Mesh m = new Mesh();
            m.name = "RobotCylinder";
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public static GameObject BuildDockPad(Transform parent, Vector3 pos)
        {
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "DockPad";
            Object.Destroy(pad.GetComponent<Collider>());
            pad.transform.SetParent(parent, false);
            pad.transform.position = new Vector3(pos.x, pos.y + 0.008f, pos.z);
            pad.transform.localScale = new Vector3(0.5f, 0.004f, 0.5f);
            pad.GetComponent<Renderer>().sharedMaterial = MakeLit(new Color(0.1f, 0.8f, 0.3f));
            pad.layer = 2;
            return pad;
        }
    }
}
