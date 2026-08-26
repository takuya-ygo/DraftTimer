using System;
using System.Collections.Generic;
using System.Text;

namespace DraftTimer
{
    public class GlobalSettings
    {
        // 音声（全体の既定）
        public string DefaultVoice { get; set; } = "";
        public int DefaultRate { get; set; } = 3;     // SpeechSynthesizer.Rate の既定
        public int DefaultVolume { get; set; } = 100; // 0..100

        // 新規タイマー作成時の既定値（“UIの初期値”用途）
        public CountType DefaultCountType { get; set; } = CountType.PerCard;
        public int DefaultFixedSeconds { get; set; } = 10;
        // 新規タイマー作成時の既定値（“UIの初期値”用途）
        public AnnounceMode DefaultAnnounceMode { get; set; } = AnnounceMode.Increasing;
        public int DefaultCardsPerPick { get; set; } = 1;
        public int DefaultPackIntervalSeconds { get; set; } = 60;
        public int DefaultDeckBuildSeconds { get; set; } = 1200;

        // アプリ挙動（任意）
        public bool PreventSleep { get; set; } = false;


        // 新規タイマー作成時の既定値（＝TimerName以外を全部）
        public int DefaultPackCount { get; set; } = 3;
        public int DefaultCardCount { get; set; } = 15;


        // 回す方向
        public PassDirectionMode DefaultDirectionMode { get; set; } = PassDirectionMode.Alternate;
        public PassDirection DefaultInitialDirection { get; set; } = PassDirection.Left;


        // PerCard
        public List<int> DefaultPerCardSeconds { get; set; } = new()
        {
            40, 40, 35, 30, 25,
            25, 20, 20, 15, 10,
            10, 5, 5, 5
        };

        // Step
        public int DefaultBaseSeconds { get; set; } = 0;
        public int DefaultStepDecrease { get; set; } = 3;


    }
}
