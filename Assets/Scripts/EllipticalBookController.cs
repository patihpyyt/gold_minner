using UnityEngine;
using UnityEngine.InputSystem;

namespace TambangEmas
{
    /// <summary>
    /// Menempatkan objek Buku Materi (Elliptical Sentence) di atas Peti_Logistik_2.
    /// Pemain dapat mendekat dan menekan [E] untuk membaca seluruh materi lewat panel sebelum menjawab soal.
    /// </summary>
    public class EllipticalBookController : MonoBehaviour
    {
        public static bool IsAnyPanelOpen { get; private set; }
        public static bool HasPlayerReadMaterial { get; private set; }

        [Header("Referensi")]
        public Transform targetCrate;
        public Transform bookVisual;

        [Header("Pengaturan Interaksi")]
        public float interactRadius = 2.20f;
        public float badgeVisibleRadius = 7.0f;
        public float maxHeightDiff = 2.4f;
        public float bobAmplitude = 0.018f;
        public float bobSpeed = 2.0f;

        private PlayerMinerController _player;
        private PickaxePickup _pickaxePickup;
        private Camera _cam;

        private Vector3 _baseBookPos;
        private float _bobTimer;
        private bool _inRange;
        private bool _panelOpen;
        private int _currentPage;
        private float _ignoreInputUntil;
        private Vector2 _scrollPos;

        private Texture2D _backdropTex;
        private Texture2D _panelTex;
        private Texture2D _headerTex;
        private Texture2D _cardTex;
        private Texture2D _rowDarkTex;
        private Texture2D _rowLightTex;
        private Texture2D _tabActiveTex;
        private Texture2D _tabIdleTex;
        private Texture2D _btnTex;

        private const int TotalPages = 4;

        public bool IsPanelOpen => _panelOpen;
        public bool IsPlayerInRange => _inRange;
        public Vector3 BookWorldCenter => bookVisual != null ? bookVisual.position : transform.position;

        private void Awake()
        {
            EnsureTextures();
        }

