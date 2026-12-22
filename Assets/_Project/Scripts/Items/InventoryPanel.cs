using System.Collections.Generic;
using DG.Tweening;
using Solutio.Battle;
using Solutio.Heroes;
using Solutio.Shop;
using Solutio.UI.Effects;
using Solutio.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Solutio.Items
{
    /// <summary>
    /// День 20. Левая боковая плашка «Экипировка героев» (макет): по строке на героя команды пользователя —
    /// портрет (заглушка), 4 ячейки предметов (заглушки с названием), кнопка «ПРОДАТЬ».
    /// Клик по занятой ячейке выделяет её, «ПРОДАТЬ» продаёт выделенную; клик по пустой — открывает магазин героя.
    /// Показ и скрытие: клавиша I и язычок (DOTween + CanvasGroup, без SetActive). Список листается колесом мыши.
    /// Добавляется SimulationRunner'ом автоматически.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryPanel : MonoBehaviour
    {
        // Размеры плашки те же, что у BattleEventPanel (чтобы плашки были одной высоты).
        private const float PanelWidth = 520f;
        private const float PanelHeight = 1536f * (PanelWidth / 1024f);
        private const float TopOffset = 50f;
        private const float LeftOffset = 12f;
        private const float TabOverlap = 6f;
        private const float TabWidth = 52f;
        private const float TabHeight = 183f;
        private const float SlideTime = 0.35f;
        private const float RefreshInterval = 0.15f;
        private const int HeroRows = 5;
        private const KeyCode ToggleKey = KeyCode.I;
        private const string ResourcesPath = "BattlePanel/";

        // Координаты в пикселях макета «Экипировка героев» (вырезка 814×1284).
        private const float ArtWidth = 814f;
        private const float ArtHeight = 1284f;
        private const float KX = PanelWidth / ArtWidth;
        private const float KY = PanelHeight / ArtHeight;
        private const float InteriorTop = 302f;
        private const float InteriorBottom = 1234f;
        private const float RowPitch = 176f;
        private const float PortraitX = 57f;
        private const float PortraitY = 25f;
        private const float PortraitW = 94f;
        private const float PortraitH = 141f;
        private const float SlotX = 210f;
        private const float SlotStep = 111f;
        private const float SlotY = 37f;
        private const float SlotW = 102f;
        private const float SlotH = 108f;
        private const float SellX = 654f;
        private const float SellY = 58f;
        private const float SellW = 140f;
        private const float SellH = 68f;
        private const float InfoY = 150f;

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Color TabEdge = new Color(0.42f, 0.24f, 0.66f, 1f);
        private static readonly Color TextMain = new Color(0.91f, 0.89f, 0.95f, 1f);
        private static readonly Color TextDim = new Color(0.6f, 0.5f, 0.78f, 1f);
        private static readonly Color SlotInner = new Color(0.05f, 0.03f, 0.1f, 0.55f);
        private static readonly Color Separator = new Color(0.45f, 0.3f, 0.65f, 0.35f);
        private static readonly Color EmptyBorder = new Color(0.4f, 0.26f, 0.62f, 0.75f);
        private static readonly Color SelectedBorder = new Color(1f, 0.95f, 0.7f, 1f);
        private static readonly Color PortraitFill = new Color(0.3f, 0.2f, 0.46f, 0.5f);
        private static readonly Color SellFallback = new Color(0.35f, 0.12f, 0.45f, 1f);
        private static readonly Color CommonColor = new Color(0.72f, 0.72f, 0.76f, 1f);
        private static readonly Color RareColor = new Color(0.35f, 0.62f, 1f, 1f);
        private static readonly Color EpicColor = new Color(0.72f, 0.4f, 0.95f, 1f);
        private static readonly Color LegendaryColor = new Color(1f, 0.8f, 0.25f, 1f);

        [SerializeField] private SimulationRunner runner;

        private sealed class SlotView
        {
            public Image Border;
            public Image Icon;
            public TMP_Text Name;
            public EffectHintSource Hint;
        }

        private sealed class RowView
        {
            public CanvasGroup Group;
            public Image Portrait;
            public TMP_Text HeroName;
            public TMP_Text Info;
            public CanvasGroup SellGroup;
            public Button SellButton;
            public SlotView[] Slots;
        }

        private readonly BattleUnit[] _units = new BattleUnit[HeroRows];
        private readonly int[] _signature = new int[HeroRows];
        private readonly int[] _selected = new int[HeroRows];
        private readonly RowView[] _rows = new RowView[HeroRows];
        private RectTransform _panel;
        private CanvasGroup _contentGroup;
        private Image _tab;
        private Sprite _tabExpanded;
        private Sprite _tabCollapsed;
        private TMP_Text _status;
        private PanelScrollView _scroll;
        private ItemTransactionManager _transactions;
        private ShopManager _shop;
        private bool _expanded;
        private float _nextRefresh;
        private Tweener _slide;
        private Tweener _fade;

        private void Awake()
        {
            if (runner == null)
            {
                runner = GetComponent<SimulationRunner>();
            }

            for (int i = 0; i < HeroRows; i++)
            {
                _selected[i] = -1;
            }

            Build();
            SetExpanded(false, false);
        }

        private void OnDestroy()
        {
            _slide?.Kill();
            _fade?.Kill();
            _scroll?.Dispose();
        }

        private void Update()
        {
            if (Input.GetKeyDown(ToggleKey))
            {
                SetExpanded(!_expanded, true);
            }

            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshInterval;
                Refresh();
            }
        }

        // ---------- обновление данных ----------

        private void Refresh()
        {
            if (_transactions == null)
            {
                _transactions = GetComponent<ItemTransactionManager>();
            }

            SimulationEngine engine = runner != null ? runner.Engine : null;
            if (engine == null || _transactions == null)
            {
                return;
            }

            int count = 0;
            IReadOnlyList<BattleUnit> all = engine.Registry.All;
            for (int i = 0; i < all.Count && count < HeroRows; i++)
            {
                BattleUnit unit = all[i];
                if (unit.Kind == BattleUnitKind.Hero && unit.Side == BattleSide.User)
                {
                    _units[count++] = unit;
                }
            }

            for (int r = 0; r < HeroRows; r++)
            {
                RowView row = _rows[r];
                if (r >= count)
                {
                    _units[r] = null;
                    row.Group.alpha = 0f;
                    row.Group.blocksRaycasts = false;
                    continue;
                }

                BattleUnit unit = _units[r];
                row.Group.alpha = 1f;
                row.Group.blocksRaycasts = true;
                HeroInventory inventory = _transactions.GetInventory(unit);

                int signature = unit.Attack;
                signature = signature * 397 ^ unit.Armor;
                signature = signature * 397 ^ unit.MaxHp;
                signature = signature * 397 ^ (unit.IsAlive ? 1 : 0);
                signature = signature * 397 ^ (engine.IsFinished ? 2 : 0);
                signature = signature * 397 ^ _selected[r];
                for (int s = 0; s < HeroInventory.SlotCount; s++)
                {
                    ItemRecord item = inventory != null ? inventory.Get(s) : null;
                    signature = signature * 397 ^ (item != null ? item.Id : 0);
                }

                if (signature == _signature[r])
                {
                    continue;
                }

                _signature[r] = signature;
                RenderRow(r, unit, inventory, engine.IsFinished);
            }
        }

        private void RenderRow(int r, BattleUnit unit, HeroInventory inventory, bool finished)
        {
            RowView row = _rows[r];
            row.HeroName.SetText(unit.IsAlive ? unit.Name : unit.Name + " (пал)");

            Sprite heroPortrait = HeroPortraitLibrary.Get(unit.HeroId);
            row.Portrait.sprite = heroPortrait;
            row.Portrait.color = heroPortrait != null ? Color.white : PortraitFill;

            if (_selected[r] >= 0 && (inventory == null || inventory.Get(_selected[r]) == null))
            {
                _selected[r] = -1;
            }

            for (int s = 0; s < HeroInventory.SlotCount; s++)
            {
                SlotView slot = row.Slots[s];
                ItemRecord item = inventory != null ? inventory.Get(s) : null;
                bool selected = _selected[r] == s;
                if (item == null)
                {
                    slot.Hint.Clear();
                    slot.Border.color = EmptyBorder;
                    slot.Name.SetText("+");
                    slot.Name.fontSize = 28f;
                    slot.Name.color = TextDim;
                    slot.Icon.sprite = null;
                    slot.Icon.enabled = false;
                    continue;
                }

                slot.Hint.SetEffect(item.EffectTitle, item.EffectDescription);
                slot.Border.color = selected ? SelectedBorder : GetRarityColor(item.Rarity);
                Sprite itemIcon = ItemIconLibrary.Get(item.Id);
                slot.Icon.sprite = itemIcon;
                slot.Icon.enabled = itemIcon != null;
                slot.Name.SetText(itemIcon != null ? string.Empty : item.Name);
                slot.Name.fontSize = 11f;
                slot.Name.color = TextMain;
            }

            ItemRecord chosen = _selected[r] >= 0 && inventory != null ? inventory.Get(_selected[r]) : null;
            if (chosen != null)
            {
                row.Info.SetText($"{chosen.Name}: АТК +{chosen.BonusAttack} БРН +{chosen.BonusArmor} ЗДР +{chosen.BonusHp}  ·  продажа +{HeroInventory.GetSellPrice(chosen)}");
                row.Info.color = TextMain;
            }
            else
            {
                row.Info.SetText($"АТК {unit.Attack}  БРН {unit.Armor}  ЗДР {unit.CurrentHp}/{unit.MaxHp}");
                row.Info.color = TextDim;
            }

            bool canSell = chosen != null && unit.IsAlive && !finished;
            row.SellButton.interactable = canSell;
            row.SellGroup.alpha = canSell ? 1f : 0.45f;
        }

        // ---------- действия по кнопкам ----------

        private void OnSlotClick(int row, int slot)
        {
            BattleUnit unit = _units[row];
            if (unit == null || _transactions == null)
            {
                return;
            }

            HeroInventory inventory = _transactions.GetInventory(unit);
            if (inventory != null && inventory.Get(slot) != null)
            {
                if (_shop == null)
                {
                    _shop = GetComponent<ShopManager>();
                }

                if (_shop != null && _shop.TryConfirmReplace(unit, slot))
                {
                    _selected[row] = -1;
                    _signature[row] = int.MinValue;
                    return;
                }

                _selected[row] = _selected[row] == slot ? -1 : slot;
                _signature[row] = int.MinValue;
                return;
            }

            if (!unit.IsAlive)
            {
                _status.SetText("Герой пал — покупка недоступна");
                return;
            }

            if (_shop == null)
            {
                _shop = GetComponent<ShopManager>();
            }

            if (_shop != null)
            {
                _shop.OpenFor(unit);
            }
        }

        private void OnSell(int row)
        {
            BattleUnit unit = _units[row];
            int slot = _selected[row];
            if (unit == null || _transactions == null || slot < 0 || MatchPauseMenu.IsOpen)
            {
                return;
            }

            ItemTxResult result = _transactions.TrySell(unit, slot, out ItemRecord sold, out int refund);
            if (result == ItemTxResult.Success)
            {
                Solutio.Audio.SfxPlayer.Play(Solutio.Audio.AudioPaths.SfxCoinDrop);
            }

            _status.SetText(result == ItemTxResult.Success ? $"Продано: {sold.Name} (+{refund} зол.)" : "Продать не удалось");
            _selected[row] = -1;
            _signature[row] = int.MinValue;
        }

        /// <summary>Раскрывает плашку (например, при выборе предмета для замены).</summary>
        public void Expand()
        {
            if (!_expanded)
            {
                SetExpanded(true, true);
            }
        }

        private void SetExpanded(bool expanded, bool animate)
        {
            _expanded = expanded;
            _slide?.Kill();
            _fade?.Kill();

            float target = expanded ? LeftOffset : -(PanelWidth - TabOverlap);
            if (animate)
            {
                _slide = _panel.DOAnchorPosX(target, SlideTime).SetEase(Ease.OutCubic).SetUpdate(true).SetRecyclable(false);
                _fade = _contentGroup.DOFade(expanded ? 1f : 0f, SlideTime).SetUpdate(true).SetRecyclable(false);
            }
            else
            {
                _panel.anchoredPosition = new Vector2(target, _panel.anchoredPosition.y);
                _contentGroup.alpha = expanded ? 1f : 0f;
            }

            _contentGroup.interactable = expanded;
            _contentGroup.blocksRaycasts = expanded;
            if (_tab != null)
            {
                _tab.sprite = expanded ? _tabExpanded : _tabCollapsed;
            }
        }

        // ---------- сборка интерфейса ----------

        private void Build()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            Sprite background = LoadSprite("Panel_Inventory");
            Sprite sellSprite = LoadSprite("Button_Sell");
            _tabExpanded = LoadSprite("Tab_Inventory_Expanded");
            _tabCollapsed = LoadSprite("Tab_Inventory_Collapsed");

            GameObject canvasObject = new GameObject("InventoryCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 59;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

            _panel = NewRect("Panel", canvasObject.transform, TopLeft, TopLeft, new Vector2(LeftOffset, -TopOffset), new Vector2(PanelWidth, PanelHeight));
            Image bg = _panel.gameObject.AddComponent<Image>();
            bg.sprite = background;
            bg.color = background != null ? Color.white : new Color(0.07f, 0.04f, 0.12f, 0.95f);

            RectTransform content = NewRect("Content", _panel, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            _contentGroup = content.gameObject.AddComponent<CanvasGroup>();

            _scroll = PanelScrollView.Create(content, _panel, InteriorTop * KY, (ArtHeight - InteriorBottom) * KY, (HeroRows * RowPitch + 10f) * KY);
            Transform list = _scroll.Content;
            for (int r = 0; r < HeroRows; r++)
            {
                _rows[r] = BuildRow(r, list, font, sellSprite);
            }

            _status = NewText("Status", _scroll.Viewport, font, 14f, TextDim, TextAlignmentOptions.Center, new Vector2(0f, 0f), new Vector2(PanelWidth, 24f));
            ((RectTransform)_status.transform).anchorMin = new Vector2(0f, 0f);
            ((RectTransform)_status.transform).anchorMax = new Vector2(1f, 0f);
            ((RectTransform)_status.transform).pivot = new Vector2(0.5f, 0f);
            ((RectTransform)_status.transform).anchoredPosition = Vector2.zero;
            ((RectTransform)_status.transform).sizeDelta = new Vector2(0f, 24f);
            _status.SetText(string.Empty);

            RectTransform tab = NewRect("ToggleTab", _panel, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-TabOverlap, 0f), new Vector2(TabWidth, TabHeight));
            _tab = tab.gameObject.AddComponent<Image>();
            _tab.sprite = _tabCollapsed;
            _tab.color = _tabCollapsed != null ? Color.white : TabEdge;
            Button tabButton = tab.gameObject.AddComponent<Button>();
            tabButton.targetGraphic = _tab;
            tabButton.onClick.AddListener(() => SetExpanded(!_expanded, true));
        }

        private RowView BuildRow(int r, Transform list, TMP_FontAsset font, Sprite sellSprite)
        {
            float top = r * RowPitch;
            RowView row = new RowView();
            RectTransform rowRect = NewRect($"Hero{r}", list, TopLeft, TopLeft, D(0f, top), S(ArtWidth, RowPitch));
            row.Group = rowRect.gameObject.AddComponent<CanvasGroup>();

            Image portrait = NewImage($"Portrait{r}", rowRect, null, D(PortraitX, PortraitY), S(PortraitW, PortraitH));
            portrait.color = PortraitFill;
            row.Portrait = portrait;
            row.HeroName = NewText($"Name{r}", rowRect, font, 13f, TextMain, TextAlignmentOptions.Center, D(PortraitX, PortraitY + PortraitH - 40f), S(PortraitW, 40f));
            row.HeroName.textWrappingMode = TextWrappingModes.Normal;
            row.HeroName.overflowMode = TextOverflowModes.Ellipsis;

            row.Slots = new SlotView[HeroInventory.SlotCount];
            for (int s = 0; s < HeroInventory.SlotCount; s++)
            {
                row.Slots[s] = BuildSlot(r, s, rowRect, font);
            }

            if (r < HeroRows - 1)
            {
                Image line = NewImage($"Line{r}", rowRect, null, D(PortraitX, RowPitch - 4f), S(SellX + SellW - PortraitX, 2f));
                line.color = Separator;
            }

            row.Info = NewText($"Info{r}", rowRect, font, 12f, TextDim, TextAlignmentOptions.Left, D(SlotX, InfoY), S(SellX - SlotX + SellW, 24f));

            RectTransform sell = NewRect($"Sell{r}", rowRect, TopLeft, TopLeft, D(SellX, SellY), S(SellW, SellH));
            Image sellImage = sell.gameObject.AddComponent<Image>();
            sellImage.sprite = sellSprite;
            sellImage.color = sellSprite != null ? Color.white : SellFallback;
            row.SellButton = sell.gameObject.AddComponent<Button>();
            row.SellButton.targetGraphic = sellImage;
            int captured = r;
            row.SellButton.onClick.AddListener(() => OnSell(captured));
            row.SellGroup = sell.gameObject.AddComponent<CanvasGroup>();
            if (sellSprite == null)
            {
                NewText($"SellLabel{r}", sell, font, 14f, TextMain, TextAlignmentOptions.Center, Vector2.zero, S(SellW, SellH)).SetText("ПРОДАТЬ");
            }

            return row;
        }

        private SlotView BuildSlot(int row, int slotIndex, RectTransform parent, TMP_FontAsset font)
        {
            float x = SlotX + slotIndex * SlotStep;
            RectTransform borderRect = NewRect($"Slot{row}_{slotIndex}", parent, TopLeft, TopLeft, D(x, SlotY), S(SlotW, SlotH));
            SlotView view = new SlotView();
            view.Border = borderRect.gameObject.AddComponent<Image>();
            view.Border.color = EmptyBorder;
            view.Hint = EffectHintSource.Attach(borderRect.gameObject);
            Button button = borderRect.gameObject.AddComponent<Button>();
            button.targetGraphic = view.Border;
            int capturedRow = row;
            int capturedSlot = slotIndex;
            button.onClick.AddListener(() => OnSlotClick(capturedRow, capturedSlot));

            RectTransform inner = NewRect("Inner", borderRect, TopLeft, TopLeft, new Vector2(2f, -2f), S(SlotW, SlotH) - new Vector2(4f, 4f));
            Image innerImage = inner.gameObject.AddComponent<Image>();
            innerImage.color = SlotInner;
            innerImage.raycastTarget = false;

            Vector2 innerSize = S(SlotW, SlotH) - new Vector2(4f, 4f);
            Image iconImage = NewImage("Icon", inner, null, new Vector2(innerSize.x * 0.06f, -innerSize.y * 0.06f), innerSize * 0.88f);
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.enabled = false;
            view.Icon = iconImage;

            view.Name = NewText("Name", inner, font, 11f, TextMain, TextAlignmentOptions.Center, Vector2.zero, S(SlotW, SlotH) - new Vector2(4f, 4f));
            view.Name.textWrappingMode = TextWrappingModes.Normal;
            view.Name.overflowMode = TextOverflowModes.Ellipsis;
            return view;
        }

        private static Color GetRarityColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Rare: return RareColor;
                case ItemRarity.Epic: return EpicColor;
                case ItemRarity.Legendary: return LegendaryColor;
                default: return CommonColor;
            }
        }

        private static Sprite LoadSprite(string spriteName)
        {
            Texture2D texture = Resources.Load<Texture2D>(ResourcesPath + spriteName);
            if (texture == null)
            {
                Debug.LogWarning($"[InventoryPanel] Нет картинки Resources/{ResourcesPath}{spriteName}.png — элемент будет без рисунка.");
                return null;
            }

            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Vector2 D(float x, float y)
        {
            return new Vector2(x * KX, -y * KY);
        }

        private static Vector2 S(float w, float h)
        {
            return new Vector2(w * KX, h * KY);
        }

        private static RectTransform NewRect(string objectName, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image NewImage(string objectName, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            RectTransform rect = NewRect(objectName, parent, TopLeft, TopLeft, position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string objectName, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align, Vector2 position, Vector2 extent)
        {
            RectTransform rect = NewRect(objectName, parent, TopLeft, TopLeft, position, extent);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }
    }
}
