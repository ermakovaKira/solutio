using NUnit.Framework;
using Solutio.Battle;
using Solutio.Equipment;
using Solutio.Heroes;
using UnityEngine;

namespace Solutio.Tests
{
    public sealed class GoldLedgerTests
    {
        private static readonly HeroCombatStats Stats = new HeroCombatStats(10, 5, 100, 0, 0, 0);

        private static BattleUnit Hero(int id, BattleSide side)
        {
            HeroRecord record = new HeroRecord(id, "Герой" + id, HeroRole.Tank, 10, 5, 100);
            return BattleUnit.CreateHero(id, record, Stats, side, LaneId.Mid);
        }

        private static BattleUnit Creep(int id, BattleSide side)
        {
            return BattleUnit.CreateCreep(id, side, LaneId.Mid, CreepType.Melee, 1f);
        }

        private static BattleUnit Tower(int id, BattleSide side)
        {
            return BattleUnit.CreateStructure(id, "Башня", BattleUnitKind.Tower, side, LaneId.Mid, Vector2.zero, 3f);
        }

        [Test]
        public void GetReward_ByKind_MatchesDesign()
        {
            Assert.AreEqual(GoldRules.CreepReward, GoldRules.GetReward(BattleUnitKind.Creep));
            Assert.AreEqual(GoldRules.HeroReward, GoldRules.GetReward(BattleUnitKind.Hero));
            Assert.AreEqual(0, GoldRules.GetReward(BattleUnitKind.Tower));
            Assert.AreEqual(0, GoldRules.GetReward(BattleUnitKind.Base));
        }

        [Test]
        public void Award_EnemyCreep_GivesCreepRewardToKillerSide()
        {
            GoldLedger ledger = new GoldLedger();
            int reward = ledger.Award(Creep(1, BattleSide.Ai), Hero(2, BattleSide.User));

            Assert.AreEqual(GoldRules.CreepReward, reward);
            Assert.AreEqual(GoldRules.CreepReward, ledger.Get(BattleSide.User));
            Assert.AreEqual(0, ledger.Get(BattleSide.Ai));
        }

        [Test]
        public void Award_EnemyHero_GivesHeroReward()
        {
            GoldLedger ledger = new GoldLedger();
            int reward = ledger.Award(Hero(1, BattleSide.Ai), Hero(2, BattleSide.User));

            Assert.AreEqual(GoldRules.HeroReward, reward);
            Assert.AreEqual(GoldRules.HeroReward, ledger.Get(BattleSide.User));
        }

        [Test]
        public void Award_AiKillsUserCreep_GivesGoldToAi()
        {
            GoldLedger ledger = new GoldLedger();
            ledger.Award(Creep(1, BattleSide.User), Hero(2, BattleSide.Ai));

            Assert.AreEqual(GoldRules.CreepReward, ledger.Get(BattleSide.Ai));
            Assert.AreEqual(0, ledger.Get(BattleSide.User));
        }

        [Test]
        public void Award_Structure_GivesNothing()
        {
            GoldLedger ledger = new GoldLedger();
            int reward = ledger.Award(Tower(1, BattleSide.Ai), Hero(2, BattleSide.User));

            Assert.AreEqual(0, reward);
            Assert.AreEqual(0, ledger.Get(BattleSide.User));
        }

        [Test]
        public void Award_SameSide_GivesNothing()
        {
            GoldLedger ledger = new GoldLedger();
            int reward = ledger.Award(Creep(1, BattleSide.User), Hero(2, BattleSide.User));

            Assert.AreEqual(0, reward);
            Assert.AreEqual(0, ledger.Get(BattleSide.User));
        }

        [Test]
        public void Award_NullArguments_GiveNothing()
        {
            GoldLedger ledger = new GoldLedger();
            Assert.AreEqual(0, ledger.Award(null, Hero(2, BattleSide.User)));
            Assert.AreEqual(0, ledger.Award(Creep(1, BattleSide.Ai), null));
            Assert.AreEqual(0, ledger.Get(BattleSide.User));
        }

        [Test]
        public void Award_RaisesGoldChangedEvent()
        {
            GoldLedger ledger = new GoldLedger();
            BattleSide side = BattleSide.Ai;
            int total = -1;
            int delta = -1;
            ledger.OnGoldChanged += (s, t, d) => { side = s; total = t; delta = d; };

            ledger.Award(Creep(1, BattleSide.Ai), Hero(2, BattleSide.User));

            Assert.AreEqual(BattleSide.User, side);
            Assert.AreEqual(GoldRules.CreepReward, total);
            Assert.AreEqual(GoldRules.CreepReward, delta);
        }

        [Test]
        public void TrySpend_NotEnoughGold_FailsAndKeepsBalance()
        {
            GoldLedger ledger = new GoldLedger();
            ledger.Award(Creep(1, BattleSide.Ai), Hero(2, BattleSide.User));

            Assert.IsFalse(ledger.TrySpend(BattleSide.User, GoldRules.CreepReward + 1));
            Assert.AreEqual(GoldRules.CreepReward, ledger.Get(BattleSide.User));
        }

        [Test]
        public void TrySpend_NegativeAmount_Fails()
        {
            GoldLedger ledger = new GoldLedger();
            Assert.IsFalse(ledger.TrySpend(BattleSide.User, -1));
            Assert.AreEqual(0, ledger.Get(BattleSide.User));
        }

        [Test]
        public void TrySpend_EnoughGold_DeductsAndRaisesEventWithNegativeDelta()
        {
            GoldLedger ledger = new GoldLedger();
            ledger.Award(Hero(1, BattleSide.Ai), Hero(2, BattleSide.User));
            int delta = 0;
            ledger.OnGoldChanged += (s, t, d) => delta = d;

            Assert.IsTrue(ledger.TrySpend(BattleSide.User, 100));

            Assert.AreEqual(GoldRules.HeroReward - 100, ledger.Get(BattleSide.User));
            Assert.AreEqual(-100, delta);
        }

        [Test]
        public void Refund_AddsGold()
        {
            GoldLedger ledger = new GoldLedger();
            ledger.Refund(BattleSide.User, 30);

            Assert.AreEqual(30, ledger.Get(BattleSide.User));
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void Refund_NonPositiveAmount_DoesNothing(int amount)
        {
            GoldLedger ledger = new GoldLedger();
            ledger.Refund(BattleSide.User, amount);

            Assert.AreEqual(0, ledger.Get(BattleSide.User));
        }

        [Test]
        public void Reset_ClearsBothSides()
        {
            GoldLedger ledger = new GoldLedger();
            ledger.Award(Hero(1, BattleSide.Ai), Hero(2, BattleSide.User));
            ledger.Award(Creep(3, BattleSide.User), Hero(4, BattleSide.Ai));

            ledger.Reset();

            Assert.AreEqual(0, ledger.Get(BattleSide.User));
            Assert.AreEqual(0, ledger.Get(BattleSide.Ai));
        }
    }
}
