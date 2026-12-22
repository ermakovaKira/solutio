using System;
using System.Collections.Generic;
using Solutio.Heroes;
using Solutio.Session;
using Solutio.Settings;

namespace Solutio.Battle
{
    /// <summary>
    /// Выбор линии для героев ИИ по роли. Чистый C#-тип без зависимостей от Unity — покрывается NUnit-тестами.
    /// Easy — всегда null (старый рандом). Normal, Hard, Nightmare — роль → линия с вероятностью
    /// RoleLaneAdherence из профиля сложности; иначе null (старый рандом). Hard и Nightmare дополнительно
    /// выравнивают нагрузку по линиям. Состав игрока не читается.
    /// </summary>
    public static class AiLaneChooser
    {
        /// <summary>Сколько героев ИИ уже на линии, чтобы считать её перегруженной (Hard и выше).</summary>
        public const int OverloadedLaneCount = 2;

        private static readonly LaneId[] MainLanes = { LaneId.Top, LaneId.Mid, LaneId.Bot };

        /// <summary>Линия по умолчанию для роли: Керри — Bot, Танк — Top, Поддержка — Mid.</summary>
        public static LaneId? IdealLane(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Carry: return LaneId.Bot;
                case HeroRole.Tank: return LaneId.Top;
                case HeroRole.Support: return LaneId.Mid;
                default: return null;
            }
        }

        /// <summary>
        /// Возвращает линию для героя ИИ или null, если нужно решение по старой схеме.
        /// </summary>
        /// <param name="difficulty">Сложность ИИ.</param>
        /// <param name="roleChance">Вероятность выбора по роли (RoleLaneAdherence профиля).</param>
        /// <param name="role">Роль героя.</param>
        /// <param name="laneCounts">Сколько героев ИИ уже стоит на каждой линии, индекс — (int)LaneId (длина 4).</param>
        /// <param name="midHasTank">Стоит ли на Mid танк ИИ (нужно для развилки MidAlt).</param>
        /// <param name="hasFork">Есть ли на карте развилка MidAlt.</param>
        /// <param name="roll01">Бросок в диапазоне [0; 1).</param>
        public static LaneId? Choose(AiDifficulty difficulty, float roleChance, HeroRole role,
            IReadOnlyList<int> laneCounts, bool midHasTank, bool hasFork, double roll01)
        {
            if (laneCounts == null)
            {
                throw new ArgumentNullException(nameof(laneCounts));
            }

            if (difficulty == AiDifficulty.Easy)
            {
                return null;
            }

            if (!AiStrategyProfile.Roll(roleChance, roll01))
            {
                return null;
            }

            LaneId? ideal = IdealLane(role);
            if (ideal == null)
            {
                return null;
            }

            LaneId lane = ideal.Value;

            if (difficulty >= AiDifficulty.Hard && laneCounts[(int)lane] >= OverloadedLaneCount)
            {
                lane = LeastLoaded(laneCounts, lane);
            }

            if (lane == LaneId.Mid && hasFork && midHasTank)
            {
                lane = LaneId.MidAlt;
            }

            return lane;
        }

        /// <summary>Наименее загруженная основная линия; при равенстве остаётся предпочтительная.</summary>
        private static LaneId LeastLoaded(IReadOnlyList<int> laneCounts, LaneId preferred)
        {
            LaneId best = preferred;
            int bestCount = laneCounts[(int)preferred];

            for (int i = 0; i < MainLanes.Length; i++)
            {
                int count = laneCounts[(int)MainLanes[i]];
                if (count < bestCount)
                {
                    best = MainLanes[i];
                    bestCount = count;
                }
            }

            return best;
        }
    }
}
