using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class GoldDigManager : MonoBehaviour
{
    [Header("Beliung")]
    public PickaxeHolder pickaxeHolder;
    public float swingSign = 1f;          // ganti ke -1 kalau ayunan arahnya terbalik

    [Header("6 Emas (L1-a, L1-b, L2-a, L2-b, L3-a, L3-b = TERBESAR)")]
    public Transform[] goldItems = new Transform[6];
    public GameObject[] glowObjects = new GameObject[6];

    [Header("Permintaan Bos (urutan sama dengan emas)")]
    public string[] bossRequests = new string[]
    {
        "Bos: Emas pertama ada di Lapisan 1. Cari di sekitar sini.",
        "Bos: Bagus! Masih ada satu lagi di Lapisan 1.",
        "Bos: Turun ke Lapisan 2. Cari urat emas pertama di sana.",
        "Bos: Masih di Lapisan 2, cari urat emas yang kedua.",
        "Bos: Lapisan 3! Cari emas yang ukurannya lebih besar.",
        "Bos: INI YANG TERBESAR! Gali sampai dapat, ini yang paling saya mau!"
    };

    [Header("Menggali")]
    public float digRange = 2.2f;
    public float maxHeightDiff = 3f;
    public float hintRange = 7f;
    public int hitsNormal = 3;
    public int hitsBig = 6;

    [Header("Emas terkubur")]
    public float buryDepth = 0.8f;
    public bool showMound = true;

    private Transform _player, _cam;
    private Vector3[] _pos, _orig, _scale;
    private bool[] _valid;
    private Renderer[][] _rend;
    private Light[][] _lights;
    private GameObject[] _mound;
    private int _current, _hits;
    private bool _swinging, _done;
    private string _msg = "";
    private float _msgUntil;
    private Texture2D _arrow;

    private void Start()
    {
        var pmc = FindAnyObjectByType<TambangEmas.PlayerMinerController>();
        if (pmc == null) { Debug.LogError("[Gali] PlayerMinerController tidak ditemukan"); enabled = false; return; }
        _player = pmc.transform;
        _cam = Camera.main != null ? Camera.main.transform : null;

        int n = goldItems.Length;
        _pos = new Vector3[n]; _orig = new Vector3[n]; _scale = new Vector3[n];
        _valid = new bool[n]; _rend = new Renderer[n][]; _lights = new Light[n][]; _mound = new GameObject[n];

        for (int i = 0; i < n; i++)
        {
            var g = goldItems[i];
            if (g == null) { Debug.LogWarning("[Gali] Slot emas " + i + " masih kosong"); _rend[i] = new Renderer[0]; _lights[i] = new Light[0]; continue; }
            _valid[i] = true;

            _rend[i] = g.GetComponentsInChildren<Renderer>(true);
            _lights[i] = g.GetComponentsInChildren<Light>(true);

            Bounds b = new Bounds(g.position, Vector3.zero); bool has = false;
            foreach (var r in _rend[i]) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
            _pos[i] = has ? b.center : g.position;
            _orig[i] = g.position;
            _scale[i] = g.localScale;

            if (showMound) _mound[i] = MakeMound(_pos[i]);

            foreach (var r in _rend[i]) r.enabled = false;
            foreach (var l in _lights[i]) l.enabled = false;
            if (i < glowObjects.Length && glowObjects[i] != null) glowObjects[i].SetActive(false);
            g.position = _orig[i] + Vector3.down * buryDepth;
        }

        _arrow = MakeArrow();
        SkipInvalid();
    }

    private void SkipInvalid()
    {
        while (_current < goldItems.Length && !_valid[_current]) _current++;
        if (_current >= goldItems.Length) _done = true;
    }

    private void Update()
    {
        if (_player == null || _done) return;
        var kb = Keyboard.current;
        if (kb != null && kb.fKey.wasPressedThisFrame && !_swinging) StartCoroutine(Swing());
    }

    // ---------- Ayunan ----------
    private IEnumerator Swing()
    {
        _swinging = true;
        yield return Tween(0f, -70f * swingSign, 0.30f);
        yield return Tween(-70f * swingSign, 95f * swingSign, 0.12f);
        Hit();
        yield return Tween(95f * swingSign, 0f, 0.35f);
        _swinging = false;
    }

    private IEnumerator Tween(float a, float b, float d)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / d)
        {
            if (pickaxeHolder != null) pickaxeHolder.swingAngle = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (pickaxeHolder != null) pickaxeHolder.swingAngle = b;
    }

    // ---------- Logika gali ----------
    private void Hit()
    {
        if (_done) return;
        Vector3 p = _player.position, g = _pos[_current];
        float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
        float vert = Mathf.Abs(p.y - g.y);

        if (horiz <= digRange && vert <= maxHeightDiff)
        {
            _hits++;
            int need = (_current == goldItems.Length - 1) ? hitsBig : hitsNormal;
            if (_hits >= need) Reveal(_current);
            else Say("Ada sesuatu di bawah sini... terus gali! (" + _hits + "/" + need + ")", 2f);
        }
        else if (horiz <= hintRange && vert <= maxHeightDiff)
            Say("Cuma tanah biasa, tapi sepertinya sudah dekat...", 2f);
        else
            Say("Tidak ada apa-apa di sini.", 2f);
    }

    private void Reveal(int i)
    {
        foreach (var r in _rend[i]) r.enabled = true;
        foreach (var l in _lights[i]) l.enabled = true;
        if (i < glowObjects.Length && glowObjects[i] != null) glowObjects[i].SetActive(true);
        if (_mound[i] != null) Destroy(_mound[i]);
        StartCoroutine(Rise(i));

        _current++; _hits = 0;
        if (_current >= goldItems.Length)
        {
            _done = true;
            Say("EMAS TERBESAR DITEMUKAN! Semua emas terkumpul, lapor ke Bos.", 6f);
        }
        else
        {
            SkipInvalid();
            if (!_done) Say("EMAS DITEMUKAN! (" + _current + "/" + goldItems.Length + ")", 3f);
        }
    }

    private IEnumerator Rise(int i)
    {
        var g = goldItems[i];
        Vector3 from = _orig[i] + Vector3.down * buryDepth;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
        {
            float x = t - 1f;
            float s = 1f + 2.7f * x * x * x + 1.7f * x * x;   // easeOutBack
            g.position = Vector3.LerpUnclamped(from, _orig[i], s);
            g.localScale = _scale[i] * Mathf.Clamp(0.2f + 0.8f * t, 0.2f, 1f);
            yield return null;
        }
        g.position = _orig[i];
        g.localScale = _scale[i];
    }

    private void Say(string m, float sec) { _msg = m; _msgUntil = Time.time + sec; }

    // ---------- Tampilan ----------
    private void OnGUI()
    {
        if (_player == null) return;

        var big = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true };
        var mid = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
        big.normal.textColor = new Color(1f, 0.85f, 0.2f);
        mid.normal.textColor = Color.white;

        float w = 460f, x = Screen.width - w - 20f;
        GUI.Box(new Rect(x, 20, w, 230), "");

        if (_done)
        {
            GUI.Label(new Rect(x + 12, 30, w - 24, 200), "SEMUA 6 EMAS TERKUMPUL!\nLapor ke Bos.", big);
        }
        else
        {
            int layer = _current / 2 + 1;
            GUI.Label(new Rect(x + 12, 28, w - 24, 30), "MISI BOS   Emas " + _current + "/" + goldItems.Length, big);
            string req = (_current < bossRequests.Length) ? bossRequests[_current] : "";
            GUI.Label(new Rect(x + 12, 62, w - 24, 70), req, mid);

            Vector3 p = _player.position, g = _pos[_current];
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
            float dy = g.y - p.y;
            bool sameLayer = Mathf.Abs(dy) <= maxHeightDiff;
            string hint;

            if (dy > maxHeightDiff) hint = "Emas ada LEBIH ATAS. Naik dulu ke Lapisan " + layer + ".";
            else if (dy < -maxHeightDiff) hint = "Emas ada LEBIH BAWAH. Turun pakai lift ke Lapisan " + layer + ".";
            else if (horiz <= digRange) hint = "TEPAT DI BAWAHMU! Tekan F untuk menggali.";
            else if (horiz <= hintRange * 0.5f) hint = "PANAS! Sangat dekat (" + horiz.ToString("0") + " m)";
            else if (horiz <= hintRange) hint = "Hangat (" + horiz.ToString("0") + " m)";
            else hint = "Dingin, jarak " + horiz.ToString("0") + " m";

            GUI.Label(new Rect(x + 12, 130, w - 100, 60), hint, mid);
            GUI.Label(new Rect(x + 12, 195, w - 24, 30), "Lapisan " + layer + "   |   F = gali", mid);

            if (sameLayer && _arrow != null)
            {
                Vector3 dir = g - p; dir.y = 0f;
                Vector3 fwd = (_cam != null ? _cam.forward : _player.forward); fwd.y = 0f;
                float ang = Vector3.SignedAngle(fwd, dir, Vector3.up);
                Vector2 c = new Vector2(x + w - 50, 160);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(ang, c);
                GUI.DrawTexture(new Rect(c.x - 32, c.y - 32, 64, 64), _arrow);
                GUI.matrix = m;
            }
        }

        if (Time.time < _msgUntil && _msg != "")
        {
            var ms = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            ms.normal.textColor = Color.white;
            GUI.Label(new Rect(0, Screen.height - 190, Screen.width, 50), _msg, ms);
        }
    }

    // ---------- Pembantu ----------
    private GameObject MakeMound(Vector3 center)
    {
        Vector3 p = center;
        if (Physics.Raycast(center + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            p = hit.point;

        var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var col = m.GetComponent<Collider>(); if (col != null) Destroy(col);
        m.name = "Gundukan_Tanah";
        m.transform.position = p;
        m.transform.localScale = new Vector3(0.9f, 0.22f, 0.9f);

        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        var mat = new Material(s);
        Color c = new Color(0.36f, 0.24f, 0.14f);
        mat.color = c;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
        m.GetComponent<Renderer>().material = mat;
        return m;
    }

    private Texture2D MakeArrow()
    {
        int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float fy = y / (float)(s - 1);
                float fx = Mathf.Abs(x / (float)(s - 1) - 0.5f);
                bool head = fy > 0.5f && fx < (1f - fy) * 0.9f;
                bool shaft = fy <= 0.5f && fy > 0.05f && fx < 0.12f;
                tex.SetPixel(x, y, (head || shaft) ? new Color(1f, 0.85f, 0.2f) : new Color(0, 0, 0, 0));
            }
        tex.Apply();
        return tex;
    }

    // lingkaran biru muda = jangkauan gali (terlihat di Scene view saat GoldManager dipilih)
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        foreach (var g in goldItems)
            if (g != null) Gizmos.DrawWireSphere(g.position, digRange);
    }
}