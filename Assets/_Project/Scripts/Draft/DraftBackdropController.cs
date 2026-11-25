using System;
using Solutio.Battle;
using Solutio.Session;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Video;

namespace Solutio.Draft
{
    /// <summary>
    /// Источник света подложки драфта: позиция задаётся в долях кадра (0;0 — левый верхний угол),
    /// радиус — в долях высоты кадра, поэтому свет остаётся на кристаллах при любом разрешении экрана.
    /// </summary>
    [Serializable]
    public struct DraftBackdropLight
    {
        public Light2D light;
        public Vector2 normalizedPosition;
        [Range(0f, 1f)] public float radiusFraction;
        [Range(0f, 1f)] public float flickerAmplitude;
        [Range(0f, 10f)] public float flickerSpeed;
    }

    /// <summary>
    /// Подложка экрана драфта «по рецепту карт» (День 14): видео святилища проигрывается в материал
    /// Sprite-Lit-Default на прямоугольнике позади интерфейса, поэтому его освещают настоящие Light2D
    /// (мерцание — BattleLightAnimator), а камера меню на время драфта получает постобработку (Bloom из VP_Draft).
    /// Overlay-интерфейс драфта остаётся поверх и не размывается Bloom.
    /// Подложка показывается по событию DraftViewController.OnDraftShown и прячется по OnDraftHidden:
    /// видео ставится на паузу, свет и постобработка выключаются, видеофон меню на это время тоже ставится на паузу.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DraftBackdropController : MonoBehaviour
    {
        public const float FrameAspect = 16f / 9f;

        [Header("Объекты сцены")]
        [SerializeField] private DraftViewController draftView;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private VideoPlayer menuVideoPlayer;

        [Header("Подложка")]
        [SerializeField] private Transform backdropQuad;
        [SerializeField] private Renderer backdropRenderer;
        [SerializeField] private VideoPlayer backdropVideo;
        [SerializeField] private GameObject lightsRoot;
        [SerializeField] private BattleLightAnimator lightAnimator;
        [SerializeField] private Volume postVolume;
        [SerializeField] private DraftBackdropLight[] lights = Array.Empty<DraftBackdropLight>();

        [Header("Отладка")]
        [SerializeField] private bool enableDetailedLogging = true;

        private UniversalAdditionalCameraData _cameraData;
        private bool _cameraPostProcessingBefore;
        private bool _menuVideoPausedByBackdrop;
        private bool _isShown;
        private bool _isSubscribed;
        private bool _isValid;
        private int _fittedScreenWidth = -1;
        private int _fittedScreenHeight = -1;
        private float _fittedOrthographicSize = -1f;
        private Vector2 _fittedCameraPosition;

        public bool IsShown => _isShown;

        private void Awake()
        {
            _isValid = Validate();
            if (!_isValid)
            {
                // Неполная подложка не должна торчать за главным меню
                if (backdropRenderer != null)
                {
                    backdropRenderer.enabled = false;
                }

                if (lightsRoot != null)
                {
                    lightsRoot.SetActive(false);
                }

                return;
            }

            _cameraData = targetCamera.GetUniversalAdditionalCameraData();

            backdropVideo.playOnAwake = false;
            backdropVideo.isLooping = true;
            backdropVideo.skipOnDrop = true;
            backdropVideo.audioOutputMode = VideoAudioOutputMode.None;
            backdropVideo.errorReceived += HandleVideoError;
            backdropVideo.Prepare();

            // Базовая интенсивность для мерцания берётся из света в момент регистрации — регистрируем один раз
            lightAnimator.Clear();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].light != null)
                {
                    lightAnimator.Register(lights[i].light, lights[i].flickerAmplitude, lights[i].flickerSpeed);
                }
            }

            SetBackdropVisible(false);
        }

        private void OnEnable()
        {
            if (!_isValid || _isSubscribed)
            {
                return;
            }

            draftView.OnDraftShown += HandleDraftShown;
            draftView.OnDraftHidden += HandleDraftHidden;
            _isSubscribed = true;
        }

        private void OnDisable()
        {
            if (_isSubscribed && draftView != null)
            {
                draftView.OnDraftShown -= HandleDraftShown;
                draftView.OnDraftHidden -= HandleDraftHidden;
            }

            _isSubscribed = false;
            HideBackdrop();
        }

        private void OnDestroy()
        {
            if (backdropVideo != null)
            {
                backdropVideo.errorReceived -= HandleVideoError;
            }
        }

        private void LateUpdate()
        {
            if (!_isShown)
            {
                return;
            }

            Vector3 cameraPosition = targetCamera.transform.position;
            if (Screen.width != _fittedScreenWidth
                || Screen.height != _fittedScreenHeight
                || !Mathf.Approximately(targetCamera.orthographicSize, _fittedOrthographicSize)
                || !Mathf.Approximately(cameraPosition.x, _fittedCameraPosition.x)
                || !Mathf.Approximately(cameraPosition.y, _fittedCameraPosition.y))
            {
                FitToCamera();
            }
        }

        /// <summary>
        /// Растягивает кадр 16:9 на всю область камеры по принципу «cover» (без чёрных полос) и расставляет свет.
        /// Вызывается и из сборщика в редакторе.
        /// </summary>
        public void FitToCamera()
        {
            if (targetCamera == null || backdropQuad == null)
            {
                Debug.LogError("[DraftBackdrop] Не назначены камера или прямоугольник подложки — подгонка невозможна.", this);
                return;
            }

            if (!targetCamera.orthographic)
            {
                Debug.LogError("[DraftBackdrop] Камера меню не ортографическая — подложка рассчитана на orthographic.", this);
                return;
            }

            float cameraHeight = targetCamera.orthographicSize * 2f;
            float cameraWidth = cameraHeight * targetCamera.aspect;
            float frameWidth;
            float frameHeight;
            if (cameraWidth / cameraHeight > FrameAspect)
            {
                frameWidth = cameraWidth;
                frameHeight = cameraWidth / FrameAspect;
            }
            else
            {
                frameHeight = cameraHeight;
                frameWidth = cameraHeight * FrameAspect;
            }

            Vector3 cameraPosition = targetCamera.transform.position;
            transform.position = new Vector3(cameraPosition.x, cameraPosition.y, 0f);
            backdropQuad.localPosition = Vector3.zero;
            backdropQuad.localScale = new Vector3(frameWidth, frameHeight, 1f);

            for (int i = 0; i < lights.Length; i++)
            {
                Light2D light = lights[i].light;
                if (light == null || light.lightType == Light2D.LightType.Global)
                {
                    continue;
                }

                Vector2 position = lights[i].normalizedPosition;
                light.transform.position = new Vector3(
                    cameraPosition.x + (position.x - 0.5f) * frameWidth,
                    cameraPosition.y + (0.5f - position.y) * frameHeight,
                    0f);

                float outerRadius = lights[i].radiusFraction * frameHeight;
                light.pointLightOuterRadius = outerRadius;
                light.pointLightInnerRadius = outerRadius * 0.15f;
            }

            _fittedScreenWidth = Screen.width;
            _fittedScreenHeight = Screen.height;
            _fittedOrthographicSize = targetCamera.orthographicSize;
            _fittedCameraPosition = new Vector2(cameraPosition.x, cameraPosition.y);
        }

        private void HandleDraftShown(MatchSessionConfig config)
        {
            ShowBackdrop();
        }

        private void HandleDraftHidden()
        {
            HideBackdrop();
        }

        private void ShowBackdrop()
        {
            if (!_isValid || _isShown)
            {
                return;
            }

            _isShown = true;
            FitToCamera();
            SetBackdropVisible(true);

            if (_cameraData != null)
            {
                _cameraPostProcessingBefore = _cameraData.renderPostProcessing;
                _cameraData.renderPostProcessing = true;
            }

            if (menuVideoPlayer != null && menuVideoPlayer.isPlaying)
            {
                menuVideoPlayer.Pause();
                _menuVideoPausedByBackdrop = true;
            }

            backdropVideo.Play();

            if (enableDetailedLogging)
            {
                Debug.Log($"<color=#9B59D0>[DraftBackdrop]</color> Подложка драфта включена: видео {(backdropVideo.isPrepared ? "готово" : "ещё готовится")}, " +
                          $"источников света {lights.Length} (мерцают {lightAnimator.Count}), Bloom {(postVolume != null ? "включён" : "не назначен")}, " +
                          $"кадр {backdropQuad.localScale.x:0.00}×{backdropQuad.localScale.y:0.00}, экран {Screen.width}×{Screen.height}.");
            }
        }

        private void HideBackdrop()
        {
            if (!_isValid || !_isShown)
            {
                return;
            }

            _isShown = false;
            SetBackdropVisible(false);

            if (backdropVideo != null && backdropVideo.isPlaying)
            {
                backdropVideo.Pause();
            }

            if (_cameraData != null)
            {
                _cameraData.renderPostProcessing = _cameraPostProcessingBefore;
            }

            if (_menuVideoPausedByBackdrop && menuVideoPlayer != null)
            {
                menuVideoPlayer.Play();
            }

            _menuVideoPausedByBackdrop = false;

            if (enableDetailedLogging)
            {
                Debug.Log("<color=#9B59D0>[DraftBackdrop]</color> Подложка драфта выключена, постобработка камеры восстановлена.");
            }
        }

        private void SetBackdropVisible(bool visible)
        {
            backdropRenderer.enabled = visible;
            lightsRoot.SetActive(visible);
            lightAnimator.enabled = visible;
            if (postVolume != null)
            {
                postVolume.enabled = visible;
            }
        }

        private void HandleVideoError(VideoPlayer source, string message)
        {
            Debug.LogError($"[DraftBackdrop] Ошибка видео подложки: {message}. Будет показан статичный кадр-постер.", this);
        }

        private bool Validate()
        {
            if (draftView == null)
            {
                Debug.LogError("[DraftBackdrop] Не назначен DraftViewController — подложка не будет появляться. Пересоберите: Solutio → Собрать подложку драфта.", this);
                return false;
            }

            if (!draftView.gameObject.scene.IsValid())
            {
                Debug.LogError("[DraftBackdrop] draftView ссылается на префаб-ассет, а не на объект сцены — назначьте экземпляр DraftCanvas из сцены.", this);
                return false;
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    Debug.LogError("[DraftBackdrop] Не найдена камера меню (MainCamera).", this);
                    return false;
                }

                Debug.LogWarning("[DraftBackdrop] Камера не назначена — взята Camera.main.", this);
            }

            if (backdropQuad == null || backdropRenderer == null || backdropVideo == null || lightsRoot == null || lightAnimator == null)
            {
                Debug.LogError("[DraftBackdrop] Не назначены части подложки (прямоугольник, рендерер, видео, свет или аниматор). Пересоберите: Solutio → Собрать подложку драфта.", this);
                return false;
            }

            return true;
        }
    }
}
