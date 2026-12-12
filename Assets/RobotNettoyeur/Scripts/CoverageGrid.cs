using System.Collections.Generic;
using UnityEngine;

namespace RobotNettoyeur
{
    /// <summary>
    /// Grille de couverture : cases de 10 cm sur le sol. Une case sous la brosse devient propre.
    /// Dénominateur du pourcentage = cases de sol libres (sans meuble) connectées à la base.
    /// Une couche de saleté (texture) montre la couverture.
    /// </summary>
    public class CoverageGrid
    {
        public const float Cell = 0.10f;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public float MinX { get; private set; }
        public float MinZ { get; private set; }
        public float FloorY { get; private set; }
        public int FreeCount { get; private set; }
        public int CleanCount { get; private set; }
        public Vector3 DockPosition { get; private set; }
        public bool Valid { get; private set; }

        bool[] free;
        bool[] clean;
        Color32[] pixels;
        Texture2D texture;
        bool textureDirty;
        GameObject overlay;

        static readonly Color32 Dirt = new Color32(122, 82, 40, 190);
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        public float Coverage01 { get { return FreeCount > 0 ? (float)CleanCount / FreeCount : 0f; } }
        public float FreeAreaM2 { get { return FreeCount * Cell * Cell; } }
        public float CleanAreaM2 { get { return CleanCount * Cell * Cell; } }

        // ------------------------------------------------------------------ construction
        public void Build(Bounds area, Vector2 dockHint, float floorY, float minClearance)
        {
            FloorY = floorY;
            MinX = Mathf.Floor(area.min.x / Cell) * Cell;
            MinZ = Mathf.Floor(area.min.z / Cell) * Cell;
            Width = Mathf.Max(1, Mathf.CeilToInt((area.max.x - MinX) / Cell - 0.001f));
            Height = Mathf.Max(1, Mathf.CeilToInt((area.max.z - MinZ) / Cell - 0.001f));
            int n = Width * Height;

            bool[] raw = new bool[n];
            int mask = Physics.DefaultRaycastLayers;
            Vector3 half = new Vector3(Cell * 0.49f, 0.045f, Cell * 0.49f);
            RaycastHit hit;
            for (int iz = 0; iz < Height; iz++)
            {
                for (int ix = 0; ix < Width; ix++)
                {
                    float cx = MinX + (ix + 0.5f) * Cell;
                    float cz = MinZ + (iz + 0.5f) * Cell;
                    bool floorOk = Physics.Raycast(new Vector3(cx, floorY + 0.10f, cz), Vector3.down, out hit, 0.20f, mask, QueryTriggerInteraction.Ignore)
                                   && Mathf.Abs(hit.point.y - floorY) < 0.03f;
                    if (!floorOk) continue;
                    bool blocked = Physics.CheckBox(new Vector3(cx, floorY + 0.065f, cz), half, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
                    raw[iz * Width + ix] = !blocked;
                }
            }

            // composante connexe (8 voisins) la plus grande = la maison où vit le robot
            int[] comp = new int[n];
            int best = 0, bestSize = 0, nextId = 1;
            Queue<int> q = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                if (!raw[i] || comp[i] != 0) continue;
                int id = nextId++;
                int size = 0;
                comp[i] = id; q.Enqueue(i);
                while (q.Count > 0)
                {
                    int c = q.Dequeue(); size++;
                    int cx0 = c % Width, cz0 = c / Width;
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dz == 0) continue;
                            int nx = cx0 + dx, nz = cz0 + dz;
                            if (nx < 0 || nz < 0 || nx >= Width || nz >= Height) continue;
                            int ni = nz * Width + nx;
                            if (raw[ni] && comp[ni] == 0) { comp[ni] = id; q.Enqueue(ni); }
                        }
                }
                if (size > bestSize) { bestSize = size; best = id; }
            }

            free = new bool[n];
            FreeCount = 0;
            for (int i = 0; i < n; i++)
                if (best != 0 && comp[i] == best) { free[i] = true; FreeCount++; }

            clean = new bool[n];
            CleanCount = 0;

