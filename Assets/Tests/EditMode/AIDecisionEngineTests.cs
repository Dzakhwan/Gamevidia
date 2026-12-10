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

            foreach (AIDifficulty diff in new[] { AIDifficulty.Easy, AIDifficulty.Medium, AIDifficulty.Hard, AIDifficulty.Boss })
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

            // With EndlessIntensity = 1f on an already-trained engine, Rock exploitation remains sharp.
            int endlessRockPicks = 0;
            for (int i = 0; i < 10; i++)
            {
                if (engineCounter.ChooseAction(new AIDecisionContext(AIDifficulty.Boss, playerActions, aiActions, AIDecisionContext.AllActionsMask, false, 1.0f), rng1) == ActionType.Rock)
                {
                    endlessRockPicks++;
                }
            }
            Assert.GreaterOrEqual(endlessRockPicks, 8);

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

        [Test]
        public void ClashAiSimulator_EasyNeverTriggersCounterSurgesAgainstLeadingPlayer()
        {
            var sim = new ClashAiSimulator();
            var rng = new SystemRandomProvider(42);
            sim.Begin(AIDifficulty.Easy, durationSeconds: 5f, baseTargetInputs: 12, maxValidInputs: 0, rng);

            int total = RunSimulation(sim, duration: 5f, playerScoreProvider: _ => 50, rng);

            Assert.AreEqual(12, total);
            Assert.IsFalse(sim.IsCounterBursting);
        }

        [Test]
        public void ClashAiSimulator_MediumOpensFastAndFiresMildSurgeWhenBehind()
        {
            var sim = new ClashAiSimulator();
            var rng = new SystemRandomProvider(42);
            sim.Begin(AIDifficulty.Medium, durationSeconds: 5f, baseTargetInputs: 18, maxValidInputs: 0, rng);

            int openingTaps = RunSimulationRange(sim, startTime: 0f, endTime: 1.0f, playerScoreProvider: _ => 5, rng);
            int restTaps = RunSimulationRange(sim, startTime: 1.0f, endTime: 5.0f, playerScoreProvider: _ => 45, rng);
            int total = openingTaps + restTaps;

            Assert.GreaterOrEqual(openingTaps, 4, "Medium should pressure early with its opening flurry.");
            Assert.Greater(total, 18);
            Assert.LessOrEqual(total, 20);
        }

        [Test]
        public void ClashAiSimulator_HardCounterSurgesOnlyWhenTrailing()
        {
            var trailingSim = new ClashAiSimulator();
            trailingSim.Begin(AIDifficulty.Hard, durationSeconds: 5f, baseTargetInputs: 22, maxValidInputs: 0, new SystemRandomProvider(7));
            int trailingTotal = RunSimulation(trailingSim, duration: 5f, playerScoreProvider: t => t >= 1f ? 60 : 0, new SystemRandomProvider(7));

            var leadingSim = new ClashAiSimulator();
            leadingSim.Begin(AIDifficulty.Hard, durationSeconds: 5f, baseTargetInputs: 22, maxValidInputs: 0, new SystemRandomProvider(7));
            int leadingTotal = RunSimulation(leadingSim, duration: 5f, playerScoreProvider: _ => 0, new SystemRandomProvider(7));

            Assert.Greater(trailingTotal, 22);
            Assert.LessOrEqual(trailingTotal, 27);
            Assert.AreEqual(22, leadingTotal);
        }

        [Test]
        public void ClashAiSimulator_BossUnleashesOverdriveAndFinalRushAndRespectsCap()
        {
            var bossSim = new ClashAiSimulator();
            var rng = new SystemRandomProvider(99);
            bossSim.Begin(AIDifficulty.Boss, durationSeconds: 5f, baseTargetInputs: 26, maxValidInputs: 0, rng);

            int beforeRush = RunSimulationRange(bossSim, 0f, 3.6f, playerScoreProvider: t => t >= 1f ? 80 : 0, rng);
            int finalRush = RunSimulationRange(bossSim, 3.6f, 5.0f, playerScoreProvider: _ => 80, rng);

            Assert.GreaterOrEqual(finalRush, 6, "Boss Final Rush should pressure aggressively in the closing 1.4s.");
            Assert.GreaterOrEqual(beforeRush + finalRush, 31);
            Assert.LessOrEqual(beforeRush + finalRush, 33);

            var cappedSim = new ClashAiSimulator();
            var capRng = new SystemRandomProvider(99);
            cappedSim.Begin(AIDifficulty.Boss, durationSeconds: 5f, baseTargetInputs: 26, maxValidInputs: 20, capRng);
            int cappedTotal = RunSimulation(cappedSim, duration: 5f, playerScoreProvider: _ => 80, capRng);
            Assert.AreEqual(20, cappedTotal);
        }

        private static int RunSimulation(ClashAiSimulator sim, float duration, System.Func<float, int> playerScoreProvider, IRandomProvider rng)
        {
            return RunSimulationRange(sim, 0f, duration, playerScoreProvider, rng);
        }

        private static int RunSimulationRange(ClashAiSimulator sim, float startTime, float endTime, System.Func<float, int> playerScoreProvider, IRandomProvider rng)
        {
            int total = 0;
            const float step = 0.016f;
            for (float t = startTime + step; t <= endTime + 0.0001f; t += step)
            {
                float elapsed = System.Math.Min(t, endTime);
                total += sim.Advance(elapsed, playerScoreProvider(elapsed), sim.EmittedInputs, rng);
            }
            return total;
        }
    }
}
