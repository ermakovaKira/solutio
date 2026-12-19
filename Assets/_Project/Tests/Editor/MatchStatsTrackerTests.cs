using System.Collections.Generic;
using NUnit.Framework;
using Solutio.Battle;
using Solutio.Equipment;
using Solutio.Heroes;
using UnityEngine;

namespace Solutio.Tests
{
    public sealed class MatchStatsTrackerTests
    {
        private static readonly HeroCombatStats Stats = new HeroCombatStats(10, 5, 100, 0, 0, 0);

        private static BattleUnit Hero(int id, BattleSide side)
        {
            HeroRecord record = new HeroRecord(id, "Герой" + id, HeroRole.Carry, 10, 5, 100);
            return BattleUnit.CreateHero(id, record, Stats, side, LaneId.Mid);
        }

        private static BattleUnit Creep(int id, BattleSide side)
        {
            return BattleUnit.CreateCreep(id, side, LaneId.Mid, CreepType.Melee, 1f);
        }

        private static int MinAssistDamage(BattleUnit victim)
        {
            return Mathf.CeilToInt(victim.MaxHp * MatchStatsTracker.AssistMinShare);
        }

        private static int AssistsOf(MatchStatsTracker tracker, int unitId)
        {
            foreach (HeroMatchStats stats in tracker.Heroes)
            {
                if (stats.UnitId == unitId)
                {
                    return stats.Assists;
                }
            }

            return -1;
        }

        [Test]
        public void RecordDeath_EnemyHeroByUserHero_CountsKillAndHeroReward()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();
            BattleUnit killer = Hero(1, BattleSide.User);
            BattleUnit victim = Hero(2, BattleSide.Ai);

            tracker.RecordDeath(victim, killer, 1f);

            Assert.AreEqual(1, tracker.Kills);
            Assert.AreEqual(GoldRules.HeroReward, tracker.Points);
            Assert.AreEqual(0, tracker.Deaths);
        }

        [Test]
        public void RecordDeath_EnemyCreep_AddsCreepRewardWithoutKill()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();

            tracker.RecordDeath(Creep(1, BattleSide.Ai), Hero(2, BattleSide.User), 1f);

            Assert.AreEqual(0, tracker.Kills);
            Assert.AreEqual(GoldRules.CreepReward, tracker.Points);
        }

        [Test]
        public void RecordDeath_UserHeroDies_CountsDeathWithoutPoints()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();

            tracker.RecordDeath(Hero(1, BattleSide.User), Hero(2, BattleSide.Ai), 1f);

            Assert.AreEqual(1, tracker.Deaths);
            Assert.AreEqual(0, tracker.Points);
        }

        [Test]
        public void Assist_DamageAtThresholdWithinWindow_IsCounted()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();
            BattleUnit killer = Hero(1, BattleSide.User);
            BattleUnit helper = Hero(2, BattleSide.User);
            BattleUnit victim = Hero(10, BattleSide.Ai);

            tracker.RecordDamage(helper, victim, MinAssistDamage(victim), 0f);
            tracker.RecordDeath(victim, killer, 3f);

            Assert.AreEqual(1, tracker.Assists);
            Assert.AreEqual(1, AssistsOf(tracker, helper.Id));
            Assert.AreEqual(0, AssistsOf(tracker, killer.Id));
        }

        [Test]
        public void Assist_DamageBelowThreshold_IsNotCounted()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();
            BattleUnit victim = Hero(10, BattleSide.Ai);
            int belowThreshold = MinAssistDamage(victim) - 1;
            Assert.Greater(belowThreshold, 0, "Порог помощи должен быть больше нуля для этого теста.");

            tracker.RecordDamage(Hero(2, BattleSide.User), victim, belowThreshold, 0f);
            tracker.RecordDeath(victim, Hero(1, BattleSide.User), 3f);

            Assert.AreEqual(0, tracker.Assists);
        }

        [Test]
        public void Assist_DamageOutsideWindow_IsNotCounted()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();
            BattleUnit victim = Hero(10, BattleSide.Ai);

            tracker.RecordDamage(Hero(2, BattleSide.User), victim, MinAssistDamage(victim), 0f);
            tracker.RecordDeath(victim, Hero(1, BattleSide.User), MatchStatsTracker.AssistWindow + 1f);

            Assert.AreEqual(0, tracker.Assists);
        }

        [Test]
        public void Assist_KillerOwnDamage_IsNotAnAssist()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();
            BattleUnit killer = Hero(1, BattleSide.User);
            BattleUnit victim = Hero(10, BattleSide.Ai);

            tracker.RecordDamage(killer, victim, 1000, 0f);
            tracker.RecordDeath(victim, killer, 1f);

            Assert.AreEqual(0, tracker.Assists);
            Assert.AreEqual(1, tracker.Kills);
        }

        [Test]
        public void RecordDamage_SameSide_IsIgnored()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();

            tracker.RecordDamage(Hero(2, BattleSide.User), Hero(3, BattleSide.User), 500, 0f);

            Assert.IsEmpty(tracker.Heroes);
        }

        [Test]
        public void Reset_ClearsAllCountersAndHeroes()
        {
            MatchStatsTracker tracker = new MatchStatsTracker();
            BattleUnit victim = Hero(10, BattleSide.Ai);
            tracker.RecordDamage(Hero(2, BattleSide.User), victim, MinAssistDamage(victim), 0f);
            tracker.RecordDeath(victim, Hero(1, BattleSide.User), 1f);

            tracker.Reset();

            Assert.AreEqual(0, tracker.Kills);
            Assert.AreEqual(0, tracker.Deaths);
            Assert.AreEqual(0, tracker.Assists);
            Assert.AreEqual(0, tracker.Points);
            Assert.IsEmpty(tracker.Heroes);
        }
    }
}
