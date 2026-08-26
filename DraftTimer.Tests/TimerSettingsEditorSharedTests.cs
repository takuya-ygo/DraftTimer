using DraftTimer;
using Xunit;

namespace DraftTimer.Tests
{
    public class TimerSettingsEditorSharedTests
    {
        [Fact]
        public void SelectionOptions_ShouldMatchNormalInputRanges()
        {
            Assert.Equal(Enumerable.Range(1, 50), TimerSettingsEditorShared.CardCountOptions);
            Assert.Equal(Enumerable.Range(1, 10), TimerSettingsEditorShared.PackCountOptions);
            Assert.Equal(Enumerable.Range(1, 5), TimerSettingsEditorShared.CardsPerPickOptions);
            Assert.Equal(Enumerable.Range(0, 61), TimerSettingsEditorShared.DeckBuildMinuteOptions);
        }

        [Fact]
        public void BuildStepPreview_ShouldUseSameRemainingCardCalculationAsTimer()
        {
            string expected = string.Join(
                Environment.NewLine,
                "1ピックの時間（秒）＝減少量×（パックの残枚数－１）＋下駄秒数",
                "1～3枚目（15枚残）38秒",
                "4～6枚目（12枚残）32秒",
                "7～9枚目（9枚残）26秒",
                "…");

            Assert.Equal(
                expected,
                TimerSettingsEditorShared.BuildStepPreview(
                    baseSeconds: 10,
                    stepDecrease: 2,
                    cardCount: 15,
                    cardsPerPick: 3));
        }

        [Fact]
        public void BuildDirectionPreview_Alternate_ShouldReverseEveryPack()
        {
            string expected = string.Join(
                Environment.NewLine,
                "1パック目：左",
                "2パック目：右",
                "3パック目：左",
                "…");

            Assert.Equal(
                expected,
                TimerSettingsEditorShared.BuildDirectionPreview(
                    packCount: 4,
                    directionMode: PassDirectionMode.Alternate,
                    initialDirection: PassDirection.Left));
        }

        [Fact]
        public void BuildDirectionPreview_Fixed_ShouldKeepInitialDirection()
        {
            string expected = string.Join(
                Environment.NewLine,
                "1パック目：右",
                "2パック目：右",
                "3パック目：右");

            Assert.Equal(
                expected,
                TimerSettingsEditorShared.BuildDirectionPreview(
                    packCount: 3,
                    directionMode: PassDirectionMode.Fixed,
                    initialDirection: PassDirection.Right));
        }

        [Fact]
        public void FormatEstimatedTime_ShouldUseSharedDurationEstimator()
        {
            var settings = new TimerSettings
            {
                PackCount = 1,
                CardCount = 3,
                CardsPerPick = 1,
                CountType = CountType.Fixed,
                FixedSeconds = 10
            };
            int minutes = TimerDurationEstimator.EstimateTotalMinutes(settings);

            Assert.Equal($"約{minutes}分", TimerSettingsEditorShared.FormatEstimatedTime(settings));
        }
    }
}
