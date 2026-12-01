using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Logic.AI;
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

        [Test]
        public void HardAI_AdaptsToRepeatingCyclePattern_BeatsRandomBaseline()
        {
            var engine = new AIDecisionEngine();
            var rng = new SystemRandomProvider(7);

            int aiWins = 0;
            int playerWins = 0;

            for (int round = 0; round < 30; round++)
            {
                ActionType playerAction = (ActionType)(round % 3);
                ActionType aiAction = engine.ChooseAction(new AIDecisionContext(AIDifficulty.Hard), rng);
                MatchOutcome outcome = RPSResolver.Resolve(playerAction, 1, aiAction, 1);

                if (outcome == MatchOutcome.AIWin) aiWins++;
                else if (outcome == MatchOutcome.PlayerWin) playerWins++;

                engine.ObserveRoundResult(playerAction, aiAction, outcome);
            }

            Assert.Greater(aiWins, playerWins);
            Assert.GreaterOrEqual(aiWins, 15);
        }

        [Test]
        public void HardAI_AdaptsToWinStayLoseShiftPlayer_LearnsCounter()
        {
            var engine = new AIDecisionEngine();
            var rng = new SystemRandomProvider(2026);

            int aiWins = 0;
            int playerWins = 0;
            ActionType lastPlayer = ActionType.Rock;
            MatchOutcome lastOutcome = MatchOutcome.Draw;

            for (int round = 0; round < 30; round++)
            {
                ActionType playerAction = round == 0
                    ? ActionType.Rock
                    : lastOutcome == MatchOutcome.PlayerWin
                        ? lastPlayer
                        : (ActionType)(((int)lastPlayer + 1) % 3);

                ActionType aiAction = engine.ChooseAction(new AIDecisionContext(AIDifficulty.Hard), rng);
                MatchOutcome outcome = RPSResolver.Resolve(playerAction, 1, aiAction, 1);

                if (outcome == MatchOutcome.AIWin) aiWins++;
                else if (outcome == MatchOutcome.PlayerWin) playerWins++;

                engine.ObserveRoundResult(playerAction, aiAction, outcome);
                lastPlayer = playerAction;
                lastOutcome = outcome;
            }

            Assert.Greater(aiWins, playerWins);
            Assert.GreaterOrEqual(aiWins, 14);
        }

        [Test]
        public void HardAI_AdaptsWhenPlayerSwitchesStrategyMidMatch()
        {
            var engine = new AIDecisionEngine();
            var rng = new SystemRandomProvider(314);

            // Phase 1: 20 rounds of Rock spam.
            for (int round = 0; round < 20; round++)
            {
                ActionType playerAction = ActionType.Rock;
                ActionType aiAction = engine.ChooseAction(new AIDecisionContext(AIDifficulty.Hard), rng);
                MatchOutcome outcome = RPSResolver.Resolve(playerAction, 1, aiAction, 1);
                engine.ObserveRoundResult(playerAction, aiAction, outcome);
            }

            // Phase 2: Player abruptly switches to Scissors spam for 25 rounds.
            int final15AiWins = 0;
            for (int round = 0; round < 25; round++)
            {
                ActionType playerAction = ActionType.Scissors;
                ActionType aiAction = engine.ChooseAction(new AIDecisionContext(AIDifficulty.Hard), rng);
                MatchOutcome outcome = RPSResolver.Resolve(playerAction, 1, aiAction, 1);
                engine.ObserveRoundResult(playerAction, aiAction, outcome);

                if (round >= 10 && outcome == MatchOutcome.AIWin)
                {
                    final15AiWins++;
                }
            }

            Assert.GreaterOrEqual(final15AiWins, 10);
            Assert.AreEqual(ActionType.Scissors, engine.LastTelemetry.PredictedPlayerAction);
        }

        [Test]
        public void HardAI_LevelAwareUtility_RespectsStandardCounterAndFavorsUpgradedMirror()
        {
            var playerActions = new ActionSet(1, 1, 1);
            var aiActions = new ActionSet(1, 3, 3); // Paper Lv.3 and Scissors Lv.3

            // 1) Against pure Scissors spam, standard counter (Rock) must still win out over Scissors Lv.3 Clash.
            var engineCounter = new AIDecisionEngine();
            var rng1 = new SystemRandomProvider(11);
            for (int i = 0; i < 12; i++)
            {
                ActionType ai = engineCounter.ChooseAction(new AIDecisionContext(AIDifficulty.Hard, playerActions, aiActions), rng1);
                engineCounter.ObserveRoundResult(ActionType.Scissors, ai, RPSResolver.Resolve(ActionType.Scissors, 1, ai, aiActions.GetLevel(ai)), aiActions.GetLevel(ai) - 1);
            }
            int rockPicks = 0;
            for (int i = 0; i < 10; i++)
            {
                if (engineCounter.ChooseAction(new AIDecisionContext(AIDifficulty.Hard, playerActions, aiActions), rng1) == ActionType.Rock)
                {
                    rockPicks++;
                }
            }
            Assert.GreaterOrEqual(rockPicks, 7);

            // 2) Against 50/50 Rock & Paper mix, AI with Paper Lv.3 strongly favors Paper (beats Rock + Lv.3 Clash vs Paper).
            var engineMix = new AIDecisionEngine();
            var rng2 = new SystemRandomProvider(77);
            var botRng = new SystemRandomProvider(88);
            int paperPicks = 0;
            for (int i = 0; i < 30; i++)
            {
                ActionType playerAction = botRng.NextInt(0, 2) == 0 ? ActionType.Rock : ActionType.Paper;
                ActionType ai = engineMix.ChooseAction(new AIDecisionContext(AIDifficulty.Hard, playerActions, aiActions), rng2);
                if (i >= 10 && ai == ActionType.Paper) paperPicks++;
                MatchOutcome outcome = RPSResolver.Resolve(playerAction, 1, ai, aiActions.GetLevel(ai));
                engineMix.ObserveRoundResult(playerAction, ai, outcome, aiActions.GetLevel(ai) - 1);
            }
            Assert.GreaterOrEqual(paperPicks, 14);
        }
    }
}
