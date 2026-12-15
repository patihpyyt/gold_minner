using UnityEngine;
using UnityEngine.InputSystem;

namespace TambangEmas
{
    /// <summary>
    /// Mengelola NPC Bos Mandor (gabungan Karakter_Bos_Mandor_NPC + Object_49..Object_73):
    /// animasi hidup (bernapas, menoleh, melambai, gestur bicara, patroli kecil di sekitar pos),
    /// orientasi menghadap pemain, interaksi tombol [E], dan Panel Instruksi permainan.
    /// </summary>
    public class BossNpcController : MonoBehaviour
    {
        public static bool IsAnyPanelOpen { get; private set; }

        [Header("Identitas & Interaksi NPC")]
        public string npcDisplayName = "Mine Foreman Boss";
        public float interactRadius = 2.35f;
        public float awarenessRadius = 6.0f;
        public float labelVisibleRadius = 8.5f;
        public float maxHeightDiff = 2.5f;
        public bool facePlayerWhenNearby = true;
        public float turnSpeed = 5.5f;

        [Header("Gerakan Hidup NPC (Idle, Lambaian, Gestur & Patroli)")]
        public bool enableLifelikeAnimation = true;
        public bool enableSmallPatrol = true;
        public float patrolRadius = 1.15f;
        public float patrolWalkSpeed = 1.05f;
        public float waveCooldown = 16f;

        private PlayerMinerController _player;
        private GoldDigManager _goldManager;
        private PickaxePickup _pickaxePickup;
        private EllipticalBookController _bookController;
        private Camera _cam;

        private bool _inRange;
        private bool _panelOpen;
        private float _ignoreInputUntil;

        // Skeleton bones untuk animasi prosedural Bos_Mandor_NPC
        private Transform _hips, _spine, _spine1, _spine2, _neck, _head;
        private Transform _leftShoulder, _leftArm, _leftForeArm, _leftHand;
        private Transform _rightShoulder, _rightArm, _rightForeArm, _rightHand;
        private Transform _leftUpLeg, _leftLeg, _rightUpLeg, _rightLeg;

        private Transform[] _animBones;
        private Quaternion[] _restLocalRots;
        private Vector3 _hipsRestLocalPos;
        private bool _bonesReady;

        // State perilaku hidup NPC
        private Vector3 _homePos;
        private float _groundOffsetY;
        private Vector3 _patrolTarget;
        private bool _isWalking;
        private float _patrolWaitTimer;
        private float _walkCycle;
        private float _walkBlend;
        private float _animTime;
        private float _waveTimer;
        private float _nextWaveAllowedTime;
        private bool _wasPlayerNearForWave;
        private int _patrolStepIndex;
        private float _headYawCur;
        private float _headPitchCur;
        private float _talkBlend;
        private int _groundMask;

        private Texture2D _backdropTex;
        private Texture2D _panelTex;
        private Texture2D _headerTex;
        private Texture2D _cardTex;
        private Texture2D _btnTex;

        public bool IsPanelOpen => _panelOpen;

        private void Awake()
        {
            EnsureTextures();
            _groundMask = ~(1 << 2);
        }

        private void Start()
        {
            IsAnyPanelOpen = false;
            _player = FindAnyObjectByType<PlayerMinerController>();
            _goldManager = FindAnyObjectByType<GoldDigManager>();
            _pickaxePickup = FindAnyObjectByType<PickaxePickup>();
            _cam = Camera.main;

            EnsureUnifiedBosParts();
            CacheBones();
            if (npcDisplayName == "Bos Mandor Tambang") npcDisplayName = "Mine Foreman Boss";

            _homePos = transform.position;
            if (Physics.Raycast(_homePos + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3.0f, _groundMask, QueryTriggerInteraction.Ignore))
                _groundOffsetY = Mathf.Clamp(_homePos.y - hit.point.y, 0f, 0.22f);
            else
                _groundOffsetY = 0f;

            _patrolTarget = _homePos;
            _patrolWaitTimer = 2.8f;

            if (_player != null)
            {
                Vector3 toPlayer = _player.transform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }
        }

