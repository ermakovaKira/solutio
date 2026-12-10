using System.Collections.Generic;
using Solutio.Database;
using Solutio.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>История покупок выбранного матча (таблица match_purchases).</summary>
    public sealed class PurchaseHistoryScreen : MenuScreen
    {
        private static readonly Layout L = new Layout(1000f, 625f);

        private RectTransform _content;
        private ScrollRect _scroll;
        private TextMeshProUGUI _empty;
        private readonly List<MatchPurchaseLog.Entry> _entries = new List<MatchPurchaseLog.Entry>(64);

        public int MatchId { get; set; }

        protected override void Build()
        {
            MenuUi.Background(Root, "Bg_History");

            RectTransform header = L.Add(Root, "Header", 96f, 172f, 904f, 200f);
            MenuUi.Cell(header, "Время", 0f, 0.12f, 32f, MenuUi.Light);
            MenuUi.Cell(header, "Герой", 0.12f, 0.42f, 32f, MenuUi.Light);
            MenuUi.Cell(header, "Действие", 0.42f, 0.6f, 32f, MenuUi.Light);
            MenuUi.Cell(header, "Предмет", 0.6f, 0.86f, 32f, MenuUi.Light);
            MenuUi.Cell(header, "Золото", 0.86f, 1f, 32f, MenuUi.Light, TextAlignmentOptions.MidlineRight);

            RectTransform line = L.Add(Root, "HeaderLine", 96f, 203f, 904f, 205f);
            MenuUi.AddImage(line, null, MenuUi.Line);

            MenuUi.MakeScroll(Root, "Scroll", out _scroll);
            RectTransform view = (RectTransform)_scroll.transform;
            L.Place(view, 96f, 208f, 904f, 420f);
            _content = _scroll.content;

            _empty = MenuUi.Text(Root, "Empty", string.Empty, 36f, MenuUi.Dim, TextAlignmentOptions.Center);
            L.Place(_empty.rectTransform, 96f, 270f, 904f, 330f);

            AddBack(L, 742f, 486f, 968f, 532f, "ЗАКРЫТЬ");
        }

        protected override void OnBeforeShow()
        {
            MenuUi.Clear(_content);
            MatchPurchaseLog.TryLoad(DatabaseManager.Instance, MatchId, _entries);
            _empty.text = _entries.Count == 0 ? "Покупок в этом матче не было" : string.Empty;

            float rowPx = L.PxY(40f);
            for (int i = 0; i < _entries.Count; i++)
            {
                MatchPurchaseLog.Entry e = _entries[i];
                RectTransform row = MenuUi.MakeRow(_content, i, rowPx);
                int seconds = Mathf.Max(0, (int)e.Time);
                MenuUi.Cell(row, $"{seconds / 60:00}:{seconds % 60:00}", 0f, 0.12f, 30f, MenuUi.Dim);
                MenuUi.Cell(row, e.Hero, 0.12f, 0.42f, 30f, MenuUi.Light);
                MenuUi.Cell(row, ActionName(e.Action), 0.42f, 0.6f, 30f, MenuUi.Light);
                MenuUi.Cell(row, e.Item, 0.6f, 0.86f, 30f, MenuUi.Light);
                MenuUi.Cell(
                    row,
                    (e.GoldDelta > 0 ? "+" : string.Empty) + e.GoldDelta,
                    0.86f, 1f, 30f, e.GoldDelta >= 0 ? MenuUi.Good : MenuUi.Gold, TextAlignmentOptions.MidlineRight);
                MenuUi.AddDivider(row);
            }

            MenuUi.SetContentHeight(_content, _scroll, rowPx * _entries.Count);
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
    }
}
