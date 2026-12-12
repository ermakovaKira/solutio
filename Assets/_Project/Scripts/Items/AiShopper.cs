using System;
using System.Collections.Generic;
using Solutio.Battle;
using Solutio.Database;
using Solutio.Heroes;
using Solutio.Session;
using Solutio.Settings;
using Solutio.Shop;
using UnityEngine;

namespace Solutio.Items
{
    /// <summary>
    /// Закупка предметов героями стороны ИИ. Качество решений задаёт AiStrategyProfile:
    /// ShopOptimalPurchaseChance — берёт ли ИИ лучший предмет из 3 предложенных (иначе случайный доступный),
    /// ItemSynergyAwareness — насколько оценка предмета учитывает роль героя (Tank / Carry / Support).
    /// Покупки идут через ItemTransactionManager (то же золото и те же правила, что у пользователя),
    /// но в журнал пользователя не попадают. Добавляется SimulationRunner'ом автоматически.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AiShopper : MonoBehaviour
    {
        private const string LogTag = "<color=#E06F6F>[AiShop]</color>";
        private const float ThinkInterval = 2f;
        private const float ReplaceMargin = 1.25f;

        [SerializeField] private SimulationRunner runner;

        private readonly List<ItemRecord> _pool = new List<ItemRecord>(32);
        private readonly List<int> _affordable = new List<int>(ShopOffers.SlotCount);
        private ShopGenerator _generator;
        private ItemTransactionManager _transactions;
        private SimulationEngine _engine;
        private AiStrategyProfile _profile;
        private System.Random _random;
        private float _nextThink;

        private void Awake()
        {
            if (runner == null)
            {
                runner = GetComponent<SimulationRunner>();
            }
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

            MatchSessionConfig session = SessionConfigurator.ActiveSession;
            _profile = session != null ? session.AiProfile : AiStrategyTable.Get(AiDifficulty.Normal);
            _random = session != null ? new System.Random(unchecked(session.MatchSeed * 17 + 5)) : new System.Random();
            _generator = null;
            _nextThink = ThinkInterval;
        }

        private void Detach()
        {
            if (_engine != null)
            {
                _engine.OnUnitDied -= HandleUnitDied;
                _engine = null;
            }
        }

        private void HandleUnitDied(BattleUnit victim, BattleUnit killer)
        {
            if (_generator != null && killer != null && killer.Kind == BattleUnitKind.Hero
                && killer.Side == BattleSide.Ai && victim.Side != killer.Side)
            {
                _generator.NotifyKill(killer.Id, _engine.ElapsedTime);
            }
        }

        private void Update()
        {
            if (_engine == null || _engine.IsFinished || _engine.ElapsedTime < _nextThink)
            {
                return;
            }

            _nextThink = _engine.ElapsedTime + ThinkInterval;
            if (!EnsureReady())
            {
                return;
            }

            IReadOnlyList<BattleUnit> all = _engine.Registry.All;
            for (int i = 0; i < all.Count; i++)
            {
                BattleUnit unit = all[i];
                if (unit.Kind == BattleUnitKind.Hero && unit.Side == BattleSide.Ai && unit.IsAlive)
                {
                    TryShop(unit);
                }
            }
        }

        private bool EnsureReady()
        {
            if (_transactions == null)
            {
                _transactions = GetComponent<ItemTransactionManager>();
            }

            if (_transactions == null)
            {
                return false;
            }

            if (_generator == null)
            {
                if (DatabaseManager.Instance == null)
                {
                    return false;
                }

                _pool.Clear();
                new ItemRepository(DatabaseManager.Instance).TryLoadByType(ItemType.Shop, _pool);
                if (_pool.Count == 0)
                {
                    return false;
                }

                _generator = new ShopGenerator(_pool, new System.Random(_random.Next()));
            }

            return true;
        }

        private void TryShop(BattleUnit unit)
        {
            HeroInventory inventory = _transactions.GetInventory(unit);
            if (inventory == null)
            {
                return;
            }

            ShopOffers offers = _generator.GetOffers(unit.Id, _engine.ElapsedTime);
            int gold = _transactions.GetGold(unit.Side);

            _affordable.Clear();
            for (int s = 0; s < ShopOffers.SlotCount; s++)
            {
                ItemRecord item = offers.GetItem(s);
                if (item != null && !offers.IsSold(s) && item.Cost <= gold)
                {
                    _affordable.Add(s);
                }
            }

            if (_affordable.Count == 0)
            {
                return;
            }

            bool smart = AiStrategyProfile.Roll(_profile.ShopOptimalPurchaseChance, _random.NextDouble());
            int pick = smart ? BestOffer(unit, offers) : _affordable[_random.Next(_affordable.Count)];
            ItemRecord chosen = offers.GetItem(pick);

            int replaceSlot = -1;
            if (inventory.FindFree() < 0)
            {
                replaceSlot = WorstSlot(unit, inventory);
                float weakest = ScoreWithProfile(unit, inventory.Get(replaceSlot));
                bool worthIt = ScoreWithProfile(unit, chosen) > weakest * ReplaceMargin;
                if (!smart || !worthIt)
                {
                    return;
                }
            }

            ItemTxResult result = _transactions.TryBuy(unit, chosen, out int slot, out ItemRecord replaced, replaceSlot);
            if (result != ItemTxResult.Success)
            {
                return;
            }

            _generator.MarkSold(unit.Id, pick);
            Debug.Log($"{LogTag} {_engine.ElapsedTime:0.0} с: «{unit.Name}» купил «{chosen.Name}» за {chosen.Cost}" +
                      (replaced != null ? $" (вместо «{replaced.Name}»)" : string.Empty) +
                      $". {(smart ? "расчёт" : "наугад")}, сложность {_profile.Difficulty}.");
        }

        private int BestOffer(BattleUnit unit, ShopOffers offers)
        {
            int best = _affordable[0];
            float bestScore = float.MinValue;
            for (int i = 0; i < _affordable.Count; i++)
            {
                float score = ScoreWithProfile(unit, offers.GetItem(_affordable[i]));
                if (score > bestScore)
                {
                    bestScore = score;
                    best = _affordable[i];
                }
            }

            return best;
        }

        private int WorstSlot(BattleUnit unit, HeroInventory inventory)
        {
            int worst = -1;
            float worstScore = float.MaxValue;
            for (int s = 0; s < HeroInventory.SlotCount; s++)
            {
                ItemRecord item = inventory.Get(s);
                if (item == null)
                {
                    continue;
                }

                float score = ScoreWithProfile(unit, item);
                if (score < worstScore)
                {
                    worstScore = score;
                    worst = s;
                }
            }

            return worst;
        }

        /// <summary>Оценка предмета для героя: базовая сила предмета, с учётом роли по мере синергии профиля.</summary>
        private float ScoreWithProfile(BattleUnit unit, ItemRecord item)
        {
            return Score(unit, item, _profile.ItemSynergyAwareness);
        }

        private static float Score(BattleUnit unit, ItemRecord item, float synergy)
        {
            if (item == null)
            {
                return 0f;
            }

            float attackMul = 1f;
            float armorMul = 1f;
            float hpMul = 1f;
            switch (unit.Role)
            {
                case HeroRole.Tank:
                    attackMul = 0.5f;
                    armorMul = 1.5f;
                    hpMul = 1.5f;
                    break;
                case HeroRole.Carry:
                    attackMul = 2f;
                    armorMul = 0.7f;
                    hpMul = 0.7f;
                    break;
                default:
                    hpMul = 1.2f;
                    break;
            }

            float a = Mathf.Lerp(1f, attackMul, synergy);
            float r = Mathf.Lerp(1f, armorMul, synergy);
            float h = Mathf.Lerp(1f, hpMul, synergy);
            return item.BonusAttack * a + item.BonusArmor * 4f * r + item.BonusHp * 0.15f * h;
        }
    }
}
