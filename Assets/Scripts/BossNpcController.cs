using UnityEngine;
using UnityEngine.InputSystem;

namespace TambangEmas
{
    /// <summary>
    /// Mengelola NPC Bos Mandor (gabungan Karakter_Bos_Mandor_NPC + Object_49..Object_73),
    /// orientasi menghadap pemain, interaksi tombol [E], dan Panel Instruksi permainan.
    /// </summary>
    public class BossNpcController : MonoBehaviour
    {
        public static bool IsAnyPanelOpen { get; private set; }

        [Header("Identitas & Interaksi NPC")]
        public string npcDisplayName = "Bos Mandor Tambang";
        public float interactRadius = 2.35f;
        public float labelVisibleRadius = 8.5f;
        public float maxHeightDiff = 2.5f;
        public bool facePlayerWhenNearby = true;
        public float turnSpeed = 5.5f;

        private PlayerMinerController _player;
        private GoldDigManager _goldManager;
        private PickaxePickup _pickaxePickup;
        private Camera _cam;

        private bool _inRange;
        private bool _panelOpen;
        private float _ignoreInputUntil;

        private Texture2D _backdropTex;
        private Texture2D _panelTex;
        private Texture2D _headerTex;
        private Texture2D _cardTex;
        private Texture2D _btnTex;

        public bool IsPanelOpen => _panelOpen;

        private void Awake()
        {
            EnsureTextures();
        }

        private void Start()
        {
            IsAnyPanelOpen = false;
            _player = FindAnyObjectByType<PlayerMinerController>();
            _goldManager = FindAnyObjectByType<GoldDigManager>();
            _pickaxePickup = FindAnyObjectByType<PickaxePickup>();
            _cam = Camera.main;

            EnsureUnifiedBosParts();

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
            // Pastikan jika ada Object_49..Object_73 yang terlepas, semuanya berada di bawah NPC Bos ini
            for (int n = 49; n <= 73; n++)
            {
                var part = GameObject.Find("Object_" + n);
                if (part != null && !part.transform.IsChildOf(transform))
                {
                    part.transform.SetParent(transform, true);
                }
            }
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
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerMinerController>();
                if (_player == null) return;
            }
            if (_goldManager == null) _goldManager = FindAnyObjectByType<GoldDigManager>();
            if (_pickaxePickup == null) _pickaxePickup = FindAnyObjectByType<PickaxePickup>();
            if (_cam == null) _cam = Camera.main;

            Vector3 p = _player.transform.position;
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(transform.position.x, transform.position.z));
            float vert = Mathf.Abs(p.y - transform.position.y);

            bool pickaxeTakingPriority = _pickaxePickup != null && _pickaxePickup.IsPlayerInRange;
            _inRange = !pickaxeTakingPriority && horiz <= interactRadius && vert <= maxHeightDiff;

            if (facePlayerWhenNearby && horiz <= 5.5f && vert <= maxHeightDiff)
            {
                Vector3 dir = p - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
                }
            }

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

            Vector3 headWorld = transform.position + Vector3.up * 2.18f;
            Vector3 screenPos = _cam.WorldToScreenPoint(headWorld);
            if (screenPos.z <= 0.1f) return;

            float guiY = Screen.height - screenPos.y;
            float badgeW = 210f;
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

            // Latar belakang gelap semi-transparan
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _backdropTex);

            float panelW = Mathf.Min(820f, Screen.width - 48f);
            float panelH = Mathf.Min(560f, Screen.height - 48f);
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

            // Dialog Bos dinamis sesuai progres pemain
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

            // Kotak Panduan Langkah Bermain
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
                "<b>1. Ambil Alat Gali:</b> Masuk ke <b>Pos Mandor Gubuk</b> (di sebelah Bos), dekati beliung lalu tekan <b>[E]</b>.\n" +
                "<b>2. Naik & Turun Lift:</b> Dekati tuas merah di samping Lift, tekan <b>[E]</b> untuk membuka pintu dan masuk kabin (Permukaan ↔ Lapisan 1, 2, 3).\n" +
                "<b>3. Gali & Ambil Emas:</b> Ikuti petunjuk jarak dan panah kompas di kanan atas. Tekan <b>[F]</b> untuk menggali sampai emas muncul, lalu tekan <b>[E]</b> untuk mengambil emas.\n" +
                "<b>4. Tukar Emas & Selesaikan Misi:</b> Bawa emas ke <b>Tempat Kerja Bengkel Tambang</b> (area kiri lapangan), tekan <b>[E]</b> untuk menukarkan menjadi poin (+100 emas biasa, +300 emas terbesar L3).\n" +
                "<b>5. Waspada Bahaya & Medkit:</b> Hati-hati terhadap <b>jurang dalam</b> dan <b>hewan bawah tanah</b>. Jika nyawa berkurang, masuk ke <b>Bangunan Kantor Proyek</b> dan tekan <b>[E]</b> pada Medkit (+1 nyawa, tersedia 5 medkit).";

            GUI.Label(new Rect(px + 32f, guideY + 34f, panelW - 64f, guideH - 42f), instructions, guideBodyStyle);

            // Baris Kontrol & Tombol Tutup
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
                return "Selamat datang di tambang! Ambil beliung di Pos Mandor Gubuk, lalu turun ke tambang untuk mencari 6 emas.";

            if (_goldManager.MissionCompleted)
                return $"Kerja luar biasa! Semua {_goldManager.TotalValidGold} emas sudah ditukarkan. Total Poinmu: {_goldManager.ScorePoints}. Misi selesai!";

            if (!_goldManager.HasPickaxe())
                return "Selamat datang, penambang! Langkah pertama: masuk ke Pos Mandor Gubuk di sebelahku dan tekan [E] untuk mengambil Alat Gali (Beliung).";

            if (_goldManager.AllGoldCollected)
                return $"Hebat! Semua {_goldManager.TotalValidGold} emas sudah kamu kumpulkan ({_goldManager.CarriedGoldCount} di tas). Segera tukarkan di Tempat Kerja Bengkel Tambang!";

            return $"Beliung sudah siap! Turun ke Lapisan 1–3, gali dan ambil emas ({_goldManager.DeliveredGoldCount}/{_goldManager.TotalValidGold} ditukar, {_goldManager.CarriedGoldCount} di tas), lalu tukar di Bengkel Tambang.";
        }
    }
}