        private void Start()
        {
            IsAnyPanelOpen = false;
            _player = FindAnyObjectByType<PlayerMinerController>();
            _pickaxePickup = FindAnyObjectByType<PickaxePickup>();
            _cam = Camera.main;

            if (targetCrate == null)
            {
                var crateGo = GameObject.Find("Peti_Logistik_2");
                if (crateGo != null) targetCrate = crateGo.transform;
            }

            if (bookVisual == null)
            {
                Transform existing = transform.Find("Model_Buku_Elliptical");
                if (existing != null)
                {
                    bookVisual = existing;
                }
                else
                {
                    Vector3 topPos = ResolveCrateTopPosition();
                    GameObject model = CreateBookVisual("Model_Buku_Elliptical", topPos, transform, null, null, null);
                    bookVisual = model.transform;
                }
            }

            foreach (var col in GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            if (bookVisual != null)
                _baseBookPos = bookVisual.position;
        }

        private void OnDestroy()
        {
            if (_panelOpen) SetPanelOpen(false);
            if (_backdropTex != null) Destroy(_backdropTex);
            if (_panelTex != null) Destroy(_panelTex);
            if (_headerTex != null) Destroy(_headerTex);
            if (_cardTex != null) Destroy(_cardTex);
            if (_rowDarkTex != null) Destroy(_rowDarkTex);
            if (_rowLightTex != null) Destroy(_rowLightTex);
            if (_tabActiveTex != null) Destroy(_tabActiveTex);
            if (_tabIdleTex != null) Destroy(_tabIdleTex);
            if (_btnTex != null) Destroy(_btnTex);
        }

        public Vector3 ResolveCrateTopPosition()
        {
            Vector3 fallback = new Vector3(5.20f, 0.80f, 6.80f);
            if (targetCrate == null) return fallback;

            Bounds b = new Bounds(targetCrate.position, Vector3.zero);
            bool has = false;
            foreach (var r in targetCrate.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (has && b.size.sqrMagnitude > 0.0001f)
            {
                return new Vector3(b.center.x, b.max.y + 0.01f, b.center.z);
            }
            return targetCrate.position + Vector3.up * 0.80f;
        }

        private void EnsureTextures()
        {
            if (_backdropTex == null) _backdropTex = MakeTex(new Color(0.02f, 0.03f, 0.06f, 0.78f));
            if (_panelTex == null) _panelTex = MakeTex(new Color(0.10f, 0.13f, 0.18f, 0.97f));
            if (_headerTex == null) _headerTex = MakeTex(new Color(0.13f, 0.25f, 0.42f, 0.99f));
            if (_cardTex == null) _cardTex = MakeTex(new Color(0.14f, 0.18f, 0.25f, 0.96f));
            if (_rowDarkTex == null) _rowDarkTex = MakeTex(new Color(0.12f, 0.15f, 0.21f, 0.96f));
            if (_rowLightTex == null) _rowLightTex = MakeTex(new Color(0.17f, 0.21f, 0.29f, 0.96f));
            if (_tabActiveTex == null) _tabActiveTex = MakeTex(new Color(0.86f, 0.65f, 0.16f, 1f));
            if (_tabIdleTex == null) _tabIdleTex = MakeTex(new Color(0.20f, 0.25f, 0.34f, 1f));
            if (_btnTex == null) _btnTex = MakeTex(new Color(0.86f, 0.65f, 0.16f, 1f));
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
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerMinerController>();
                if (_player == null) return;
            }
            if (_pickaxePickup == null) _pickaxePickup = FindAnyObjectByType<PickaxePickup>();
            if (_cam == null) _cam = Camera.main;

            if (bookVisual != null)
            {
                _bobTimer += Time.deltaTime * bobSpeed;
                bookVisual.position = _baseBookPos + Vector3.up * (Mathf.Sin(_bobTimer) * bobAmplitude + 0.02f);
            }

            if (BossNpcController.IsAnyPanelOpen || LiftElevatorSystem.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen)
            {
                _inRange = false;
                return;
            }

            Vector3 p = _player.transform.position;
            Vector3 bookPos = BookWorldCenter;
            float horiz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(bookPos.x, bookPos.z));
            float vert = Mathf.Abs(p.y - bookPos.y);

            bool closerToPickaxe = false;
            if (_pickaxePickup != null && _pickaxePickup.IsPlayerInRange)
            {
                Vector3 pickPos = _pickaxePickup.PickupWorldCenter;
                float pickHoriz = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(pickPos.x, pickPos.z));
                closerToPickaxe = pickHoriz <= horiz;
            }

            _inRange = !closerToPickaxe && horiz <= interactRadius && vert <= maxHeightDiff;

            var kb = Keyboard.current;
            if (kb == null || Time.unscaledTime < _ignoreInputUntil) return;

            if (_panelOpen)
            {
                if (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                {
                    SetPanelOpen(false);
                }
                else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                {
                    SwitchPage((_currentPage + 1) % TotalPages);
                }
                else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                {
                    SwitchPage((_currentPage - 1 + TotalPages) % TotalPages);
                }
                else if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SwitchPage(0);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SwitchPage(1);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SwitchPage(2);
                else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SwitchPage(3);
            }
            else if (_inRange && kb.eKey.wasPressedThisFrame)
            {
                SetPanelOpen(true);
            }
        }

        private void SwitchPage(int page)
        {
            _currentPage = Mathf.Clamp(page, 0, TotalPages - 1);
            _scrollPos = Vector2.zero;
        }

        public void SetPanelOpen(bool open)
        {
            _panelOpen = open;
            IsAnyPanelOpen = open;
            _ignoreInputUntil = Time.unscaledTime + 0.20f;
            if (open)
            {
                HasPlayerReadMaterial = true;
                _scrollPos = Vector2.zero;
            }

            if (_player != null)
            {
                _player.SetInputBlocked(open);
            }
        }

