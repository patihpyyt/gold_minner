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
        "Boss: \"Layer 1 (Easy): Dig & answer basic Elliptical Sentence gold quizzes!\"",
        "Boss: \"Layer 1 (Easy): Nice! Find & solve the second gold quiz in Layer 1.\"",
        "Boss: \"Layer 2 (Medium): Watch for falling rocks & answer Medium gold quizzes!\"",
        "Boss: \"Layer 2 (Medium): Dodge ceiling rockfalls & grab gold #2!\"",
        "Boss: \"Layer 3 (Hard): Dodge sulfur gas, dust & mud, and solve Hard quizzes!\"",
        "Boss: \"LARGEST GOLD (Hard)! Dodge hazards & solve the final quiz!\""
    };

    [Header("Menggali & Mengambil Emas")]
    public float digRange = 2.2f;
    public float collectRange = 2.6f;
    public float maxHeightDiff = 3f;
    public float hintRange = 7f;
    public int hitsNormal = 3;
    public int hitsBig = 6;

    [Header("Penukaran Emas di Tempat Kerja Bengkel Tambang")]
    public Transform workshopTransform;
    public Vector3 fallbackWorkshopSpot = new Vector3(-7.4f, 0.21f, 3.5f);
    public float workshopExchangeRadius = 3.2f;
    public int pointsPerNormalGold = 100;
    public int pointsPerBigGold = 300;

    [Header("Emas Tersembunyi")]
    public float buryDepth = 1.5f;
    public bool showMound = false;        // selalu false, tidak ada tanah bulat petunjuk

    [Header("Posisi Emas Acak Per Lapisan (2 per Lapisan)")]
    [Tooltip("Aktif: 2 titik emas di tiap lapisan disebar acak di gua & lorong (tidak di lorong saja).")]
    public bool randomizeGoldPerLayer = true;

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
    [Tooltip("Jumlah hewan maksimal yang muncul per lapisan (dibatasi 1-2 ekor agar tidak terlalu banyak).")]
    public int creatureSpawnCount = 2;
    [Tooltip("Jarak sebar posisi kemunculan hewan di sekitar area sebelum lorong.")]
    public float creatureSpreadRadius = 3.8f;
    public float creatureMoveSpeed = 2.2f;
    public float creatureAttackRange = 1.75f;
    public float creatureEmergenceDuration = 0.45f;
    public float creatureActiveDuration = 3.5f;
    public float creatureSpawnInterval = 5.5f;

    [Header("Serang & Bunuh Hewan Pakai Beliung")]
    public int creatureHitsToKill = 2;
    public float creatureHitRange = 3.05f;
    public int pointsPerCreatureKill = 25;

    private Transform _player, _cam;
    private TambangEmas.PlayerMinerController _pmc;
    private TambangEmas.LayerHazardsController _layerHazards;
    private float _surfaceStartY;
    private Vector3[] _pos, _orig, _scale;
    private bool[] _valid, _revealed, _collected;
    private int[] _itemHits;
    private Renderer[][] _rend;
    private Light[][] _lights;
    private Collider[][] _cols;
    private Coroutine[] _riseCoroutines;
    private int _current, _hits;
        private int _totalValidGold;
        private int _carriedGoldCount, _carriedGoldPoints;
        private int _deliveredGoldCount, _scorePoints;
        private bool _swinging, _done, _dead, _missionCompleted;

        public bool IsDead => _dead;
        public int ActiveRandomSeed { get; private set; }
        public bool IsMissionCompleted => _missionCompleted;

        public int GetPlayerPreTunnelLayerAny(out float floorY, out float tunnelStartZ) => GetPlayerPreTunnelLayer(out floorY, out tunnelStartZ);
        public void AddBonusScore(int pts) { if (pts > 0) _scorePoints += pts; }
        public void DamagePlayerFromHazard(int amount, string sourceName) => DamagePlayerHearts(amount, sourceName);
        public void SpawnBurstSparks(Vector3 origin, Color col, int count) => StartCoroutine(SpawnCombatSparksRoutine(origin, col, count, 4.0f));

        public void ExportSaveState(out int score, out int delivered, out int carried, out int carriedPts,
            out int revealedMask, out int collectedMask, out int currentIdx)
        {
            score = _scorePoints;
            delivered = _deliveredGoldCount;
            carried = _carriedGoldCount;
            carriedPts = _carriedGoldPoints;
            currentIdx = _current;
            revealedMask = 0;
            collectedMask = 0;
            for (int i = 0; i < goldItems.Length && i < 30; i++)
            {
                if (_revealed != null && i < _revealed.Length && _revealed[i]) revealedMask |= (1 << i);
                if (_collected != null && i < _collected.Length && _collected[i]) collectedMask |= (1 << i);
            }
        }

        public void ImportSaveState(int score, int delivered, int carried, int carriedPts,
            int revealedMask, int collectedMask, int currentIdx)
        {
            _scorePoints = score;
            _deliveredGoldCount = delivered;
            _carriedGoldCount = carried;
            _carriedGoldPoints = carriedPts;
            _current = Mathf.Clamp(currentIdx, 0, Mathf.Max(0, goldItems.Length - 1));

            for (int i = 0; i < goldItems.Length && i < 30; i++)
            {
                if (!_valid[i]) continue;
                bool isRev = (revealedMask & (1 << i)) != 0;
                bool isCol = (collectedMask & (1 << i)) != 0;
                _revealed[i] = isRev;
                _collected[i] = isCol;

                if (isCol)
                {
                    SetGoldVisible(i, false);
                    if (goldItems[i] != null) goldItems[i].gameObject.SetActive(false);
                }
                else if (isRev && goldItems[i] != null)
                {
                    goldItems[i].position = _orig[i];
                    goldItems[i].localScale = _scale[i];
                    SetGoldVisible(i, true);
                }
            }

            SkipInvalid();
            if (_deliveredGoldCount >= _totalValidGold && _totalValidGold > 0)
            {
                _missionCompleted = true;
            }
        }
    private string _msg = "";
    private float _msgUntil;
    private Texture2D _arrow;
    private Texture2D _heartFullTex;
    private Texture2D _heartEmptyTex;
    private TambangEmas.PickaxePickup _pickaxePickup;
    private Vector3 _workshopExchangePoint;
    private GameObject _workshopMarker;

    // State Panel Soal Pilihan Ganda saat mengambil emas
    private struct GoldQuizQuestion
    {
        public string difficulty;
        public string bossPrompt;
        public string questionText;
        public string[] options;
        public int correctIndex;
        public string explanation;
    }

    private static readonly GoldQuizQuestion[] QuizQuestions = new GoldQuizQuestion[]
    {
        new GoldQuizQuestion
        {
            difficulty = "EASY",
            bossPrompt = "Boss: \"Layer 1 Gold #1 (Easy) — Positive Elliptical Pattern ('too')\"",
            questionText = "I dig for shiny gold nuggets in this cave, and my partner ___ too.",
            options = new[] { "A. do", "B. does", "C. did", "D. is" },
            correctIndex = 1,
            explanation = "Answer: B. Simple Present ('dig'): singular 'my partner' takes 'does' -> 'my partner does too' (PPT: Type 1 Positive 'Too')."
        },
        new GoldQuizQuestion
        {
            difficulty = "EASY",
            bossPrompt = "Boss: \"Layer 1 Gold #2 (Easy) — Negative Elliptical Agreement ('either')\"",
            questionText = "Raka doesn't leave any gold dust behind, and Dina ___ either.",
            options = new[] { "A. don't", "B. doesn't", "C. didn't", "D. isn't" },
            correctIndex = 1,
            explanation = "Answer: B. Negative Present ('doesn't leave') + singular 'Dina' takes 'doesn't' before 'either' (PPT: Type 3 Negative 'Either')."
        },
        new GoldQuizQuestion
        {
            difficulty = "MEDIUM",
            bossPrompt = "Boss: \"Layer 2 Gold #1 (Medium) — Negative 'Neither' + Modal Rule\"",
            questionText = "The rookie miner couldn't lift the heavy gold crate, and ___.",
            options = new[] { "A. neither can I", "B. neither couldn't I", "C. neither could I", "D. I couldn't too" },
            correctIndex = 2,
            explanation = "Answer: C. Modal 'could' stays 'could', and 'Neither + Aux + Subject' already carries negative meaning (never add 'not' or 'too')."
        },
        new GoldQuizQuestion
        {
            difficulty = "MEDIUM",
            bossPrompt = "Boss: \"Layer 2 Gold #2 (Medium) — Watch Out for 'had' (Main Verb vs Aux)\"",
            questionText = "Our team had two bright gold bars in the cart, and the other crew ___.",
            options = new[] { "A. had too", "B. did too", "C. so did", "D. have too" },
            correctIndex = 1,
            explanation = "Answer: B. Here 'had two bright gold bars' means owned (past main verb, NOT had + V3), so use 'did' -> 'did too' (PPT: Watch out for 'had')."
        },
        new GoldQuizQuestion
        {
            difficulty = "HARD",
            bossPrompt = "Boss: \"Layer 3 Gold #1 (Hard) — Spot the CORRECT Elliptical Gold Sentence\"",
            questionText = "Which sentence about gold mining follows ALL Elliptical Sentence rules correctly?",
            options = new[]
            {
                "A. Budi had a golden lamp yesterday, and Andi had too.",
                "B. The scout can spot pure gold ore, and the foreman does too.",
                "C. She hadn't weighed the raw gold yet, and neither had I.",
                "D. They don't melt the gold nuggets here, and we don't too."
            },
            correctIndex = 2,
            explanation = "Answer: C. 'hadn't weighed' is had + V3 (auxiliary), so 'neither had I' is exact. A/B/D violate main-verb 'had', modal 'can', and negative 'too'."
        },
        new GoldQuizQuestion
        {
            difficulty = "HARD",
            bossPrompt = "Boss: \"Layer 3 FINAL LARGEST GOLD (Hard) — Correlative & Nearest-Subject Rule\"",
            questionText = "Neither the loose gold coins nor the giant gold nugget ___ been stored in the vault yet.",
            options = new[] { "A. have", "B. hasn't", "C. haven't", "D. has" },
            correctIndex = 3,
            explanation = "Answer: D. 'Neither A nor B' is already negative (never add 'not'), and the verb agrees with the nearest subject 'the giant gold nugget' (singular) -> 'has'."
        }
    };

    public static bool IsQuizPanelOpen { get; private set; }
    private bool _quizOpen;
    private int _quizGoldIndex = -1;
    private int _quizSelectedIndex = -1;
    private bool _quizAnsweredCorrect;
    private bool _quizAnsweredWrong;
    private float _quizInputCooldownUntil;
    private Texture2D _quizBackdropTex, _quizPanelTex, _quizHeaderTex, _quizCardTex;

    private Transform[] _resolvedSpots = new Transform[3];
    private Vector3[] _pitCenters = new Vector3[3];
    private bool[] _hasPitCenter = new bool[3];
    private bool[] _spotNotified = new bool[3];

    private readonly List<GameObject> _activeCreatures = new List<GameObject>();
    private readonly List<GameObject> _activeMounds = new List<GameObject>();
    private readonly int[] _layerSpawnedCount = new int[3];
    private static readonly float[] LayerFloorY = { -7.95f, -15.96f, -23.97f };
    private static readonly float[] LayerTunnelStartZ = { 19.65f, 23.65f, 27.65f };
    private Coroutine _spawnLoopCoroutine;
    private int _activePreTunnelLayer = -1;
    private int _spawnedCountForStep;
    private bool _goldFoundForStep;
    private float _nextAttackTime;
    private bool _wasUnderground;

    // Celebration & Workshop Gold Sale UI state
    private float _allGoldBannerUntil;
    private float _saleBannerUntil;
    private int _saleLastCount;
    private int _saleLastPts;
    private bool _saleWasFinalWin;
    private AudioSource _feedbackAudioSource;
    private AudioClip _allGoldChimeClip;
    private AudioClip _goldSaleChimeClip;
    private Texture2D _goldBannerTex;
    private Texture2D _goldBannerBorderTex;

    private bool IsLiftAtSurface()
    {
        foreach (var mb in FindObjectsByType<MonoBehaviour>())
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
        _pmc = pmc;
        _player = pmc.transform;
        _cam = Camera.main != null ? Camera.main.transform : null;
        _surfaceStartY = _player.position.y;

        if (pickaxeHolder == null)
            pickaxeHolder = FindAnyObjectByType<PickaxeHolder>();

        _pickaxePickup = FindAnyObjectByType<TambangEmas.PickaxePickup>();
        if (_pickaxePickup == null && pickaxeHolder != null && !pickaxeHolder.HasPickaxe)
        {
            _pickaxePickup = pickaxeHolder.gameObject.AddComponent<TambangEmas.PickaxePickup>();
            _pickaxePickup.pickaxeHolder = pickaxeHolder;
            _pickaxePickup.pickaxeVisual = pickaxeHolder.pickaxe;
        }

        ResolveWorkshopExchangePoint();

        maxHearts = Mathf.Max(1, maxHearts);
        currentHearts = Mathf.Clamp(currentHearts > 0 ? currentHearts : maxHearts, 0, maxHearts);

        int n = goldItems.Length;
        _pos = new Vector3[n]; _orig = new Vector3[n]; _scale = new Vector3[n];
        _valid = new bool[n]; _revealed = new bool[n]; _collected = new bool[n]; _itemHits = new int[n];
        _rend = new Renderer[n][]; _lights = new Light[n][]; _cols = new Collider[n][];
        _riseCoroutines = new Coroutine[n];
        _totalValidGold = 0;

        Vector3[] boundsOffsets = new Vector3[n];
        float[] clearRadii = new float[n];

        for (int i = 0; i < n; i++)
        {
            var g = goldItems[i];
            if (g == null) { _rend[i] = new Renderer[0]; _lights[i] = new Light[0]; _cols[i] = new Collider[0]; continue; }
            _valid[i] = true;
            _totalValidGold++;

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
            boundsOffsets[i] = _pos[i] - _orig[i];
            clearRadii[i] = has ? Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) + 0.40f, 0.72f, 1.35f) : 0.85f;
        }

        SimplifyExcessiveObstacles();

        if (randomizeGoldPerLayer)
        {
            RandomizeGoldPositionsAcrossLayers(boundsOffsets, clearRadii);
        }

        for (int i = 0; i < n; i++)
        {
            if (!_valid[i] || goldItems[i] == null) continue;
            // Sembunyikan total emas sebelum digali
            SetGoldVisible(i, false);
            goldItems[i].position = _orig[i] + Vector3.down * buryDepth;
        }

        _arrow = MakeArrow();
        _heartFullTex = MakeHeartTexture(new Color(0.92f, 0.16f, 0.22f, 1f));
        _heartEmptyTex = MakeHeartTexture(new Color(0.25f, 0.25f, 0.28f, 0.85f));

        SkipInvalid();

        if (bossRequests == null || bossRequests.Length == 0 || bossRequests[0].StartsWith("Bos:") || bossRequests[0].StartsWith("Boss: \"Before the first gold") || bossRequests[2].Contains("scorpions") || bossRequests[4].Contains("Magma") || bossRequests[4].Contains("toxic gas") || bossRequests[4].Contains("minecarts") || bossRequests[4].Contains("collapsing") || !bossRequests[4].Contains("sulfur gas"))
        {
            bossRequests = new string[]
            {
                "Boss: \"Layer 1 (Easy): Dig & answer basic Elliptical Sentence gold quizzes!\"",
                "Boss: \"Layer 1 (Easy): Nice! Find & solve the second gold quiz in Layer 1.\"",
                "Boss: \"Layer 2 (Medium): Watch for falling rocks & answer Medium gold quizzes!\"",
                "Boss: \"Layer 2 (Medium): Dodge ceiling rockfalls & grab gold #2!\"",
                "Boss: \"Layer 3 (Hard): Dodge sulfur gas, dust & mud, and solve Hard quizzes!\"",
                "Boss: \"LARGEST GOLD (Hard)! Dodge hazards & solve the final quiz!\""
            };
        }

        _layerHazards = GetComponent<TambangEmas.LayerHazardsController>();
        if (_layerHazards == null) _layerHazards = gameObject.AddComponent<TambangEmas.LayerHazardsController>();
        _layerHazards.Init(this, _player);

        if (!HasPickaxe())
        {
            Say("Pick up the mining tool (Pickaxe) at the Foreman Hut first!", 4.5f);
        }
    }

    private void RandomizeGoldPositionsAcrossLayers(Vector3[] boundsOffsets, float[] clearRadii)
    {
        bool useSaved = TambangEmas.TambangEmasMenuManager.UseSavedSeedOnThisLoad && PlayerPrefs.HasKey("TE_SaveGoldSeed");
        int savedSeed = useSaved ? PlayerPrefs.GetInt("TE_SaveGoldSeed", 0) : 0;
        if (savedSeed != 0)
        {
            ActiveRandomSeed = savedSeed;
        }
        else
        {
            ActiveRandomSeed = unchecked(System.Environment.TickCount * 397 ^ System.Guid.NewGuid().GetHashCode());
            if (ActiveRandomSeed == 0) ActiveRandomSeed = 1337;
        }

        var rng = new System.Random(ActiveRandomSeed);
        int mask = ~(1 << 2);

        for (int layer = 0; layer < 3; layer++)
        {
            float floorY = LayerFloorY[layer];
            float tunnelStartZ = LayerTunnelStartZ[layer];

            GameObject floorGo = GameObject.Find($"L{layer + 1}_Lantai_Gua");
            Bounds floorBounds;
            if (floorGo != null && floorGo.TryGetComponent<Collider>(out var fc))
                floorBounds = fc.bounds;
            else
                floorBounds = new Bounds(new Vector3(0f, floorY, 10.65f + layer * 2f), new Vector3(14f + layer * 3f, 4f, 18f + layer * 4f));

            float caveMinX = floorBounds.min.x + 1.35f;
            float caveMaxX = floorBounds.max.x - 1.35f;
            float caveMinZ = Mathf.Max(floorBounds.min.z + 1.35f, 3.6f);
            float caveMaxZ = Mathf.Max(caveMinZ + 2.5f, tunnelStartZ - 1.2f);

            int idxA = layer * 2;
            int idxB = layer * 2 + 1;
            Vector3? placedA = null;

            // Emas A di tiap lapisan selalu tersebar acak di area gua utama (bukan di lorong)
            if (idxA < goldItems.Length && _valid[idxA] && goldItems[idxA] != null)
            {
                if (TryFindValidGoldGroundPoint(floorY, caveMinX, caveMaxX, caveMinZ, caveMaxZ, null, clearRadii[idxA], mask, rng, out Vector3 hitA))
                {
                    PlaceGoldAtGround(idxA, hitA, floorY, boundsOffsets[idxA]);
                    placedA = hitA;
                }
            }

            // Emas B di tiap lapisan acak: bisa di area gua utama lain atau di lorong lapisan tersebut (minimal 5m dari Emas A)
            if (idxB < goldItems.Length && _valid[idxB] && goldItems[idxB] != null)
            {
                bool allowTunnel = rng.NextDouble() < 0.45;
                bool placed = false;

                if (allowTunnel)
                {
                    float tunMinZ = tunnelStartZ + 2.6f;
                    float tunMaxZ = tunnelStartZ + 15.0f;
                    placed = TryFindValidGoldGroundPoint(floorY, -0.45f, 0.45f, tunMinZ, tunMaxZ, placedA, clearRadii[idxB], mask, rng, out Vector3 hitTunnel);
                    if (placed) PlaceGoldAtGround(idxB, hitTunnel, floorY, boundsOffsets[idxB]);
                }

                if (!placed)
                {
                    if (TryFindValidGoldGroundPoint(floorY, caveMinX, caveMaxX, caveMinZ, caveMaxZ, placedA, clearRadii[idxB], mask, rng, out Vector3 hitCaveB) ||
                        TryFindValidGoldGroundPoint(floorY, caveMinX, caveMaxX, caveMinZ, caveMaxZ, null, clearRadii[idxB], mask, rng, out hitCaveB))
                    {
                        PlaceGoldAtGround(idxB, hitCaveB, floorY, boundsOffsets[idxB]);
                    }
                }
            }
        }
        Physics.SyncTransforms();
    }

    private void PlaceGoldAtGround(int idx, Vector3 groundPos, float layerFloorY, Vector3 boundsOffset)
    {
        Transform g = goldItems[idx];
        Vector3 oldCenter = _pos[idx];
        float centerAboveFloor = Mathf.Clamp(oldCenter.y - layerFloorY, 0.14f, 0.72f);
        Vector3 newCenter = new Vector3(groundPos.x, groundPos.y + centerAboveFloor, groundPos.z);
        Vector3 newOrig = newCenter - boundsOffset;
        Vector3 delta = newCenter - oldCenter;

        g.position = newOrig;
        _orig[idx] = newOrig;
        _pos[idx] = newCenter;

        if (glowObjects != null && idx < glowObjects.Length && glowObjects[idx] != null && !glowObjects[idx].transform.IsChildOf(g))
        {
            glowObjects[idx].transform.position += delta;
        }
    }

    private void SimplifyExcessiveObstacles()
    {
        string[] redundantObstacles =
        {
            "L1_Batu_Reruntuhan_2",
            "L1_Batu_Reruntuhan_2_ZonaBahaya",
            "L1_Penyangga_Kayu_2",
            "L1_Penyangga_Kayu_3",
            "L2_Batu_Penghalang_Besar_2",
            "L2_Batu_Penghalang_Besar_2_ZonaBahaya",
            "L2_Stalagmit_2",
            "L2_Stalagmit_3",
            "L2_Penyangga_Kayu_2",
            "L2_Penyangga_Kayu_3",
            "L3_Kristal_Gua_5",
            "L3_Kristal_Gua_5_Light",
            "L3_Kristal_Gua_6",
            "L3_Kristal_Gua_6_Light"
        };

        for (int i = 0; i < redundantObstacles.Length; i++)
        {
            GameObject go = GameObject.Find(redundantObstacles[i]);
            if (go != null && go.activeSelf)
            {
                go.SetActive(false);
            }
        }
    }

    private bool TryFindValidGoldGroundPoint(float floorY, float minX, float maxX, float minZ, float maxZ,
        Vector3? avoidPos, float clearRadius, int mask, System.Random rng, out Vector3 groundPos)
    {
        groundPos = Vector3.zero;
        if (maxX <= minX || maxZ <= minZ) return false;

        for (int attempt = 0; attempt < 96; attempt++)
        {
            float rx = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
            float rz = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());

            // Hindari area poros lift / pintu lift
            if (Mathf.Abs(rx) <= 3.6f && Mathf.Abs(rz) <= 4.2f) continue;

            if (avoidPos.HasValue)
            {
                float dOther = Vector2.Distance(new Vector2(rx, rz), new Vector2(avoidPos.Value.x, avoidPos.Value.z));
                if (dOther < 5.0f) continue;
            }

            if (!Physics.Raycast(new Vector3(rx, floorY + 2.4f, rz), Vector3.down, out RaycastHit hit, 4.6f, mask, QueryTriggerInteraction.Ignore))
                continue;

            if (Mathf.Abs(hit.point.y - floorY) > 0.35f || Vector3.Angle(hit.normal, Vector3.up) > 22f)
                continue;

            if (IsGoldOwnCollider(hit.collider)) continue;

            // Pastikan bukan di bibir jurang Zona_Retakan (uji 4 titik sekeliling harus rata di lantai gua)
            bool flatSurrounding = true;
            float probe = 0.85f;
            Vector2[] ring =
            {
                new Vector2(probe, 0f), new Vector2(-probe, 0f),
                new Vector2(0f, probe), new Vector2(0f, -probe)
            };
            for (int r = 0; r < ring.Length; r++)
            {
                Vector3 origin = new Vector3(hit.point.x + ring[r].x, hit.point.y + 1.8f, hit.point.z + ring[r].y);
                if (!Physics.Raycast(origin, Vector3.down, out RaycastHit rimHit, 3.2f, mask, QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(rimHit.point.y - hit.point.y) > 0.28f)
                {
                    flatSurrounding = false;
                    break;
                }
            }
            if (!flatSurrounding) continue;

            // Pastikan tidak bertumpuk dengan batu penghalang, penyangga kayu, gerobak, atau dinding
            Vector3 sphereCenter = hit.point + Vector3.up * (clearRadius + 0.16f);
            Collider[] overlaps = Physics.OverlapSphere(sphereCenter, clearRadius, mask, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int o = 0; o < overlaps.Length; o++)
            {
                Collider oc = overlaps[o];
                if (oc == null || IsGoldOwnCollider(oc)) continue;
                if (oc.gameObject.name.Contains("Lantai_Gua")) continue;
                blocked = true;
                break;
            }
            if (blocked) continue;

            // Pastikan ruang kepala cukup untuk berjalan & mengayunkan beliung
            if (Physics.Raycast(hit.point + Vector3.up * 0.25f, Vector3.up, out RaycastHit ceilHit, 2.0f, mask, QueryTriggerInteraction.Ignore))
            {
                if (!IsGoldOwnCollider(ceilHit.collider)) continue;
            }

            groundPos = hit.point;
            return true;
        }
        return false;
    }

    private bool IsGoldOwnCollider(Collider col)
    {
        if (col == null || goldItems == null) return false;
        for (int i = 0; i < goldItems.Length; i++)
        {
            if (goldItems[i] != null && col.transform.IsChildOf(goldItems[i])) return true;
        }
        return false;
    }

    public int CarriedGoldCount => _carriedGoldCount;
    public int DeliveredGoldCount => _deliveredGoldCount;
    public int TotalValidGold => _totalValidGold;
    public int ScorePoints => _scorePoints;
    public bool MissionCompleted => _missionCompleted;
    public bool AllGoldCollected => _done;
    public string CurrentBossRequest => (_current >= 0 && _current < bossRequests.Length) ? bossRequests[_current] : "";

    public bool HasPickaxe()
    {
        return pickaxeHolder == null || pickaxeHolder.HasPickaxe;
    }

    public void NotifyPickaxeCollected()
    {
        Say("Pickaxe acquired! Take the elevator underground & press [F] to dig for gold.", 4.5f);
    }

    private void ResolveWorkshopExchangePoint()
    {
        if (workshopTransform == null)
        {
            var ws = GameObject.Find("Tempat_Kerja_Bengkel_Tambang");
            if (ws != null) workshopTransform = ws.transform;
        }

        Vector3 candidate = fallbackWorkshopSpot;
        if (workshopTransform != null)
        {
            float dist = Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(workshopTransform.position.x, workshopTransform.position.z));
            if (dist > 3.5f)
            {
                candidate = workshopTransform.position + new Vector3(0.6f, 0.21f, 0f);
            }
        }

        if (Physics.Raycast(new Vector3(candidate.x, 2.0f, candidate.z), Vector3.down, out RaycastHit hit, 4.0f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            candidate = hit.point;
        }
        _workshopExchangePoint = candidate;

        // Penanda visual zona penukaran emas di Tempat_Kerja_Bengkel_Tambang
        if (_workshopMarker == null)
        {
            _workshopMarker = new GameObject("Zona_Tukar_Emas_Bengkel");
            _workshopMarker.transform.position = _workshopExchangePoint + Vector3.up * 0.02f;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material ringMat = new Material(litShader);
            Color glowCol = new Color(0.25f, 0.92f, 0.42f, 1f);
            ringMat.color = glowCol;
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", glowCol);
            ringMat.EnableKeyword("_EMISSION");
            if (ringMat.HasProperty("_EmissionColor")) ringMat.SetColor("_EmissionColor", glowCol * 1.2f);

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "Pelat_Tukar_Emas";
            var col = pad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            pad.transform.SetParent(_workshopMarker.transform, false);
            pad.transform.localScale = new Vector3(1.5f, 0.015f, 1.5f);
            pad.GetComponent<Renderer>().material = ringMat;

            var lGo = new GameObject("Lampu_Tukar_Emas");
            lGo.transform.SetParent(_workshopMarker.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.55f, 1f, 0.65f);
            l.intensity = 2.0f;
            l.range = 6.0f;
        }
    }

    private void OnDestroy()
    {
        if (_quizOpen) CloseQuizPanel();
        IsQuizPanelOpen = false;
        if (_arrow != null) Destroy(_arrow);
        if (_heartFullTex != null) Destroy(_heartFullTex);
        if (_heartEmptyTex != null) Destroy(_heartEmptyTex);
        if (_quizBackdropTex != null) Destroy(_quizBackdropTex);
        if (_quizPanelTex != null) Destroy(_quizPanelTex);
        if (_quizHeaderTex != null) Destroy(_quizHeaderTex);
        if (_quizCardTex != null) Destroy(_quizCardTex);
    }

    private void SetGoldVisible(int index, bool visible)
    {
        if (index < 0 || index >= goldItems.Length || goldItems[index] == null) return;
        if (_rend[index] != null)
            foreach (var r in _rend[index]) if (r != null) r.enabled = visible;
        if (_lights[index] != null)
            foreach (var l in _lights[index]) if (l != null) l.enabled = visible;
        if (_cols[index] != null)
            foreach (var c in _cols[index]) if (c != null) c.enabled = false;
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
        while (_current < goldItems.Length && (!_valid[_current] || _collected[_current])) _current++;
        if (_current >= goldItems.Length)
        {
            for (int i = 0; i < goldItems.Length; i++)
            {
                if (_valid[i] && !_collected[i]) { _current = i; return; }
            }
            _done = true;
        }
    }

    private void Update()
    {
        if (TambangEmas.TambangEmasMenuManager.IsMenuOpen) return;
        if (_player == null || _dead) return;

        int preTunnelLayer = GetPlayerPreTunnelLayer(out float floorY, out float tunnelStartZ);
        // Hewan bawah tanah HANYA untuk Lapisan 1 (index 0). Lapisan 2 & 3 punya tantangan tersendiri di LayerHazardsController.
        if (preTunnelLayer == 0)
        {
            _wasUnderground = true;
            if (_activePreTunnelLayer != 0)
            {
                _activePreTunnelLayer = 0;
                BeginLayerCreatureSpawning(0, floorY, tunnelStartZ);
            }
        }
        else
        {
            _wasUnderground = preTunnelLayer > 0;
            if (_activePreTunnelLayer != -1)
            {
                _activePreTunnelLayer = -1;
                if (_spawnLoopCoroutine != null)
                {
                    StopCoroutine(_spawnLoopCoroutine);
                    _spawnLoopCoroutine = null;
                }
                if (_activeCreatures.Count > 0 || _activeMounds.Count > 0)
                    RemoveAllCreatures();
            }
        }

        UpdateCreaturesAttackAndChase(preTunnelLayer == 0 ? 0 : -1, floorY, tunnelStartZ);

        if (_quizOpen)
        {
            HandleQuizKeyboardInput();
            return;
        }

        if (TambangEmas.BossNpcController.IsAnyPanelOpen || TambangEmas.LiftElevatorSystem.IsAnyPanelOpen || TambangEmas.EllipticalBookController.IsAnyPanelOpen) return;

        var kb = Keyboard.current;
        if (kb == null || Time.unscaledTime < _quizInputCooldownUntil) return;

        if (kb.eKey.wasPressedThisFrame)
        {
            int collectIdx = FindCollectibleGoldIndex(_player.position, collectRange);
            if (collectIdx >= 0)
            {
                OpenQuizForGold(collectIdx);
                return;
            }

            if (IsPlayerNearWorkshop())
            {
                if (_carriedGoldCount > 0)
                    ExchangeGoldAtWorkshop();
                else if (!_missionCompleted)
                    Say("No gold in bag yet! Dig & collect gold first, then exchange it here.", 2.5f);
                return;
            }
        }

        bool hasHazardNearby = _layerHazards != null && _layerHazards.HasNearbyBreakableHazard(_player.position, Mathf.Max(digRange, creatureHitRange), out _, out _);
        if (_done && _activeCreatures.Count == 0 && !hasHazardNearby) return;
        if (kb.fKey.wasPressedThisFrame && !_swinging)
        {
            if (!HasPickaxe())
            {
                Say("Pick up the mining tool (Pickaxe) at the Foreman Hut first!", 2.5f);
                return;
            }
            StartCoroutine(Swing());
        }
    }

    private int GetPlayerPreTunnelLayer(out float floorY, out float tunnelStartZ)
    {
        floorY = 0f;
        tunnelStartZ = 0f;
        if (_player == null || IsLiftAtSurface()) return -1;

        Vector3 p = _player.position;
        if (p.y >= _surfaceStartY - surfaceDropMargin) return -1;

        // Jangan muncul di dalam poros lift tengah
        if (Mathf.Abs(p.x) <= 3.1f && Mathf.Abs(p.z) <= 3.1f) return -1;

        for (int i = 0; i < LayerFloorY.Length; i++)
        {
            if (Mathf.Abs(p.y - LayerFloorY[i]) <= 1.8f)
            {
                // Hanya aktif di area gua SEBELUM lorong emas; begitu masuk lorong (Z >= tunnelStartZ), tidak muncul lagi
                if (p.z < LayerTunnelStartZ[i] - 0.35f)
                {
                    floorY = LayerFloorY[i];
                    tunnelStartZ = LayerTunnelStartZ[i];
                    return i;
                }
                return -1;
            }
        }
        return -1;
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
                Say("DEEP CHASM AHEAD! Don't fall into the pit, watch out for cave creatures!", 3.2f);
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
                Say("FELL INTO A DEEP CHASM! Character died instantly.", 6f);
                return;
            }
        }
    }

    // ---------- Hewan Bawah Tanah: Khusus Lapisan 1 (Awal), maksimal 1-2 ekor ----------
    private void BeginLayerCreatureSpawning(int layer, float floorY, float tunnelStartZ)
    {
        if (_spawnLoopCoroutine != null) StopCoroutine(_spawnLoopCoroutine);
        RemoveAllCreatures();

        if (layer != 0) return;
        int maxSpawns = Mathf.Clamp(creatureSpawnCount, 1, 2);
        if (!_dead && _layerSpawnedCount[layer] < maxSpawns)
            _spawnLoopCoroutine = StartCoroutine(CreatureLayerSpawnRoutine(layer, floorY, tunnelStartZ, maxSpawns));
    }

    private IEnumerator CreatureLayerSpawnRoutine(int layer, float floorY, float tunnelStartZ, int maxSpawns)
    {
        yield return new WaitForSeconds(1.25f);

        while (!_dead && _activePreTunnelLayer == layer && _layerSpawnedCount[layer] < maxSpawns)
        {
            if (_activeCreatures.Count == 0 && _player != null &&
                TryFindPreTunnelSpawnPoint(_player.position, floorY, tunnelStartZ, _layerSpawnedCount[layer] + layer * 7, out Vector3 groundPos))
            {
                int seed = layer * 10 + _layerSpawnedCount[layer];
                _layerSpawnedCount[layer]++;
                if (_layerSpawnedCount[layer] == 1)
                {
                    Say($"Watch out! Underground creature emerging in Layer {layer + 1} before the tunnel!", 2.8f);
                }
                StartCoroutine(EmergeSingleCreature(groundPos, layer, floorY, seed));

                // Tunggu hewan selesai / dibunuh dulu, lalu beri jeda santai sebelum muncul lagi (jika masih ada kuota)
                while (!_dead && _activePreTunnelLayer == layer && _activeCreatures.Count > 0)
                {
                    yield return null;
                }
                if (_layerSpawnedCount[layer] < maxSpawns)
                {
                    yield return new WaitForSeconds(Mathf.Max(4.5f, creatureSpawnInterval));
                }
            }
            else
            {
                yield return new WaitForSeconds(1.5f);
            }
        }
        _spawnLoopCoroutine = null;
    }

    private bool TryFindPreTunnelSpawnPoint(Vector3 playerPos, float floorY, float tunnelStartZ, int seed, out Vector3 groundPos)
    {
        groundPos = Vector3.zero;
        int mask = ~(1 << 2);
        Vector2 pXZ = new Vector2(playerPos.x, playerPos.z);

        for (int attempt = 0; attempt < 16; attempt++)
        {
            float angleDeg = ((seed * 67 + attempt * 43) % 360) - 180f;
            float rad = angleDeg * Mathf.Deg2Rad;
            float dist = Mathf.Lerp(2.8f, Mathf.Max(3.6f, creatureSpreadRadius + 1.0f), ((attempt % 4) + 1) / 4f);

            float cx = playerPos.x + Mathf.Sin(rad) * dist;
            float cz = playerPos.z + Mathf.Cos(rad) * dist;

            // Wajib di area lantai gua SEBELUM lorong emas dan di luar poros lift
            if (cz < 2.5f || cz >= tunnelStartZ - 1.1f) continue;
            if (Mathf.Abs(cx) <= 3.3f && Mathf.Abs(cz) <= 3.3f) continue;

            if (Physics.Raycast(new Vector3(cx, floorY + 2.2f, cz), Vector3.down, out RaycastHit hit, 3.8f, mask, QueryTriggerInteraction.Ignore))
            {
                // Pastikan menyentuh lantai gua yang rata (bukan bibir/dasar jurang atau atap)
                if (Mathf.Abs(hit.point.y - floorY) <= 0.25f)
                {
                    float distToPlayer = Vector2.Distance(new Vector2(hit.point.x, hit.point.z), pXZ);
                    if (distToPlayer >= 2.2f)
                    {
                        groundPos = hit.point;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private IEnumerator EmergeSingleCreature(Vector3 ground, int layer, float floorY, int variantSeed)
    {
        if (_dead || _activePreTunnelLayer != layer) yield break;

        GameObject mound = TambangEmas.UndergroundCreatureFactory.BuildBurrowMound(ground, 0.7f);
        mound.transform.localScale = Vector3.one * 0.1f;
        _activeMounds.Add(mound);

        Vector3 undergroundStart = ground + Vector3.down * 1.1f;
        Vector3 surfacePos = ground;

        GameObject prefab = null;
        if (creaturePrefabs != null && creaturePrefabs.Length > 0)
            prefab = creaturePrefabs[Mathf.Abs(variantSeed) % creaturePrefabs.Length];

        GameObject creature = prefab != null
            ? Instantiate(prefab, undergroundStart, Quaternion.identity)
            : TambangEmas.UndergroundCreatureFactory.CreateCreature(variantSeed);

        // Skala proporsional dengan karakter (~1.05x - 1.25x) agar jelas dan tidak kecil/aneh
        float scaleMult = Mathf.Clamp(creatureScaleMultiplier * 0.6f, 0.95f, 1.35f);
        creature.transform.localScale = creature.transform.localScale * scaleMult;
        if (_player != null)
        {
            Vector3 look = _player.position - ground;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) creature.transform.rotation = Quaternion.LookRotation(look.normalized);
        }
        creature.SetActive(true);
        _activeCreatures.Add(creature);

        var anim = creature.GetComponent<TambangEmas.UndergroundCreatureAnim>();
        if (anim != null)
        {
            anim.isEmerging = true;
            anim.maxHp = Mathf.Max(1, creatureHitsToKill);
            anim.hp = anim.maxHp;
            anim.pairedMound = mound;
        }

        float emergeDur = Mathf.Max(0.25f, creatureEmergenceDuration);
        float elapsed = 0f;
        while (elapsed < emergeDur && creature != null && !_dead && _activePreTunnelLayer == layer && (anim == null || !anim.isDying))
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / emergeDur);
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            creature.transform.position = Vector3.Lerp(undergroundStart, surfacePos, smooth);
            if (mound != null) mound.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, smooth);
            yield return null;
        }

        if (anim != null && anim.isDying) yield break;
        if (creature != null) creature.transform.position = surfacePos;
        if (anim != null) anim.isEmerging = false;

        float activeDur = Mathf.Max(creatureActiveDuration, 6.2f);
        float life = 0f;
        while (life < activeDur && creature != null && !_dead && _activePreTunnelLayer == layer && (anim == null || !anim.isDying))
        {
            life += Time.deltaTime;
            yield return null;
        }

        if (anim != null && anim.isDying) yield break;
        if (anim != null) anim.isEmerging = true;
        if (creature != null)
        {
            Vector3 cur = creature.transform.position;
            Vector3 dive = cur + Vector3.down * 1.15f;
            float dTime = 0f;
            while (dTime < 0.35f && creature != null)
            {
                dTime += Time.deltaTime;
                float u = dTime / 0.35f;
                creature.transform.position = Vector3.Lerp(cur, dive, u);
                if (mound != null) mound.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, u);
                yield return null;
            }
        }

        _activeCreatures.Remove(creature);
        if (creature != null) Destroy(creature);
        _activeMounds.Remove(mound);
        if (mound != null) Destroy(mound);
    }

    private void RemoveAllCreatures()
    {
        for (int i = _activeCreatures.Count - 1; i >= 0; i--)
            if (_activeCreatures[i] != null) Destroy(_activeCreatures[i]);
        _activeCreatures.Clear();

        for (int i = _activeMounds.Count - 1; i >= 0; i--)
            if (_activeMounds[i] != null) Destroy(_activeMounds[i]);
        _activeMounds.Clear();
    }

    private void UpdateCreaturesAttackAndChase(int preTunnelLayer, float floorY, float tunnelStartZ)
    {
        if (_player == null || _dead || preTunnelLayer < 0) return;

        int mask = ~(1 << 2);
        string attackerName = null;

        for (int i = _activeCreatures.Count - 1; i >= 0; i--)
        {
            GameObject c = _activeCreatures[i];
            if (c == null) { _activeCreatures.RemoveAt(i); continue; }

            var anim = c.GetComponent<TambangEmas.UndergroundCreatureAnim>();
            if (anim != null && (anim.isEmerging || anim.isDying || anim.hitStunTimer > 0f)) continue;

            Vector3 curPos = c.transform.position;
            Vector3 playerFlat = new Vector3(_player.position.x, curPos.y, _player.position.z);
            Vector3 delta = playerFlat - curPos;
            float dist = delta.magnitude;

            if (dist > 0.05f)
            {
                c.transform.rotation = Quaternion.Slerp(
                    c.transform.rotation,
                    Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.z)),
                    Time.deltaTime * 10f
                );
            }

            bool moved = false;
            if (dist > Mathf.Max(0.85f, creatureAttackRange * 0.65f))
            {
                Vector3 nextPos = curPos + delta.normalized * (creatureMoveSpeed * Time.deltaTime);
                bool insideTunnel = nextPos.z >= tunnelStartZ - 0.55f;
                bool insideLift = Mathf.Abs(nextPos.x) <= 3.1f && Mathf.Abs(nextPos.z) <= 3.1f;

                if (!insideTunnel && !insideLift &&
                    Physics.Raycast(new Vector3(nextPos.x, floorY + 1.5f, nextPos.z), Vector3.down, out RaycastHit hit, 2.6f, mask, QueryTriggerInteraction.Ignore) &&
                    Mathf.Abs(hit.point.y - floorY) <= 0.28f)
                {
                    c.transform.position = new Vector3(nextPos.x, hit.point.y, nextPos.z);
                    moved = true;
                }
            }
            if (anim != null) anim.SetMoving(moved);

            float yDiff = Mathf.Abs(_player.position.y - c.transform.position.y);
            if (dist <= creatureAttackRange && yDiff <= 2.0f)
            {
                if (Time.time >= _nextAttackTime)
                {
                    if (anim != null) anim.TriggerAttack();
                    attackerName = anim != null ? anim.displayName : "Underground creature";
                }
            }
        }

        if (attackerName != null && Time.time >= _nextAttackTime)
        {
            _nextAttackTime = Time.time + attackCooldown;
            DamagePlayerHearts(heartDamagePerHit, attackerName);
        }
    }

    private void DamagePlayerHearts(int amount, string attackerName = "Underground creature")
    {
        if (_dead) return;
        currentHearts = Mathf.Max(0, currentHearts - amount);
        string healTip = currentHearts > 0 && currentHearts <= 2 ? " | Find a Medkit at the Project Office!" : "";
        Say($"Attacked by {attackerName}! Hearts left: ({currentHearts}/{maxHearts}){healTip}", 2.4f);

        if (currentHearts <= 0)
        {
            _dead = true;
            if (_spawnLoopCoroutine != null) StopCoroutine(_spawnLoopCoroutine);
            RemoveAllCreatures();
            Say("OUT OF HEALTH! Character knocked out.", 6f);
        }
    }

    public bool CanHealHeart()
    {
        return !_dead && currentHearts < maxHearts;
    }

    public bool TryHealHeart(int amount = 1)
    {
        if (_dead || amount <= 0 || currentHearts >= maxHearts) return false;
        currentHearts = Mathf.Min(maxHearts, currentHearts + amount);
        Say($"Medkit used! Health restored +{amount} ({currentHearts}/{maxHearts})", 3f);
        return true;
    }

    // ---------- Ayunan ----------
    private IEnumerator Swing()
    {
        _swinging = true;
        int preCreature = FindHittableCreatureIndex(_player.position, Mathf.Max(digRange, creatureHitRange));
        Transform hazardTarget = null;
        if (preCreature < 0 && _layerHazards != null)
        {
            _layerHazards.HasNearbyBreakableHazard(_player.position, Mathf.Max(digRange, creatureHitRange), out hazardTarget, out _);
        }
        int preTarget = (preCreature < 0 && hazardTarget == null) ? FindDiggableGoldIndex(_player.position, Mathf.Max(digRange, 2.8f)) : -1;
        Transform targetTf = (preCreature >= 0 && preCreature < _activeCreatures.Count && _activeCreatures[preCreature] != null)
            ? _activeCreatures[preCreature].transform
            : (hazardTarget != null ? hazardTarget : ((preTarget >= 0 && preTarget < goldItems.Length) ? goldItems[preTarget] : null));
        if (_pmc != null) _pmc.PlayMiningDig(targetTf, 0.77f);

        // 1. Ancang-ancang menarik beliung ke atas belakang
        yield return Tween(0f, -75f * swingSign, 0.26f, false);
        // 2. Ayunan cepat penuh tenaga ke bawah menghantam tanah
        yield return Tween(-75f * swingSign, 102f * swingSign, 0.11f, true);
        Hit();
        // 3. Getaran pantulan singkat saat ujung beliung menancap di batu/emas
        yield return Tween(102f * swingSign, 88f * swingSign, 0.06f, false);
        // 4. Kembali tegak dengan halus
        yield return Tween(88f * swingSign, 0f, 0.34f, false);
        _swinging = false;
    }

    private IEnumerator Tween(float a, float b, float d, bool accelerate = false)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, d))
        {
            float eased = accelerate ? (t * t) : Mathf.SmoothStep(0f, 1f, t);
            if (pickaxeHolder != null) pickaxeHolder.swingAngle = Mathf.Lerp(a, b, eased);
            yield return null;
        }
        if (pickaxeHolder != null) pickaxeHolder.swingAngle = b;
    }

    // ---------- Logika gali, pukul hewan & hancurkan rintangan pakai beliung ----------
    private void Hit()
    {
        if (_dead) return;
        Vector3 p = _player.position;

        int creatureIdx = FindHittableCreatureIndex(p, Mathf.Max(digRange, creatureHitRange));
        if (creatureIdx >= 0)
        {
            GameObject c = _activeCreatures[creatureIdx];
            Vector3 creatureHitPos = c != null ? (c.transform.position + Vector3.up * 0.32f) : (p + _player.forward * 1.1f);
            DamageOrKillCreature(creatureIdx, creatureHitPos);
            return;
        }

        if (_layerHazards != null && _layerHazards.TryHitHazardWithPickaxe(p, Mathf.Max(digRange, creatureHitRange)))
        {
            return;
        }

        if (_done) return;
        float effectiveRange = Mathf.Max(digRange, 2.8f);

        int target = FindDiggableGoldIndex(p, effectiveRange);
        Vector3 impactPoint = pickaxeHolder != null
            ? pickaxeHolder.GetPickaxeHeadWorldPosition()
            : (_player.position + _player.forward * 0.9f);
        StartCoroutine(SpawnDigImpactParticles(impactPoint, target >= 0));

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
                Say("Gold is appearing! Keep digging! (" + _itemHits[target] + "/" + need + ")", 2f);
            }
            return;
        }

        Vector3 g = _pos[GetNearestRemainingGoldOnPlayerLayer(p)];
        float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
        float vert = Mathf.Abs(p.y - g.y);
        if (horiz <= hintRange && vert <= maxHeightDiff)
            Say("The ground feels solid—something is buried close by...", 2f);
        else
            Say("No gold at this spot.", 2f);
    }

    private int FindHittableCreatureIndex(Vector3 p, float range)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        Vector3 fwd = _player != null ? _player.forward : Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize();

        for (int i = 0; i < _activeCreatures.Count; i++)
        {
            GameObject c = _activeCreatures[i];
            if (c == null) continue;
            var anim = c.GetComponent<TambangEmas.UndergroundCreatureAnim>();
            if (anim != null && anim.isDying) continue;

            Vector3 cp = c.transform.position;
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(cp.x, cp.z));
            float vert = Mathf.Abs(p.y - cp.y);
            if (horiz > range || vert > maxHeightDiff) continue;

            Vector3 toC = new Vector3(cp.x - p.x, 0f, cp.z - p.z);
            float dot = toC.sqrMagnitude > 0.001f ? Vector3.Dot(fwd, toC.normalized) : 1f;
            // Jika di depan pemain atau sangat dekat (< 2.0m), prioritaskan
            if (horiz > 2.0f && dot < -0.25f) continue;

            float score = horiz - Mathf.Max(0f, dot) * 0.45f;
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }
        return best;
    }

    private void DamageOrKillCreature(int index, Vector3 hitPoint)
    {
        if (index < 0 || index >= _activeCreatures.Count) return;
        GameObject creature = _activeCreatures[index];
        if (creature == null) return;

        var anim = creature.GetComponent<TambangEmas.UndergroundCreatureAnim>();
        string cName = anim != null ? anim.displayName : "Underground Creature";
        int mask = ~(1 << 2);

        if (anim == null)
        {
            anim = creature.AddComponent<TambangEmas.UndergroundCreatureAnim>();
            anim.displayName = cName;
            anim.maxHp = Mathf.Max(1, creatureHitsToKill);
            anim.hp = anim.maxHp;
        }

        anim.hp = Mathf.Max(0, anim.hp - 1);
        if (anim.hp > 0)
        {
            anim.TriggerHitStun(1.05f);

            // Dorong mundur sedikit ke tanah yang valid saat terkena hantaman beliung
            Vector3 pushDir = creature.transform.position - _player.position;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude > 0.001f)
            {
                Vector3 pushed = creature.transform.position + pushDir.normalized * 0.85f;
                if (Physics.Raycast(pushed + Vector3.up * 1.4f, Vector3.down, out RaycastHit gHit, 2.8f, mask, QueryTriggerInteraction.Ignore) &&
                    Mathf.Abs(gHit.point.y - creature.transform.position.y) <= 0.35f)
                {
                    creature.transform.position = gHit.point;
                }
            }

            StartCoroutine(SpawnCombatSparksRoutine(hitPoint, new Color(1f, 0.72f, 0.16f), 10, 3.0f));
            Say($"Struck {cName}! ({anim.maxHp - anim.hp}/{anim.maxHp}) — Strike again [F]!", 2.2f);
        }
        else
        {
            anim.isDying = true;
            anim.TriggerHitStun(2.0f);
            GameObject mound = anim.pairedMound;
            _activeCreatures.RemoveAt(index);
            if (mound != null) _activeMounds.Remove(mound);

            _scorePoints += pointsPerCreatureKill;
            StartCoroutine(SpawnCombatSparksRoutine(hitPoint, new Color(1f, 0.35f, 0.10f), 18, 4.4f));
            StartCoroutine(PlayCreatureDeathEffect(creature, mound));
            Say($"Killed {cName} with Pickaxe! (+{pointsPerCreatureKill} Pts)", 3.0f);
        }
    }

    private IEnumerator PlayCreatureDeathEffect(GameObject creature, GameObject mound)
    {
        if (creature == null) yield break;

        Vector3 startPos = creature.transform.position;
        Vector3 startScale = creature.transform.localScale;
        Quaternion startRot = creature.transform.rotation;
        Quaternion flipRot = startRot * Quaternion.Euler(0f, 90f, 175f);
        Vector3 moundScale = mound != null ? mound.transform.localScale : Vector3.one;

        float dur = 0.52f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / dur);
            if (creature != null)
            {
                float arcY = Mathf.Sin(u * Mathf.PI) * 0.42f - u * 0.25f;
                creature.transform.position = startPos + Vector3.up * arcY;
                creature.transform.rotation = Quaternion.Slerp(startRot, flipRot, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, u * 1.4f)));
                creature.transform.localScale = startScale * Mathf.Lerp(1f, 0.05f, u * u);
            }
            if (mound != null)
            {
                mound.transform.localScale = moundScale * Mathf.Lerp(1f, 0.02f, u);
            }
            yield return null;
        }

        if (creature != null) Destroy(creature);
        if (mound != null) Destroy(mound);
    }

    private IEnumerator SpawnCombatSparksRoutine(Vector3 origin, Color col, int count, float maxSpeed)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var sparkMat = new Material(sh);
        sparkMat.color = col;
        if (sparkMat.HasProperty("_BaseColor")) sparkMat.SetColor("_BaseColor", col);
        sparkMat.EnableKeyword("_EMISSION");
        if (sparkMat.HasProperty("_EmissionColor")) sparkMat.SetColor("_EmissionColor", col * 2.0f);

        var parts = new Transform[count];
        var vels = new Vector3[count];
        var baseScales = new Vector3[count];

        for (int k = 0; k < count; k++)
        {
            var go = GameObject.CreatePrimitive(k % 2 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.position = origin + new Vector3(Random.Range(-0.18f, 0.18f), 0.10f, Random.Range(-0.18f, 0.18f));
            float sz = count >= 14 ? Random.Range(0.07f, 0.14f) : Random.Range(0.05f, 0.10f);
            baseScales[k] = Vector3.one * sz;
            go.transform.localScale = baseScales[k];
            go.GetComponent<Renderer>().sharedMaterial = sparkMat;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(1.6f, maxSpeed);
            vels[k] = new Vector3(Mathf.Cos(ang) * spd, Random.Range(2.2f, maxSpeed + 0.6f), Mathf.Sin(ang) * spd);
            parts[k] = go.transform;
        }

        float dur = 0.45f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float n = t / dur;
            for (int k = 0; k < count; k++)
            {
                if (parts[k] == null) continue;
                vels[k].y -= 12f * Time.deltaTime;
                parts[k].position += vels[k] * Time.deltaTime;
                parts[k].Rotate(240f * Time.deltaTime, 200f * Time.deltaTime, 0f);
                parts[k].localScale = baseScales[k] * Mathf.Clamp01(1f - n * n);
            }
            yield return null;
        }

        for (int k = 0; k < count; k++)
            if (parts[k] != null) Destroy(parts[k].gameObject);
        Destroy(sparkMat);
    }

    private bool IsBlockedByWall(Vector3 playerPos, Vector3 targetCenter)
    {
        Vector3 start = playerPos + Vector3.up * 0.9f;
        Vector3 end = targetCenter + Vector3.up * 0.35f;
        Vector3 dir = end - start;
        float dist = dir.magnitude;
        if (dist <= 0.1f) return false;

        RaycastHit[] hits = Physics.RaycastAll(start, dir / dist, dist, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || IsGoldOwnCollider(c)) continue;
            if (c.gameObject.name.Contains("Lantai_Gua") || c.gameObject.name == "Lantai") continue;
            return true;
        }
        return false;
    }

    private int FindDiggableGoldIndex(Vector3 p, float range)
    {
        if (_current >= 0 && _current < goldItems.Length && _valid[_current] && !_revealed[_current])
        {
            Vector3 cg = _pos[_current];
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(cg.x, cg.z)) <= range &&
                Mathf.Abs(p.y - cg.y) <= maxHeightDiff &&
                !IsBlockedByWall(p, cg))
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
            if (horiz <= range && vert <= maxHeightDiff && horiz < bestDist && !IsBlockedByWall(p, g))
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

        _hits = 0;
        if (i == goldItems.Length - 1)
        {
            Say("LARGEST GOLD UNEARTHED! Approach and press [E] to answer the quiz & collect it!", 4f);
        }
        else
        {
            Say("GOLD UNEARTHED! Approach and press [E] to answer the quiz & collect gold!", 3.5f);
        }
    }

    private void OpenQuizForGold(int goldIndex)
    {
        if (goldIndex < 0 || goldIndex >= goldItems.Length || !_valid[goldIndex] || !_revealed[goldIndex] || _collected[goldIndex])
            return;

        _quizGoldIndex = goldIndex;
        _quizSelectedIndex = -1;
        _quizAnsweredCorrect = false;
        _quizAnsweredWrong = false;
        _quizOpen = true;
        IsQuizPanelOpen = true;
        _quizInputCooldownUntil = Time.unscaledTime + 0.20f;

        if (_pmc != null) _pmc.SetInputBlocked(true);
    }

    private void CloseQuizPanel()
    {
        _quizOpen = false;
        IsQuizPanelOpen = false;
        _quizInputCooldownUntil = Time.unscaledTime + 0.20f;
        if (_pmc != null) _pmc.SetInputBlocked(false);
    }

    private void HandleQuizKeyboardInput()
    {
        if (Time.unscaledTime < _quizInputCooldownUntil) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        if (_quizAnsweredCorrect)
        {
            if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                ConfirmQuizAndCollectGold();
            }
            return;
        }

        if (kb.escapeKey.wasPressedThisFrame)
        {
            CloseQuizPanel();
            Say("Quiz paused. Press [E] near the gold to answer again.", 2.5f);
            return;
        }

        if (kb.aKey.wasPressedThisFrame || kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SubmitQuizAnswer(0);
        else if (kb.bKey.wasPressedThisFrame || kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SubmitQuizAnswer(1);
        else if (kb.cKey.wasPressedThisFrame || kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SubmitQuizAnswer(2);
        else if (kb.dKey.wasPressedThisFrame || kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SubmitQuizAnswer(3);
    }

    private void SubmitQuizAnswer(int optionIndex)
    {
        if (!_quizOpen || _quizAnsweredCorrect) return;
        int qIdx = Mathf.Clamp(_quizGoldIndex, 0, QuizQuestions.Length - 1);
        GoldQuizQuestion q = QuizQuestions[qIdx];

        _quizSelectedIndex = optionIndex;
        if (optionIndex == q.correctIndex)
        {
            _quizAnsweredCorrect = true;
            _quizAnsweredWrong = false;
            _quizInputCooldownUntil = Time.unscaledTime + 0.15f;
        }
        else
        {
            _quizAnsweredCorrect = false;
            _quizAnsweredWrong = true;
        }
    }

    private void ConfirmQuizAndCollectGold()
    {
        int idx = _quizGoldIndex;
        CloseQuizPanel();
        if (idx >= 0)
        {
            CollectGold(idx);
        }
    }

    private int FindCollectibleGoldIndex(Vector3 p, float range)
    {
        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < goldItems.Length; i++)
        {
            if (!_valid[i] || !_revealed[i] || _collected[i]) continue;
            Vector3 g = _pos[i];
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
            float vert = Mathf.Abs(p.y - g.y);
            if (horiz <= range && vert <= maxHeightDiff && horiz < bestDist && !IsBlockedByWall(p, g))
            {
                best = i;
                bestDist = horiz;
            }
        }
        return best;
    }

    private void CollectGold(int i)
    {
        if (i < 0 || i >= goldItems.Length || !_valid[i] || !_revealed[i] || _collected[i]) return;

        _collected[i] = true;
        if (_riseCoroutines[i] != null)
        {
            StopCoroutine(_riseCoroutines[i]);
            _riseCoroutines[i] = null;
        }
        SetGoldVisible(i, false);
        if (goldItems[i] != null) goldItems[i].gameObject.SetActive(false);

        int pts = (i == goldItems.Length - 1) ? pointsPerBigGold : pointsPerNormalGold;
        _carriedGoldCount++;
        _carriedGoldPoints += pts;
        _hits = 0;
        SkipInvalid();

        if (_done)
        {
            _allGoldBannerUntil = Time.time + 6.0f;
            PlayGoldFeedbackChime(false);
            if (_player != null)
            {
                StartCoroutine(SpawnCombatSparksRoutine(_player.position + Vector3.up * 0.9f, new Color(1f, 0.85f, 0.22f), 20, 4.5f));
            }
            Say($"ALL {_totalValidGold} GOLD COLLECTED! Return to the surface & sell at the Mine Workshop!", 5.5f);
        }
        else
        {
            Say($"Gold collected! (+{pts} pts | Bag: {_carriedGoldCount} gold). Exchange at Mine Workshop!", 3.5f);
        }
        TambangEmas.TambangEmasMenuManager.Instance?.SaveCurrentProgress();
    }

    private bool IsPlayerOnSurface()
    {
        if (_player == null) return false;
        return _player.position.y >= (_surfaceStartY - surfaceDropMargin);
    }

    private bool IsPlayerNearWorkshop()
    {
        if (_player == null || !IsPlayerOnSurface()) return false;
        Vector3 p = _player.position;
        float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_workshopExchangePoint.x, _workshopExchangePoint.z));
        float vert = Mathf.Abs(p.y - _workshopExchangePoint.y);
        return horiz <= workshopExchangeRadius && vert <= maxHeightDiff;
    }

    private void ExchangeGoldAtWorkshop()
    {
        if (_carriedGoldCount <= 0) return;

        int count = _carriedGoldCount;
        int pts = _carriedGoldPoints;
        _scorePoints += pts;
        _deliveredGoldCount += count;
        _carriedGoldCount = 0;
        _carriedGoldPoints = 0;

        if (_deliveredGoldCount >= _totalValidGold)
        {
            _missionCompleted = true;
            _saleWasFinalWin = true;
            _saleLastCount = count;
            _saleLastPts = pts;
            _saleBannerUntil = Time.time + 5.0f;
            _allGoldBannerUntil = 0f;
            PlayGoldFeedbackChime(true);
            StartCoroutine(SpawnCombatSparksRoutine(_workshopExchangePoint + Vector3.up * 0.9f, new Color(1f, 0.86f, 0.22f), 28, 5.2f));
            Say($"VICTORY! All {_totalValidGold} gold sold! Final Score: {_scorePoints} Pts", 7f);
        }
        else
        {
            _saleWasFinalWin = false;
            _saleLastCount = count;
            _saleLastPts = pts;
            _saleBannerUntil = Time.time + 4.5f;
            PlayGoldFeedbackChime(false);
            StartCoroutine(SpawnCombatSparksRoutine(_workshopExchangePoint + Vector3.up * 0.9f, new Color(1f, 0.84f, 0.24f), 20, 4.4f));
            Say($"Sold {count} gold (+{pts} Pts)! Total: {_scorePoints} Pts | Delivered: {_deliveredGoldCount}/{_totalValidGold}", 4f);
        }
        TambangEmas.TambangEmasMenuManager.Instance?.SaveCurrentProgress();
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
        // Pertahankan skala asli selama muncul vertikal agar mesh ber-pivot offset tidak bergeser ke luar lorong
        g.localScale = _scale[i];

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
            yield return null;
        }
        g.position = toPos;
        g.localScale = _scale[i];
        _riseCoroutines[i] = null;
    }

    private IEnumerator SpawnDigImpactParticles(Vector3 rawImpact, bool isGoldSpot)
    {
        Vector3 origin = rawImpact;
        if (Physics.Raycast(new Vector3(rawImpact.x, _player.position.y + 1.2f, rawImpact.z), Vector3.down,
            out RaycastHit hit, 2.5f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            origin = hit.point + Vector3.up * 0.04f;
        }
        else
        {
            origin.y = _player.position.y + 0.04f;
        }

        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var rockMat = new Material(sh);
        Color rockCol = new Color(0.36f, 0.25f, 0.16f);
        rockMat.color = rockCol;
        if (rockMat.HasProperty("_BaseColor")) rockMat.SetColor("_BaseColor", rockCol);
        if (rockMat.HasProperty("_Smoothness")) rockMat.SetFloat("_Smoothness", 0.1f);

        Material goldMat = null;
        if (isGoldSpot)
        {
            goldMat = new Material(sh);
            Color goldCol = new Color(1f, 0.82f, 0.18f);
            goldMat.color = goldCol;
            if (goldMat.HasProperty("_BaseColor")) goldMat.SetColor("_BaseColor", goldCol);
            goldMat.EnableKeyword("_EMISSION");
            if (goldMat.HasProperty("_EmissionColor")) goldMat.SetColor("_EmissionColor", goldCol * 1.8f);
        }

        int count = isGoldSpot ? 14 : 9;
        var parts = new Transform[count];
        var vels = new Vector3[count];
        var baseScales = new Vector3[count];

        for (int k = 0; k < count; k++)
        {
            bool isSpark = isGoldSpot && (k % 2 == 0);
            var go = GameObject.CreatePrimitive(isSpark ? PrimitiveType.Sphere : PrimitiveType.Cube);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.position = origin + new Vector3(Random.Range(-0.14f, 0.14f), 0.03f, Random.Range(-0.14f, 0.14f));
            go.transform.rotation = Random.rotation;
            float sz = isSpark ? Random.Range(0.055f, 0.095f) : Random.Range(0.065f, 0.12f);
            baseScales[k] = new Vector3(sz, sz, sz);
            go.transform.localScale = baseScales[k];
            go.GetComponent<Renderer>().sharedMaterial = isSpark ? goldMat : rockMat;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(1.2f, isSpark ? 3.2f : 2.4f);
            vels[k] = new Vector3(Mathf.Cos(ang) * spd, Random.Range(2.4f, isSpark ? 4.4f : 3.4f), Mathf.Sin(ang) * spd);
            parts[k] = go.transform;
        }

        float dur = 0.50f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float n = t / dur;
            for (int k = 0; k < count; k++)
            {
                if (parts[k] == null) continue;
                vels[k].y -= 13.5f * Time.deltaTime;
                parts[k].position += vels[k] * Time.deltaTime;
                if (parts[k].position.y < origin.y) parts[k].position = new Vector3(parts[k].position.x, origin.y, parts[k].position.z);
                parts[k].Rotate(180f * Time.deltaTime, 220f * Time.deltaTime, 0f);
                parts[k].localScale = baseScales[k] * Mathf.Clamp01(1f - n * n);
            }
            yield return null;
        }

        for (int k = 0; k < count; k++)
            if (parts[k] != null) Destroy(parts[k].gameObject);
        Destroy(rockMat);
        if (goldMat != null) Destroy(goldMat);
    }

    public void ShowMessage(string m, float sec = 3f) => Say(m, sec);

    private void Say(string m, float sec) { _msg = m; _msgUntil = Time.time + sec; }

    // ---------- Tampilan ----------
    private void OnGUI()
    {
        if (TambangEmas.TambangEmasMenuManager.IsMenuOpen) return;
        if (_player == null) return;
        if (_quizOpen)
        {
            DrawQuizPanel();
            return;
        }
        if (TambangEmas.BossNpcController.IsAnyPanelOpen || TambangEmas.LiftElevatorSystem.IsAnyPanelOpen || TambangEmas.EllipticalBookController.IsAnyPanelOpen) return;

        // Ikon Hati di Pojok Kiri Atas (Diperbesar)
        float heartSize = 36f;
        float gap = 8f;
        float panelW = maxHearts * (heartSize + gap) + 22f;
        GUI.Box(new Rect(18, 62, panelW, 50), "");
        for (int h = 0; h < maxHearts; h++)
        {
            Texture2D tex = (h < currentHearts) ? _heartFullTex : _heartEmptyTex;
            if (tex != null)
                GUI.DrawTexture(new Rect(28 + h * (heartSize + gap), 69, heartSize, heartSize), tex);
        }

        var statusStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        statusStyle.normal.textColor = new Color(1f, 0.92f, 0.55f);
        statusStyle.padding = new RectOffset(12, 12, 6, 6);
        string toolStatus = HasPickaxe() ? "Pickaxe: Ready" : "Pickaxe: At Foreman Hut";
        GUI.Box(new Rect(18, 118, 430, 64),
            $"Score: {_scorePoints}   |   Bag: {_carriedGoldCount} Gold   |   Delivered: {_deliveredGoldCount}/{_totalValidGold}\n{toolStatus}",
            statusStyle);

        var big = new GUIStyle(GUI.skin.label) { fontSize = 25, fontStyle = FontStyle.Bold, wordWrap = true };
        var mid = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
        big.normal.textColor = new Color(1f, 0.85f, 0.2f);
        mid.normal.textColor = Color.white;

        float w = 560f, x = Screen.width - w - 20f;
        GUI.Box(new Rect(x, 16, w, 290), "");

        if (_dead)
        {
            GUI.Label(new Rect(x + 14, 28, w - 28, 250), "CHARACTER KNOCKED OUT!\n" + (_msg != "" ? _msg : "Out of health."), big);
        }
        else if (_missionCompleted)
        {
            GUI.Label(new Rect(x + 14, 26, w - 28, 42), "BOSS MISSION COMPLETE!", big);
            GUI.Label(new Rect(x + 14, 74, w - 28, 200),
                $"All {_totalValidGold} gold nuggets have been collected and exchanged at the Mine Workshop!\n\nFinal Score: {_scorePoints}",
                mid);
        }
        else if (!HasPickaxe())
        {
            GUI.Label(new Rect(x + 14, 24, w - 28, 36), "BOSS MISSION   (Prep)", big);
            GUI.Label(new Rect(x + 14, 66, w - 28, 82),
                "Boss: Pick up the mining tool (Pickaxe) at the Foreman Hut before mining!", mid);

            Vector3 targetPos = _pickaxePickup != null ? _pickaxePickup.PickupWorldCenter : new Vector3(6.25f, 1.0f, 5.05f);
            float horiz = Vector2.Distance(new Vector2(_player.position.x, _player.position.z), new Vector2(targetPos.x, targetPos.z));
            string hint = horiz <= 2.5f
                ? "RIGHT HERE! Press [E] to pick up the Pickaxe."
                : $"Head to the Foreman Hut ({horiz:0} m).";
            GUI.Label(new Rect(x + 14, 156, w - 108, 72), hint, mid);
            GUI.Label(new Rect(x + 14, 244, w - 28, 34), "Step 1: Pick Up Pickaxe [E]", mid);
            DrawCompassArrow(targetPos - _player.position, x, w, 192);
        }
        else if (_done)
        {
            GUI.Label(new Rect(x + 14, 24, w - 28, 36),
                $"BOSS MISSION   Delivered {_deliveredGoldCount}/{_totalValidGold}  |  Score {_scorePoints}", big);
            GUI.Label(new Rect(x + 14, 66, w - 28, 82),
                $"Boss: You collected all gold ({_carriedGoldCount} in bag)! Exchange them at the Mine Workshop.", mid);

            if (!IsPlayerOnSurface())
            {
                GUI.Label(new Rect(x + 14, 156, w - 108, 72), "Ride the Elevator back up to the Surface.", mid);
            }
            else if (IsPlayerNearWorkshop())
            {
                GUI.Label(new Rect(x + 14, 156, w - 108, 72), "AT WORKSHOP! Press [E] to exchange gold.", mid);
                DrawCompassArrow(_workshopExchangePoint - _player.position, x, w, 192);
            }
            else
            {
                float horiz = Vector2.Distance(new Vector2(_player.position.x, _player.position.z), new Vector2(_workshopExchangePoint.x, _workshopExchangePoint.z));
                GUI.Label(new Rect(x + 14, 156, w - 108, 72), $"Head to the Mine Workshop ({horiz:0} m).", mid);
                DrawCompassArrow(_workshopExchangePoint - _player.position, x, w, 192);
            }
            GUI.Label(new Rect(x + 14, 244, w - 28, 34), "Exchange at Workshop [E]", mid);
        }
        else
        {
            int targetIdx = GetNearestRemainingGoldOnPlayerLayer(_player.position);
            int layer = targetIdx / 2 + 1;
            GUI.Label(new Rect(x + 14, 24, w - 28, 36),
                $"BOSS MISSION   Delivered {_deliveredGoldCount}/{_totalValidGold}  |  Bag {_carriedGoldCount}", big);
            string req = (targetIdx < bossRequests.Length) ? bossRequests[targetIdx] : "";
            GUI.Label(new Rect(x + 14, 66, w - 28, 82), req, mid);

            Vector3 p = _player.position, g = _pos[targetIdx];
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z));
            float dy = g.y - p.y;
            bool sameLayer = Mathf.Abs(dy) <= maxHeightDiff;
            float effectiveRange = Mathf.Max(digRange, 2.8f);
            bool onAnyDiggable = FindDiggableGoldIndex(p, effectiveRange) >= 0;
            bool onAnyCollectible = FindCollectibleGoldIndex(p, collectRange) >= 0;
            string hint;

            if (onAnyCollectible)
                hint = "GOLD UNEARTHED! Press [E] to collect gold.";
            else if (_revealed[targetIdx] && !_collected[targetIdx])
                hint = sameLayer ? $"Gold is revealed! Approach ({horiz:0} m) & press [E]." : $"Gold in Layer {layer} is revealed! Collect it first.";
            else if (IsPlayerOnSurface() && _carriedGoldCount > 0)
            {
                float wsDist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_workshopExchangePoint.x, _workshopExchangePoint.z));
                hint = IsPlayerNearWorkshop()
                    ? "AT WORKSHOP! Press [E] to exchange gold, or descend to Layer " + layer + "."
                    : $"Bring {_carriedGoldCount} gold to Mine Workshop ({wsDist:0} m) or take lift to Layer {layer}.";
            }
            else if (onAnyDiggable) hint = "RIGHT BENEATH YOU! Press [F] to dig.";
            else if (dy > maxHeightDiff) hint = "Gold is HIGHER UP. Take elevator to Layer " + layer + ".";
            else if (dy < -maxHeightDiff) hint = "Gold is LOWER DOWN. Take elevator to Layer " + layer + ".";
            else if (horiz <= hintRange * 0.5f) hint = "HOT! Very close (" + horiz.ToString("0") + " m)";
            else if (horiz <= hintRange) hint = "Warm (" + horiz.ToString("0") + " m)";
            else hint = "Cold, distance " + horiz.ToString("0") + " m";

            GUI.Label(new Rect(x + 14, 156, w - 108, 76), hint, mid);
            GUI.Label(new Rect(x + 14, 244, w - 28, 34), "Layer " + layer + "   |   [F] Dig   |   [E] Collect / Exchange", mid);

            if (IsPlayerOnSurface() && _carriedGoldCount > 0)
                DrawCompassArrow(_workshopExchangePoint - p, x, w, 192);
            else if (sameLayer)
                DrawCompassArrow(g - p, x, w, 192);
        }

        // Prompt aksi [E] di tengah bawah untuk ambil emas atau tukar di Bengkel Tambang
        int nearGoldIdx = FindCollectibleGoldIndex(_player.position, collectRange);
        if (nearGoldIdx >= 0)
        {
            int pts = (nearGoldIdx == goldItems.Length - 1) ? pointsPerBigGold : pointsPerNormalGold;
            DrawActionPrompt($"[E] Answer Quiz & Collect Gold (+{pts} Pts)");
        }
        else if (IsPlayerNearWorkshop())
        {
            if (_carriedGoldCount > 0)
                DrawActionPrompt($"[E] Exchange {_carriedGoldCount} Gold (+{_carriedGoldPoints} Pts)");
            else if (!_missionCompleted)
                DrawActionPrompt("Mine Workshop (Bring collected gold here)");
        }
        else if (HasPickaxe())
        {
            int nearCreatureIdx = FindHittableCreatureIndex(_player.position, Mathf.Max(digRange, creatureHitRange) + 0.55f);
            if (nearCreatureIdx >= 0 && _activeCreatures[nearCreatureIdx] != null)
            {
                var cAnim = _activeCreatures[nearCreatureIdx].GetComponent<TambangEmas.UndergroundCreatureAnim>();
                string cName = cAnim != null ? cAnim.displayName : "Creature";
                DrawActionPrompt($"[F] Strike {cName} with Pickaxe!");
            }
            else if (_layerHazards != null && _layerHazards.HasNearbyBreakableHazard(_player.position, Mathf.Max(digRange, creatureHitRange) + 0.65f, out _, out string hazPrompt))
            {
                DrawActionPrompt(hazPrompt);
            }
        }

        if (Time.time < _allGoldBannerUntil && !_missionCompleted)
        {
            DrawAllGoldCollectedBanner();
        }
        if (Time.time < _saleBannerUntil)
        {
            DrawGoldSaleBanner();
        }

        if (Time.time < _msgUntil && _msg != "")
        {
            var ms = new GUIStyle(GUI.skin.box) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            ms.normal.textColor = new Color(1f, 0.96f, 0.78f);
            ms.padding = new RectOffset(18, 18, 8, 8);
            float msgW = Mathf.Min(920f, Screen.width - 40f);
            GUI.Box(new Rect((Screen.width - msgW) * 0.5f, Screen.height - 222f, msgW, 58f), _msg, ms);
        }
    }

    private void EnsureGoldBannerTextures()
    {
        if (_goldBannerTex == null)
        {
            _goldBannerTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _goldBannerTex.SetPixel(0, 0, new Color(0.08f, 0.06f, 0.03f, 0.92f));
            _goldBannerTex.Apply();
        }
        if (_goldBannerBorderTex == null)
        {
            _goldBannerBorderTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _goldBannerBorderTex.SetPixel(0, 0, new Color(0.96f, 0.76f, 0.20f, 0.96f));
            _goldBannerBorderTex.Apply();
        }
    }

    private void DrawFramedGoldCard(Rect r, float alpha)
    {
        EnsureGoldBannerTextures();
        Color prev = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), _goldBannerBorderTex);
        GUI.DrawTexture(r, _goldBannerTex);
        GUI.color = prev;
    }

    private void DrawAllGoldCollectedBanner()
    {
        float rem = _allGoldBannerUntil - Time.time;
        float alpha = Mathf.Clamp01(rem * 1.5f);
        float w = Mathf.Min(640f, Screen.width - 80f);
        float h = 92f;
        float x = (Screen.width - w) * 0.5f;
        float y = 104f;

        DrawFramedGoldCard(new Rect(x, y, w, h), alpha);

        var titleSt = new GUIStyle(GUI.skin.label) { fontSize = 25, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleSt.normal.textColor = new Color(1f, 0.85f, 0.24f, alpha);
        GUI.Label(new Rect(x + 14f, y + 10f, w - 28f, 36f), $"ALL GOLD COLLECTED  ({_totalValidGold} / {_totalValidGold})", titleSt);

        var subSt = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        subSt.normal.textColor = new Color(0.96f, 0.93f, 0.82f, alpha);
        GUI.Label(new Rect(x + 14f, y + 48f, w - 28f, 32f), "Take the Elevator to the Surface & sell gold at the Mine Workshop!", subSt);
    }

    private void DrawGoldSaleBanner()
    {
        float rem = _saleBannerUntil - Time.time;
        float alpha = Mathf.Clamp01(rem * 1.6f);
        float w = Mathf.Min(620f, Screen.width - 80f);
        float h = _saleWasFinalWin ? 148f : 122f;
        float x = (Screen.width - w) * 0.5f;
        float y = 108f;

        DrawFramedGoldCard(new Rect(x, y, w, h), alpha);

        var headSt = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        headSt.normal.textColor = _saleWasFinalWin ? new Color(0.55f, 1f, 0.62f, alpha) : new Color(1f, 0.86f, 0.28f, alpha);
        string header = _saleWasFinalWin ? "VICTORY — ALL GOLD DELIVERED!" : "GOLD SOLD AT WORKSHOP!";
        GUI.Label(new Rect(x + 16f, y + 10f, w - 32f, 34f), header, headSt);

        var ptsSt = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        ptsSt.normal.textColor = new Color(1f, 0.92f, 0.42f, alpha);
        GUI.Label(new Rect(x + 16f, y + 44f, w - 32f, 40f), $"+{_saleLastPts} PTS  ({_saleLastCount} Gold Sold)", ptsSt);

        var infoSt = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleCenter };
        infoSt.normal.textColor = new Color(0.95f, 0.92f, 0.84f, alpha);
        string detail = _saleWasFinalWin
            ? $"Mission Complete! Final Score: {_scorePoints} Pts  |  {_deliveredGoldCount}/{_totalValidGold} Gold"
            : $"Total Score: {_scorePoints} Pts  |  Delivered: {_deliveredGoldCount}/{_totalValidGold}";
        GUI.Label(new Rect(x + 16f, y + 86f, w - 32f, 30f), detail, infoSt);

        if (_saleWasFinalWin)
        {
            var winNoteSt = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter };
            winNoteSt.normal.textColor = new Color(0.84f, 0.96f, 0.72f, alpha);
            GUI.Label(new Rect(x + 16f, y + 114f, w - 32f, 26f), "Opening Victory Summary...", winNoteSt);
        }
    }

    private void PlayGoldFeedbackChime(bool isVictory)
    {
        if (_feedbackAudioSource == null)
        {
            _feedbackAudioSource = gameObject.AddComponent<AudioSource>();
            _feedbackAudioSource.spatialBlend = 0f;
            _feedbackAudioSource.playOnAwake = false;
        }
        if (isVictory)
        {
            if (_allGoldChimeClip == null)
                _allGoldChimeClip = BuildChimeClip(new[] { 587.33f, 739.99f, 880f, 1174.66f }, 0.75f);
            _feedbackAudioSource.PlayOneShot(_allGoldChimeClip, 0.55f);
        }
        else
        {
            if (_goldSaleChimeClip == null)
                _goldSaleChimeClip = BuildChimeClip(new[] { 659.25f, 880f, 1046.50f }, 0.45f);
            _feedbackAudioSource.PlayOneShot(_goldSaleChimeClip, 0.50f);
        }
    }

    private static AudioClip BuildChimeClip(float[] notes, float duration)
    {
        int sr = 22050;
        int samples = Mathf.CeilToInt(sr * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / samples;
            int idx = Mathf.Clamp((int)(t * notes.Length), 0, notes.Length - 1);
            float localT = (t * notes.Length) - idx;
            float env = Mathf.Exp(-localT * 4.2f) * (1f - t * 0.25f);
            data[i] = Mathf.Sin(2f * Mathf.PI * notes[idx] * ((float)i / sr)) * env * 0.28f;
        }
        AudioClip clip = AudioClip.Create("GoldFeedbackChime", samples, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private int GetNearestRemainingGoldOnPlayerLayer(Vector3 playerPos)
    {
        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < goldItems.Length; i++)
        {
            if (!_valid[i] || _collected[i]) continue;
            if (Mathf.Abs(_pos[i].y - playerPos.y) <= maxHeightDiff)
            {
                float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(_pos[i].x, _pos[i].z));
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
        }
        return best >= 0 ? best : _current;
    }

    private void DrawCompassArrow(Vector3 worldDir, float panelX, float panelW, float centerY)
    {
        if (_arrow == null || _player == null) return;
        worldDir.y = 0f;
        if (worldDir.sqrMagnitude < 0.001f) return;
        Vector3 fwd = (_cam != null ? _cam.forward : _player.forward);
        fwd.y = 0f;
        float ang = Vector3.SignedAngle(fwd, worldDir, Vector3.up);
        Vector2 c = new Vector2(panelX + panelW - 50, centerY);
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(ang, c);
        GUI.DrawTexture(new Rect(c.x - 32, c.y - 32, 64, 64), _arrow);
        GUI.matrix = m;
    }

    private void DrawActionPrompt(string text)
    {
        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 21,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = new Color(1f, 0.95f, 0.72f);
        GUI.Box(new Rect(Screen.width * 0.5f - 300f, Screen.height - 150f, 600f, 52f), text, style);
    }

    private void EnsureQuizTextures()
    {
        if (_quizBackdropTex == null) _quizBackdropTex = MakeSolidTex(new Color(0.02f, 0.03f, 0.06f, 0.78f));
        if (_quizPanelTex == null) _quizPanelTex = MakeSolidTex(new Color(0.10f, 0.13f, 0.18f, 0.97f));
        if (_quizHeaderTex == null) _quizHeaderTex = MakeSolidTex(new Color(0.24f, 0.17f, 0.05f, 0.99f));
        if (_quizCardTex == null) _quizCardTex = MakeSolidTex(new Color(0.15f, 0.19f, 0.26f, 0.96f));
    }

    private static Texture2D MakeSolidTex(Color c)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private void DrawQuizPanel()
    {
        EnsureQuizTextures();
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _quizBackdropTex);

        int qIdx = Mathf.Clamp(_quizGoldIndex, 0, QuizQuestions.Length - 1);
        GoldQuizQuestion q = QuizQuestions[qIdx];
        int layer = qIdx / 2 + 1;
        int pts = (qIdx == goldItems.Length - 1) ? pointsPerBigGold : pointsPerNormalGold;

        float panelW = Mathf.Min(920f, Screen.width - 40f);
        float panelH = Mathf.Min(660f, Screen.height - 40f);
        float px = (Screen.width - panelW) * 0.5f;
        float py = (Screen.height - panelH) * 0.5f;

        GUI.DrawTexture(new Rect(px, py, panelW, panelH), _quizPanelTex);
        GUI.DrawTexture(new Rect(px, py, panelW, 64f), _quizHeaderTex);

        var titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 25, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle.normal.textColor = new Color(1f, 0.87f, 0.28f);
        string bigTag = (qIdx == goldItems.Length - 1) ? " (LARGEST GOLD)" : "";
        GUI.Label(new Rect(px + 14f, py + 10f, panelW - 28f, 44f),
            $"ELLIPTICAL QUIZ — GOLD {qIdx + 1}{bigTag}  |  Layer {layer} ({q.difficulty})", titleStyle);

        // Kotak dialog Bos & Soal
        float qBoxY = py + 78f;
        float qBoxH = 132f;
        GUI.DrawTexture(new Rect(px + 22f, qBoxY, panelW - 44f, qBoxH), _quizCardTex);

        var bossStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, wordWrap = true };
        bossStyle.normal.textColor = new Color(1f, 0.84f, 0.30f);
        GUI.Label(new Rect(px + 38f, qBoxY + 10f, panelW - 76f, 32f), q.bossPrompt, bossStyle);

        var questionStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true };
        questionStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(px + 38f, qBoxY + 46f, panelW - 76f, 76f), q.questionText, questionStyle);

        // 4 Pilihan Ganda (A, B, C, D)
        var optBtnStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = true };
        optBtnStyle.padding = new RectOffset(22, 22, 6, 6);
        optBtnStyle.normal.background = Texture2D.whiteTexture;
        optBtnStyle.hover.background = Texture2D.whiteTexture;

        Color prevBg = GUI.backgroundColor;
        float optStartY = qBoxY + qBoxH + 14f;
        for (int i = 0; i < q.options.Length; i++)
        {
            float rowY = optStartY + i * 62f;
            bool isSelected = (i == _quizSelectedIndex);

            if (_quizAnsweredCorrect && i == q.correctIndex)
                GUI.backgroundColor = new Color(0.20f, 0.56f, 0.28f, 1f);
            else if (_quizAnsweredWrong && isSelected)
                GUI.backgroundColor = new Color(0.58f, 0.20f, 0.20f, 1f);
            else
                GUI.backgroundColor = new Color(0.20f, 0.26f, 0.36f, 1f);

            optBtnStyle.normal.textColor = Color.white;
            optBtnStyle.hover.textColor = new Color(1f, 0.90f, 0.35f);

            if (GUI.Button(new Rect(px + 26f, rowY, panelW - 52f, 52f), q.options[i], optBtnStyle))
            {
                SubmitQuizAnswer(i);
            }
        }

        // Kotak Feedback Jawaban (Benar / Salah)
        float fbY = optStartY + q.options.Length * 62f + 10f;
        float fbH = 104f;
        GUI.DrawTexture(new Rect(px + 22f, fbY, panelW - 44f, fbH), _quizCardTex);

        var fbStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true };
        if (_quizAnsweredCorrect)
        {
            fbStyle.normal.textColor = new Color(0.52f, 1f, 0.62f);
            GUI.Label(new Rect(px + 38f, fbY + 10f, panelW - 76f, fbH - 18f),
                $"CORRECT ANSWER! (+{pts} points ready to exchange at workshop)\n{q.explanation}", fbStyle);
        }
        else if (_quizAnsweredWrong)
        {
            fbStyle.normal.textColor = new Color(1f, 0.45f, 0.45f);
            GUI.Label(new Rect(px + 38f, fbY + 10f, panelW - 76f, fbH - 18f),
                "WRONG ANSWER! Gold could not be collected.\nAnswer correctly to claim this gold!", fbStyle);
        }
        else
        {
            fbStyle.normal.textColor = new Color(0.76f, 0.90f, 1f);
            string bookTip = TambangEmas.EllipticalBookController.HasPlayerReadMaterial
                ? "Choose option A, B, C, or D (click or press keys A–D on keyboard)."
                : "Choose A, B, C, or D. (Tip: You can read the Study Book on Logistics Crate 2 at the surface!)";
            GUI.Label(new Rect(px + 38f, fbY + 14f, panelW - 76f, fbH - 22f), bookTip, fbStyle);
        }

        // Footer tombol aksi
        float footerY = py + panelH - 62f;
        var actBtnStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        actBtnStyle.normal.background = Texture2D.whiteTexture;
        actBtnStyle.hover.background = Texture2D.whiteTexture;

        if (_quizAnsweredCorrect)
        {
            GUI.backgroundColor = new Color(0.24f, 0.72f, 0.34f, 1f);
            actBtnStyle.normal.textColor = Color.white;
            actBtnStyle.hover.textColor = new Color(1f, 0.95f, 0.55f);
            if (GUI.Button(new Rect(px + (panelW - 340f) * 0.5f, footerY, 340f, 48f), "Collect Gold Now! [E]", actBtnStyle))
            {
                ConfirmQuizAndCollectGold();
            }
        }
        else
        {
            GUI.backgroundColor = new Color(0.42f, 0.22f, 0.22f, 1f);
            actBtnStyle.normal.textColor = Color.white;
            actBtnStyle.hover.textColor = new Color(1f, 0.92f, 0.55f);
            if (GUI.Button(new Rect(px + (panelW - 280f) * 0.5f, footerY, 280f, 48f), "Close For Now [Esc]", actBtnStyle))
            {
                CloseQuizPanel();
                Say("Gold not collected yet. Answer correctly to claim it!", 2.5f);
            }
        }
        GUI.backgroundColor = prevBg;
    }

    // ---------- Pembantu ----------
    private GameObject CreateUndergroundCreature(int variant)
    {
        return TambangEmas.UndergroundCreatureFactory.CreateCreature(variant);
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