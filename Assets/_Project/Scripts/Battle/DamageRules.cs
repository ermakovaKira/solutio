using System;

namespace Solutio.Battle
{
    /// <summary>
    /// День 17. Правила расчёта урона и темпа атак (чистый C#, без Unity-объектов).
    /// Броня снижает урон гиперболически: каждая единица брони даёт +1% эффективного ЗДР.
    /// </summary>
    public static class DamageRules
    {
        /// <summary>Минимальный урон одного удара: даже очень бронированная цель теряет ЗДР.</summary>
        public const int MinDamage = 1;

        /// <summary>Делитель формулы брони: урон = атака × ArmorScale / (ArmorScale + броня).</summary>
        public const float ArmorScale = 100f;

        /// <summary>Допуск дальности атаки, мировых единиц: гасит дрожание позиции на границе радиуса.</summary>
        public const float RangeTolerance = 0.05f;

        /// <summary>Базовое время возрождения героя, секунд.</summary>
        public const float RespawnBaseDelay = 8f;

        /// <summary>Прибавка ко времени возрождения за каждую минуту боя, секунд.</summary>
        public const float RespawnDelayPerMinute = 2f;

        /// <summary>Максимальное время возрождения, секунд.</summary>
        public const float RespawnMaxDelay = 40f;

        /// <summary>Время возрождения героя, умершего на указанной секунде боя.</summary>
        public static float GetRespawnDelay(float elapsedSeconds)
        {
            float minutes = elapsedSeconds > 0f ? elapsedSeconds / 60f : 0f;
            float delay = RespawnBaseDelay + RespawnDelayPerMinute * minutes;
            return delay > RespawnMaxDelay ? RespawnMaxDelay : delay;
        }

        /// <summary>Урон одного удара с учётом брони цели.</summary>
        public static int CalculateDamage(int attack, int armor)
        {
            if (attack <= 0)
            {
                return 0;
            }

            float effectiveArmor = armor > 0 ? armor : 0;
            int damage = (int)Math.Round(attack * ArmorScale / (ArmorScale + effectiveArmor), MidpointRounding.AwayFromZero);
            return damage < MinDamage ? MinDamage : damage;
        }

        /// <summary>Урон удара атакующего по цели.</summary>
        public static int CalculateDamage(BattleUnit attacker, BattleUnit target)
        {
            if (attacker == null)
            {
                throw new ArgumentNullException(nameof(attacker));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            return CalculateDamage(attacker.Attack, target.Armor);
        }

        /// <summary>Интервал между атаками единицы, секунд.</summary>
        public static float GetAttackInterval(BattleUnit unit)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }

            switch (unit.Kind)
            {
                case BattleUnitKind.Hero:
                    return BattleUnitStats.GetAttackInterval(unit.Role);
                case BattleUnitKind.Tower:
                    return BattleUnitStats.TowerAttackInterval;
                case BattleUnitKind.Base:
                    return BattleUnitStats.BaseAttackInterval;
                default:
                    throw new ArgumentOutOfRangeException(nameof(unit), unit.Kind, "Неизвестный тип боевой единицы.");
            }
        }

        /// <summary>Может ли атакующий ударить цель прямо сейчас: цель жива, вражеская и в радиусе атаки.</summary>
        public static bool CanHit(BattleUnit attacker, BattleUnit target)
        {
            if (attacker == null || target == null || !attacker.IsAlive || !target.IsAlive || attacker.Side == target.Side)
            {
                return false;
            }

            float edgeDistance = target.GetEdgeDistance(attacker.Position) - attacker.BodyRadius;
            return edgeDistance <= attacker.AttackRange + RangeTolerance;
        }
    }
}