            ChooseDock(dockHint, minClearance);
            Valid = FreeCount > 0;
            BuildOffsets();
        }

        void ChooseDock(Vector2 hint, float minClearance)
        {
            int n = Width * Height;
            float[] d = new float[n];
            const float Big = 1e6f;
            for (int i = 0; i < n; i++) d[i] = free[i] ? Big : 0f;
            for (int iz = 0; iz < Height; iz++)
                for (int ix = 0; ix < Width; ix++)
                {
                    int i = iz * Width + ix;
                    if (free[i] && (ix == 0 || iz == 0 || ix == Width - 1 || iz == Height - 1)) d[i] = 1f;
                }
            // chanfrein 2 passes
            for (int iz = 0; iz < Height; iz++)
                for (int ix = 0; ix < Width; ix++)
                {
                    int i = iz * Width + ix; float v = d[i];
                    if (ix > 0) v = Mathf.Min(v, d[i - 1] + 1f);
                    if (iz > 0) v = Mathf.Min(v, d[i - Width] + 1f);
                    if (ix > 0 && iz > 0) v = Mathf.Min(v, d[i - Width - 1] + 1.414f);
                    if (ix < Width - 1 && iz > 0) v = Mathf.Min(v, d[i - Width + 1] + 1.414f);
                    d[i] = v;
                }
            for (int iz = Height - 1; iz >= 0; iz--)
                for (int ix = Width - 1; ix >= 0; ix--)
                {
                    int i = iz * Width + ix; float v = d[i];
                    if (ix < Width - 1) v = Mathf.Min(v, d[i + 1] + 1f);
                    if (iz < Height - 1) v = Mathf.Min(v, d[i + Width] + 1f);
                    if (ix < Width - 1 && iz < Height - 1) v = Mathf.Min(v, d[i + Width + 1] + 1.414f);
                    if (ix > 0 && iz < Height - 1) v = Mathf.Min(v, d[i + Width - 1] + 1.414f);
                    d[i] = v;
                }

            float need = minClearance / Cell;
            int bestIdx = -1; float bestScore = float.MaxValue;
            int maxIdx = -1; float maxClear = -1f;
            for (int i = 0; i < n; i++)
            {
                if (!free[i]) continue;
                if (d[i] > maxClear) { maxClear = d[i]; maxIdx = i; }
                if (d[i] < need) continue;
                float cx = MinX + (i % Width + 0.5f) * Cell;
                float cz = MinZ + (i / Width + 0.5f) * Cell;
                float score = (cx - hint.x) * (cx - hint.x) + (cz - hint.y) * (cz - hint.y);
                if (score < bestScore) { bestScore = score; bestIdx = i; }
            }
            if (bestIdx < 0) bestIdx = maxIdx;
            if (bestIdx < 0) { DockPosition = new Vector3(hint.x, FloorY, hint.y); return; }
            DockPosition = new Vector3(MinX + (bestIdx % Width + 0.5f) * Cell, FloorY, MinZ + (bestIdx / Width + 0.5f) * Cell);
        }

        // ------------------------------------------------------------------ nettoyage
        int[] offX, offZ;

        void BuildOffsets()
        {
            List<int> ox = new List<int>(), oz = new List<int>();
            int r = Mathf.CeilToInt(RobotSpecs.BrushRadius / Cell) + 1;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++) { ox.Add(dx); oz.Add(dz); }
            offX = ox.ToArray(); offZ = oz.ToArray();
        }

        /// <summary>Les cases dont le centre est sous la brosse (rayon 18 cm) deviennent propres.</summary>
        public void Mark(Vector2 p)
        {
            if (!Valid) return;
            int cx = Mathf.FloorToInt((p.x - MinX) / Cell);
            int cz = Mathf.FloorToInt((p.y - MinZ) / Cell);
            float r2 = RobotSpecs.BrushRadius * RobotSpecs.BrushRadius;
            for (int k = 0; k < offX.Length; k++)
            {
                int ix = cx + offX[k], iz = cz + offZ[k];
                if (ix < 0 || iz < 0 || ix >= Width || iz >= Height) continue;
                int i = iz * Width + ix;
                if (!free[i] || clean[i]) continue;
                float ccx = MinX + (ix + 0.5f) * Cell - p.x;
                float ccz = MinZ + (iz + 0.5f) * Cell - p.y;
                if (ccx * ccx + ccz * ccz > r2) continue;
                clean[i] = true;
                CleanCount++;
                if (pixels != null) { pixels[i] = Clear; textureDirty = true; }
            }
        }

        public void ResetClean()
        {
            if (clean == null) return;
            for (int i = 0; i < clean.Length; i++) clean[i] = false;
            CleanCount = 0;
            RebuildPixels();
        }

        // ------------------------------------------------------------------ couche de saleté
        public void CreateOverlay(Transform parent)
        {
            DestroyOverlay();
            if (!Valid) return;
            texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            pixels = new Color32[Width * Height];
            RebuildPixels();

            overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            overlay.name = "DirtLayer";
            Object.Destroy(overlay.GetComponent<Collider>());
            overlay.transform.SetParent(parent, false);
            overlay.transform.position = new Vector3(MinX + Width * Cell * 0.5f, FloorY + 0.012f, MinZ + Height * Cell * 0.5f);
            overlay.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            overlay.transform.localScale = new Vector3(Width * Cell, Height * Cell, 1f);

            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            if (sh == null) sh = Shader.Find("UI/Default");
            Material m = new Material(sh);
            m.mainTexture = texture;
            Renderer r = overlay.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void RebuildPixels()
        {
            if (pixels == null) return;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = (free[i] && !clean[i]) ? Dirt : Clear;
            textureDirty = true;
        }

        public void SetOverlayVisible(bool v) { if (overlay != null) overlay.SetActive(v); }

        public void FlushTexture()
        {
            if (texture == null || !textureDirty) return;
            texture.SetPixels32(pixels);
            texture.Apply(false);
            textureDirty = false;
        }

        public void DestroyOverlay()
        {
            if (overlay != null) Object.Destroy(overlay);
            if (texture != null) Object.Destroy(texture);
            overlay = null; texture = null; pixels = null;
        }

        public Vector3 CellCenter(int ix, int iz)
        {
            return new Vector3(MinX + (ix + 0.5f) * Cell, FloorY, MinZ + (iz + 0.5f) * Cell);
        }
    }
}
