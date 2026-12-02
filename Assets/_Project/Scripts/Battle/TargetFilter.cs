using System;
using System.Collections.Generic;
using Solutio.Heroes;
using Solutio.Session;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>Какие типы боевых единиц допускаются фильтром целей.</summary>
    [Flags]
    public enum TargetKindMask
    {
        None = 0,
        Heroes = 1 << 0,
        Towers = 1 << 1,
        Bases = 1 << 2,
        Creeps = 1 << 3,
        Structures = Towers | Bases,
        Units = Heroes | Creeps,
        All = Heroes | Towers | Bases | Creeps
    }

    /// <summary>Какие роли героев допускаются фильтром целей (на постройки не влияет).</summary>
    [Flags]
    public enum TargetRoleMask
    {
        None = 0,
        Tank = 1 << 0,
        Carry = 1 << 1,
        Support = 1 << 2,
        All = Tank | Carry | Support
    }

    /// <summary>Правило выбора лучшей цели среди прошедших фильтр.</summary>
    public enum TargetPriority
    {
        /// <summary>Ближайшая цель.</summary>
        Nearest = 0,

        /// <summary>Цель с наименьшим текущим ЗДР (добивание).</summary>
        LowestHp = 1,

        /// <summary>Цель с наибольшей атакой (самая опасная).</summary>
        HighestThreat = 2,

        /// <summary>Враг, который атакует союзного героя (агро как в Dota 2); иначе ближайший.</summary>
        AttackingAlly = 3
    }

    /// <summary>Параметры поиска цели: кто ищет, откуда, на каком расстоянии и по какому правилу.</summary>
    public readonly struct TargetQuery
    {
        /// <summary>Сторона ищущего: целями считаются только единицы другой стороны.</summary>
        public readonly BattleSide SeekerSide;

        /// <summary>Точка поиска (позиция ищущего).</summary>
        public readonly Vector2 Origin;

        /// <summary>Радиус тела ищущего: дистанция считается от края до края.</summary>
        public readonly float OriginRadius;

        /// <summary>Максимальная дистанция от края до края (дальность атаки или радиус агро).</summary>
        public readonly float Range;

        public readonly TargetKindMask Kinds;
        public readonly TargetRoleMask Roles;
        public readonly TargetPriority Priority;

        public TargetQuery(
            BattleSide seekerSide,
            Vector2 origin,
            float originRadius,
            float range,
            TargetKindMask kinds,
            TargetRoleMask roles,
            TargetPriority priority)
        {
            if (range < 0f || float.IsNaN(range))
            {
                throw new ArgumentOutOfRangeException(nameof(range), range, "Дальность поиска не может быть отрицательной.");
            }

            if (originRadius < 0f || float.IsNaN(originRadius))
            {
                throw new ArgumentOutOfRangeException(nameof(originRadius), originRadius, "Радиус тела не может быть отрицательным.");
            }

            SeekerSide = seekerSide;
            Origin = origin;
            OriginRadius = originRadius;
            Range = range;
            Kinds = kinds;
            Roles = roles;
            Priority = priority;
        }

        /// <summary>Тот же запрос с другой маской типов (например, сначала герои, потом постройки).</summary>
        public TargetQuery WithKinds(TargetKindMask kinds)
        {
            return new TargetQuery(SeekerSide, Origin, OriginRadius, Range, kinds, Roles, Priority);
        }
    }

    /// <summary>
    /// День 16. Гибкая фильтрация и выбор целей (чистый C#, NUnit): фильтр по стороне, жизни, дальности,
    /// типу единицы и роли, затем выбор лучшей цели по приоритету. Перебор готового списка без LINQ и аллокаций.
    /// Если решение неоптимальное (бросок ИИ не прошёл), приоритет заменяется на «ближайшая цель».
    /// </summary>
    public static class TargetSelector
    {
        /// <summary>Приоритет выбора цели для героя по его роли.</summary>
        public static TargetPriority GetHeroPriority(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Carry:
                    return TargetPriority.LowestHp;
                case HeroRole.Support:
                    return TargetPriority.AttackingAlly;
                default:
                    return TargetPriority.Nearest;
            }
        }

        /// <summary>Битовая маска типа единицы.</summary>
        public static TargetKindMask ToMask(BattleUnitKind kind)
        {
            switch (kind)
            {
                case BattleUnitKind.Hero:
                    return TargetKindMask.Heroes;
                case BattleUnitKind.Tower:
                    return TargetKindMask.Towers;
                case BattleUnitKind.Creep:
                    return TargetKindMask.Creeps;
                default:
                    return TargetKindMask.Bases;
            }
        }

        /// <summary>Битовая маска роли героя.</summary>
        public static TargetRoleMask ToMask(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Tank:
                    return TargetRoleMask.Tank;
                case HeroRole.Carry:
                    return TargetRoleMask.Carry;
                default:
                    return TargetRoleMask.Support;
            }
        }

        /// <summary>Дистанция от края тела ищущего до края тела цели (0 — тела касаются или перекрываются).</summary>
        public static float GetEdgeDistance(in TargetQuery query, BattleUnit candidate)
        {
            float distance = Vector2.Distance(query.Origin, candidate.Position) - query.OriginRadius - candidate.BodyRadius;
            return distance > 0f ? distance : 0f;
        }

        /// <summary>Проходит ли единица фильтр запроса: враг, живой, нужного типа и роли, в радиусе.</summary>
        public static bool PassesFilter(in TargetQuery query, BattleUnit candidate)
        {
            if (candidate == null || !candidate.IsAlive || candidate.Side == query.SeekerSide || candidate.IsUntargetable)
            {
                return false;
            }

            if ((query.Kinds & ToMask(candidate.Kind)) == 0)
            {
                return false;
            }

            if (candidate.Kind == BattleUnitKind.Hero && (query.Roles & ToMask(candidate.Role)) == 0)
            {
                return false;
            }

            return GetEdgeDistance(query, candidate) <= query.Range;
        }

        /// <summary>Атакует ли единица союзного для ищущего героя.</summary>
        public static bool IsAttackingAllyHero(in TargetQuery query, BattleUnit candidate)
        {
            BattleUnit victim = candidate.CurrentTarget;
            return victim != null && victim.IsAlive && victim.Side == query.SeekerSide && victim.Kind == BattleUnitKind.Hero;
        }

        /// <summary>
        /// Выбирает лучшую цель. При useOptimalPriority = false берётся ближайшая (ошибка решения ИИ).
        /// Ничья решается дистанцией, затем меньшим Id — результат детерминирован.
        /// </summary>
        public static BattleUnit Select(IReadOnlyList<BattleUnit> units, in TargetQuery query, bool useOptimalPriority)
        {
            if (units == null)
            {
                return null;
            }

            TargetPriority priority = useOptimalPriority ? query.Priority : TargetPriority.Nearest;

            BattleUnit best = null;
            float bestDistance = float.MaxValue;
            BattleUnit bestProtect = null;
            float bestProtectDistance = float.MaxValue;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit candidate = units[i];
                if (!PassesFilter(query, candidate))
                {
                    continue;
                }

                float distance = GetEdgeDistance(query, candidate);

                if (priority == TargetPriority.AttackingAlly
                    && IsAttackingAllyHero(query, candidate)
                    && IsCloser(candidate, distance, bestProtect, bestProtectDistance))
                {
                    bestProtect = candidate;
                    bestProtectDistance = distance;
                }

                if (best == null || IsBetter(priority, candidate, distance, best, bestDistance))
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            return bestProtect ?? best;
        }

        /// <summary>Есть ли в радиусе враг, атакующий союзного героя (повод сменить цель башни).</summary>
        public static BattleUnit FindAttackerOfAlly(IReadOnlyList<BattleUnit> units, in TargetQuery query)
        {
            if (units == null)
            {
                return null;
            }

            BattleUnit best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit candidate = units[i];
                if (!PassesFilter(query, candidate) || !IsAttackingAllyHero(query, candidate))
                {
                    continue;
                }

                float distance = GetEdgeDistance(query, candidate);
                if (IsCloser(candidate, distance, best, bestDistance))
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private static bool IsBetter(TargetPriority priority, BattleUnit candidate, float distance, BattleUnit best, float bestDistance)
        {
            switch (priority)
            {
                case TargetPriority.LowestHp:
                    if (candidate.CurrentHp != best.CurrentHp)
                    {
                        return candidate.CurrentHp < best.CurrentHp;
                    }

                    break;
                case TargetPriority.HighestThreat:
                    if (candidate.Attack != best.Attack)
                    {
                        return candidate.Attack > best.Attack;
                    }

                    break;
            }

            return IsCloser(candidate, distance, best, bestDistance);
        }

        private static bool IsCloser(BattleUnit candidate, float distance, BattleUnit best, float bestDistance)
        {
            if (best == null)
            {
                return true;
            }

            if (!Mathf.Approximately(distance, bestDistance))
            {
                return distance < bestDistance;
            }

            return candidate.Id < best.Id;
        }
    }

    /// <summary>
    /// Бросок качества решения при выборе цели. Для стороны ИИ точность = AiStrategyProfile.TargetPriorityAccuracy,
    /// для пользователя = 1 (решение всегда оптимальное). Генератор с seed матча — поведение воспроизводимо.
    /// </summary>
    public sealed class TargetDecisionRoller
    {
        private readonly System.Random _random;

        public float Accuracy { get; }
        public int OptimalDecisions { get; private set; }
        public int TotalDecisions { get; private set; }

        public TargetDecisionRoller(float accuracy, int seed)
        {
            if (float.IsNaN(accuracy) || accuracy < 0f || accuracy > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(accuracy), accuracy, "Точность должна лежать в диапазоне [0; 1].");
            }

            Accuracy = accuracy;
            _random = new System.Random(seed);
        }

        /// <summary>Решение для пользователя: всегда оптимальное.</summary>
        public static TargetDecisionRoller CreateAlwaysOptimal()
        {
            return new TargetDecisionRoller(1f, 0);
        }

        /// <summary>Бросок: true — использовать оптимальный приоритет, false — взять ближайшую цель.</summary>
        public bool RollOptimal()
        {
            bool optimal = Accuracy >= 1f || AiStrategyProfile.Roll(Accuracy, _random.NextDouble());
            TotalDecisions++;
            if (optimal)
            {
                OptimalDecisions++;
            }

            return optimal;
        }
    }
}
