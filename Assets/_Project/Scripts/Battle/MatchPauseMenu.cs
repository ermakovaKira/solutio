using DG.Tweening;
using Solutio.Items;
using Solutio.Settings;
using Solutio.Session;
using Solutio.Shop;
using Solutio.UI.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AudioSettings = Solutio.Settings.AudioSettings;

namespace Solutio.Battle
{
    /// <summary>
    /// Меню паузы матча. Открывается кнопкой «II» или Esc. Пока открыто: симуляция стоит,
    /// покупки и продажа заблокированы, магазин закрывается. Внутри: громкость музыки и звуков,
    /// частота кадров (только на время матча), выход из матча с подтверждением.
    /// Выход = автопоражение: матч записывается через FlushMatch(Ai), затем загружается главное меню.
    /// Добавляется SimulationRunner автоматически.
    /// </summary>
    public sealed class MatchPauseMenu : MonoBehaviour
    {
        private const string MainMenuScene = "MainMenu";
        private const float FadeSeconds = 0.2f;
        private const int SortingOrder = 70;
        private const float PanelWidth = 640f;
        private const float PanelHeight = 520f;
        private const float DialogWidth = 880f;
        private const float DialogArtWidth = 1755f;
        private const float DialogArtHeight = 896f;

        private static readonly Color PanelColor = new Color(0.05f, 0.06f, 0.08f, 0.96f);

        private SimulationSpeedController _speed;
        private SimulationRunner _runner;
        private ShopManager _shop;
        private CanvasGroup _root;
        private CanvasGroup _exitGroup;
        private bool _exitOpen;
        private Slider _music;
        private Slider _sfx;
        private Slider _fps;
        private TextMeshProUGUI _musicValue;
        private TextMeshProUGUI _sfxValue;
        private TextMeshProUGUI _fpsValue;
        private Tween _fade;
        private Tween _exitFade;

        /// <summary>true, пока открыто меню паузы. Покупки и продажа проверяют этот флаг.</summary>
        public static bool IsOpen { get; private set; }

        private void Awake()
        {
            IsOpen = false;
            _runner = GetComponent<SimulationRunner>();
            _shop = GetComponent<ShopManager>();
            BuildUi();
        }

        private void Start()
        {
            _speed = GetComponent<SimulationSpeedController>();
            if (_speed != null)
            {
                _speed.PauseRequested += Open;
            }
        }

        private void OnDisable()
        {
            IsOpen = false;
            if (_speed != null)
            {
                _speed.PauseRequested -= Open;
            }
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape))
            {
                return;
            }

            if (_exitOpen)
            {
                SetExitVisible(false);
                return;
            }

