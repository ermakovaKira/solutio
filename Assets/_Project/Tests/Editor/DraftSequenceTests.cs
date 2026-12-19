using System;
using NUnit.Framework;
using Solutio.Draft;

namespace Solutio.Tests
{
    public sealed class DraftSequenceTests
    {
        [Test]
        public void TotalSteps_IsTeamPlusBansForBothSides()
        {
            Assert.AreEqual(16, DraftSequence.TotalSteps);
            Assert.AreEqual(DraftSequence.TotalSteps, DraftSequence.RequiredHeroCount);
        }

        [TestCase(-1, false)]
        [TestCase(0, true)]
        [TestCase(15, true)]
        [TestCase(16, false)]
        public void IsValidStepIndex_ChecksBounds(int index, bool expected)
        {
            Assert.AreEqual(expected, DraftSequence.IsValidStepIndex(index));
        }

        [Test]
        public void GetStep_OutOfRange_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DraftSequence.GetStep(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DraftSequence.GetStep(DraftSequence.TotalSteps));
        }

        [Test]
        public void Steps_HaveSequentialIndices()
        {
            for (int i = 0; i < DraftSequence.TotalSteps; i++)
            {
                Assert.AreEqual(i, DraftSequence.GetStep(i).StepIndex);
            }
        }

        [Test]
        public void EachSide_HasThreeBansAndFivePicks()
        {
            foreach (DraftSide side in new[] { DraftSide.User, DraftSide.Ai })
            {
                int bans = 0;
                int picks = 0;
                for (int i = 0; i < DraftSequence.TotalSteps; i++)
                {
                    DraftStep step = DraftSequence.GetStep(i);
                    if (step.Side != side)
                    {
                        continue;
                    }

                    if (step.Action == DraftActionType.Ban)
                    {
                        bans++;
                    }
                    else
                    {
                        picks++;
                    }
                }

                Assert.AreEqual(DraftSequence.BansPerSide, bans, side.ToString());
                Assert.AreEqual(DraftSequence.TeamSize, picks, side.ToString());
            }
        }

        [Test]
        public void SlotIndices_AreSequentialPerSideAndAction()
        {
            int[] banSlots = new int[2];
            int[] pickSlots = new int[2];
            for (int i = 0; i < DraftSequence.TotalSteps; i++)
            {
                DraftStep step = DraftSequence.GetStep(i);
                int side = (int)step.Side;
                int expected = step.Action == DraftActionType.Ban ? banSlots[side]++ : pickSlots[side]++;
                Assert.AreEqual(expected, step.SlotIndex, "Шаг " + i);
            }
        }

        [Test]
        public void Phases_FirstIsZeroLastIsFour()
        {
            Assert.AreEqual(0, DraftSequence.GetStep(0).PhaseIndex);
            Assert.AreEqual(4, DraftSequence.GetStep(DraftSequence.TotalSteps - 1).PhaseIndex);
        }
    }
}
