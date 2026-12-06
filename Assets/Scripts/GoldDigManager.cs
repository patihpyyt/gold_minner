using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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

    [Header("Emas Tersembunyi")]
    public float buryDepth = 1.5f;
    public bool showMound = false;        // selalu false, tidak ada tanah bulat petunjuk

    [Header("Nyawa / Hati Karakter (Pojok Kiri Atas)")]
    public int maxHearts = 5;
    public int currentHearts = 5;
    public int heartDamagePerHit = 1;
    public float attackCooldown = 1.2f;

    [Header("Filter Bawah Tanah (Anti Muncul di Permukaan)")]
    [Tooltip("Batas Y permukaan awal saat Start. Hewan & lubang aktif di bawah (startY - margin).")]
    public float surfaceDropMargin = 2.0f;

    [Header("Lubang Retakan Besar & Dalam")]
    [Tooltip("Opsional: isi titik lubang retakan sebelum lorong untuk Lapisan 1, 2, 3.")]
    public Transform[] crackSpots = new Transform[3];
    public float crackNoticeRange = 6.5f;
    [Tooltip("Radius masuk lubang gede & dalam: langsung mati.")]
    public float pitDeathRadius = 1.35f;
    public float pitDeathVertDiff = 1.8f;

    [Header("Hewan Bawah Tanah (Ukuran Besar, Menyebar & Muncul Beberapa Kali)")]
    [Tooltip("Opsional: prefab hewan (ular, kalajengking, dll.). Kosongkan untuk ular & kalajengking otomatis.")]
    public GameObject[] creaturePrefabs;
    [Tooltip("Perbesaran ukuran ular & kalajengking.")]
    public float creatureScaleMultiplier = 1.85f;
    [Tooltip("Jumlah hewan maksimal yang muncul per tahap emas (muncul beberapa kali, tidak menumpuk di 1 titik).")]
    public int creatureSpawnCount = 6;
    [Tooltip("Jarak sebar posisi kemunculan hewan di sekitar area sebelum lorong.")]
    public float creatureSpreadRadius = 3.8f;
    public float creatureMoveSpeed = 2.3f;
    public float creatureAttackRange = 1.75f;
    public float creatureEmergenceDuration = 0.45f;
    public float creatureActiveDuration = 4.2f;
    public float creatureSpawnInterval = 2.2f;

    private Transform _player, _cam;
    private float _surfaceStartY;
    private Vector3[] _pos, _orig, _scale;
    private bool[] _valid, _revealed;
    private int[] _itemHits;
    private Renderer[][] _rend;
    private Light[][] _lights;
    private Collider[][] _cols;
    private Coroutine[] _riseCoroutines;
    private int _current, _hits;
    private bool _swinging, _done, _dead;
    private string _msg = "";
    private float _msgUntil;
    private Texture2D _arrow;
    private Texture2D _heartFullTex;
    private Texture2D _heartEmptyTex;

    private Transform[] _resolvedSpots = new Transform[3];
    private Vector3[] _pitCenters = new Vector3[3];
    private bool[] _hasPitCenter = new bool[3];
    private bool[] _spotNotified = new bool[3];

    private readonly List<GameObject> _activeCreatures = new List<GameObject>();
    private Coroutine _spawnLoopCoroutine;
    private int _spawnedCountForStep;
    private bool _goldFoundForStep;
    private float _nextAttackTime;
    private bool _wasUnderground;

    private bool IsLiftAtSurface()
    {
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            string tName = mb.GetType().Name.ToLower();
            if (!tName.Contains("lift")) continue;

            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var field in mb.GetType().GetFields(flags))
            {
                if (field.FieldType == typeof(string))
                {
                    string val = (field.GetValue(mb) as string) ?? "";
                    if (val.ToLower().Contains("permukaan") || val.ToLower().Contains("surface"))
                        return true;
                }
            }
            foreach (var prop in mb.GetType().GetProperties(flags))
            {
                if (prop.PropertyType == typeof(string) && prop.CanRead && prop.GetIndexParameters().Length == 0)
                {
                    string val = (prop.GetValue(mb) as string) ?? "";
                    if (val.ToLower().Contains("permukaan") || val.ToLower().Contains("surface"))
                        return true;
                }
            }
        }
        return false;
    }

    private bool IsPlayerInSubterraneanArea()
    {
        if (_player == null) return false;
        if (IsLiftAtSurface()) return false;
        return _player.position.y < (_surfaceStartY - surfaceDropMargin);
    }

    private void Start()
    {
        var pmc = FindAnyObjectByType<TambangEmas.PlayerMinerController>();
        if (pmc == null) { Debug.LogError("[Gali] PlayerMinerController tidak ditemukan"); enabled = false; return; }
        _player = pmc.transform;
        _cam = Camera.main != null ? Camera.main.transform : null;
        _surfaceStartY = _player.position.y;

        maxHearts = Mathf.Max(1, maxHearts);
        currentHearts = Mathf.Clamp(currentHearts > 0 ? currentHearts : maxHearts, 0, maxHearts);

        int n = goldItems.Length;
        _pos = new Vector3[n]; _orig = new Vector3[n]; _scale = new Vector3[n];
        _valid = new bool[n]; _revealed = new bool[n]; _itemHits = new int[n];
        _rend = new Renderer[n][]; _lights = new Light[n][]; _cols = new Collider[n][];
        _riseCoroutines = new Coroutine[n];

        for (int i = 0; i < n; i++)
        {
            var g = goldItems[i];
            if (g == null) { _rend[i] = new Renderer[0]; _lights[i] = new Light[0]; _cols[i] = new Collider[0]; continue; }
            _valid[i] = true;

            _rend[i] = g.GetComponentsInChildren<Renderer>(true);
            _lights[i] = g.GetComponentsInChildren<Light>(true);
            _cols[i] = g.GetComponentsInChildren<Collider>(true);

            Bounds b = new Bounds(g.position, Vector3.zero); bool has = false;
            foreach (var r in _rend[i])
            {
                if (r == null) continue;
                Bounds rb = r.bounds;
                if (rb.size.sqrMagnitude > 0.0001f)
                {
                    if (!has) { b = rb; has = true; } else b.Encapsulate(rb);
                }
            }
            if (!has)
            {
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    Vector3 wc = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
                    Vector3 ws = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                    Bounds wb = new Bounds(wc, new Vector3(Mathf.Abs(ws.x), Mathf.Abs(ws.y), Mathf.Abs(ws.z)));
                    if (!has) { b = wb; has = true; } else b.Encapsulate(wb);
                }
            }
            _pos[i] = has ? b.center : g.position;
            _orig[i] = g.position;
            _scale[i] = g.localScale;

            // Sembunyikan total emas sebelum digali
            SetGoldVisible(i, false);
            g.position = _orig[i] + Vector3.down * buryDepth;
        }

        PrebuildUndergroundChasms();

        _arrow = MakeArrow();
        _heartFullTex = MakeHeartTexture(new Color(0.92f, 0.16f, 0.22f, 1f));
        _heartEmptyTex = MakeHeartTexture(new Color(0.25f, 0.25f, 0.28f, 0.85f));

        SkipInvalid();
    }

    private void OnDestroy()
    {
        if (_arrow != null) Destroy(_arrow);
        if (_heartFullTex != null) Destroy(_heartFullTex);
        if (_heartEmptyTex != null) Destroy(_heartEmptyTex);
    }

    private void SetGoldVisible(int index, bool visible)
    {
        if (index < 0 || index >= goldItems.Length || goldItems[index] == null) return;
        if (_rend[index] != null)
            foreach (var r in _rend[index]) if (r != null) r.enabled = visible;
        if (_lights[index] != null)
            foreach (var l in _lights[index]) if (l != null) l.enabled = visible;
        if (_cols[index] != null)
            foreach (var c in _cols[index]) if (c != null) c.enabled = visible;
        if (index < glowObjects.Length && glowObjects[index] != null)
            glowObjects[index].SetActive(visible);
    }

    private void PrebuildUndergroundChasms()
    {
        float undergroundLimitY = _surfaceStartY - surfaceDropMargin + 0.5f;

        for (int layer = 0; layer < 3; layer++)
        {
            Transform assigned = (layer < crackSpots.Length) ? crackSpots[layer] : null;
            if (assigned != null && !IsTooCloseToLift(assigned.position) && assigned.position.y < undergroundLimitY)
            {
                _resolvedSpots[layer] = assigned;
                BuildBigDeepHoleAt(assigned.position, layer);
                continue;
            }

            // Pasang otomatis di area sebelum lorong pada ketinggian emas lapisan tersebut
            int gIdx = Mathf.Clamp(layer * 2, 0, goldItems.Length - 1);
            if (goldItems[gIdx] != null && _orig[gIdx].y < undergroundLimitY)
            {
                Vector3 raw = _orig[gIdx] + new Vector3(-3.2f, 0.5f, -2.5f);
                if (IsTooCloseToLift(raw)) raw = _orig[gIdx] + new Vector3(3.2f, 0.5f, -2.5f);

                if (!IsTooCloseToLift(raw))
                {
                    Vector3 ground = raw;
                    if (Physics.Raycast(raw + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                        ground = hit.point;

                    if (!IsTooCloseToLift(ground))
                    {
                        var anchor = new GameObject("Lubang_Besar_Dalam_L" + (layer + 1));
                        anchor.transform.position = ground;
                        _resolvedSpots[layer] = anchor.transform;
                        BuildBigDeepHoleAt(ground, layer);
                    }
                }
            }
        }
    }

    private void EnsureSubterraneanSpotForCurrentLayer()
    {
        int layer = Mathf.Clamp(_current / 2, 0, 2);
        if (_resolvedSpots[layer] != null) return;
        if (!IsPlayerInSubterraneanArea() || IsTooCloseToLift(_player.position)) return;

        Vector3 fwd = _player.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        Vector3 raw = _player.position + fwd.normalized * 2.8f;

        if (IsTooCloseToLift(raw)) return;
        Vector3 ground = raw;
        if (Physics.Raycast(raw + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 7f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            ground = hit.point;

        if (IsTooCloseToLift(ground)) return;

        var anchor = new GameObject("Lubang_Besar_Dalam_L" + (layer + 1));
        anchor.transform.position = ground;
        _resolvedSpots[layer] = anchor.transform;
        BuildBigDeepHoleAt(ground, layer);
    }

    private bool IsTooCloseToLift(Vector3 pos)
    {
        var lift = GameObject.Find("Lift_System_Controller") ?? GameObject.Find("Lift_Cabin");
        if (lift == null) return false;
        float horiz = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(lift.transform.position.x, lift.transform.position.z));
        return horiz < 3.5f;
    }

    // Lubang menganga lebar & dalam (bukan balok kayu amblas)
    private void BuildBigDeepHoleAt(Vector3 groundPos, int layerIndex)
    {
        var root = new GameObject("Lubang_Menganga_L" + (layerIndex + 1));
        root.transform.position = groundPos;

        _pitCenters[layerIndex] = groundPos;
        _hasPitCenter[layerIndex] = true;

        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        var deepVoidMat = new Material(s);
        Color voidCol = new Color(0.02f, 0.015f, 0.015f);
        deepVoidMat.color = voidCol;
        if (deepVoidMat.HasProperty("_BaseColor")) deepVoidMat.SetColor("_BaseColor", voidCol);
        if (deepVoidMat.HasProperty("_Smoothness")) deepVoidMat.SetFloat("_Smoothness", 0.01f);

        var earthRimMat = new Material(s);
        Color earthCol = new Color(0.28f, 0.17f, 0.10f);
        earthRimMat.color = earthCol;
        if (earthRimMat.HasProperty("_BaseColor")) earthRimMat.SetColor("_BaseColor", earthCol);
        if (earthRimMat.HasProperty("_Smoothness")) earthRimMat.SetFloat("_Smoothness", 0.05f);

        // Lubang utama lebar & dalam (menjorok ke bawah lantai)
        var mainHole = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mCol = mainHole.GetComponent<Collider>(); if (mCol != null) Destroy(mCol);
        mainHole.transform.SetParent(root.transform, false);
        mainHole.transform.localPosition = new Vector3(0f, -0.75f, 0f);
        mainHole.transform.localScale = new Vector3(2.5f, 1.55f, 2.2f);
        mainHole.GetComponent<Renderer>().material = deepVoidMat;

        // Lubang lanjutan menyatu di sisi agar bentuknya menganga lebar tidak beraturan
        var sideHole = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var sCol = sideHole.GetComponent<Collider>(); if (sCol != null) Destroy(sCol);
        sideHole.transform.SetParent(root.transform, false);
        sideHole.transform.localPosition = new Vector3(1.15f, -0.75f, 0.35f);
        sideHole.transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
        sideHole.transform.localScale = new Vector3(1.6f, 1.55f, 1.5f);
        sideHole.GetComponent<Renderer>().material = deepVoidMat;

        // Bibir tanah retak di sekeliling lubang (tetap di permukaan lantai, bukan melayang)
        Vector3[] rimPos =
        {
            new Vector3(0f, 0.015f, 1.15f),
            new Vector3(0f, 0.015f, -1.15f),
            new Vector3(-1.30f, 0.015f, 0f),
            new Vector3(1.95f, 0.015f, 0.25f)
        };
        Vector3[] rimScale =
        {
            new Vector3(2.7f, 0.04f, 0.24f),
            new Vector3(2.7f, 0.04f, 0.24f),
            new Vector3(0.24f, 0.04f, 2.4f),
            new Vector3(0.24f, 0.04f, 1.8f)
        };
        for (int i = 0; i < rimPos.Length; i++)
        {
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var rCol = rim.GetComponent<Collider>(); if (rCol != null) Destroy(rCol);
            rim.transform.SetParent(root.transform, false);
            rim.transform.localPosition = rimPos[i];
            rim.transform.localScale = rimScale[i];
            rim.GetComponent<Renderer>().material = earthRimMat;
        }
    }

    private void SkipInvalid()
    {
        while (_current < goldItems.Length && (!_valid[_current] || _revealed[_current])) _current++;
        if (_current >= goldItems.Length)
        {
            for (int i = 0; i < goldItems.Length; i++)
            {
                if (_valid[i] && !_revealed[i]) { _current = i; return; }
            }
            _done = true;
        }
    }

    private void Update()
    {
        if (_player == null || _dead) return;

        bool isSubterranean = IsPlayerInSubterraneanArea();

        if (isSubterranean)
        {
            EnsureSubterraneanSpotForCurrentLayer();
            if (!_wasUnderground)
            {
                _wasUnderground = true;
                BeginStepCreatureSpawning();
            }
            CheckCrackSpotProximity();
            CheckPitFallInstantDeath();
        }
        else
        {
            _wasUnderground = false;
            if (_spawnLoopCoroutine != null)
            {
                StopCoroutine(_spawnLoopCoroutine);
                _spawnLoopCoroutine = null;
            }
            if (_activeCreatures.Count > 0)
                RemoveAllCreatures();
        }

        UpdateCreaturesAttackAndChase();

        if (_done) return;
        var kb = Keyboard.current;
        if (kb != null && kb.fKey.wasPressedThisFrame && !_swinging) StartCoroutine(Swing());
    }

    private void CheckCrackSpotProximity()
    {
        for (int i = 0; i < _resolvedSpots.Length; i++)
        {
            Transform spot = _resolvedSpots[i];
            if (spot == null || _spotNotified[i]) continue;
            if (Vector3.Distance(_player.position, spot.position) <= crackNoticeRange)
            {
                _spotNotified[i] = true;
                Say("LUBANG RETAKAN BESAR & DALAM! Jangan jatuh ke lubang, awas hewan tanah!", 3.2f);
            }
        }
    }

    private void CheckPitFallInstantDeath()
    {
        if (_dead) return;
        for (int i = 0; i < 3; i++)
        {
            if (!_hasPitCenter[i]) continue;
            Vector3 pit = _pitCenters[i];
            float horiz = Vector2.Distance(new Vector2(_player.position.x, _player.position.z), new Vector2(pit.x, pit.z));
            float vert = Mathf.Abs(_player.position.y - pit.y);
            if (horiz <= pitDeathRadius && vert <= pitDeathVertDiff)
            {
                currentHearts = 0;
                _dead = true;
                if (_spawnLoopCoroutine != null) StopCoroutine(_spawnLoopCoroutine);
                RemoveAllCreatures();
                Say("MASUK KE LUBANG RETAKAN DALAM! Karakter langsung mati.", 6f);
                return;
            }
        }
    }

    // ---------- Hewan Muncul Beberapa Kali & Menyebar (Tidak Menumpuk di 1 Titik) ----------
    private void BeginStepCreatureSpawning()
    {
        if (_spawnLoopCoroutine != null) StopCoroutine(_spawnLoopCoroutine);
        RemoveAllCreatures();
        _spawnedCountForStep = 0;
        _goldFoundForStep = _done;

        if (!_done && !_dead && IsPlayerInSubterraneanArea())
            _spawnLoopCoroutine = StartCoroutine(CreatureMultiSpawnRoutine());
    }

    private IEnumerator CreatureMultiSpawnRoutine()
    {
        yield return new WaitForSeconds(0.6f);

        while (!_done && !_dead && !_goldFoundForStep && _spawnedCountForStep < creatureSpawnCount)
        {
            EnsureSubterraneanSpotForCurrentLayer();
            Transform anchor = GetActiveLayerCrackSpot();
            if (IsPlayerInSubterraneanArea() && anchor != null)
            {
                int idx = _spawnedCountForStep;
                _spawnedCountForStep++;

                // Sebar posisi di sekitar area sebelum lorong (tidak menumpuk di satu titik)
                float goldenAngle = idx * 2.39996323f; // sudut emas (radian)
                float dist = Mathf.Lerp(1.6f, creatureSpreadRadius, ((idx % 3) + 1) / 3f);
                Vector3 spreadOffset = new Vector3(Mathf.Cos(goldenAngle) * dist, 0f, Mathf.Sin(goldenAngle) * dist);

                StartCoroutine(EmergeSingleCreature(anchor.position + spreadOffset, idx + 1));
            }
            yield return new WaitForSeconds(creatureSpawnInterval);
        }
    }

    private Transform GetActiveLayerCrackSpot()
    {
        int layer = Mathf.Clamp(_current / 2, 0, 2);
        if (_resolvedSpots[layer] != null) return _resolvedSpots[layer];
        for (int i = 0; i < _resolvedSpots.Length; i++)
            if (_resolvedSpots[i] != null) return _resolvedSpots[i];
        return null;
    }

    private IEnumerator EmergeSingleCreature(Vector3 spawnPos, int variantSeed)
    {
        if (_goldFoundForStep || _done || _dead || !IsPlayerInSubterraneanArea()) yield break;

        Vector3 ground = spawnPos;
        if (Physics.Raycast(spawnPos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 7f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            ground = hit.point;

        if (ground.y >= (_surfaceStartY - surfaceDropMargin + 0.5f)) yield break;

        float scaleMult = Mathf.Max(0.5f, creatureScaleMultiplier);
        Vector3 undergroundStart = ground + Vector3.down * (0.85f * scaleMult);
        Vector3 surfacePos = ground + Vector3.up * (0.08f * scaleMult);

        GameObject prefab = null;
        if (creaturePrefabs != null && creaturePrefabs.Length > 0)
            prefab = creaturePrefabs[variantSeed % creaturePrefabs.Length];

        GameObject creature = prefab != null
            ? Instantiate(prefab, undergroundStart, Quaternion.identity)
            : CreateUndergroundCreature(variantSeed);

        creature.transform.localScale = creature.transform.localScale * scaleMult;
        creature.SetActive(true);
        _activeCreatures.Add(creature);

        float elapsed = 0f;
        while (elapsed < creatureEmergenceDuration && creature != null && !_goldFoundForStep && !_dead && IsPlayerInSubterraneanArea())
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / creatureEmergenceDuration);
            creature.transform.position = Vector3.Lerp(undergroundStart, surfacePos, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        float life = 0f;
        while (life < creatureActiveDuration && creature != null && !_goldFoundForStep && !_dead && IsPlayerInSubterraneanArea())
        {
            life += Time.deltaTime;
            yield return null;
        }

        if (creature != null)
        {
            Vector3 cur = creature.transform.position;
            Vector3 dive = cur + Vector3.down * (0.85f * scaleMult);
            float dTime = 0f;
            while (dTime < 0.35f && creature != null)
            {
                dTime += Time.deltaTime;
                creature.transform.position = Vector3.Lerp(cur, dive, dTime / 0.35f);
                yield return null;
            }
        }

        _activeCreatures.Remove(creature);
        if (creature != null) Destroy(creature);
    }

    private void RemoveAllCreatures()
    {
        for (int i = _activeCreatures.Count - 1; i >= 0; i--)
            if (_activeCreatures[i] != null) Destroy(_activeCreatures[i]);
        _activeCreatures.Clear();
    }

    private void UpdateCreaturesAttackAndChase()
    {
        if (_player == null || _goldFoundForStep || _done || _dead || !IsPlayerInSubterraneanArea()) return;

        Transform anchor = GetActiveLayerCrackSpot();
        bool hitThisFrame = false;

        for (int i = _activeCreatures.Count - 1; i >= 0; i--)
        {
            GameObject c = _activeCreatures[i];
            if (c == null) { _activeCreatures.RemoveAt(i); continue; }

            if (anchor != null)
            {
                float distFromSpot = Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(anchor.position.x, anchor.position.z));
                if (distFromSpot > 9.5f)
                {
                    Destroy(c);
                    _activeCreatures.RemoveAt(i);
                    continue;
                }
            }

            Vector3 playerFlat = new Vector3(_player.position.x, c.transform.position.y, _player.position.z);
            Vector3 delta = playerFlat - c.transform.position;
            float dist = delta.magnitude;

            if (dist > 0.12f)
            {
                c.transform.position += delta.normalized * (creatureMoveSpeed * Time.deltaTime);
                c.transform.rotation = Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.z));
            }

            float yDiff = Mathf.Abs(_player.position.y - c.transform.position.y);
            if (dist <= creatureAttackRange && yDiff <= 2.2f)
                hitThisFrame = true;
        }

        if (hitThisFrame && Time.time >= _nextAttackTime)
        {
            _nextAttackTime = Time.time + attackCooldown;
            DamagePlayerHearts(heartDamagePerHit);
        }
    }

    private void DamagePlayerHearts(int amount)
    {
        if (_dead) return;
        currentHearts = Mathf.Max(0, currentHearts - amount);
        Say("Diserang hewan bawah tanah! Hati berkurang (" + currentHearts + "/" + maxHearts + ")", 2f);

        if (currentHearts <= 0)
        {
            _dead = true;
            if (_spawnLoopCoroutine != null) StopCoroutine(_spawnLoopCoroutine);
            RemoveAllCreatures();
            Say("SEMUA HATI HABIS! Karakter tumbang.", 6f);
        }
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
        if (_done || _dead) return;
        Vector3 p = _player.position;
        float effectiveRange = Mathf.Max(digRange, 2.8f);

        int target = FindDiggableGoldIndex(p, effectiveRange);
        if (target >= 0)
        {
            _itemHits[target]++;
            _hits = _itemHits[target];
            int need = (target == goldItems.Length - 1) ? hitsBig : hitsNormal;
            if (_itemHits[target] >= need)
            {
                Reveal(target);
            }
            else
            {
                // Saat digali, emas langsung mulai tampak menyembul keluar dari tanah tiap pukulan
                float partial = Mathf.Lerp(0.35f, 0.78f, Mathf.Clamp01((_itemHits[target] - 1f) / Mathf.Max(1f, need - 1f)));
                SetGoldVisible(target, true);
                StartRise(target, partial, 0.28f, false);
                Say("Emas mulai terlihat! Terus gali! (" + _itemHits[target] + "/" + need + ")", 2f);
            }
            return;
        }

        Vector3 g = _pos[_current];
        float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
        float vert = Mathf.Abs(p.y - g.y);
        if (horiz <= hintRange && vert <= maxHeightDiff)
            Say("Tanah terasa padat, sepertinya ada sesuatu di dekat sini...", 2f);
        else
            Say("Tidak ada emas di titik ini.", 2f);
    }

    private int FindDiggableGoldIndex(Vector3 p, float range)
    {
        if (_current >= 0 && _current < goldItems.Length && _valid[_current] && !_revealed[_current])
        {
            Vector3 cg = _pos[_current];
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(cg.x, cg.z)) <= range &&
                Mathf.Abs(p.y - cg.y) <= maxHeightDiff)
            {
                return _current;
            }
        }

        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < goldItems.Length; i++)
        {
            if (!_valid[i] || _revealed[i]) continue;
            Vector3 g = _pos[i];
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
            float vert = Mathf.Abs(p.y - g.y);
            if (horiz <= range && vert <= maxHeightDiff && horiz < bestDist)
            {
                best = i;
                bestDist = horiz;
            }
        }
        return best;
    }

    private void Reveal(int i)
    {
        _revealed[i] = true;
        SetGoldVisible(i, true);
        StartRise(i, 1f, 0.65f, true);

        // Emas didapat -> hewan berhenti & hilang
        _goldFoundForStep = true;
        if (_spawnLoopCoroutine != null) StopCoroutine(_spawnLoopCoroutine);
        RemoveAllCreatures();

        int revealedCount = 0;
        for (int k = 0; k < _revealed.Length; k++)
            if (_valid[k] && _revealed[k]) revealedCount++;

        _hits = 0;
        SkipInvalid();

        if (_done)
        {
            Say("EMAS TERBESAR DITEMUKAN! Semua emas terkumpul, lapor ke Bos.", 6f);
        }
        else
        {
            Say("EMAS DITEMUKAN! (" + revealedCount + "/" + goldItems.Length + ")", 3f);
            BeginStepCreatureSpawning();
        }
    }

    private void StartRise(int i, float targetProgress, float duration, bool overshoot)
    {
        if (_riseCoroutines[i] != null) StopCoroutine(_riseCoroutines[i]);
        _riseCoroutines[i] = StartCoroutine(Rise(i, targetProgress, duration, overshoot));
    }

    private IEnumerator Rise(int i, float targetProgress, float duration, bool overshoot)
    {
        var g = goldItems[i];
        Vector3 buriedPos = _orig[i] + Vector3.down * buryDepth;
        Vector3 fromPos = g.position;
        Vector3 toPos = Vector3.Lerp(buriedPos, _orig[i], targetProgress);
        Vector3 fromScale = g.localScale;
        Vector3 toScale = _scale[i] * Mathf.Lerp(0.45f, 1f, targetProgress);

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, duration))
        {
            float s;
            if (overshoot)
            {
                float x = t - 1f;
                s = 1f + 2.7f * x * x * x + 1.7f * x * x;   // easeOutBack
            }
            else
            {
                s = Mathf.SmoothStep(0f, 1f, t);
            }
            g.position = Vector3.LerpUnclamped(fromPos, toPos, s);
            g.localScale = Vector3.Lerp(fromScale, toScale, Mathf.Clamp01(t));
            yield return null;
        }
        g.position = toPos;
        g.localScale = toScale;
        _riseCoroutines[i] = null;
    }

    private void Say(string m, float sec) { _msg = m; _msgUntil = Time.time + sec; }

    // ---------- Tampilan ----------
    private void OnGUI()
    {
        if (_player == null) return;

        // Ikon Hati di Pojok Kiri Atas
        float heartSize = 28f;
        float gap = 6f;
        float panelW = maxHearts * (heartSize + gap) + 18f;
        GUI.Box(new Rect(20, 56, panelW, 42), "");
        for (int h = 0; h < maxHearts; h++)
        {
            Texture2D tex = (h < currentHearts) ? _heartFullTex : _heartEmptyTex;
            if (tex != null)
                GUI.DrawTexture(new Rect(28 + h * (heartSize + gap), 63, heartSize, heartSize), tex);
        }

        var big = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true };
        var mid = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
        big.normal.textColor = new Color(1f, 0.85f, 0.2f);
        mid.normal.textColor = Color.white;

        float w = 460f, x = Screen.width - w - 20f;
        GUI.Box(new Rect(x, 20, w, 230), "");

        if (_dead)
        {
            GUI.Label(new Rect(x + 12, 30, w - 24, 200), "KARAKTER TUMBANG!\n" + (_msg != "" ? _msg : "Semua hati habis."), big);
        }
        else if (_done)
        {
            GUI.Label(new Rect(x + 12, 30, w - 24, 200), "SEMUA 6 EMAS TERKUMPUL!\nLapor ke Bos.", big);
        }
        else
        {
            int revealedCount = 0;
            for (int k = 0; k < _revealed.Length; k++)
                if (_valid[k] && _revealed[k]) revealedCount++;

            int layer = _current / 2 + 1;
            GUI.Label(new Rect(x + 12, 28, w - 24, 30), "MISI BOS   Emas " + revealedCount + "/" + goldItems.Length, big);
            string req = (_current < bossRequests.Length) ? bossRequests[_current] : "";
            GUI.Label(new Rect(x + 12, 62, w - 24, 70), req, mid);

            Vector3 p = _player.position, g = _pos[_current];
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
            float dy = g.y - p.y;
            bool sameLayer = Mathf.Abs(dy) <= maxHeightDiff;
            float effectiveRange = Mathf.Max(digRange, 2.8f);
            bool onAnyDiggable = FindDiggableGoldIndex(p, effectiveRange) >= 0;
            string hint;

            if (onAnyDiggable) hint = "TEPAT DI BAWAHMU! Tekan F untuk menggali.";
            else if (dy > maxHeightDiff) hint = "Emas ada LEBIH ATAS. Naik dulu ke Lapisan " + layer + ".";
            else if (dy < -maxHeightDiff) hint = "Emas ada LEBIH BAWAH. Turun pakai lift ke Lapisan " + layer + ".";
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
    private GameObject CreateUndergroundCreature(int variant)
    {
        return (variant % 2 == 1) ? BuildSnakeCreature() : BuildScorpionCreature();
    }

    private Material MakeCreatureMat(Color col)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(s);
        mat.color = col;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
        return mat;
    }

    private void StripCollider(GameObject go)
    {
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    // ---------- Bentuk Ular Tanah ----------
    private GameObject BuildSnakeCreature()
    {
        var root = new GameObject("Ular_Bawah_Tanah");
        var bodyMat = MakeCreatureMat(new Color(0.24f, 0.46f, 0.16f));
        var headMat = MakeCreatureMat(new Color(0.16f, 0.34f, 0.11f));

        for (int i = 0; i < 6; i++)
        {
            var seg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            StripCollider(seg);
            seg.transform.SetParent(root.transform, false);
            float zPos = -0.45f + i * 0.17f;
            float xWave = Mathf.Sin(i * 1.1f) * 0.06f;
            float r = Mathf.Lerp(0.08f, 0.14f, i / 5f);
            seg.transform.localPosition = new Vector3(xWave, 0.11f, zPos);
            seg.transform.localScale = new Vector3(r * 2f, r * 1.6f, r * 2.2f);
            seg.GetComponent<Renderer>().material = bodyMat;
        }

        var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        StripCollider(head);
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 0.13f, 0.52f);
        head.transform.localScale = new Vector3(0.24f, 0.16f, 0.28f);
        head.GetComponent<Renderer>().material = headMat;

        return root;
    }

    // ---------- Bentuk Kalajengking Tanah ----------
    private GameObject BuildScorpionCreature()
    {
        var root = new GameObject("Kalajengking_Bawah_Tanah");
        var shellMat = MakeCreatureMat(new Color(0.14f, 0.12f, 0.15f));
        var clawMat = MakeCreatureMat(new Color(0.55f, 0.16f, 0.14f));

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        StripCollider(body);
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        body.transform.localScale = new Vector3(0.26f, 0.12f, 0.38f);
        body.GetComponent<Renderer>().material = shellMat;

        for (int side = -1; side <= 1; side += 2)
        {
            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(arm);
            arm.transform.SetParent(root.transform, false);
            arm.transform.localPosition = new Vector3(side * 0.22f, 0.12f, 0.24f);
            arm.transform.localRotation = Quaternion.Euler(0f, side * -22f, 0f);
            arm.transform.localScale = new Vector3(0.07f, 0.07f, 0.24f);
            arm.GetComponent<Renderer>().material = clawMat;

            var pincer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(pincer);
            pincer.transform.SetParent(root.transform, false);
            pincer.transform.localPosition = new Vector3(side * 0.28f, 0.12f, 0.38f);
            pincer.transform.localRotation = Quaternion.Euler(0f, side * 18f, 0f);
            pincer.transform.localScale = new Vector3(0.09f, 0.08f, 0.16f);
            pincer.GetComponent<Renderer>().material = clawMat;
        }

        var tailBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
        StripCollider(tailBase);
        tailBase.transform.SetParent(root.transform, false);
        tailBase.transform.localPosition = new Vector3(0f, 0.22f, -0.24f);
        tailBase.transform.localRotation = Quaternion.Euler(-45f, 0f, 0f);
        tailBase.transform.localScale = new Vector3(0.08f, 0.22f, 0.08f);
        tailBase.GetComponent<Renderer>().material = shellMat;

        var stinger = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        StripCollider(stinger);
        stinger.transform.SetParent(root.transform, false);
        stinger.transform.localPosition = new Vector3(0f, 0.34f, -0.32f);
        stinger.transform.localScale = new Vector3(0.07f, 0.10f, 0.07f);
        stinger.GetComponent<Renderer>().material = clawMat;

        return root;
    }

    private Texture2D MakeHeartTexture(Color fill)
    {
        int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2.6f - 1.3f;
                float ny = (y / (float)(size - 1)) * 2.6f - 1.1f;
                float a = nx * nx + ny * ny - 1f;
                float heartEq = a * a * a - nx * nx * ny * ny * ny;
                tex.SetPixel(x, y, heartEq <= 0f ? fill : new Color(0, 0, 0, 0));
            }
        }
        tex.Apply();
        return tex;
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        foreach (var g in goldItems)
            if (g != null) Gizmos.DrawWireSphere(g.position, digRange);
    }
}