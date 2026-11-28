using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class AIDecisionEngineTests
    {
        [Test]
        public void ChooseAction_AllDifficulties_ReturnValidActions()
        {
            var engine = new AIDecisionEngine();
            var rng = new SystemRandomProvider(123);

            engine.ObservePlayerAction(ActionType.Rock);
            engine.ObservePlayerAction(ActionType.Rock);
            engine.ObservePlayerAction(ActionType.Rock);

            foreach (AIDifficulty diff in new[] { AIDifficulty.Easy, AIDifficulty.Medium, AIDifficulty.Hard })
            {
                for (int i = 0; i < 20; i++)
                {
                    ActionType choice = engine.ChooseAction(diff, rng);
                    Assert.IsTrue(
                        choice == ActionType.Rock || choice == ActionType.Paper || choice == ActionType.Scissors);
                }
            }
        }

        [Test]
        public void GenerateSimulatedRawInputs_StaysWithinConfiguredRange()
        {
            var engine = new AIDecisionEngine();
            var rng = new SystemRandomProvider(99);

            for (int i = 0; i < 50; i++)
            {
                int val = engine.GenerateSimulatedRawInputs(9, 12, rng);
                Assert.GreaterOrEqual(val, 9);
                Assert.LessOrEqual(val, 12);
            }
        }
    }
}
