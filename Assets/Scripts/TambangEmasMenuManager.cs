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
        private bool _subReturnToSettings;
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
        private Font _titleFont;
        private Font _goldButtonFont;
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
        private Sprite _blackGradientSprite;
        private Sprite _sleekBrassSprite, _sleekDarkSprite, _sleekDangerSprite;
        private Sprite _bgCaveSprite, _woodBeamSprite, _lanternSprite, _lanternGlowSprite;
        private Sprite _crystalSprite, _goldPileSprite, _signboardSprite, _chainSprite;
        private Sprite _plankBrassSprite, _plankWoodSprite, _plankDangerSprite;
        private Sprite _solidSprite, _circleKnobSprite;

        // Live 3D Main Menu Diorama (menggunakan karakter 3D, beliung, rel, gerobak & emas asli dari scene)
        private GameObject _menuDioramaRoot;
        private Camera _menuDioramaCam;
        private Camera _gameplayMainCam;
        private Light _dioramaLanternLight;
        private float _dioramaLanternBaseIntensity = 5.5f;
        private Vector3 _dioramaCamBasePos;
        private Quaternion _dioramaCamBaseRot;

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

            // Main Menu 3D Diorama dibiarkan diam/statis sesuai permintaan (tanpa animasi bergerak)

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
            SetDioramaActive(true);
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
            SetDioramaActive(false);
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
            SetDioramaActive(false);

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
            if (_winBestText != null) _winBestText.text = $"Best record: {FormatMinutesSeconds(prevBest)}";
            if (_winBestBadge != null) _winBestBadge.SetActive(stars == 3);

            _canvas.gameObject.SetActive(true);
            SetDioramaActive(true);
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
                ShowToast("No saved progress yet. Press Play to start!");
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

        private void OpenSubPanel(SubPanel panel, bool fromPause = false, bool returnToSettings = false)
        {
            PlayClickSfx();
            _subPanel = panel;
            _openedSubFromPause = fromPause;
            _subReturnToSettings = returnToSettings;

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

            if (_subReturnToSettings)
            {
                _subReturnToSettings = false;
                _subPanel = SubPanel.Settings;
                HideSubContentOnly();
                SyncSettingsUi();
                _modalDimmer.SetActive(true);
                _panelSettings.SetActive(true);
                return;
            }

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
                _continueLabel.text = "C O N T I N U E";
                _continueLabel.color = hasSave ? Color.white : new Color(0.55f, 0.50f, 0.42f, 0.65f);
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
            Font legacyFallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (legacyFallback == null) legacyFallback = Resources.GetBuiltinResource<Font>("Arial.ttf");

            _uiFont = TryCreateDynamicFont(new[] { "Bahnschrift", "Trebuchet MS", "Segoe UI", "Arial" }, 26) ?? legacyFallback;
            _goldButtonFont = TryCreateDynamicFont(new[] { "Book Antiqua", "Palatino Linotype", "Constantia", "Georgia" }, 42) ?? _uiFont;
            _titleFont = TryCreateDynamicFont(new[] { "Book Antiqua", "Palatino Linotype", "Constantia", "Georgia" }, 76) ?? _goldButtonFont;

            _blackGradientSprite = CreateLeftBlackGradientSprite();
            _sleekBrassSprite = CreateSleekButtonSprite(PlankVariant.Brass);
            _sleekDarkSprite = CreateSleekButtonSprite(PlankVariant.Wood);
            _sleekDangerSprite = CreateSleekButtonSprite(PlankVariant.Danger);
            _bgCaveSprite = MenuArtFactory.CreateLowPolyCaveWallSprite();
            _woodBeamSprite = MenuArtFactory.CreateWoodBeamSprite();
            _lanternSprite = MenuArtFactory.CreateLanternSprite();
            _lanternGlowSprite = MenuArtFactory.CreateLanternGlowSprite();
            _crystalSprite = MenuArtFactory.CreateCrystalClusterSprite();
            _goldPileSprite = MenuArtFactory.CreateGoldNuggetClusterSprite();
            _signboardSprite = MenuArtFactory.CreateSignboardSprite();
            _chainSprite = MenuArtFactory.CreateChainSprite();
            _plankBrassSprite = _sleekBrassSprite;
            _plankWoodSprite = _sleekDarkSprite;
            _plankDangerSprite = _sleekDangerSprite;
            _starFilledSprite = MenuArtFactory.CreateStarSprite(true);
            _starEmptySprite = MenuArtFactory.CreateStarSprite(false);
            _solidSprite = MenuArtFactory.CreateSolidSprite(Color.white);
            _circleKnobSprite = MenuArtFactory.CreateCircleSprite(32, new Color(0.98f, 0.95f, 0.85f), new Color(0.32f, 0.20f, 0.06f));

            BuildMenuDiorama();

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
                Vector2.zero, new Vector2(276f, 52f), 20, () =>
                {
                    PlayClickSfx();
                    OpenPauseMenu();
                });
            var prt = pauseBtn.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -14f);

            // Petunjuk singkat tombol Alt untuk memunculkan kursor jika ingin klik langsung
            var hintLbl = CreateLabel("PauseCursorHint", _gameplayHudGroup.transform, "Hold [Alt] / press [P] or [Esc]", 15, FontStyle.Normal,
                new Color(0.95f, 0.90f, 0.78f, 0.90f), TextAnchor.UpperCenter,
                new Vector2(0f, 0f), new Vector2(300f, 24f), true);
            var hrt = hintLbl.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -70f);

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

            // Transparent center-right so the live 3D Diorama (miner + pickaxe + rails + gold cart) shines through!
            // Smooth dark black gradient on left & top/bottom edges for clean AAA menu contrast.
            var grad = CreateImage("LeftBlackGradient", _rootBackdrop.transform, _blackGradientSprite, Color.white);
            StretchFull(grad.gameObject);
            grad.raycastTarget = false;

            CreateAnchoredImage("TopGoldAccent", _rootBackdrop.transform, _solidSprite, new Color(0.84f, 0.62f, 0.18f, 0.35f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 3f), new Vector2(0.5f, 1f)).raycastTarget = false;
            CreateAnchoredImage("BottomGoldAccent", _rootBackdrop.transform, _solidSprite, new Color(0.84f, 0.62f, 0.18f, 0.28f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f), new Vector2(0.5f, 0f)).raycastTarget = false;
        }

        private void BuildMainMenuGroup(Transform parent)
        {
            _mainMenuGroup = CreateUiObj("MainMenuGroup", parent);
            StretchFull(_mainMenuGroup);

            // Left-aligned gold emblem title & pure text-only menu buttons (no colored button boxes!)
            float leftMargin = 112f;

            // Ornamental gold filigree top bar + diamond accent
            CreateAnchoredImage("EyebrowAccent", _mainMenuGroup.transform, _solidSprite, new Color(0.96f, 0.76f, 0.22f, 0.95f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftMargin, 294f), new Vector2(36f, 3f), new Vector2(0f, 0.5f));

            CreateAnchoredLabel("Eyebrow", _mainMenuGroup.transform, "◆  GOLD RUSH EXPEDITION  ◆", 16, FontStyle.Bold,
                new Color(0.95f, 0.76f, 0.28f, 0.95f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftMargin + 46f, 294f), new Vector2(520f, 32f), true, false);

            var titleTxt = CreateAnchoredLabel("Title", _mainMenuGroup.transform, "GOLD MINE", 96, FontStyle.Bold,
                new Color(1.00f, 0.83f, 0.26f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftMargin, 218f), new Vector2(760f, 118f), true, true);
            var titleOutline = titleTxt.gameObject.AddComponent<Outline>();
            titleOutline.effectColor = new Color(0.18f, 0.09f, 0.01f, 0.98f);
            titleOutline.effectDistance = new Vector2(3.5f, -3.5f);

            // Double engraved gold rule underneath title
            CreateAnchoredImage("TitleRuleMain", _mainMenuGroup.transform, _solidSprite, new Color(0.98f, 0.78f, 0.22f, 0.92f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftMargin, 148f), new Vector2(430f, 3f), new Vector2(0f, 0.5f));
            CreateAnchoredImage("TitleRuleThin", _mainMenuGroup.transform, _solidSprite, new Color(0.76f, 0.54f, 0.14f, 0.65f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftMargin, 140f), new Vector2(320f, 1.5f), new Vector2(0f, 0.5f));

            CreateAnchoredLabel("Subtitle", _mainMenuGroup.transform, "Descend into the cave. Claim the gold.", 22, FontStyle.Italic,
                new Color(0.94f, 0.88f, 0.72f, 0.94f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftMargin, 104f), new Vector2(560f, 38f), true, false);

            // Text-only menu items (NO background boxes!) using gold-emblem display font
            float startY = 12f;
            float stepY = 66f;
            float hitW = 360f;

            CreateTextOnlyMenuButton(_mainMenuGroup.transform, "◆  P L A Y", leftMargin, startY, hitW, 56f, 36,
                new Color(1.00f, 0.84f, 0.28f, 1f), new Color(1.00f, 0.96f, 0.72f, 1f), OnPlayClicked);

            var contBtn = CreateTextOnlyMenuButton(_mainMenuGroup.transform, "C O N T I N U E", leftMargin, startY - stepY, hitW, 50f, 27,
                new Color(0.92f, 0.82f, 0.56f, 1f), new Color(1.00f, 0.90f, 0.45f, 1f), OnContinueClicked);
            _continueBg = null;
            _continueLabel = contBtn.GetComponentInChildren<Text>();

            CreateTextOnlyMenuButton(_mainMenuGroup.transform, "S E T T I N G S", leftMargin, startY - stepY * 2, hitW, 50f, 27,
                new Color(0.92f, 0.82f, 0.56f, 1f), new Color(1.00f, 0.90f, 0.45f, 1f), () => OpenSubPanel(SubPanel.Settings));

            CreateTextOnlyMenuButton(_mainMenuGroup.transform, "Q U I T", leftMargin, startY - stepY * 3, hitW, 48f, 25,
                new Color(0.84f, 0.44f, 0.36f, 0.95f), new Color(1.00f, 0.65f, 0.55f, 1f), () => OpenSubPanel(SubPanel.QuitConfirm));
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

            CreateLabel("WinTitle", panel.transform, "Mine Conquered!", 58, FontStyle.Bold,
                new Color(0.96f, 0.78f, 0.26f), TextAnchor.MiddleCenter,
                new Vector2(0f, 260f), new Vector2(800f, 76f), true);

            CreateLabel("WinSubtitle", panel.transform, "You Win!", 36, FontStyle.Bold,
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
            CreateLabel("TerbaikText", _winBestBadge.transform, "BEST!", 21, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(140f, 36f), true);

            // Dua kolom statistik: Emas terkumpul & Waktu penyelesaian
            CreateLabel("GoldLbl", panel.transform, "Gold collected", 23, FontStyle.Normal,
                new Color(0.86f, 0.78f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(-180f, -12f), new Vector2(300f, 34f), true);
            _winGoldText = CreateLabel("GoldVal", panel.transform, "6 / 6", 54, FontStyle.Bold,
                new Color(0.98f, 0.80f, 0.28f), TextAnchor.MiddleCenter,
                new Vector2(-180f, -64f), new Vector2(300f, 68f), true);

            CreateAnchoredImage("StatDiv", panel.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.45f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -52f), new Vector2(2f, 110f));

            CreateLabel("TimeLbl", panel.transform, "Completion time", 23, FontStyle.Normal,
                new Color(0.86f, 0.78f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(180f, -12f), new Vector2(300f, 34f), true);
            _winTimeText = CreateLabel("TimeVal", panel.transform, "00:00", 54, FontStyle.Bold,
                new Color(0.98f, 0.94f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(180f, -64f), new Vector2(300f, 68f), true);

            _winBestText = CreateLabel("BestTime", panel.transform, "Best record: 00:00", 20, FontStyle.Normal,
                new Color(0.84f, 0.76f, 0.60f), TextAnchor.MiddleCenter,
                new Vector2(180f, -112f), new Vector2(320f, 32f), true);

            CreatePlankButton(panel.transform, "Play Again", PlankVariant.Brass, new Vector2(0f, -196f), new Vector2(480f, 64f), 28, OnMainLagiClicked);
            CreatePlankButton(panel.transform, "Main Menu", PlankVariant.Wood, new Vector2(0f, -274f), new Vector2(480f, 54f), 23, OnReturnToMainMenuClicked);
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
            prt.sizeDelta = new Vector2(680f, 660f);

            CreateLabel("Title", _pauseGroup.transform, "GAME PAUSED", 46, FontStyle.Bold,
                new Color(0.95f, 0.77f, 0.25f), TextAnchor.MiddleCenter,
                new Vector2(0f, 256f), new Vector2(600f, 58f), true);

            CreateAnchoredImage("Rule", _pauseGroup.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.65f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(500f, 2f));

            CreatePlankButton(_pauseGroup.transform, "Resume", PlankVariant.Brass, new Vector2(0f, 128f), new Vector2(500f, 64f), 28, ResumeFromPause);
            CreatePlankButton(_pauseGroup.transform, "Settings", PlankVariant.Wood, new Vector2(0f, 44f), new Vector2(500f, 58f), 24, () => OpenSubPanel(SubPanel.Settings, true));
            CreatePlankButton(_pauseGroup.transform, "How to Play", PlankVariant.Wood, new Vector2(0f, -32f), new Vector2(500f, 58f), 24, () => OpenSubPanel(SubPanel.HowToPlay, true));
            CreatePlankButton(_pauseGroup.transform, "Main Menu", PlankVariant.Wood, new Vector2(0f, -108f), new Vector2(500f, 58f), 24, OnReturnToMainMenuClicked);
            CreatePlankButton(_pauseGroup.transform, "Quit / Exit", PlankVariant.Danger, new Vector2(0f, -184f), new Vector2(500f, 58f), 24, () => OpenSubPanel(SubPanel.QuitConfirm, true));
        }

        private void BuildVolumePanel(Transform parent)
        {
            _panelVolume = CreateSubModalBase("VolumePanel", parent, "Volume / Audio", new Vector2(940f, 580f));

            _masterSlider = CreateAudioSliderRow(_panelVolume.transform, "Master", 108f, _volMaster, out _masterPctText, v =>
            {
                _volMaster = v;
                _masterPctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });
            _musicSlider = CreateAudioSliderRow(_panelVolume.transform, "Music", 40f, _volMusic, out _musicPctText, v =>
            {
                _volMusic = v;
                _musicPctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });
            _sfxSlider = CreateAudioSliderRow(_panelVolume.transform, "Sound Effects", -28f, _volSfx, out _sfxPctText, v =>
            {
                _volSfx = v;
                _sfxPctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });
            _ambienceSlider = CreateAudioSliderRow(_panelVolume.transform, "Cave Ambience", -96f, _volAmbience, out _ambiencePctText, v =>
            {
                _volAmbience = v;
                _ambiencePctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                ApplyAudioVolumes();
            });

            CreatePlankButton(_panelVolume.transform, "Back", PlankVariant.Wood, new Vector2(0f, -206f), new Vector2(440f, 58f), 25, CloseSubPanel);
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
            _panelSettings = CreateSubModalBase("SettingsPanel", parent, "Settings", new Vector2(980f, 730f));

            // Baris 1: Graphics Quality (Low / Medium / High)
            CreateLabel("QLbl", _panelSettings.transform, "Graphics Quality", 24, FontStyle.Bold,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(-235f, 182f), new Vector2(300f, 44f), true);

            string[] qLabels = { "Low", "Medium", "High" };
            _qualityButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var qBtn = CreatePlankButton(_panelSettings.transform, qLabels[i], PlankVariant.Wood,
                    new Vector2(20f + i * 145f, 182f), new Vector2(132f, 48f), 21, () =>
                    {
                        PlayClickSfx();
                        _qualityIdx = idx;
                        ApplyGameplaySettings();
                        SyncSettingsUi();
                        SaveSettingsToPrefs();
                    });
                _qualityButtons[i] = qBtn;
            }

            // Baris 2: Display Mode
            CreateLabel("FSLbl", _panelSettings.transform, "Display Mode", 24, FontStyle.Bold,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(-235f, 114f), new Vector2(300f, 44f), true);

            var fsBtn = CreatePlankButton(_panelSettings.transform, "Fullscreen", PlankVariant.Wood,
                new Vector2(165f, 114f), new Vector2(422f, 50f), 22, () =>
                {
                    PlayClickSfx();
                    _fullscreen = !_fullscreen;
                    ApplyGameplaySettings();
                    SyncSettingsUi();
                });
            _fullscreenBtnText = fsBtn.GetComponentInChildren<Text>();

            // Baris 3: Camera Sensitivity
            _sensSlider = CreateSliderRow(_panelSettings.transform, "Camera Sensitivity", 46f, 0.06f, 0.45f, _mouseSensitivity, out _sensValueText, v =>
            {
                _mouseSensitivity = v;
                _sensValueText.text = $"{v:0.00}";
                ApplyGameplaySettings();
            });

            // Baris 4: Debug HUD
            CreateLabel("DbgLbl", _panelSettings.transform, "Screen Debug Info", 24, FontStyle.Bold,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(-235f, -22f), new Vector2(300f, 44f), true);

            var dbgBtn = CreatePlankButton(_panelSettings.transform, "Off", PlankVariant.Wood,
                new Vector2(165f, -22f), new Vector2(422f, 50f), 22, () =>
                {
                    PlayClickSfx();
                    _showDebugHud = !_showDebugHud;
                    ApplyGameplaySettings();
                    SyncSettingsUi();
                });
            _debugBtnText = dbgBtn.GetComponentInChildren<Text>();

            // Divider + Extra Menus (Volume / Audio, How to Play, Credits) moved inside Settings!
            CreateAnchoredImage("SettingsRuleMid", _panelSettings.transform, _solidSprite, new Color(0.84f, 0.64f, 0.20f, 0.45f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -68f), new Vector2(820f, 2f));

            CreatePlankButton(_panelSettings.transform, "Volume / Audio", PlankVariant.Wood,
                new Vector2(-265f, -112f), new Vector2(246f, 52f), 21, () => OpenSubPanel(SubPanel.VolumeAudio, _openedSubFromPause, true));
            CreatePlankButton(_panelSettings.transform, "How to Play", PlankVariant.Wood,
                new Vector2(0f, -112f), new Vector2(246f, 52f), 21, () => OpenSubPanel(SubPanel.HowToPlay, _openedSubFromPause, true));
            CreatePlankButton(_panelSettings.transform, "Credits", PlankVariant.Wood,
                new Vector2(265f, -112f), new Vector2(246f, 52f), 21, () => OpenSubPanel(SubPanel.Credits, _openedSubFromPause, true));

            // Baris 5: Reset saved Continue progress
            CreatePlankButton(_panelSettings.transform, "Clear Saved Progress", PlankVariant.Danger,
                new Vector2(0f, -184f), new Vector2(440f, 48f), 21, () =>
                {
                    PlayClickSfx();
                    ClearProgressSave();
                    RefreshContinueButton();
                    SyncSettingsUi();
                    ShowToast("Saved progress cleared successfully.");
                });
            _saveStatusText = CreateLabel("SaveStat", _panelSettings.transform, "", 18, FontStyle.Normal,
                new Color(0.86f, 0.78f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(0f, -224f), new Vector2(600f, 28f), true);

            CreatePlankButton(_panelSettings.transform, "Back", PlankVariant.Wood, new Vector2(0f, -284f), new Vector2(440f, 56f), 25, CloseSubPanel);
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
            if (_fullscreenBtnText != null) _fullscreenBtnText.text = _fullscreen ? "Fullscreen (On)" : "Windowed";
            if (_debugBtnText != null) _debugBtnText.text = _showDebugHud ? "On" : "Off";
            if (_sensSlider != null) _sensSlider.SetValueWithoutNotify(_mouseSensitivity);
            if (_sensValueText != null) _sensValueText.text = $"{_mouseSensitivity:0.00}";
            if (_saveStatusText != null)
                _saveStatusText.text = HasSavedProgress() ? "Save Status: Progress saved for Continue." : "Save Status: Empty.";
        }

        private void BuildHowToPlayPanel(Transform parent)
        {
            _panelHowToPlay = CreateSubModalBase("HowToPlayPanel", parent, "How to Play", new Vector2(1020f, 680f));

            string guide =
                "GAME CONTROLS\n" +
                "• [W A S D] / Arrows :  Walk and explore the mine\n" +
                "• [Shift] + Move     :  Sprint faster\n" +
                "• [Space]            :  Jump over obstacles\n" +
                "• [Mouse]            :  Rotate camera\n" +
                "• [E]                :  Pick up Pickaxe, Pull Lift Lever, Talk to NPC, Collect & Exchange Gold\n" +
                "• [F]                :  Dig gold spots & strike cave creatures with Pickaxe\n" +
                "• [Esc] / [P]        :  Open Pause Menu\n\n" +
                "MISSION OBJECTIVES\n" +
                "1. Pick up the mining tool (Pickaxe) at the Foreman Hut first.\n" +
                "2. Take the Elevator down to Layers 1, 2, and 3 to find 2 gold spots per layer.\n" +
                "3. Each layer has a realistic hazard: L1 = Cave Wildlife ([F] to fight), L2 = Falling Mine Rocks, L3 = Toxic Sulfur Gas Leaks (-HP), Landslide Dust & Groundwater Seepage!\n" +
                "4. Collect all gold & exchange them at the Mine Workshop.";

            CreateLabel("GuideText", _panelHowToPlay.transform, guide, 23, FontStyle.Normal,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.UpperLeft,
                new Vector2(0f, -12f), new Vector2(900f, 410f), true);

            CreatePlankButton(_panelHowToPlay.transform, "Back", PlankVariant.Wood, new Vector2(0f, -268f), new Vector2(440f, 58f), 25, CloseSubPanel);
        }

        private void BuildCreditsPanel(Transform parent)
        {
            _panelCredits = CreateSubModalBase("CreditsPanel", parent, "Credits", new Vector2(900f, 560f));

            string credits =
                "GOLD MINE\n" +
                "\"Descend into the cave. Find the gold.\"\n\n" +
                "Game Concept, World & Level Design\n" +
                "Built with Unity 6 & Blender\n\n" +
                "User Interface (UI) Design\n" +
                "Tambang Emas – Main Menu Figma Concept\n\n" +
                "Thank you for playing!";

            CreateLabel("CreditsText", _panelCredits.transform, credits, 24, FontStyle.Normal,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(0f, -6f), new Vector2(800f, 320f), true);

            CreatePlankButton(_panelCredits.transform, "Back", PlankVariant.Wood, new Vector2(0f, -214f), new Vector2(440f, 58f), 25, CloseSubPanel);
        }

        private void BuildQuitConfirmPanel(Transform parent)
        {
            _panelQuitConfirm = CreateSubModalBase("QuitConfirmPanel", parent, "Quit / Exit", new Vector2(780f, 440f));

            CreateLabel("ConfirmMsg", _panelQuitConfirm.transform,
                "Are you sure you want to quit the Gold Mine game?", 26, FontStyle.Normal,
                new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(0f, 20f), new Vector2(680f, 96f), true);

            CreatePlankButton(_panelQuitConfirm.transform, "Yes, Quit", PlankVariant.Danger, new Vector2(-155f, -120f), new Vector2(280f, 60f), 24, ConfirmQuitGame);
            CreatePlankButton(_panelQuitConfirm.transform, "Cancel", PlankVariant.Wood, new Vector2(155f, -120f), new Vector2(280f, 60f), 24, CloseSubPanel);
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
                new Vector2(0f, topY), new Vector2(size.x - 80f, 64f), true, true);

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
            Color color, TextAnchor align, Vector2 pos, Vector2 size, bool withShadow, bool useTitleFont = false)
        {
            var go = CreateUiObj(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var txt = go.AddComponent<Text>();
            txt.font = (useTitleFont && _titleFont != null) ? _titleFont : _uiFont;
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

        private Text CreateAnchoredLabel(string name, Transform parent, string content, int fontSize, FontStyle style,
            Color color, TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, bool withShadow, bool useTitleFont)
        {
            var txt = CreateLabel(name, parent, content, fontSize, style, color, align, pos, size, withShadow, useTitleFont);
            var rt = txt.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return txt;
        }

        private Button CreateTextOnlyMenuButton(Transform parent, string label, float leftMargin, float anchoredY,
            float hitWidth, float hitHeight, int fontSize, Color normalTextCol, Color hoverTextCol, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreateUiObj("BtnText_" + label, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(leftMargin, anchoredY);
            rt.sizeDelta = new Vector2(hitWidth, hitHeight);

            // Transparent hit area ONLY — no colored background box!
            var hitImg = go.AddComponent<Image>();
            hitImg.sprite = _solidSprite;
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;

            var txtGo = CreateUiObj("Label", go.transform);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            var txt = txtGo.AddComponent<Text>();
            txt.font = _goldButtonFont != null ? _goldButtonFont : _uiFont;
            txt.text = label;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            var outline = txtGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.14f, 0.08f, 0.01f, 0.92f);
            outline.effectDistance = new Vector2(2f, -2f);

            var sh = txtGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2.5f, -2.5f);

            var btn = go.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = normalTextCol;
            cb.highlightedColor = hoverTextCol;
            cb.pressedColor = new Color(0.75f, 0.54f, 0.14f, 1f);
            cb.selectedColor = hoverTextCol;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.targetGraphic = txt;
            btn.onClick.AddListener(onClick);

            return btn;
        }

        private Button CreateAnchoredPlankButton(Transform parent, string label, PlankVariant variant,
            Vector2 anchor, Vector2 anchoredPos, Vector2 size, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            var btn = CreatePlankButton(parent, label, variant, anchoredPos, size, fontSize, onClick);
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = anchoredPos;
            return btn;
        }

        private static Font TryCreateDynamicFont(string[] candidates, int baseSize)
        {
            try
            {
                string[] installed = Font.GetOSInstalledFontNames();
                if (installed != null && installed.Length > 0)
                {
                    foreach (string c in candidates)
                    {
                        foreach (string inst in installed)
                        {
                            if (string.Equals(inst, c, System.StringComparison.OrdinalIgnoreCase) ||
                                inst.IndexOf(c, System.StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                return Font.CreateDynamicFontFromOSFont(inst, baseSize);
                            }
                        }
                    }
                }
                return Font.CreateDynamicFontFromOSFont(candidates, baseSize);
            }
            catch
            {
                return null;
            }
        }

        private void SetDioramaActive(bool active)
        {
            if (_menuDioramaRoot != null)
                _menuDioramaRoot.SetActive(active);

            if (_menuDioramaCam != null)
                _menuDioramaCam.enabled = active;

            if (_gameplayMainCam == null && Camera.main != null && Camera.main != _menuDioramaCam)
                _gameplayMainCam = Camera.main;

            if (_gameplayMainCam != null)
                _gameplayMainCam.enabled = !active;
        }

        private void BuildMenuDiorama()
        {
            if (_menuDioramaRoot != null) return;

            Vector3 origin = new Vector3(180f, 0f, 0f);
            _menuDioramaRoot = new GameObject("MainMenu_3DDiorama");
            _menuDioramaRoot.transform.position = origin;

            // 1. Dedicated cinematic 3D Menu Camera (statis / tidak bergerak)
            var camGo = new GameObject("MainMenuDioramaCamera");
            camGo.transform.SetParent(_menuDioramaRoot.transform, false);
            _dioramaCamBasePos = origin + new Vector3(-0.62f, 1.28f, -4.15f);
            Vector3 lookTarget = origin + new Vector3(-0.22f, 0.96f, 0.20f);
            _dioramaCamBaseRot = Quaternion.LookRotation(lookTarget - _dioramaCamBasePos, Vector3.up);
            camGo.transform.position = _dioramaCamBasePos;
            camGo.transform.rotation = _dioramaCamBaseRot;
            _menuDioramaCam = camGo.AddComponent<Camera>();
            _menuDioramaCam.fieldOfView = 34f;
            _menuDioramaCam.depth = 10f;
            _menuDioramaCam.nearClipPlane = 0.1f;
            _menuDioramaCam.farClipPlane = 42f;
            _menuDioramaCam.clearFlags = CameraClearFlags.SolidColor;
            _menuDioramaCam.backgroundColor = new Color(0.015f, 0.013f, 0.012f, 1f);

            // 2. Dark cave rock floor & atmospheric dark cave enclosure
            Material darkFloorMat = CreateDioramaLitMat(new Color(0.09f, 0.08f, 0.075f), 0.12f, 0f);
            Material darkWallMat = CreateDioramaLitMat(new Color(0.055f, 0.050f, 0.045f), 0.08f, 0f);

            var floorSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floorSlab.name = "MenuFloor";
            floorSlab.transform.SetParent(_menuDioramaRoot.transform, false);
            floorSlab.transform.localPosition = new Vector3(0f, -0.05f, 0.5f);
            floorSlab.transform.localScale = new Vector3(14f, 0.1f, 14f);
            Destroy(floorSlab.GetComponent<Collider>());
            floorSlab.GetComponent<Renderer>().material = darkFloorMat;

            var backWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backWall.name = "MenuCaveBack";
            backWall.transform.SetParent(_menuDioramaRoot.transform, false);
            backWall.transform.localPosition = new Vector3(0.4f, 2.2f, 5.2f);
            backWall.transform.localScale = new Vector3(16f, 6.5f, 0.6f);
            Destroy(backWall.GetComponent<Collider>());
            backWall.GetComponent<Renderer>().material = darkWallMat;

            var rightWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rightWall.name = "MenuCaveRight";
            rightWall.transform.SetParent(_menuDioramaRoot.transform, false);
            rightWall.transform.localPosition = new Vector3(4.8f, 2.2f, 1.5f);
            rightWall.transform.localRotation = Quaternion.Euler(0f, 22f, 0f);
            rightWall.transform.localScale = new Vector3(0.6f, 6.5f, 11f);
            Destroy(rightWall.GetComponent<Collider>());
            rightWall.GetComponent<Renderer>().material = darkWallMat;

            // Optional tunnel timber & cave boulders from actual scene assets (clear space at center-right for miner)
            CloneOptionalSceneProp("L1_Penyangga_Kayu_1", _menuDioramaRoot.transform,
                origin + new Vector3(1.15f, 0f, 2.75f), Quaternion.Euler(0f, -22f, 0f), 0.92f);
            CloneOptionalSceneProp("L2_Batu_Penghalang_Besar_1", _menuDioramaRoot.transform,
                origin + new Vector3(-1.55f, -0.15f, 3.25f), Quaternion.Euler(0f, 40f, 0f), 0.72f);
            CloneOptionalSceneProp("L1_Batu_Reruntuhan_1", _menuDioramaRoot.transform,
                origin + new Vector3(2.45f, 0f, 2.15f), Quaternion.Euler(0f, -35f, 0f), 0.95f);

            // 3. Clone USER's actual 3D Mine Rails (L1_Rel_Tambang)
            GameObject railSrc = GameObject.Find("L1_Rel_Tambang");
            Quaternion trackRot = Quaternion.Euler(0f, -24f, 0f);
            if (railSrc != null)
            {
                PlacePropCenteredAt(railSrc, _menuDioramaRoot.transform,
                    origin + new Vector3(1.25f, 0.01f, 0.45f), trackRot, 0.78f);
            }

            // 4. Clone USER's actual 3D Minecart (L1_Gerobak_Rusak) on the rails, filled with cloned 3D Gold Nuggets!
            GameObject cartSrc = GameObject.Find("L1_Gerobak_Rusak");
            Vector3 cartBottomPos = origin + new Vector3(1.22f, 0.08f, 0.55f);
            if (cartSrc != null)
            {
                GameObject cartClone = PlacePropCenteredAt(cartSrc, _menuDioramaRoot.transform, cartBottomPos, trackRot, 1.0f);
                Bounds cb = ComputeBounds(cartClone);
                PopulateCartWithGoldNuggets(cartClone.transform, cb);
            }
            else
            {
                PopulateCartWithGoldNuggets(_menuDioramaRoot.transform, new Bounds(cartBottomPos + Vector3.up * 0.45f, Vector3.one * 0.8f));
            }

            // 5. Clone USER's actual 3D Hanging Lantern (L1_Lentera_1) + warm flickering point light
            GameObject lanternSrc = GameObject.Find("L1_Lentera_1");
            Vector3 lanternPos = origin + new Vector3(1.45f, 2.05f, 1.28f);
            if (lanternSrc != null)
            {
                PlacePropCenteredAt(lanternSrc, _menuDioramaRoot.transform, lanternPos, Quaternion.identity, 1.0f);
            }
            var lanternLightGo = new GameObject("MenuLantern_Light");
            lanternLightGo.transform.SetParent(_menuDioramaRoot.transform, false);
            lanternLightGo.transform.position = lanternPos + new Vector3(0f, -0.15f, -0.1f);
            _dioramaLanternLight = lanternLightGo.AddComponent<Light>();
            _dioramaLanternLight.type = LightType.Point;
            _dioramaLanternLight.color = new Color(1.0f, 0.72f, 0.30f);
            _dioramaLanternLight.range = 8.5f;
            _dioramaLanternLight.intensity = _dioramaLanternBaseIntensity;

            // Soft directional-style warm key light for character helmet/vest + cool cave rim light
            var keyLightGo = new GameObject("MenuMiner_KeyLight");
            keyLightGo.transform.SetParent(_menuDioramaRoot.transform, false);
            keyLightGo.transform.position = origin + new Vector3(-0.35f, 2.25f, -2.05f);
            Light keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = new Color(1.0f, 0.90f, 0.78f);
            keyLight.range = 8.0f;
            keyLight.intensity = 6.8f;

            var rimLightGo = new GameObject("MenuMiner_RimLight");
            rimLightGo.transform.SetParent(_menuDioramaRoot.transform, false);
            rimLightGo.transform.position = origin + new Vector3(2.35f, 2.2f, 2.4f);
            Light rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.55f, 0.72f, 0.95f);
            rimLight.range = 9.0f;
            rimLight.intensity = 2.6f;

            // 6. Clone USER's actual 3D Miner Character (rompi oranye + helm putih) & 3D Pickaxe (pose diam)
            BuildClonedMenuMiner(origin + new Vector3(-0.04f, 0f, 0.05f), Quaternion.Euler(0f, 162f, 0f));
        }

        private void BuildClonedMenuMiner(Vector3 worldPos, Quaternion worldRot)
        {
            if (_player == null) return;

            Transform charVisualRoot = _player.transform.Find("Karakter_Pegawai_Penambang");
            if (charVisualRoot == null)
            {
                Animator srcAnim = _player.GetComponentInChildren<Animator>(true);
                if (srcAnim == null) return;
                charVisualRoot = srcAnim.transform;
                while (charVisualRoot.parent != null && charVisualRoot.parent != _player.transform)
                    charVisualRoot = charVisualRoot.parent;
            }

            var minerRoot = new GameObject("MenuMiner_CloneRoot");
            minerRoot.transform.SetParent(_menuDioramaRoot.transform, false);
            minerRoot.transform.position = worldPos;
            minerRoot.transform.rotation = worldRot;

            // Keep exact local rotation & Mixamo 0.01 scale from Karakter_Pegawai_Penambang (NO SkinnedMesh bounds rescaling!)
            GameObject modelClone = Instantiate(charVisualRoot.gameObject, minerRoot.transform, false);
            modelClone.name = "MenuMiner_Model";
            modelClone.SetActive(true);
            modelClone.transform.localPosition = Vector3.zero;
            modelClone.transform.localRotation = charVisualRoot.localRotation;
            modelClone.transform.localScale = charVisualRoot.localScale;

            SetLayerRecursive(modelClone, 0);
            foreach (var col in modelClone.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var rb in modelClone.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (var aud in modelClone.GetComponentsInChildren<AudioSource>(true)) Destroy(aud);
            foreach (var recv in modelClone.GetComponentsInChildren<FootstepReceiver>(true)) Destroy(recv);
            foreach (var animRecv in modelClone.GetComponentsInChildren<PlayerAnimationReceiver>(true)) Destroy(animRecv);
            foreach (var phOld in modelClone.GetComponentsInChildren<PickaxeHolder>(true)) Destroy(phOld);
            foreach (var tr in modelClone.GetComponentsInChildren<Transform>(true)) tr.gameObject.SetActive(true);
            foreach (var r in modelClone.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            foreach (var smr in modelClone.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;

            Animator cloneAnim = modelClone.GetComponentInChildren<Animator>(true);
            if (cloneAnim != null)
            {
                cloneAnim.updateMode = AnimatorUpdateMode.UnscaledTime;
                cloneAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                cloneAnim.applyRootMotion = false;
                cloneAnim.SetFloat("Speed", 0f);
                cloneAnim.SetBool("Grounded", true);
                cloneAnim.SetFloat("MotionSpeed", 0f);
                cloneAnim.Update(0.05f);
                cloneAnim.speed = 0f; // Diam/statis tanpa animasi bergerak
            }

            // Clone user's actual 3D Pickaxe and mount into the cloned miner's hand via PickaxeHolder!
            GameObject pickSrc = (_pickaxeHolder != null && _pickaxeHolder.pickaxe != null)
                ? _pickaxeHolder.pickaxe.gameObject
                : GameObject.Find("Beliung_Pickaxe_Pemain");

            if (pickSrc != null)
            {
                GameObject pickClone = Instantiate(pickSrc, minerRoot.transform, false);
                pickClone.name = "MenuPickaxe_Clone";
                pickClone.SetActive(true);
                SetLayerRecursive(pickClone, 0);
                pickClone.transform.localScale = pickSrc.transform.lossyScale;
                foreach (var tr in pickClone.GetComponentsInChildren<Transform>(true)) tr.gameObject.SetActive(true);
                foreach (var r in pickClone.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                foreach (var col in pickClone.GetComponentsInChildren<Collider>(true)) Destroy(col);
                foreach (var rb in pickClone.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);

                var menuHolder = minerRoot.AddComponent<PickaxeHolder>();
                menuHolder.overrideCharacterRoot = minerRoot.transform;
                menuHolder.pickaxe = pickClone.transform;
                menuHolder.startEquipped = true;
                menuHolder.useLeftHand = true;
                menuHolder.autoAlign = true;
                menuHolder.animateArm = true;
                menuHolder.holdPose = new Vector2(-18f, -38f);
                menuHolder.tiltEuler = new Vector3(18f, 0f, 0f);
                menuHolder.EquipPickaxe();
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            foreach (Transform t in go.transform)
                SetLayerRecursive(t.gameObject, layer);
        }

        private void PopulateCartWithGoldNuggets(Transform cartParent, Bounds cartBounds)
        {
            GameObject goldSrc = null;
            if (_goldManager != null && _goldManager.goldItems != null)
            {
                for (int i = 0; i < _goldManager.goldItems.Length; i++)
                {
                    if (_goldManager.goldItems[i] != null)
                    {
                        goldSrc = _goldManager.goldItems[i].gameObject;
                        break;
                    }
                }
            }

            Material fallbackGoldMat = CreateDioramaLitMat(new Color(0.98f, 0.78f, 0.16f), 0.85f, 0.75f);
            float topY = cartBounds.max.y - 0.04f;
            Vector3 c = cartBounds.center;

            Vector3[] offsets =
            {
                new Vector3(0.00f, 0.11f, 0.00f),
                new Vector3(-0.21f, 0.04f, 0.14f),
                new Vector3(0.21f, 0.05f, -0.14f),
                new Vector3(-0.16f, 0.05f, -0.18f),
                new Vector3(0.18f, 0.03f, 0.16f),
                new Vector3(0.05f, 0.16f, -0.05f),
                new Vector3(-0.07f, 0.15f, 0.06f),
                new Vector3(0.02f, 0.08f, 0.20f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 pos = new Vector3(c.x + offsets[i].x, topY + offsets[i].y, c.z + offsets[i].z);
                Quaternion rot = Quaternion.Euler(i * 37f, i * 71f, i * 23f);

                var nuggetPivot = new GameObject("MenuGoldPivot_" + i);
                nuggetPivot.transform.SetParent(cartParent, true);
                nuggetPivot.transform.position = pos;
                nuggetPivot.transform.rotation = rot;

                bool builtFromScene = false;
                if (goldSrc != null)
                {
                    MeshFilter[] srcFilters = goldSrc.GetComponentsInChildren<MeshFilter>(true);
                    if (srcFilters != null && srcFilters.Length > 0)
                    {
                        var holder = new GameObject("GoldParts");
                        holder.transform.SetParent(nuggetPivot.transform, false);

                        Bounds localAgg = new Bounds();
                        bool hasAgg = false;

                        foreach (var sf in srcFilters)
                        {
                            if (sf == null || sf.sharedMesh == null) continue;
                            var part = new GameObject(sf.name);
                            part.transform.SetParent(holder.transform, false);
                            var pmf = part.AddComponent<MeshFilter>();
                            pmf.sharedMesh = sf.sharedMesh;
                            var pmr = part.AddComponent<MeshRenderer>();
                            var smr = sf.GetComponent<MeshRenderer>();
                            pmr.sharedMaterial = (smr != null && smr.sharedMaterial != null) ? smr.sharedMaterial : fallbackGoldMat;

                            Matrix4x4 rel = goldSrc.transform.worldToLocalMatrix * sf.transform.localToWorldMatrix;
                            part.transform.localPosition = rel.GetColumn(3);
                            part.transform.localRotation = rel.rotation;
                            part.transform.localScale = rel.lossyScale;

                            Bounds mb = sf.sharedMesh.bounds;
                            Vector3 bc = rel.MultiplyPoint3x4(mb.center);
                            Vector3 bs = Vector3.Scale(mb.size, rel.lossyScale);
                            Bounds pb = new Bounds(bc, new Vector3(Mathf.Abs(bs.x), Mathf.Abs(bs.y), Mathf.Abs(bs.z)));
                            if (!hasAgg) { localAgg = pb; hasAgg = true; }
                            else localAgg.Encapsulate(pb);
                        }

                        if (hasAgg && localAgg.size.sqrMagnitude > 0.00001f)
                        {
                            float maxAxis = Mathf.Max(0.001f, Mathf.Max(localAgg.size.x, Mathf.Max(localAgg.size.y, localAgg.size.z)));
                            float targetDia = 0.28f + (i % 3) * 0.05f;
                            float sc = targetDia / maxAxis;
                            holder.transform.localScale = Vector3.one * sc;
                            holder.transform.localPosition = -localAgg.center * sc;
                            builtFromScene = true;
                        }
                        else
                        {
                            Destroy(holder);
                        }
                    }
                }

                if (!builtFromScene)
                {
                    GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    chunk.name = "MenuGoldChunk_" + i;
                    chunk.transform.SetParent(nuggetPivot.transform, false);
                    chunk.transform.localPosition = Vector3.zero;
                    chunk.transform.localScale = new Vector3(0.24f, 0.18f, 0.22f);
                    Destroy(chunk.GetComponent<Collider>());
                    chunk.GetComponent<Renderer>().material = fallbackGoldMat;
                }
            }

            // Warm gold glint light right above the nuggets in the cart
            var goldGlintGo = new GameObject("MenuCartGold_Glint");
            goldGlintGo.transform.SetParent(cartParent, true);
            goldGlintGo.transform.position = new Vector3(c.x, topY + 0.45f, c.z);
            Light gl = goldGlintGo.AddComponent<Light>();
            gl.type = LightType.Point;
            gl.color = new Color(1.0f, 0.84f, 0.28f);
            gl.range = 2.6f;
            gl.intensity = 2.4f;
        }

        private GameObject CloneOptionalSceneProp(string objName, Transform parent, Vector3 targetBottomCenter, Quaternion rot, float scale)
        {
            GameObject src = GameObject.Find(objName);
            if (src == null) return null;
            return PlacePropCenteredAt(src, parent, targetBottomCenter, rot, scale);
        }

        private static GameObject PlacePropCenteredAt(GameObject src, Transform parent, Vector3 targetBottomCenter, Quaternion rot, float scale)
        {
            var pivot = new GameObject(src.name + "_MenuPivot");
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = targetBottomCenter;
            pivot.transform.rotation = rot;
            pivot.transform.localScale = Vector3.one * scale;

            GameObject clone = Instantiate(src, pivot.transform, false);
            clone.name = src.name + "_Clone";
            clone.SetActive(true);
            foreach (var col in clone.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

            Bounds b = ComputeBounds(clone);
            if (b.size.sqrMagnitude > 0.0001f)
            {
                Vector3 currentBottom = new Vector3(b.center.x, b.min.y, b.center.z);
                clone.transform.position += (targetBottomCenter - currentBottom);
            }
            return pivot;
        }

        private static Bounds ComputeBounds(GameObject root)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static Material CreateDioramaLitMat(Color col, float smoothness, float metallic)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(sh);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        private static Sprite CreateSleekButtonSprite(PlankVariant variant)
        {
            const int w = 128;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    bool border = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
                    bool topHighlight = (y == h - 2 && x > 0 && x < w - 1);
                    Color c;

                    if (variant == PlankVariant.Brass)
                    {
                        Color top = new Color(0.96f, 0.78f, 0.28f, 1f);
                        Color bot = new Color(0.75f, 0.50f, 0.10f, 1f);
                        c = Color.Lerp(bot, top, ny);
                        if (border) c = new Color(0.22f, 0.14f, 0.03f, 1f);
                        else if (topHighlight) c = new Color(1.0f, 0.90f, 0.55f, 1f);
                    }
                    else if (variant == PlankVariant.Danger)
                    {
                        Color top = new Color(0.16f, 0.06f, 0.06f, 0.90f);
                        Color bot = new Color(0.10f, 0.04f, 0.04f, 0.92f);
                        c = Color.Lerp(bot, top, ny);
                        if (x >= 1 && x <= 5 && y > 1 && y < h - 2) c = new Color(0.76f, 0.18f, 0.18f, 1f);
                        else if (border) c = new Color(0.55f, 0.18f, 0.18f, 0.85f);
                        else if (topHighlight) c = new Color(0.42f, 0.15f, 0.15f, 0.65f);
                    }
                    else
                    {
                        Color top = new Color(0.08f, 0.075f, 0.07f, 0.88f);
                        Color bot = new Color(0.05f, 0.045f, 0.04f, 0.92f);
                        c = Color.Lerp(bot, top, ny);
                        if (x >= 1 && x <= 5 && y > 1 && y < h - 2) c = new Color(0.90f, 0.68f, 0.20f, 1f);
                        else if (border) c = new Color(0.72f, 0.54f, 0.18f, 0.68f);
                        else if (topHighlight) c = new Color(0.45f, 0.36f, 0.16f, 0.50f);
                    }

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10f, 8f, 10f, 8f));
        }

        private static Sprite CreateLeftBlackGradientSprite()
        {
            const int w = 256;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float edgeDark = Mathf.Clamp01(Mathf.Max(0f, 0.18f - ny) * 1.4f + Mathf.Max(0f, ny - 0.88f) * 1.6f);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    // Deep smooth black gradient across left side, transparent over the 3D miner & gold cart on right
                    float leftFade = Mathf.SmoothStep(0.96f, 0.00f, Mathf.Clamp01((nx - 0.16f) / 0.44f));
                    float alpha = Mathf.Clamp01(Mathf.Max(leftFade, edgeDark * 0.55f));
                    tex.SetPixel(x, y, new Color(0.015f, 0.013f, 0.012f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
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
