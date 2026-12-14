using UnityEngine;
using UnityEngine.InputSystem;

namespace TambangEmas
{
    /// <summary>
    /// Menempatkan objek alat gali (Beliung) di Pos_Mandor_Gubuk agar pemain harus mengambilnya
    /// terlebih dahulu sebelum bisa menggali emas.
    /// </summary>
    public class PickaxePickup : MonoBehaviour
    {
        [Header("Referensi")]
        public PickaxeHolder pickaxeHolder;
        public Transform pickaxeVisual;
        public Transform gubukAnchor;

        [Header("Posisi & Interaksi di Pos_Mandor_Gubuk")]
        [Tooltip("Titik relatif terhadap dunia jika ditempatkan otomatis di teras/dalam Pos_Mandor_Gubuk.")]
        public Vector3 fallbackGubukSpot = new Vector3(6.25f, 0.18f, 5.05f);
        public float hoverHeightAboveFloor = 0.88f;
        public float pickupRadius = 2.5f;
        public float maxHeightDiff = 2.5f;

        [Header("Animasi Tampilan")]
        public float spinSpeed = 55f;
        public float bobAmplitude = 0.06f;
        public float bobSpeed = 2.2f;

        private Transform _player;
        private GoldDigManager _goldManager;
        private EllipticalBookController _bookController;
        private GameObject _pedestalObj;
        private Light _beaconLight;
        private Vector3 _pivotWorldCenter;
        private Vector3 _localVisualOffset;
        private float _bobTimer;
        private bool _pickedUp;
        private bool _inRange;

        public bool IsPickedUp => _pickedUp;
        public bool IsPlayerInRange => !_pickedUp && _inRange;
        public Vector3 PickupWorldCenter => _pickedUp && _player != null ? _player.position : _pivotWorldCenter;

        private void Start()
        {
            if (pickaxeHolder == null)
                pickaxeHolder = FindAnyObjectByType<PickaxeHolder>();

            if (pickaxeVisual == null && pickaxeHolder != null)
                pickaxeVisual = pickaxeHolder.pickaxe;

            if (gubukAnchor == null)
            {
                var gubuk = GameObject.Find("Pos_Mandor_Gubuk");
                if (gubuk != null) gubukAnchor = gubuk.transform;
            }

            var pmc = FindAnyObjectByType<PlayerMinerController>();
            if (pmc != null) _player = pmc.transform;
            _goldManager = FindAnyObjectByType<GoldDigManager>();
            _bookController = FindAnyObjectByType<EllipticalBookController>();

            if (pickaxeHolder != null && pickaxeHolder.HasPickaxe)
            {
                _pickedUp = true;
                return;
            }

            SetupPickupDisplay();
        }

