using System.Collections.Generic;
using Solutio.Battle;
using Solutio.Database;
using Solutio.Items;
using Solutio.UI.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>Список всех предметов: иконка, название, характеристики, редкость, тип и цена.</summary>
    public sealed class ItemsScreen : MenuScreen
    {
        private static readonly Layout L = new Layout(900f, 507f);

        private RectTransform _content;
        private ScrollRect _scroll;
        private IReadOnlyList<ItemRecord> _items;

        protected override void Build()
        {
            MenuUi.Background(Root, "Bg_Items");

            RectTransform view = MenuUi.MakeScroll(Root, "Scroll", out _scroll);
            L.Place((RectTransform)view.parent, 133f, 96f, 772f, 392f);
            _content = view;

            AddBack(L, 24f, 436f, 166f, 470f);
        }

        protected override void OnBeforeShow()
        {
            if (_items == null && DatabaseManager.Instance != null)
            {
                _items = new ItemRepository(DatabaseManager.Instance).LoadAll();
            }

            MenuUi.Clear(_content);
            if (_items == null)
            {
                return;
            }

            float rowPx = L.PxY(75f);
            for (int i = 0; i < _items.Count; i++)
            {
                BuildRow(i, _items[i], rowPx);
            }

            MenuUi.SetContentHeight(_content, _scroll, rowPx * _items.Count);
        }

        private void BuildRow(int index, ItemRecord item, float rowPx)
        {
            RectTransform row = MenuUi.MakeRow(_content, index, rowPx);

            RectTransform frame = MenuUi.NewRect(row, "Frame");
            MenuUi.Frac(frame, 0f, 0.03f, 1f, 0.97f);
            MenuUi.AddImage(frame, "Row_Item", Color.white);
            EffectHintSource.Attach(row.gameObject).SetEffect(item.EffectTitle, item.EffectDescription);

            RectTransform icon = MenuUi.NewRect(row, "Icon");
            MenuUi.Frac(icon, 0.017f, 0.14f, 0.1f, 0.86f);
            Image iconImage = MenuUi.AddImage(icon, null, Color.white);
            iconImage.sprite = Solutio.Items.ItemIconLibrary.Get(item.Id);
            iconImage.preserveAspect = true;
            iconImage.enabled = iconImage.sprite != null;

            Color rarity = RarityColor(item.Rarity);
            TextMeshProUGUI name = MenuUi.Cell(row, item.Name, 0.12f, 0.6f, 36f, rarity);
            MenuUi.Frac(name.rectTransform, 0.12f, 0.1f, 0.6f, 0.52f);

            TextMeshProUGUI bonus = MenuUi.Cell(row, FormatBonuses(item), 0.12f, 0.6f, 30f, MenuUi.Light);
            MenuUi.Frac(bonus.rectTransform, 0.12f, 0.52f, 0.6f, 0.9f);

            TextMeshProUGUI kind = MenuUi.Cell(
                row,
                ItemCatalogInfo.GetRarityDisplayName(item.Rarity) + "\n" + ItemCatalogInfo.GetTypeDisplayName(item.Type),
                0.62f, 0.84f, 28f, rarity, TextAlignmentOptions.Center);
            kind.textWrappingMode = TextWrappingModes.Normal;

            string cost = item.Cost > 0 ? item.Cost + " з." : "бесплатно";
            MenuUi.Cell(row, cost, 0.84f, 0.98f, 32f, MenuUi.Gold, TextAlignmentOptions.MidlineRight);
        }

        private static string FormatBonuses(ItemRecord item)
        {
            List<string> parts = new List<string>(3);
            if (item.BonusAttack != 0)
            {
                parts.Add($"+{item.BonusAttack} АТК");
            }

            if (item.BonusArmor != 0)
            {
                parts.Add($"+{item.BonusArmor} БРН");
            }

            if (item.BonusHp != 0)
            {
                parts.Add($"+{item.BonusHp} ЗДР");
            }

            return parts.Count > 0 ? string.Join("  ·  ", parts) : "без бонусов";
        }

        private static Color RarityColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Rare: return new Color(0.45f, 0.7f, 1f, 1f);
                case ItemRarity.Epic: return new Color(0.78f, 0.55f, 1f, 1f);
                case ItemRarity.Legendary: return MenuUi.Gold;
                default: return MenuUi.Light;
            }
        }
    }
}
