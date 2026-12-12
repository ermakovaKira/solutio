using System.Collections.Generic;
using Solutio.Auth;
using Solutio.Battle;
using Solutio.Database;
using Solutio.Equipment;
using Solutio.Session;
using Solutio.Settings;
using UnityEngine;

namespace Solutio.Items
{
    /// <summary>
    /// День 20. Транзакции инвентаря боя: до 4 слотов на героя, покупка, замена (при полном инвентаре уходит предмет выбранной ячейки
    /// предмет без возврата), продажа за 50% цены. Все операции и статистика матча копятся в оперативной памяти
    /// (буфер без обращений к диску), по окончании боя пишутся в SQLite одной транзакцией (MatchRecordWriter).
    /// Добавляется SimulationRunner'ом автоматически, золото берёт у GoldManager.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemTransactionManager : MonoBehaviour
    {
        private const string LogTag = "<color=#6FB5A0>[Inventory]</color>";
        private const int LogCapacity = 64;

        [SerializeField] private SimulationRunner runner;

        private readonly Dictionary<int, HeroInventory> _inventories = new Dictionary<int, HeroInventory>(16);
        private readonly List<ItemTransaction> _log = new List<ItemTransaction>(LogCapacity);
        private readonly List<ItemTransaction> _aiLog = new List<ItemTransaction>(LogCapacity);
        private readonly MatchStatsTracker _stats = new MatchStatsTracker();
        private GoldManager _gold;
        private SimulationEngine _engine;
        private bool _flushed;

        /// <summary>Накопленный в памяти журнал покупок текущего боя.</summary>
        public IReadOnlyList<ItemTransaction> Log => _log;

        /// <summary>Покупки стороны ИИ (в базу и в историю пользователя не пишутся).</summary>
        public IReadOnlyList<ItemTransaction> AiLog => _aiLog;

        /// <summary>Текущее золото стороны.</summary>
        public int GetGold(BattleSide side)
        {
            return _gold != null ? _gold.Ledger.Get(side) : 0;
        }

        /// <summary>Статистика матча стороны «Пользователь».</summary>
        public MatchStatsTracker Stats => _stats;

        /// <summary>Итоговые очки матча с учётом исхода и сложности (после FlushMatch).</summary>
        public int FinalPoints { get; private set; }

        /// <summary>Идентификатор строки match_history после записи (-1 — ещё не записано).</summary>
        public int LastMatchId { get; private set; } = -1;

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

        /// <summary>Инвентарь героя (null — это не герой боя).</summary>
        public HeroInventory GetInventory(BattleUnit unit)
        {
            return unit != null && _inventories.TryGetValue(unit.Id, out HeroInventory inventory) ? inventory : null;
        }

        /// <summary>
        /// Покупка: золото списывается, предмет кладётся в первую пустую ячейку; если все 4 заняты — вместо самого дешёвого.
        /// </summary>
        public ItemTxResult TryBuy(BattleUnit unit, ItemRecord item, out int slot, out ItemRecord replaced, int replaceSlot = -1)
        {
            slot = -1;
            replaced = null;
            HeroInventory inventory = GetInventory(unit);
            if (inventory == null || _engine == null || _gold == null || !unit.IsAlive || _engine.IsFinished || _flushed)
            {
                return ItemTxResult.InvalidUnit;
            }

            if (item == null)
            {
                return ItemTxResult.InvalidItem;
            }

            bool full = inventory.FindFree() < 0;
            if (full && (replaceSlot < 0 || replaceSlot >= HeroInventory.SlotCount || inventory.Get(replaceSlot) == null))
            {
                return ItemTxResult.SlotRequired;
            }

            if (!_gold.Ledger.TrySpend(unit.Side, item.Cost))
            {
                return ItemTxResult.NoGold;
            }

            float now = _engine.ElapsedTime;
            List<ItemTransaction> log = unit.Side == BattleSide.User ? _log : _aiLog;
            slot = full ? -1 : inventory.FindFree();
            if (full)
            {
                slot = replaceSlot;
                replaced = inventory.Set(slot, item);
                unit.ApplyBonus(-replaced.BonusAttack, -replaced.BonusArmor, -replaced.BonusHp);
                log.Add(new ItemTransaction(ItemAction.Sell, unit.Id, unit.Name, replaced.Id, 0, now));
                unit.ApplyBonus(item.BonusAttack, item.BonusArmor, item.BonusHp);
                log.Add(new ItemTransaction(ItemAction.Replace, unit.Id, unit.Name, item.Id, -item.Cost, now));
                return ItemTxResult.Success;
            }

            inventory.Set(slot, item);
            unit.ApplyBonus(item.BonusAttack, item.BonusArmor, item.BonusHp);
            log.Add(new ItemTransaction(ItemAction.Buy, unit.Id, unit.Name, item.Id, -item.Cost, now));
            return ItemTxResult.Success;
        }

        /// <summary>Продажа предмета из ячейки: бонус снимается, золото возвращается в размере SellPercent от цены.</summary>
        public ItemTxResult TrySell(BattleUnit unit, int slot, out ItemRecord sold, out int refund)
        {
            sold = null;
            refund = 0;
            HeroInventory inventory = GetInventory(unit);
            if (inventory == null || _engine == null || _gold == null || !unit.IsAlive || _engine.IsFinished || _flushed)
            {
                return ItemTxResult.InvalidUnit;
            }

            if (slot < 0 || slot >= HeroInventory.SlotCount)
            {
                return ItemTxResult.BadSlot;
            }

            ItemRecord item = inventory.Get(slot);
            if (item == null)
            {
                return ItemTxResult.EmptySlot;
            }

            inventory.Clear(slot);
            unit.ApplyBonus(-item.BonusAttack, -item.BonusArmor, -item.BonusHp);
            refund = HeroInventory.GetSellPrice(item);
            _gold.Ledger.Refund(unit.Side, refund);
            sold = item;
            _log.Add(new ItemTransaction(ItemAction.Sell, unit.Id, unit.Name, item.Id, refund, _engine.ElapsedTime));
            return ItemTxResult.Success;
        }

        private void Attach(SimulationEngine engine)
        {
            Detach();
            _engine = engine;
            _engine.OnDamageDealt += HandleDamage;
            _engine.OnUnitDied += HandleUnitDied;

            _log.Clear();
            _aiLog.Clear();
            _stats.Reset();
            _inventories.Clear();
            _flushed = false;
            LastMatchId = -1;
            BuildInventories(engine.Registry);
        }

        private void Detach()
        {
            if (_engine == null)
            {
                return;
            }

            _engine.OnDamageDealt -= HandleDamage;
            _engine.OnUnitDied -= HandleUnitDied;
            _engine = null;
        }

        private void BuildInventories(UnitRegistry registry)
        {
            EquipmentResult equipment = EquipmentController.LastResult;
            IReadOnlyList<BattleUnit> all = registry.All;
            for (int i = 0; i < all.Count; i++)
            {
                BattleUnit unit = all[i];
                if (unit.Kind != BattleUnitKind.Hero)
                {
                    continue;
                }

                HeroInventory inventory = new HeroInventory();
                IReadOnlyList<HeroLoadout> team = equipment == null ? null : (unit.Side == BattleSide.User ? equipment.UserTeam : equipment.AiTeam);
                HeroLoadout loadout = FindLoadout(team, unit.Name);
                if (loadout != null)
                {
                    int count = loadout.Slots.Count < HeroInventory.SlotCount ? loadout.Slots.Count : HeroInventory.SlotCount;
                    for (int s = 0; s < count; s++)
                    {
                        if (loadout.Slots[s] != null)
                        {
                            inventory.Set(s, loadout.Slots[s]);
                        }
                    }
                }

                _inventories[unit.Id] = inventory;
            }
        }

        private static HeroLoadout FindLoadout(IReadOnlyList<HeroLoadout> team, string heroName)
        {
            if (team == null)
            {
                return null;
            }

            for (int i = 0; i < team.Count; i++)
            {
                if (team[i] != null && team[i].Hero.Name == heroName)
                {
                    return team[i];
                }
            }

            return null;
        }

        private void HandleDamage(DamageEvent hit)
        {
            _stats.RecordDamage(hit.Attacker, hit.Target, hit.Damage, _engine.ElapsedTime);
        }

        private void HandleUnitDied(BattleUnit victim, BattleUnit killer)
        {
            _stats.RecordDeath(victim, killer, _engine.ElapsedTime);
        }

        /// <summary>
        /// Единая транзакция сброса матча и журнала покупок в базу. Вызывает MatchEndResult при окончании боя.
        /// Повторный вызов игнорируется. true — запись выполнена.
        /// </summary>
        public bool FlushMatch(BattleSide winner)
        {
            if (_flushed)
            {
                return LastMatchId > 0;
            }

            _flushed = true;
            MatchSessionConfig session = SessionConfigurator.ActiveSession;
            int userId = session != null ? session.UserId : AuthController.CurrentUserId;
            if (userId <= 0)
            {
                Debug.LogWarning($"{LogTag} Пользователь не авторизован (бой запущен напрямую): матч не записан, покупок в буфере {_log.Count}.");
                return false;
            }

            if (DatabaseManager.Instance == null)
            {
                Debug.LogWarning($"{LogTag} DatabaseManager не найден: матч не записан.");
                return false;
            }

            string map = session != null ? session.Map.Key : "Unknown";
            string difficulty = (session != null ? session.Difficulty : MatchCatalog.DefaultDifficulty).ToString();
            AiDifficulty parsed = session != null ? session.Difficulty : MatchCatalog.DefaultDifficulty;
            FinalPoints = ScoreRules.GetFinalPoints(_stats.Points, winner == BattleSide.User, parsed);
            MatchRecord record = new MatchRecord(
                userId,
                map,
                difficulty,
                winner == BattleSide.User ? "Win" : "Loss",
                FinalPoints,
                _stats.Kills,
                _stats.Deaths,
                _stats.Assists);

            if (MatchRecordWriter.TryWrite(DatabaseManager.Instance, record, _log, out int matchId))
            {
                LastMatchId = matchId;
                Debug.Log($"{LogTag} Матч записан одной транзакцией: id_match={matchId}, {record.Result}, очки {record.TotalPoints}, " +
                          $"У/С/П {record.Kills}/{record.Deaths}/{record.Assists}, операций с предметами {_log.Count}.");
                return true;
            }

            return false;
        }
    }
}
