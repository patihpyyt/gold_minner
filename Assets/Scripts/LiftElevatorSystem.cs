using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TambangEmas
{
    /// <summary>
    /// Mengatur interaksi tombol [E] pada tuas merah (beserta animasi tangan menarik tuas),
    /// buka/tutup pintu geser lift (mulai tertutup), peregangan kabel atas lift, serta perjalanan lift
    /// antar lantai: Permukaan (L0) -> Dasar Awal (L1) -> Tengah (L2) -> Paling Bawah (L3) -> Permukaan.
    /// </summary>
    public class LiftElevatorSystem : MonoBehaviour
    {
        [Serializable]
        public class LeverStation
        {
            public string label;
            public int floorIndex;
            public Transform consoleTransform;
            public Transform handleTransform;
            [HideInInspector] public Quaternion restRotation;
            [HideInInspector] public Vector3 localRotateAxis;
            [HideInInspector] public float pullAnimTimer;
        }

        public enum ElevatorState
        {
            IdleClosed,
            OpeningDoors,
            IdleOpenWaiting,
            ClosingDoorsToMove,
            Moving
        }

        [Header("Referensi Lift & Pintu")]
        public Transform liftCabinRoot;
        public Transform doorLeft;
        public Transform doorRight;
        public Transform topCable;
        public float cableRestLength = 3.385f;

        [Header("Pengaturan Lantai (Offset Y dari Permukaan)")]
        public float[] floorOffsets = new float[] { 0.0f, -8.21f, -16.22f, -24.25f };
        public string[] floorNames = new string[]
        {
            "Permukaan",
            "Dasar Awal (L1)",
            "Lapisan Tengah (L2)",
            "Paling Bawah (L3)"
        };

        [Header("Kecepatan & Jarak Interaksi")]
        public float interactRadius = 2.4f;
        public float doorSpeed = 1.6f;
        public float elevatorSpeed = 3.6f;
        public float cabinEnterDelay = 0.75f;

        [HideInInspector] public LeverStation[] stations = Array.Empty<LeverStation>();

        private PlayerMinerController _player;
        private Vector3 _startCabinPos;
        private Vector3 _doorLeftBakedWorldOffset;
        private Vector3 _doorRightBakedWorldOffset;
        private Vector3 _doorSlideDirWorld = Vector3.right;
        private float _closeShiftWorld = 0.37f;
        private float _openShiftWorld = -0.22f;
        private Vector3 _cableInitialScale;
        private int _cableScaleAxis = 1; // 0=x, 1=y, 2=z
        private float _topPulleyWorldY;
        private float _cabinHeightToRoof = 2.96f;
        private float _cabinFloorOffsetFromRoot = 0.0f;

        private BoxCollider _doorBlockerCollider;
        private Transform _solidFloorColliderObj;
        private ElevatorState _state = ElevatorState.IdleClosed;
        private int _currentFloor = 0;
        private int _targetFloor = 0;
        private float _doorOpenness = 0f; // 0 = tertutup rapat, 1 = terbuka lebar
        private float _insideHoldTimer = 0f;
        private bool _requireExitBeforeAutoRide = false;
        private float _leverActionLockTimer = 0f;
        private string _hudMessage = "";
        private float _hudMessageTimer = 0f;
        private bool _floorPanelOpen;
        private float _panelInputCooldownUntil;
        private Texture2D _panelBackdropTex;
        private Texture2D _panelBgTex;
        private Texture2D _panelHeaderTex;
        private Texture2D _panelRowTex;

        public static bool IsAnyPanelOpen { get; private set; }
        public int CurrentFloor => _currentFloor;
        public bool IsMoving => _state == ElevatorState.Moving || _state == ElevatorState.ClosingDoorsToMove;
        public bool IsFloorPanelOpen => _floorPanelOpen;

        private void Awake()
        {
            AutoResolveSceneReferences();
            CacheInitialTransforms();
            ApplyDoorOpenness(0f); // Pintu wajib tertutup saat game mulai
        }

        private void AutoResolveSceneReferences()
        {
            if (liftCabinRoot == null)
            {
                GameObject sk = GameObject.Find("Sketchfab_model");
                if (sk != null) liftCabinRoot = sk.transform;
            }
            if (liftCabinRoot != null)
            {
                if (doorLeft == null) doorLeft = FindDeep(liftCabinRoot, "Pintu_Lift_Kiri");
                if (doorRight == null) doorRight = FindDeep(liftCabinRoot, "Pintu_Lift_Kanan");
            }
            if (topCable == null)
            {
                GameObject cab = GameObject.Find("Kabel_Atas_Lift");
                if (cab != null) topCable = cab.transform;
            }

            if (stations == null || stations.Length == 0)
            {
                stations = new LeverStation[]
                {
                    CreateStation("Permukaan", 0, "Tuas_Lift_PosAtas", "Handle_PosAtas"),
                    CreateStation("Lantai 1", 1, "Tuas_Lift_L1", "Handle_L1"),
                    CreateStation("Lantai 2", 2, "Tuas_Lift_L2", "Handle_L2"),
                    CreateStation("Lantai 3", 3, "Tuas_Lift_L3", "Handle_L3")
                };
            }
        }

        private LeverStation CreateStation(string lbl, int idx, string consoleName, string handleName)
        {
            var st = new LeverStation { label = lbl, floorIndex = idx };
            GameObject cGo = GameObject.Find(consoleName);
            if (cGo != null)
            {
                st.consoleTransform = cGo.transform;
                st.handleTransform = FindDeep(cGo.transform, handleName);
            }
            if (st.handleTransform == null)
            {
                GameObject hGo = GameObject.Find(handleName);
                if (hGo != null) st.handleTransform = hGo.transform;
            }
            return st;
        }

        private void CacheInitialTransforms()
        {
            if (liftCabinRoot != null)
            {
                _startCabinPos = liftCabinRoot.position;

                // Ukur tinggi atap & permukaan atas lantai dalam kabin lift_liftbase_0
                Transform cabinMesh = FindDeep(liftCabinRoot, "lift_liftbase_0");
                float floorSurfaceWorldY = _startCabinPos.y;
                if (cabinMesh != null && cabinMesh.TryGetComponent<Renderer>(out var rend))
                {
                    _cabinHeightToRoof = Mathf.Max(2.5f, rend.bounds.max.y - _startCabinPos.y);
                    // Karena lift_liftbase_0 ditebalkan keluar 0.035m, lantai dalam kabin berada ~0.036m di atas min.y
                    floorSurfaceWorldY = rend.bounds.min.y + 0.036f;
                    _cabinFloorOffsetFromRoot = floorSurfaceWorldY - _startCabinPos.y;
                }

                // Buat BoxCollider lantai yang tebal (0.55m) agar karakter tidak pernah tembus saat berjalan/naik-turun
                Transform floorColT = liftCabinRoot.Find("Lift_Floor_Solid_Collider");
                if (floorColT == null)
                {
                    var floorGo = new GameObject("Lift_Floor_Solid_Collider");
                    floorGo.transform.SetParent(liftCabinRoot, false);
                    floorColT = floorGo.transform;
                }
                _solidFloorColliderObj = floorColT;
                floorColT.position = new Vector3(_startCabinPos.x, floorSurfaceWorldY - 0.275f, _startCabinPos.z);
                floorColT.rotation = Quaternion.identity;
                Vector3 cls = liftCabinRoot.lossyScale;
                floorColT.localScale = new Vector3(
                    1f / Mathf.Max(0.01f, Mathf.Abs(cls.x)),
                    1f / Mathf.Max(0.01f, Mathf.Abs(cls.y)),
                    1f / Mathf.Max(0.01f, Mathf.Abs(cls.z)));
                var floorBox = floorColT.GetComponent<BoxCollider>();
                if (floorBox == null) floorBox = floorColT.gameObject.AddComponent<BoxCollider>();
                floorBox.center = Vector3.zero;
                floorBox.size = new Vector3(2.38f, 0.55f, 2.38f);

                // Pastikan blocker fisik pintu tersedia agar player tidak menembus saat tertutup
                Transform blockerT = liftCabinRoot.Find("Door_Blocker_Runtime");
                if (blockerT == null)
                {
                    var blockerGo = new GameObject("Door_Blocker_Runtime");
                    blockerGo.transform.SetParent(liftCabinRoot, false);
                    blockerT = blockerGo.transform;
                }
                _doorBlockerCollider = blockerT.GetComponent<BoxCollider>();
                if (_doorBlockerCollider == null) _doorBlockerCollider = blockerT.gameObject.AddComponent<BoxCollider>();
            }

            if (doorLeft != null && doorRight != null && liftCabinRoot != null)
            {
                _doorLeftBakedWorldOffset = doorLeft.position - _startCabinPos;
                _doorRightBakedWorldOffset = doorRight.position - _startCabinPos;

                Vector3 worldBetween = doorRight.position - doorLeft.position;
                worldBetween.y = 0f;
                float centerDist = worldBetween.magnitude;
                _doorSlideDirWorld = centerDist > 0.001f ? (worldBetween / centerDist) : Vector3.right;

                // Hitung jarak geser tepat dalam meter dunia agar kedua daun pintu bertemu rapat (+2 cm overlap)
                float halfWidthSum = 0.986f;
                if (doorLeft.TryGetComponent<Renderer>(out var lr) && doorRight.TryGetComponent<Renderer>(out var rr))
                {
                    Vector3 axisAbs = new Vector3(Mathf.Abs(_doorSlideDirWorld.x), 0f, Mathf.Abs(_doorSlideDirWorld.z));
                    float wL = Vector3.Dot(lr.bounds.size, axisAbs);
                    float wR = Vector3.Dot(rr.bounds.size, axisAbs);
                    halfWidthSum = 0.5f * (wL + wR);
                }
                _closeShiftWorld = Mathf.Max(0.32f, 0.5f * (centerDist - halfWidthSum) + 0.02f);
                _openShiftWorld = -0.22f;

                if (_doorBlockerCollider != null)
                {
                    Vector3 midWorld = 0.5f * (doorLeft.position + doorRight.position);
                    _doorBlockerCollider.transform.position = midWorld;
                    _doorBlockerCollider.transform.rotation = Quaternion.LookRotation(
                        Vector3.Cross(Vector3.up, _doorSlideDirWorld), Vector3.up);
                    Vector3 ls = liftCabinRoot.lossyScale;
                    _doorBlockerCollider.transform.localScale = new Vector3(
                        1f / Mathf.Max(0.01f, Mathf.Abs(ls.x)),
                        1f / Mathf.Max(0.01f, Mathf.Abs(ls.y)),
                        1f / Mathf.Max(0.01f, Mathf.Abs(ls.z)));
                    _doorBlockerCollider.center = Vector3.zero;
                    _doorBlockerCollider.size = new Vector3(2.2f, 2.3f, 0.20f);
                }
            }

            if (topCable != null)
            {
                _cableInitialScale = topCable.localScale;
                _topPulleyWorldY = topCable.position.y;
                if (topCable.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    Vector3 sz = mf.sharedMesh.bounds.size;
                    if (sz.x >= sz.y && sz.x >= sz.z) _cableScaleAxis = 0;
                    else if (sz.y >= sz.x && sz.y >= sz.z) _cableScaleAxis = 1;
                    else _cableScaleAxis = 2;

                    float meshLen = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                    float worldScale = _cableScaleAxis == 0 ? topCable.lossyScale.x : (_cableScaleAxis == 1 ? topCable.lossyScale.y : topCable.lossyScale.z);
                    if (meshLen * worldScale > 0.5f) cableRestLength = meshLen * worldScale;
                }
                UpdateCableLength();
            }

            if (stations != null)
            {
                foreach (var st in stations)
                {
                    if (st == null || st.handleTransform == null) continue;
                    st.restRotation = st.handleTransform.localRotation;

                    // Tentukan sumbu rotasi lokal dan pastikan sudut positif mengayunkan gagang ke BAWAH (worldY < 0)
                    Vector3 worldAxis = Vector3.right;
                    if (st.handleTransform.TryGetComponent<Renderer>(out var hRend))
                    {
                        Vector3 toGripFull = hRend.bounds.center - st.handleTransform.position;
                        Vector3 toGripHoriz = new Vector3(toGripFull.x, 0f, toGripFull.z);
                        if (toGripHoriz.sqrMagnitude > 0.0001f)
                        {
                            worldAxis = Vector3.Cross(Vector3.up, toGripHoriz.normalized).normalized;
                            Vector3 rotatedGrip = Quaternion.AngleAxis(45f, worldAxis) * toGripFull;
                            if (rotatedGrip.y > toGripFull.y)
                            {
                                worldAxis = -worldAxis;
                            }
                        }
                    }
                    st.localRotateAxis = st.handleTransform.parent != null
                        ? st.handleTransform.parent.InverseTransformDirection(worldAxis).normalized
                        : worldAxis;
                }
            }
        }

        private void Start()
        {
            IsAnyPanelOpen = false;
            _player = FindFirstObjectByType<PlayerMinerController>();
            ShowHud("Pintu lift tertutup. Dekati tuas merah dan tekan [E] untuk membuka.", 4.5f);
        }

        private void OnDestroy()
        {
            if (_floorPanelOpen) SetFloorPanelOpen(false, false);
            if (_panelBackdropTex != null) Destroy(_panelBackdropTex);
            if (_panelBgTex != null) Destroy(_panelBgTex);
            if (_panelHeaderTex != null) Destroy(_panelHeaderTex);
            if (_panelRowTex != null) Destroy(_panelRowTex);
        }

        public void TeleportLiftToFloor(int floorIdx)
        {
            if (floorOffsets == null || floorOffsets.Length == 0 || liftCabinRoot == null) return;
            _currentFloor = Mathf.Clamp(floorIdx, 0, floorOffsets.Length - 1);
            _targetFloor = _currentFloor;
            _state = ElevatorState.IdleClosed;
            _doorOpenness = 0f;
            Vector3 p = liftCabinRoot.position;
            liftCabinRoot.position = new Vector3(p.x, _startCabinPos.y + floorOffsets[_currentFloor], p.z);
            ApplyDoorOpenness(0f);
            UpdateCableLength();
            Physics.SyncTransforms();
        }

        private void Update()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_player == null) _player = FindFirstObjectByType<PlayerMinerController>();
            if (_hudMessageTimer > 0f) _hudMessageTimer -= Time.deltaTime;
            if (_leverActionLockTimer > 0f) _leverActionLockTimer -= Time.deltaTime;

            UpdateLeverAnimations();
            if (_floorPanelOpen)
            {
                HandleFloorPanelShortcuts();
            }
            else
            {
                HandleInputE();
            }
            UpdateStateMachine();
            UpdateCableLength();
        }

        private void LateUpdate()
        {
            // Jaga karakter tidak pernah tembus lantai kabin ketika berdiri atau bergerak di dalam lift
            if (_player != null && liftCabinRoot != null && IsPlayerInsideCabin())
            {
                float floorY = liftCabinRoot.position.y + _cabinFloorOffsetFromRoot;
                if (_state == ElevatorState.Moving || _player.transform.position.y < floorY - 0.015f)
                {
                    _player.KeepOnLiftFloor(floorY, _state == ElevatorState.Moving, liftCabinRoot.position, 0.85f);
                }
            }
        }

        private LeverStation GetNearestLever()
        {
            if (_player == null || stations == null) return null;
            LeverStation best = null;
            float bestDist = float.MaxValue;
            Vector3 pPos = _player.transform.position;

            foreach (var st in stations)
            {
                if (st == null || st.consoleTransform == null) continue;
                Vector3 d = st.consoleTransform.position - pPos;
                float dy = Mathf.Abs(d.y);
                d.y = 0f;
                float horizDist = d.magnitude;
                if (horizDist <= interactRadius && dy <= 2.4f && horizDist < bestDist)
                {
                    bestDist = horizDist;
                    best = st;
                }
            }
            return best;
        }

        private bool IsPlayerInsideCabin()
        {
            if (_player == null || liftCabinRoot == null) return false;
            Vector3 p = _player.transform.position;
            Vector3 c = liftCabinRoot.position;
            float dx = Mathf.Abs(p.x - c.x);
            float dz = Mathf.Abs(p.z - c.z);
            float dy = p.y - c.y;
            return dx <= 0.90f && dz <= 0.92f && dy >= -0.25f && dy <= 2.25f;
        }

        private void HandleInputE()
        {
            if (BossNpcController.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen) return;
            if (Time.unscaledTime < _panelInputCooldownUntil) return;

            var kb = Keyboard.current;
            if (kb == null || !kb.eKey.wasPressedThisFrame) return;
            if (_leverActionLockTimer > 0f) return;

            // Jika karakter sudah berada di dalam kabin terbuka, tekan [E] membuka panel pilih lantai
            if (_state == ElevatorState.IdleOpenWaiting && IsPlayerInsideCabin())
            {
                SetFloorPanelOpen(true);
                return;
            }

            LeverStation nearLever = GetNearestLever();
            if (nearLever != null)
            {
                TriggerLeverPull(nearLever);
            }
        }

        private void TriggerLeverPull(LeverStation st)
        {
            if (_state == ElevatorState.Moving || _state == ElevatorState.ClosingDoorsToMove) return;

            st.pullAnimTimer = 0.95f;
            _leverActionLockTimer = 0.90f;

            if (_player != null && st.handleTransform != null)
            {
                _player.PlayLeverPull(st.handleTransform, 0.85f);
            }

            // Jika lift berada di lantai lain -> panggil lift datang ke lantai tuas ini lalu buka pintu!
            if (_currentFloor != st.floorIndex)
            {
                _requireExitBeforeAutoRide = false;
                StartMoveToFloor(st.floorIndex);
                ShowHud($"Memanggil lift ke {floorNames[st.floorIndex]}...", 2.5f);
                return;
            }

            // Jika lift di lantai yang sama & pintu tertutup -> buka pintu lift!
            if (_state == ElevatorState.IdleClosed)
            {
                _state = ElevatorState.OpeningDoors;
                _requireExitBeforeAutoRide = false;
                ShowHud("Tuas ditarik! Pintu lift terbuka — masuk ke dalam lift untuk memilih lantai.", 3.5f);
            }
            else if (_state == ElevatorState.IdleOpenWaiting)
            {
                if (IsPlayerInsideCabin())
                {
                    SetFloorPanelOpen(true);
                }
                else
                {
                    ShowHud("Pintu sudah terbuka — masuk ke kabin lift untuk memilih lantai tujuan.", 2.5f);
                }
            }
        }

        private void StartMoveToFloor(int floorIdx)
        {
            _targetFloor = Mathf.Clamp(floorIdx, 0, floorOffsets.Length - 1);
            _insideHoldTimer = 0f;
            if (_floorPanelOpen) SetFloorPanelOpen(false, false);
            _state = ElevatorState.ClosingDoorsToMove;
        }

        private void UpdateStateMachine()
        {
            bool playerInside = IsPlayerInsideCabin();
            if (!playerInside)
            {
                _requireExitBeforeAutoRide = false;
                _insideHoldTimer = 0f;
            }

            switch (_state)
            {
                case ElevatorState.IdleClosed:
                    SetPlayerRiding(false);
                    break;

                case ElevatorState.OpeningDoors:
                    SetPlayerRiding(false);
                    _doorOpenness = Mathf.MoveTowards(_doorOpenness, 1f, doorSpeed * Time.deltaTime);
                    ApplyDoorOpenness(_doorOpenness);
                    if (_doorOpenness >= 0.999f)
                    {
                        _doorOpenness = 1f;
                        _state = ElevatorState.IdleOpenWaiting;
                    }
                    break;

                case ElevatorState.IdleOpenWaiting:
                    SetPlayerRiding(false);
                    if (!_floorPanelOpen && playerInside && !_requireExitBeforeAutoRide)
                    {
                        _insideHoldTimer += Time.deltaTime;
                        if (_insideHoldTimer >= Mathf.Min(cabinEnterDelay, 0.35f))
                        {
                            SetFloorPanelOpen(true);
                        }
                    }
                    break;

                case ElevatorState.ClosingDoorsToMove:
                    SetPlayerRiding(playerInside);
                    _doorOpenness = Mathf.MoveTowards(_doorOpenness, 0f, doorSpeed * Time.deltaTime);
                    ApplyDoorOpenness(_doorOpenness);
                    if (_doorOpenness <= 0.001f)
                    {
                        _doorOpenness = 0f;
                        _state = ElevatorState.Moving;
                        string destName = floorNames[_targetFloor];
                        ShowHud($"Lift bergerak menuju {destName}...", 3.0f);
                    }
                    break;

                case ElevatorState.Moving:
                    float targetY = _startCabinPos.y + floorOffsets[_targetFloor];
                    Vector3 curPos = liftCabinRoot.position;
                    float nextY = Mathf.MoveTowards(curPos.y, targetY, elevatorSpeed * Time.deltaTime);
                    float deltaY = nextY - curPos.y;

                    bool riderInside = IsPlayerInsideCabin();
                    liftCabinRoot.position = new Vector3(curPos.x, nextY, curPos.z);
                    Physics.SyncTransforms();

                    SetPlayerRiding(riderInside);
                    if (riderInside && _player != null && Mathf.Abs(deltaY) > 0.00001f)
                    {
                        _player.MoveWithLift(new Vector3(0f, deltaY, 0f));
                    }

                    if (Mathf.Abs(nextY - targetY) <= 0.002f)
                    {
                        liftCabinRoot.position = new Vector3(curPos.x, targetY, curPos.z);
                        _currentFloor = _targetFloor;
                        SetPlayerRiding(false);
                        _requireExitBeforeAutoRide = riderInside;
                        _state = ElevatorState.OpeningDoors;

                        ShowHud($"Tiba di {floorNames[_currentFloor]}. Masuk lagi / tekan [E] di dalam lift untuk memilih lantai.", 4.0f);
                    }
                    break;
            }
        }

        private void SetFloorPanelOpen(bool open, bool markExitRequiredOnCancel = true)
        {
            _floorPanelOpen = open;
            IsAnyPanelOpen = open;
            _panelInputCooldownUntil = Time.unscaledTime + 0.20f;
            _insideHoldTimer = 0f;

            if (!open && markExitRequiredOnCancel && IsPlayerInsideCabin())
            {
                _requireExitBeforeAutoRide = true;
            }

            if (_player != null)
            {
                _player.SetInputBlocked(open);
            }
        }

        private void HandleFloorPanelShortcuts()
        {
            if (Time.unscaledTime < _panelInputCooldownUntil) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
            {
                SetFloorPanelOpen(false, true);
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SelectFloorFromPanel(0);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SelectFloorFromPanel(1);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SelectFloorFromPanel(2);
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SelectFloorFromPanel(3);
        }

        private void SelectFloorFromPanel(int floorIdx)
        {
            if (floorIdx < 0 || floorIdx >= floorOffsets.Length) return;
            if (floorIdx == _currentFloor)
            {
                SetFloorPanelOpen(false, true);
                ShowHud($"Lift sudah berada di {floorNames[_currentFloor]}.", 2.5f);
                return;
            }
            SetFloorPanelOpen(false, false);
            StartMoveToFloor(floorIdx);
        }

        private void SetPlayerRiding(bool riding)
        {
            if (_player != null)
            {
                _player.SetRidingLift(riding);
            }
        }

        private void ApplyDoorOpenness(float t)
        {
            if (doorLeft == null || doorRight == null || liftCabinRoot == null) return;

            // Geser dalam meter dunia agar tertutup rapat tanpa celah (0 = tertutup rapat, 1 = terbuka lebar)
            float shiftWorld = Mathf.Lerp(_closeShiftWorld, _openShiftWorld, Mathf.Clamp01(t));
            Vector3 cabinPos = liftCabinRoot.position;
            doorLeft.position = cabinPos + _doorLeftBakedWorldOffset + _doorSlideDirWorld * shiftWorld;
            doorRight.position = cabinPos + _doorRightBakedWorldOffset - _doorSlideDirWorld * shiftWorld;

            if (_doorBlockerCollider != null)
            {
                _doorBlockerCollider.enabled = (t < 0.75f);
            }
            Physics.SyncTransforms();
        }

        private void UpdateLeverAnimations()
        {
            if (stations == null) return;
            foreach (var st in stations)
            {
                if (st == null || st.handleTransform == null) continue;
                if (st.pullAnimTimer > 0f)
                {
                    st.pullAnimTimer = Mathf.Max(0f, st.pullAnimTimer - Time.deltaTime);
                    float norm = 1f - (st.pullAnimTimer / 0.95f);
                    // Tarik ke bawah (0..0.40 -> 60 deg), tahan sebentar, kembali ke atas (0.65..1.0 -> 0 deg)
                    float angleFactor = norm < 0.40f
                        ? Mathf.SmoothStep(0f, 1f, norm / 0.40f)
                        : (norm > 0.65f ? Mathf.SmoothStep(1f, 0f, (norm - 0.65f) / 0.35f) : 1f);
                    Quaternion swing = Quaternion.AngleAxis(60f * angleFactor, st.localRotateAxis);
                    st.handleTransform.localRotation = swing * st.restRotation;
                }
                else
                {
                    st.handleTransform.localRotation = st.restRotation;
                }
            }
        }

        private void UpdateCableLength()
        {
            if (topCable == null || liftCabinRoot == null) return;
            float roofY = liftCabinRoot.position.y + _cabinHeightToRoof;
            float desiredLen = Mathf.Max(0.4f, _topPulleyWorldY - roofY);
            float factor = desiredLen / Mathf.Max(0.1f, cableRestLength);

            Vector3 scl = _cableInitialScale;
            if (_cableScaleAxis == 0) scl.x *= factor;
            else if (_cableScaleAxis == 1) scl.y *= factor;
            else scl.z *= factor;
            topCable.localScale = scl;
        }

        private void ShowHud(string msg, float duration)
        {
            _hudMessage = msg;
            _hudMessageTimer = duration;
        }

        private void EnsurePanelTextures()
        {
            if (_panelBackdropTex == null) _panelBackdropTex = MakeSolidTex(new Color(0.03f, 0.04f, 0.06f, 0.72f));
            if (_panelBgTex == null) _panelBgTex = MakeSolidTex(new Color(0.11f, 0.13f, 0.17f, 0.96f));
            if (_panelHeaderTex == null) _panelHeaderTex = MakeSolidTex(new Color(0.22f, 0.17f, 0.06f, 0.98f));
            if (_panelRowTex == null) _panelRowTex = MakeSolidTex(new Color(0.17f, 0.21f, 0.27f, 0.96f));
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (BossNpcController.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen) return;

            if (_floorPanelOpen)
            {
                DrawFloorSelectPanel();
                return;
            }

            GUIStyle pillStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            pillStyle.normal.textColor = new Color(1f, 0.95f, 0.78f);

            // Indikator lantai di pojok kiri atas
            GUI.Box(new Rect(18, 18, 290, 36), $"Lift: {floorNames[_currentFloor]}", pillStyle);

            // Prompt interaktif [E] dekat tuas atau di dalam lift
            LeverStation near = GetNearestLever();
            if (near != null && _state != ElevatorState.Moving && _state != ElevatorState.ClosingDoorsToMove)
            {
                string actText = _currentFloor != near.floorIndex
                    ? $"[E] Panggil Lift ke {near.label}"
                    : (_state == ElevatorState.IdleClosed ? "[E] Tarik Tuas Merah (Buka Lift)" : "[E] Pintu Terbuka — Masuk Kabin");
                GUI.Box(new Rect(Screen.width * 0.5f - 200f, Screen.height - 95f, 400f, 40f), actText, pillStyle);
            }
            else if (_state == ElevatorState.IdleOpenWaiting && IsPlayerInsideCabin() && _requireExitBeforeAutoRide)
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 250f, Screen.height - 95f, 500f, 40f),
                    "[E] Buka Panel Pilih Lantai (atau keluar dari lift)", pillStyle);
            }
            else if (_hudMessageTimer > 0f && !string.IsNullOrEmpty(_hudMessage))
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 280f, Screen.height - 95f, 560f, 40f), _hudMessage, pillStyle);
            }
        }

        private void DrawFloorSelectPanel()
        {
            EnsurePanelTextures();
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _panelBackdropTex);

            float panelW = Mathf.Min(500f, Screen.width - 48f);
            float panelH = 420f;
            float px = (Screen.width - panelW) * 0.5f;
            float py = (Screen.height - panelH) * 0.5f;

            GUI.DrawTexture(new Rect(px, py, panelW, panelH), _panelBgTex);
            GUI.DrawTexture(new Rect(px, py, panelW, 54f), _panelHeaderTex);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(1f, 0.85f, 0.25f);
            GUI.Label(new Rect(px + 12f, py + 7f, panelW - 24f, 40f),
                "PANEL LIFT — PILIH LANTAI TUJUAN", titleStyle);

            var subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            subStyle.normal.textColor = new Color(0.85f, 0.93f, 1f);
            GUI.Label(new Rect(px + 16f, py + 64f, panelW - 32f, 26f),
                $"Posisi Saat Ini: {floorNames[_currentFloor]}", subStyle);

            string[] floorDescriptions =
            {
                "[1]  Permukaan (L0) — Pos Mandor, Kantor & Bengkel",
                "[2]  Lapisan 1 (L1) — Tambang Atas (-8 m)",
                "[3]  Lapisan 2 (L2) — Tambang Tengah (-16 m)",
                "[4]  Lapisan 3 (L3) — Tambang Bawah (-24 m)"
            };

            var btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            btnStyle.padding = new RectOffset(16, 16, 6, 6);
            btnStyle.normal.background = Texture2D.whiteTexture;
            btnStyle.hover.background = Texture2D.whiteTexture;

            Color prevBg = GUI.backgroundColor;
            int count = Mathf.Min(floorOffsets.Length, floorNames.Length);
            for (int i = 0; i < count; i++)
            {
                float rowY = py + 102f + i * 58f;
                bool isCurrent = (i == _currentFloor);
                string label = i < floorDescriptions.Length ? floorDescriptions[i] : $"[{i + 1}]  {floorNames[i]}";
                if (isCurrent) label += "  (Di Sini)";

                GUI.backgroundColor = isCurrent
                    ? new Color(0.24f, 0.45f, 0.30f, 1f)
                    : new Color(0.20f, 0.26f, 0.35f, 1f);
                btnStyle.normal.textColor = isCurrent ? new Color(0.82f, 1f, 0.85f) : Color.white;
                btnStyle.hover.textColor = new Color(1f, 0.90f, 0.35f);

                if (GUI.Button(new Rect(px + 24f, rowY, panelW - 48f, 46f), label, btnStyle))
                {
                    SelectFloorFromPanel(i);
                }
            }

            var hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            hintStyle.normal.textColor = new Color(0.82f, 0.86f, 0.92f);
            GUI.Label(new Rect(px + 16f, py + 340f, panelW - 32f, 22f),
                "Klik tombol lantai atau tekan angka [1]–[4] di keyboard", hintStyle);

            var cancelStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            cancelStyle.normal.background = Texture2D.whiteTexture;
            cancelStyle.hover.background = Texture2D.whiteTexture;
            cancelStyle.normal.textColor = Color.white;
            cancelStyle.hover.textColor = new Color(1f, 0.92f, 0.55f);

            GUI.backgroundColor = new Color(0.45f, 0.22f, 0.22f, 1f);
            if (GUI.Button(new Rect(px + (panelW - 220f) * 0.5f, py + 368f, 220f, 38f), "Tutup / Batal [E / Esc]", cancelStyle))
            {
                SetFloorPanelOpen(false, true);
            }
            GUI.backgroundColor = prevBg;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                Transform res = FindDeep(c, name);
                if (res != null) return res;
            }
            return null;
        }
    }
}
