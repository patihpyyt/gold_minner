using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TambangEmas
{
    /// <summary>
    /// Menyediakan tepat 5 medkit di dalam Bangunan_Kantor_Proyek.
    /// Pemain dapat mendekati medkit dan menekan [E] untuk menambah +1 nyawa (maksimal maxHearts).
    /// </summary>
    public class MedkitPickupSystem : MonoBehaviour
    {
        public const int TotalOfficeMedkits = 5;

        [Header("Referensi")]
        public Transform officeBuilding;
        public List<Transform> medkits = new List<Transform>();

        [Header("Pengaturan Interaksi")]
        public float useRadius = 2.25f;
        public float maxHeightDiff = 2.4f;
        public int healAmount = 1;

        [Header("Animasi Halus")]
        public float bobAmplitude = 0.035f;
        public float bobSpeed = 2.4f;

        private PlayerMinerController _player;
        private GoldDigManager _goldDigManager;
        private readonly List<Vector3> _basePositions = new List<Vector3>();
        private readonly List<bool> _used = new List<bool>();
        private int _nearestIndex = -1;
        private float _bobTimer;

        public static readonly Vector3[] DefaultOfficeSpots = new Vector3[]
        {
            new Vector3(10.35f, 1.35f, -3.20f), // Meja dalam kantor (selatan)
            new Vector3(10.35f, 1.35f, -2.40f), // Meja dalam kantor (tengah)
            new Vector3(10.35f, 1.35f, -1.60f), // Meja dalam kantor (utara)
            new Vector3(7.60f,  0.26f, -3.55f), // Lantai sudut belakang kantor
            new Vector3(8.75f,  0.26f, -0.35f)  // Lantai dekat area dalam pintu kantor
        };

        private void Start()
        {
            _player = FindAnyObjectByType<PlayerMinerController>();
            _goldDigManager = FindAnyObjectByType<GoldDigManager>();

            if (officeBuilding == null)
            {
                var go = GameObject.Find("Bangunan_Kantor_Proyek");
                if (go != null) officeBuilding = go.transform;
            }

            EnsureFiveMedkitsExist();
            CacheInitialStates();
        }

        private void EnsureFiveMedkitsExist()
        {
            // Bersihkan referensi null
            for (int i = medkits.Count - 1; i >= 0; i--)
            {
                if (medkits[i] == null) medkits.RemoveAt(i);
            }

            // Jika di scene sudah ada anak-anak Medkit_Kantor_*, pakai itu dulu
            if (medkits.Count == 0)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform c = transform.GetChild(i);
                    if (c != null && c.name.StartsWith("Medkit_"))
                    {
                        medkits.Add(c);
                    }
                }
            }

            // Batasi maksimal 5 medkit saja
            while (medkits.Count > TotalOfficeMedkits)
            {
                int last = medkits.Count - 1;
                if (medkits[last] != null) Destroy(medkits[last].gameObject);
                medkits.RemoveAt(last);
            }

            // Jika belum lengkap 5, lengkapi di titik-titik dalam Bangunan_Kantor_Proyek
            for (int i = medkits.Count; i < TotalOfficeMedkits; i++)
            {
                Vector3 pos = ResolveSpotOnSurface(DefaultOfficeSpots[i]);
                GameObject mk = CreateMedkitVisual($"Medkit_Kantor_{i + 1}", pos, transform, null, null, null);
                medkits.Add(mk.transform);
            }
        }

        private static Vector3 ResolveSpotOnSurface(Vector3 probe)
        {
            if (Physics.Raycast(new Vector3(probe.x, 2.0f, probe.z), Vector3.down, out RaycastHit hit, 3.0f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return probe;
        }

        private void CacheInitialStates()
        {
            _basePositions.Clear();
            _used.Clear();
            for (int i = 0; i < medkits.Count; i++)
            {
                Transform m = medkits[i];
                if (m != null)
                {
                    foreach (var col in m.GetComponentsInChildren<Collider>(true))
                        col.enabled = false;
                    _basePositions.Add(m.position);
                    _used.Add(!m.gameObject.activeSelf);
                }
                else
                {
                    _basePositions.Add(Vector3.zero);
                    _used.Add(true);
                }
            }
        }

        private void Update()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerMinerController>();
                if (_player == null) return;
            }
            if (_goldDigManager == null)
            {
                _goldDigManager = FindAnyObjectByType<GoldDigManager>();
            }

            _bobTimer += Time.deltaTime * bobSpeed;
            Vector3 p = _player.transform.position;

            int bestIdx = -1;
            float bestDist = float.MaxValue;

            for (int i = 0; i < medkits.Count; i++)
            {
                if (_used[i] || medkits[i] == null || !medkits[i].gameObject.activeInHierarchy) continue;

                // Efek melayang halus di atas posisi dasar
                float yOff = 0.05f + Mathf.Sin(_bobTimer + i * 0.9f) * bobAmplitude;
                medkits[i].position = _basePositions[i] + Vector3.up * yOff;

                float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_basePositions[i].x, _basePositions[i].z));
                float vert = Mathf.Abs(p.y - _basePositions[i].y);
                if (horiz <= useRadius && vert <= maxHeightDiff && horiz < bestDist)
                {
                    bestDist = horiz;
                    bestIdx = i;
                }
            }

            _nearestIndex = bestIdx;

            if (_nearestIndex >= 0 && !BossNpcController.IsAnyPanelOpen && !LiftElevatorSystem.IsAnyPanelOpen && !EllipticalBookController.IsAnyPanelOpen && !GoldDigManager.IsQuizPanelOpen)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    UseMedkit(_nearestIndex);
                }
            }
        }

        private void UseMedkit(int index)
        {
            if (index < 0 || index >= medkits.Count || _used[index]) return;
            if (_goldDigManager == null) return;

            if (!_goldDigManager.CanHealHeart())
            {
                _goldDigManager.ShowMessage($"Nyawa masih penuh ({_goldDigManager.currentHearts}/{_goldDigManager.maxHearts})! Medkit disimpan.", 2.5f);
                return;
            }

            if (_goldDigManager.TryHealHeart(healAmount))
            {
                _used[index] = true;
                if (medkits[index] != null)
                    medkits[index].gameObject.SetActive(false);
                _nearestIndex = -1;
            }
        }

        private int GetRemainingCount()
        {
            int count = 0;
            for (int i = 0; i < _used.Count; i++)
                if (!_used[i]) count++;
            return count;
        }

        private void OnGUI()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_nearestIndex < 0 || _goldDigManager == null) return;
            if (BossNpcController.IsAnyPanelOpen || LiftElevatorSystem.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen) return;

            int remaining = GetRemainingCount();
            string msg = _goldDigManager.CanHealHeart()
                ? $"[E] Gunakan Medkit (+{healAmount} Nyawa)  [Tersisa: {remaining}/{TotalOfficeMedkits}]"
                : $"Medkit — Nyawa penuh ({_goldDigManager.currentHearts}/{_goldDigManager.maxHearts})  [Tersisa: {remaining}/{TotalOfficeMedkits}]";

            GUIStyle style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = _goldDigManager.CanHealHeart()
                ? new Color(0.72f, 1f, 0.78f)
                : new Color(1f, 0.92f, 0.65f);

            GUI.Box(new Rect(Screen.width * 0.5f - 250f, Screen.height - 140f, 500f, 40f), msg, style);
        }

        public static GameObject CreateMedkitVisual(string objName, Vector3 floorOrSurfacePos, Transform parent,
            Material whiteMat, Material redCrossMat, Material handleMat)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (whiteMat == null)
            {
                whiteMat = new Material(litShader);
                Color w = new Color(0.95f, 0.96f, 0.98f, 1f);
                whiteMat.color = w;
                if (whiteMat.HasProperty("_BaseColor")) whiteMat.SetColor("_BaseColor", w);
                if (whiteMat.HasProperty("_Smoothness")) whiteMat.SetFloat("_Smoothness", 0.45f);
            }
            if (redCrossMat == null)
            {
                redCrossMat = new Material(litShader);
                Color r = new Color(0.90f, 0.14f, 0.16f, 1f);
                redCrossMat.color = r;
                if (redCrossMat.HasProperty("_BaseColor")) redCrossMat.SetColor("_BaseColor", r);
                redCrossMat.EnableKeyword("_EMISSION");
                if (redCrossMat.HasProperty("_EmissionColor")) redCrossMat.SetColor("_EmissionColor", r * 0.65f);
            }
            if (handleMat == null)
            {
                handleMat = new Material(litShader);
                Color d = new Color(0.18f, 0.20f, 0.22f, 1f);
                handleMat.color = d;
                if (handleMat.HasProperty("_BaseColor")) handleMat.SetColor("_BaseColor", d);
            }

            var root = new GameObject(objName);
            root.transform.SetParent(parent, false);
            root.transform.position = floorOrSurfacePos;

            // Kotak utama medkit (bagian bawah tepat di permukaan)
            AddVisualPart(root.transform, "Box_Body", new Vector3(0f, 0.12f, 0f), new Vector3(0.42f, 0.24f, 0.30f), whiteMat);
            // Pegangan di sisi atas
            AddVisualPart(root.transform, "Handle", new Vector3(0f, 0.255f, 0f), new Vector3(0.16f, 0.03f, 0.04f), handleMat);
            // Tanda palang merah (+) di atas dan sisi depan agar langsung dikenali
            AddVisualPart(root.transform, "Cross_Top_H", new Vector3(0f, 0.242f, 0f), new Vector3(0.18f, 0.012f, 0.055f), redCrossMat);
            AddVisualPart(root.transform, "Cross_Top_V", new Vector3(0f, 0.242f, 0f), new Vector3(0.055f, 0.012f, 0.18f), redCrossMat);
            AddVisualPart(root.transform, "Cross_Front_H", new Vector3(-0.212f, 0.12f, 0f), new Vector3(0.012f, 0.045f, 0.14f), redCrossMat);
            AddVisualPart(root.transform, "Cross_Front_V", new Vector3(-0.212f, 0.12f, 0f), new Vector3(0.012f, 0.14f, 0.045f), redCrossMat);

            var lightGo = new GameObject("Medkit_Glow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.55f, 1f, 0.65f);
            l.intensity = 1.15f;
            l.range = 2.6f;

            return root;
        }

        private static void AddVisualPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediateOrSafe(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void DestroyImmediateOrSafe(Object obj)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(obj);
            else
                Destroy(obj);
#else
            Destroy(obj);
#endif
        }
    }
}
