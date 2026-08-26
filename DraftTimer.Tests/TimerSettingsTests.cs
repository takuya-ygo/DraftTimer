using DraftTimer;
using Xunit;

namespace DraftTimer.Tests
{
    public class TimerSettingsTests
    {
        [Fact]
        public void Clone_ShouldCopyValuesAndCreateIndependentLists()
        {
            var source = new TimerSettings
            {
                TimerName = "テストタイマー",
                PackCount = 3,
                CardCount = 15,
                PackIntervals = new List<int> { 60, 90 },
                DeckBuildSeconds = 1200,
                CountType = CountType.PerCard,
                FixedSeconds = 30,
                PerCardSeconds = new List<int> { 40, 35, 30 },
                BaseSeconds = 5,
                StepDecrease = 3,
                DirectionMode = PassDirectionMode.Alternate,
                InitialDirection = PassDirection.Left,
                VoiceOverride = "Test Voice",
                RateOverride = 2,
                VolumeOverride = 80,
                AnnounceMode = AnnounceMode.Increasing,
                CardsPerPick = 2
            };

            TimerSettings clone = source.Clone();

            Assert.NotSame(source, clone);
            Assert.Equal(source.TimerName, clone.TimerName);
            Assert.Equal(source.PackCount, clone.PackCount);
            Assert.Equal(source.CardCount, clone.CardCount);
            Assert.Equal(source.PackIntervals, clone.PackIntervals);
            Assert.Equal(source.PerCardSeconds, clone.PerCardSeconds);
            Assert.NotSame(source.PackIntervals, clone.PackIntervals);
            Assert.NotSame(source.PerCardSeconds, clone.PerCardSeconds);

            clone.PackIntervals[0] = 999;
            clone.PerCardSeconds[0] = 999;

            Assert.Equal(60, source.PackIntervals[0]);
            Assert.Equal(40, source.PerCardSeconds[0]);
        }

        [Fact]
        public void ResolveSpeechSettings_WithoutOverrides_ShouldUseGlobalDefaults()
        {
            var timer = new TimerSettings();
            var global = new GlobalSettings
            {
                DefaultVoice = "Default Voice",
                DefaultRate = 3,
                DefaultVolume = 70
            };

            Assert.Equal("Default Voice", timer.ResolveVoice(global));
            Assert.Equal(3, timer.ResolveRate(global));
            Assert.Equal(70, timer.ResolveVolume(global));
        }

        [Fact]
        public void ResolveSpeechSettings_WithOverrides_ShouldUseTimerValues()
        {
            var timer = new TimerSettings
            {
                VoiceOverride = "Timer Voice",
                RateOverride = -1,
                VolumeOverride = 55
            };
            var global = new GlobalSettings
            {
                DefaultVoice = "Default Voice",
                DefaultRate = 3,
                DefaultVolume = 70
            };

            Assert.Equal("Timer Voice", timer.ResolveVoice(global));
            Assert.Equal(-1, timer.ResolveRate(global));
            Assert.Equal(55, timer.ResolveVolume(global));
        }
    }
}