        private void OnDestroy()
        {
            if (_panelOpen) SetPanelOpen(false);
            if (_backdropTex != null) Destroy(_backdropTex);
            if (_panelTex != null) Destroy(_panelTex);
            if (_headerTex != null) Destroy(_headerTex);
            if (_cardTex != null) Destroy(_cardTex);
            if (_btnTex != null) Destroy(_btnTex);
        }

        private void EnsureUnifiedBosParts()
        {
            for (int n = 49; n <= 73; n++)
            {
                var part = GameObject.Find("Object_" + n);
                if (part != null && !part.transform.IsChildOf(transform))
                {
                    part.transform.SetParent(transform, true);
                }
            }
        }

        private void CacheBones()
        {
            _hips = FindDeep(transform, "hips_1");
            _spine = FindDeep(transform, "spine_3");
            _spine1 = FindDeep(transform, "spine1_8");
            _spine2 = FindDeep(transform, "spine2_9");
            _neck = FindDeep(transform, "neck_12");
            _head = FindDeep(transform, "head_37");

            _leftShoulder = FindDeep(transform, "leftshoulder_10");
            _leftArm = FindDeep(transform, "leftarm_13");
            _leftForeArm = FindDeep(transform, "leftforearm_14");
            _leftHand = FindDeep(transform, "lefthand_15");

            _rightShoulder = FindDeep(transform, "rightshoulder_11");
            _rightArm = FindDeep(transform, "rightarm_25");
            _rightForeArm = FindDeep(transform, "rightforearm_26");
            _rightHand = FindDeep(transform, "righthand_27");

            _leftUpLeg = FindDeep(transform, "leftupleg_2");
            _leftLeg = FindDeep(transform, "leftleg_5");
            _rightUpLeg = FindDeep(transform, "rightupleg_4");
            _rightLeg = FindDeep(transform, "rightleg_39");

            _animBones = new[]
            {
                _hips, _spine, _spine1, _spine2, _neck, _head,
                _leftShoulder, _leftArm, _leftForeArm, _leftHand,
                _rightShoulder, _rightArm, _rightForeArm, _rightHand,
                _leftUpLeg, _leftLeg, _rightUpLeg, _rightLeg
            };

            _restLocalRots = new Quaternion[_animBones.Length];
            for (int i = 0; i < _animBones.Length; i++)
            {
                if (_animBones[i] != null)
                    _restLocalRots[i] = _animBones[i].localRotation;
            }

            if (_hips != null) _hipsRestLocalPos = _hips.localPosition;
            _bonesReady = _hips != null && _head != null && _leftArm != null && _rightArm != null;
        }

        private static Transform FindDeep(Transform root, string exactName)
        {
            if (root.name == exactName) return root;
            foreach (Transform c in root)
            {
                var found = FindDeep(c, exactName);
                if (found != null) return found;
            }
            return null;
        }

        private void EnsureTextures()
        {
            if (_backdropTex == null) _backdropTex = MakeTex(new Color(0.03f, 0.04f, 0.06f, 0.72f));
            if (_panelTex == null) _panelTex = MakeTex(new Color(0.11f, 0.13f, 0.17f, 0.96f));
            if (_headerTex == null) _headerTex = MakeTex(new Color(0.22f, 0.17f, 0.06f, 0.98f));
            if (_cardTex == null) _cardTex = MakeTex(new Color(0.16f, 0.19f, 0.24f, 0.95f));
            if (_btnTex == null) _btnTex = MakeTex(new Color(0.84f, 0.62f, 0.14f, 1f));
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void Update()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            _animTime += Time.deltaTime;
            if (_waveTimer > 0f) _waveTimer = Mathf.Max(0f, _waveTimer - Time.deltaTime);

            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerMinerController>();
                if (_player == null) return;
            }
            if (_goldManager == null) _goldManager = FindAnyObjectByType<GoldDigManager>();
            if (_pickaxePickup == null) _pickaxePickup = FindAnyObjectByType<PickaxePickup>();
            if (_bookController == null) _bookController = FindAnyObjectByType<EllipticalBookController>();
            if (_cam == null) _cam = Camera.main;

