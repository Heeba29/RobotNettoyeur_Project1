using System.Collections.Generic;
using UnityEngine;

namespace RobotNettoyeur
{
    /// <summary>
    /// Mémoire de trajet du robot (odométrie uniquement, aucune connaissance de la maison).
    /// Une "miette" est posée tous les 10 cm. Deux miettes à moins de 34 cm sont reliées par un raccourci :
    /// c'est SÛR, car le robot (diamètre 35 cm) ne peut pas avoir été à moins de 35 cm (2 x rayon) de part et d'autre d'un obstacle.
    /// Le retour à la base est le plus court chemin dans ce graphe (Dijkstra depuis la base = noeud 0).
    /// </summary>
    public class TrailGraph
    {
        public const float NodeSpacing = 0.10f;
        public const float ShortcutDistance = 0.34f;
        const int MaxShortcuts = 8;
        const float HashCell = 0.30f;

        readonly List<Vector2> pos = new List<Vector2>();
        readonly List<List<int>> adj = new List<List<int>>();
        readonly Dictionary<long, List<int>> hash = new Dictionary<long, List<int>>();

        float[] dist;
        int[] prev;
        bool dirty = true;

        public int Count { get { return pos.Count; } }
        public int Last { get; private set; }
        public Vector2 Position(int i) { return pos[i]; }

        public void Clear(Vector2 start)
        {
            pos.Clear(); adj.Clear(); hash.Clear();
            dirty = true;
            AddNode(start, -1);
        }

        /// <summary>Pose une miette si le robot s'est éloigné d'au moins 10 cm de la dernière.</summary>
        public bool TryAdd(Vector2 p)
        {
            if ((p - pos[Last]).magnitude < NodeSpacing) return false;
            AddNode(p, Last);
            return true;
        }

        static long Key(int cx, int cz) { return ((long)cx << 32) ^ (long)(uint)cz; }

        void AddNode(Vector2 p, int from)
        {
            int id = pos.Count;
            pos.Add(p);
            adj.Add(new List<int>());
            if (from >= 0) Connect(id, from);

            int cx = Mathf.FloorToInt(p.x / HashCell);
            int cz = Mathf.FloorToInt(p.y / HashCell);
            int added = 0;
            float max2 = ShortcutDistance * ShortcutDistance;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    List<int> list;
                    if (!hash.TryGetValue(Key(cx + dx, cz + dz), out list)) continue;
                    for (int k = 0; k < list.Count && added < MaxShortcuts; k++)
                    {
                        int j = list[k];
                        if (j == from) continue;
                        if ((pos[j] - p).sqrMagnitude <= max2) { Connect(id, j); added++; }
                    }
                }
            }

            List<int> mine;
            if (!hash.TryGetValue(Key(cx, cz), out mine)) { mine = new List<int>(); hash[Key(cx, cz)] = mine; }
            mine.Add(id);

            Last = id;
            dirty = true;
        }

        void Connect(int a, int b)
        {
            adj[a].Add(b);
            adj[b].Add(a);
        }

        // ---------- Dijkstra depuis la base (noeud 0) ----------

        public void Plan()
        {
            int n = pos.Count;
            if (dist == null || dist.Length < n) { dist = new float[n + 256]; prev = new int[n + 256]; }
            for (int i = 0; i < n; i++) { dist[i] = float.PositiveInfinity; prev[i] = -1; }

            Heap heap = new Heap(n * 2 + 16);
            dist[0] = 0f;
            heap.Push(0f, 0);
            float d; int u;
            while (heap.Pop(out d, out u))
            {
                if (d > dist[u]) continue;
                List<int> nb = adj[u];
                for (int k = 0; k < nb.Count; k++)
                {
                    int v = nb[k];
                    float nd = d + (pos[u] - pos[v]).magnitude;
                    if (nd < dist[v]) { dist[v] = nd; prev[v] = u; heap.Push(nd, v); }
                }
            }
            dirty = false;
        }

        /// <summary>Distance (m) en suivant le graphe depuis un noeud jusqu'à la base.</summary>
        public float DistanceToDock(int node)
        {
            if (dirty) Plan();
            return dist[node];
        }

        /// <summary>Liste de noeuds : node, ..., 0 (la base).</summary>
        public List<int> PathToDock(int node)
        {
            if (dirty) Plan();
            List<int> path = new List<int>();
            int v = node;
            int guard = pos.Count + 2;
            while (v >= 0 && guard-- > 0) { path.Add(v); v = prev[v]; }
            if (path.Count == 0 || path[path.Count - 1] != 0) path.Add(0);
            return path;
        }

        // ---------- petit tas binaire ----------
        sealed class Heap
        {
            float[] keys; int[] vals; int n;
            public Heap(int cap) { keys = new float[cap]; vals = new int[cap]; }
            public void Push(float k, int v)
            {
                if (n == keys.Length) { System.Array.Resize(ref keys, n * 2); System.Array.Resize(ref vals, n * 2); }
                int i = n++;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (keys[p] <= k) break;
                    keys[i] = keys[p]; vals[i] = vals[p]; i = p;
                }
                keys[i] = k; vals[i] = v;
            }
            public bool Pop(out float k, out int v)
            {
                if (n == 0) { k = 0f; v = -1; return false; }
                k = keys[0]; v = vals[0];
                n--;
                if (n > 0)
                {
                    float lk = keys[n]; int lv = vals[n];
                    int i = 0;
                    while (true)
                    {
                        int c = 2 * i + 1;
                        if (c >= n) break;
                        if (c + 1 < n && keys[c + 1] < keys[c]) c++;
                        if (keys[c] >= lk) break;
                        keys[i] = keys[c]; vals[i] = vals[c]; i = c;
                    }
                    keys[i] = lk; vals[i] = lv;
                }
                return true;
            }
        }
    }
}
