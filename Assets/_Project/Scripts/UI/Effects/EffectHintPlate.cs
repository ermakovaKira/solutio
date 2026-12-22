using DG.Tweening;
using Solutio.Draft;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Effects
{
    /// <summary>
    /// Плашка эффекта у курсора: название и описание из базы.
    /// Одна на сцену: создаётся в коде при первом показе на отдельном Screen Space Overlay канвасе
    /// поверх всех экранов. Показ и скрытие через CanvasGroup и DOTween (без SetActive).
    /// </summary>
    public sealed class EffectHintPlate : MonoBehaviour
    {
        private const int SortingOrder = 1000;
        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float PlateWidth = 420f;
        private const float CursorOffset = 24f;
        private const float ScreenMargin = 12f;
        private const float FadeDuration = 0.12f;
        private const float TitleSize = 30f;
        private const float BodySize = 24f;

        private static readonly Color BackgroundColor = new Color(0.06f, 0.05f, 0.09f, 0.94f);
        private static readonly Color TitleColor = new Color(0.95f, 0.85f, 0.55f, 1f);
        private static readonly Color BodyColor = new Color(0.86f, 0.86f, 0.92f, 1f);

        private static EffectHintPlate _instance;

        private RectTransform _canvasRect;
        private RectTransform _rect;
        private CanvasGroup _group;
        private TMP_Text _title;
        private TMP_Text _body;
        private Tween _fadeTween;
        private bool _isVisible;

        /// <summary>Возвращает плашку сцены, создавая её при необходимости.</summary>
        public static EffectHintPlate Get()
        {
            if (_instance == null)
            {
                _instance = Create();
            }

            return _instance;
        }

        /// <summary>Прячет плашку, если она уже создана. Ничего не создаёт.</summary>
        public static void TryHide()
        {
            if (_instance != null)
            {
                _instance.Hide();
            }
        }

        /// <summary>Текст описания для показа: пустое описание выводится пустой строкой.</summary>
        public static string ResolveBody(string effectDescription)
        {
            return string.IsNullOrWhiteSpace(effectDescription) ? string.Empty : effectDescription.Trim();
        }

        /// <summary>
        /// Левый верхний угол плашки (начало координат — центр канваса) рядом с курсором.
        /// Плашка уходит влево или вверх, если справа или снизу не хватает места.
        /// </summary>
        public static Vector2 ComputeTopLeft(Vector2 cursor, Vector2 plateSize, Vector2 canvasSize, float offset, float margin)
        {
            float halfWidth = canvasSize.x * 0.5f;
            float halfHeight = canvasSize.y * 0.5f;

            float x = cursor.x + offset;
            if (x + plateSize.x > halfWidth - margin)
            {
                x = cursor.x - offset - plateSize.x;
            }

            x = Mathf.Clamp(x, -halfWidth + margin, halfWidth - margin - plateSize.x);

            float y = cursor.y - offset;
            if (y - plateSize.y < -halfHeight + margin)
            {
                y = cursor.y + offset + plateSize.y;
            }

            y = Mathf.Clamp(y, -halfHeight + margin + plateSize.y, halfHeight - margin);
            return new Vector2(x, y);
        }

        /// <summary>Показывает плашку с заголовком и описанием у курсора.</summary>
        public void Show(string effectName, string effectDescription)
        {
            _title.SetText(string.IsNullOrWhiteSpace(effectName) ? string.Empty : effectName.Trim());
            _body.SetText(ResolveBody(effectDescription));

            _isVisible = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
            Reposition();

            _fadeTween?.Kill();
            _fadeTween = _group
                .DOFade(1f, FadeDuration)
                .SetEase(Ease.OutQuad)
                .Owned(gameObject);
        }

        /// <summary>Плавно прячет плашку.</summary>
        public void Hide()
        {
            _isVisible = false;

            _fadeTween?.Kill();
            _fadeTween = _group
                .DOFade(0f, FadeDuration)
                .SetEase(Ease.InQuad)
                .Owned(gameObject);
        }

        private void Update()
        {
            if (_isVisible)
            {
                Reposition();
            }
        }

        private void OnDestroy()
        {
            _fadeTween?.Kill();
            _fadeTween = null;

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Reposition()
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, Input.mousePosition, null, out Vector2 cursor))
            {
                return;
            }

            _rect.anchoredPosition = ComputeTopLeft(cursor, _rect.rect.size, _canvasRect.rect.size, CursorOffset, ScreenMargin);
        }

        private static EffectHintPlate Create()
        {
            GameObject canvasObject = new GameObject("EffectHintCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform canvasRect = (RectTransform)canvasObject.transform;
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;

            GameObject plateObject = new GameObject(
                "EffectHintPlate",
                typeof(RectTransform), typeof(CanvasGroup), typeof(Image),
                typeof(VerticalLayoutGroup), typeof(ContentSizeFitter), typeof(EffectHintPlate));
            plateObject.transform.SetParent(canvasObject.transform, false);

            EffectHintPlate plate = plateObject.GetComponent<EffectHintPlate>();
            plate.Build(canvasRect);
            return plate;
        }

        private void Build(RectTransform canvasRect)
        {
            _canvasRect = canvasRect;
            _rect = (RectTransform)transform;
            _rect.anchorMin = new Vector2(0.5f, 0.5f);
            _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.pivot = new Vector2(0f, 1f);
            _rect.sizeDelta = new Vector2(PlateWidth, 0f);

            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            Image background = GetComponent<Image>();
            background.color = BackgroundColor;
            background.raycastTarget = false;

            VerticalLayoutGroup layout = GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 12);
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            _title = CreateText("Title", font, TitleSize, TitleColor);
            _body = CreateText("Body", font, BodySize, BodyColor);
        }

        private TMP_Text CreateText(string objectName, TMP_FontAsset font, float size, Color color)
        {
            GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(transform, false);

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }
    }
}
