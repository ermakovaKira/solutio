using System;

namespace Solutio.Battle
{
    /// <summary>
    /// День 18. Правила золота (чистый C#, без UnityEngine — готово для NUnit):
    /// награда за убийство и учёт золота по сторонам.
    /// </summary>
    public static class GoldRules
    {
        public const int CreepReward = 50;
        public const int HeroReward = 250;

        /// <summary>Награда за убийство единицы указанного вида (постройки золота не дают).</summary>
        public static int GetReward(BattleUnitKind victimKind)
        {
            switch (victimKind)
            {
                case BattleUnitKind.Creep:
                    return CreepReward;
                case BattleUnitKind.Hero:
                    return HeroReward;
                default:
                    return 0;
            }
        }
    }

    /// <summary>Золото обеих сторон. Начисляет только за врагов и только при известном убийце.</summary>
    public sealed class GoldLedger
    {
        private readonly int[] _gold = new int[2];

        /// <summary>Сторона, итоговая сумма, начисленная награда.</summary>
        public event Action<BattleSide, int, int> OnGoldChanged;

        public int Get(BattleSide side)
        {
            return _gold[(int)side];
        }

        public void Reset()
        {
            _gold[0] = 0;
            _gold[1] = 0;
            OnGoldChanged?.Invoke(BattleSide.User, 0, 0);
            OnGoldChanged?.Invoke(BattleSide.Ai, 0, 0);
        }

        /// <summary>День 19. Списывает золото стороны. false — сумма некорректна или золота не хватает (баланс не меняется).</summary>
        public bool TrySpend(BattleSide side, int amount)
        {
            int index = (int)side;
            if (amount < 0 || _gold[index] < amount)
            {
                return false;
            }

            _gold[index] -= amount;
            OnGoldChanged?.Invoke(side, _gold[index], -amount);
            return true;
        }

        /// <summary>День 20. Возвращает золото стороне (продажа предмета).</summary>
        public void Refund(BattleSide side, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            int index = (int)side;
            _gold[index] += amount;
            OnGoldChanged?.Invoke(side, _gold[index], amount);
        }

        /// <summary>Начисляет награду стороне убийцы. Возвращает размер награды (0 — не начислено).</summary>
        public int Award(BattleUnit victim, BattleUnit killer)
        {
            if (victim == null || killer == null || killer.Side == victim.Side)
            {
                return 0;
            }

            int reward = GoldRules.GetReward(victim.Kind);
            if (reward <= 0)
            {
                return 0;
            }

            int index = (int)killer.Side;
            _gold[index] += reward;
            OnGoldChanged?.Invoke(killer.Side, _gold[index], reward);
            return reward;
        }
    }
}
