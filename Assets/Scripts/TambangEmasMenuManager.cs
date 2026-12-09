using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TambangEmas
{
    /// <summary>
    /// Mengelola tampilan Main Menu (sesuai konsep Figma Tambang Emas), submenu interaktif
    /// (Continue, Settings, Volume / Audio, How to Play, Credits, Quit Confirm), Pause Menu [Esc],
    /// serta layar Kemenangan (Tambang Ditaklukkan! / Kamu Menang!) di Unity.
    /// </summary>
    public class TambangEmasMenuManager : MonoBehaviour
    {
        public static bool IsMenuOpen { get; private set; }
        public static bool SkipMenuOnNextSceneLoad { get; set; }
        public static bool LoadSavedProgressOnNextSceneLoad { get; set; }
        public static bool UseSavedSeedOnThisLoad { get; private set; }
        public static TambangEmasMenuManager Instance { get; private set; }

        [Header("Referensi Audio Opsional (Diisi Otomatis oleh Setup)")]
        public AudioClip musicClip;
        public AudioClip caveAmbienceClip;

        // PlayerPrefs keys
        private const string PrefMaster = "TE_VolMaster";
        private const string PrefMusic = "TE_VolMusic";
        private const string PrefSfx = "TE_VolSfx";
        private const string PrefAmbience = "TE_VolAmbience";
        private const string PrefQuality = "TE_Quality";
        private const string PrefFullscreen = "TE_Fullscreen";
        private const string PrefSensitivity = "TE_Sensitivity";
        private const string PrefShowDebug = "TE_ShowDebug";
        private const string PrefBestTime = "TE_BestWinSeconds";

        private const string SaveHas = "TE_HasSave";
        private const string SavePosX = "TE_SavePosX";
        private const string SavePosY = "TE_SavePosY";
        private const string SavePosZ = "TE_SavePosZ";
        private const string SaveRotY = "TE_SaveRotY";
        private const string SaveHasPickaxe = "TE_SavePickaxe";
        private const string SaveHearts = "TE_SaveHearts";
        private const string SaveScore = "TE_SaveScore";
        private const string SaveDelivered = "TE_SaveDelivered";
        private const string SaveCarried = "TE_SaveCarried";
        private const string SaveCarriedPts = "TE_SaveCarriedPts";
        private const string SaveRevealedMask = "TE_SaveRevMask";
        private const string SaveCollectedMask = "TE_SaveColMask";
        private const string SaveCurrentIdx = "TE_SaveCurrIdx";
        private const string SaveLiftFloor = "TE_SaveLiftFloor";
        private const string SaveElapsed = "TE_SaveElapsed";
        private const string SaveGoldSeed = "TE_SaveGoldSeed";

        private enum MenuState
        {
            Gameplay,
            MainMenu,
            PauseMenu,
            WinScreen
        }

        private enum SubPanel
        {
            None,
            VolumeAudio,
            Settings,
            HowToPlay,
            Credits,
            QuitConfirm
        }

        private MenuState _state = MenuState.MainMenu;
        private SubPanel _subPanel = SubPanel.None;
        private bool _openedSubFromPause;
        private bool _winTriggered;
        private float _runElapsedSeconds;
        private float _autoSaveTimer;
        private float _escCooldownUntil;

        // Cached audio values
        private float _volMaster = 0.80f;
        private float _volMusic = 0.60f;
        private float _volSfx = 0.75f;
        private float _volAmbience = 0.50f;

        // Cached settings values
        private int _qualityIdx = 2;
        private bool _fullscreen = true;
        private float _mouseSensitivity = 0.18f;
        private bool _showDebugHud = false;

        // Runtime references
        private PlayerMinerController _player;
        private GoldDigManager _goldManager;
        private LiftElevatorSystem _liftSystem;
        private PickaxeHolder _pickaxeHolder;
        private PickaxePickup _pickaxePickup;
        private BeliungDebug _beliungDebug;

        // Audio sources & synthesized SFX
        private AudioSource _musicSource;
        private AudioSource _ambienceSource;
        private AudioSource _sfxSource;
        private AudioClip _sfxClick;
        private AudioClip _sfxWin;

        // UI Canvas & Sprites
        private Font _uiFont;
        private Canvas _canvas;
        private GameObject _rootBackdrop;
        private GameObject _gameplayHudGroup;
        private GameObject _mainMenuGroup;
        private GameObject _pauseGroup;
        private GameObject _winGroup;
        private GameObject _modalDimmer;
        private GameObject _panelVolume;
        private GameObject _panelSettings;
        private GameObject _panelHowToPlay;
        private GameObject _panelCredits;
        private GameObject _panelQuitConfirm;
        private GameObject _toastObj;
        private Text _toastText;
        private Coroutine _toastCoroutine;

        // Dynamic UI labels/controls
        private Text _continueLabel;
        private Image _continueBg;
        private Text _masterPctText, _musicPctText, _sfxPctText, _ambiencePctText;
        private Slider _masterSlider, _musicSlider, _sfxSlider, _ambienceSlider;
        private Button[] _qualityButtons;
        private Text _fullscreenBtnText, _debugBtnText, _sensValueText, _saveStatusText;
        private Slider _sensSlider;

        // Win screen UI elements
        private Image[] _winStars = new Image[3];
        private Sprite _starFilledSprite, _starEmptySprite;
        private Text _winGoldText, _winTimeText, _winBestText;
        private GameObject _winBestBadge;

        // Sprites
        private Sprite _bgCaveSprite, _woodBeamSprite, _lanternSprite, _lanternGlowSprite;
        private Sprite _crystalSprite, _goldPileSprite, _signboardSprite, _chainSprite;
        private Sprite _plankBrassSprite, _plankWoodSprite, _plankDangerSprite;
        private Sprite _solidSprite, _circleKnobSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureMenuManagerExistsOnSceneLoad()
        {
            if (FindAnyObjectByType<TambangEmasMenuManager>() == null)
            {
                var go = new GameObject("TambangEmas_Menu_System");
                go.AddComponent<TambangEmasMenuManager>();
            }
        }

        private void Awake()
        {
            Instance = this;
            UseSavedSeedOnThisLoad = SkipMenuOnNextSceneLoad && LoadSavedProgressOnNextSceneLoad;
            IsMenuOpen = !SkipMenuOnNextSceneLoad;
            LoadSavedSettings();
            SetupAudio();
        }

        private void Start()
        {
            ResolveSceneReferences();
            ApplyAudioVolumes();
            ApplyGameplaySettings();
            BuildMenuUi();

            if (SkipMenuOnNextSceneLoad)
            {
                bool loadSave = LoadSavedProgressOnNextSceneLoad;
                SkipMenuOnNextSceneLoad = false;
                LoadSavedProgressOnNextSceneLoad = false;

                if (loadSave && HasSavedProgress())
                {
                    StartCoroutine(ApplySavedProgressNextFrame());
                }
                else
                {
                    EnterGameplay();
                }
            }
            else
            {
                OpenMainMenu();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                IsMenuOpen = false;
            }
        }

        private void ResolveSceneReferences()
        {
            if (_player == null) _player = FindAnyObjectByType<PlayerMinerController>();
            if (_goldManager == null) _goldManager = FindAnyObjectByType<GoldDigManager>();
            if (_liftSystem == null) _liftSystem = FindAnyObjectByType<LiftElevatorSystem>();
            if (_pickaxeHolder == null) _pickaxeHolder = FindAnyObjectByType<PickaxeHolder>();
            if (_pickaxePickup == null) _pickaxePickup = FindAnyObjectByType<PickaxePickup>();
            if (_beliungDebug == null) _beliungDebug = FindAnyObjectByType<BeliungDebug>();
        }

        private void Update()
        {
            if (_state == MenuState.Gameplay)
            {
                _runElapsedSeconds += Time.deltaTime;
                _autoSaveTimer += Time.deltaTime;
                if (_autoSaveTimer >= 5f)
                {
                    _autoSaveTimer = 0f;
                    SaveCurrentProgress();
                }

                // Cek kondisi menang dari GoldDigManager
                if (!_winTriggered && _goldManager != null && _goldManager.IsMissionCompleted)
                {
                    _winTriggered = true;
                    StartCoroutine(ShowWinScreenDelayed(1.25f));
                }

                // Tombol [Esc] atau [P] untuk membuka Pause Menu (jika tidak ada panel NPC/Buku/Lift/Kuis yang sedang terbuka)
                var kb = Keyboard.current;
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame) && Time.unscaledTime >= _escCooldownUntil)
                {
                    bool otherModal = BossNpcController.IsAnyPanelOpen ||
                                      EllipticalBookController.IsAnyPanelOpen ||
                                      LiftElevatorSystem.IsAnyPanelOpen ||
                                      GoldDigManager.IsQuizPanelOpen;
                    if (!otherModal)
                    {
                        OpenPauseMenu();
                    }
                }
            }
            else if (_state == MenuState.PauseMenu)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame && Time.unscaledTime >= _escCooldownUntil)
                {
                    if (_subPanel != SubPanel.None) CloseSubPanel();
                    else ResumeFromPause();
                }
            }
            else if (_state == MenuState.MainMenu && _subPanel != SubPanel.None)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    CloseSubPanel();
                }
            }

            // Pastikan suara suasana gua lebih terasa saat di bawah tanah
            if (_ambienceSource != null)
            {
                bool underground = _player != null && _player.transform.position.y < -2.0f;
                float targetAmb = _volAmbience * (underground ? 0.95f : 0.45f);
                _ambienceSource.volume = Mathf.Lerp(_ambienceSource.volume, targetAmb, Time.unscaledDeltaTime * 4f);
            }
        }

        // ==================== LIFECYCLE & STATE ====================

        public void OpenMainMenu()
        {
            _state = MenuState.MainMenu;
            _subPanel = SubPanel.None;
            IsMenuOpen = true;
            Time.timeScale = 0f;

            SetGameplayControlsPaused(true);
            RefreshContinueButton();

            _canvas.gameObject.SetActive(true);
            _rootBackdrop.SetActive(true);
            if (_gameplayHudGroup != null) _gameplayHudGroup.SetActive(false);
            _mainMenuGroup.SetActive(true);
            _pauseGroup.SetActive(false);
            _winGroup.SetActive(false);
            HideAllSubPanels();
        }

        private void EnterGameplay()
        {
            _state = MenuState.Gameplay;
            _subPanel = SubPanel.None;
            IsMenuOpen = false;
            Time.timeScale = 1f;
            _escCooldownUntil = Time.unscaledTime + 0.25f;

            HideAllSubPanels();
            _rootBackdrop.SetActive(false);
            _mainMenuGroup.SetActive(false);
            _pauseGroup.SetActive(false);
            _winGroup.SetActive(false);
            _canvas.gameObject.SetActive(true);
            if (_gameplayHudGroup != null) _gameplayHudGroup.SetActive(true);

            SetGameplayControlsPaused(false);
        }

        private void OpenPauseMenu()
        {
            _state = MenuState.PauseMenu;
            _subPanel = SubPanel.None;
            IsMenuOpen = true;
            Time.timeScale = 0f;
            _escCooldownUntil = Time.unscaledTime + 0.22f;

            SaveCurrentProgress();
            SetGameplayControlsPaused(true);

            _canvas.gameObject.SetActive(true);
            _rootBackdrop.SetActive(false);
            if (_gameplayHudGroup != null) _gameplayHudGroup.SetActive(false);
            _mainMenuGroup.SetActive(false);
            _winGroup.SetActive(false);
            _modalDimmer.SetActive(true);
            _pauseGroup.SetActive(true);
            HideSubContentOnly();
        }

        private void ResumeFromPause()
        {
            EnterGameplay();
        }

        private IEnumerator ShowWinScreenDelayed(float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            OpenWinScreen();
        }

        public void OpenWinScreen()
        {
            _state = MenuState.WinScreen;
            _subPanel = SubPanel.None;
            IsMenuOpen = true;
            Time.timeScale = 0f;
            SetGameplayControlsPaused(true);

            int collected = _goldManager != null ? _goldManager.DeliveredGoldCount : 0;
            int total = _goldManager != null ? Mathf.Max(1, _goldManager.TotalValidGold) : 6;
            int stars = ComputeWinStars(collected, total);

            float prevBest = PlayerPrefs.GetFloat(PrefBestTime, -1f);
            if (prevBest < 0f || _runElapsedSeconds < prevBest)
            {
                prevBest = _runElapsedSeconds;
                PlayerPrefs.SetFloat(PrefBestTime, prevBest);
                PlayerPrefs.Save();
            }

            ClearProgressSave();

            for (int i = 0; i < 3; i++)
            {
                if (_winStars[i] != null)
                    _winStars[i].sprite = (i < stars) ? _starFilledSprite : _starEmptySprite;
            }
            if (_winGoldText != null) _winGoldText.text = $"{collected} / {total}";
            if (_winTimeText != null) _winTimeText.text = FormatMinutesSeconds(_runElapsedSeconds);
            if (_winBestText != null) _winBestText.text = $"Rekor terbaik: {FormatMinutesSeconds(prevBest)}";
            if (_winBestBadge != null) _winBestBadge.SetActive(stars == 3);

            _canvas.gameObject.SetActive(true);
            _rootBackdrop.SetActive(true);
            if (_gameplayHudGroup != null) _gameplayHudGroup.SetActive(false);
            _mainMenuGroup.SetActive(false);
            _pauseGroup.SetActive(false);
            HideAllSubPanels();
            _winGroup.SetActive(true);

            PlaySfx(_sfxWin, 0.85f);
        }

        private static int ComputeWinStars(int collected, int total)
        {
            if (collected <= 0) return 0;
            if (collected >= total) return 3;
            if (collected >= Mathf.CeilToInt(total * 0.5f)) return 2;
            return 1;
        }

        private void SetGameplayControlsPaused(bool paused)
        {
            ResolveSceneReferences();
            if (_player != null)
            {
                _player.SetInputBlocked(paused);
            }
            if (_beliungDebug != null)
            {
                _beliungDebug.enabled = !paused && _showDebugHud;
            }
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        // ==================== BUTTON HANDLERS ====================

        private void OnPlayClicked()
        {
            PlayClickSfx();
            ClearProgressSave();
            _runElapsedSeconds = 0f;
            _winTriggered = false;
            EnterGameplay();
        }

        private void OnContinueClicked()
        {
            PlayClickSfx();
            if (!HasSavedProgress())
            {
                ShowToast("Belum ada progres tersimpan. Tekan Play untuk memulai!");
                return;
            }

            LoadSavedProgressOnNextSceneLoad = true;
            SkipMenuOnNextSceneLoad = true;
            Time.timeScale = 1f;
            ReloadCurrentScene();
        }

        private void OnMainLagiClicked()
        {
            PlayClickSfx();
            ClearProgressSave();
            SkipMenuOnNextSceneLoad = true;
            LoadSavedProgressOnNextSceneLoad = false;
            Time.timeScale = 1f;
            ReloadCurrentScene();
        }

        private void OnReturnToMainMenuClicked()
        {
            PlayClickSfx();
            if (_state == MenuState.PauseMenu)
            {
                SaveCurrentProgress();
            }
            SkipMenuOnNextSceneLoad = false;
            LoadSavedProgressOnNextSceneLoad = false;
            Time.timeScale = 1f;
            ReloadCurrentScene();
        }

        private void OpenSubPanel(SubPanel panel, bool fromPause = false)
        {
            PlayClickSfx();
            _subPanel = panel;
            _openedSubFromPause = fromPause;

            if (_pauseGroup != null) _pauseGroup.SetActive(false);
            _modalDimmer.SetActive(true);
            HideSubContentOnly();

            switch (panel)
            {
                case SubPanel.VolumeAudio:
                    SyncVolumeUi();
                    _panelVolume.SetActive(true);
                    break;
                case SubPanel.Settings:
                    SyncSettingsUi();
                    _panelSettings.SetActive(true);
                    break;
                case SubPanel.HowToPlay:
                    _panelHowToPlay.SetActive(true);
                    break;
                case SubPanel.Credits:
                    _panelCredits.SetActive(true);
                    break;
                case SubPanel.QuitConfirm:
                    _panelQuitConfirm.SetActive(true);
                    break;
            }
        }

        private void CloseSubPanel()
        {
            PlayClickSfx();
            SaveSettingsToPrefs();
            _subPanel = SubPanel.None;
            HideSubContentOnly();

            if (_openedSubFromPause && _state == MenuState.PauseMenu)
            {
                _modalDimmer.SetActive(true);
                _pauseGroup.SetActive(true);
            }
            else
            {
                _modalDimmer.SetActive(false);
            }
        }

        private void ConfirmQuitGame()
        {
            PlayClickSfx();
            if (_state == MenuState.Gameplay || _state == MenuState.PauseMenu)
            {
                SaveCurrentProgress();
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HideSubContentOnly()
        {
            if (_panelVolume != null) _panelVolume.SetActive(false);
            if (_panelSettings != null) _panelSettings.SetActive(false);
            if (_panelHowToPlay != null) _panelHowToPlay.SetActive(false);
            if (_panelCredits != null) _panelCredits.SetActive(false);
            if (_panelQuitConfirm != null) _panelQuitConfirm.SetActive(false);
        }

        private void HideAllSubPanels()
        {
            if (_modalDimmer != null) _modalDimmer.SetActive(false);
            HideSubContentOnly();
        }

        private static void ReloadCurrentScene()
        {
            Scene current = SceneManager.GetActiveScene();
            if (current.buildIndex >= 0) SceneManager.LoadScene(current.buildIndex);
            else SceneManager.LoadScene(current.name);
        }

        // ==================== SAVE / CONTINUE ====================

        public static bool HasSavedProgress()
        {
            return PlayerPrefs.GetInt(SaveHas, 0) == 1;
        }

        public static void ClearProgressSave()
        {
            PlayerPrefs.SetInt(SaveHas, 0);
            PlayerPrefs.DeleteKey(SaveGoldSeed);
            PlayerPrefs.Save();
        }

        public void SaveCurrentProgress()
        {
            ResolveSceneReferences();
            if (_player == null || _goldManager == null || _goldManager.IsMissionCompleted || _goldManager.currentHearts <= 0)
                return;

            Vector3 p = _player.transform.position;
            PlayerPrefs.SetInt(SaveHas, 1);
            PlayerPrefs.SetFloat(SavePosX, p.x);
            PlayerPrefs.SetFloat(SavePosY, p.y);
            PlayerPrefs.SetFloat(SavePosZ, p.z);
            PlayerPrefs.SetFloat(SaveRotY, _player.transform.eulerAngles.y);
            PlayerPrefs.SetInt(SaveHasPickaxe, (_pickaxeHolder != null && _pickaxeHolder.HasPickaxe) ? 1 : 0);
            PlayerPrefs.SetInt(SaveHearts, _goldManager.currentHearts);
            PlayerPrefs.SetFloat(SaveElapsed, _runElapsedSeconds);
            PlayerPrefs.SetInt(SaveLiftFloor, _liftSystem != null ? _liftSystem.CurrentFloor : 0);

            _goldManager.ExportSaveState(
                out int score, out int delivered, out int carried, out int carriedPts,
                out int revMask, out int colMask, out int currIdx);

            PlayerPrefs.SetInt(SaveScore, score);
            PlayerPrefs.SetInt(SaveDelivered, delivered);
            PlayerPrefs.SetInt(SaveCarried, carried);
            PlayerPrefs.SetInt(SaveCarriedPts, carriedPts);
            PlayerPrefs.SetInt(SaveRevealedMask, revMask);
            PlayerPrefs.SetInt(SaveCollectedMask, colMask);
            PlayerPrefs.SetInt(SaveCurrentIdx, currIdx);
            PlayerPrefs.SetInt(SaveGoldSeed, _goldManager.ActiveRandomSeed);
            PlayerPrefs.Save();
        }

        private IEnumerator ApplySavedProgressNextFrame()
        {
            yield return null;
            ResolveSceneReferences();

            int liftFloor = PlayerPrefs.GetInt(SaveLiftFloor, 0);
            if (_liftSystem != null && liftFloor > 0)
            {
                _liftSystem.TeleportLiftToFloor(liftFloor);
            }

            if (PlayerPrefs.GetInt(SaveHasPickaxe, 0) == 1)
            {
                if (_pickaxePickup != null) _pickaxePickup.ForceCollectFromSave();
                else if (_pickaxeHolder != null) _pickaxeHolder.EquipPickaxe();
            }

            if (_player != null)
            {
                Vector3 savedPos = new Vector3(
                    PlayerPrefs.GetFloat(SavePosX, _player.transform.position.x),
                    PlayerPrefs.GetFloat(SavePosY, _player.transform.position.y),
                    PlayerPrefs.GetFloat(SavePosZ, _player.transform.position.z));
                float rotY = PlayerPrefs.GetFloat(SaveRotY, _player.transform.eulerAngles.y);
                var cc = _player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                _player.transform.position = savedPos;
                _player.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();
            }

            if (_goldManager != null)
            {
                int hearts = Mathf.Max(1, PlayerPrefs.GetInt(SaveHearts, _goldManager.maxHearts));
                _goldManager.currentHearts = Mathf.Clamp(hearts, 1, _goldManager.maxHearts);
                _goldManager.ImportSaveState(
                    PlayerPrefs.GetInt(SaveScore, 0),
                    PlayerPrefs.GetInt(SaveDelivered, 0),
                    PlayerPrefs.GetInt(SaveCarried, 0),
                    PlayerPrefs.GetInt(SaveCarriedPts, 0),
                    PlayerPrefs.GetInt(SaveRevealedMask, 0),
                    PlayerPrefs.GetInt(SaveCollectedMask, 0),
                    PlayerPrefs.GetInt(SaveCurrentIdx, 0));
            }

            _runElapsedSeconds = PlayerPrefs.GetFloat(SaveElapsed, 0f);
            EnterGameplay();
        }

        private void RefreshContinueButton()
        {
            bool hasSave = HasSavedProgress();
            if (_continueLabel != null)
            {
                _continueLabel.text = hasSave ? "Continue" : "Continue";
                _continueLabel.color = hasSave ? new Color(0.98f, 0.94f, 0.84f, 1f) : new Color(0.68f, 0.62f, 0.52f, 0.78f);
            }
            if (_continueBg != null)
            {
                _continueBg.color = hasSave ? Color.white : new Color(0.75f, 0.72f, 0.70f, 0.88f);
            }
        }

        // ==================== SETTINGS & AUDIO ====================

        private void LoadSavedSettings()
        {
            _volMaster = PlayerPrefs.GetFloat(PrefMaster, 0.80f);
            _volMusic = PlayerPrefs.GetFloat(PrefMusic, 0.60f);
            _volSfx = PlayerPrefs.GetFloat(PrefSfx, 0.75f);
            _volAmbience = PlayerPrefs.GetFloat(PrefAmbience, 0.50f);

            _qualityIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefQuality, 1), 0, 2);
            _fullscreen = PlayerPrefs.GetInt(PrefFullscreen, 1) == 1;
            _mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefSensitivity, 0.18f), 0.06f, 0.45f);
            _showDebugHud = PlayerPrefs.GetInt(PrefShowDebug, 0) == 1;
        }

        private void SaveSettingsToPrefs()
        {
            PlayerPrefs.SetFloat(PrefMaster, _volMaster);
            PlayerPrefs.SetFloat(PrefMusic, _volMusic);
            PlayerPrefs.SetFloat(PrefSfx, _volSfx);
            PlayerPrefs.SetFloat(PrefAmbience, _volAmbience);
            PlayerPrefs.SetInt(PrefQuality, _qualityIdx);
            PlayerPrefs.SetInt(PrefFullscreen, _fullscreen ? 1 : 0);
            PlayerPrefs.SetFloat(PrefSensitivity, _mouseSensitivity);
            PlayerPrefs.SetInt(PrefShowDebug, _showDebugHud ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void SetupAudio()
        {
#if UNITY_EDITOR
            if (musicClip == null)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Audio/Background_Music_Ethereal.prefab");
                if (prefab != null)
                {
                    var src = prefab.GetComponentInChildren<AudioSource>();
                    if (src != null) musicClip = src.clip;
                }
            }
            if (caveAmbienceClip == null)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Audio/Background_Ambient_Wind.prefab");
                if (prefab != null)
                {
                    var src = prefab.GetComponentInChildren<AudioSource>();
                    if (src != null) caveAmbienceClip = src.clip;
                }
            }
#endif
            var musicGo = new GameObject("Audio_Musik");
            musicGo.transform.SetParent(transform, false);
            _musicSource = musicGo.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;
            _musicSource.spatialBlend = 0f;
            _musicSource.clip = musicClip != null ? musicClip : CreateAmbientDroneClip(false);
            _musicSource.Play();

            var ambGo = new GameObject("Audio_SuasanaGua");
            ambGo.transform.SetParent(transform, false);
            _ambienceSource = ambGo.AddComponent<AudioSource>();
            _ambienceSource.loop = true;
            _ambienceSource.playOnAwake = false;
            _ambienceSource.spatialBlend = 0f;
            _ambienceSource.clip = caveAmbienceClip != null ? caveAmbienceClip : CreateAmbientDroneClip(true);
            _ambienceSource.Play();

            var sfxGo = new GameObject("Audio_SFX");
            sfxGo.transform.SetParent(transform, false);
            _sfxSource = sfxGo.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _sfxClick = CreateToneClip(560f, 380f, 0.06f, 0.35f);
            _sfxWin = CreateWinFanfareClip();
        }

        private void ApplyAudioVolumes()
        {
            AudioListener.volume = Mathf.Clamp01(_volMaster);
            if (_musicSource != null) _musicSource.volume = _volMusic * 0.45f;
            if (_ambienceSource != null) _ambienceSource.volume = _volAmbience * 0.65f;
            if (_sfxSource != null) _sfxSource.volume = _volSfx;
        }

        private void ApplyGameplaySettings()
        {
            int tier = Mathf.Clamp(_qualityIdx, 0, 2);
            int maxQ = Mathf.Max(0, QualitySettings.names.Length - 1);
            if (QualitySettings.names.Length > 1)
            {
                int mappedIdx = (tier == 0) ? 0 : (tier == 1 ? maxQ / 2 : maxQ);
                QualitySettings.SetQualityLevel(Mathf.Clamp(mappedIdx, 0, maxQ), true);
            }
            else if (QualitySettings.names.Length == 1)
            {
                QualitySettings.SetQualityLevel(0, true);
            }

            if (tier == 0)
            {
                QualitySettings.shadows = ShadowQuality.HardOnly;
                QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Low;
                QualitySettings.shadowDistance = 20f;
                QualitySettings.lodBias = 0.7f;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                QualitySettings.globalTextureMipmapLimit = 1;
                QualitySettings.vSyncCount = 0;
            }
            else if (tier == 1)
            {
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Medium;
                QualitySettings.shadowDistance = 40f;
                QualitySettings.lodBias = 1.3f;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.vSyncCount = 0;
            }
            else
            {
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowResolution = UnityEngine.ShadowResolution.VeryHigh;
                QualitySettings.shadowDistance = 75f;
                QualitySettings.lodBias = 2.0f;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.vSyncCount = 1;
            }

            Screen.fullScreen = _fullscreen;
            if (_player != null)
            {
                _player.mouseSensitivity = _mouseSensitivity;
            }
            if (_beliungDebug != null)
            {
                _beliungDebug.enabled = (_state == MenuState.Gameplay) && _showDebugHud;
            }
        }

        public void PlayClickSfx() => PlaySfx(_sfxClick, 0.65f);

        private void PlaySfx(AudioClip clip, float scale = 1f)
        {
            if (_sfxSource != null && clip != null)
            {
                _sfxSource.PlayOneShot(clip, Mathf.Clamp01(_volSfx) * scale);
            }
        }

        // ==================== UI BUILDER ====================

        private void BuildMenuUi()
        {
            EnsureEventSystem();
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            _bgCaveSprite = MenuArtFactory.CreateLowPolyCaveWallSprite();
            _woodBeamSprite = MenuArtFactory.CreateWoodBeamSprite();
            _lanternSprite = MenuArtFactory.CreateLanternSprite();
            _lanternGlowSprite = MenuArtFactory.CreateLanternGlowSprite();
            _crystalSprite = MenuArtFactory.CreateCrystalClusterSprite();
            _goldPileSprite = MenuArtFactory.CreateGoldNuggetClusterSprite();
            _signboardSprite = MenuArtFactory.CreateSignboardSprite();
            _chainSprite = MenuArtFactory.CreateChainSprite();
            _plankBrassSprite = MenuArtFactory.CreatePlankButtonSprite(PlankVariant.Brass);
            _plankWoodSprite = MenuArtFactory.CreatePlankButtonSprite(PlankVariant.Wood);
            _plankDangerSprite = MenuArtFactory.CreatePlankButtonSprite(PlankVariant.Danger);
            _starFilledSprite = MenuArtFactory.CreateStarSprite(true);
            _starEmptySprite = MenuArtFactory.CreateStarSprite(false);
            _solidSprite = MenuArtFactory.CreateSolidSprite(Color.white);
            _circleKnobSprite = MenuArtFactory.CreateCircleSprite(32, new Color(0.98f, 0.95f, 0.85f), new Color(0.32f, 0.20f, 0.06f));

            var canvasGo = new GameObject("TambangEmas_MenuCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 250;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildCaveBackdrop(canvasGo.transform);
            BuildGameplayHud(canvasGo.transform);
            BuildMainMenuGroup(canvasGo.transform);
            BuildWinScreenGroup(canvasGo.transform);
            BuildModalLayer(canvasGo.transform);
            BuildToast(canvasGo.transform);
        }

        private void BuildGameplayHud(Transform parent)
        {
            _gameplayHudGroup = CreateUiObj("GameplayHudGroup", parent);
            StretchFull(_gameplayHudGroup);

            // Tombol Pause di tengah atas layar (selalu terlihat saat bermain, tidak menimpa HUD kiri/kanan)
            var pauseBtn = CreatePlankButton(_gameplayHudGroup.transform, "||  PAUSE  [Esc / P]", PlankVariant.Wood,
                Vector2.zero, new Vector2(236f, 44f), 17, () =>
                {
                    PlayClickSfx();
                    OpenPauseMenu();
                });
            var prt = pauseBtn.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -14f);

            // Petunjuk singkat tombol Alt untuk memunculkan kursor jika ingin klik langsung
            var hintLbl = CreateLabel("PauseCursorHint", _gameplayHudGroup.transform, "Tahan [Alt] / tekan [P] atau [Esc]", 13, FontStyle.Normal,
                new Color(0.95f, 0.90f, 0.78f, 0.85f), TextAnchor.UpperCenter,
                new Vector2(0f, 0f), new Vector2(260f, 22f), true);
            var hrt = hintLbl.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -62f);

            _gameplayHudGroup.SetActive(false);
        }

        private void EnsureEventSystem()
        {
            var existing = FindAnyObjectByType<EventSystem>();
            if (existing == null)
            {
                var esGo = new GameObject("EventSystem");
                existing = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
            else if (existing.GetComponent<InputSystemUIInputModule>() == null)
            {
                var old = existing.GetComponent<StandaloneInputModule>();
                if (old != null) Destroy(old);
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildCaveBackdrop(Transform parent)
        {
            _rootBackdrop = CreateUiObj("CaveBackdrop", parent);
            StretchFull(_rootBackdrop);

            // Low-poly cave wall
            var wall = CreateImage("Wall", _rootBackdrop.transform, _bgCaveSprite, Color.white);
            StretchFull(wall.gameObject);

            // Soft lantern radial glow + hanging lanterns (kiri & kanan atas)
            CreateAnchoredImage("Glow_Left", _rootBackdrop.transform, _lanternGlowSprite, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(280f, -265f), new Vector2(460f, 460f));
            CreateAnchoredImage("Glow_Right", _rootBackdrop.transform, _lanternGlowSprite, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-280f, -265f), new Vector2(460f, 460f));

            CreateAnchoredImage("Lantern_Left", _rootBackdrop.transform, _lanternSprite, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(280f, -72f), new Vector2(110f, 250f), new Vector2(0.5f, 1f));
            CreateAnchoredImage("Lantern_Right", _rootBackdrop.transform, _lanternSprite, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-280f, -72f), new Vector2(110f, 250f), new Vector2(0.5f, 1f));

            // Kristal biru kiri bawah & bongkahan emas kanan bawah
            CreateAnchoredImage("Crystals_BL", _rootBackdrop.transform, _crystalSprite, Color.white,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(104f, 0f), new Vector2(290f, 270f), new Vector2(0f, 0f));
            CreateAnchoredImage("GoldNuggets_BR", _rootBackdrop.transform, _goldPileSprite, Color.white,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-104f, 0f), new Vector2(360f, 180f), new Vector2(1f, 0f));

            // Bingkai balok kayu tambang (kiri, kanan, atas)
            var leftBeam = CreateImage("LeftBeam", _rootBackdrop.transform, _woodBeamSprite, Color.white);
            leftBeam.type = Image.Type.Sliced;
            var lrt = leftBeam.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 0.5f); lrt.anchoredPosition = Vector2.zero; lrt.sizeDelta = new Vector2(104f, 0f);

            var rightBeam = CreateImage("RightBeam", _rootBackdrop.transform, _woodBeamSprite, Color.white);
            rightBeam.type = Image.Type.Sliced;
            var rrt = rightBeam.rectTransform;
            rrt.anchorMin = new Vector2(1f, 0f); rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(1f, 0.5f); rrt.anchoredPosition = Vector2.zero; rrt.sizeDelta = new Vector2(104f, 0f);

            var topBeam = CreateImage("TopBeam", _rootBackdrop.transform, _woodBeamSprite, Color.white);
            topBeam.type = Image.Type.Sliced;
            var trt = topBeam.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f); trt.anchoredPosition = Vector2.zero; trt.sizeDelta = new Vector2(0f, 82f);
        }

        private void BuildMainMenuGroup(Transform parent)
        {
            _mainMenuGroup = CreateUiObj("MainMenuGroup", parent);
            StretchFull(_mainMenuGroup);

            // Rantai gantung papan judul
            CreateAnchoredImage("Chain_L", _mainMenuGroup.transform, _chainSprite, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-330f, -118f), new Vector2(28f, 92f));
            CreateAnchoredImage("Chain_R", _mainMenuGroup.transform, _chainSprite, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(330f, -118f), new Vector2(28f, 92f));

            // Papan judul kayu "TAMBANG EMAS"
            var sign = CreateImage("TitleSignboard", _mainMenuGroup.transform, _signboardSprite, Color.white);
            sign.type = Image.Type.Sliced;
            var srt = sign.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.anchoredPosition = new Vector2(0f, -155f);
            srt.sizeDelta = new Vector2(880f, 224f);

            CreateLabel("Title", sign.transform, "TAMBANG EMAS", 84, FontStyle.Bold,
                new Color(0.95f, 0.77f, 0.25f), TextAnchor.MiddleCenter,
                new Vector2(0f, 26f), new Vector2(820f, 100f), true);

            // Garis pemisah tipis emas
            CreateAnchoredImage("TitleRule", sign.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.7f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), new Vector2(560f, 2f));

            CreateLabel("Subtitle", sign.transform, "Turun ke dalam gua. Temukan emasnya.", 27, FontStyle.Normal,
                new Color(0.96f, 0.90f, 0.75f), TextAnchor.MiddleCenter,
                new Vector2(0f, -66f), new Vector2(780f, 44f), true);

            // 7 Tombol papan vertikal di tengah (Play -> Continue -> Settings -> Volume / Audio -> How to Play -> Credits -> Quit / Exit)
            float startY = 82f;
            float stepY = 74f;
            float btnW = 540f;
            float btnH = 58f;

            CreatePlankButton(_mainMenuGroup.transform, "Play", PlankVariant.Brass, new Vector2(0f, startY), new Vector2(btnW, 64f), 32, OnPlayClicked);
            var contBtn = CreatePlankButton(_mainMenuGroup.transform, "Continue", PlankVariant.Wood, new Vector2(0f, startY - stepY), new Vector2(btnW, btnH), 24, OnContinueClicked);
            _continueBg = contBtn.GetComponent<Image>();
            _continueLabel = contBtn.GetComponentInChildren<Text>();

            CreatePlankButton(_mainMenuGroup.transform, "Settings", PlankVariant.Wood, new Vector2(0f, startY - stepY * 2), new Vector2(btnW, btnH), 24, () => OpenSubPanel(SubPanel.Settings));
            CreatePlankButton(_mainMenuGroup.transform, "Volume / Audio", PlankVariant.Wood, new Vector2(0f, startY - stepY * 3), new Vector2(btnW, btnH), 24, () => OpenSubPanel(SubPanel.VolumeAudio));
            CreatePlankButton(_mainMenuGroup.transform, "How to Play", PlankVariant.Wood, new Vector2(0f, startY - stepY * 4), new Vector2(btnW, btnH), 24, () => OpenSubPanel(SubPanel.HowToPlay));
            CreatePlankButton(_mainMenuGroup.transform, "Credits", PlankVariant.Wood, new Vector2(0f, startY - stepY * 5), new Vector2(btnW, btnH), 24, () => OpenSubPanel(SubPanel.Credits));
            CreatePlankButton(_mainMenuGroup.transform, "Quit / Exit", PlankVariant.Danger, new Vector2(0f, startY - stepY * 6), new Vector2(btnW, btnH), 24, () => OpenSubPanel(SubPanel.QuitConfirm));
        }

        private void BuildWinScreenGroup(Transform parent)
        {
            _winGroup = CreateUiObj("WinScreenGroup", parent);
            StretchFull(_winGroup);

            var panel = CreateImage("WinPanel", _winGroup.transform, _signboardSprite, Color.white);
            panel.type = Image.Type.Sliced;
            var prt = panel.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = new Vector2(0f, -15f);
            prt.sizeDelta = new Vector2(860f, 710f);

            CreateLabel("WinTitle", panel.transform, "Tambang Ditaklukkan!", 56, FontStyle.Bold,
                new Color(0.96f, 0.78f, 0.26f), TextAnchor.MiddleCenter,
                new Vector2(0f, 260f), new Vector2(800f, 76f), true);

            CreateLabel("WinSubtitle", panel.transform, "Kamu Menang!", 34, FontStyle.Bold,
                new Color(0.97f, 0.91f, 0.78f), TextAnchor.MiddleCenter,
                new Vector2(0f, 198f), new Vector2(600f, 46f), true);

            CreateAnchoredImage("WinRule", panel.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.6f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(560f, 2f));

            // 3 Bintang pencapaian
            for (int i = 0; i < 3; i++)
            {
                float sx = (i - 1) * 116f;
                _winStars[i] = CreateAnchoredImage($"Star_{i}", panel.transform, _starFilledSprite, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(sx, 82f), new Vector2(98f, 98f));
            }

            // Badge "TERBAIK!" untuk 3 bintang penuh
            _winBestBadge = CreateUiObj("TerbaikBadge", panel.transform);
            var brt = _winBestBadge.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(235f, 65f);
            brt.sizeDelta = new Vector2(150f, 42f);
            brt.localRotation = Quaternion.Euler(0f, 0f, -12f);
            var bImg = _winBestBadge.AddComponent<Image>();
            bImg.sprite = _plankDangerSprite;
            bImg.type = Image.Type.Sliced;
            CreateLabel("TerbaikText", _winBestBadge.transform, "TERBAIK!", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(140f, 36f), true);

            // Dua kolom statistik: Emas terkumpul & Waktu penyelesaian
            CreateLabel("GoldLbl", panel.transform, "Emas terkumpul", 22, FontStyle.Normal,
                new Color(0.86f, 0.78f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(-180f, -12f), new Vector2(300f, 34f), true);
            _winGoldText = CreateLabel("GoldVal", panel.transform, "6 / 6", 54, FontStyle.Bold,
                new Color(0.98f, 0.80f, 0.28f), TextAnchor.MiddleCenter,
                new Vector2(-180f, -64f), new Vector2(300f, 68f), true);

            CreateAnchoredImage("StatDiv", panel.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.45f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -52f), new Vector2(2f, 110f));

            CreateLabel("TimeLbl", panel.transform, "Waktu penyelesaian", 22, FontStyle.Normal,
                new Color(0.86f, 0.78f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(180f, -12f), new Vector2(300f, 34f), true);
            _winTimeText = CreateLabel("TimeVal", panel.transform, "00:00", 54, FontStyle.Bold,
                new Color(0.98f, 0.94f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(180f, -64f), new Vector2(300f, 68f), true);

            _winBestText = CreateLabel("BestTime", panel.transform, "Rekor terbaik: 00:00", 19, FontStyle.Normal,
                new Color(0.84f, 0.76f, 0.60f), TextAnchor.MiddleCenter,
                new Vector2(180f, -112f), new Vector2(320f, 32f), true);

            CreatePlankButton(panel.transform, "Main Lagi", PlankVariant.Brass, new Vector2(0f, -196f), new Vector2(480f, 64f), 28, OnMainLagiClicked);
            CreatePlankButton(panel.transform, "Menu Utama", PlankVariant.Wood, new Vector2(0f, -274f), new Vector2(480f, 54f), 23, OnReturnToMainMenuClicked);
        }

        private void BuildModalLayer(Transform parent)
        {
            _modalDimmer = CreateUiObj("ModalDimmer", parent);
            StretchFull(_modalDimmer);
            var dimImg = _modalDimmer.AddComponent<Image>();
            dimImg.sprite = _solidSprite;
            dimImg.color = new Color(0f, 0f, 0f, 0.68f);

            BuildPausePanel(_modalDimmer.transform);
            BuildVolumePanel(_modalDimmer.transform);
            BuildSettingsPanel(_modalDimmer.transform);
            BuildHowToPlayPanel(_modalDimmer.transform);
            BuildCreditsPanel(_modalDimmer.transform);
            BuildQuitConfirmPanel(_modalDimmer.transform);
        }

        private void BuildPausePanel(Transform parent)
        {
            _pauseGroup = CreateImage("PausePanel", parent, _signboardSprite, Color.white).gameObject;
            _pauseGroup.GetComponent<Image>().type = Image.Type.Sliced;
            var prt = _pauseGroup.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(620f, 620f);

            CreateLabel("Title", _pauseGroup.transform, "PERMAINAN DIJEDA", 42, FontStyle.Bold,
                new Color(0.95f, 0.77f, 0.25f), TextAnchor.MiddleCenter,
                new Vector2(0f, 240f), new Vector2(560f, 56f), true);

            CreateAnchoredImage("Rule", _pauseGroup.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.65f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 196f), new Vector2(460f, 2f));

            CreatePlankButton(_pauseGroup.transform, "Lanjutkan", PlankVariant.Brass, new Vector2(0f, 126f), new Vector2(460f, 60f), 26, ResumeFromPause);
            CreatePlankButton(_pauseGroup.transform, "Settings", PlankVariant.Wood, new Vector2(0f, 50f), new Vector2(460f, 54f), 22, () => OpenSubPanel(SubPanel.Settings, true));
            CreatePlankButton(_pauseGroup.transform, "Volume / Audio", PlankVariant.Wood, new Vector2(0f, -18f), new Vector2(460f, 54f), 22, () => OpenSubPanel(SubPanel.VolumeAudio, true));
            CreatePlankButton(_pauseGroup.transform, "How to Play", PlankVariant.Wood, new Vector2(0f, -86f), new Vector2(460f, 54f), 22, () => OpenSubPanel(SubPanel.HowToPlay, true));
            CreatePlankButton(_pauseGroup.transform, "Menu Utama", PlankVariant.Wood, new Vector2(0f, -154f), new Vector2(460f, 54f), 22, OnReturnToMainMenuClicked);
            CreatePlankButton(_pauseGroup.transform, "Quit / Exit", PlankVariant.Danger, new Vector2(0f, -222f), new Vector2(460f, 54f), 22, () => OpenSubPanel(SubPanel.QuitConfirm, true));
        }

        private void BuildVolumePanel(Transform parent)
        {
            _panelVolume = CreateSubModalBase("VolumePanel", parent, "Volume / Audio", new Vector2(880f, 540f));

            _masterSlider = CreateAudioSliderRow(_panelVolume.transform, "Master", 100f, _volMaster, out _masterPctText, v =>
            {
                _volMaster = v;
                _masterPctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });
            _musicSlider = CreateAudioSliderRow(_panelVolume.transform, "Musik", 36f, _volMusic, out _musicPctText, v =>
            {
                _volMusic = v;
                _musicPctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });
            _sfxSlider = CreateAudioSliderRow(_panelVolume.transform, "Efek suara", -28f, _volSfx, out _sfxPctText, v =>
            {
                _volSfx = v;
                _sfxPctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });
            _ambienceSlider = CreateAudioSliderRow(_panelVolume.transform, "Suasana gua", -92f, _volAmbience, out _ambiencePctText, v =>
            {
                _volAmbience = v;
                _ambiencePctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });

            CreatePlankButton(_panelVolume.transform, "Kembali", PlankVariant.Wood, new Vector2(0f, -190f), new Vector2(420f, 54f), 23, CloseSubPanel);
        }

        private void SyncVolumeUi()
        {
            if (_masterSlider != null) _masterSlider.SetValueWithoutNotify(_volMaster);
            if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(_volMusic);
            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(_volSfx);
            if (_ambienceSlider != null) _ambienceSlider.SetValueWithoutNotify(_volAmbience);
            if (_masterPctText != null) _masterPctText.text = $"{Mathf.RoundToInt(_volMaster * 100f)}%";
            if (_musicPctText != null) _musicPctText.text = $"{Mathf.RoundToInt(_volMusic * 100f)}%";
            if (_sfxPctText != null) _sfxPctText.text = $"{Mathf.RoundToInt(_volSfx * 100f)}%";
            if (_ambiencePctText != null) _ambiencePctText.text = $"{Mathf.RoundToInt(_volAmbience * 100f)}%";
        }

        private void BuildSettingsPanel(Transform parent)
        {
            _panelSettings = CreateSubModalBase("SettingsPanel", parent, "Settings", new Vector2(880f, 590f));

            // Baris 1: Kualitas Grafik (Rendah / Sedang / Tinggi)
            CreateLabel("QLbl", _panelSettings.transform, "Kualitas Grafik", 24, FontStyle.Bold,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(-210f, 118f), new Vector2(300f, 40f), true);

            string[] qLabels = { "Rendah", "Sedang", "Tinggi" };
            _qualityButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var qBtn = CreatePlankButton(_panelSettings.transform, qLabels[i], PlankVariant.Wood,
                    new Vector2(20f + i * 140f, 118f), new Vector2(128f, 44f), 19, () =>
                    {
                        PlayClickSfx();
                        _qualityIdx = idx;
                        ApplyGameplaySettings();
                        SyncSettingsUi();
                        SaveSettingsToPrefs();
                    });
                _qualityButtons[i] = qBtn;
            }

            // Baris 2: Mode Layar
            CreateLabel("FSLbl", _panelSettings.transform, "Mode Layar", 24, FontStyle.Bold,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(-210f, 52f), new Vector2(300f, 40f), true);

            var fsBtn = CreatePlankButton(_panelSettings.transform, "Layar Penuh", PlankVariant.Wood,
                new Vector2(160f, 52f), new Vector2(408f, 46f), 20, () =>
                {
                    PlayClickSfx();
                    _fullscreen = !_fullscreen;
                    ApplyGameplaySettings();
                    SyncSettingsUi();
                });
            _fullscreenBtnText = fsBtn.GetComponentInChildren<Text>();

            // Baris 3: Sensitivitas Kamera
            _sensSlider = CreateSliderRow(_panelSettings.transform, "Sensitivitas Kamera", -16f, 0.06f, 0.45f, _mouseSensitivity, out _sensValueText, v =>
            {
                _mouseSensitivity = v;
                _sensValueText.text = $"{v:0.00}";
                ApplyGameplaySettings();
            });

            // Baris 4: Debug Beliung
            CreateLabel("DbgLbl", _panelSettings.transform, "Info Debug Layar", 24, FontStyle.Bold,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(-210f, -82f), new Vector2(300f, 40f), true);

            var dbgBtn = CreatePlankButton(_panelSettings.transform, "Nonaktif", PlankVariant.Wood,
                new Vector2(160f, -82f), new Vector2(408f, 46f), 20, () =>
                {
                    PlayClickSfx();
                    _showDebugHud = !_showDebugHud;
                    ApplyGameplaySettings();
                    SyncSettingsUi();
                });
            _debugBtnText = dbgBtn.GetComponentInChildren<Text>();

            // Baris 5: Reset progres Continue
            var resetBtn = CreatePlankButton(_panelSettings.transform, "Hapus Progres Tersimpan", PlankVariant.Danger,
                new Vector2(0f, -150f), new Vector2(420f, 46f), 20, () =>
                {
                    PlayClickSfx();
                    ClearProgressSave();
                    RefreshContinueButton();
                    SyncSettingsUi();
                    ShowToast("Progres tersimpan berhasil dihapus.");
                });
            _saveStatusText = CreateLabel("SaveStat", _panelSettings.transform, "", 16, FontStyle.Normal,
                new Color(0.86f, 0.78f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(0f, -188f), new Vector2(560f, 26f), true);

            CreatePlankButton(_panelSettings.transform, "Kembali", PlankVariant.Wood, new Vector2(0f, -234f), new Vector2(420f, 54f), 23, CloseSubPanel);
        }

        private void SyncSettingsUi()
        {
            int selBtn = Mathf.Clamp(_qualityIdx, 0, 2);
            if (_qualityButtons != null)
            {
                for (int i = 0; i < _qualityButtons.Length; i++)
                {
                    if (_qualityButtons[i] == null) continue;
                    bool active = (i == selBtn);
                    _qualityButtons[i].GetComponent<Image>().sprite = active ? _plankBrassSprite : _plankWoodSprite;
                    _qualityButtons[i].GetComponentInChildren<Text>().color = active ? new Color(0.11f, 0.07f, 0.02f) : new Color(0.98f, 0.94f, 0.84f);
                }
            }
            if (_fullscreenBtnText != null) _fullscreenBtnText.text = _fullscreen ? "Layar Penuh (Aktif)" : "Mode Jendela";
            if (_debugBtnText != null) _debugBtnText.text = _showDebugHud ? "Aktif" : "Nonaktif";
            if (_sensSlider != null) _sensSlider.SetValueWithoutNotify(_mouseSensitivity);
            if (_sensValueText != null) _sensValueText.text = $"{_mouseSensitivity:0.00}";
            if (_saveStatusText != null)
                _saveStatusText.text = HasSavedProgress() ? "Status Save: Ada progres tersimpan untuk Continue." : "Status Save: Kosong.";
        }

        private void BuildHowToPlayPanel(Transform parent)
        {
            _panelHowToPlay = CreateSubModalBase("HowToPlayPanel", parent, "How to Play", new Vector2(920f, 600f));

            string guide =
                "KONTROL PERMAINAN\n" +
                "• [W A S D] / Panah  :  Berjalan menjelajahi tambang\n" +
                "• [Shift] + Gerak     :  Berlari lebih cepat\n" +
                "• [Spasi]             :  Melompat melewati rintangan\n" +
                "• [Mouse]             :  Putar arah kamera\n" +
                "• [E]                 :  Ambil Beliung, Tarik Tuas Lift, Bicara NPC, Ambil & Tukar Emas\n" +
                "• [F]                 :  Gali titik emas dengan Beliung\n" +
                "• [Esc]               :  Buka Menu Jeda\n\n" +
                "TUJUAN MISI\n" +
                "1. Ambil alat gali (Beliung) di Pos Mandor Gubuk terlebih dahulu.\n" +
                "2. Naik Lift menuju Lapisan 1, 2, dan 3 untuk mencari urat emas.\n" +
                "3. Waspadai jurang dalam dan serangan hewan bawah tanah sebelum lorong!\n" +
                "4. Kumpulkan semua emas & tukarkan di Tempat Kerja Bengkel Tambang.";

            CreateLabel("GuideText", _panelHowToPlay.transform, guide, 20, FontStyle.Normal,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.UpperLeft,
                new Vector2(0f, -12f), new Vector2(820f, 360f), true);

            CreatePlankButton(_panelHowToPlay.transform, "Kembali", PlankVariant.Wood, new Vector2(0f, -236f), new Vector2(420f, 54f), 23, CloseSubPanel);
        }

        private void BuildCreditsPanel(Transform parent)
        {
            _panelCredits = CreateSubModalBase("CreditsPanel", parent, "Credits", new Vector2(840f, 520f));

            string credits =
                "TAMBANG EMAS\n" +
                "\"Turun ke dalam gua. Temukan emasnya.\"\n\n" +
                "Konsep Game, Desain Dunia & Level\n" +
                "Dikembangkan dengan Unity 6 & Blender\n\n" +
                "Desain Antarmuka (UI)\n" +
                "Tambang Emas – Main Menu Konsep Figma\n\n" +
                "Terima kasih telah bermain!";

            CreateLabel("CreditsText", _panelCredits.transform, credits, 22, FontStyle.Normal,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(0f, -6f), new Vector2(740f, 300f), true);

            CreatePlankButton(_panelCredits.transform, "Kembali", PlankVariant.Wood, new Vector2(0f, -194f), new Vector2(420f, 54f), 23, CloseSubPanel);
        }

        private void BuildQuitConfirmPanel(Transform parent)
        {
            _panelQuitConfirm = CreateSubModalBase("QuitConfirmPanel", parent, "Quit / Exit", new Vector2(720f, 400f));

            CreateLabel("ConfirmMsg", _panelQuitConfirm.transform,
                "Apakah kamu yakin ingin keluar dari permainan Tambang Emas?", 24, FontStyle.Normal,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(0f, 18f), new Vector2(620f, 90f), true);

            CreatePlankButton(_panelQuitConfirm.transform, "Ya, Keluar", PlankVariant.Danger, new Vector2(-145f, -110f), new Vector2(260f, 56f), 23, ConfirmQuitGame);
            CreatePlankButton(_panelQuitConfirm.transform, "Batal", PlankVariant.Wood, new Vector2(145f, -110f), new Vector2(260f, 56f), 23, CloseSubPanel);
        }

        private void BuildToast(Transform parent)
        {
            _toastObj = CreateImage("ToastBanner", parent, _signboardSprite, Color.white).gameObject;
            _toastObj.GetComponent<Image>().type = Image.Type.Sliced;
            var trt = _toastObj.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0f);
            trt.anchoredPosition = new Vector2(0f, 70f);
            trt.sizeDelta = new Vector2(680f, 64f);
            _toastText = CreateLabel("ToastText", _toastObj.transform, "", 22, FontStyle.Bold,
                new Color(1f, 0.92f, 0.70f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(640f, 52f), true);
            _toastObj.SetActive(false);
        }

        private void ShowToast(string msg)
        {
            if (_toastObj == null || _toastText == null) return;
            _toastText.text = msg;
            _toastObj.SetActive(true);
            if (_toastCoroutine != null) StopCoroutine(_toastCoroutine);
            _toastCoroutine = StartCoroutine(HideToastAfterDelay(2.4f));
        }

        private IEnumerator HideToastAfterDelay(float sec)
        {
            yield return new WaitForSecondsRealtime(sec);
            if (_toastObj != null) _toastObj.SetActive(false);
        }

        // ==================== UI PRIMITIVES ====================

        private GameObject CreateSubModalBase(string name, Transform parent, string title, Vector2 size)
        {
            var panel = CreateImage(name, parent, _signboardSprite, Color.white);
            panel.type = Image.Type.Sliced;
            var rt = panel.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;

            float topY = size.y * 0.5f - 62f;
            CreateLabel("Title", panel.transform, title, 46, FontStyle.Bold,
                new Color(0.95f, 0.77f, 0.25f), TextAnchor.MiddleCenter,
                new Vector2(0f, topY), new Vector2(size.x - 80f, 64f), true);

            CreateAnchoredImage("Rule", panel.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.75f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, topY - 46f), new Vector2(size.x - 160f, 2f));

            return panel.gameObject;
        }

        private Button CreatePlankButton(Transform parent, string label, PlankVariant variant, Vector2 anchoredPos, Vector2 size, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            Sprite spr = variant == PlankVariant.Brass ? _plankBrassSprite : (variant == PlankVariant.Danger ? _plankDangerSprite : _plankWoodSprite);
            Color textCol = variant == PlankVariant.Brass ? new Color(0.11f, 0.07f, 0.02f, 1f) : new Color(0.98f, 0.94f, 0.84f, 1f);

            var go = CreateUiObj("Btn_" + label, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = spr;
            img.type = Image.Type.Sliced;

            var btn = go.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.10f, 1.04f, 1f);
            cb.pressedColor = new Color(0.84f, 0.80f, 0.76f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var txt = CreateLabel("Label", go.transform, label, fontSize, FontStyle.Bold, textCol, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(size.x - 40f, size.y - 8f), variant != PlankVariant.Brass);
            txt.raycastTarget = false;

            return btn;
        }

        private Slider CreateAudioSliderRow(Transform parent, string label, float yPos, float initialVal, out Text pctLabel, UnityEngine.Events.UnityAction<float> onChanged)
        {
            return CreateSliderRow(parent, label, yPos, 0f, 1f, initialVal, out pctLabel, onChanged, true);
        }

        private Slider CreateSliderRow(Transform parent, string label, float yPos, float minVal, float maxVal, float initialVal, out Text valLabel, UnityEngine.Events.UnityAction<float> onChanged, bool asPercent = false)
        {
            CreateLabel("Lbl_" + label, parent, label, 24, FontStyle.Bold,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(-215f, yPos), new Vector2(290f, 40f), true);

            var sliderGo = CreateUiObj("Slider_" + label, parent);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(95f, yPos);
            srt.sizeDelta = new Vector2(330f, 30f);

            var bg = CreateAnchoredImage("Track", sliderGo.transform, _solidSprite, new Color(0.15f, 0.09f, 0.04f, 1f),
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 14f));
            bg.rectTransform.offsetMin = new Vector2(0f, -7f);
            bg.rectTransform.offsetMax = new Vector2(0f, 7f);

            var fillArea = CreateUiObj("FillArea", sliderGo.transform);
            StretchFull(fillArea);
            var fillImg = CreateImage("Fill", fillArea.transform, _solidSprite, new Color(0.87f, 0.65f, 0.18f, 1f));
            fillImg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            fillImg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            fillImg.rectTransform.offsetMin = new Vector2(0f, -7f);
            fillImg.rectTransform.offsetMax = new Vector2(0f, 7f);

            var handleArea = CreateUiObj("HandleArea", sliderGo.transform);
            StretchFull(handleArea);
            var handleImg = CreateAnchoredImage("Handle", handleArea.transform, _circleKnobSprite, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(28f, 28f));

            var slider = sliderGo.AddComponent<Slider>();
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.value = initialVal;
            slider.fillRect = fillImg.rectTransform;
            slider.handleRect = handleImg.rectTransform;
            slider.targetGraphic = handleImg;
            slider.onValueChanged.AddListener(onChanged);

            string initTxt = asPercent ? $"{Mathf.RoundToInt(initialVal * 100f)}%" : $"{initialVal:0.00}";
            valLabel = CreateLabel("Val_" + label, parent, initTxt, 23, FontStyle.Normal,
                new Color(0.95f, 0.80f, 0.34f), TextAnchor.MiddleRight,
                new Vector2(325f, yPos), new Vector2(90f, 40f), true);

            return slider;
        }

        private GameObject CreateUiObj(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            return go;
        }

        private void StretchFull(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private Image CreateImage(string name, Transform parent, Sprite sprite, Color tint)
        {
            var go = CreateUiObj(name, parent);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            return img;
        }

        private Image CreateAnchoredImage(string name, Transform parent, Sprite sprite, Color tint,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Vector2? pivot = null)
        {
            var img = CreateImage(name, parent, sprite, tint);
            var rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return img;
        }

        private Text CreateLabel(string name, Transform parent, string content, int fontSize, FontStyle style,
            Color color, TextAnchor align, Vector2 pos, Vector2 size, bool withShadow)
        {
            var go = CreateUiObj(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var txt = go.AddComponent<Text>();
            txt.font = _uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            if (withShadow)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
                sh.effectDistance = new Vector2(2f, -2f);
            }
            return txt;
        }

        private static string FormatMinutesSeconds(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }

        // ==================== PROCEDURAL AUDIO FALLBACKS ====================

        private static AudioClip CreateToneClip(float fStart, float fEnd, float duration, float amp)
        {
            int sr = 22050;
            int samples = Mathf.Max(256, Mathf.CeilToInt(sr * duration));
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * amp;
            }
            var clip = AudioClip.Create("UI_Tone", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWinFanfareClip()
        {
            int sr = 22050;
            float dur = 0.85f;
            int samples = Mathf.CeilToInt(sr * dur);
            float[] data = new float[samples];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                int nIdx = Mathf.Clamp((int)(t * notes.Length), 0, notes.Length - 1);
                float localT = (t * notes.Length) - nIdx;
                float env = Mathf.Exp(-localT * 3.5f);
                data[i] = Mathf.Sin(2f * Mathf.PI * notes[nIdx] * ((float)i / sr)) * env * 0.25f;
            }
            var clip = AudioClip.Create("Win_Fanfare", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateAmbientDroneClip(bool caveWind)
        {
            int sr = 22050;
            int samples = sr * 2;
            float[] data = new float[samples];
            var rng = new System.Random(caveWind ? 111 : 222);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float sec = (float)i / sr;
                if (caveWind)
                {
                    float white = ((float)rng.NextDouble() * 2f - 1f) * 0.14f;
                    lp = Mathf.Lerp(lp, white, 0.04f);
                    float hum = Mathf.Sin(2f * Mathf.PI * 55f * sec) * 0.03f;
                    data[i] = lp + hum;
                }
                else
                {
                    float c1 = Mathf.Sin(2f * Mathf.PI * 110f * sec);
                    float c2 = Mathf.Sin(2f * Mathf.PI * 164.81f * sec);
                    float c3 = Mathf.Sin(2f * Mathf.PI * 220f * sec);
                    data[i] = (c1 + c2 * 0.6f + c3 * 0.4f) * 0.04f;
                }
            }
            var clip = AudioClip.Create(caveWind ? "Cave_Ambience" : "Mine_Music", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
