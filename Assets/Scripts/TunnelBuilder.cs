using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public class TunnelBuilder : MonoBehaviour
{
    [System.Serializable]
    public class Tunnel
    {
        public string name = "Lorong";
        public Transform[] points;   // titik di LANTAI lorong, urut dari lift ke emas
    }

    public Tunnel[] tunnels = new Tunnel[3];

    [Header("Ukuran")]
    public float width = 3f;
    public float height = 3f;
    public float wallThickness = 0.4f;
    public float floorThickness = 1.5f;     // harus lebih besar dari Bury Depth (0.8)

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
            if (tn == null || tn.points == null || tn.points.Length < 2 || tn.points[0] == null) continue;
            var tr = new GameObject(tn.name).transform;
            tr.SetParent(root.transform, false);
            float floorY = tn.points[0].position.y;

            for (int i = 0; i < tn.points.Length - 1; i++)
            {
                if (tn.points[i] == null || tn.points[i + 1] == null) continue;
                BuildSegment(tr, tn.points[i].position, tn.points[i + 1].position, floorY,
                             i == tn.points.Length - 2, wallM, floorM, woodM, lampM);
            }
        }
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            Undo.RegisterCreatedObjectUndo(root, "Bangun Lorong");
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private void BuildSegment(Transform parent, Vector3 a, Vector3 b, float floorY, bool capEnd,
                              Material wall, Material floor, Material wood, Material lamp)
    {
        Vector3 flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
        if (flat.sqrMagnitude < 0.01f) return;

        float len = flat.magnitude + width;
        var seg = new GameObject("Segmen").transform;
        seg.SetParent(parent, false);
        seg.position = new Vector3((a.x + b.x) * 0.5f, floorY, (a.z + b.z) * 0.5f);
        seg.rotation = Quaternion.LookRotation(flat.normalized);

        float halfW = width * 0.5f;
        float outer = width + wallThickness * 2f;

        Box(seg, "Lantai", new Vector3(0, -floorThickness * 0.5f, 0), new Vector3(outer, floorThickness, len), floor, true);
        Box(seg, "Dinding_Kiri", new Vector3(-(halfW + wallThickness * 0.5f), height * 0.5f, 0), new Vector3(wallThickness, height, len), wall, true);
        Box(seg, "Dinding_Kanan", new Vector3(halfW + wallThickness * 0.5f, height * 0.5f, 0), new Vector3(wallThickness, height, len), wall, true);
        Box(seg, "Atap", new Vector3(0, height + wallThickness * 0.5f, 0), new Vector3(outer, wallThickness, len), wall, true);
        if (capEnd)
            Box(seg, "Penutup", new Vector3(0, height * 0.5f, len * 0.5f - wallThickness * 0.5f), new Vector3(outer, height, wallThickness), wall, true);

        int lanternEvery = Mathf.Max(1, Mathf.RoundToInt(lanternSpacing / supportSpacing));
        int idx = 0;
        for (float d = supportSpacing * 0.5f; d < len - 0.5f; d += supportSpacing, idx++)
        {
            float z = -len * 0.5f + d;
            Box(seg, "Tiang_Kiri", new Vector3(-(halfW - 0.12f), height * 0.5f, z), new Vector3(0.25f, height, 0.25f), wood, false);
            Box(seg, "Tiang_Kanan", new Vector3(halfW - 0.12f, height * 0.5f, z), new Vector3(0.25f, height, 0.25f), wood, false);
            Box(seg, "Balok_Atas", new Vector3(0, height - 0.125f, z), new Vector3(width, 0.25f, 0.25f), wood, false);

            if (idx % lanternEvery == 0)
            {
                float side = (idx / lanternEvery) % 2 == 0 ? -1f : 1f;
                Vector3 lp = new Vector3(side * (halfW - 0.3f), height - 0.6f, z);
                Box(seg, "Lentera", lp, new Vector3(0.2f, 0.3f, 0.2f), lamp, false);

                var g = new GameObject("Lampu_Lorong");
                g.transform.SetParent(seg, false);
                g.transform.localPosition = lp + new Vector3(-side * 0.3f, 0f, 0f);
                var li = g.AddComponent<Light>();
                li.type = LightType.Point;
                li.color = lanternColor;
                li.intensity = lanternIntensity;
                li.range = 8f;
            }
        }
    }

    private GameObject Box(Transform parent, string n, Vector3 lp, Vector3 ls, Material m, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale = ls;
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