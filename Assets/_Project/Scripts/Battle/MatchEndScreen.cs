using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using Solutio.Database;
using Solutio.Heroes;
using Solutio.Items;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Solutio.Battle
{
    /// <summary>
    /// День 21. Экран итогов матча по макету Resources/MatchEnd/screen_bg.png (1536×1024, рамка, вороны, кристаллы,
    /// пустые поля таблицы и кнопок). Текст, портреты и иконки ставятся поверх по координатам макета.
    /// Свет: мягкие цветные ореолы за заголовком, кнопками и кристаллами с пульсацией (DOTween, unscaledTime),
    /// свечение TMP на заголовке. Показ — CanvasGroup + DOTween, без SetActive.
    /// «ПОЛНАЯ ИСТОРИЯ МАТЧА» открывает журнал match_purchases текущего матча.
    /// </summary>
    public sealed class MatchEndScreen : MonoBehaviour
    {
        private const string MenuSceneName = "MainMenu";
        private const float FadeTime = 0.5f;
        private const float DesignW = 1672f;
        private const float DesignH = 941f;

        private static readonly Color Cyan = new Color(0.37f, 0.91f, 1f, 1f);
        private static readonly Color Red = new Color(1f, 0.3f, 0.35f, 1f);
        private static readonly Color Magenta = new Color(0.78f, 0.24f, 1f, 1f);
        private static readonly Color Gold = new Color(1f, 0.9f, 0.3f, 1f);
        private static readonly Color Lavender = new Color(0.93f, 0.9f, 1f, 1f);
        private static readonly Color RoleSupport = new Color(0.45f, 0.95f, 1f, 1f);
        private static readonly Color RoleTank = new Color(0.55f, 0.75f, 1f, 1f);
        private static readonly Color RoleCarry = new Color(0.9f, 0.7f, 1f, 1f);

        private static readonly float[] RowY = { 323f, 387f, 449f, 512f, 576f };
        private static Sprite _glowSprite;

        private readonly List<MatchPurchaseLog.Entry> _logBuffer = new List<MatchPurchaseLog.Entry>(256);
        private readonly List<GameObject> _dynamic = new List<GameObject>(64);
        private readonly List<Image> _glows = new List<Image>(8);

        private CanvasGroup _root;
        private CanvasGroup _history;
        private RectTransform _design;
        private TMP_Text _title;
        private TMP_Text _summary;
        private TMP_Text _historyText;
        private TMP_FontAsset _font;
        private int _matchId = -1;
        private bool _built;
        private Sequence _pulse;

        /// <summary>Показывает экран с итогами и сводкой по героям.</summary>
        public void Show(bool win, int points, int kills, int deaths, int assists, double seconds, bool saved, int matchId,
            IReadOnlyList<HeroSummary> heroes)
        {
            Build();
            _matchId = matchId;

            Color accent = win ? Cyan : Red;
            _title.text = win ? "ПОБЕДА" : "ПОРАЖЕНИЕ";
            _title.color = accent;
            ApplyGlow(_title, accent, 0.55f);
            for (int i = 0; i < _glows.Count; i++)
            {
                if (_glows[i].name == "TitleGlow")
                {
                    _glows[i].color = new Color(accent.r, accent.g, accent.b, 0.35f);
                }
            }

            int minutes = (int)(seconds / 60.0);
            int secs = (int)(seconds % 60.0);
            _summary.text = $"Очки <b>{points}</b>   ·   У/С/П <b>{kills} / {deaths} / {assists}</b>   ·   Длительность <b>{minutes:00}:{secs:00}</b>   ·   " +
                            (saved ? "Результат сохранён" : "Результат не сохранён");

            for (int i = 0; i < _dynamic.Count; i++)
            {
                Destroy(_dynamic[i]);
            }

            _dynamic.Clear();
            int count = Mathf.Min(heroes.Count, RowY.Length);
            for (int i = 0; i < count; i++)
            {
                BuildRow(i, heroes[i]);
            }

            _root.DOKill();
            _root.alpha = 0f;
            _root.blocksRaycasts = true;
            _root.DOFade(1f, FadeTime).SetUpdate(true).SetRecyclable(false);
            _history.alpha = 0f;
            _history.blocksRaycasts = false;
            StartPulse();
        }

        /// <summary>Скрывает экран и историю (без SetActive).</summary>
        public void Hide()
        {
            if (!_built)
            {
                return;
            }

            _pulse?.Kill();
            _history.alpha = 0f;
            _history.blocksRaycasts = false;
            _root.alpha = 0f;
            _root.blocksRaycasts = false;
        }

        private void OnDestroy()
        {
            _pulse?.Kill();
        }

        private void BuildRow(int index, HeroSummary h)
        {
            float y = RowY[index];
            Sprite heroPortrait = HeroPortraitLibrary.Get(h.HeroId) ?? MatchEndAssets.Load(PortraitKey(index));
            Image portrait = Place(_design, "Portrait", heroPortrait, 258f, y, 44f, 66f);
            portrait.preserveAspect = true;
            _dynamic.Add(portrait.gameObject);

            _dynamic.Add(Text(_design, h.Name, 25f, Lavender, TextAlignmentOptions.MidlineLeft, 312f, y, 250f, 56f, false, true).gameObject);

            Image roleIcon = Place(_design, "RoleIcon", MatchEndAssets.Load(RoleIconKey(h.Role)), 596f, y, 36f, 36f);
            roleIcon.preserveAspect = true;
            _dynamic.Add(roleIcon.gameObject);
            _dynamic.Add(Text(_design, h.Role, 23f, RoleColor(h.Role), TextAlignmentOptions.MidlineLeft, 622f, y, 120f, 56f, false, false).gameObject);

            _dynamic.Add(Text(_design, h.Kills.ToString(), 30f, Lavender, TextAlignmentOptions.Midline, 786f, y, 100f, 56f, false, false).gameObject);
            _dynamic.Add(Text(_design, h.Deaths.ToString(), 30f, Lavender, TextAlignmentOptions.Midline, 909f, y, 100f, 56f, false, false).gameObject);
            _dynamic.Add(Text(_design, h.Assists.ToString(), 30f, Lavender, TextAlignmentOptions.Midline, 1029f, y, 100f, 56f, false, false).gameObject);

            int[] ids = h.ItemIds;
            float[] sx = { 1148f, 1205f, 1261f, 1318f };
            for (int s = 0; s < 4; s++)
            {
                if (ids == null || s >= ids.Length || ids[s] <= 0)
                {
                    continue;
                }

                Image icon = Place(_design, "Item" + s, MatchEndAssets.Load(ItemKey(ids[s])), sx[s], y, 48f, 48f);
                _dynamic.Add(icon.gameObject);
            }

            _dynamic.Add(Text(_design, h.Spent + " з.", 28f, Gold, TextAlignmentOptions.MidlineRight, 1475f, y, 150f, 56f, false, false).gameObject);
        }

        private static string RoleIconKey(string role)
        {
            if (role == "Support")
            {
                return "role_support";
            }

            return role == "Tank" ? "role_tank" : "role_carry";
        }

        private static string PortraitKey(int i)
        {
            switch (i % 4)
            {
                case 0: return "portrait_cyan";
                case 1: return "portrait_red";
                case 2: return "portrait_blue";
                default: return "portrait_green";
            }
        }

        private static string ItemKey(int itemId)
        {
            return "item_" + (itemId % 14).ToString("00");
        }

        private static Color RoleColor(string role)
        {
            if (role == "Support")
            {
                return RoleSupport;
            }

            return role == "Tank" ? RoleTank : RoleCarry;
        }

        private void StartPulse()
        {
            _pulse?.Kill();
            _pulse = DOTween.Sequence().SetUpdate(true).SetRecyclable(false).SetLoops(-1, LoopType.Yoyo);
            for (int i = 0; i < _glows.Count; i++)
            {
                Image g = _glows[i];
                float baseA = g.color.a;
                _pulse.Join(g.DOFade(baseA * 0.45f, 1.6f).SetEase(Ease.InOutSine));
            }
        }

        private void OpenHistory()
        {
            if (_matchId <= 0)
            {
                _historyText.text = "Матч не записан в базу — истории нет.";
            }
            else if (MatchPurchaseLog.TryLoad(DatabaseManager.Instance, _matchId, _logBuffer))
            {
                _historyText.text = FormatLog(_logBuffer);
            }
            else
            {
                _historyText.text = "Не удалось прочитать журнал матча.";
            }

            _history.DOKill();
            _history.blocksRaycasts = true;
            _history.DOFade(1f, FadeTime).SetUpdate(true).SetRecyclable(false);
        }

        private void CloseHistory()
        {
            _history.DOKill();
            _history.blocksRaycasts = false;
            _history.DOFade(0f, FadeTime).SetUpdate(true).SetRecyclable(false);
        }

        private static string FormatLog(List<MatchPurchaseLog.Entry> entries)
        {
            if (entries.Count == 0)
            {
                return "В этом матче покупок не было.";
            }

            StringBuilder sb = new StringBuilder(entries.Count * 80);
            sb.Append("<color=#FFE64D><pos=0>Время<pos=120>Герой<pos=430>Действие<pos=610>Предмет<pos=1060>Золото</color>\n");
            for (int i = 0; i < entries.Count; i++)
            {
                MatchPurchaseLog.Entry e = entries[i];
                int m = (int)(e.Time / 60.0);
                int s = (int)(e.Time % 60.0);
                sb.Append($"<pos=0>{m:00}:{s:00}<pos=120>{e.Hero}<pos=430>{ActionName(e.Action)}<pos=610>{e.Item}<pos=1060>{e.GoldDelta:+#;-#;0} з.\n");
            }

            return sb.ToString();
        }

        private static string ActionName(string action)
        {
            switch (action)
            {
                case "Buy": return "Покупка";
                case "Replace": return "Замена";
                case "Sell": return "Продажа";
                default: return action;
            }
        }

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _font = TMP_Settings.defaultFontAsset;

            GameObject canvasObject = new GameObject("MatchEndCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            GameObject rootGo = new GameObject("Root", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            rootGo.transform.SetParent(canvasObject.transform, false);
            RectTransform rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
            rootGo.GetComponent<Image>().color = new Color(0.01f, 0f, 0.03f, 0.82f);
            _root = rootGo.GetComponent<CanvasGroup>();
            _root.alpha = 0f;
            _root.blocksRaycasts = false;

            _design = NewDesign(rootRt, "Design");
            BuildMain(_design);

            GameObject histGo = new GameObject("History", typeof(RectTransform), typeof(CanvasGroup));
            histGo.transform.SetParent(rootRt, false);
            RectTransform histRt = (RectTransform)histGo.transform;
            histRt.anchorMin = Vector2.zero;
            histRt.anchorMax = Vector2.one;
            histRt.offsetMin = histRt.offsetMax = Vector2.zero;
            _history = histGo.GetComponent<CanvasGroup>();
            _history.alpha = 0f;
            _history.blocksRaycasts = false;
            RectTransform histDesign = NewDesign(histRt, "Design");
            BuildHistory(histDesign);
        }

        /// <summary>Контейнер 1536×1024 по центру, масштаб «по высоте экрана» (вписывается целиком).</summary>
        private static RectTransform NewDesign(RectTransform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(DesignW, DesignH);
            r.anchoredPosition = Vector2.zero;
            // Макет 16:9 растягивается на весь экран (cover по канвасу 1920×1080).
            float k = Mathf.Max(1920f / DesignW, 1080f / DesignH);
            r.localScale = new Vector3(k, k, 1f);
            return r;
        }

        private void BuildMain(RectTransform d)
        {
            Image bg = Place(d, "Background", MatchEndAssets.Load("screen_bg"), DesignW * 0.5f, DesignH * 0.5f, DesignW, DesignH);
            bg.preserveAspect = false;

            AddGlow(d, "TitleGlow", 836f, 82f, 700f, 200f, new Color(0.3f, 0.9f, 1f, 0.35f));
            AddGlow(d, "BtnMenuGlow", 565f, 743f, 560f, 150f, new Color(0.8f, 0.25f, 1f, 0.3f));
            AddGlow(d, "BtnHistGlow", 1082f, 743f, 640f, 150f, new Color(0.25f, 0.8f, 1f, 0.35f));
            AddGlow(d, "CrystalLGlow", 110f, 700f, 380f, 340f, new Color(0.85f, 0.25f, 1f, 0.3f));
            AddGlow(d, "CrystalRGlow", 1560f, 700f, 380f, 340f, new Color(0.45f, 0.5f, 1f, 0.3f));
            AddGlow(d, "TableGlow", 836f, 420f, 1400f, 480f, new Color(0.65f, 0.2f, 0.95f, 0.1f));

            _title = Text(d, "ПОБЕДА", 100f, Cyan, TextAlignmentOptions.Center, 836f, 82f, 560f, 110f, false);
            ApplyGlow(_title, Cyan, 0.55f);

            _summary = Text(d, "", 25f, Lavender, TextAlignmentOptions.Center, 860f, 179f, 1000f, 46f, false);

            string[] heads = { "Герой", "Роль", "Убийства", "Смерти", "Помощь", "Предметы", "Потрачено" };
            float[] hx = { 312f, 577f, 786f, 909f, 1029f, 1233f, 1475f };
            TextAlignmentOptions[] ha =
            {
                TextAlignmentOptions.MidlineLeft, TextAlignmentOptions.MidlineLeft, TextAlignmentOptions.Midline,
                TextAlignmentOptions.Midline, TextAlignmentOptions.Midline, TextAlignmentOptions.Midline, TextAlignmentOptions.MidlineRight
            };
            for (int i = 0; i < heads.Length; i++)
            {
                Text(d, heads[i], 27f, Lavender, ha[i], hx[i], 258f, 200f, 44f, false);
            }

            Button menu = NewButton(d, "BtnMenu", "В МЕНЮ", 565f, 743f, 410f, 70f, Magenta, false);
            menu.onClick.AddListener(() => SceneManager.LoadSceneAsync(MenuSceneName, LoadSceneMode.Single));
            Button hist = NewButton(d, "BtnHistory", "ПОЛНАЯ ИСТОРИЯ МАТЧА", 1082f, 743f, 470f, 70f, Cyan, true);
            hist.onClick.AddListener(OpenHistory);

            for (int i = 0; i < _glows.Count; i++)
            {
                // Ореолы кликов не блокируют.
                _glows[i].raycastTarget = false;
            }
        }

        private void BuildHistory(RectTransform d)
        {
            Image bg = Place(d, "Background", MatchEndAssets.Load("screen_bg"), DesignW * 0.5f, DesignH * 0.5f, DesignW, DesignH);
            bg.preserveAspect = false;
            bg.raycastTarget = true;

            TMP_Text title = Text(d, "ИСТОРИЯ МАТЧА", 72f, Cyan, TextAlignmentOptions.Center, 836f, 82f, 640f, 110f, false);
            ApplyGlow(title, Cyan, 0.45f);
            Text(d, "Покупки, замены и продажи героев в этом матче", 27f, Lavender, TextAlignmentOptions.Center, 840f, 179f, 1000f, 46f, false);

            GameObject scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect), typeof(Image));
            scrollGo.transform.SetParent(d, false);
            RectTransform sr = (RectTransform)scrollGo.transform;
            sr.anchorMin = sr.anchorMax = new Vector2(0f, 1f);
            sr.pivot = new Vector2(0f, 1f);
            sr.anchoredPosition = new Vector2(215f, -300f);
            sr.sizeDelta = new Vector2(1250f, 310f);
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.004f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            RectTransform cr = (RectTransform)content.transform;
            cr.anchorMin = new Vector2(0f, 1f);
            cr.anchorMax = new Vector2(1f, 1f);
            cr.pivot = new Vector2(0f, 1f);
            cr.anchoredPosition = Vector2.zero;
            cr.sizeDelta = Vector2.zero;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TextMeshProUGUI body = content.AddComponent<TextMeshProUGUI>();
            body.font = _font;
            body.fontSize = 24f;
            body.color = Lavender;
            body.alignment = TextAlignmentOptions.TopLeft;
            body.textWrappingMode = TextWrappingModes.NoWrap;
            body.lineSpacing = 8f;
            body.raycastTarget = false;
            _historyText = body;

            ScrollRect scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = cr;
            scroll.viewport = sr;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            Button close = NewButton(d, "BtnClose", "ЗАКРЫТЬ", 565f, 743f, 410f, 70f, Magenta, false);
            close.onClick.AddListener(CloseHistory);
            Button menu = NewButton(d, "BtnMenuH", "В МЕНЮ", 1082f, 743f, 470f, 70f, Cyan, true);
            menu.onClick.AddListener(() => SceneManager.LoadSceneAsync(MenuSceneName, LoadSceneMode.Single));
        }

        // ── Вспомогательные построители (координаты — пиксели макета, начало сверху-слева) ──

        private static Image Place(RectTransform parent, string name, Sprite sprite, float cx, float cy, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(cx, -cy);
            r.sizeDelta = new Vector2(w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            if (sprite == null)
            {
                img.color = new Color(1f, 1f, 1f, 0f);
            }

            return img;
        }

        private void AddGlow(RectTransform parent, string name, float cx, float cy, float w, float h, Color color)
        {
            Image g = Place(parent, name, GetGlowSprite(), cx, cy, w, h);
            g.color = color;
            _glows.Add(g);
        }

        /// <summary>Опорная точка по горизонтали: левое выравнивание — cx это левый край, правое — правый.</summary>
        private static float PivotX(TextAlignmentOptions align)
        {
            string a = align.ToString();
            if (a.EndsWith("Left")) return 0f;
            if (a.EndsWith("Right")) return 1f;
            return 0.5f;
        }

        private TMP_Text Text(RectTransform parent, string value, float size, Color color, TextAlignmentOptions align, float cx, float cy, float w, float h, bool bold, bool autoSize = false)
        {
            GameObject go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(PivotX(align), 0.5f);
            r.anchoredPosition = new Vector2(cx, -cy);
            r.sizeDelta = new Vector2(w, h);
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            t.font = _font;
            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            if (autoSize)
            {
                t.enableAutoSizing = true;
                t.fontSizeMin = 14f;
                t.fontSizeMax = size;
            }

            return t;
        }

        /// <summary>Прозрачная кнопка поверх нарисованной рамки макета; текст со свечением.</summary>
        private Button NewButton(RectTransform parent, string name, string label, float cx, float cy, float w, float h, Color glowColor, bool strong)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(cx, -cy);
            r.sizeDelta = new Vector2(w, h);
            Image img = go.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.001f);

            Button b = go.GetComponent<Button>();
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.6f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.9f, 1f);
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.targetGraphic = img;

            TMP_Text text = Text(r, label, 28f, Lavender, TextAlignmentOptions.Center, w * 0.5f, h * 0.5f, w - 60f, h, false, true);
            RectTransform tr = text.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.anchoredPosition = Vector2.zero;
            ApplyGlow(text, glowColor, strong ? 0.4f : 0.25f);
            return b;
        }

        private static void ApplyGlow(TMP_Text text, Color color, float power)
        {
            if (text == null)
            {
                return;
            }

            Material m = text.fontMaterial;
            m.EnableKeyword("GLOW_ON");
            m.SetColor(ShaderUtilities.ID_GlowColor, new Color(color.r, color.g, color.b, 0.9f));
            m.SetFloat(ShaderUtilities.ID_GlowPower, power);
            m.SetFloat(ShaderUtilities.ID_GlowOuter, 0.4f);
        }

        /// <summary>Мягкий радиальный ореол (строится один раз кодом).</summary>
        private static Sprite GetGlowSprite()
        {
            if (_glowSprite == null)
            {
                const int size = 128;
                Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Color32[] px = new Color32[size * size];
                float c = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f - c) / c;
                        float dy = (y + 0.5f - c) / c;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        a *= a;
                        px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                }

                t.SetPixels32(px);
                t.Apply();
                _glowSprite = Sprite.Create(t, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            }

            return _glowSprite;
        }
    }

    /// <summary>Сводка героя для экрана итогов (заполняется MatchEndResult).</summary>
    public readonly struct HeroSummary
    {
        public readonly string Name;
        public readonly string Role;
        public readonly int HeroId;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly int Assists;
        public readonly int[] ItemIds;
        public readonly int Spent;

        public HeroSummary(string name, string role, int heroId, int kills, int deaths, int assists, int[] itemIds, int spent)
        {
            Name = name;
            Role = role;
            HeroId = heroId;
            Kills = kills;
            Deaths = deaths;
            Assists = assists;
            ItemIds = itemIds;
            Spent = spent;
        }
    }
}