        private void OnGUI()
        {
            if (TambangEmasMenuManager.IsMenuOpen) return;
            if (_player == null) return;
            if (BossNpcController.IsAnyPanelOpen || LiftElevatorSystem.IsAnyPanelOpen || GoldDigManager.IsQuizPanelOpen) return;

            if (_panelOpen)
            {
                DrawMaterialPanel();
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
                promptStyle.normal.textColor = new Color(0.75f, 0.94f, 1f);
                GUI.Box(new Rect(Screen.width * 0.5f - 290f, Screen.height - 150f, 580f, 52f),
                    "[E] Read Study Book: Elliptical Sentence", promptStyle);
            }
        }

        private void DrawOverheadBadge()
        {
            if (_cam == null) return;
            Vector3 world = BookWorldCenter + Vector3.up * 0.52f;
            float dist = Vector3.Distance(_player.transform.position, BookWorldCenter);
            if (dist > badgeVisibleRadius) return;

            Vector3 screenPos = _cam.WorldToScreenPoint(world);
            if (screenPos.z <= 0.1f) return;

            float guiY = Screen.height - screenPos.y;
            float badgeW = 290f;
            float badgeH = 36f;

            GUIStyle badgeStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            badgeStyle.normal.textColor = new Color(0.70f, 0.92f, 1f);

            string txt = _inRange ? "[E] Book: Elliptical Sentence" : "Study Book (Elliptical Sentence)";
            GUI.Box(new Rect(screenPos.x - badgeW * 0.5f, guiY - badgeH, badgeW, badgeH), txt, badgeStyle);
        }

        private void DrawMaterialPanel()
        {
            EnsureTextures();
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _backdropTex);

            float panelW = Mathf.Min(1060f, Screen.width - 36f);
            float panelH = Mathf.Min(740f, Screen.height - 36f);
            float px = (Screen.width - panelW) * 0.5f;
            float py = (Screen.height - panelH) * 0.5f;

            GUI.DrawTexture(new Rect(px, py, panelW, panelH), _panelTex);
            GUI.DrawTexture(new Rect(px, py, panelW, 64f), _headerTex);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(1f, 0.88f, 0.35f);
            GUI.Label(new Rect(px + 16f, py + 10f, panelW - 32f, 44f),
                "ENGLISH GRAMMAR BOOK — ELLIPTICAL SENTENCE", titleStyle);

            // Tab Navigasi 4 Halaman
            string[] tabTitles =
            {
                "[1] Overview & Aux",
                "[2] 4 Patterns & \"had\"",
                "[3] Common Mistakes",
                "[4] Correlative Conj."
            };

            float tabAreaX = px + 22f;
            float tabY = py + 76f;
            float tabGap = 10f;
            float tabW = (panelW - 44f - tabGap * 3f) / 4f;
            float tabH = 40f;

            var tabBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            tabBtnStyle.normal.background = Texture2D.whiteTexture;
            tabBtnStyle.hover.background = Texture2D.whiteTexture;

            Color prevBg = GUI.backgroundColor;
            for (int i = 0; i < TotalPages; i++)
            {
                bool active = (i == _currentPage);
                GUI.backgroundColor = active ? new Color(0.92f, 0.70f, 0.18f, 1f) : new Color(0.20f, 0.26f, 0.35f, 1f);
                tabBtnStyle.normal.textColor = active ? new Color(0.08f, 0.08f, 0.08f) : Color.white;
                tabBtnStyle.hover.textColor = active ? Color.black : new Color(1f, 0.88f, 0.35f);

                if (GUI.Button(new Rect(tabAreaX + i * (tabW + tabGap), tabY, tabW, tabH), tabTitles[i], tabBtnStyle))
                {
                    SwitchPage(i);
                }
            }
            GUI.backgroundColor = prevBg;

