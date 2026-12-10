using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI
{
    /// <summary>
    /// День 20. Прокручиваемое содержимое боевой плашки: ScrollRect (вертикально, колесо мыши) и viewport с маской.
    /// Создаётся кодом, поэтому плашки собираются без префабов. Регистрирует всю плашку в UiScrollGuard,
    /// чтобы колесо над ней не зумило карту.
    /// </summary>
    public sealed class PanelScrollView
    {
        public GameObject Root { get; }
        public RectTransform Viewport { get; }
        public RectTransform Content { get; }
        public ScrollRect Scroll { get; }
        private readonly RectTransform _guardZone;

        private PanelScrollView(GameObject root, RectTransform guardZone, RectTransform viewport, RectTransform content, ScrollRect scroll)
        {
            Root = root;
            _guardZone = guardZone;
            Viewport = viewport;
            Content = content;
            Scroll = scroll;
        }

        /// <summary>
        /// Создаёт ScrollRect внутри parent: отступ сверху top и снизу bottom (в пикселях), на всю ширину.
        /// guardZone — прямоугольник плашки, над которым камера не зумит.
        /// </summary>
        public static PanelScrollView Create(RectTransform parent, RectTransform guardZone, float top, float bottom, float contentHeight)
        {
            RectTransform zone = NewStretched("Scroll", parent);
            zone.offsetMin = new Vector2(0f, bottom);
            zone.offsetMax = new Vector2(0f, -top);
            ScrollRect scroll = zone.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            RectTransform viewport = NewStretched("Viewport", zone);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.01f);

            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            RectTransform content = (RectTransform)contentObject.transform;
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, contentHeight);

            scroll.viewport = viewport;
            scroll.content = content;
            UiScrollGuard.Register(guardZone);
            return new PanelScrollView(zone.gameObject, guardZone, viewport, content, scroll);
        }

        /// <summary>Снимает регистрацию зоны (вызывать при уничтожении плашки).</summary>
        public void Dispose()
        {
            UiScrollGuard.Unregister(_guardZone);
        }

        /// <summary>Меняет высоту содержимого, чтобы колесо дошло до последней строки.</summary>
        public void SetContentHeight(float height)
        {
            Content.sizeDelta = new Vector2(0f, height);
        }

        private static RectTransform NewStretched(string objectName, Transform parent)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }
    }
}
