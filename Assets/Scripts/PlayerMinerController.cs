using UnityEngine;
using UnityEngine.InputSystem;

namespace TambangEmas
{
    /// <summary>
    /// Kontroler jalan, lari, lompat, animasi, dan kamera untuk Karakter_Pegawai_Penambang.
    /// Lokasi file: Assets/Scripts/PlayerMinerController.cs
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMinerController : MonoBehaviour
    {
        [Header("Kecepatan Gerak")]
        public float walkSpeed = 3.4f;
        public float sprintSpeed = 6.2f;
        public float rotationSmoothTime = 0.12f;

        [Header("Lompat & Gravitasi")]
        public float jumpHeight = 1.25f;
        public float gravity = -18.0f;
        public float jumpCooldown = 0.25f;
        public float groundCheckRadius = 0.24f;
        public float groundCheckOffset = 0.08f;

        [Header("Kamera Third-Person")]
        public Transform cameraTransform;
        public float cameraDistance = 4.2f;
        public float cameraHeight = 1.55f;
        public float mouseSensitivity = 0.18f;
        public float minPitch = -25f;
        public float maxPitch = 65f;

        [Header("Animasi (Opsional)")]
        public Animator characterAnimator;

        private CharacterController _controller;
        private int _groundMask;
        private float _verticalVelocity;
        private float _turnSmoothVelocity;
        private float _jumpCooldownTimer;
        private bool _isGrounded;

        private float _camYaw;
        private float _camPitch = 16f;
        private float _animSpeedBlend;

        private Transform _pullTarget;
        private float _pullTimer;
        private float _pullDuration = 0.85f;
        private Transform _digTarget;
        private float _digTimer;
        private bool _isRidingLift;
        private bool _inputBlocked;
        private float _externalSpeedMult = 1f;
        private Vector3 _externalPushVel;
        private float _externalModTimer;
        private float _cameraTremorIntensity;

        public bool IsPullingLever => _pullTimer > 0f;
        public bool IsMining => _digTimer > 0f;
        public bool IsInputBlocked => _inputBlocked;

        public void SetInputBlocked(bool blocked)
        {
            _inputBlocked = blocked;
            if (blocked)
            {
                _animSpeedBlend = 0f;
                if (characterAnimator != null && characterAnimator.runtimeAnimatorController != null)
                {
                    characterAnimator.SetFloat(AnimSpeed, 0f);
                    characterAnimator.SetFloat(AnimMotionSpeed, 0f);
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimGrounded = Animator.StringToHash("Grounded");
        private static readonly int AnimJump = Animator.StringToHash("Jump");
        private static readonly int AnimFreeFall = Animator.StringToHash("FreeFall");
        private static readonly int AnimMotionSpeed = Animator.StringToHash("MotionSpeed");

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            // Gunakan Layer 2 (Ignore Raycast) untuk player agar CheckSphere tidak pernah mendeteksi collider sendiri
            SetLayerRecursively(gameObject, 2);
            _groundMask = ~(1 << 2);

            if (characterAnimator == null)
            {
                characterAnimator = GetComponentInChildren<Animator>();
            }
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Start()
        {
            _camYaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            if (_inputBlocked || TambangEmasMenuManager.IsMenuOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                UpdateGrounded();
                return;
            }
            HandleCursorLock();
            if (_pullTimer > 0f)
            {
                _pullTimer = Mathf.Max(0f, _pullTimer - Time.deltaTime);
                RotateTowardTarget(_pullTarget);
            }
            if (_digTimer > 0f)
            {
                _digTimer = Mathf.Max(0f, _digTimer - Time.deltaTime);
                if (_digTarget != null) RotateTowardTarget(_digTarget);
            }
            UpdateGrounded();
            HandleMovementAndJump();
        }

        private void LateUpdate()
        {
            ApplyLeverPullIK();
            UpdateCamera();
        }

        public void PlayMiningDig(Transform targetSpot = null, float duration = 0.78f)
        {
            _digTarget = targetSpot;
            _digTimer = Mathf.Max(0.45f, duration);
            _animSpeedBlend = 0f;
        }

        public void PlayLeverPull(Transform leverHandleTarget, float duration = 0.85f)
        {
            _pullTarget = leverHandleTarget;
            _pullDuration = Mathf.Max(0.4f, duration);
            _pullTimer = _pullDuration;
            _animSpeedBlend = 0f;
            if (characterAnimator != null && characterAnimator.runtimeAnimatorController != null)
            {
                characterAnimator.SetFloat(AnimSpeed, 0f);
                characterAnimator.SetFloat(AnimMotionSpeed, 0f);
            }
        }

        public void SetRidingLift(bool riding)
        {
            _isRidingLift = riding;
            if (riding)
            {
                _verticalVelocity = 0f;
            }
        }

        public void ApplySurfaceHazardEffect(float speedMultiplier, Vector3 pushVelocity, float duration = 0.15f)
        {
            _externalSpeedMult = Mathf.Clamp(speedMultiplier, 0.35f, 1f);
            _externalPushVel = pushVelocity;
            _externalModTimer = Mathf.Max(_externalModTimer, duration);
        }

        public void PushOutOfObstacle(Vector3 worldDelta)
        {
            if (_controller != null && _controller.enabled && worldDelta.sqrMagnitude > 0.00001f)
            {
                _controller.Move(worldDelta);
                Physics.SyncTransforms();
            }
        }

        public void MoveWithLift(Vector3 worldDelta)
        {
            if (_controller != null && _controller.enabled)
            {
                _controller.enabled = false;
                transform.position += worldDelta;
                _controller.enabled = true;
                Physics.SyncTransforms();
            }
            else
            {
                transform.position += worldDelta;
            }
        }

        public void KeepOnLiftFloor(float floorWorldY, bool clampHorizontal, Vector3 cabinCenterWorld, float maxHalfSpan)
        {
            Vector3 pos = transform.position;
            bool changed = false;

            if (pos.y < floorWorldY || (clampHorizontal && Mathf.Abs(pos.y - floorWorldY) > 0.02f))
            {
                pos.y = floorWorldY + 0.005f;
                _verticalVelocity = 0f;
                changed = true;
            }

            if (clampHorizontal)
            {
                float cx = Mathf.Clamp(pos.x, cabinCenterWorld.x - maxHalfSpan, cabinCenterWorld.x + maxHalfSpan);
                float cz = Mathf.Clamp(pos.z, cabinCenterWorld.z - maxHalfSpan, cabinCenterWorld.z + maxHalfSpan);
                if (!Mathf.Approximately(cx, pos.x) || !Mathf.Approximately(cz, pos.z))
                {
                    pos.x = cx;
                    pos.z = cz;
                    changed = true;
                }
            }

            if (changed)
            {
                if (_controller != null && _controller.enabled)
                {
                    _controller.enabled = false;
                    transform.position = pos;
                    _controller.enabled = true;
                    Physics.SyncTransforms();
                }
                else
                {
                    transform.position = pos;
                }
            }
        }

        private void RotateTowardTarget(Transform target)
        {
            if (target == null) return;
            Vector3 lookDir = target.position - transform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 14f);
            }
        }

        private void ApplyLeverPullIK()
        {
            if (_pullTimer <= 0f || _pullTarget == null || characterAnimator == null || !characterAnimator.isHuman)
                return;

            float elapsed = _pullDuration - _pullTimer;
            float norm = Mathf.Clamp01(elapsed / _pullDuration);
            // Smooth bell envelope: reach (0..0.28), pull & hold (0.28..0.72), release (0.72..1.0)
            float w = norm < 0.28f
                ? Mathf.SmoothStep(0f, 1f, norm / 0.28f)
                : (norm > 0.72f ? Mathf.SmoothStep(1f, 0f, (norm - 0.72f) / 0.28f) : 1f);

            if (w <= 0.001f) return;

            Transform spine = characterAnimator.GetBoneTransform(HumanBodyBones.UpperChest)
                              ?? characterAnimator.GetBoneTransform(HumanBodyBones.Spine);
            Transform upperArm = characterAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform lowerArm = characterAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform hand = characterAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            if (upperArm == null || lowerArm == null || hand == null) return;

            // Lean chest slightly forward toward the lever
            if (spine != null)
            {
                Quaternion leanRot = Quaternion.AngleAxis(12f * w, transform.right) * spine.rotation;
                spine.rotation = Quaternion.Slerp(spine.rotation, leanRot, w);
            }

            Vector3 shoulderPos = upperArm.position;
            Vector3 targetPos = _pullTarget.position;
            float lenUpper = Vector3.Distance(upperArm.position, lowerArm.position);
            float lenLower = Vector3.Distance(lowerArm.position, hand.position);
            float maxReach = Mathf.Max(0.15f, lenUpper + lenLower - 0.03f);

            Vector3 toTarget = targetPos - shoulderPos;
            float dist = Mathf.Clamp(toTarget.magnitude, 0.12f, maxReach);
            Vector3 dir = toTarget.normalized;

            // Law of cosines for natural elbow bend downward/outward
            float cosShoulder = Mathf.Clamp((lenUpper * lenUpper + dist * dist - lenLower * lenLower) / (2f * lenUpper * dist), -0.99f, 0.99f);
            float shoulderAngle = Mathf.Acos(cosShoulder) * Mathf.Rad2Deg;
            Vector3 elbowPole = (transform.right * 0.45f - Vector3.up * 0.85f).normalized;
            Vector3 bendAxis = Vector3.Cross(dir, elbowPole);
            if (bendAxis.sqrMagnitude < 0.0001f) bendAxis = transform.right;
            bendAxis.Normalize();

            Vector3 desiredUpperDir = Quaternion.AngleAxis(shoulderAngle, bendAxis) * dir;
            Vector3 desiredElbowPos = shoulderPos + desiredUpperDir * lenUpper;
            Vector3 desiredForearmDir = (targetPos - desiredElbowPos).normalized;

            // Align upperArm bone axis toward desiredUpperDir
            Vector3 curUpperDir = (lowerArm.position - upperArm.position).normalized;
            if (curUpperDir.sqrMagnitude > 0.0001f)
            {
                Quaternion deltaUpper = Quaternion.FromToRotation(curUpperDir, desiredUpperDir);
                upperArm.rotation = Quaternion.Slerp(upperArm.rotation, deltaUpper * upperArm.rotation, w);
            }

            // Recompute lowerArm axis after upperArm rotated, then align forearm toward lever handle
            Vector3 curLowerDir = (hand.position - lowerArm.position).normalized;
            if (curLowerDir.sqrMagnitude > 0.0001f)
            {
                Quaternion deltaLower = Quaternion.FromToRotation(curLowerDir, desiredForearmDir);
                lowerArm.rotation = Quaternion.Slerp(lowerArm.rotation, deltaLower * lowerArm.rotation, w);
            }
        }

        private void HandleCursorLock()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            bool altHeld = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
            if (altHeld || (kb != null && kb.escapeKey.wasPressedThisFrame))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                bool overUi = UnityEngine.EventSystems.EventSystem.current != null &&
                              UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                bool modalOpen = TambangEmasMenuManager.IsMenuOpen ||
                                 BossNpcController.IsAnyPanelOpen ||
                                 EllipticalBookController.IsAnyPanelOpen ||
                                 LiftElevatorSystem.IsAnyPanelOpen ||
                                 GoldDigManager.IsQuizPanelOpen;
                if (!overUi && !modalOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        private void UpdateGrounded()
        {
            Vector3 spherePos = transform.position + Vector3.up * groundCheckOffset;
            bool physicsGrounded = Physics.CheckSphere(spherePos, groundCheckRadius, _groundMask, QueryTriggerInteraction.Ignore);
            _isGrounded = _controller.isGrounded || physicsGrounded;

            if (_isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_jumpCooldownTimer > 0f)
            {
                _jumpCooldownTimer -= Time.deltaTime;
            }

            if (characterAnimator != null && characterAnimator.runtimeAnimatorController != null)
            {
                characterAnimator.SetBool(AnimGrounded, _isGrounded);
                if (_isGrounded)
                {
                    characterAnimator.SetBool(AnimJump, false);
                    characterAnimator.SetBool(AnimFreeFall, false);
                }
                else if (_verticalVelocity < -1.5f)
                {
                    characterAnimator.SetBool(AnimFreeFall, true);
                }
            }
        }

        private void HandleMovementAndJump()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (_pullTimer > 0f || _digTimer > 0f)
            {
                _verticalVelocity = Mathf.Clamp(_verticalVelocity + gravity * Time.deltaTime, -30f, 12f);
                _controller.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
                if (characterAnimator != null && characterAnimator.runtimeAnimatorController != null)
                {
                    characterAnimator.SetFloat(AnimSpeed, 0f);
                    characterAnimator.SetFloat(AnimMotionSpeed, 0f);
                }
                return;
            }

            float moveX = 0f;
            float moveZ = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveX -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveX += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveZ += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveZ -= 1f;

            if (_externalModTimer > 0f)
            {
                _externalModTimer = Mathf.Max(0f, _externalModTimer - Time.deltaTime);
                if (_externalModTimer <= 0f)
                {
                    _externalSpeedMult = 1f;
                    _externalPushVel = Vector3.zero;
                }
            }

            Vector3 inputDir = new Vector3(moveX, 0f, moveZ).normalized;
            bool isSprinting = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            float baseSpeed = inputDir.sqrMagnitude > 0.01f ? (isSprinting ? sprintSpeed : walkSpeed) : 0f;
            float targetSpeed = baseSpeed * _externalSpeedMult;

            Vector3 moveVector = Vector3.zero;
            if (inputDir.sqrMagnitude > 0.01f)
            {
                float refYaw = cameraTransform != null ? cameraTransform.eulerAngles.y : transform.eulerAngles.y;
                float targetAngle = Mathf.Atan2(inputDir.x, inputDir.z) * Mathf.Rad2Deg + refYaw;
                float smoothAngle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref _turnSmoothVelocity, rotationSmoothTime);
                transform.rotation = Quaternion.Euler(0f, smoothAngle, 0f);

                Vector3 moveDir = Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward;
                moveVector = moveDir.normalized * targetSpeed;
            }
            if (_externalModTimer > 0f)
            {
                moveVector += _externalPushVel;
            }

            // Lompat hanya 1x per tekanan tombol Space saat menyentuh tanah (nonaktif saat lift sedang bergerak!)
            if (!_isRidingLift && _isGrounded && _jumpCooldownTimer <= 0f && kb.spaceKey.wasPressedThisFrame)
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                _jumpCooldownTimer = jumpCooldown;
                if (characterAnimator != null && characterAnimator.runtimeAnimatorController != null)
                {
                    characterAnimator.SetBool(AnimJump, true);
                }
            }

            _verticalVelocity = _isRidingLift ? 0f : Mathf.Clamp(_verticalVelocity + gravity * Time.deltaTime, -30f, 12f);
            Vector3 totalMove = (moveVector + Vector3.up * _verticalVelocity) * Time.deltaTime;
            _controller.Move(totalMove);

            if (characterAnimator != null && characterAnimator.runtimeAnimatorController != null)
            {
                _animSpeedBlend = Mathf.Lerp(_animSpeedBlend, targetSpeed, Time.deltaTime * 10f);
                if (_animSpeedBlend < 0.01f) _animSpeedBlend = 0f;
                characterAnimator.SetFloat(AnimSpeed, _animSpeedBlend);
                characterAnimator.SetFloat(AnimMotionSpeed, inputDir.sqrMagnitude > 0.01f ? 1f : 0f);
            }
        }