            // Area konten dengan ScrollView
            float contentX = px + 22f;
            float contentY = tabY + tabH + 12f;
            float contentW = panelW - 44f;
            float contentH = panelH - (contentY - py) - 76f;
            GUI.DrawTexture(new Rect(contentX, contentY, contentW, contentH), _cardTex);

            float innerW = contentW - 36f;
            float viewHeight = GetCurrentPageContentHeight();
            _scrollPos = GUI.BeginScrollView(
                new Rect(contentX + 8f, contentY + 8f, contentW - 16f, contentH - 16f),
                _scrollPos,
                new Rect(0f, 0f, innerW, Mathf.Max(contentH - 20f, viewHeight))
            );

            switch (_currentPage)
            {
                case 0: DrawPage1OverviewAndAux(innerW); break;
                case 1: DrawPage2FourPatternsAndHad(innerW); break;
                case 2: DrawPage3CommonMistakes(innerW); break;
                case 3: DrawPage4CorrelativeConjunctions(innerW); break;
            }

            GUI.EndScrollView();

            // Footer navigasi & tutup
            float footerY = py + panelH - 58f;
            var navBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            navBtnStyle.normal.background = Texture2D.whiteTexture;
            navBtnStyle.hover.background = Texture2D.whiteTexture;

            GUI.backgroundColor = new Color(0.22f, 0.28f, 0.38f, 1f);
            navBtnStyle.normal.textColor = Color.white;
            navBtnStyle.hover.textColor = new Color(1f, 0.90f, 0.40f);
            if (GUI.Button(new Rect(px + 22f, footerY, 175f, 44f), "< Previous", navBtnStyle))
            {
                SwitchPage((_currentPage - 1 + TotalPages) % TotalPages);
            }

            var pageLblStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            pageLblStyle.normal.textColor = new Color(0.86f, 0.92f, 0.98f);
            GUI.Label(new Rect(px + 205f, footerY, 130f, 44f), $"Page {_currentPage + 1} / {TotalPages}", pageLblStyle);

            if (GUI.Button(new Rect(px + 345f, footerY, 175f, 44f), "Next >", navBtnStyle))
            {
                SwitchPage((_currentPage + 1) % TotalPages);
            }

            GUI.backgroundColor = new Color(0.92f, 0.70f, 0.18f, 1f);
            navBtnStyle.normal.textColor = new Color(0.08f, 0.08f, 0.08f);
            navBtnStyle.hover.textColor = Color.black;
            if (GUI.Button(new Rect(px + panelW - 282f, footerY, 260f, 44f), "Finish Reading / Close [E]", navBtnStyle))
            {
                SetPanelOpen(false);
            }
            GUI.backgroundColor = prevBg;
        }

        private float GetCurrentPageContentHeight()
        {
            switch (_currentPage)
            {
                case 0: return 560f;
                case 1: return 550f;
                case 2: return 460f;
                case 3: return 520f;
                default: return 500f;
            }
        }

        private void DrawPage1OverviewAndAux(float w)
        {
            float y = 8f;
            y = DrawSectionTitle(0f, y, w, "Quick Summary — What Is an Elliptical Sentence?");
            y = DrawParagraph(0f, y, w, 54f,
                "An <b>elliptical sentence</b> omits repeated words whose meaning is already clear from context, making the sentence shorter and more natural.");

            y = DrawHighlightBox(0f, y, w, 66f, new Color(0.18f, 0.26f, 0.36f, 1f),
                "<b>Before:</b>  Rina likes coffee, and Andi likes coffee too.\n" +
                "<b>After:</b>   Rina likes coffee, and <color=#FFD95A>Andi does too</color>.");

            y += 10f;
            y = DrawSectionTitle(0f, y, w, "Key Concept: Auxiliary Verbs");
            y = DrawParagraph(0f, y, w, 50f,
                "In the second clause, the main verb and object are omitted. Only the <b>auxiliary</b> (helping verb) matching the first clause remains.");

            float[] cols = { w * 0.34f, w * 0.24f, w * 0.42f };
            y = DrawTableHeader(0f, y, cols, new[] { "First Clause", "Auxiliary", "Example" });
            string[][] rows =
            {
                new[] { "Present (I/you/we/they)", "do", "I study -> they do too." },
                new[] { "Present (he/she/it)", "does", "I play tennis -> she does too." },
                new[] { "Past", "did", "He went -> I did too." },
                new[] { "Be", "am / is / are / was / were", "She is -> I am too." },
                new[] { "Modal", "can / will / should / must", "She can -> he can too." },
                new[] { "Perfect (have + V3)", "have / has / had", "She has finished -> I have too." }
            };
            for (int i = 0; i < rows.Length; i++)
                y = DrawTableRow(0f, y, 40f, cols, rows[i], i % 2 == 0);
        }

