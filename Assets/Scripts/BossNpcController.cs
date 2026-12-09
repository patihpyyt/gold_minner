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
        public string npcDisplayName = "Bos Mandor Tambang";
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
        private Transform _leftShoulder, _leftArm, _leftForeArm;
        private Transform _rightShoulder, _rightArm, _rightForeArm;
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

            _rightShoulder = FindDeep(transform, "rightshoulder_11");
            _rightArm = FindDeep(transform, "rightarm_25");
            _rightForeArm = FindDeep(transform, "rightforearm_26");

            _leftUpLeg = FindDeep(transform, "leftupleg_2");
            _leftLeg = FindDeep(transform, "leftleg_5");
            _rightUpLeg = FindDeep(transform, "rightupleg_4");
            _rightLeg = FindDeep(transform, "rightleg_39");

            _animBones = new[]
            {
                _hips, _spine, _spine1, _spine2, _neck, _head,
                _leftShoulder, _leftArm, _leftForeArm,
                _rightShoulder, _rightArm, _rightForeArm,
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

            // 4. Bernapas & postur tubuh bagian atas
            float talkWeight = _panelOpen ? 1f : 0f;
            float talkGestureA = Mathf.Sin(t * 4.2f) * talkWeight;
            float talkGestureB = Mathf.Cos(t * 3.1f) * talkWeight;

            RotateBone(_spine, breath * 1.4f + talkWeight * 3.5f, rightAx);
            RotateBone(_spine1, breath * 1.6f + slowSway * 1.5f * (1f - talkWeight), rightAx);
            RotateBone(_spine2, breath * 1.2f, rightAx);
            RotateBone(_spine2, slowSway * 2.2f + talkGestureB * 3.5f, upAx);

            float nodOffset = _panelOpen ? Mathf.Sin(t * 3.6f) * 6f : (_waveTimer > 0f ? 5f : 0f);
            RotateBone(_neck, _headYawCur * 0.38f, upAx);
            RotateBone(_neck, _headPitchCur * 0.35f + nodOffset * 0.4f, rightAx);
            RotateBone(_head, _headYawCur * 0.62f, upAx);
            RotateBone(_head, _headPitchCur * 0.65f + nodOffset * 0.6f, rightAx);

            // 5. Lengan santai di samping tubuh + ayunan jalan + lambaian sapaan + gestur menjelaskan misi
            // Turunkan lengan dari A-pose ke postur mandor yang santai
            float leftArmTuck = 22f + breath * 1.1f;
            float rightArmTuck = 22f + breath * 1.1f;

            float leftArmFwd = -4f + (-stride * 18f) + talkWeight * (-18f - talkGestureA * 12f);
            float leftForeArmBend = -16f - Mathf.Max(0f, stride) * 10f - talkWeight * (36f + talkGestureB * 14f);

            float rightArmFwd = -4f + (stride * 18f) + talkWeight * (-22f + talkGestureA * 15f);
            float rightForeArmBend = -18f - Mathf.Max(0f, -stride) * 10f - talkWeight * (42f - talkGestureA * 16f);
            float rightForeArmSideWave = 0f;

            if (_waveTimer > 0f && !_panelOpen)
            {
                float norm = 1f - (_waveTimer / 1.65f);
                float env = norm < 0.2f ? Mathf.SmoothStep(0f, 1f, norm / 0.2f)
                          : (norm > 0.78f ? Mathf.SmoothStep(1f, 0f, (norm - 0.78f) / 0.22f) : 1f);
                float waveOsc = Mathf.Sin(t * 11f);
                rightArmTuck = Mathf.Lerp(rightArmTuck, -82f, env); // angkat tangan kanan keluar-atas
                rightArmFwd = Mathf.Lerp(rightArmFwd, -26f, env);
                rightForeArmBend = Mathf.Lerp(rightForeArmBend, -58f, env);
                rightForeArmSideWave = waveOsc * 22f * env;
            }

            RotateBone(_leftShoulder, breath * 0.8f, fwdAx);
            RotateBone(_leftArm, leftArmTuck, fwdAx);
            RotateBone(_leftArm, leftArmFwd, rightAx);
            RotateBone(_leftForeArm, leftForeArmBend, rightAx);

            RotateBone(_rightShoulder, -breath * 0.8f, fwdAx);
            RotateBone(_rightArm, -rightArmTuck, fwdAx);
            RotateBone(_rightArm, rightArmFwd, rightAx);
            RotateBone(_rightForeArm, rightForeArmBend, rightAx);
            if (Mathf.Abs(rightForeArmSideWave) > 0.05f)
                RotateBone(_rightForeArm, rightForeArmSideWave, fwdAx);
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
                    fontSize = 17,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                promptStyle.normal.textColor = new Color(1f, 0.92f, 0.55f);
                GUI.Box(new Rect(Screen.width * 0.5f - 240f, Screen.height - 140f, 480f, 40f),
                    "[E] Bicara dengan Bos Mandor (Baca Instruksi)", promptStyle);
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
            float badgeW = 220f;
            float badgeH = 30f;

            GUIStyle badgeStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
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

            float panelW = Mathf.Min(840f, Screen.width - 48f);
            float panelH = Mathf.Min(610f, Screen.height - 44f);
            float px = (Screen.width - panelW) * 0.5f;
            float py = (Screen.height - panelH) * 0.5f;

            GUI.DrawTexture(new Rect(px, py, panelW, panelH), _panelTex);
            GUI.DrawTexture(new Rect(px, py, panelW, 56f), _headerTex);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 23,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(1f, 0.85f, 0.25f);
            GUI.Label(new Rect(px + 16f, py + 8f, panelW - 32f, 40f),
                "BOS MANDOR TAMBANG — PANEL INSTRUKSI & MISI", titleStyle);

            float bossBoxY = py + 68f;
            float bossBoxH = 74f;
            GUI.DrawTexture(new Rect(px + 20f, bossBoxY, panelW - 40f, bossBoxH), _cardTex);

            var bossTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
            bossTitleStyle.normal.textColor = new Color(1f, 0.84f, 0.30f);

            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                wordWrap = true
            };
            bodyStyle.normal.textColor = Color.white;

            string bossSpeech = GetCurrentBossSpeech();
            GUI.Label(new Rect(px + 32f, bossBoxY + 6f, panelW - 64f, 24f), "Pesan Bos Mandor Saat Ini:", bossTitleStyle);
            GUI.Label(new Rect(px + 32f, bossBoxY + 28f, panelW - 64f, 44f), bossSpeech, bodyStyle);

            float guideY = bossBoxY + bossBoxH + 12f;
            float guideH = panelH - (guideY - py) - 102f;
            GUI.DrawTexture(new Rect(px + 20f, guideY, panelW - 40f, guideH), _cardTex);

            var sectionHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
            sectionHeaderStyle.normal.textColor = new Color(0.55f, 0.92f, 1f);

            var guideBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                wordWrap = true,
                richText = true
            };
            guideBodyStyle.normal.textColor = new Color(0.94f, 0.96f, 0.98f);

            GUI.Label(new Rect(px + 32f, guideY + 8f, panelW - 64f, 26f), "Panduan Lengkap Penambangan:", sectionHeaderStyle);

            string instructions =
                "<b>1. Baca Materi Elliptical Sentence:</b> Dekati buku di atas <b>Peti Logistik 2</b> (samping gubuk), tekan <b>[E]</b> untuk mempelajari materi sebelum menjawab soal.\n" +
                "<b>2. Ambil Alat Gali:</b> Masuk ke <b>Pos Mandor Gubuk</b> (di sebelah Bos), dekati beliung lalu tekan <b>[E]</b>.\n" +
                "<b>3. Naik & Turun Lift:</b> Tekan <b>[E]</b> di tuas merah Lift, masuk ke kabin lalu pilih lantai tujuan (Permukaan, Lapisan 1, 2, atau 3).\n" +
                "<b>4. Gali & Jawab Soal untuk Ambil Emas:</b> Tekan <b>[F]</b> untuk menggali emas hingga muncul. Tekan <b>[E]</b> di dekat emas dan <b>jawab soal pilihan ganda dengan benar</b> agar emas bisa diambil.\n" +
                "<b>5. Tukar Emas & Selesaikan Misi:</b> Bawa emas ke <b>Tempat Kerja Bengkel Tambang</b> (area kiri lapangan), tekan <b>[E]</b> untuk menukarkan menjadi poin (+100 emas biasa, +300 emas terbesar L3).\n" +
                "<b>6. Waspada Bahaya & Medkit:</b> Hindari <b>jurang dalam</b> dan <b>hewan bawah tanah</b>. Jika nyawa berkurang, masuk ke <b>Bangunan Kantor Proyek</b> dan tekan <b>[E]</b> pada Medkit (+1 nyawa, tersedia 5 medkit).";

            GUI.Label(new Rect(px + 32f, guideY + 34f, panelW - 64f, guideH - 42f), instructions, guideBodyStyle);

            float footerY = py + panelH - 84f;
            var ctrlStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            ctrlStyle.normal.textColor = new Color(0.85f, 0.90f, 0.96f);
            GUI.Label(new Rect(px + 20f, footerY, panelW - 40f, 24f),
                "Kontrol:  WASD = Gerak   |   Shift = Lari   |   Space = Lompat   |   Mouse = Kamera   |   F = Gali   |   E = Interaksi",
                ctrlStyle);

            float btnW = 260f;
            float btnH = 42f;
            float btnX = px + (panelW - btnW) * 0.5f;
            float btnY = footerY + 30f;

            GUI.DrawTexture(new Rect(btnX, btnY, btnW, btnH), _btnTex);
            var btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            btnStyle.normal.textColor = new Color(0.08f, 0.08f, 0.08f);
            btnStyle.hover.textColor = Color.black;
            btnStyle.normal.background = Texture2D.whiteTexture;
            btnStyle.hover.background = Texture2D.whiteTexture;

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.95f, 0.74f, 0.18f, 1f);
            if (GUI.Button(new Rect(btnX, btnY, btnW, btnH), "Mengerti / Tutup [E]", btnStyle))
            {
                SetPanelOpen(false);
            }
            GUI.backgroundColor = prevBg;
        }

        private string GetCurrentBossSpeech()
        {
            if (_goldManager == null)
                return "Selamat datang di tambang! Baca buku materi di Peti Logistik 2, ambil beliung di Pos Mandor Gubuk, lalu jawab soal untuk mengambil 6 emas.";

            if (_goldManager.MissionCompleted)
                return $"Kerja luar biasa! Semua {_goldManager.TotalValidGold} emas sudah ditukarkan. Total Poinmu: {_goldManager.ScorePoints}. Misi selesai!";

            if (!EllipticalBookController.HasPlayerReadMaterial)
                return "Sebelum menambang, bacalah dulu Buku Materi Elliptical Sentence di atas Peti Logistik 2 [E], lalu ambil Beliung di Pos Mandor Gubuk [E]!";

            if (!_goldManager.HasPickaxe())
                return "Bagus sudah baca materinya! Sekarang masuk ke Pos Mandor Gubuk di sebelahku dan tekan [E] untuk mengambil Alat Gali (Beliung).";

            if (_goldManager.AllGoldCollected)
                return $"Hebat! Semua {_goldManager.TotalValidGold} emas sudah kamu kumpulkan ({_goldManager.CarriedGoldCount} di tas). Segera tukarkan di Tempat Kerja Bengkel Tambang!";

            string req = _goldManager.CurrentBossRequest;
            if (!string.IsNullOrEmpty(req))
                return $"{req}  (Ditukar: {_goldManager.DeliveredGoldCount}/{_goldManager.TotalValidGold} | Tas: {_goldManager.CarriedGoldCount})";

            return $"Beliung sudah siap! Turun ke Lapisan 1–3, gali emas, jawab soal dengan benar untuk mengambilnya ({_goldManager.DeliveredGoldCount}/{_goldManager.TotalValidGold} ditukar).";
        }
    }
}
