using System;

namespace Solutio.Battle
{
    /// <summary>
    /// Баланс эффектов героев и предметов (чистый C#). Все значения эффектов проходят через эти методы,
    /// чтобы ни один триггер не вышел за лимиты мастер-контента (раздел 0 MASTERCONTENT_эффекты.md).
    /// </summary>
    public static class EffectLimits
    {
        /// <summary>Один триггер не даёт больше этой доли от базовой характеристики (урон, ЗДР, броня).</summary>
        public const float MaxFlatFractionOfBase = 0.25f;

        /// <summary>Минимальная перезарядка срабатывания, секунд.</summary>
        public const float MinCooldownSeconds = 3f;

        /// <summary>Максимум стаков одного эффекта.</summary>
        public const int MaxStacks = 3;

        /// <summary>Потолок вампиризма и отражения за одно срабатывание, доля урона.</summary>
        public const float MaxPercentOfDamage = 0.25f;

        /// <summary>Ограничивает плоское значение долей от базовой характеристики. Отрицательное превращается в 0.</summary>
        public static int ClampFlat(int baseStat, int value)
        {
            if (value <= 0 || baseStat <= 0)
            {
                return 0;
            }

            int cap = (int)Math.Floor(baseStat * MaxFlatFractionOfBase);
            return value > cap ? cap : value;
        }

        /// <summary>Перезарядка не короче минимальной.</summary>
        public static float ClampCooldown(float seconds)
        {
            return seconds < MinCooldownSeconds ? MinCooldownSeconds : seconds;
        }

        /// <summary>Стаки в диапазоне [0; MaxStacks].</summary>
        public static int ClampStacks(int stacks)
        {
            if (stacks < 0)
            {
                return 0;
            }

            return stacks > MaxStacks ? MaxStacks : stacks;
        }

        /// <summary>Доля процента (вампиризм, отражение) в диапазоне [0; MaxPercentOfDamage].</summary>
        public static float ClampPercent(float fraction)
        {
            if (fraction <= 0f)
            {
                return 0f;
            }

            return fraction > MaxPercentOfDamage ? MaxPercentOfDamage : fraction;
        }
    }
}
