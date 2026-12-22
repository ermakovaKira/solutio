using NUnit.Framework;
using Solutio.Battle;
using Solutio.Heroes;
using Solutio.Settings;

namespace Solutio.Tests
{
    public sealed class AiLaneChoiceTests
    {
        private static readonly int[] Empty = { 0, 0, 0, 0 };

        [Test]
        public void IdealLane_MapsRolesToLanes()
        {
            Assert.AreEqual(LaneId.Bot, AiLaneChooser.IdealLane(HeroRole.Carry));
            Assert.AreEqual(LaneId.Top, AiLaneChooser.IdealLane(HeroRole.Tank));
            Assert.AreEqual(LaneId.Mid, AiLaneChooser.IdealLane(HeroRole.Support));
        }

        [Test]
        public void Easy_AlwaysReturnsNull()
        {
            LaneId? lane = AiLaneChooser.Choose(AiDifficulty.Easy, 1f, HeroRole.Carry, Empty, false, false, 0.0);
            Assert.IsNull(lane);
        }

        [Test]
        public void Normal_UsesRoleLaneWhenRollPasses()
        {
            // RoleLaneAdherence Normal = 0.60: бросок 0.10 < 0.60 — выбор по роли
            LaneId? lane = AiLaneChooser.Choose(AiDifficulty.Normal, 0.60f, HeroRole.Carry, Empty, false, false, 0.10);
            Assert.AreEqual(LaneId.Bot, lane);
        }

        [Test]
        public void Normal_FallsBackToRandomWhenRollFails()
        {
            LaneId? lane = AiLaneChooser.Choose(AiDifficulty.Normal, 0.60f, HeroRole.Carry, Empty, false, false, 0.90);
            Assert.IsNull(lane);
        }

        [Test]
        public void Normal_DoesNotBalanceLanes()
        {
            // На Normal перегрузку не учитываем: керри всё равно на Bot
            int[] counts = { 0, 0, 3, 0 };
            LaneId? lane = AiLaneChooser.Choose(AiDifficulty.Normal, 0.60f, HeroRole.Carry, counts, false, false, 0.0);
            Assert.AreEqual(LaneId.Bot, lane);
        }

        [Test]
        public void Hard_MovesOverloadedRoleToLeastLoadedLane()
        {
            // Bot уже занят двумя героями — керри уходит на наименее загруженную (Top, при равенстве Top раньше Mid)
            int[] counts = { 1, 3, 2, 0 };
            LaneId? lane = AiLaneChooser.Choose(AiDifficulty.Hard, 0.70f, HeroRole.Carry, counts, false, false, 0.0);
            Assert.AreEqual(LaneId.Top, lane);
        }

        [Test]
        public void Hard_KeepsIdealLaneWhenNotOverloaded()
        {
            int[] counts = { 0, 0, 1, 0 };
            LaneId? lane = AiLaneChooser.Choose(AiDifficulty.Hard, 0.70f, HeroRole.Carry, counts, false, false, 0.0);
            Assert.AreEqual(LaneId.Bot, lane);
        }

        [Test]
        public void Nightmare_UsesMidAltOnlyWithForkAndMidTank()
        {
            LaneId? withTank = AiLaneChooser.Choose(AiDifficulty.Nightmare, 0.90f, HeroRole.Support, Empty, true, true, 0.0);
            LaneId? noTank = AiLaneChooser.Choose(AiDifficulty.Nightmare, 0.90f, HeroRole.Support, Empty, false, true, 0.0);
            LaneId? noFork = AiLaneChooser.Choose(AiDifficulty.Nightmare, 0.90f, HeroRole.Support, Empty, true, false, 0.0);

            Assert.AreEqual(LaneId.MidAlt, withTank);
            Assert.AreEqual(LaneId.Mid, noTank);
            Assert.AreEqual(LaneId.Mid, noFork);
        }

        [Test]
        public void Choose_ThrowsOnNullCounts()
        {
            Assert.Throws<System.ArgumentNullException>(() =>
                AiLaneChooser.Choose(AiDifficulty.Hard, 0.7f, HeroRole.Tank, null, false, false, 0.0));
        }
    }
}
