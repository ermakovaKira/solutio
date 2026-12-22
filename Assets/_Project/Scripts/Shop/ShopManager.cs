using System.Collections.Generic;
using Solutio.Battle;
using Solutio.Database;
using Solutio.Items;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Solutio.Shop
{
    /// <summary>
    /// День 19. Контроллер магазина боя: ЛКМ по живому герою стороны «Пользователь» открывает окно,
    /// покупка списывает золото (GoldLedger.TrySpend) и применяет бонусы к герою (BattleUnit.ApplyBonus).
    /// Убийство, совершённое героем, сбрасывает его предложение и таймер (ShopGenerator.NotifyKill).
    /// Добавляется SimulationRunner'ом автоматически. Окно — InGameShopUI.prefab из Resources.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopManager : MonoBehaviour
    {
        private const string LogTag = "<color=#B58CE0>[Shop]</color>";
        private const float PickRadiusMin = 0.4f;
        private const float PickCenterLift = 0.25f;

        [SerializeField] private SimulationRunner runner;

        private readonly List<ItemRecord> _pool = new List<ItemRecord>(32);
        private ShopGenerator _generator;
        private GoldManager _gold;
        private ItemTransactionManager _transactions;
        private SimulationEngine _engine;
        private InGameShopUI _ui;
        private BattleUnit _current;
        private Camera _camera;
        private int _pendingOffer = -1;

        private void Awake()
        {
            if (runner == null)
            {
                runner = GetComponent<SimulationRunner>();
            }

            _gold = GetComponent<GoldManager>();
        }

        private void OnEnable()
        {
            if (runner == null)
            {
                Debug.LogError($"{LogTag} Не найден SimulationRunner.", this);
                return;
            }

            runner.OnEngineCreated += Attach;
            if (runner.Engine != null)
            {
                Attach(runner.Engine);
            }
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.OnEngineCreated -= Attach;
            }

            Detach();
        }

        private void Attach(SimulationEngine engine)
        {
            Detach();
            _engine = engine;
            _engine.OnUnitDied += HandleUnitDied;
            _generator?.Reset();
            CloseShop();
        }

        private void Detach()
        {
            if (_engine != null)
            {
                _engine.OnUnitDied -= HandleUnitDied;
                _engine = null;
            }
        }

        private void Update()
        {
            if (_engine == null)
            {
                return;
            }

            if (_ui != null && _ui.IsOpen)
            {
                if (_current == null || !_current.IsAlive || _engine.IsFinished)
                {
                    CloseShop();
                    return;
                }

                Refresh();
            }

            if (Input.GetMouseButtonDown(0))
            {
                TryOpenByClick();
            }
        }

        private void HandleUnitDied(BattleUnit victim, BattleUnit killer)
        {
            if (_generator == null || killer == null || killer.Kind != BattleUnitKind.Hero || killer.Side == victim.Side)
            {
                return;
            }

            _generator.NotifyKill(killer.Id, _engine.ElapsedTime);
            if (_ui != null && _ui.IsOpen && _current == killer)
            {
                _ui.SetStatus("Убийство! Предложение обновлено.");
                Refresh();
            }
        }

        /// <summary>День 20. Открывает магазин для героя (пустая ячейка плашки «Инвентарь»). Только живой герой пользователя.</summary>
        public void OpenFor(BattleUnit unit)
        {
            if (unit == null || _engine == null || _engine.IsFinished || !unit.IsAlive || unit.Side != BattleSide.User || MatchPauseMenu.IsOpen)
            {
                return;
            }

            OpenShop(unit);
        }

        private void TryOpenByClick()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null)
                {
                    return;
                }
            }

            Vector3 world = _camera.ScreenToWorldPoint(Input.mousePosition);
            Vector2 point = new Vector2(world.x, world.y);
            BattleUnit best = null;
            float bestDistance = float.MaxValue;
            IReadOnlyList<BattleUnit> all = _engine.Registry.All;
            for (int i = 0; i < all.Count; i++)
            {
                BattleUnit unit = all[i];
                if (unit.Kind != BattleUnitKind.Hero || unit.Side != BattleSide.User || !unit.IsAlive)
                {
                    continue;
                }

                Vector2 center = unit.Position + new Vector2(0f, PickCenterLift);
                float distance = Vector2.Distance(point, center);
                float radius = Mathf.Max(PickRadiusMin, unit.BodyRadius * 2f);
                if (distance <= radius && distance < bestDistance)
                {
                    best = unit;
                    bestDistance = distance;
                }
            }

            if (best != null)
            {
                OpenShop(best);
            }
        }

        private void OpenShop(BattleUnit unit)
        {
            if (!EnsureReady())
            {
                return;
            }

            _current = unit;
            _pendingOffer = -1;
            _ui.SetHero(unit.Name);
            Refresh();
            _ui.Show();
        }

        /// <summary>Закрывает магазин, если он открыт. Возвращает true, если окно было открыто.</summary>
        public bool TryCloseShop()
        {
            if (_ui == null || !_ui.IsOpen)
            {
                return false;
            }

            CloseShop();
            return true;
        }

        private void CloseShop()
        {
            _current = null;
            _pendingOffer = -1;
            if (_ui != null && _ui.IsOpen)
            {
                _ui.Hide();
            }
        }

        private void Refresh()
        {
            ShopOffers offers = _generator.GetOffers(_current.Id, _engine.ElapsedTime);
            int gold = _gold.Ledger.Get(_current.Side);
            _ui.ShowOffers(offers, gold);
            _ui.SetGold(gold);
            _ui.SetTimer(_generator.GetSecondsLeft(_current.Id, _engine.ElapsedTime));
        }

        /// <summary>
        /// Инвентарь полон: покупка ждёт выбора ячейки для замены. Клик по занятой ячейке плашки «Инвентарь» завершает покупку.
        /// Возвращает true, если клик обработан.
        /// </summary>
        public bool TryConfirmReplace(BattleUnit unit, int inventorySlot)
        {
            if (_pendingOffer < 0 || _current == null || unit != _current || _ui == null || !_ui.IsOpen || MatchPauseMenu.IsOpen)
            {
                return false;
            }

            int offer = _pendingOffer;
            _pendingOffer = -1;
            HandleBuy(offer, inventorySlot);
            return true;
        }

        private void HandleBuy(int slot)
        {
            HandleBuy(slot, -1);
        }

        private void HandleBuy(int slot, int replaceSlot)
        {
            if (MatchPauseMenu.IsOpen)
            {
                return;
            }

            if (_current == null || !_current.IsAlive)
            {
                return;
            }

            ShopOffers offers = _generator.GetOffers(_current.Id, _engine.ElapsedTime);
            ItemRecord item = offers.GetItem(slot);
            if (item == null || offers.IsSold(slot))
            {
                return;
            }

            if (_transactions == null)
            {
                _transactions = GetComponent<ItemTransactionManager>();
            }

            if (_transactions == null)
            {
                _ui.SetStatus("Инвентарь недоступен.");
                return;
            }

            ItemTxResult result = _transactions.TryBuy(_current, item, out int inventorySlot, out ItemRecord replaced, replaceSlot);
            if (result == ItemTxResult.SlotRequired)
            {
                _pendingOffer = slot;
                _ui.SetStatus("Полно: выбери слот слева для замены");
                GetComponent<InventoryPanel>()?.Expand();
                return;
            }

            if (result != ItemTxResult.Success)
            {
                _ui.SetStatus(result == ItemTxResult.NoGold ? "Не хватает золота." : "Покупка недоступна.");
                return;
            }

            _generator.MarkSold(_current.Id, slot);
            Solutio.Audio.SfxPlayer.Play(Solutio.Audio.AudioPaths.SfxPurchase);
            _ui.SetStatus(replaced != null ? $"Куплено: {item.Name} (вместо «{replaced.Name}»)" : $"Куплено: {item.Name}");
            Debug.Log($"{LogTag} {_engine.ElapsedTime:0.0} с: «{_current.Name}» купил «{item.Name}» за {item.Cost}. " +
                      $"Слот {inventorySlot + 1}/{HeroInventory.SlotCount}. Теперь АТК {_current.Attack}, БРН {_current.Armor}, ЗДР {_current.CurrentHp}/{_current.MaxHp}.");
            Refresh();
        }

        private bool EnsureReady()
        {
            if (_generator == null)
            {
                if (DatabaseManager.Instance == null)
                {
                    // Бой запущен напрямую (без главного меню): поднимаем менеджер БД сами.
                    new GameObject("DatabaseManager").AddComponent<DatabaseManager>();
                }

                if (DatabaseManager.Instance == null)
                {
                    Debug.LogWarning($"{LogTag} DatabaseManager не найден: магазин недоступен.");
                    return false;
                }

                new ItemRepository(DatabaseManager.Instance).TryLoadByType(ItemType.Shop, _pool);
                if (_pool.Count == 0)
                {
                    Debug.LogWarning($"{LogTag} В таблице items нет предметов типа Shop.");
                    return false;
                }

                _generator = new ShopGenerator(_pool);
            }

            if (_ui == null)
            {
                InGameShopUI prefab = Resources.Load<InGameShopUI>(InGameShopUI.ResourceName);
                if (prefab != null)
                {
                    _ui = Instantiate(prefab, transform);
                    _ui.name = InGameShopUI.ResourceName;
                }
                else
                {
                    Debug.LogWarning($"{LogTag} Префаб Resources/{InGameShopUI.ResourceName} не найден — окно собрано кодом. Запусти «Solutio → Собрать магазин».");
                    _ui = InGameShopUI.BuildHierarchy();
                    _ui.transform.SetParent(transform, false);
                }

                _ui.Bind(HandleBuy, CloseShop);
                if (FindAnyObjectByType<EventSystem>() == null)
                {
                    GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                    eventSystem.transform.SetParent(transform, false);
                }
            }

            return true;
        }
    }
}