        private void SetupPickupDisplay()
        {
            if (pickaxeVisual == null) return;

            // Pastikan collider beliung tidak menghalangi pergerakan pemain sebelum diambil
            foreach (var col in pickaxeVisual.GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            foreach (var rb in pickaxeVisual.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.detectCollisions = false;
            }

            Vector3 floorPos = ResolveStandFloorPosition();
            BuildStandVisuals(floorPos);

            Bounds visualBounds = ComputeRendererBounds(pickaxeVisual);
            Vector3 desiredVisualCenter = floorPos + Vector3.up * hoverHeightAboveFloor;
            if (visualBounds.size.sqrMagnitude > 0.0001f)
            {
                _localVisualOffset = pickaxeVisual.InverseTransformPoint(visualBounds.center);
                Vector3 offset = desiredVisualCenter - visualBounds.center;
                pickaxeVisual.position += offset;
            }
            else
            {
                _localVisualOffset = Vector3.zero;
                pickaxeVisual.position = desiredVisualCenter;
            }

            _pivotWorldCenter = desiredVisualCenter;
        }

        private Vector3 ResolveStandFloorPosition()
        {
            Vector3 probe = fallbackGubukSpot;
            if (gubukAnchor != null)
            {
                // Pos_Mandor_Gubuk terbuka di sisi -X menghadap player/Bos; letakkan di dalam area lantai depan gubuk
                float horiz = Vector2.Distance(new Vector2(probe.x, probe.z), new Vector2(gubukAnchor.position.x, gubukAnchor.position.z));
                if (horiz > 3.0f)
                {
                    probe = gubukAnchor.position + new Vector3(-1.15f, 0f, 0.05f);
                }
            }

            if (Physics.Raycast(new Vector3(probe.x, 1.8f, probe.z), Vector3.down, out RaycastHit hit, 3.0f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return probe;
        }

        private void BuildStandVisuals(Vector3 floorPos)
        {
            if (_pedestalObj != null) Destroy(_pedestalObj);

            _pedestalObj = new GameObject("Rak_Alat_Gali_Gubuk");
            _pedestalObj.transform.position = floorPos;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodMat = new Material(litShader);
            Color woodCol = new Color(0.42f, 0.25f, 0.12f, 1f);
            woodMat.color = woodCol;
            if (woodMat.HasProperty("_BaseColor")) woodMat.SetColor("_BaseColor", woodCol);
            if (woodMat.HasProperty("_Smoothness")) woodMat.SetFloat("_Smoothness", 0.2f);

            Material ringMat = new Material(litShader);
            Color goldGlow = new Color(1f, 0.82f, 0.18f, 1f);
            ringMat.color = goldGlow;
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", goldGlow);
            ringMat.EnableKeyword("_EMISSION");
            if (ringMat.HasProperty("_EmissionColor")) ringMat.SetColor("_EmissionColor", goldGlow * 1.4f);

            // Peti/meja kayu kecil sebagai dudukan beliung
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Meja_Beliung";
            crate.transform.SetParent(_pedestalObj.transform, false);
            crate.transform.localPosition = new Vector3(0f, 0.26f, 0f);
            crate.transform.localScale = new Vector3(0.58f, 0.52f, 0.58f);
            crate.GetComponent<Renderer>().material = woodMat;

            // Pelat penanda kuning menyala di atas peti
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.name = "Penanda_Beliung";
            var plateCol = plate.GetComponent<Collider>();
            if (plateCol != null) Destroy(plateCol);
            plate.transform.SetParent(_pedestalObj.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0.53f, 0f);
            plate.transform.localScale = new Vector3(0.46f, 0.015f, 0.46f);
            plate.GetComponent<Renderer>().material = ringMat;

            var lightGo = new GameObject("Lampu_Alat_Gali");
            lightGo.transform.SetParent(_pedestalObj.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            _beaconLight = lightGo.AddComponent<Light>();
            _beaconLight.type = LightType.Point;
            _beaconLight.color = new Color(1f, 0.86f, 0.35f);
            _beaconLight.intensity = 2.6f;
            _beaconLight.range = 5.5f;
        }

        private void Update()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_pickedUp || pickaxeVisual == null) return;
            if (BossNpcController.IsAnyPanelOpen || LiftElevatorSystem.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen)
            {
                _inRange = false;
                return;
            }

            if (_player == null)
            {
                var pmc = FindAnyObjectByType<PlayerMinerController>();
                if (pmc != null) _player = pmc.transform;
                if (_player == null) return;
            }
            if (_bookController == null) _bookController = FindAnyObjectByType<EllipticalBookController>();

            // Animasi berputar dan mengambang pelan di sekitar pusat visual mesh beliung
            _bobTimer += Time.deltaTime * bobSpeed;
            float bobY = Mathf.Sin(_bobTimer) * bobAmplitude;

            Vector3 pivotNow = pickaxeVisual.TransformPoint(_localVisualOffset);
            pickaxeVisual.RotateAround(pivotNow, Vector3.up, spinSpeed * Time.deltaTime);

            Vector3 targetCenter = _pivotWorldCenter + Vector3.up * bobY;
            Vector3 pivotAfter = pickaxeVisual.TransformPoint(_localVisualOffset);
            pickaxeVisual.position += (targetCenter - pivotAfter);

            Vector3 p = _player.position;
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_pivotWorldCenter.x, _pivotWorldCenter.z));
            float vert = Mathf.Abs(p.y - _pivotWorldCenter.y);
            bool inRadius = horiz <= pickupRadius && vert <= maxHeightDiff;

            bool closerToBook = false;
            if (inRadius && _bookController != null && _bookController.isActiveAndEnabled)
            {
                Vector3 bp = _bookController.BookWorldCenter;
                float bookHoriz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(bp.x, bp.z));
                if (bookHoriz <= _bookController.interactRadius && bookHoriz < horiz)
                    closerToBook = true;
            }

            _inRange = inRadius && !closerToBook;

            if (_inRange)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    CollectPickaxe();
                }
            }
        }

        private void CollectPickaxe()
        {
            _pickedUp = true;
            _inRange = false;

            if (_beaconLight != null) _beaconLight.enabled = false;
            if (_pedestalObj != null)
            {
                var plate = _pedestalObj.transform.Find("Penanda_Beliung");
                if (plate != null) plate.gameObject.SetActive(false);
            }

            if (pickaxeHolder != null)
            {
                pickaxeHolder.EquipPickaxe();
            }

            if (_goldManager == null)
                _goldManager = FindAnyObjectByType<GoldDigManager>();
            if (_goldManager != null)
                _goldManager.NotifyPickaxeCollected();

            TambangEmasMenuManager.Instance?.SaveCurrentProgress();
        }

        public void ForceCollectFromSave()
        {
            if (!_pickedUp) CollectPickaxe();
        }

        private void OnGUI()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_pickedUp || !_inRange || BossNpcController.IsAnyPanelOpen || LiftElevatorSystem.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen) return;

            GUIStyle style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = new Color(1f, 0.94f, 0.65f);
            GUI.Box(new Rect(Screen.width * 0.5f - 280f, Screen.height - 150f, 560f, 52f),
                "[E] Pick Up Mining Tool (Pickaxe)", style);
        }

        private static Bounds ComputeRendererBounds(Transform root)
        {
            Bounds b = new Bounds(root.position, Vector3.zero);
            bool has = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.bounds.size.sqrMagnitude > 0.0001f)
                {
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
            }
            return b;
        }
    }
}