        private void DrawPage2FourPatternsAndHad(float w)
        {
            float y = 8f;
            y = DrawSectionTitle(0f, y, w, "4 Core Elliptical Patterns");

            float[] cols = { w * 0.12f, w * 0.14f, w * 0.30f, w * 0.44f };
            y = DrawTableHeader(0f, y, cols, new[] { "Pattern", "Used For", "Structure", "Example" });
            string[][] rows =
            {
                new[] { "too", "Positive", "Subject + Aux + too", "I like pizza, and my sister does too." },
                new[] { "so", "Positive", "So + Aux + Subject", "I like football, so does my brother." },
                new[] { "either", "Negative", "Subject + Aux (neg.) + either", "I don't eat meat, and she doesn't either." },
                new[] { "neither", "Negative", "Neither + Aux + Subject", "I don't like football, and neither does my brother." }
            };
            for (int i = 0; i < rows.Length; i++)
                y = DrawTableRow(0f, y, 48f, cols, rows[i], i % 2 == 0);

            y += 10f;
            y = DrawHighlightBox(0f, y, w, 56f, new Color(0.28f, 0.22f, 0.08f, 1f),
                "<color=#FFD95A><b>Golden Rule:</b></color> Positive clauses use <b>too</b> or <b>so</b>; negative clauses use <b>either</b> or <b>neither</b>. Never mix them!");

            y += 12f;
            y = DrawSectionTitle(0f, y, w, "Watch Out for \"had\"");
            y = DrawHighlightBox(0f, y, w, 78f, new Color(0.18f, 0.25f, 0.35f, 1f),
                "• <b>had + V3 (auxiliary)</b> -> repeat <b>had</b>.  Example: <i>He had eaten, and they <color=#88FF99>had too</color>.</i>\n" +
                "• <b>had = ate/owned (main verb)</b> -> use <b>did</b>.  Example: <i>Nina had breakfast, and Lani <color=#88FF99>did too</color>.</i>");
        }

        private void DrawPage3CommonMistakes(float w)
        {
            float y = 8f;
            y = DrawSectionTitle(0f, y, w, "Common Mistakes to Avoid");
            y = DrawParagraph(0f, y, w, 42f,
                "Compare incorrect and correct sentences carefully before answering the gold quizzes:");

            float[] cols = { w * 0.22f, w * 0.39f, w * 0.39f };
            y = DrawTableHeader(0f, y, cols, new[] { "Mistake Type", "Incorrect", "Correct" });
            string[][] rows =
            {
                new[] { "Missing auxiliary", "<color=#FF8888>I study English, and she study too.</color>", "<color=#88FF99>I study English, and she does too.</color>" },
                new[] { "Negative + too", "<color=#FF8888>I don't eat meat, and he doesn't too.</color>", "<color=#88FF99>I don't eat meat, and he doesn't either.</color>" },
                new[] { "Wrong modal aux", "<color=#FF8888>She can swim, and I do too.</color>", "<color=#88FF99>She can swim, and I can too.</color>" },
                new[] { "do / does mixed", "<color=#FF8888>My dad cooks, and I does too.</color>", "<color=#88FF99>My dad cooks, and I do too.</color>" },
                new[] { "had mistake", "<color=#FF8888>Nina had breakfast, and Lani had too.</color>", "<color=#88FF99>Nina had breakfast, and Lani did too.</color>" }
            };
            for (int i = 0; i < rows.Length; i++)
                y = DrawTableRow(0f, y, 56f, cols, rows[i], i % 2 == 0);
        }

