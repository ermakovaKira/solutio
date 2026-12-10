using System;
using DG.Tweening;
using UnityEngine;

namespace Solutio.UI.Menu
{
    /// <summary>
    /// Базовый экран меню: интерфейс строится кодом в Build(), показ и скрытие — только
    /// через CanvasGroup и DOTween (без SetActive).
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class MenuScreen : MonoBehaviour
    {
        private const float FadeDuration = 0.3f;

        private CanvasGroup _group;
        private Tween _fadeTween;

        protected RectTransform Root { get; private set; }

        public bool IsVisible { get; private set; }

        /// <summary>Нажата кнопка «Назад» этого экрана.</summary>
        public event Action OnBack;

        protected void RaiseBack() => OnBack?.Invoke();

        public void Initialize()
        {
            _group = GetComponent<CanvasGroup>();
            Root = (RectTransform)transform;
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            Build();
        }

        protected abstract void Build();

        /// <summary>Вызывается перед проявлением: обновить данные экрана.</summary>
        protected virtual void OnBeforeShow()
        {
        }

        /// <summary>Вызывается перед скрытием: сохранить изменения.</summary>
        protected virtual void OnBeforeHide()
        {
        }

        public void Show(Action onComplete = null)
        {
            OnBeforeShow();
            IsVisible = true;
            _group.interactable = true;
            _group.blocksRaycasts = true;
            transform.SetAsLastSibling();

            _fadeTween?.Kill();
            _fadeTween = _group
                .DOFade(1f, FadeDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetRecyclable(false)
                .OnComplete(() => onComplete?.Invoke());
        }

        public void Hide(Action onComplete = null, bool instant = false)
        {
            if (IsVisible)
            {
                OnBeforeHide();
            }

            IsVisible = false;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            _fadeTween?.Kill();

            if (instant)
            {
                _group.alpha = 0f;
                onComplete?.Invoke();
                return;
            }

            _fadeTween = _group
                .DOFade(0f, FadeDuration)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .SetRecyclable(false)
                .OnComplete(() => onComplete?.Invoke());
        }

        /// <summary>Кнопка «Назад» с общим стилем меню.</summary>
        protected UnityEngine.UI.Button AddBack(Layout l, float x0, float y0, float x1, float y1, string label = "← НАЗАД")
        {
            UnityEngine.UI.Button back = MenuUi.MakeButton(Root, "BackButton", "Btn_Back", label, 36f);
            l.Place((RectTransform)back.transform, x0, y0, x1, y1);
            back.onClick.AddListener(RaiseBack);
            return back;
        }

        protected virtual void OnDestroy()
        {
            _fadeTween?.Kill();
        }
    }
}
