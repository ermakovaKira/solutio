using System.Collections.Generic;
using Solutio.Database;
using Solutio.Heroes;
using Solutio.UI.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>Каталог героев: портрет, имя, роль и характеристики, по 6 на странице.</summary>
    public sealed class HeroesScreen : MenuScreen
    {
        private const int PerPage = 6;
        private static readonly Layout L = new Layout(900f, 506f);

        private static readonly float[] ColX = { 130f, 458f };
        private static readonly float[] RowY = { 96f, 184f, 271f };
        private const float CellW = 314f;
        private const float CellH = 82f;

        private IReadOnlyList<HeroRecord> _heroes;
        private readonly List<GameObject> _cells = new List<GameObject>(PerPage);
        private TextMeshProUGUI _pageText;
        private Button _prev;
        private Button _next;
        private int _page;

        protected override void Build()
        {
            MenuUi.Background(Root, "Bg_Heroes");

            _prev = MenuUi.MakeButton(Root, "Prev", "Btn_Arrow", "<", 40f);
            L.Place((RectTransform)_prev.transform, 296f, 362f, 349f, 390f);
            _prev.onClick.AddListener(() => ChangePage(-1));

            _next = MenuUi.MakeButton(Root, "Next", "Btn_Arrow", ">", 40f);
            L.Place((RectTransform)_next.transform, 552f, 362f, 605f, 390f);
            _next.onClick.AddListener(() => ChangePage(1));

            _pageText = MenuUi.Text(Root, "Page", string.Empty, 34f, MenuUi.Light, TextAlignmentOptions.Center);
            L.Place(_pageText.rectTransform, 380f, 362f, 520f, 390f);

            AddBack(L, 24f, 432f, 166f, 470f);
        }

        protected override void OnBeforeShow()
        {
            if (_heroes == null && DatabaseManager.Instance != null)
            {
                _heroes = new HeroRepository(DatabaseManager.Instance).LoadAll();
            }

            _page = 0;
            Refresh();
        }

        private int PageCount => _heroes == null ? 1 : Mathf.Max(1, (_heroes.Count + PerPage - 1) / PerPage);

        private void ChangePage(int delta)
        {
            _page = Mathf.Clamp(_page + delta, 0, PageCount - 1);
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                Destroy(_cells[i]);
            }

            _cells.Clear();
            _pageText.text = $"{_page + 1} / {PageCount}";
            _prev.interactable = _page > 0;
            _next.interactable = _page < PageCount - 1;

            if (_heroes == null)
            {
                return;
            }

            for (int i = 0; i < PerPage; i++)
            {
                int index = _page * PerPage + i;
                if (index >= _heroes.Count)
                {
                    break;
                }

                BuildCell(_heroes[index], ColX[i % 2], RowY[i / 2]);
            }
        }

        private void BuildCell(HeroRecord hero, float x, float y)
        {
            RectTransform cell = L.Add(Root, "Hero" + hero.Id, x, y, x + CellW, y + CellH);
            _cells.Add(cell.gameObject);
            MenuUi.AddImage(cell, "Row_Hero", Color.white);
            EffectHintSource.Attach(cell.gameObject).SetEffect(hero.EffectTitle, hero.EffectDescription);

            RectTransform slot = MenuUi.NewRect(cell, "Portrait");
            MenuUi.Frac(slot, 0.02f, 0.07f, 0.225f, 0.93f);
            Sprite portrait = HeroPortraitLibrary.Get(hero.Id);
            if (portrait != null)
            {
                RawImage raw = slot.gameObject.AddComponent<RawImage>();
                raw.texture = portrait.texture;
                raw.uvRect = new Rect(0f, 1f / 3f, 1f, 2f / 3f);
                raw.raycastTarget = false;
            }

            TextMeshProUGUI name = MenuUi.Cell(cell, hero.Name, 0.26f, 0.98f, 38f, MenuUi.Light);
            MenuUi.Frac(name.rectTransform, 0.26f, 0.06f, 0.98f, 0.4f);

            TextMeshProUGUI role = MenuUi.Cell(cell, HeroRoleInfo.GetDisplayName(hero.Role), 0.26f, 0.98f, 30f, RoleColor(hero.Role));
            MenuUi.Frac(role.rectTransform, 0.26f, 0.4f, 0.98f, 0.64f);

            TextMeshProUGUI stats = MenuUi.Cell(
                cell,
                $"АТК {hero.BaseAttack}  ·  БРН {hero.BaseArmor}  ·  ЗДР {hero.BaseHp}",
                0.26f, 0.98f, 30f, MenuUi.Teal);
            MenuUi.Frac(stats.rectTransform, 0.26f, 0.64f, 0.98f, 0.92f);
        }

        private static Color RoleColor(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Tank: return new Color(0.5f, 0.75f, 1f, 1f);
                case HeroRole.Support: return MenuUi.Good;
                default: return new Color(1f, 0.6f, 0.45f, 1f);
            }
        }
    }
}
