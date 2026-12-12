using System;
using System.Collections.Generic;
using Solutio.Auth;
using Solutio.Database;
using Solutio.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>
    /// «Эффективность»: вкладки «Мои матчи» (статус и очки, клик открывает историю покупок)
    /// и «Таблица игроков» (матчи, победы, среднее очков).
    /// </summary>
    public sealed class EfficiencyScreen : MenuScreen
    {
        private static readonly Layout L = new Layout(900f, 563f);

        private Button _tabMine;
        private Button _tabPlayers;
        private RectTransform _headerRoot;
        private RectTransform _content;
        private ScrollRect _scroll;
        private TextMeshProUGUI _empty;
        private bool _showPlayers;
        private bool _showRecords;
        private Button _modeButton;
        private TextMeshProUGUI _modeLabel;

        private readonly List<MatchRow> _matches = new List<MatchRow>(64);
        private readonly List<PlayerRow> _players = new List<PlayerRow>(64);
        private readonly List<RecordRow> _records = new List<RecordRow>(64);

        /// <summary>Выбран матч в списке: открыть историю покупок.</summary>
        public event Action<int> OnMatchSelected;

        protected override void Build()
        {
            MenuUi.Background(Root, "Bg_Efficiency");

            _tabMine = MenuUi.MakeButton(Root, "TabMine", "Btn_Tab_Active", "Мои матчи", 34f);
            L.Place((RectTransform)_tabMine.transform, 194f, 63f, 436f, 98f);
            _tabMine.onClick.AddListener(() => SelectTab(false));

            _tabPlayers = MenuUi.MakeButton(Root, "TabPlayers", "Btn_Tab", "Таблица игроков", 34f);
            L.Place((RectTransform)_tabPlayers.transform, 470f, 63f, 709f, 98f);
            _tabPlayers.onClick.AddListener(() => SelectTab(true));

            _modeButton = MenuUi.MakeButton(Root, "ModeToggle", "Btn_Tab", "Рекорды", 28f);
            L.Place((RectTransform)_modeButton.transform, 724f, 63f, 880f, 98f);
            _modeLabel = _modeButton.GetComponentInChildren<TextMeshProUGUI>();
            _modeButton.onClick.AddListener(() =>
            {
                _showRecords = !_showRecords;
                SelectTab(true);
            });

            _headerRoot = L.Add(Root, "Header", 96f, 142f, 806f, 168f);

            RectTransform line = L.Add(Root, "HeaderLine", 96f, 168f, 806f, 170f);
            MenuUi.AddImage(line, null, MenuUi.Line);

            MenuUi.MakeScroll(Root, "Scroll", out _scroll);
            RectTransform view = (RectTransform)_scroll.transform;
            L.Place(view, 96f, 172f, 806f, 424f);
            _content = _scroll.content;

            _empty = MenuUi.Text(Root, "Empty", string.Empty, 36f, MenuUi.Dim, TextAlignmentOptions.Center);
            L.Place(_empty.rectTransform, 96f, 240f, 806f, 300f);

            AddBack(L, 26f, 494f, 186f, 532f);
        }

        protected override void OnBeforeShow()
        {
            SelectTab(false);
        }

        private void SelectTab(bool players)
        {
            _showPlayers = players;
            if (!players)
            {
                _showRecords = false;
            }

            _modeButton.gameObject.SetActive(players);
            if (_modeLabel != null)
            {
                _modeLabel.text = _showRecords ? "Среднее" : "Рекорды";
            }

            SetTabSprite(_tabMine, players ? "Btn_Tab" : "Btn_Tab_Active");
            SetTabSprite(_tabPlayers, players ? "Btn_Tab_Active" : "Btn_Tab");

            MenuUi.Clear(_headerRoot);
            MenuUi.Clear(_content);
            float rowPx = L.PxY(40f);

            if (players && _showRecords)
            {
                BuildRecords(rowPx);
            }
            else if (players)
            {
                BuildPlayers(rowPx);
            }
            else
            {
                BuildMatches(rowPx);
            }
        }

        private static void SetTabSprite(Button button, string sprite)
        {
            Image image = button.GetComponent<Image>();
            image.sprite = MenuUi.GetSprite(sprite);
        }

        private void BuildMatches(float rowPx)
        {
            Header("Дата", 0.0f, 0.25f, TextAlignmentOptions.MidlineLeft);
            Header("Карта", 0.25f, 0.5f, TextAlignmentOptions.MidlineLeft);
            Header("Сложность", 0.5f, 0.7f, TextAlignmentOptions.MidlineLeft);
            Header("Статус", 0.7f, 0.86f, TextAlignmentOptions.MidlineLeft);
            Header("Очки", 0.86f, 1f, TextAlignmentOptions.MidlineRight);

            MatchStatsRepository.LoadUserMatches(DatabaseManager.Instance, AuthController.CurrentUserId, _matches);
            _empty.text = _matches.Count == 0 ? "Матчей пока нет" : string.Empty;

            for (int i = 0; i < _matches.Count; i++)
            {
                MatchRow m = _matches[i];
                RectTransform row = MenuUi.MakeRow(_content, i, rowPx);
                MenuUi.Cell(row, m.Date, 0f, 0.25f, 30f, MenuUi.Light);
                MenuUi.Cell(row, m.Map, 0.25f, 0.5f, 30f, MenuUi.Light);
                MenuUi.Cell(row, m.Difficulty, 0.5f, 0.7f, 30f, MenuUi.Light);
                MenuUi.Cell(row, m.IsWin ? "Победа" : "Поражение", 0.7f, 0.86f, 30f, m.IsWin ? MenuUi.Good : MenuUi.Bad);
                MenuUi.Cell(row, m.Points.ToString(), 0.86f, 1f, 30f, MenuUi.Gold, TextAlignmentOptions.MidlineRight);
                MenuUi.AddDivider(row);

                int matchId = m.Id;
                MenuUi.MakeRowButton(row).onClick.AddListener(() => OnMatchSelected?.Invoke(matchId));
            }

            MenuUi.SetContentHeight(_content, _scroll, rowPx * _matches.Count);
        }

        private void BuildPlayers(float rowPx)
        {
            Header("#", 0f, 0.06f, TextAlignmentOptions.MidlineLeft);
            Header("Игрок", 0.06f, 0.5f, TextAlignmentOptions.MidlineLeft);
            Header("Матчей", 0.5f, 0.66f, TextAlignmentOptions.MidlineRight);
            Header("Побед", 0.66f, 0.8f, TextAlignmentOptions.MidlineRight);
            Header("Среднее очков", 0.8f, 1f, TextAlignmentOptions.MidlineRight);

            MatchStatsRepository.LoadLeaderboard(DatabaseManager.Instance, _players);
            _empty.text = _players.Count == 0 ? "Игроков пока нет" : string.Empty;

            for (int i = 0; i < _players.Count; i++)
            {
                PlayerRow p = _players[i];
                Color color = p.UserId == AuthController.CurrentUserId ? MenuUi.Teal : MenuUi.Light;
                RectTransform row = MenuUi.MakeRow(_content, i, rowPx);
                MenuUi.Cell(row, (i + 1).ToString(), 0f, 0.06f, 30f, MenuUi.Dim);
                MenuUi.Cell(row, p.Login, 0.06f, 0.5f, 30f, color);
                MenuUi.Cell(row, p.Matches.ToString(), 0.5f, 0.66f, 30f, color, TextAlignmentOptions.MidlineRight);
                MenuUi.Cell(row, p.Wins.ToString(), 0.66f, 0.8f, 30f, color, TextAlignmentOptions.MidlineRight);
                MenuUi.Cell(row, p.AveragePoints.ToString(), 0.8f, 1f, 30f, MenuUi.Gold, TextAlignmentOptions.MidlineRight);
                MenuUi.AddDivider(row);
            }

            MenuUi.SetContentHeight(_content, _scroll, rowPx * _players.Count);
        }

        private void BuildRecords(float rowPx)
        {
            Header("#", 0f, 0.06f, TextAlignmentOptions.MidlineLeft);
            Header("Игрок", 0.06f, 0.36f, TextAlignmentOptions.MidlineLeft);
            Header("Карта", 0.36f, 0.62f, TextAlignmentOptions.MidlineLeft);
            Header("Сложность", 0.62f, 0.8f, TextAlignmentOptions.MidlineLeft);
            Header("Рекорд", 0.8f, 1f, TextAlignmentOptions.MidlineRight);

            MatchStatsRepository.LoadRecords(DatabaseManager.Instance, _records);
            _empty.text = _records.Count == 0 ? "Рекордов пока нет" : string.Empty;

            for (int i = 0; i < _records.Count; i++)
            {
                RecordRow r = _records[i];
                Color color = r.UserId == AuthController.CurrentUserId ? MenuUi.Teal : MenuUi.Light;
                RectTransform row = MenuUi.MakeRow(_content, i, rowPx);
                MenuUi.Cell(row, (i + 1).ToString(), 0f, 0.06f, 30f, MenuUi.Dim);
                MenuUi.Cell(row, r.Login, 0.06f, 0.36f, 30f, color);
                MenuUi.Cell(row, r.Map, 0.36f, 0.62f, 30f, color);
                MenuUi.Cell(row, r.Difficulty, 0.62f, 0.8f, 30f, color);
                MenuUi.Cell(row, r.Points.ToString(), 0.8f, 1f, 30f, MenuUi.Gold, TextAlignmentOptions.MidlineRight);
                MenuUi.AddDivider(row);
            }

            MenuUi.SetContentHeight(_content, _scroll, rowPx * _records.Count);
        }

        private void Header(string text, float x0, float x1, TextAlignmentOptions align)
        {
            MenuUi.Cell(_headerRoot, text, x0, x1, 32f, MenuUi.Light, align);
        }
    }
}
