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
        public float instantDropDepth = 0.25f;
        public float liftShaftExclusionHalfSize = 3.1f;
        public float instantRestartDelay = 0.45f;
        public float abyssVoidY = -31.5f;

        private PlayerMinerController _player;
        private GoldDigManager _goldDigManager;
        private Collider _l1FloorCol;
        private Collider _l2FloorCol;
        private Collider _l3FloorCol;
        private int _rayMask;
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
        }

        private void ResolveSceneObjects()
        {
            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerMinerController>();
            }
            if (_goldDigManager == null)
            {
                _goldDigManager = FindFirstObjectByType<GoldDigManager>();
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

        private void Update()
        {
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

            // Jangan ganggu area poros lift (0, 0) saat pemain naik/turun lift
            if (Mathf.Abs(p.x) <= liftShaftExclusionHalfSize && Mathf.Abs(p.z) <= liftShaftExclusionHalfSize)
            {
                return;
            }

            // 1. Jika jatuh keluar batas bawah peta
            if (p.y < abyssVoidY)
            {
                TriggerJurangDeath();
                return;
            }

            // 2. Deteksi langsung berdasarkan kedalaman Y jurang L1 / L2 / L3 (kebal terhadap collider L2_Atap_Gua di bawah lubang)
            bool inL1Chasm = p.y <= (-7.95f - instantDropDepth) && p.y >= -14.80f;
            bool inL2Chasm = p.y <= (-15.96f - instantDropDepth) && p.y >= -22.80f;
            bool inL3Chasm = p.y <= (-23.97f - instantDropDepth);
            if (inL1Chasm || inL2Chasm || inL3Chasm)
            {
                TriggerJurangDeath();
                return;
            }

            // 3. Cadangan raycast langsung ke collider L1/L2/L3_Lantai_Gua bila belum melewati ambang kedalaman
            if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 8.5f, _rayMask, QueryTriggerInteraction.Ignore))
            {
                Collider c = hit.collider;
                if (c == _l1FloorCol && p.y <= (-7.95f - instantDropDepth) && hit.point.y <= (-7.95f - instantDropDepth))
                {
                    TriggerJurangDeath();
                }
                else if (c == _l2FloorCol && p.y <= (-15.96f - instantDropDepth) && hit.point.y <= (-15.96f - instantDropDepth))
                {
                    TriggerJurangDeath();
                }
                else if (c == _l3FloorCol && p.y <= (-23.97f - instantDropDepth) && hit.point.y <= (-23.97f - instantDropDepth))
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
