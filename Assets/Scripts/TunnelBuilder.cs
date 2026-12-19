using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public class TunnelBuilder : MonoBehaviour
{
    public enum ExitDir { Auto, PlusX, MinusX, PlusZ, MinusZ }

    [System.Serializable]
    public class Tunnel
    {
        public string name = "Lorong";
        public Transform[] points;           // [0]=pusat lift, [1]=emas A, [2]=emas B
        public ExitDir exit = ExitDir.Auto;  // arah pintu lift menghadap
    }

    public Tunnel[] tunnels = new Tunnel[3];

    [Header("Ukuran")]
    public float width = 2.7f;
    public float height = 2.45f;
    public float wallThickness = 0.4f;
    public float floorThickness = 1.5f;      // jangan di bawah 1 (emas terkubur 0.8)

    [Header("Dekat Lift")]
    public float liftHalfSize = 2.5f;        // jarak pusat lift ke tepi lift
    public float minLeg = 4f;                // lorong lurus minimal keluar dari lift
    public bool closeEnd = true;             // tutup ujung lorong di emas B

    [Header("Tampilan")]
    public Color wallColor = new Color(0.30f, 0.22f, 0.16f);
    public Color floorColor = new Color(0.38f, 0.27f, 0.18f);
    public Color woodColor = new Color(0.45f, 0.28f, 0.12f);
    public float supportSpacing = 4f;
    public float lanternSpacing = 8f;
    public Color lanternColor = new Color(1f, 0.7f, 0.35f);
    public float lanternIntensity = 3f;

    [ContextMenu("Buat Penanda Contoh")]
    public void MakeMarkers()
    {
        Vector3 origin = transform.position;
#if UNITY_EDITOR
        if (SceneView.lastActiveSceneView != null) origin = SceneView.lastActiveSceneView.pivot;
#endif
        var parent = new GameObject("Penanda_Lorong").transform;
        parent.SetParent(transform, false);
        tunnels = new Tunnel[3];
        string[] n = { "Masuk", "Emas_A", "Emas_B" };
        for (int i = 0; i < 3; i++)
        {
            var t = new Tunnel { name = "Lorong_Lapisan_" + (i + 1), points = new Transform[3] };
            for (int j = 0; j < 3; j++)
            {
                var m = new GameObject("L" + (i + 1) + "_" + n[j]).transform;
                m.SetParent(parent, false);
                m.position = origin + new Vector3(0f, -8f * (i + 1), 6f * j);
                t.points[j] = m;
            }
            tunnels[i] = t;
        }
#if UNITY_EDITOR
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    [ContextMenu("Hapus Lorong")]
    public void Clear()
    {
        var old = transform.Find("Lorong_Dibuat");
        if (old != null) DestroyImmediate(old.gameObject);
    }

    [ContextMenu("Bangun Lorong")]
    public void Build()
    {
        Clear();
        var root = new GameObject("Lorong_Dibuat");
        root.transform.SetParent(transform, false);

        Material wallM = MakeMat(wallColor, 0.05f);
        Material floorM = MakeMat(floorColor, 0.05f);
        Material woodM = MakeMat(woodColor, 0.1f);
        Material lampM = MakeLamp(lanternColor);

        foreach (var tn in tunnels)
        {
            if (tn == null) continue;
            var path = BuildPath(tn);
            if (path.Count < 2) { Debug.LogWarning("[Lorong] " + (tn.name) + ": titik belum lengkap"); continue; }
            BuildTunnel(root.transform, tn.name, path, wallM, floorM, woodM, lampM);
        }
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            Undo.RegisterCreatedObjectUndo(root, "Bangun Lorong");
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    // ---------- jalur lorong: keluar dari lift lalu belok siku-siku ----------
    private List<Vector3> BuildPath(Tunnel tn)
    {
        var pts = new List<Vector3>();
        if (tn.points == null || tn.points.Length < 2 || tn.points[0] == null || tn.points[1] == null) return pts;

        float y = tn.points[0].position.y;
        Vector3 lift = Flat(tn.points[0].position, y);
        Vector3 a = Flat(tn.points[1].position, y);

        Vector3 dir = ExitVector(tn.exit, a - lift);
        Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
        Vector3 start = lift + dir * liftHalfSize;
        Add(pts, start);

        float along = Vector3.Dot(a - start, dir);
        float lateral = Vector3.Dot(a - start, perp);
        bool straight = Mathf.Abs(lateral) < 0.05f;
        float leg = straight ? Mathf.Max(along, 0.5f) : Mathf.Max(along, minLeg);

        Vector3 c1 = start + dir * leg;
        Add(pts, c1);
        if (!straight) Add(pts, c1 + perp * lateral);
        Add(pts, a);

        for (int j = 2; j < tn.points.Length; j++)
        {
            if (tn.points[j] == null) continue;
            Vector3 p = Flat(tn.points[j].position, y);
            Vector3 prev = pts[pts.Count - 1];
            Vector3 d = p - prev;
            Vector3 corner = Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? new Vector3(p.x, y, prev.z) : new Vector3(prev.x, y, p.z);
            Add(pts, corner);
            Add(pts, p);
        }
        return pts;
    }

    private static void Add(List<Vector3> l, Vector3 p)
    {
        if (l.Count == 0 || Vector3.Distance(l[l.Count - 1], p) > 0.05f) l.Add(p);
    }

    private static Vector3 Flat(Vector3 v, float y) { return new Vector3(v.x, y, v.z); }

    private static Vector3 ExitVector(ExitDir e, Vector3 toward)
    {
        switch (e)
        {
            case ExitDir.PlusX: return Vector3.right;
            case ExitDir.MinusX: return Vector3.left;
            case ExitDir.PlusZ: return Vector3.forward;
            case ExitDir.MinusZ: return Vector3.back;
        }
        if (Mathf.Abs(toward.x) >= Mathf.Abs(toward.z)) return new Vector3(Mathf.Sign(toward.x), 0f, 0f);
        return new Vector3(0f, 0f, Mathf.Sign(toward.z));
    }

    // ---------- membangun satu lorong ----------
    private void BuildTunnel(Transform parentRoot, string name, List<Vector3> path,
                             Material wallM, Material floorM, Material woodM, Material lampM)
    {
        var tr = new GameObject(name).transform;
        tr.SetParent(parentRoot, false);

        float floorY = path[0].y;
        float halfW = width * 0.5f;
        float outer = width + wallThickness * 2f;
        float halfO = outer * 0.5f;
        int segs = path.Count - 1;

        var rects = new Rect[segs];
        for (int i = 0; i < segs; i++)
        {
            Vector3 a = path[i], b = path[i + 1];
            float xmin = Mathf.Min(a.x, b.x) - halfW, xmax = Mathf.Max(a.x, b.x) + halfW;
            float zmin = Mathf.Min(a.z, b.z) - halfW, zmax = Mathf.Max(a.z, b.z) + halfW;
            rects[i] = new Rect(xmin, zmin, xmax - xmin, zmax - zmin);
        }

        int lanternEvery = Mathf.Max(1, Mathf.RoundToInt(lanternSpacing / supportSpacing));
        int idx = 0;

        for (int i = 0; i < segs; i++)
        {
            Vector3 a = path[i], b = path[i + 1];
            Vector3 t = (b - a).normalized;
            Vector3 perp = new Vector3(-t.z, 0f, t.x);
            float L = Vector3.Distance(a, b);
            bool alongX = Mathf.Abs(t.x) > 0.5f;
            bool last = (i == segs - 1);

            // lantai & atap (satu kotak per segmen, ujung dekat lift tidak diperpanjang)
            float extS = (i == 0) ? 0f : halfO;
            float len = L + extS + halfO;
            Vector3 c = a + t * ((-extS + L + halfO) * 0.5f);
            Vector3 fs = alongX ? new Vector3(len, floorThickness, outer) : new Vector3(outer, floorThickness, len);
            Vector3 cs = alongX ? new Vector3(len, wallThickness, outer) : new Vector3(outer, wallThickness, len);
            Box(tr, "Lantai", new Vector3(c.x, floorY - floorThickness * 0.5f, c.z), fs, floorM, true);
            Box(tr, "Atap", new Vector3(c.x, floorY + height + wallThickness * 0.5f, c.z), cs, wallM, true);

            // dinding samping (terbuka otomatis di tikungan)
            float ext = halfW + wallThickness;
            float s0 = (i == 0) ? 0f : -ext;
            float s1 = L + ((last && !closeEnd) ? 0f : ext);
            float run = s1 - s0;
            int n = Mathf.Max(1, Mathf.CeilToInt(run / 1f));
            float cl = run / n;

            for (int k = 0; k < n; k++)
            {
                float d = s0 + (k + 0.5f) * cl;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 cc = a + t * d + perp * side * (halfW + wallThickness * 0.5f);
                    if (InsideOther(cc, rects, i)) continue;
                    Vector3 ws = alongX ? new Vector3(cl * 1.02f, height, wallThickness) : new Vector3(wallThickness, height, cl * 1.02f);
                    Box(tr, "Dinding", new Vector3(cc.x, floorY + height * 0.5f, cc.z), ws, wallM, true);
                }
            }

            // penutup ujung lorong (emas B)
            if (last && closeEnd)
            {
                Vector3 cp = b + t * (halfW + wallThickness * 0.5f);
                Vector3 ps = alongX ? new Vector3(wallThickness, height, outer) : new Vector3(outer, height, wallThickness);
                Box(tr, "Penutup", new Vector3(cp.x, floorY + height * 0.5f, cp.z), ps, wallM, true);
            }

            // tiang kayu & lentera
            for (float d = supportSpacing * 0.5f; d < L - 0.4f; d += supportSpacing, idx++)
            {
                Vector3 p = a + t * d;
                Vector3 mid = new Vector3(p.x, floorY + height * 0.5f, p.z);
                Box(tr, "Tiang_Kiri", mid + perp * (halfW - 0.12f), new Vector3(0.25f, height, 0.25f), woodM, false);
                Box(tr, "Tiang_Kanan", mid - perp * (halfW - 0.12f), new Vector3(0.25f, height, 0.25f), woodM, false);
                Vector3 bs = alongX ? new Vector3(0.25f, 0.25f, width) : new Vector3(width, 0.25f, 0.25f);
                Box(tr, "Balok_Atas", new Vector3(p.x, floorY + height - 0.125f, p.z), bs, woodM, false);

                if (idx % lanternEvery == 0)
                {
                    float side = ((idx / lanternEvery) % 2 == 0) ? -1f : 1f;
                    Vector3 lp = new Vector3(p.x, floorY + height - 0.6f, p.z) + perp * side * (halfW - 0.3f);
                    Box(tr, "Lentera", lp, new Vector3(0.2f, 0.3f, 0.2f), lampM, false);

                    var g = new GameObject("Lampu_Lorong");
                    g.transform.SetParent(tr, false);
                    g.transform.position = lp - perp * side * 0.4f;
                    var li = g.AddComponent<Light>();
                    li.type = LightType.Point;
                    li.color = lanternColor;
                    li.intensity = lanternIntensity;
                    li.range = 8f;
                }
            }
        }
    }

    private static bool InsideOther(Vector3 p, Rect[] rects, int self)
    {
        Vector2 q = new Vector2(p.x, p.z);
        for (int j = 0; j < rects.Length; j++)
            if (j != self && rects[j].Contains(q)) return true;
        return false;
    }

    private GameObject Box(Transform parent, string n, Vector3 worldCenter, Vector3 size, Material m, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n;
        go.transform.SetParent(parent, false);
        go.transform.position = worldCenter;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);
        }
        return go;
    }

    private Material MakeMat(Color c, float smooth)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        var m = new Material(s);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        return m;
    }

    private Material MakeLamp(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        var m = new Material(s);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        return m;
    }
}