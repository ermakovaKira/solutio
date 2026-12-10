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

    /// <summary>Считает К/С/П и очки матча. Общие счётчики и по каждому герою.</summary>
    public sealed class MatchStatsTracker
    {
        public const float AssistWindow = 5f;

        private readonly Dictionary<int, Dictionary<int, float>> _hits = new Dictionary<int, Dictionary<int, float>>(16);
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

        /// <summary>Удар: запоминаем только удары героя по герою другой стороны.</summary>
        public void RecordDamage(BattleUnit attacker, BattleUnit target, float time)
        {
            if (attacker == null || target == null
                || attacker.Kind != BattleUnitKind.Hero || target.Kind != BattleUnitKind.Hero
                || attacker.Side == target.Side)
            {
                return;
            }

            if (!_hits.TryGetValue(target.Id, out Dictionary<int, float> byAttacker))
            {
                byAttacker = new Dictionary<int, float>(8);
                _hits.Add(target.Id, byAttacker);
            }

            byAttacker[attacker.Id] = time;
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

                    if (_hits.TryGetValue(victim.Id, out Dictionary<int, float> byAttacker))
                    {
                        foreach (KeyValuePair<int, float> hit in byAttacker)
                        {
                            if (hit.Key != killer.Id && time - hit.Value <= AssistWindow)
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
