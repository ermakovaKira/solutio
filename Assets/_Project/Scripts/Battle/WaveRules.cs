using System;

namespace Solutio.Battle
{
    /// <summary>Тип крипа: ближний, дальний, осадный (День 17).</summary>
    public enum CreepType
    {
        Melee = 0,
        Ranged = 1,
        Siege = 2
    }

    /// <summary>Боевые характеристики крипа одного типа.</summary>
    public readonly struct CreepStats
    {
        public readonly int Hp;
        public readonly int Attack;
        public readonly int Armor;
        public readonly float AttackRange;
        public readonly float AttackInterval;
        public readonly float MoveSpeed;
        public readonly float BodyRadius;

        public CreepStats(int hp, int attack, int armor, float attackRange, float attackInterval, float moveSpeed, float bodyRadius)
        {
            Hp = hp;
            Attack = attack;
            Armor = armor;
            AttackRange = attackRange;
            AttackInterval = attackInterval;
            MoveSpeed = moveSpeed;
            BodyRadius = bodyRadius;
        }
    }

    /// <summary>Состав одной волны на одну линию.</summary>
    public readonly struct WaveComposition
    {
        public readonly int Melee;
        public readonly int Ranged;
        public readonly int Siege;

        public int Total => Melee + Ranged + Siege;

        public WaveComposition(int melee, int ranged, int siege)
        {
            Melee = melee;
            Ranged = ranged;
            Siege = siege;
        }
    }

    /// <summary>
    /// День 17. Правила волн крипов (чистый C#): время появления, состав, рост силы, характеристики.
    /// Волна 0 приходит через 15 с, дальше каждые 30 с. Каждая 4-я волна приводит осадного крипа.
    /// </summary>
    public static class WaveRules
    {
        public const float FirstWaveTime = 15f;
        public const float WaveInterval = 30f;
        public const int MeleePerWave = 3;
        public const int RangedPerWave = 1;
        public const int SiegeEveryNthWave = 4;

        /// <summary>Рост ЗДР и атаки крипов за минуту боя (доля от базового значения).</summary>
        public const float GrowthPerMinute = 0.08f;

        /// <summary>Максимальный множитель силы крипов.</summary>
        public const float MaxScale = 3f;

        /// <summary>Множитель урона осадного крипа по постройкам.</summary>
        public const float SiegeStructureMultiplier = 2f;

        /// <summary>С этой секунды боя осадный крип приходит в каждой 2-й волне.</summary>
        public const float LateSiegeTime = 480f;

        /// <summary>Секунда боя, на которой появляется волна с указанным номером (с нуля).</summary>
        public static float GetWaveTime(int waveIndex)
        {
            if (waveIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(waveIndex), waveIndex, "Номер волны не может быть отрицательным.");
            }

            return FirstWaveTime + WaveInterval * waveIndex;
        }

        /// <summary>Состав волны с указанным номером (с нуля): осадный в каждой 4-й волне (индексы 3, 7, 11…).</summary>
        public static WaveComposition GetComposition(int waveIndex)
        {
            if (waveIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(waveIndex), waveIndex, "Номер волны не может быть отрицательным.");
            }

            bool late = GetWaveTime(waveIndex) >= LateSiegeTime;
            int siege = (waveIndex + 1) % (late ? 2 : SiegeEveryNthWave) == 0 ? 1 : 0;
            return new WaveComposition(MeleePerWave, RangedPerWave, siege);
        }

        /// <summary>Множитель ЗДР и атаки крипов на указанной секунде боя.</summary>
        public static float GetStatScale(float elapsedSeconds)
        {
            float minutes = elapsedSeconds > 0f ? elapsedSeconds / 60f : 0f;
            float scale = 1f + GrowthPerMinute * minutes;
            return scale > MaxScale ? MaxScale : scale;
        }

        /// <summary>Базовые характеристики крипа (без роста по времени).</summary>
        public static CreepStats GetBaseStats(CreepType type)
        {
            switch (type)
            {
                case CreepType.Melee:
                    return new CreepStats(300, 22, 0, 0.45f, 1f, 0.6f, 0.14f);
                case CreepType.Ranged:
                    return new CreepStats(200, 30, 0, 1.2f, 1.2f, 0.6f, 0.12f);
                case CreepType.Siege:
                    return new CreepStats(450, 45, 4, 1.3f, 2f, 0.5f, 0.2f);
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, "Неизвестный тип крипа.");
            }
        }

        /// <summary>Характеристики крипа с множителем силы (ЗДР и атака).</summary>
        public static CreepStats GetScaledStats(CreepType type, float scale)
        {
            CreepStats b = GetBaseStats(type);
            float s = scale < 1f ? 1f : (scale > MaxScale ? MaxScale : scale);
            return new CreepStats(
                (int)Math.Round(b.Hp * s, MidpointRounding.AwayFromZero),
                (int)Math.Round(b.Attack * s, MidpointRounding.AwayFromZero),
                b.Armor,
                b.AttackRange,
                b.AttackInterval,
                b.MoveSpeed,
                b.BodyRadius);
        }

        /// <summary>Название крипа: дружина пользователя или навьи ИИ.</summary>
        public static string GetName(BattleSide side, CreepType type)
        {
            bool user = side == BattleSide.User;
            switch (type)
            {
                case CreepType.Melee:
                    return user ? "Дружинник" : "Упырь";
                case CreepType.Ranged:
                    return user ? "Лучник" : "Морок";
                case CreepType.Siege:
                    return user ? "Таран" : "Костяной таран";
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, "Неизвестный тип крипа.");
            }
        }
    }
}
