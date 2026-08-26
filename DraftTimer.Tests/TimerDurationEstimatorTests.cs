using DraftTimer;
using Xunit;

namespace DraftTimer.Tests
{
    public class TimerDurationEstimatorTests
    {
        [Fact]
        public void EstimateTotalSeconds_ShouldIncludeSessionAndPackPadding()
        {
            TimerSettings settings = CreateSettings(cardCount: 1);

            string sessionIntro = "これより、ドラフトの音声案内を開始します。" +
                                  "このドラフトでは、1パック1枚、" +
                                  "一人当たり1パック使用します。";
            string packIntro = "1パック目のピックを開始します。パックを開封してください。";
            double expected =
                EstimateSpeechTime(sessionIntro) + 2.0 +
                EstimateSpeechTime(packIntro) + 2.0 +
                EstimateSpeechTime("最後のカードはそのまま受け取ってください") +
                EstimateSpeechTime("ドラフトのピックが終了しました") +
                EstimateSpeechTime("以上で、音声案内を終了します。");

            Assert.Equal(expected, TimerDurationEstimator.EstimateTotalSeconds(settings), 10);
        }

        [Fact]
        public void EquivalentCountdownModes_ShouldHaveSameEstimate()
        {
            TimerSettings fixedSettings = CreateSettings(cardCount: 3);
            fixedSettings.CountType = CountType.Fixed;
            fixedSettings.FixedSeconds = 10;

            TimerSettings perCardSettings = fixedSettings.Clone();
            perCardSettings.CountType = CountType.PerCard;
            perCardSettings.PerCardSeconds = new List<int> { 10, 10, 10 };

            TimerSettings stepSettings = fixedSettings.Clone();
            stepSettings.CountType = CountType.Step;
            stepSettings.BaseSeconds = 10;
            stepSettings.StepDecrease = 0;

            double fixedEstimate = TimerDurationEstimator.EstimateTotalSeconds(fixedSettings);

            Assert.Equal(fixedEstimate, TimerDurationEstimator.EstimateTotalSeconds(perCardSettings), 10);
            Assert.Equal(fixedEstimate, TimerDurationEstimator.EstimateTotalSeconds(stepSettings), 10);
        }

        [Fact]
        public void PackInterval_AfterLastPack_ShouldNotBeIncluded()
        {
            TimerSettings withoutInterval = CreateSettings(cardCount: 3);
            TimerSettings withUnusedInterval = withoutInterval.Clone();
            withUnusedInterval.PackIntervals = new List<int> { 600 };

            Assert.Equal(
                TimerDurationEstimator.EstimateTotalSeconds(withoutInterval),
                TimerDurationEstimator.EstimateTotalSeconds(withUnusedInterval),
                10);
        }

        [Fact]
        public void DeckBuild_ShouldAddCountdownAnnouncementsAndPadding()
        {
            TimerSettings withoutDeckBuild = CreateSettings(cardCount: 3);
            TimerSettings withDeckBuild = withoutDeckBuild.Clone();
            withDeckBuild.DeckBuildSeconds = 60;

            double expectedIncrease =
                EstimateSpeechTime("デッキ構築を開始します。制限時間1分です。スタート！") +
                60 +
                EstimateSpeechTime("デッキ構築の時間が終了しました") +
                2.0;
            double actualIncrease =
                TimerDurationEstimator.EstimateTotalSeconds(withDeckBuild) -
                TimerDurationEstimator.EstimateTotalSeconds(withoutDeckBuild);

            Assert.Equal(expectedIncrease, actualIncrease, 10);
        }

        [Fact]
        public void EstimateTotalMinutes_ShouldRoundSecondsUp()
        {
            TimerSettings settings = CreateSettings(cardCount: 15);
            double seconds = TimerDurationEstimator.EstimateTotalSeconds(settings);

            Assert.Equal(
                (int)Math.Ceiling(seconds / 60.0),
                TimerDurationEstimator.EstimateTotalMinutes(settings));
        }

        private static TimerSettings CreateSettings(int cardCount)
        {
            return new TimerSettings
            {
                TimerName = "テスト",
                PackCount = 1,
                CardCount = cardCount,
                PackIntervals = new List<int>(),
                DeckBuildSeconds = 0,
                CountType = CountType.Fixed,
                FixedSeconds = 10,
                PerCardSeconds = new List<int>(),
                BaseSeconds = 10,
                StepDecrease = 0,
                CardsPerPick = 1
            };
        }

        private static double EstimateSpeechTime(string text) => text.Length * 0.1;
    }
}