            if (_shop != null && _shop.TryCloseShop())
            {
                return;
            }

            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen || _runner == null || _runner.Engine == null || _runner.Engine.IsFinished)
            {
                return;
            }

            if (_shop != null)
            {
                _shop.TryCloseShop();
            }

            IsOpen = true;
            if (_speed != null)
            {
                _speed.Lock();
            }

            SyncControls();
            SetRootVisible(true, false);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            SetExitVisible(false);
            IsOpen = false;
            AudioSettings.Save();
            if (_speed != null)
            {
                _speed.Unlock();
            }

            SetRootVisible(false, false);
        }

        private void HandleExitConfirmed()
        {
            SetExitVisible(false);
            ItemTransactionManager transactions = GetComponent<ItemTransactionManager>();
            if (transactions != null && !transactions.FlushMatch(BattleSide.Ai))
            {
                Debug.LogWarning("[MatchPause] Матч не записан при выходе, проверьте базу.", this);
            }

            IsOpen = false;
            Time.timeScale = 1f;
            SceneManager.LoadSceneAsync(MainMenuScene, LoadSceneMode.Single);
        }

        private void SyncControls()
        {
            _music.SetValueWithoutNotify(AudioSettings.MusicVolume);
            _sfx.SetValueWithoutNotify(AudioSettings.SfxVolume);
            _musicValue.text = Percent(AudioSettings.MusicVolume);
            _sfxValue.text = Percent(AudioSettings.SfxVolume);

            int current = Application.targetFrameRate <= 0 ? MatchCatalog.UncappedFps : Application.targetFrameRate;
            int index = IndexOfFps(current);
            if (index < 0)
            {
                index = IndexOfFps(MatchCatalog.DefaultFpsLimit);
            }

            _fps.SetValueWithoutNotify(index);
            _fpsValue.text = MatchCatalog.GetFpsDisplayName(MatchCatalog.FpsOptions[index]);
        }

        private static int IndexOfFps(int fpsLimit)
        {
            for (int i = 0; i < MatchCatalog.FpsOptions.Count; i++)
            {
                if (MatchCatalog.FpsOptions[i] == fpsLimit)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void ApplyFps(int fpsLimit)
        {
            FrameRateSettings target = FrameRatePolicy.Resolve(fpsLimit);
            QualitySettings.vSyncCount = target.VSyncCount;
            Application.targetFrameRate = target.TargetFrameRate;
        }

        private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

        private void SetRootVisible(bool visible, bool instant)
        {
            _fade?.Kill();
            _root.interactable = visible;
            _root.blocksRaycasts = visible;
            if (instant)
            {
                _root.alpha = visible ? 1f : 0f;
                return;
            }

            _fade = _root.DOFade(visible ? 1f : 0f, FadeSeconds).SetUpdate(true).SetRecyclable(false);
        }

        private void SetExitVisible(bool visible)
        {
            _exitOpen = visible;
            _exitFade?.Kill();
            _exitGroup.interactable = visible;
            _exitGroup.blocksRaycasts = visible;
            _exitFade = _exitGroup.DOFade(visible ? 1f : 0f, FadeSeconds).SetUpdate(true).SetRecyclable(false);
        }

        #region UI build

        private void BuildUi()
        {
            GameObject canvasObject = new GameObject("MatchPauseCanvas", typeof(RectTransform));
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            RectTransform root = MenuUi.NewRect(canvasObject.transform, "PauseRoot");
            MenuUi.Stretch(root);
            _root = root.gameObject.AddComponent<CanvasGroup>();
            _root.alpha = 0f;
            _root.interactable = false;
            _root.blocksRaycasts = false;

            RectTransform dim = MenuUi.NewRect(root, "Dim");
            MenuUi.Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.6f);
            dimImage.raycastTarget = true;

            RectTransform panel = MenuUi.NewRect(root, "Panel");
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            panel.anchoredPosition = Vector2.zero;
            Image panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.color = PanelColor;
            panelImage.raycastTarget = true;

            AddText(panel, "Title", "ПАУЗА", 48f, MenuUi.Light, TextAlignmentOptions.Center, 0f, 24f, PanelWidth, 56f);

            AddText(panel, "MusicLabel", "Громкость музыки", 30f, MenuUi.Light, TextAlignmentOptions.MidlineLeft, 60f, 100f, 340f, 40f);
            _musicValue = AddText(panel, "MusicValue", string.Empty, 28f, MenuUi.Teal, TextAlignmentOptions.MidlineRight, 400f, 100f, 180f, 40f);
            _music = MakeVolumeSlider(panel, "MusicSlider", 146f);
            _music.onValueChanged.AddListener(v =>
            {
                AudioSettings.SetMusic(v);
                _musicValue.text = Percent(v);
            });

            AddText(panel, "SfxLabel", "Громкость звуков", 30f, MenuUi.Light, TextAlignmentOptions.MidlineLeft, 60f, 186f, 340f, 40f);
            _sfxValue = AddText(panel, "SfxValue", string.Empty, 28f, MenuUi.Teal, TextAlignmentOptions.MidlineRight, 400f, 186f, 180f, 40f);
            _sfx = MakeVolumeSlider(panel, "SfxSlider", 232f);
            _sfx.onValueChanged.AddListener(v =>
            {
                AudioSettings.SetSfx(v);
                _sfxValue.text = Percent(v);
            });

            AddText(panel, "FpsLabel", "Частота кадров", 30f, MenuUi.Light, TextAlignmentOptions.MidlineLeft, 60f, 272f, 340f, 40f);
            _fpsValue = AddText(panel, "FpsValue", string.Empty, 28f, MenuUi.Teal, TextAlignmentOptions.MidlineRight, 400f, 272f, 180f, 40f);
            _fps = MenuUi.MakeSlider(panel, "FpsSlider", 22f);
            _fps.wholeNumbers = true;
            _fps.minValue = 0f;
            _fps.maxValue = MatchCatalog.FpsOptions.Count - 1;
            Pos((RectTransform)_fps.transform, 60f, 318f, 520f, 24f);
            _fps.onValueChanged.AddListener(v =>
            {
                int index = Mathf.Clamp(Mathf.RoundToInt(v), 0, MatchCatalog.FpsOptions.Count - 1);
                int fps = MatchCatalog.FpsOptions[index];
                ApplyFps(fps);
                _fpsValue.text = MatchCatalog.GetFpsDisplayName(fps);
            });

            Button continueButton = MenuUi.MakeButton(panel, "ContinueButton", "Btn_Teal", "ПРОДОЛЖИТЬ", 30f);
            Pos(continueButton.GetComponent<RectTransform>(), 60f, 372f, 520f, 56f);
            continueButton.onClick.AddListener(Close);

            Button exitButton = MenuUi.MakeButton(panel, "ExitMatchButton", "Btn_Red", "ВЫЙТИ ИЗ МАТЧА", 30f);
            Pos(exitButton.GetComponent<RectTransform>(), 60f, 444f, 520f, 56f);
            exitButton.onClick.AddListener(() => SetExitVisible(true));

            BuildExitDialog(canvasObject.transform);
        }

        private void BuildExitDialog(Transform canvasRoot)
        {
            RectTransform exitRoot = MenuUi.NewRect(canvasRoot, "ExitConfirm");
            MenuUi.Stretch(exitRoot);
            _exitGroup = exitRoot.gameObject.AddComponent<CanvasGroup>();
            _exitGroup.alpha = 0f;
            _exitGroup.interactable = false;
            _exitGroup.blocksRaycasts = false;

            RectTransform dim = MenuUi.NewRect(exitRoot, "Dim");
            MenuUi.Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.75f);
            dimImage.raycastTarget = true;

            // Арт Dialog_Exit 1755×896: окно по центру, раскладка кнопок совпадает с диалогом удаления аккаунта.
            RectTransform dialog = MenuUi.NewRect(exitRoot, "Dialog");
            dialog.anchorMin = new Vector2(0.5f, 0.5f);
            dialog.anchorMax = new Vector2(0.5f, 0.5f);
            dialog.pivot = new Vector2(0.5f, 0.5f);
            dialog.sizeDelta = new Vector2(DialogWidth, DialogWidth * DialogArtHeight / DialogArtWidth);
            dialog.anchoredPosition = Vector2.zero;
            MenuUi.AddImage(dialog, "Dialog_Exit", Color.white, true);

            AddDialogButton(dialog, "Confirm", 440f, 598f, 872f, 692f, HandleExitConfirmed);
            AddDialogButton(dialog, "Cancel", 930f, 598f, 1318f, 692f, () => SetExitVisible(false));
        }

        private static void AddDialogButton(RectTransform dialog, string name, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction action)
        {
            RectTransform rt = MenuUi.NewRect(dialog, name);
            MenuUi.Frac(rt, x0 / DialogArtWidth, y0 / DialogArtHeight, x1 / DialogArtWidth, y1 / DialogArtHeight);
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.001f);
            image.raycastTarget = true;
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.001f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.12f);
            colors.pressedColor = new Color(0f, 0f, 0f, 0.25f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0.001f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(action);
        }

        private static Slider MakeVolumeSlider(Transform parent, string name, float y)
        {
            Slider slider = MenuUi.MakeSlider(parent, name, 22f);
            slider.minValue = 0f;
            slider.maxValue = 1f;
            Pos((RectTransform)slider.transform, 60f, y, 520f, 24f);
            return slider;
        }

        private static TextMeshProUGUI AddText(RectTransform parent, string name, string text, float size, Color color, TextAlignmentOptions align, float x, float y, float w, float h)
        {
            TextMeshProUGUI t = MenuUi.Text(parent, name, text, size, color, align);
            t.overflowMode = TextOverflowModes.Overflow;
            Pos(t.rectTransform, x, y, w, h);
            return t;
        }

        /// <summary>Размещение от верхнего левого угла родителя в пикселях макета 1920×1080.</summary>
        private static void Pos(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        #endregion
    }
}
