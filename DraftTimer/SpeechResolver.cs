namespace DraftTimer
{
    public static class SpeechResolver
    {
        public static string ResolveVoice(GlobalSettings g, TimerSettings s)
            => s.VoiceOverride ?? g.DefaultVoice;

        public static int ResolveRate(GlobalSettings g, TimerSettings s)
            => s.RateOverride ?? g.DefaultRate;

        public static int ResolveVolume(GlobalSettings g, TimerSettings s)
            => s.VolumeOverride ?? g.DefaultVolume;
    }
}