        public void SetCameraTremor(float intensity)
        {
            _cameraTremorIntensity = Mathf.Clamp01(intensity);
        }

        private void UpdateCamera()
        {
            if (cameraTransform == null) return;

            var mouse = Mouse.current;
            if (!_inputBlocked && mouse != null && (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed))
            {
                Vector2 delta = mouse.delta.ReadValue();
                _camYaw += delta.x * mouseSensitivity;
                _camPitch = Mathf.Clamp(_camPitch - delta.y * mouseSensitivity, minPitch, maxPitch);
            }

            bool isUnderground = transform.position.y < -3.0f;
            float effCamHeight = isUnderground ? Mathf.Min(cameraHeight, 1.38f) : cameraHeight;
            float effCamDist = isUnderground ? Mathf.Min(cameraDistance, 3.25f) : cameraDistance;

            Vector3 pivot = transform.position + Vector3.up * effCamHeight;
            Quaternion rot = Quaternion.Euler(_camPitch, _camYaw, 0f);
            Vector3 desiredOffset = rot * new Vector3(0f, 0f, -effCamDist);

            float dist = effCamDist;
            if (Physics.SphereCast(pivot, 0.22f, desiredOffset.normalized, out RaycastHit hit, effCamDist, _groundMask, QueryTriggerInteraction.Ignore))
            {
                dist = Mathf.Max(0.8f, hit.distance - 0.1f);
            }

            cameraTransform.position = pivot + desiredOffset.normalized * dist;
            cameraTransform.LookAt(pivot);

            if (_cameraTremorIntensity > 0.001f)
            {
                float shakeAmp = 0.045f * _cameraTremorIntensity;
                Vector3 tremorOffset = new Vector3(
                    (Mathf.PerlinNoise(Time.time * 28f, 1.1f) - 0.5f) * 2f * shakeAmp,
                    (Mathf.PerlinNoise(2.3f, Time.time * 31f) - 0.5f) * 2f * shakeAmp,
                    0f
                );
                cameraTransform.position += cameraTransform.TransformVector(tremorOffset);
            }
        }

        private static void SetLayerRecursively(GameObject obj, int layer)
        {
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }
    }
}