        private void DrawPage4CorrelativeConjunctions(float w)
        {
            float y = 8f;
            y = DrawSectionTitle(0f, y, w, "Correlative Conjunctions");
            y = DrawParagraph(0f, y, w, 54f,
                "Paired conjunctions. For <b>Either…or</b>, <b>Neither…nor</b>, and <b>Not only…but also</b>, the verb agrees with the <b>nearest subject</b>.");

            float[] cols = { w * 0.22f, w * 0.20f, w * 0.24f, w * 0.34f };
            y = DrawTableHeader(0f, y, cols, new[] { "Pair", "Meaning", "Pattern", "Example" });
            string[][] rows =
            {
                new[] { "Both … and", "both A & B", "Both A and B + plural verb", "Both Rani and Dika are in the library." },
                new[] { "Either … or", "one of two", "Either A or B", "Either Budi or Sinta is leading the discussion." },
                new[] { "Neither … nor", "neither one", "Neither A nor B", "Neither Andi nor Maya was late." },
                new[] { "Not only … but also", "both emphasized", "Not only A but also B", "Not only Dewi but also her friends are joining the club." }
            };
            for (int i = 0; i < rows.Length; i++)
                y = DrawTableRow(0f, y, 60f, cols, rows[i], i % 2 == 0);

            y += 12f;
            y = DrawHighlightBox(0f, y, w, 56f, new Color(0.32f, 0.14f, 0.14f, 1f),
                "<color=#FFD95A><b>Remember:</b></color> Never add <b>\"not\"</b> with <b>neither…nor</b>, because it is already negative in meaning.");
        }

        private float DrawSectionTitle(float x, float y, float w, string title)
        {
            var st = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            st.normal.textColor = new Color(0.55f, 0.92f, 1f);
            GUI.Label(new Rect(x, y, w, 30f), title, st);
            return y + 34f;
        }