            Vector3 p = _player.transform.position;
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(transform.position.x, transform.position.z));
            float vert = Mathf.Abs(p.y - transform.position.y);

            bool otherTakingPriority = (_pickaxePickup != null && _pickaxePickup.IsPlayerInRange)
                                    || (_bookController != null && _bookController.IsPlayerInRange);
            bool otherPanelOpen = LiftElevatorSystem.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen;
            _inRange = !otherPanelOpen && !otherTakingPriority && horiz <= interactRadius && vert <= maxHeightDiff;
            bool playerAware = horiz <= awarenessRadius && vert <= maxHeightDiff;

            // Lambaian sapaan ramah saat pemain baru mendekat
            bool inWaveZone = horiz <= 4.4f && vert <= maxHeightDiff;
            if (inWaveZone && !_wasPlayerNearForWave && !_panelOpen && Time.time >= _nextWaveAllowedTime)
            {
                _waveTimer = 1.65f;
                _nextWaveAllowedTime = Time.time + waveCooldown;
            }
            _wasPlayerNearForWave = inWaveZone;

            UpdateMovementAndFacing(p, playerAware);

            var kb = Keyboard.current;
            if (kb == null || Time.unscaledTime < _ignoreInputUntil) return;

            if (_panelOpen)
            {
                if (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                {
                    SetPanelOpen(false);
                }
            }
            else if (_inRange && kb.eKey.wasPressedThisFrame)
            {
                SetPanelOpen(true);
            }
        }

        private void UpdateMovementAndFacing(Vector3 playerPos, bool playerAware)
        {
            // Saat panel terbuka atau pemain dekat, Bos berhenti patroli & menghadap pemain
            if (_panelOpen || playerAware || !enableSmallPatrol)
            {
                _isWalking = false;
                if (facePlayerWhenNearby && (playerAware || _panelOpen))
                {
                    Vector3 dir = playerPos - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
                    }
                }
            }
            else
            {
                if (_isWalking)
                {
                    Vector3 flatCur = new Vector3(transform.position.x, 0f, transform.position.z);
                    Vector3 flatDst = new Vector3(_patrolTarget.x, 0f, _patrolTarget.z);
                    Vector3 toDst = flatDst - flatCur;
                    float dist = toDst.magnitude;

                    if (dist <= 0.12f)
                    {
                        _isWalking = false;
                        _patrolWaitTimer = Random.Range(3.5f, 5.8f);
                    }
                    else
                    {
                        Vector3 dir = toDst / dist;
                        Quaternion lookRot = Quaternion.LookRotation(dir, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.deltaTime * 5.0f);

                        Vector3 step = dir * (patrolWalkSpeed * Time.deltaTime);
                        Vector3 nextPos = transform.position + step;

                        // Pastikan tidak menabrak peti/dinding/pemain (abaikan collider milik Bos sendiri) dan tetap di atas tanah yang valid
                        bool blocked = false;
                        foreach (var hitInfo in Physics.SphereCastAll(transform.position + Vector3.up * 0.9f, 0.34f, dir, step.magnitude + 0.35f, _groundMask, QueryTriggerInteraction.Ignore))
                        {
                            if (hitInfo.collider != null && !hitInfo.collider.transform.IsChildOf(transform))
                            {
                                blocked = true;
                                break;
                            }
                        }
                        if (!blocked && Physics.Raycast(nextPos + Vector3.up * 1.2f, Vector3.down, out RaycastHit groundHit, 2.5f, _groundMask, QueryTriggerInteraction.Ignore))
                        {
                            float nextY = groundHit.point.y + _groundOffsetY;
                            if (Mathf.Abs(nextY - _homePos.y) <= 0.45f)
                            {
                                transform.position = new Vector3(nextPos.x, nextY, nextPos.z);
                            }
                            else
                            {
                                _isWalking = false;
                                _patrolWaitTimer = 3.0f;
                            }
                        }
                        else
                        {
                            _isWalking = false;
                            _patrolWaitTimer = 3.0f;
                        }
                    }
                }
                else
                {
                    _patrolWaitTimer -= Time.deltaTime;
                    if (_patrolWaitTimer <= 0f)
                    {
                        PickNextPatrolPoint();
                    }
                }
            }

