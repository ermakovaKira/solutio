using System;
using DG.Tweening;
using Solutio.Equipment;
using Solutio.Items;
using Solutio.UI.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.Shop
{
    /// <summary>
    /// День 19. Окно магазина во время боя (View). Три карточки предметов, золото, таймер смены.
    /// Показ и скрытие — CanvasGroup + DOTween, без SetActive. Шрифт — Underdog SDF из TMP Settings.
    /// Иерархия строится методом BuildHierarchy: им же пользуется Editor-сборщик префаба
    /// «Solutio → Собрать магазин» и запасной вариант во время игры.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InGameShopUI : MonoBehaviour
    {
        public const string ResourceName = "InGameShopUI";

        private const float FadeTime = 0.2f;
        // Раскладка снята с макета 1695×928, K переводит пиксели макета в единицы Canvas (1920×1080).
        private const float K = 0.59f;
        private const float PanelWidth = 1695f * K;
        private const float PanelHeight = 928f * K;
        private const float CardWidth = 495f * K;
        private const float CardHeight = 617f * K;
        private const string ArtFolder = "Shop/";
        private const string CoinPath = "BattlePanel/Icon_Coin";

        [Serializable]
        public sealed class CardView
        {
            public CanvasGroup group;
            public Image background;
            public Outline outline;
            public Image icon;
            public TMP_Text rarity;
            public TMP_Text title;
            public TMP_Text bonuses;
            public TMP_Text cost;
            public Button buy;
            public Image buyImage;
            public TMP_Text buyLabel;
            public EffectHintSource hint;
        }

        [SerializeField] private CanvasGroup panelGroup;
        [SerializeField] private RectTransform panelRect;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button closeButton;
        [SerializeField] private CardView[] cards = new CardView[ShopOffers.SlotCount];
        [SerializeField] private Sprite[] cardSprites = new Sprite[4];

        private readonly System.Collections.Generic.Dictionary<int, Sprite> _iconCache = new System.Collections.Generic.Dictionary<int, Sprite>(32);

        private Tween _fade;
        private Tween _scale;
        private int _shownGold = -1;
        private int _shownSeconds = -1;

        public bool IsOpen { get; private set; }

        /// <summary>Привязывает обработчики: покупка слота (0..2) и закрытие.</summary>
        public void Bind(Action<int> onBuy, Action onClose)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() => onClose?.Invoke());
            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                cards[i].buy.onClick.RemoveAllListeners();
                cards[i].buy.onClick.AddListener(() => onBuy?.Invoke(slot));
            }
        }

        public void SetHero(string heroName)
        {
            titleText.text = "Магазин: " + heroName;
            statusText.text = string.Empty;
            _shownGold = -1;
            _shownSeconds = -1;
        }

        /// <summary>Выводит 3 карточки. Кнопка доступна, если слот не продан и хватает золота.</summary>
        public void ShowOffers(ShopOffers offers, int gold)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                ApplyCard(cards[i], offers.GetItem(i), offers.IsSold(i), gold);
            }
        }

        public void SetGold(int gold)
        {
            if (gold == _shownGold)
            {
                return;
            }

            _shownGold = gold;
            goldText.SetText("{0} зол.", gold);
        }

        public void SetTimer(float secondsLeft)
        {
            int seconds = Mathf.CeilToInt(secondsLeft);
            if (seconds == _shownSeconds)
            {
                return;
            }

            _shownSeconds = seconds;
            timerText.SetText("Смена через {0}:{1:00} или после убийства", seconds / 60, seconds % 60);
        }

        public void SetStatus(string message)
        {
            if (!statusText.enableAutoSizing)
            {
                // Длинные сообщения («Куплено: … (вместо …)») не обрезаются: шрифт ужимается, перенос отключён.
                statusText.textWrappingMode = TextWrappingModes.NoWrap;
                statusText.overflowMode = TextOverflowModes.Overflow;
                statusText.enableAutoSizing = true;
                statusText.fontSizeMax = 18f;
                statusText.fontSizeMin = 9f;
            }

            statusText.text = message;
        }

        public void Show()
        {
            IsOpen = true;
            panelGroup.interactable = true;
            panelGroup.blocksRaycasts = true;
            _fade?.Kill();
            _scale?.Kill();
            panelRect.localScale = new Vector3(0.94f, 0.94f, 1f);
            _fade = panelGroup.DOFade(1f, FadeTime).SetUpdate(true).SetRecyclable(false);
            _scale = panelRect.DOScale(1f, FadeTime).SetEase(Ease.OutBack).SetUpdate(true).SetRecyclable(false);
        }

        public void Hide()
        {
            IsOpen = false;
            panelGroup.interactable = false;
            panelGroup.blocksRaycasts = false;
            _fade?.Kill();
            _scale?.Kill();
            _fade = panelGroup.DOFade(0f, FadeTime).SetUpdate(true).SetRecyclable(false);
        }

        private void OnDestroy()
        {
            _fade?.Kill();
            _scale?.Kill();
        }

        private Sprite GetIcon(int itemId)
        {
            if (!_iconCache.TryGetValue(itemId, out Sprite icon))
            {
                icon = ItemIconLibrary.Get(itemId);
                _iconCache[itemId] = icon;
            }

            return icon;
        }

        private void ApplyCard(CardView card, ItemRecord item, bool sold, int gold)
        {
            bool visible = item != null;
            card.group.alpha = visible ? 1f : 0f;
            card.group.blocksRaycasts = visible;
            if (!visible)
            {
                EnsureHint(card).Clear();
                return;
            }

            EnsureHint(card).SetEffect(item.EffectTitle, item.EffectDescription);

            Color rarity = ItemRarityPalette.GetRarityColor(item.Rarity);
            Sprite frame = cardSprites != null && (int)item.Rarity < cardSprites.Length ? cardSprites[(int)item.Rarity] : null;
            card.background.sprite = frame;
            card.background.color = frame != null ? Color.white : ItemRarityPalette.GetRarityBackground(item.Rarity);
            card.outline.enabled = frame == null;
            card.outline.effectColor = rarity;
            Sprite icon = GetIcon(item.Id);
            card.icon.sprite = icon;
            card.icon.color = icon != null ? Color.white : Color.clear;
            card.rarity.SetText(ItemCatalogInfo.GetRarityDisplayName(item.Rarity).ToUpperInvariant());
            card.rarity.color = rarity;
            card.title.SetText(item.Name);
            card.bonuses.SetText(FormatBonusLines(item));
            card.cost.SetText("{0} зол.", item.Cost);

            bool canBuy = !sold && gold >= item.Cost;
            card.buy.interactable = canBuy;
            card.buyLabel.SetText(sold ? "Продано" : (canBuy ? "Купить" : "Не хватает"));
        }

        // Карточки из префаба создавались до появления плашки эффекта, поэтому компонент добавляется при первом обращении.
        private static EffectHintSource EnsureHint(CardView card)
        {
            if (card.hint == null)
            {
                card.hint = EffectHintSource.Attach(card.group.gameObject);
            }

            return card.hint;
        }

        private static string FormatBonusLines(ItemRecord item)
        {
            string text = string.Empty;
            text = AppendLine(text, item.BonusAttack, "АТК", ItemRarityPalette.StatAttack);
            text = AppendLine(text, item.BonusArmor, "БРН", ItemRarityPalette.StatArmor);
            text = AppendLine(text, item.BonusHp, "ЗДР", ItemRarityPalette.StatHp);
            return text;
        }

        private static string AppendLine(string text, int value, string label, Color32 color)
        {
            if (value == 0)
            {
                return text;
            }

            string line = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>+{value} {label}</color>";
            return text.Length == 0 ? line : text + "\n" + line;
        }

        // ---------------------------------------------------------------- сборка иерархии

        private static Sprite LoadArt(string name)
        {
            return Resources.Load<Sprite>(ArtFolder + name);
        }

        private static float M(float value)
        {
            return value * K;
        }

        /// <summary>Создаёт полную иерархию окна магазина (корень — Canvas с компонентом InGameShopUI).</summary>
        public static InGameShopUI BuildHierarchy()
        {
            GameObject root = new GameObject(ResourceName, typeof(RectTransform));
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            InGameShopUI view = root.AddComponent<InGameShopUI>();

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            Color gold = new Color(1f, 0.85f, 0.3f, 1f);
            Color dim = new Color(0.78f, 0.74f, 0.88f, 1f);
            Sprite coin = Resources.Load<Sprite>(CoinPath);

            view.cardSprites = new Sprite[4]
            {
                LoadArt("Card_Common"), LoadArt("Card_Rare"), LoadArt("Card_Epic"), LoadArt("Card_Legendary")
            };

            RectTransform panel = NewRect("Panel", root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelWidth, PanelHeight), new Vector2(0.5f, 0.5f));
            Image panelImage = panel.gameObject.AddComponent<Image>();
            Sprite panelSprite = LoadArt("Shop_Panel");
            panelImage.sprite = panelSprite;
            panelImage.color = panelSprite != null ? Color.white : new Color(0.07f, 0.04f, 0.12f, 0.96f);
            if (panelSprite == null)
            {
                Outline panelOutline = panel.gameObject.AddComponent<Outline>();
                panelOutline.effectColor = new Color(0.62f, 0.35f, 0.85f, 1f);
                panelOutline.effectDistance = new Vector2(3f, -3f);
            }

            view.panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            view.panelGroup.alpha = 0f;
            view.panelGroup.interactable = false;
            view.panelGroup.blocksRaycasts = false;
            view.panelRect = panel;

            view.titleText = NewText("Title", panel, font, 32f, Color.white, TextAlignmentOptions.Left, new Vector2(M(150f), -M(24f)), new Vector2(M(950f), M(70f)));
            view.timerText = NewText("Timer", panel, font, 17f, dim, TextAlignmentOptions.Left, new Vector2(M(150f), -M(108f)), new Vector2(M(800f), M(40f)));
            view.statusText = NewText("Status", panel, font, 18f, gold, TextAlignmentOptions.Right, new Vector2(M(900f), -M(108f)), new Vector2(M(620f), M(40f)));

            NewImage("GoldCoin", panel, coin, new Vector2(M(1350f), -M(52f)), new Vector2(M(46f), M(40f)));
            view.goldText = NewText("Gold", panel, font, 24f, gold, TextAlignmentOptions.Left, new Vector2(M(1405f), -M(44f)), new Vector2(M(170f), M(56f)));

            RectTransform close = NewRect("Close", panel, new Vector2(0f, 1f), new Vector2(M(1566f), -M(38f)), new Vector2(M(80f), M(68f)), new Vector2(0f, 1f));
            Image closeImage = close.gameObject.AddComponent<Image>();
            Sprite closeSprite = LoadArt("Btn_Close");
            closeImage.sprite = closeSprite;
            closeImage.color = closeSprite != null ? Color.white : new Color(0.45f, 0.12f, 0.16f, 1f);
            view.closeButton = close.gameObject.AddComponent<Button>();
            view.closeButton.targetGraphic = closeImage;
            view.closeButton.colors = TintColors(Color.white);
            if (closeSprite == null)
            {
                NewText("Label", close, font, 26f, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(M(80f), M(68f))).SetText("×");
            }

            view.cards = new CardView[ShopOffers.SlotCount];
            for (int i = 0; i < ShopOffers.SlotCount; i++)
            {
                view.cards[i] = BuildCard(panel, font, gold, coin, i);
            }

            return view;
        }

        private static CardView BuildCard(RectTransform panel, TMP_FontAsset font, Color gold, Sprite coin, int index)
        {
            float x = M(75f + index * 528f);
            RectTransform rect = NewRect($"Card{index}", panel, new Vector2(0f, 1f), new Vector2(x, -M(178f)), new Vector2(CardWidth, CardHeight), new Vector2(0f, 1f));
            CardView card = new CardView();
            card.group = rect.gameObject.AddComponent<CanvasGroup>();
            card.background = rect.gameObject.AddComponent<Image>();
            card.outline = rect.gameObject.AddComponent<Outline>();
            card.outline.effectDistance = new Vector2(3f, -3f);
            card.hint = EffectHintSource.Attach(rect.gameObject);

            // Координаты внутри карточки — по макету (верх-лево карточки = 0;0, пиксели макета).
            card.rarity = NewText("Rarity", rect, font, 17f, Color.white, TextAlignmentOptions.Center, new Vector2(M(100f), -M(204f - 178f)), new Vector2(M(295f), M(44f)));
            card.icon = NewImage("Icon", rect, null, new Vector2(M(177f), -M(86f)), new Vector2(M(140f), M(140f)));
            card.title = NewText("Title", rect, font, 25f, Color.white, TextAlignmentOptions.Center, new Vector2(M(25f), -M(232f)), new Vector2(M(445f), M(56f)));
            card.bonuses = NewText("Bonuses", rect, font, 22f, Color.white, TextAlignmentOptions.Center, new Vector2(M(25f), -M(290f)), new Vector2(M(445f), M(135f)));
            NewImage("CostCoin", rect, coin, new Vector2(M(147f), -M(444f)), new Vector2(M(48f), M(40f)));
            card.cost = NewText("Cost", rect, font, 26f, gold, TextAlignmentOptions.Left, new Vector2(M(210f), -M(436f)), new Vector2(M(250f), M(56f)));

            RectTransform button = NewRect("Buy", rect, new Vector2(0f, 1f), new Vector2(M(67f), -M(510f)), new Vector2(M(362f), M(72f)), new Vector2(0f, 1f));
            card.buyImage = button.gameObject.AddComponent<Image>();
            Sprite buySprite = LoadArt("Btn_Buy");
            card.buyImage.sprite = buySprite;
            card.buy = button.gameObject.AddComponent<Button>();
            card.buy.targetGraphic = card.buyImage;
            if (buySprite != null)
            {
                card.buyImage.color = Color.white;
                card.buy.colors = TintColors(Color.white);
            }
            else
            {
                card.buyImage.color = Color.white;
                ColorBlock colors = card.buy.colors;
                colors.normalColor = new Color(0.2f, 0.5f, 0.3f, 1f);
                colors.highlightedColor = new Color(0.28f, 0.64f, 0.4f, 1f);
                colors.pressedColor = new Color(0.15f, 0.38f, 0.22f, 1f);
                colors.selectedColor = colors.normalColor;
                colors.disabledColor = new Color(0.25f, 0.25f, 0.3f, 1f);
                card.buy.colors = colors;
            }

            card.buyLabel = NewText("Label", button, font, 21f, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(M(362f), M(72f)));
            return card;
        }

        private static ColorBlock TintColors(Color baseColor)
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = baseColor;
            colors.highlightedColor = Color.Lerp(baseColor, Color.white, 0.35f);
            colors.pressedColor = baseColor * 0.75f;
            colors.selectedColor = baseColor;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.55f, 1f);
            colors.colorMultiplier = 1f;
            return colors;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            RectTransform rect = NewRect(name, parent, new Vector2(0f, 1f), position, size, new Vector2(0f, 1f));
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = sprite != null ? Color.white : Color.clear;
            return image;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions alignment, Vector2 position, Vector2 dimensions)
        {
            RectTransform rect = NewRect(name, parent, new Vector2(0f, 1f), position, dimensions, new Vector2(0f, 1f));
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.raycastTarget = false;
            text.richText = true;
            return text;
        }
    }
}
