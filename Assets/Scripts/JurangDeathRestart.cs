using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TambangEmas
{
    /// <summary>
    /// Mendeteksi ketika karakter jatuh/masuk ke dalam jurang di Lapisan 1, 2, atau 3
    /// (berdasarkan raycast ke mesh jurang L1_Lantai_Gua / L2_Lantai_Gua / L3_Lantai_Gua),
    /// menampilkan pesan kematian, lalu mengulang permainan (reload scene aktif).
    /// </summary>
    public class JurangDeathRestart : MonoBehaviour
    {
        [Header("Pengaturan Deteksi Jurang")]
        public float instantDropDepth = 0.95f;
        public float liftShaftExclusionHalfSize = 3.1f;
        public float instantRestartDelay = 0.45f;
        public float abyssVoidY = -31.5f;

        private PlayerMinerController _player;
        private CharacterController _playerCc;
        private GoldDigManager _goldDigManager;
        private LiftElevatorSystem _liftSystem;
        private Collider _l1FloorCol;
        private Collider _l2FloorCol;
        private Collider _l3FloorCol;
        private int _rayMask;
        private int _activeFloor;
        private bool _isDying;
        private Texture2D _overlayTex;
        private string _deathTitle = "KAMU JATUH KE JURANG!";
        private string _deathSubtitle = "Karakter mati — Mengulang permainan...";

        private void Awake()
        {
            _rayMask = ~(1 << 2); // Abaikan layer Player (Layer 2)
            _overlayTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _overlayTex.SetPixel(0, 0, new Color(0.18f, 0.01f, 0.01f, 0.72f));
            _overlayTex.Apply();
        }

        private void Start()
        {
            Time.timeScale = 1f;
            ResolveSceneObjects();
            if (_player != null)
            {
                _activeFloor = DetectLayerFromY(_player.transform.position.y);
            }
        }

        private void ResolveSceneObjects()
        {
            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerMinerController>();
                if (_player != null) _playerCc = _player.GetComponent<CharacterController>();
            }
            if (_goldDigManager == null)
            {
                _goldDigManager = FindFirstObjectByType<GoldDigManager>();
            }
            if (_liftSystem == null)
            {
                _liftSystem = FindFirstObjectByType<LiftElevatorSystem>();
            }
            if (_l1FloorCol == null)
            {
                var go = GameObject.Find("L1_Lantai_Gua");
                if (go != null) _l1FloorCol = go.GetComponent<Collider>();
            }
            if (_l2FloorCol == null)
            {
                var go = GameObject.Find("L2_Lantai_Gua");
                if (go != null) _l2FloorCol = go.GetComponent<Collider>();
            }
            if (_l3FloorCol == null)
            {
                var go = GameObject.Find("L3_Lantai_Gua");
                if (go != null) _l3FloorCol = go.GetComponent<Collider>();
            }
        }

        private int DetectLayerFromY(float y)
        {
            if (y >= -3.5f) return 0;
            if (y >= -9.0f) return 1;
            if (y >= -17.0f) return 2;
            return 3;
        }

        private void Update()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_isDying) return;
            if (_player == null)
            {
                ResolveSceneObjects();
                if (_player == null) return;
            }

            Vector3 p = _player.transform.position;

            // Jika hati habis / jatuh ke lubang GoldDigManager, langsung restart juga agar tidak terjebak
            if (_goldDigManager != null && _goldDigManager.currentHearts <= 0)
            {
                TriggerJurangDeath("KARAKTER MATI!", "Nyawa habis / masuk lubang — Mengulang permainan...");
                return;
            }

            // Jangan ganggu area poros lift (0, 0) atau saat lift bergerak; sinkronkan lantai aktif dari lift
            bool inLiftShaft = Mathf.Abs(p.x) <= liftShaftExclusionHalfSize && Mathf.Abs(p.z) <= liftShaftExclusionHalfSize;
            if (inLiftShaft || (_liftSystem != null && _liftSystem.IsMoving))
            {
                if (_liftSystem != null)
                {
                    _activeFloor = _liftSystem.CurrentFloor;
                }
                else
                {
                    _activeFloor = DetectLayerFromY(p.y);
                }
                return;
            }

            if (_liftSystem != null)
            {
                _activeFloor = _liftSystem.CurrentFloor;
            }
            else if (_playerCc != null && _playerCc.isGrounded)
            {
                if (p.y >= -3.5f) _activeFloor = 0;
                else if (p.y >= -8.7f && p.y <= -6.5f) _activeFloor = 1;
                else if (p.y >= -16.7f && p.y <= -14.5f) _activeFloor = 2;
                else if (p.y >= -24.7f && p.y <= -22.5f) _activeFloor = 3;
            }

            // 1. Jika jatuh keluar batas bawah peta
            if (p.y < abyssVoidY)
            {
                TriggerJurangDeath();
                return;
            }

            // Gunakan minimal 0.85m drop agar loncat di tempat atau lekukan pinggir lantai tidak dianggap masuk jurang
            float dropDepth = Mathf.Max(instantDropDepth, 0.85f);

            // 2. Deteksi jurang khusus untuk lantai tempat pemain berada (agar loncat di L2/L3 tidak memicu jurang lantai di atasnya)
            bool fellInCurrentLayer =
                (_activeFloor == 1 && p.y <= (-7.95f - dropDepth)) ||
                (_activeFloor == 2 && p.y <= (-15.96f - dropDepth)) ||
                (_activeFloor == 3 && p.y <= (-23.97f - dropDepth));

            if (fellInCurrentLayer)
            {
                TriggerJurangDeath();
                return;
            }

            // 3. Cadangan raycast langsung ke collider L1/L2/L3_Lantai_Gua pada lantai aktif
            if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 8.5f, _rayMask, QueryTriggerInteraction.Ignore))
            {
                Collider c = hit.collider;
                if (_activeFloor == 1 && c == _l1FloorCol && p.y <= (-7.95f - dropDepth) && hit.point.y <= (-7.95f - dropDepth))
                {
                    TriggerJurangDeath();
                }
                else if (_activeFloor == 2 && c == _l2FloorCol && p.y <= (-15.96f - dropDepth) && hit.point.y <= (-15.96f - dropDepth))
                {
                    TriggerJurangDeath();
                }
                else if (_activeFloor == 3 && c == _l3FloorCol && p.y <= (-23.97f - dropDepth) && hit.point.y <= (-23.97f - dropDepth))
                {
                    TriggerJurangDeath();
                }
            }
        }

        private void TriggerJurangDeath(string title = "KAMU JATUH KE JURANG!", string subtitle = "Karakter mati — Mengulang permainan...")
        {
            if (_isDying) return;
            _isDying = true;
            _deathTitle = title;
            _deathSubtitle = subtitle;

            if (_player != null)
            {
                _player.enabled = false;
            }

            // Nolkan hati pada GoldDigManager (jika ada) agar UI hati ikut konsisten saat mati
            var gdm = _goldDigManager != null ? _goldDigManager : FindFirstObjectByType<GoldDigManager>();
            if (gdm != null)
            {
                gdm.currentHearts = 0;
            }

            StartCoroutine(RestartAfterDelay());
        }

        private IEnumerator RestartAfterDelay()
        {
            yield return new WaitForSecondsRealtime(instantRestartDelay);
            TambangEmasMenuManager.SkipMenuOnNextSceneLoad = true;
            TambangEmasMenuManager.LoadSavedProgressOnNextSceneLoad = false;
            Time.timeScale = 1f;
            Scene current = SceneManager.GetActiveScene();
            if (current.buildIndex >= 0)
            {
                SceneManager.LoadScene(current.buildIndex);
            }
            else
            {
                SceneManager.LoadScene(current.name);
            }
        }

        private void OnGUI()
        {
            if (!_isDying) return;

            if (_overlayTex != null)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _overlayTex);
            }

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 42,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(1f, 0.32f, 0.28f, 1f);

            var subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            subStyle.normal.textColor = Color.white;

            GUI.Label(new Rect(0, Screen.height * 0.42f - 40f, Screen.width, 60f), _deathTitle, titleStyle);
            GUI.Label(new Rect(0, Screen.height * 0.42f + 26f, Screen.width, 40f), _deathSubtitle, subStyle);
        }
    }
}
