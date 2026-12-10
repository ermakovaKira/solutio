using System.Collections.Generic;

namespace Solutio.Battle
{
    /// <summary>
    /// День 20. Статистика матча для стороны «Пользователь» (чистый C#, под NUnit):
    /// убийства героев, гибели героев, помощь и очки (золото по GoldRules за всё убитое пользователем).
    /// Помощь: герой пользователя ударил вражеского героя не позже AssistWindow секунд до его гибели и не добил его сам.
    /// </summary>
    public sealed class MatchStatsTracker
    {
        public const float AssistWindow = 5f;

        private readonly Dictionary<int, Dictionary<int, float>> _hits = new Dictionary<int, Dictionary<int, float>>(16);

        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Assists { get; private set; }
        public int Points { get; private set; }

        public void Reset()
        {
            _hits.Clear();
            Kills = 0;
            Deaths = 0;
            Assists = 0;
            Points = 0;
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
            }

            if (killer != null && killer.Side == BattleSide.User && victim.Side == BattleSide.Ai)
            {
                Points += GoldRules.GetReward(victim.Kind);

                if (victim.Kind == BattleUnitKind.Hero)
                {
                    if (killer.Kind == BattleUnitKind.Hero)
                    {
                        Kills++;
                    }

                    if (_hits.TryGetValue(victim.Id, out Dictionary<int, float> byAttacker))
                    {
                        foreach (KeyValuePair<int, float> hit in byAttacker)
                        {
                            if (hit.Key != killer.Id && time - hit.Value <= AssistWindow)
                            {
                                Assists++;
                            }
                        }
                    }
                }
            }

            _hits.Remove(victim.Id);
        }
    }
}
