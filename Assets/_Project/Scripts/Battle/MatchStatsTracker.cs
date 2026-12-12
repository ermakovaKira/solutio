using System.Collections.Generic;

namespace Solutio.Battle
{
    /// <summary>День 21. Статистика одного героя стороны «Пользователь» за матч.</summary>
    public sealed class HeroMatchStats
    {
        public int UnitId { get; }
        public string Name { get; }
        public string Role { get; }
        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Assists { get; private set; }

        public HeroMatchStats(int unitId, string name, string role)
        {
            UnitId = unitId;
            Name = name;
            Role = role;
        }

        internal void AddKill() => Kills++;
        internal void AddDeath() => Deaths++;
        internal void AddAssist() => Assists++;
    }

    /// <summary>
    /// Итоговые очки матча (чистый C#): очки за убийства × коэффициент исхода (победа 1.0, поражение 0.5)
    /// плюс бонус за победу, всё × множитель сложности (Послушник 0.5, Страж 1, Инквизитор 1.5, Кошмар 2).
    /// </summary>
    public static class ScoreRules
    {
        public const int WinBonus = 10000;
        public const float LossFactor = 0.5f;

        public static float GetDifficultyMultiplier(Solutio.Settings.AiDifficulty difficulty)
        {
            switch (difficulty)
            {
                case Solutio.Settings.AiDifficulty.Easy:
                    return 0.5f;
                case Solutio.Settings.AiDifficulty.Hard:
                    return 1.5f;
                case Solutio.Settings.AiDifficulty.Nightmare:
                    return 2f;
                default:
                    return 1f;
            }
        }

        public static int GetFinalPoints(int killPoints, bool win, Solutio.Settings.AiDifficulty difficulty)
        {
            float basePoints = win ? killPoints + WinBonus : killPoints * LossFactor;
            return (int)System.Math.Round(basePoints * GetDifficultyMultiplier(difficulty));
        }
    }

    /// <summary>Считает К/С/П и очки матча. Общие счётчики и по каждому герою.</summary>
    public sealed class MatchStatsTracker
    {
        public const float AssistWindow = 5f;

        /// <summary>Минимальная доля максимального ЗДР жертвы, нанесённая за окно, чтобы засчитать помощь.</summary>
        public const float AssistMinShare = 0.1f;

        private struct HitInfo
        {
            public float LastTime;
            public int Damage;
        }

        private readonly Dictionary<int, Dictionary<int, HitInfo>> _hits = new Dictionary<int, Dictionary<int, HitInfo>>(16);
        private readonly Dictionary<int, HeroMatchStats> _heroes = new Dictionary<int, HeroMatchStats>(8);

        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Assists { get; private set; }
        public int Points { get; private set; }

        /// <summary>Статистика героев стороны «Пользователь».</summary>
        public IEnumerable<HeroMatchStats> Heroes => _heroes.Values;

        public void Reset()
        {
            _hits.Clear();
            _heroes.Clear();
            Kills = 0;
            Deaths = 0;
            Assists = 0;
            Points = 0;
        }

        /// <summary>Возвращает (создаёт при необходимости) статистику героя пользователя.</summary>
        public HeroMatchStats GetOrAdd(BattleUnit unit)
        {
            if (!_heroes.TryGetValue(unit.Id, out HeroMatchStats stats))
            {
                stats = new HeroMatchStats(unit.Id, unit.Name, unit.Role.ToString());
                _heroes.Add(unit.Id, stats);
            }

            return stats;
        }

        /// <summary>Удар: копим урон героя по герою другой стороны в пределах окна помощи.</summary>
        public void RecordDamage(BattleUnit attacker, BattleUnit target, int damage, float time)
        {
            if (attacker == null || target == null
                || attacker.Kind != BattleUnitKind.Hero || target.Kind != BattleUnitKind.Hero
                || attacker.Side == target.Side)
            {
                return;
            }

            if (!_hits.TryGetValue(target.Id, out Dictionary<int, HitInfo> byAttacker))
            {
                byAttacker = new Dictionary<int, HitInfo>(8);
                _hits.Add(target.Id, byAttacker);
            }

            byAttacker.TryGetValue(attacker.Id, out HitInfo info);
            if (time - info.LastTime > AssistWindow)
            {
                info.Damage = 0;
            }

            info.Damage += damage;
            info.LastTime = time;
            byAttacker[attacker.Id] = info;
            if (attacker.Side == BattleSide.User)
            {
                GetOrAdd(attacker);
            }
        }

        /// <summary>Гибель единицы (вызывать после RecordDamage последнего удара).</summary>
        public void RecordDeath(BattleUnit victim, BattleUnit killer, float time)
        {
            if (victim == null)
            {
                return;
            }

            if (victim.Kind == BattleUnitKind.Hero && victim.Side == BattleSide.User)
            {
                Deaths++;
                GetOrAdd(victim).AddDeath();
            }

            if (killer != null && killer.Side == BattleSide.User && victim.Side == BattleSide.Ai)
            {
                Points += GoldRules.GetReward(victim.Kind);

                if (victim.Kind == BattleUnitKind.Hero)
                {
                    if (killer.Kind == BattleUnitKind.Hero)
                    {
                        Kills++;
                        GetOrAdd(killer).AddKill();
                    }

                    if (_hits.TryGetValue(victim.Id, out Dictionary<int, HitInfo> byAttacker))
                    {
                        float minDamage = victim.MaxHp * AssistMinShare;
                        foreach (KeyValuePair<int, HitInfo> hit in byAttacker)
                        {
                            if (hit.Key != killer.Id && time - hit.Value.LastTime <= AssistWindow && hit.Value.Damage >= minDamage)
                            {
                                Assists++;
                                if (_heroes.TryGetValue(hit.Key, out HeroMatchStats helper))
                                {
                                    helper.AddAssist();
                                }
                            }
                        }
                    }
                }
            }

            _hits.Remove(victim.Id);
        }
    }
}