            _walkBlend = Mathf.MoveTowards(_walkBlend, _isWalking ? 1f : 0f, Time.deltaTime * 5.0f);
            if (_walkBlend > 0.01f)
            {
                _walkCycle += Time.deltaTime * (patrolWalkSpeed * 5.4f);
            }
        }

        private void PickNextPatrolPoint()
        {
            // Pola jalan bolak-balik santai di area datar depan pos mandor
            Vector3[] offsets =
            {
                new Vector3(0.0f, 0f, 0.0f),
                new Vector3(-0.65f, 0f, -0.55f),
                new Vector3(0.55f, 0f, -0.45f),
                new Vector3(-0.50f, 0f, 0.55f)
            };

            _patrolStepIndex = (_patrolStepIndex + 1) % offsets.Length;
            Vector3 cand = _homePos + Vector3.ClampMagnitude(offsets[_patrolStepIndex], patrolRadius);
            if (Vector2.Distance(new Vector2(cand.x, cand.z), new Vector2(transform.position.x, transform.position.z)) < 0.3f)
            {
                _patrolStepIndex = (_patrolStepIndex + 1) % offsets.Length;
                cand = _homePos + Vector3.ClampMagnitude(offsets[_patrolStepIndex], patrolRadius);
            }
            _patrolTarget = cand;
            _isWalking = true;
        }

        private void LateUpdate()
        {
            if (!enableLifelikeAnimation || !_bonesReady) return;
            ApplyProceduralNpcAnimation();
        }

        private void ApplyProceduralNpcAnimation()
        {
            // 1. Reset tulang ke rest pose sebelum menerapkan animasi frame ini
            for (int i = 0; i < _animBones.Length; i++)
            {
                if (_animBones[i] != null)
                    _animBones[i].localRotation = _restLocalRots[i];
            }
            if (_hips != null) _hips.localPosition = _hipsRestLocalPos;

            Vector3 rightAx = transform.right;
            Vector3 upAx = transform.up;
            Vector3 fwdAx = transform.forward;

            float t = _animTime;
            float breath = Mathf.Sin(t * 2.1f);
            float slowSway = Mathf.Sin(t * 0.95f);

            // 2. Hitung sudut lirikan kepala ke arah pemain (atau menoleh mengamati tambang saat idle)
            float desiredHeadYaw = Mathf.Sin(t * 0.55f) * 20f;
            float desiredHeadPitch = Mathf.Sin(t * 0.85f) * 4f;

            if (_player != null)
            {
                Vector3 toPlayer = (_player.transform.position + Vector3.up * 1.55f) - _head.position;
                float horizDist = new Vector2(toPlayer.x, toPlayer.z).magnitude;
                if (horizDist <= awarenessRadius && Mathf.Abs(toPlayer.y) <= maxHeightDiff)
                {
                    Vector3 flatDir = new Vector3(toPlayer.x, 0f, toPlayer.z);
                    if (flatDir.sqrMagnitude > 0.001f)
                    {
                        desiredHeadYaw = Mathf.Clamp(Vector3.SignedAngle(fwdAx, flatDir.normalized, upAx), -42f, 42f);
                    }
                    desiredHeadPitch = Mathf.Clamp(-Mathf.Atan2(toPlayer.y, Mathf.Max(0.4f, horizDist)) * Mathf.Rad2Deg, -18f, 18f);
                }
            }

            _headYawCur = Mathf.Lerp(_headYawCur, desiredHeadYaw, Time.deltaTime * 6f);
            _headPitchCur = Mathf.Lerp(_headPitchCur, desiredHeadPitch, Time.deltaTime * 6f);

            // 3. Animasi berjalan santai (kaki, lutut, pinggul, dan ayunan tangan berlawanan)
            float stride = Mathf.Sin(_walkCycle) * _walkBlend;
            float leftLegSwing = stride * 22f;
            float rightLegSwing = -stride * 22f;
            float leftKneeBend = Mathf.Max(0f, -Mathf.Cos(_walkCycle)) * 28f * _walkBlend;
            float rightKneeBend = Mathf.Max(0f, Mathf.Cos(_walkCycle)) * 28f * _walkBlend;
            float walkHipBob = Mathf.Abs(Mathf.Sin(_walkCycle)) * 0.022f * _walkBlend;

            if (_hips != null)
            {
                _hips.position += Vector3.up * (breath * 0.007f + walkHipBob);
                RotateBone(_hips, slowSway * 1.6f * (1f - _walkBlend) + Mathf.Cos(_walkCycle) * 2.5f * _walkBlend, fwdAx);
            }

            RotateBone(_leftUpLeg, leftLegSwing, rightAx);
            RotateBone(_leftLeg, leftKneeBend, rightAx);
            RotateBone(_rightUpLeg, rightLegSwing, rightAx);
            RotateBone(_rightLeg, rightKneeBend, rightAx);

            // 4. Bernapas, anggukan bicara & postur tubuh bagian atas
            bool shouldTalkPosture = _panelOpen || (_inRange && !_isWalking);
            _talkBlend = Mathf.MoveTowards(_talkBlend, shouldTalkPosture ? 1f : 0f, Time.deltaTime * 4.2f);
            float talkWeight = _talkBlend;
            float talkGestureA = Mathf.Sin(t * 3.8f) * talkWeight;
            float talkGestureB = Mathf.Cos(t * 2.7f) * talkWeight;

            RotateBone(_spine, breath * 1.4f + talkWeight * 4.5f, rightAx);
            RotateBone(_spine1, breath * 1.5f + slowSway * 1.4f * (1f - talkWeight), rightAx);
            RotateBone(_spine2, breath * 1.2f + talkGestureB * 1.8f, rightAx);
            RotateBone(_spine2, slowSway * 2.0f + talkGestureA * 4.5f, upAx);

            float nodOffset = talkWeight > 0.1f ? Mathf.Sin(t * 3.4f) * 5.5f * talkWeight : (_waveTimer > 0f ? 5f : 0f);
            RotateBone(_neck, _headYawCur * 0.38f, upAx);
            RotateBone(_neck, _headPitchCur * 0.35f + nodOffset * 0.4f, rightAx);
            RotateBone(_head, _headYawCur * 0.62f, upAx);
            RotateBone(_head, _headPitchCur * 0.65f + nodOffset * 0.6f, rightAx);

            // 5. Postur lengan alami menggunakan arah ruang karakter (tidak kaku T-pose/A-pose):
            //    - Idle: lengan turun santai di sisi badan dengan sedikit tekukan siku
            //    - Berjalan: ayunan lengan berlawanan langkah kaki
            //    - Bicara/dekat karyawan: tangan kiri bertolak pinggang santai, tangan kanan mengarahkan/menjelaskan
            Vector3 idleLeftUpper = new Vector3(-0.18f, -0.96f, 0.08f + (-stride * 0.32f));
            Vector3 idleLeftFore = new Vector3(-0.06f, -0.84f, 0.50f + Mathf.Max(0f, -stride) * 0.28f);

            Vector3 idleRightUpper = new Vector3(0.18f, -0.96f, 0.08f + (stride * 0.32f));
            Vector3 idleRightFore = new Vector3(0.06f, -0.84f, 0.50f + Mathf.Max(0f, stride) * 0.28f);

            Vector3 talkLeftUpper = new Vector3(-0.50f, -0.78f, -0.22f);
            Vector3 talkLeftFore = new Vector3(0.76f, -0.36f, 0.52f);

            Vector3 talkRightUpper = new Vector3(0.24f + talkGestureB * 0.12f, -0.70f + talkGestureA * 0.10f, 0.60f + talkGestureA * 0.12f);
            Vector3 talkRightFore = new Vector3(-0.20f + talkGestureB * 0.24f, 0.08f + talkGestureA * 0.34f, 0.92f);

            Vector3 finalLeftUpper = Vector3.Slerp(idleLeftUpper, talkLeftUpper, talkWeight);
            Vector3 finalLeftFore = Vector3.Slerp(idleLeftFore, talkLeftFore, talkWeight);
            Vector3 finalRightUpper = Vector3.Slerp(idleRightUpper, talkRightUpper, talkWeight);
            Vector3 finalRightFore = Vector3.Slerp(idleRightFore, talkRightFore, talkWeight);

            if (_waveTimer > 0f && !_panelOpen)
            {
                float norm = 1f - (_waveTimer / 1.65f);
                float env = norm < 0.2f ? Mathf.SmoothStep(0f, 1f, norm / 0.2f)
                          : (norm > 0.78f ? Mathf.SmoothStep(1f, 0f, (norm - 0.78f) / 0.22f) : 1f);
                float waveOsc = Mathf.Sin(t * 10.5f);
                Vector3 waveRightUpper = new Vector3(0.56f, 0.52f, 0.45f);
                Vector3 waveRightFore = new Vector3(waveOsc * 0.32f, 0.88f, 0.34f);
                finalRightUpper = Vector3.Slerp(finalRightUpper, waveRightUpper, env);
                finalRightFore = Vector3.Slerp(finalRightFore, waveRightFore, env);
            }

            RotateBone(_leftShoulder, breath * 0.8f - talkWeight * 4f, fwdAx);
            RotateBone(_rightShoulder, -breath * 0.8f + talkWeight * 5f, fwdAx);

            AimBoneToward(_leftArm, _leftForeArm, transform.TransformDirection(finalLeftUpper));
            AimBoneToward(_leftForeArm, _leftHand, transform.TransformDirection(finalLeftFore));

            AimBoneToward(_rightArm, _rightForeArm, transform.TransformDirection(finalRightUpper));
            AimBoneToward(_rightForeArm, _rightHand, transform.TransformDirection(finalRightFore));
        }

        private static void AimBoneToward(Transform bone, Transform childTip, Vector3 desiredWorldDir, float weight = 1f)
        {
            if (bone == null || childTip == null || desiredWorldDir.sqrMagnitude < 0.0001f) return;
            Vector3 curDir = childTip.position - bone.position;
            if (curDir.sqrMagnitude < 0.0001f) return;
            Quaternion delta = Quaternion.FromToRotation(curDir.normalized, desiredWorldDir.normalized);
            bone.rotation = Quaternion.Slerp(bone.rotation, delta * bone.rotation, Mathf.Clamp01(weight));
        }

        private static void RotateBone(Transform bone, float angleDeg, Vector3 worldAxis)
        {
            if (bone != null && Mathf.Abs(angleDeg) > 0.001f)
                bone.rotation = Quaternion.AngleAxis(angleDeg, worldAxis) * bone.rotation;
        }

        public void SetPanelOpen(bool open)
        {
            _panelOpen = open;
            IsAnyPanelOpen = open;
            _ignoreInputUntil = Time.unscaledTime + 0.18f;

            if (_player != null)
            {
                _player.SetInputBlocked(open);
            }
        }

        private void OnGUI()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_player == null) return;
            if (LiftElevatorSystem.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen) return;

            if (_panelOpen)
            {
                DrawInstructionPanel();
                return;
            }

            DrawOverheadBadge();

            if (_inRange)
            {
                GUIStyle promptStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 21,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                promptStyle.normal.textColor = new Color(1f, 0.92f, 0.55f);
                GUI.Box(new Rect(Screen.width * 0.5f - 290f, Screen.height - 150f, 580f, 52f),
                    "[E] Talk to Mine Foreman (Read Instructions)", promptStyle);
            }
        }

        private void DrawOverheadBadge()
        {
            if (_cam == null) return;
            float dist = Vector3.Distance(_player.transform.position, transform.position);
            if (dist > labelVisibleRadius) return;

            Vector3 headWorld = (_head != null ? _head.position : transform.position + Vector3.up * 1.8f) + Vector3.up * 0.42f;
            Vector3 screenPos = _cam.WorldToScreenPoint(headWorld);
            if (screenPos.z <= 0.1f) return;

            float guiY = Screen.height - screenPos.y;
            float badgeW = 270f;
            float badgeH = 36f;

            GUIStyle badgeStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            badgeStyle.normal.textColor = new Color(1f, 0.88f, 0.35f);

            string text = _inRange ? $"[!] {npcDisplayName} [E]" : npcDisplayName;
            GUI.Box(new Rect(screenPos.x - badgeW * 0.5f, guiY - badgeH, badgeW, badgeH), text, badgeStyle);
        }

        private void DrawInstructionPanel()
        {
            EnsureTextures();

            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _backdropTex);

            float panelW = Mathf.Min(1020f, Screen.width - 40f);
            float panelH = Mathf.Min(730f, Screen.height - 36f);
            float px = (Screen.width - panelW) * 0.5f;
            float py = (Screen.height - panelH) * 0.5f;

            GUI.DrawTexture(new Rect(px, py, panelW, panelH), _panelTex);
            GUI.DrawTexture(new Rect(px, py, panelW, 64f), _headerTex);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 27,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(1f, 0.85f, 0.25f);
            GUI.Label(new Rect(px + 16f, py + 10f, panelW - 32f, 44f),
                "MINE FOREMAN — INSTRUCTIONS & MISSION PANEL", titleStyle);

            float bossBoxY = py + 76f;
            float bossBoxH = 88f;
            GUI.DrawTexture(new Rect(px + 22f, bossBoxY, panelW - 44f, bossBoxH), _cardTex);

            var bossTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            bossTitleStyle.normal.textColor = new Color(1f, 0.84f, 0.30f);

            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                wordWrap = true
            };
            bodyStyle.normal.textColor = Color.white;

            string bossSpeech = GetCurrentBossSpeech();
            GUI.Label(new Rect(px + 36f, bossBoxY + 8f, panelW - 72f, 28f), "Current Message from Mine Foreman:", bossTitleStyle);
            GUI.Label(new Rect(px + 36f, bossBoxY + 34f, panelW - 72f, 50f), bossSpeech, bodyStyle);

            float guideY = bossBoxY + bossBoxH + 14f;
            float guideH = panelH - (guideY - py) - 114f;
            GUI.DrawTexture(new Rect(px + 22f, guideY, panelW - 44f, guideH), _cardTex);

            var sectionHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold
            };
            sectionHeaderStyle.normal.textColor = new Color(0.55f, 0.92f, 1f);

            var guideBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                wordWrap = true,
                richText = true
            };
            guideBodyStyle.normal.textColor = new Color(0.94f, 0.96f, 0.98f);

            GUI.Label(new Rect(px + 36f, guideY + 10f, panelW - 72f, 28f), "Complete Mining Guide:", sectionHeaderStyle);

            string instructions =
                "<b>1. Read Elliptical Sentence Material:</b> Approach the book on <b>Logistics Crate 2</b> (beside the hut) and press <b>[E]</b> to study before answering questions.\n" +
                "<b>2. Pick Up Mining Tool:</b> Enter the <b>Foreman Hut</b> (next to the Boss), approach the Pickaxe, and press <b>[E]</b>.\n" +
                "<b>3. Ride the Elevator:</b> Press <b>[E]</b> at the red lift lever, enter the cabin, and pick your destination floor (Surface, Layer 1, 2, or 3).\n" +
                "<b>4. Dig & Answer Quiz to Collect Gold:</b> Press <b>[F]</b> to dig until gold appears (2 spots per layer). Press <b>[E]</b> near gold and <b>answer correctly</b> to collect it.\n" +
                "<b>5. Exchange Gold & Finish Mission:</b> Bring gold to the <b>Mine Workshop</b> (left yard area) and press <b>[E]</b> for points (+100 normal gold, +300 largest Layer 3 gold).\n" +
                "<b>6. Layer Challenges & Medkits:</b> Avoid <b>deep chasms</b>! Each layer has a realistic mine hazard: <b>L1 (Easy)</b> has cave wildlife ([F] to fight), <b>L2 (Medium)</b> has falling ceiling rocks ([F] to break rocks), and <b>L3 (Hard)</b> has toxic sulfur gas leaks (-1 HP on contact), landslide dust clouds with flickering lights & groundwater seepage currents. Heal with Medkits at the <b>Project Office</b> (+1 HP).";

            GUI.Label(new Rect(px + 36f, guideY + 40f, panelW - 72f, guideH - 48f), instructions, guideBodyStyle);

            float footerY = py + panelH - 96f;
            var ctrlStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            ctrlStyle.normal.textColor = new Color(0.85f, 0.90f, 0.96f);
            GUI.Label(new Rect(px + 20f, footerY, panelW - 40f, 28f),
                "Controls:  WASD = Move   |   Shift = Sprint   |   Space = Jump   |   Mouse = Camera   |   F = Dig   |   E = Interact",
                ctrlStyle);

            float btnW = 310f;
            float btnH = 48f;
            float btnX = px + (panelW - btnW) * 0.5f;
            float btnY = footerY + 34f;

            GUI.DrawTexture(new Rect(btnX, btnY, btnW, btnH), _btnTex);
            var btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            btnStyle.normal.textColor = new Color(0.08f, 0.08f, 0.08f);
            btnStyle.hover.textColor = Color.black;
            btnStyle.normal.background = Texture2D.whiteTexture;
            btnStyle.hover.background = Texture2D.whiteTexture;

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.95f, 0.74f, 0.18f, 1f);
            if (GUI.Button(new Rect(btnX, btnY, btnW, btnH), "Got It / Close [E]", btnStyle))
            {
                SetPanelOpen(false);
            }
            GUI.backgroundColor = prevBg;
        }

        private string GetCurrentBossSpeech()
        {
            if (_goldManager == null)
                return "Welcome to the mine! Read the study book on Logistics Crate 2, grab the Pickaxe at the Foreman Hut, then answer quizzes to collect all 6 gold nuggets.";

            if (_goldManager.MissionCompleted)
                return $"Outstanding work! All {_goldManager.TotalValidGold} gold nuggets have been exchanged. Final Score: {_goldManager.ScorePoints}. Mission complete!";

            if (!EllipticalBookController.HasPlayerReadMaterial)
                return "Before mining, read the Elliptical Sentence Study Book on Logistics Crate 2 [E], then pick up the Pickaxe at the Foreman Hut [E]!";

            if (!_goldManager.HasPickaxe())
                return "Nice job studying the material! Now step into the Foreman Hut beside me and press [E] to pick up your Mining Tool (Pickaxe).";

            if (_goldManager.AllGoldCollected)
                return $"Great work! All {_goldManager.TotalValidGold} gold nuggets are collected ({_goldManager.CarriedGoldCount} in bag). Exchange them at the Mine Workshop!";

            string req = _goldManager.CurrentBossRequest;
            if (!string.IsNullOrEmpty(req))
                return $"{req}  (Exchanged: {_goldManager.DeliveredGoldCount}/{_goldManager.TotalValidGold} | Bag: {_goldManager.CarriedGoldCount})";

            return $"Pickaxe ready! Head down to Layers 1–3, dig gold, and answer quizzes correctly to collect them ({_goldManager.DeliveredGoldCount}/{_goldManager.TotalValidGold} exchanged).";
        }
    }
}
