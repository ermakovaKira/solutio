using System;
using System.Collections.Generic;
using NUnit.Framework;
using Solutio.Draft;
using Solutio.Heroes;

namespace Solutio.Tests
{
    public sealed class DraftStateTests
    {
        private static List<HeroRecord> Pool(int count = DraftSequence.RequiredHeroCount)
        {
            List<HeroRecord> heroes = new List<HeroRecord>();
            for (int i = 1; i <= count; i++)
            {
                heroes.Add(new HeroRecord(i, "Герой" + i, HeroRole.Tank, 10, 5, 100));
            }

            return heroes;
        }

        private static DraftSide OtherSide(DraftSide side)
        {
            return side == DraftSide.User ? DraftSide.Ai : DraftSide.User;
        }

        [Test]
        public void Constructor_NullPool_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new DraftState(null));
        }

        [Test]
        public void Constructor_TooFewHeroes_Throws()
        {
            Assert.Throws<ArgumentException>(() => new DraftState(Pool(DraftSequence.RequiredHeroCount - 1)));
        }

        [Test]
        public void Constructor_DuplicateIds_Throws()
        {
            List<HeroRecord> heroes = Pool();
            heroes[15] = new HeroRecord(1, "Дубль", HeroRole.Tank, 10, 5, 100);

            Assert.Throws<ArgumentException>(() => new DraftState(heroes));
        }

        [Test]
        public void NewDraft_StartsAtFirstStepWithFullPool()
        {
            DraftState state = new DraftState(Pool());

            Assert.AreEqual(0, state.CurrentStepIndex);
            Assert.AreEqual(DraftSequence.RequiredHeroCount, state.AvailableCount);
            Assert.IsFalse(state.IsComplete);
        }

        [Test]
        public void Validate_WrongSide_ReturnsWrongSide()
        {
            DraftState state = new DraftState(Pool());
            DraftSide current = state.CurrentStep.Side;

            Assert.AreEqual(DraftApplyResult.WrongSide, state.Validate(OtherSide(current), 1));
        }

        [Test]
        public void Validate_UnknownHero_ReturnsUnknownHero()
        {
            DraftState state = new DraftState(Pool());

            Assert.AreEqual(DraftApplyResult.UnknownHero, state.Validate(state.CurrentStep.Side, 999));
        }

        [Test]
        public void TryApply_ValidHero_MarksHeroTakenAndAdvances()
        {
            DraftState state = new DraftState(Pool());
            DraftSide side = state.CurrentStep.Side;

            DraftApplyResult result = state.TryApply(side, 1, DraftResolution.UserChoice, out DraftActionRecord record);

            Assert.AreEqual(DraftApplyResult.Applied, result);
            Assert.AreEqual(1, record.Hero.Id);
            Assert.AreEqual(1, state.CurrentStepIndex);
            Assert.IsFalse(state.IsHeroAvailable(1));
            Assert.AreEqual(DraftSequence.RequiredHeroCount - 1, state.AvailableCount);
        }

        [Test]
        public void TryApply_SameHeroTwice_ReturnsHeroUnavailable()
        {
            DraftState state = new DraftState(Pool());
            state.TryApply(state.CurrentStep.Side, 1, DraftResolution.UserChoice, out _);

            Assert.AreEqual(DraftApplyResult.HeroUnavailable, state.Validate(state.CurrentStep.Side, 1));
        }

        [Test]
        public void TryApply_AutoPickOnBanStep_ReturnsWrongActionType()
        {
            DraftState state = new DraftState(Pool());
            Assert.AreEqual(DraftActionType.Ban, state.CurrentStep.Action, "Первый шаг драфта должен быть баном.");

            DraftApplyResult result = state.TryApply(state.CurrentStep.Side, 1, DraftResolution.AutoPick, out _);

            Assert.AreEqual(DraftApplyResult.WrongActionType, result);
            Assert.AreEqual(0, state.CurrentStepIndex);
        }

        [Test]
        public void ForfeitBan_OnBanStep_ProducesEmptyRecordAndAdvances()
        {
            DraftState state = new DraftState(Pool());

            DraftApplyResult result = state.ForfeitBan(state.CurrentStep.Side, out DraftActionRecord record);

            Assert.AreEqual(DraftApplyResult.Applied, result);
            Assert.IsTrue(record.IsEmpty);
            Assert.AreEqual(1, state.CurrentStepIndex);
            Assert.AreEqual(DraftSequence.RequiredHeroCount, state.AvailableCount);
        }

        [Test]
        public void ForfeitBan_OnPickStep_ReturnsWrongActionType()
        {
            DraftState state = new DraftState(Pool());
            // Первые четыре шага — баны; пятый шаг — пик.
            for (int i = 0; i < 4; i++)
            {
                state.ForfeitBan(state.CurrentStep.Side, out _);
            }

            Assert.AreEqual(DraftActionType.Pick, state.CurrentStep.Action);
            DraftApplyResult result = state.ForfeitBan(state.CurrentStep.Side, out _);

            Assert.AreEqual(DraftApplyResult.WrongActionType, result);
        }

        [Test]
        public void FullDraft_BuildsTeamsBansAndHistory()
        {
            DraftState state = new DraftState(Pool());
            List<HeroRecord> heroes = Pool();

            for (int i = 0; i < DraftSequence.TotalSteps; i++)
            {
                DraftApplyResult result = state.TryApply(state.CurrentStep.Side, heroes[i].Id, DraftResolution.UserChoice, out _);
                Assert.AreEqual(DraftApplyResult.Applied, result, "Шаг " + i);
            }

            Assert.IsTrue(state.IsComplete);
            Assert.AreEqual(DraftApplyResult.DraftComplete, state.Validate(DraftSide.User, 1));

            DraftResult draft = state.BuildResult();
            Assert.AreEqual(DraftSequence.TeamSize, draft.UserTeam.Count);
            Assert.AreEqual(DraftSequence.TeamSize, draft.AiTeam.Count);
            Assert.AreEqual(DraftSequence.BansPerSide, draft.UserBans.Count);
            Assert.AreEqual(DraftSequence.BansPerSide, draft.AiBans.Count);
            Assert.AreEqual(DraftSequence.TotalSteps, draft.History.Count);
        }
    }
}