        private float DrawParagraph(float x, float y, float w, float h, string text)
        {
            var st = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, richText = true };
            st.normal.textColor = new Color(0.95f, 0.97f, 1f);
            GUI.Label(new Rect(x, y, w, h), text, st);
            return y + h + 6f;
        }

        private float DrawHighlightBox(float x, float y, float w, float h, Color bg, string text)
        {
            Color prev = GUI.color;
            GUI.color = bg;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = prev;

            var st = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, richText = true };
            st.normal.textColor = Color.white;
            GUI.Label(new Rect(x + 14f, y + 10f, w - 28f, h - 18f), text, st);
            return y + h + 6f;
        }

        private float DrawTableHeader(float x, float y, float[] colWidths, string[] headers)
        {
            float totalW = 0f;
            foreach (float cw in colWidths) totalW += cw;
            GUI.DrawTexture(new Rect(x, y, totalW, 34f), _headerTex);

            var st = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            st.normal.textColor = new Color(1f, 0.88f, 0.35f);

            float cx = x;
            for (int i = 0; i < headers.Length; i++)
            {
                GUI.Label(new Rect(cx + 10f, y + 2f, colWidths[i] - 14f, 30f), headers[i], st);
                cx += colWidths[i];
            }
            return y + 36f;
        }

        private float DrawTableRow(float x, float y, float h, float[] colWidths, string[] cells, bool odd)
        {
            float totalW = 0f;
            foreach (float cw in colWidths) totalW += cw;
            GUI.DrawTexture(new Rect(x, y, totalW, h), odd ? _rowDarkTex : _rowLightTex);

            var st = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                wordWrap = true,
                richText = true,
                alignment = TextAnchor.MiddleLeft
            };
            st.normal.textColor = new Color(0.95f, 0.97f, 1f);

            float cx = x;
            for (int i = 0; i < cells.Length; i++)
            {
                GUI.Label(new Rect(cx + 10f, y + 2f, colWidths[i] - 14f, h - 4f), cells[i], st);
                cx += colWidths[i];
            }
            return y + h + 3f;
        }

        public static GameObject CreateBookVisual(string objName, Vector3 surfacePos, Transform parent,
            Material coverMat, Material pageMat, Material goldTrimMat)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (coverMat == null)
            {
                coverMat = new Material(litShader);
                Color c = new Color(0.12f, 0.24f, 0.48f, 1f);
                coverMat.color = c;
                if (coverMat.HasProperty("_BaseColor")) coverMat.SetColor("_BaseColor", c);
                if (coverMat.HasProperty("_Smoothness")) coverMat.SetFloat("_Smoothness", 0.35f);
            }
            if (pageMat == null)
            {
                pageMat = new Material(litShader);
                Color p = new Color(0.96f, 0.93f, 0.84f, 1f);
                pageMat.color = p;
                if (pageMat.HasProperty("_BaseColor")) pageMat.SetColor("_BaseColor", p);
                if (pageMat.HasProperty("_Smoothness")) pageMat.SetFloat("_Smoothness", 0.15f);
            }
            if (goldTrimMat == null)
            {
                goldTrimMat = new Material(litShader);
                Color g = new Color(1f, 0.80f, 0.20f, 1f);
                goldTrimMat.color = g;
                if (goldTrimMat.HasProperty("_BaseColor")) goldTrimMat.SetColor("_BaseColor", g);
                goldTrimMat.EnableKeyword("_EMISSION");
                if (goldTrimMat.HasProperty("_EmissionColor")) goldTrimMat.SetColor("_EmissionColor", g * 0.7f);
            }

            var root = new GameObject(objName);
            root.transform.SetParent(parent, false);
            root.transform.position = surfacePos;
            root.transform.rotation = Quaternion.Euler(0f, -25f, 0f);

            // Sampul bawah & atas buku
            AddBox(root.transform, "Cover_Bottom", new Vector3(0f, 0.015f, 0f), new Vector3(0.42f, 0.02f, 0.54f), Vector3.zero, coverMat);
            AddBox(root.transform, "Pages_Block", new Vector3(0.01f, 0.045f, 0f), new Vector3(0.38f, 0.045f, 0.50f), Vector3.zero, pageMat);
            AddBox(root.transform, "Cover_Top", new Vector3(0f, 0.075f, 0f), new Vector3(0.42f, 0.02f, 0.54f), Vector3.zero, coverMat);
            // Punggung buku
            AddBox(root.transform, "Spine", new Vector3(-0.205f, 0.045f, 0f), new Vector3(0.025f, 0.078f, 0.54f), Vector3.zero, coverMat);
            // Ornamen emas & pita pembatas buku
            AddBox(root.transform, "Gold_Emblem", new Vector3(0.02f, 0.088f, 0.03f), new Vector3(0.22f, 0.008f, 0.18f), Vector3.zero, goldTrimMat);
            AddBox(root.transform, "Bookmark_Ribbon", new Vector3(0.06f, 0.045f, -0.27f), new Vector3(0.04f, 0.01f, 0.14f), new Vector3(12f, 0f, 0f), goldTrimMat);

            var lightGo = new GameObject("Book_Glow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.55f, 0.85f, 1f);
            l.intensity = 1.6f;
            l.range = 3.2f;

            return root;
        }

        private static void AddBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) DestroyImmediate(col);
                else Destroy(col);
#else
                Destroy(col);
#endif
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }
    }
}
