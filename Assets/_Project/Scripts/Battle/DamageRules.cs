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

        /// <summary>Регенерация героя вне боя, доля максимального ЗДР в секунду.</summary>
        public const float RegenPerSecond = 0.01f;

        /// <summary>Регенерация героя у своей базы («фонтан»), доля максимального ЗДР в секунду.</summary>
        public const float FountainPerSecond = 0.10f;

        /// <summary>Радиус фонтана от края базы, мировых единиц.</summary>
        public const float FountainRadius = 1.6f;

        /// <summary>Секунд без боя, после которых включается обычная регенерация.</summary>
        public const float OutOfCombatDelay = 5f;

        /// <summary>Герой уходит лечиться, если ЗДР ниже этой доли.</summary>
        public const float RetreatHpFraction = 0.35f;

        /// <summary>Герой возвращается в бой, когда ЗДР выше этой доли.</summary>
        public const float ReturnHpFraction = 0.85f;

        /// <summary>С этой секунды боя растёт давление на постройки.</summary>
        public const float PressureStartTime = 600f;

        /// <summary>Прибавка урона по постройкам за каждую минуту после начала давления.</summary>
        public const float PressurePerMinute = 0.10f;

        /// <summary>Множитель урона по постройкам на указанной секунде боя.</summary>
        public static float GetStructurePressure(float elapsedSeconds)
        {
            if (elapsedSeconds <= PressureStartTime)
            {
                return 1f;
            }

            return 1f + PressurePerMinute * (elapsedSeconds - PressureStartTime) / 60f;
        }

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

            int damage = CalculateDamage(attacker.Attack, target.Armor + target.Effects.ArmorBonus);
            if (attacker.Kind == BattleUnitKind.Creep && attacker.CreepKind == CreepType.Siege && target.IsStructure)
            {
                damage = (int)Math.Round(damage * WaveRules.SiegeStructureMultiplier, MidpointRounding.AwayFromZero);
            }

            return damage;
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
                case BattleUnitKind.Creep:
                    return WaveRules.GetBaseStats(unit.CreepKind).AttackInterval;
                default:
                    throw new ArgumentOutOfRangeException(nameof(unit), unit.Kind, "Неизвестный тип боевой единицы.");
            }
        }

        /// <summary>Может ли атакующий ударить цель прямо сейчас: цель жива, вражеская и в радиусе атаки.</summary>
        public static bool CanHit(BattleUnit attacker, BattleUnit target)
        {
            if (attacker == null || target == null || !attacker.IsAlive || !target.IsAlive || attacker.Side == target.Side || target.IsUntargetable)
            {
                return false;
            }

            float edgeDistance = target.GetEdgeDistance(attacker.Position) - attacker.BodyRadius;
            return edgeDistance <= attacker.AttackRange + RangeTolerance;
        }
    }
}
