using System;

namespace DraftTimer
{
    public static class TimerDurationEstimator
    {
        public static int EstimateTotalMinutes(TimerSettings settings)
        {
            double totalSeconds = EstimateTotalSeconds(settings);
            return (int)Math.Ceiling(totalSeconds / 60.0);
        }

        public static double EstimateTotalSeconds(TimerSettings settings)
        {
            int cardsPerPick = Math.Max(1, settings.CardsPerPick);
            int turnCount = Math.Max(1, PickLabelHelper.TurnCount(settings.CardCount, cardsPerPick));
            double totalSeconds = 0;

            string sessionIntro = $"これより、ドラフトの音声案内を開始します。" +
                                  $"このドラフトでは、1パック{settings.CardCount}枚、" +
                                  $"一人当たり{settings.PackCount}パック使用します。";
            // 実動作ではセッション開始案内の後に2秒の余白がある。
            totalSeconds += EstimateSpeechTime(sessionIntro) + 2.0;

            for (int pack = 1; pack <= settings.PackCount; pack++)
            {
                string packIntro = $"{pack}パック目のピックを開始します。パックを開封してください。";
                totalSeconds += EstimateSpeechTime(packIntro) + 2.0;

                for (int turn = 1; turn <= turnCount; turn++)
                {
                    if (turn == turnCount)
                    {
                        totalSeconds += EstimateSpeechTime("最後のカードはそのまま受け取ってください");
                        continue;
                    }

                    int seconds = GetTurnSeconds(settings, turn, cardsPerPick);
                    string label = PickLabelHelper.BuildTurnLabel(turn, settings.CardCount, cardsPerPick)
                                                  .Replace("：", "");
                    string startText = $"{label}制限時間{seconds}秒です、ピックアップ！";
                    string endText = "ドラフト！左隣にまわしてください";
                    totalSeconds += EstimateSpeechTime(startText) + seconds + EstimateSpeechTime(endText) + 2.0;
                }

                if (pack < settings.PackCount)
                {
                    int intervalSeconds = GetIntervalSecondsAfterPack(settings, pack);
                    if (intervalSeconds > 0)
                    {
                        string startText = $"インターバルを開始します。制限時間{intervalSeconds}秒です。スタート！";
                        string endText = "インターバル終了";
                        totalSeconds += EstimateSpeechTime(startText) + intervalSeconds + EstimateSpeechTime(endText) + 2.0;
                    }
                }
            }

            int deckBuildSeconds = Math.Max(0, settings.DeckBuildSeconds);
            if (deckBuildSeconds > 0)
            {
                int minutes = (int)Math.Ceiling(deckBuildSeconds / 60.0);
                string startText = $"デッキ構築を開始します。制限時間{minutes}分です。スタート！";
                string endText = "デッキ構築の時間が終了しました";
                totalSeconds += EstimateSpeechTime(startText) + deckBuildSeconds + EstimateSpeechTime(endText) + 2.0;
            }

            totalSeconds += EstimateSpeechTime("ドラフトのピックが終了しました");
            totalSeconds += EstimateSpeechTime("以上で、音声案内を終了します。");

            return totalSeconds;
        }

        private static int GetTurnSeconds(TimerSettings settings, int turn, int cardsPerPick)
        {
            int seconds = settings.CountType switch
            {
                CountType.Fixed => settings.FixedSeconds,
                CountType.PerCard when settings.PerCardSeconds != null && turn <= settings.PerCardSeconds.Count
                    => settings.PerCardSeconds[turn - 1],
                CountType.Step => PickLabelHelper.StepSeconds(
                    settings.BaseSeconds,
                    settings.StepDecrease,
                    PickLabelHelper.RemainingCardsAtTurn(settings.CardCount, cardsPerPick, turn)),
                _ => 0
            };

            return Math.Max(0, seconds);
        }

        private static int GetIntervalSecondsAfterPack(TimerSettings settings, int pack)
        {
            int index = pack - 1;
            if (settings.PackIntervals == null || index < 0 || index >= settings.PackIntervals.Count)
                return 0;

            return Math.Max(0, settings.PackIntervals[index]);
        }

        private static double EstimateSpeechTime(string text)
        {
            return text.Length * 0.1;
        }
    }
}
