using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>
    /// Сетка в координатах макета (ширина × высота в «пикселях превью»).
    /// Фоны растягиваются на весь экран, поэтому элементы привязываются якорями к долям экрана.
    /// </summary>
    public readonly struct Layout
    {
        public readonly float W;
        public readonly float H;

        public Layout(float w, float h)
        {
            W = w;
            H = h;
        }

        public void Place(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0 / W, 1f - y1 / H);
            rt.anchorMax = new Vector2(x1 / W, 1f - y0 / H);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public RectTransform Add(Transform parent, string name, float x0, float y0, float x1, float y1)
        {
            RectTransform rt = MenuUi.NewRect(parent, name);
            Place(rt, x0, y0, x1, y1);
            return rt;
        }

        /// <summary>Высота в пикселях канваса 1920×1080 для высоты в единицах макета.</summary>
        public float PxY(float units) => units * MenuUi.RefHeight / H;

        /// <summary>Ширина в пикселях канваса 1920×1080 для ширины в единицах макета.</summary>
        public float PxX(float units) => units * MenuUi.RefWidth / W;
    }

    /// <summary>Фабрика элементов интерфейса меню: спрайты из Resources/MenuUI, текст Underdog SDF (шрифт по умолчанию TMP).</summary>
    public static class MenuUi
    {
        public const float RefWidth = 1920f;
        public const float RefHeight = 1080f;

        public static readonly Color Light = new Color(0.86f, 0.93f, 0.95f, 1f);
        public static readonly Color Dim = new Color(0.55f, 0.68f, 0.72f, 1f);
        public static readonly Color Teal = new Color(0.25f, 0.85f, 0.95f, 1f);
        public static readonly Color Gold = new Color(0.93f, 0.77f, 0.35f, 1f);
        public static readonly Color Good = new Color(0.45f, 0.9f, 0.65f, 1f);
        public static readonly Color Bad = new Color(0.95f, 0.4f, 0.4f, 1f);
        public static readonly Color Line = new Color(0.6f, 0.78f, 0.85f, 0.4f);

        private const string Folder = "MenuUI/";

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(32);

        // Рамка 9-slice в пикселях текстуры: спрайты тянутся по центру, углы остаются чёткими.
        private static readonly Dictionary<string, int> Borders = new Dictionary<string, int>
        {
            { "Btn_Teal", 16 }, { "Btn_Dark", 16 }, { "Btn_Teal_S", 16 }, { "Btn_Teal_S2", 16 },
            { "Btn_Red", 18 }, { "Btn_Purple", 18 }, { "Btn_Back", 24 }, { "Btn_Tab", 22 }, { "Btn_Tab_Active", 22 },
            { "Btn_Arrow", 16 }, { "Input_Field", 14 }, { "Panel_Side", 56 }, { "Slider_Track", 10 }, { "Slider_Fill", 10 }
        };

        public static Sprite GetSprite(string name)
        {
            if (Cache.TryGetValue(name, out Sprite cached))
            {
                return cached;
            }

            Sprite sprite = null;
            Texture2D texture = Resources.Load<Texture2D>(Folder + name);
            if (texture != null)
            {
                Vector4 border = Vector4.zero;
                if (Borders.TryGetValue(name, out int b))
                {
                    border = new Vector4(b, b, b, b);
                }

                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    border);
            }
            else
            {
                Debug.LogWarning($"[MenuUi] Нет спрайта Resources/{Folder}{name}.png");
            }

            Cache[name] = sprite;
            return sprite;
        }

        public static RectTransform NewRect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Размещение долями родителя (0..1, y считается сверху вниз).</summary>
        public static void Frac(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, 1f - y1);
            rt.anchorMax = new Vector2(x1, 1f - y0);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Прозрачная кнопка-строка: при наведении подсвечивается бирюзой.</summary>
        public static Button MakeRowButton(RectTransform row)
        {
            RectTransform rt = NewRect(row, "Hit");
            Stretch(rt);
            Image image = AddImage(rt, null, Color.white, true);
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(0.35f, 0.85f, 0.95f, 0.14f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.pressedColor = new Color(0.35f, 0.85f, 0.95f, 0.28f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        /// <summary>Ячейка таблицы: текст в долях ширины строки.</summary>
        public static TextMeshProUGUI Cell(
            RectTransform row, string text, float x0, float x1, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            TextMeshProUGUI t = Text(row, "Cell", text, size, color, align);
            Frac(t.rectTransform, x0, 0f, x1, 1f);
            Fit(t, 16f);
            return t;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static Image AddImage(RectTransform rt, string spriteName, Color color, bool raycast = false)
        {
            Image image = rt.gameObject.AddComponent<Image>();
            Sprite sprite = string.IsNullOrEmpty(spriteName) ? null : GetSprite(spriteName);
            image.sprite = sprite;
            image.type = sprite != null && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Image Background(Transform parent, string spriteName)
        {
            RectTransform rt = NewRect(parent, "Background");
            Stretch(rt);
            Image image = AddImage(rt, spriteName, Color.white, true);
            image.type = Image.Type.Simple;
            return image;
        }

        public static TextMeshProUGUI Text(
            Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
        {
            RectTransform rt = NewRect(parent, name);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        public static Button MakeButton(Transform parent, string name, string spriteName, string label, float fontSize)
        {
            RectTransform rt = NewRect(parent, name);
            Image image = AddImage(rt, spriteName, Color.white, true);
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            if (!string.IsNullOrEmpty(label))
            {
                TextMeshProUGUI text = Text(rt, "Label", label, fontSize, Light, TextAlignmentOptions.Center);
                Stretch(text.rectTransform);
            }

            return button;
        }

        public static void Fit(TextMeshProUGUI t, float min = 18f)
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = min;
        }

        public static void SetLabel(Button button, string label)
        {
            TextMeshProUGUI text = button.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
            {
                text.text = label;
            }
        }

        public static TMP_InputField MakeInput(Transform parent, string name, string placeholder, bool password, int limit)
        {
            RectTransform rt = NewRect(parent, name);
            // Объект неактивен, пока поле не настроено: TMP_InputField инициализируется уже с готовыми ссылками.
            rt.gameObject.SetActive(false);
            Image image = AddImage(rt, "Input_Field", Color.white, true);

            RectTransform area = NewRect(rt, "TextArea");
            Stretch(area);
            area.offsetMin = new Vector2(22f, 6f);
            area.offsetMax = new Vector2(-22f, -6f);
            area.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI ph = Text(area, "Placeholder", placeholder, 34f, new Color(Dim.r, Dim.g, Dim.b, 0.6f), TextAlignmentOptions.MidlineLeft);
            Stretch(ph.rectTransform);
            TextMeshProUGUI tx = Text(area, "Text", string.Empty, 34f, Light, TextAlignmentOptions.MidlineLeft);
            Stretch(tx.rectTransform);

            // Для поля ввода TMP требует обычный режим переполнения (Ellipsis ломает курсор и ввод).
            ph.overflowMode = TextOverflowModes.Overflow;
            tx.overflowMode = TextOverflowModes.Overflow;
            tx.richText = false;

            TMP_InputField input = rt.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = image;
            input.textViewport = area;
            input.textComponent = tx;
            input.placeholder = ph;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = limit;
            input.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
            input.richText = false;
            input.onFocusSelectAll = false;
            input.resetOnDeActivation = false;
            input.restoreOriginalTextOnEscape = false;
            input.shouldHideMobileInput = true;
            input.customCaretColor = true;
            input.caretColor = Teal;
            input.selectionColor = new Color(0.2f, 0.7f, 0.8f, 0.35f);

            // Компонент добавлен из кода: перезапуск после настройки полей создаёт каретку и включает ввод.
            rt.gameObject.SetActive(true);
            input.onSelect.AddListener(_ => Debug.Log($"[MenuUi] Поле «{name}» активно."));
            return input;
        }

        public static Slider MakeSlider(Transform parent, string name, float handleSizePx)
        {
            RectTransform rt = NewRect(parent, name);
            Slider slider = rt.gameObject.AddComponent<Slider>();

            RectTransform track = NewRect(rt, "Track");
            Stretch(track);
            AddImage(track, "Slider_Track", Color.white, true);

            RectTransform fillArea = NewRect(rt, "FillArea");
            Stretch(fillArea);
            RectTransform fill = NewRect(fillArea, "Fill");
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0.5f, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            AddImage(fill, "Slider_Fill", Color.white);

            RectTransform slideArea = NewRect(rt, "HandleArea");
            Stretch(slideArea);
            slideArea.offsetMin = new Vector2(handleSizePx * 0.5f, 0f);
            slideArea.offsetMax = new Vector2(-handleSizePx * 0.5f, 0f);
            RectTransform handle = NewRect(slideArea, "Handle");
            handle.sizeDelta = new Vector2(handleSizePx, handleSizePx);
            Image handleImage = AddImage(handle, "Slider_Handle", Color.white, true);

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            return slider;
        }

        /// <summary>Прокручиваемая область (колесо мыши и перетаскивание). Возвращает содержимое со стартовой высотой 0.</summary>
        public static RectTransform MakeScroll(Transform parent, string name, out ScrollRect scroll)
        {
            RectTransform view = NewRect(parent, name);
            Image hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            view.gameObject.AddComponent<RectMask2D>();

            RectTransform content = NewRect(view, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;
            scroll.inertia = true;
            return content;
        }

        public static void Clear(RectTransform content)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Object.Destroy(content.GetChild(i).gameObject);
            }
        }

        /// <summary>Строка списка высотой heightPx на позиции index.</summary>
        public static RectTransform MakeRow(RectTransform content, int index, float heightPx)
        {
            RectTransform row = NewRect(content, "Row" + index);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -index * heightPx);
            row.sizeDelta = new Vector2(0f, heightPx);
            return row;
        }

        public static void AddDivider(RectTransform row)
        {
            RectTransform line = NewRect(row, "Divider");
            line.anchorMin = new Vector2(0f, 0f);
            line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(0.5f, 0f);
            line.sizeDelta = new Vector2(0f, 2f);
            line.anchoredPosition = Vector2.zero;
            AddImage(line, null, Line);
        }

        public static void SetContentHeight(RectTransform content, ScrollRect scroll, float height)
        {
            content.sizeDelta = new Vector2(0f, height);
            scroll.verticalNormalizedPosition = 1f;
        }
    }
}
