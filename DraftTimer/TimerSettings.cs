using System.Collections.Generic;

namespace DraftTimer
{
    public enum CountType
    {
        Fixed,
        PerCard,
        Step
    }

    public class TimerSettings
    {
        public string TimerName { get; set; } = "";

        public int PackCount { get; set; }
        public int CardCount { get; set; }
        // パック間インターバル（秒）
        // 例：PackCount=3 のとき、[60, 90] なら
        // pack1後60秒 → pack2後90秒 → pack3後は無し
        public List<int> PackIntervals { get; set; } = new();
        public int DeckBuildSeconds { get; set; } = 0; // 0ならデッキ構築なし

        public CountType CountType { get; set; }

        // 固定
        public int FixedSeconds { get; set; }

        // 個別
        public List<int> PerCardSeconds { get; set; } = new();

        // 階段
        public int BaseSeconds { get; set; }
        public int StepDecrease { get; set; }

        //public string Voice { get; set; } = "";
        // ★追加：方向仕様
        public PassDirectionMode DirectionMode { get; set; } = PassDirectionMode.Alternate;
        public PassDirection InitialDirection { get; set; } = PassDirection.Left;

        // ★追加：全体設定を「上書き」したい時だけ使う（nullなら全体設定を使う）
        public string? VoiceOverride { get; set; }
        public int? RateOverride { get; set; }
        public int? VolumeOverride { get; set; }

        public TimerSettings Clone()
        {
            var clone = (TimerSettings)MemberwiseClone();
            clone.PackIntervals = PackIntervals != null
                ? new List<int>(PackIntervals)
                : new List<int>();
            clone.PerCardSeconds = PerCardSeconds != null
                ? new List<int>(PerCardSeconds)
                : new List<int>();
            return clone;
        }

        public string ResolveVoice(GlobalSettings g)
            => !string.IsNullOrWhiteSpace(VoiceOverride) ? VoiceOverride! : g.DefaultVoice;

        public int ResolveRate(GlobalSettings g)
            => RateOverride ?? g.DefaultRate;

        public int ResolveVolume(GlobalSettings g)
            => VolumeOverride ?? g.DefaultVolume;
        // ★追加：読み上げ方式
        public AnnounceMode AnnounceMode { get; set; } = AnnounceMode.Increasing;

        // ★追加：1ピックで獲得するカード枚数（1以上）
        public int CardsPerPick { get; set; } = 1;
    }
}
