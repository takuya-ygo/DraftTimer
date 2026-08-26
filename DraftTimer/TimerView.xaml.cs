using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;

namespace DraftTimer
{
    public partial class TimerView : UserControl
    {
        private readonly MainWindow _mainWindow;
        private readonly TimerSettings _settings;

        private readonly SpeechSynthesizer _speech = new SpeechSynthesizer();

        // “終了/リセット/画面遷移” 用のキャンセル（Stopでは使わない）
        private CancellationTokenSource? _cts;

        // Stop/Start（ポーズ/再開）用
        private readonly ManualResetEventSlim _pauseGate = new ManualResetEventSlim(true);

        private Task? _runTask;
        private bool _isRunning;
        private bool _isPaused;

        private bool IsDraftActive => _runTask is { IsCompleted: false };

        // 残り時間（ミリ秒）
        private double _remainingMs = 0;

        // カウント中の読み上げ制御
        private int _lastAnnouncedSec = int.MinValue;
        private readonly Stopwatch _countSw = new Stopwatch();
        private int _countStartSec = 0;

        // セッション開始案内（Startして初回1回だけ）
        private bool _sessionAnnounced = false;

        // ★秒数テーブル（カード枚ごとの制限）
        private List<int> _secondsTable = new();

        // ★ステップ列（設定から毎回生成）
        private readonly List<Step> _steps = new();
        private int _stepIndex = 0;

        // ★「いま実行中の Speak/Countdown だけ中断する」ための CTS
        private CancellationTokenSource? _segmentCts;
        private sealed class NavJumpException : Exception { }

        private enum Phase
        {
            PickAnnounce,
            PickCounting,
            IntervalAnnounce,
            IntervalCounting,
            DeckBuildAnnounce,
            DeckBuildCounting,
            EndAnnounce,
            Finished
        }
        private Phase _phase = Phase.PickAnnounce;

        private enum NavRequest
        {
            None,
            RestartCard,
            RestartPack,
            PrevPhase,
            NextPhase
        }
        private NavRequest _navRequest = NavRequest.None;

        // UI用：現在位置（ステップから都度反映）
        private int _packIndex = 1; // 1..PackCount
        private int _turnIndex = 1; // 1..TurnCount
        // ===== ステップ定義 =====
        private enum StepKind
        {
            SessionIntro,   // 「これより…」(1回だけ)
            PackIntro,      // 「Nパック目を開始…」
            Pick,           // 通常ピック（最後カード以外）
            LastCard,       // 最後のカード
            Interval,       // パック間インターバル（packAfter の後）
            DeckBuild,      // デッキ構築
            EndAnnounce     // 「以上で…」
        }

        private sealed class Step
        {
            public StepKind Kind { get; init; }
            public int Pack { get; init; } = 1;     // 1..PackCount（SessionIntro/DeckBuild/End は使わないことも）
            //public int Pick { get; init; } = 1;     // 1..CardCount（Pick/LastCard）
            public int Turn { get; init; } = 1; // 1..TurnCount
            public int Seconds { get; init; } = 0;  // Interval/DeckBuild の秒数
        }

        // フェイズ一覧表示用のクラス
        private sealed class PhaseItem
        {
            public string DisplayText { get; init; } = "";
            public bool IsCurrent { get; set; } = false;
            public bool IsSelected { get; set; } = false;
            public int StepIndex { get; init; } = 0;
        }
        
        // 現在仮選択されているフェイズのインデックス
        private int? _selectedPhaseIndex = null;

        public TimerView(MainWindow mainWindow, TimerSettings settings)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _settings = settings;

            TitleText.Text = $"設定：{_settings.TimerName}";

            SetupVoice();
            BuildSecondsTable();

            BuildSteps();          // ★設定からタイムライン生成
            UpdatePhaseList();     // ★フェイズ一覧を更新
            SyncUiFromStep();      // ★現在ステップに合わせてUI更新

            SetStatus(false);
        }

        private void SetupVoice()
        {
            try
            {
                var g = _mainWindow.Global;

                var voice = _settings.ResolveVoice(g);
                var rate = _settings.ResolveRate(g);
                var vol = _settings.ResolveVolume(g);

                if (!string.IsNullOrWhiteSpace(voice))
                    _speech.SelectVoice(voice);

                _speech.Rate = Math.Clamp(rate, -10, 10);
                _speech.Volume = Math.Clamp(vol, 0, 100);
            }
            catch
            {
                // 見つからない/失敗時は既定のまま
            }
        }

        // CountTypeに応じて「各枚の秒数表」を作る
        private void BuildSecondsTable()
        {
            int turns = Math.Max(1, GetTurnCount());
            _secondsTable = new List<int>(turns);

            switch (_settings.CountType)
            {
                case CountType.Fixed:
                    _secondsTable = Enumerable
                        .Repeat(Math.Max(0, _settings.FixedSeconds), turns)
                        .ToList();
                    break;

                case CountType.PerCard:
                    for (int t = 0; t < turns; t++)
                    {
                        int sec = 0;
                        if (_settings.PerCardSeconds != null && t < _settings.PerCardSeconds.Count)
                            sec = _settings.PerCardSeconds[t];

                        _secondsTable.Add(Math.Max(0, sec));
                    }
                    break;

                case CountType.Step:
                    // 新定義： stepDecrease * (remainingCards - 1) + baseSeconds
                    for (int turn = 1; turn <= turns; turn++)
                    {
                        int remaining = PickLabelHelper.RemainingCardsAtTurn(
                            _settings.CardCount,
                            GetCardsPerPick(),
                            turn
                        );

                        int sec = PickLabelHelper.StepSeconds(
                            _settings.BaseSeconds,
                            _settings.StepDecrease,
                            remaining
                        );

                        _secondsTable.Add(Math.Max(0, sec));
                    }
                    break;
            }
        }

        private int GetTurnSeconds(int turn)
        {
            int idx = Math.Clamp(turn - 1, 0, _secondsTable.Count - 1);
            return _secondsTable[idx];
        }

        private int GetCardsPerPick()
        {
            return Math.Max(1, _settings.CardsPerPick);
        }

        private int GetTurnCount()
        {
            return PickLabelHelper.TurnCount(_settings.CardCount, GetCardsPerPick());
        }

        private int GetIntervalSecondsAfterPack(int packJustFinished)
        {
            // pack1後 = index0, pack2後 = index1 ...
            int idx = packJustFinished - 1;
            if (_settings.PackIntervals == null) return 0;
            if (idx < 0 || idx >= _settings.PackIntervals.Count) return 0;
            return Math.Max(0, _settings.PackIntervals[idx]);
        }

        private string CurrentDirectionWord(int pack)
        {
            PassDirection direction;
            
            if (_settings.DirectionMode == PassDirectionMode.Fixed)
            {
                // 固定モード：常に初期方向を使用
                direction = _settings.InitialDirection;
            }
            else
            {
                // 交互モード：パック番号の偶奇で交互に
                // 初期方向が左の場合：奇数パック=左、偶数パック=右
                // 初期方向が右の場合：奇数パック=右、偶数パック=左
                if (_settings.InitialDirection == PassDirection.Left)
                {
                    direction = (pack % 2 == 1) ? PassDirection.Left : PassDirection.Right;
                }
                else
                {
                    direction = (pack % 2 == 1) ? PassDirection.Right : PassDirection.Left;
                }
            }
            
            return direction == PassDirection.Left ? "左" : "右";
        }

        // ===== タイムライン生成（設定により可変） =====
        private void BuildSteps()
        {
            _steps.Clear();

            // SessionIntro は「実行時に1回だけ」なのでステップには入れる（ただし _sessionAnnounced ならスキップ）
            _steps.Add(new Step { Kind = StepKind.SessionIntro });

            for (int pack = 1; pack <= _settings.PackCount; pack++)
            {
                _steps.Add(new Step { Kind = StepKind.PackIntro, Pack = pack });

                int turns = Math.Max(1, GetTurnCount());

                for (int turn = 1; turn <= turns; turn++)
                {
                    if (turn == turns)
                        _steps.Add(new Step { Kind = StepKind.LastCard, Pack = pack, Turn = turn });
                    else
                        _steps.Add(new Step { Kind = StepKind.Pick, Pack = pack, Turn = turn });
                }

                // 最終パック以外はインターバル（秒数>0のみ）
                if (pack < _settings.PackCount)
                {
                    int interval = GetIntervalSecondsAfterPack(pack);
                    if (interval > 0)
                    {
                        _steps.Add(new Step
                        {
                            Kind = StepKind.Interval,
                            Pack = pack,       // 「packの後」のインターバル
                            Seconds = interval
                        });
                    }
                }
            }

            // 最後にデッキ構築（0なら入れない）
            int deck = Math.Max(0, _settings.DeckBuildSeconds);
            if (deck > 0)
            {
                _steps.Add(new Step { Kind = StepKind.DeckBuild, Seconds = deck });
            }

            _steps.Add(new Step { Kind = StepKind.EndAnnounce });

            // 先頭に戻す
            _stepIndex = Math.Clamp(_stepIndex, 0, Math.Max(0, _steps.Count - 1));

            // 合計時間を更新
            UpdateTotalTime();
        }

        // フェイズ一覧を更新
        private void UpdatePhaseList()
        {
            var phaseItems = new List<PhaseItem>();

            for (int i = 0; i < _steps.Count; i++)
            {
                var step = _steps[i];
                string displayText = GetStepDisplayText(step);
                phaseItems.Add(new PhaseItem
                {
                    DisplayText = displayText,
                    IsCurrent = (i == _stepIndex),
                    IsSelected = (_selectedPhaseIndex == i),
                    StepIndex = i
                });
            }

            PhaseListControl.ItemsSource = phaseItems;

            // 合計時間を計算して表示
            UpdateTotalTime();
        }

        // 合計時間を計算して表示
        private void UpdateTotalTime()
        {
            if (_steps.Count == 0)
            {
                TotalTimeText.Text = "";
                return;
            }

            int totalMinutes = TimerDurationEstimator.EstimateTotalMinutes(_settings);
            TotalTimeText.Text = $"（約{totalMinutes}分）";
        }

        // ステップの表示テキストを取得
        private string GetStepDisplayText(Step step)
        {
            switch (step.Kind)
            {
                case StepKind.SessionIntro:
                    return "【開始】ドラフト音声案内開始";

                case StepKind.PackIntro:
                    return $"【パック{step.Pack}】パック{step.Pack}開始";

                case StepKind.Pick:
                    {
                        string label = PickLabelHelper.BuildTurnLabel(step.Turn, _settings.CardCount, GetCardsPerPick())
                                                      .Replace("：", "");
                        int sec = GetTurnSeconds(step.Turn);
                        return $"【パック{step.Pack}】{label}（{sec}秒）";
                    }

                case StepKind.LastCard:
                    return $"【パック{step.Pack}】最後のカード";

                case StepKind.Interval:
                    {
                        int min = step.Seconds / 60;
                        int sec = step.Seconds % 60;
                        string timeStr = min > 0 ? $"{min}分{sec}秒" : $"{sec}秒";
                        return $"【パック{step.Pack}後】インターバル（{timeStr}）";
                    }

                case StepKind.DeckBuild:
                    {
                        int min = step.Seconds / 60;
                        return $"【デッキ構築】制限時間{min}分";
                    }

                case StepKind.EndAnnounce:
                    return "【終了】ドラフト終了";

                default:
                    return "不明";
            }
        }

        // ===== UI =====
        private void UpdateHeader()
        {
            PackText.Text = $"パック {_packIndex} / {_settings.PackCount}";
            
            string directionWord = CurrentDirectionWord(_packIndex);
            string directionDesc = directionWord == "左" ? "左回し" : "右回し";
            DirectionText.Text = $"回す方向：{directionWord}（{directionDesc}）";

            // 例: 1～2枚目（15枚残）
            var label = PickLabelHelper.BuildTurnLabel(_turnIndex, _settings.CardCount, GetCardsPerPick())
                                       .Replace("：", "");

            PickText.Text = $"{label}";
        }

        private void SetPhasePick()
        {
            PhaseText.Text = "ピック";
            PackText.Visibility = Visibility.Visible;
            DirectionText.Visibility = Visibility.Visible;
        }

        private void SetPhaseInterval()
        {
            PhaseText.Text = "インターバル";
            PackText.Visibility = Visibility.Visible;
            PickText.Text = "";
            DirectionText.Visibility = Visibility.Visible;
        }

        private void SetPhaseDeckBuild()
        {
            PhaseText.Text = "デッキ構築";
            PackText.Visibility = Visibility.Collapsed;
            PickText.Text = "";
            DirectionText.Text = "";
            DirectionText.Visibility = Visibility.Collapsed;
        }

        private void SetStatus(bool running)
        {
            _isRunning = running;
            SetPhaseNavigationEnabled(_phase != Phase.Finished);

            if (running)
            {
                _isPaused = false;
                StatusText.Text = "再生中";
                StatusText.Foreground = Brushes.Green;
                PlayPauseButton.Content = "一時停止 ⏸";
                PlayPauseButton.IsEnabled = true;
                return;
            }

            if (_phase == Phase.Finished)
            {
                _isPaused = false;
                StatusText.Text = "終了";
                StatusText.Foreground = Brushes.Gray;
                PlayPauseButton.Content = "終了";
                PlayPauseButton.IsEnabled = false;
                return;
            }

            StatusText.Text = _isPaused ? "一時停止中" : "停止中";
            StatusText.Foreground = _isPaused ? Brushes.DarkOrange : Brushes.Gray;
            PlayPauseButton.Content = _isPaused ? "再開 ▶" : "開始 ▶";
            PlayPauseButton.IsEnabled = true;
        }

        private void SetPhaseNavigationEnabled(bool enabled)
        {
            PrevPhaseButton.IsEnabled = enabled;
            RestartCardButton.IsEnabled = enabled;
            NextPhaseButton.IsEnabled = enabled;
            PhaseListControl.IsEnabled = enabled;
            PhaseListControl.Opacity = enabled ? 1.0 : 0.55;
        }

        private void SetTimeMs(double ms)
        {
            if (ms < 0) ms = 0;
            _remainingMs = ms;

            var ts = TimeSpan.FromMilliseconds(ms);
            long totalMinutes = (long)ts.TotalMinutes;
            int hundredths = ts.Milliseconds / 10;

            TimeText.Text = string.Format(
                CultureInfo.InvariantCulture,
                "{0:00}:{1:00}.{2:00}",
                totalMinutes,
                ts.Seconds,
                hundredths);
        }

        // 現在ステップに合わせて UI・Phase・表示時間を揃える（“先頭状態”へ）
        private void SyncUiFromStep()
        {
            if (_steps.Count == 0) return;
            var s = _steps[Math.Clamp(_stepIndex, 0, _steps.Count - 1)];

            // 余計な残り読み上げ判定をリセット
            _lastAnnouncedSec = int.MinValue;
            
            // 現在のフェイズが変更されたので、仮選択を解除
            _selectedPhaseIndex = null;
            
            // フェイズ一覧を更新（現在のフェイズを強調）
            UpdatePhaseList();

            switch (s.Kind)
            {
                case StepKind.SessionIntro:
                    // まだパック等は表示したいなら1/..のままでOK
                    _packIndex = 1;
                    _turnIndex = 1;
                    SetPhasePick();
                    UpdateHeader();
                    SetTimeMs(GetTurnSeconds(1) * 1000.0);
                    _phase = Phase.PickAnnounce;
                    break;

                case StepKind.PackIntro:
                    _packIndex = s.Pack;
                    _turnIndex = 1;
                    SetPhasePick();
                    UpdateHeader();
                    // パックイントロ中はカウントしないので、表示は「1枚目の秒数」を先に出しておく
                    SetTimeMs(GetTurnSeconds(1) * 1000.0);
                    _phase = Phase.PickAnnounce;
                    break;

                case StepKind.Pick:
                    _packIndex = s.Pack;
                    _turnIndex = s.Turn;
                    SetPhasePick();
                    UpdateHeader();
                    SetTimeMs(GetTurnSeconds(_turnIndex) * 1000.0);
                    _phase = Phase.PickAnnounce;
                    break;

                case StepKind.LastCard:
                    _packIndex = s.Pack;
                    _turnIndex = s.Turn;
                    SetPhasePick();
                    UpdateHeader();
                    SetTimeMs(0);
                    _phase = Phase.PickAnnounce;
                    break;

                case StepKind.Interval:
                    // インターバルは「packの後」だが、表示上は pack のままにする（好み）
                    _packIndex = s.Pack;
                    _turnIndex = 1;
                    SetPhaseInterval();
                    UpdateHeader();
                    SetTimeMs(s.Seconds * 1000.0);
                    _phase = Phase.IntervalAnnounce;
                    break;

                case StepKind.DeckBuild:
                    // パック表示は最後のままでOK（好み）
                    _packIndex = _settings.PackCount;
                    _turnIndex = _settings.CardCount;
                    SetPhaseDeckBuild();
                    SetTimeMs(s.Seconds * 1000.0);
                    _phase = Phase.DeckBuildAnnounce;
                    break;

                case StepKind.EndAnnounce:
                    _packIndex = _settings.PackCount;
                    _turnIndex = _settings.CardCount;
                    SetPhaseDeckBuild(); // 表示は好み。PhaseTextは「デッキ構築」でもOK
                    SetTimeMs(0);
                    _phase = Phase.EndAnnounce;
                    break;
            }
        }

        // ===== Pause gate =====
        private async Task WaitIfPausedAsync(CancellationToken ct)
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();

                // 一時停止中のフェイズ移動は、再生を始めずに移動先へ反映する。
                if (_navRequest != NavRequest.None)
                {
                    ApplyNavRequest();
                    throw new NavJumpException();
                }

                if (_pauseGate.IsSet) return;

                await Task.Delay(50, ct);
            }
        }

        // ===== Speech（停止で中断された発話は、再開時に冒頭から読み直す） =====
        private async Task SpeakAsyncAwait(string text, CancellationToken ct)
        {
            while (true)
            {
                await WaitIfPausedAsync(ct);

                // 念のためキュー掃除
                try { _speech.SpeakAsyncCancelAll(); } catch { }

                var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Prompt? prompt = null;

                EventHandler<SpeakCompletedEventArgs>? handler = null;
                handler = (_, e) =>
                {
                    if (prompt == null || e.Prompt != prompt) return;

                    _speech.SpeakCompleted -= handler;

                    if (e.Error != null)
                        tcs.TrySetException(e.Error);
                    else
                        tcs.TrySetResult(!e.Cancelled);
                };

                _speech.SpeakCompleted += handler;

                bool completed;
                using (ct.Register(() =>
                {
                    try { _speech.SpeakAsyncCancelAll(); } catch { }
                    _speech.SpeakCompleted -= handler;
                    tcs.TrySetCanceled(ct);
                }))
                {
                    prompt = _speech.SpeakAsync(text);
                    completed = await tcs.Task;
                }

                if (completed) return;

                // Reset・画面遷移・フェイズ移動による中断なら再読せず終了する。
                ct.ThrowIfCancellationRequested();

                // 一時停止による中断。再開を待ち、同じ文を冒頭から読み直す。
                await WaitIfPausedAsync(ct);
            }
        }

        // ===== 残り時間読み上げ（割り込み） =====
        private void SpeakQueue(string text, bool interrupt = false)
        {
            if (!_pauseGate.IsSet) return;

            try
            {
                if (interrupt) _speech.SpeakAsyncCancelAll();
                _speech.SpeakAsync(text);
            }
            catch { }
        }

        // ===== Countdown（実時間補正） =====
        private async Task CountdownAsync(CancellationToken ct)
        {
            const int uiTickMs = 10;
            _lastAnnouncedSec = int.MinValue;

            _countStartSec = (int)Math.Ceiling(_remainingMs / 1000.0);

            _countSw.Restart();
            double lastElapsedMs = 0;

            while (_remainingMs > 0)
            {
                ct.ThrowIfCancellationRequested();

                if (!_pauseGate.IsSet)
                {
                    // 停止中の実時間を残り時間から引かない。
                    _countSw.Stop();
                    await WaitIfPausedAsync(ct);
                    _countSw.Restart();
                    lastElapsedMs = 0;
                    continue;
                }

                // 実時間で減算（Delayのズレ補正）
                double elapsedMs = _countSw.Elapsed.TotalMilliseconds;
                double deltaMs = elapsedMs - lastElapsedMs;
                lastElapsedMs = elapsedMs;

                if (deltaMs < 0) deltaMs = 0;
                if (deltaMs > 500) deltaMs = 500;

                _remainingMs -= deltaMs;
                if (_remainingMs < 0) _remainingMs = 0;

                SetTimeMs(_remainingMs);

                int remainSec = (int)Math.Ceiling(_remainingMs / 1000.0);
                if (remainSec != _lastAnnouncedSec)
                {
                    _lastAnnouncedSec = remainSec;

                    if (remainSec != _countStartSec)
                    {
                        // 30秒以下：10秒単位、30秒より多い：1分単位
                        if (remainSec > 30)
                        {
                            if (remainSec % 60 == 0)
                                SpeakQueue($"残り{remainSec / 60}分です", interrupt: true);
                        }
                        else
                        {
                            if (remainSec % 10 == 0)
                                SpeakQueue($"残り{remainSec}秒です", interrupt: true);
                        }

                        if (remainSec is 3 or 2 or 1)
                            SpeakQueue(remainSec.ToString(), interrupt: true);
                    }
                    else
                    {
                        if (remainSec is 3 or 2 or 1)
                            SpeakQueue(remainSec.ToString(), interrupt: true);
                    }
                }

                await Task.Delay(uiTickMs, ct);
            }

            _countSw.Stop();
            SetTimeMs(0);
        }

        // ===== 一時停止可能な余白時間 =====
        private async Task PausableDelayAsync(int milliseconds, CancellationToken ct)
        {
            if (milliseconds <= 0) return;

            const int tickMs = 10;
            double remainingMs = milliseconds;
            var stopwatch = Stopwatch.StartNew();
            double lastElapsedMs = 0;

            while (remainingMs > 0)
            {
                ct.ThrowIfCancellationRequested();

                if (!_pauseGate.IsSet)
                {
                    stopwatch.Stop();
                    await WaitIfPausedAsync(ct);
                    stopwatch.Restart();
                    lastElapsedMs = 0;
                    continue;
                }

                double elapsedMs = stopwatch.Elapsed.TotalMilliseconds;
                double deltaMs = Math.Max(0, elapsedMs - lastElapsedMs);
                lastElapsedMs = elapsedMs;
                remainingMs -= deltaMs;

                if (remainingMs > 0)
                    await Task.Delay(tickMs, ct);
            }
        }

        // ===== セグメント実行（ジャンプ割り込み用） =====
        private async Task RunSegmentAsync(Func<CancellationToken, Task> action, CancellationToken ct)
        {
            _segmentCts?.Cancel();
            _segmentCts?.Dispose();

            _segmentCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            try
            {
                await action(_segmentCts.Token);
            }
            catch (OperationCanceledException)
            {
                if (ct.IsCancellationRequested) throw; // Reset/Top

                ApplyNavRequest(); // ジャンプ
                throw new NavJumpException();
            }
            finally
            {
                _segmentCts.Dispose();
                _segmentCts = null;
            }
        }

        // ===== ナビ要求 =====
        private void RequestNav(NavRequest req)
        {
            _navRequest = req;

            try { _speech.SpeakAsyncCancelAll(); } catch { }
            try { _segmentCts?.Cancel(); } catch { }
        }

        // 停止中にナビゲーション（UIだけ更新、タイマーは開始しない）
        private void ApplyNavRequestWhenStopped(NavRequest req)
        {
            var currentReq = _navRequest;
            _navRequest = req;
            
            // いまの読み上げ/残り判定をリセット
            try { _speech.SpeakAsyncCancelAll(); } catch { }
            _lastAnnouncedSec = int.MinValue;
            
            int current = _stepIndex;

            int GetCurrentPack()
            {
                if (_steps.Count == 0) return 1;
                var s = _steps[Math.Clamp(_stepIndex, 0, _steps.Count - 1)];
                return s.Kind switch
                {
                    StepKind.PackIntro or StepKind.Pick or StepKind.LastCard or StepKind.Interval => Math.Max(1, s.Pack),
                    _ => _settings.PackCount
                };
            }

            switch (req)
            {
                case NavRequest.RestartCard:
                    // 今ステップの先頭へ（Pick/Interval/DeckBuild のどれでも「先頭」）
                    _stepIndex = current;
                    break;

                case NavRequest.PrevPhase:
                    _stepIndex = Math.Max(0, current - 1);
                    break;

                case NavRequest.NextPhase:
                    _stepIndex = Math.Min(_steps.Count - 1, current + 1);
                    break;

                case NavRequest.RestartPack:
                    {
                        int pack = GetCurrentPack();

                        // そのパックの PackIntro へ戻す（無ければそのパックの最初のPickへ）
                        int idx = _steps.FindIndex(x => x.Kind == StepKind.PackIntro && x.Pack == pack);
                        if (idx < 0)
                        {
                            idx = _steps.FindIndex(x => (x.Kind == StepKind.Pick || x.Kind == StepKind.LastCard) && x.Pack == pack);
                            if (idx < 0) idx = 0;
                        }
                        _stepIndex = idx;
                        break;
                    }
            }

            // ステップ先頭状態へUI同期（_remainingMsはSyncUiFromStep内で適切に設定される）
            SyncUiFromStep();
            
            // 停止中なので、_navRequestをクリア（再開時に正しく動作するように）
            _navRequest = NavRequest.None;
        }

        private void ApplyNavRequest()
        {
            var req = _navRequest;
            _navRequest = NavRequest.None;
            if (req == NavRequest.None) return;

            // いまの読み上げ/残り判定/残り時間をリセットして「先頭から」に寄せる
            try { _speech.SpeakAsyncCancelAll(); } catch { }
            _lastAnnouncedSec = int.MinValue;
            _remainingMs = 0;

            int current = _stepIndex;

            int GetCurrentPack()
            {
                if (_steps.Count == 0) return 1;
                var s = _steps[Math.Clamp(_stepIndex, 0, _steps.Count - 1)];
                return s.Kind switch
                {
                    StepKind.PackIntro or StepKind.Pick or StepKind.LastCard or StepKind.Interval => Math.Max(1, s.Pack),
                    _ => _settings.PackCount
                };
            }

            switch (req)
            {
                case NavRequest.RestartCard:
                    // 今ステップの先頭へ（Pick/Interval/DeckBuild のどれでも「先頭」）
                    _stepIndex = current;
                    break;

                case NavRequest.PrevPhase:
                    _stepIndex = Math.Max(0, current - 1);
                    break;

                case NavRequest.NextPhase:
                    _stepIndex = Math.Min(_steps.Count - 1, current + 1);
                    break;

                case NavRequest.RestartPack:
                    {
                        int pack = GetCurrentPack();

                        // そのパックの PackIntro へ戻す（無ければそのパックの最初のPickへ）
                        int idx = _steps.FindIndex(x => x.Kind == StepKind.PackIntro && x.Pack == pack);
                        if (idx < 0)
                        {
                            idx = _steps.FindIndex(x => (x.Kind == StepKind.Pick || x.Kind == StepKind.LastCard) && x.Pack == pack);
                            if (idx < 0) idx = 0;
                        }
                        _stepIndex = idx;
                        break;
                    }
            }

            // ステップ先頭状態へUI同期
            SyncUiFromStep();
        }

        // ===== ステップ実行本体 =====
        private async Task ExecuteCurrentStepAsync(CancellationToken ct)
        {
            var s = _steps[_stepIndex];

            switch (s.Kind)
            {
                case StepKind.SessionIntro:
                    if (_sessionAnnounced) return;
                    _sessionAnnounced = true;

                    await RunSegmentAsync(token =>
                        SpeakAsyncAwait(
                            $"これより、ドラフトの音声案内を開始します。" +
                            $"このドラフトでは、1パック{_settings.CardCount}枚、" +
                            $"一人当たり{_settings.PackCount}パック使用します。",
                            token),
                        ct);

                    // 余白時間を追加
                    await RunSegmentAsync(token => PausableDelayAsync(2000, token), ct);
                    break;

                case StepKind.PackIntro:
                    // SyncUiFromStep()で既に設定されている場合は、その状態を保持
                    if (_phase != Phase.PickAnnounce && _phase != Phase.PickCounting)
                    {
                        _packIndex = s.Pack;
                        _turnIndex = 1;
                        SetPhasePick();
                        UpdateHeader();
                        SetTimeMs(GetTurnSeconds(1) * 1000.0);
                        _phase = Phase.PickAnnounce;
                    }

                    // 既にPickAnnounceフェイズなら、そのままアナウンスから開始
                    if (_phase == Phase.PickAnnounce)
                    {
                        await RunSegmentAsync(token =>
                            SpeakAsyncAwait($"{s.Pack}パック目のピックを開始します。パックを開封してください。", token),
                            ct);

                        await RunSegmentAsync(token => PausableDelayAsync(2000, token), ct);
                    }
                    break;

                case StepKind.Pick:
                    // SyncUiFromStep()で既に設定されている場合は、その状態を保持
                    if (_phase != Phase.PickAnnounce && _phase != Phase.PickCounting)
                    {
                        _packIndex = s.Pack;
                        _turnIndex = s.Turn;
                        SetPhasePick();
                        UpdateHeader();
                    }

                    int sec = GetTurnSeconds(_turnIndex);
                    SetTimeMs(sec * 1000.0);

                    string label = PickLabelHelper.BuildTurnLabel(_turnIndex, _settings.CardCount, GetCardsPerPick())
                                                      .Replace("：", "");

                    // 既にPickAnnounceフェイズなら、そのままアナウンスから開始
                    if (_phase == Phase.PickAnnounce)
                    {
                        await RunSegmentAsync(token =>
                            SpeakAsyncAwait($"{label}制限時間{sec}秒です、ピックアップ！", token),
                            ct);
                    }

                    _phase = Phase.PickCounting;
                    await RunSegmentAsync(token => CountdownAsync(token), ct);

                    // 0固定 + 残り読み上げ停止
                    SetTimeMs(0);
                    try { _speech.SpeakAsyncCancelAll(); } catch { }

                    // 終了掛け声（この間は“カウントしない”）
                    _phase = Phase.PickAnnounce;
                    await RunSegmentAsync(token =>
                        SpeakAsyncAwait($"ドラフト！{CurrentDirectionWord(_packIndex)}隣にまわしてください", token),
                        ct);

                    // 2秒余白
                    await RunSegmentAsync(token => PausableDelayAsync(2000, token), ct);
                    break;

                case StepKind.LastCard:
                    _packIndex = s.Pack;
                    _turnIndex = s.Turn;
                    SetPhasePick();
                    UpdateHeader();
                    SetTimeMs(0);

                    _phase = Phase.PickAnnounce;
                    await RunSegmentAsync(token =>
                        SpeakAsyncAwait("最後のカードはそのまま受け取ってください", token),
                        ct);
                    break;

                case StepKind.Interval:
                    // SyncUiFromStep()で既に設定されている場合は、その状態を保持
                    if (_phase != Phase.IntervalAnnounce && _phase != Phase.IntervalCounting)
                    {
                        _packIndex = s.Pack;
                        _turnIndex = 1;
                        SetPhaseInterval();
                        UpdateHeader();
                    }

                    SetTimeMs(s.Seconds * 1000.0);

                    // 既にIntervalAnnounceフェイズなら、そのままアナウンスから開始
                    if (_phase == Phase.IntervalAnnounce)
                    {
                        await RunSegmentAsync(token =>
                            SpeakAsyncAwait($"インターバルを開始します。制限時間{s.Seconds}秒です。スタート！", token),
                            ct);
                    }

                    _phase = Phase.IntervalCounting;
                    await RunSegmentAsync(token => CountdownAsync(token), ct);

                    SetTimeMs(0);
                    try { _speech.SpeakAsyncCancelAll(); } catch { }

                    await RunSegmentAsync(token =>
                        SpeakAsyncAwait("インターバル終了", token),
                        ct);

                    await RunSegmentAsync(token => PausableDelayAsync(2000, token), ct);
                    break;

                case StepKind.DeckBuild:
                    // SyncUiFromStep()で既に設定されている場合は、その状態を保持
                    if (_phase != Phase.DeckBuildAnnounce && _phase != Phase.DeckBuildCounting)
                    {
                        SetPhaseDeckBuild();
                    }

                    SetTimeMs(s.Seconds * 1000.0);

                    int min = (int)Math.Ceiling(s.Seconds / 60.0);

                    // 既にDeckBuildAnnounceフェイズなら、そのままアナウンスから開始
                    if (_phase == Phase.DeckBuildAnnounce)
                    {
                        await RunSegmentAsync(token =>
                            SpeakAsyncAwait($"デッキ構築を開始します。制限時間{min}分です。スタート！", token),
                            ct);
                    }

                    _phase = Phase.DeckBuildCounting;
                    await RunSegmentAsync(token => CountdownAsync(token), ct);

                    SetTimeMs(0);
                    try { _speech.SpeakAsyncCancelAll(); } catch { }

                    await RunSegmentAsync(token =>
                        SpeakAsyncAwait("デッキ構築の時間が終了しました", token),
                        ct);

                    await RunSegmentAsync(token => PausableDelayAsync(2000, token), ct);
                    break;

                case StepKind.EndAnnounce:
                    // ピック終了の案内（「デッキ構築があった/なかった」に関わらず最後に一回）
                    await RunSegmentAsync(token =>
                        SpeakAsyncAwait("ドラフトのピックが終了しました", token),
                        ct);

                    await RunSegmentAsync(token =>
                        SpeakAsyncAwait("以上で、音声案内を終了します。", token),
                        ct);

                    _phase = Phase.Finished;
                    SetStatus(false);
                    break;
            }
        }

        // ===== 実行ループ（ステップ列を順番に進める） =====
        private async Task RunDraftAsync(CancellationToken ct)
        {
            while (true)
            {
                try
                {
                    while (_stepIndex < _steps.Count)
                    {
                        ct.ThrowIfCancellationRequested();
                        await WaitIfPausedAsync(ct);

                        // 現在ステップを“先頭状態”に同期（ジャンプ直後や初回）
                        SyncUiFromStep();

                        await ExecuteCurrentStepAsync(ct);

                        if (_phase == Phase.Finished)
                            return;

                        _stepIndex++;
                        // ステップが進んだのでフェイズ一覧を更新
                        UpdatePhaseList();
                    }

                    // 念のため
                    _phase = Phase.Finished;
                    SetStatus(false);
                    return;
                }
                catch (NavJumpException)
                {
                    // ApplyNavRequest 済みなので、この while(true) を続行すればOK
                    continue;
                }
            }
        }

        // ===== Buttons =====
        private async void PlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_phase == Phase.Finished) return;

            // 再生中 → 停止
            if (_isRunning)
            {
                _pauseGate.Reset();
                _isPaused = true;
                SetStatus(false);

                try { _speech.SpeakAsyncCancelAll(); } catch { }
                return;
            }

            // 停止中 → 再生開始/再開
            // 実行中 → 再開
            if (IsDraftActive)
            {
                if (_cts?.IsCancellationRequested == true)
                {
                    // Reset直後は古い実行タスクの終了を待ってから新しく開始する。
                    try { await _runTask!; }
                    catch (OperationCanceledException) { }
                }
                else
                {
                    _pauseGate.Set();
                    _isPaused = false;
                    SetStatus(true);
                    return;
                }
            }

            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            _pauseGate.Set();
            _isPaused = false;
            SetStatus(true);

            var currentRunTask = RunDraftAsync(_cts.Token);
            _runTask = currentRunTask;

            try { await currentRunTask; }
            catch (OperationCanceledException) { }
            finally
            {
                // 古いタスクの完了通知で、新しい実行の表示を上書きしない。
                if (ReferenceEquals(_runTask, currentRunTask))
                {
                    _runTask = null;
                    _isPaused = false;
                    SetStatus(false);
                }
            }
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
            _pauseGate.Set();
            _isPaused = false;
            _navRequest = NavRequest.None;
            _countSw.Stop();

            try { _speech.SpeakAsyncCancelAll(); } catch { }

            _sessionAnnounced = false;
            BuildSecondsTable();
            BuildSteps();

            _stepIndex = 0;
            _phase = Phase.PickAnnounce;
            _remainingMs = 0;

            SyncUiFromStep();
            SetStatus(false);
        }

        private void Top_Click(object sender, RoutedEventArgs e)
        {
            bool timerIsActive =
                IsDraftActive &&
                _cts?.IsCancellationRequested != true &&
                _phase != Phase.Finished;

            if (timerIsActive)
            {
                var result = MessageBox.Show(
                    "進行中のタイマーを中断しますか？",
                    "確認",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes)
                    return;
            }

            AbortAndGoTop();
        }

        private void AbortAndGoTop()
        {
            try { _speech.SpeakAsyncCancelAll(); } catch { }

            _cts?.Cancel();
            _pauseGate.Set();
            SetStatus(false);

            _mainWindow.ShowTopView();
        }

        // 追加ボタン（あなたのXAMLのClickに合わせる）
        private void RestartCard_Click(object sender, RoutedEventArgs e)
        {
            if (IsDraftActive)
                RequestNav(NavRequest.RestartCard);  // 実行中：一時停止状態を保ったまま移動
            else
                ApplyNavRequestWhenStopped(NavRequest.RestartCard);  // 停止中：UIだけ更新
        }

        private void RestartPack_Click(object sender, RoutedEventArgs e)
        {
            if (IsDraftActive)
                RequestNav(NavRequest.RestartPack);  // 実行中：一時停止状態を保ったまま移動
            else
                ApplyNavRequestWhenStopped(NavRequest.RestartPack);  // 停止中：UIだけ更新
        }

        private void PrevPhase_Click(object sender, RoutedEventArgs e)
        {
            if (IsDraftActive)
                RequestNav(NavRequest.PrevPhase);  // 実行中：一時停止状態を保ったまま移動
            else
                ApplyNavRequestWhenStopped(NavRequest.PrevPhase);  // 停止中：UIだけ更新
        }

        private void NextPhase_Click(object sender, RoutedEventArgs e)
        {
            if (IsDraftActive)
                RequestNav(NavRequest.NextPhase);  // 実行中：一時停止状態を保ったまま移動
            else
                ApplyNavRequestWhenStopped(NavRequest.NextPhase);  // 停止中：UIだけ更新
        }

        // フェイズ一覧のクリック処理
        private void PhaseItem_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is Border border && border.DataContext is PhaseItem phaseItem)
            {
                int targetIndex = phaseItem.StepIndex;

                // 既に仮選択されている同じフェイズをクリックした場合
                if (_selectedPhaseIndex == targetIndex)
                {
                    // そのフェイズに移行
                    JumpToStep(targetIndex);
                    // 仮選択を解除
                    _selectedPhaseIndex = null;
                }
                else
                {
                    // 新しいフェイズを仮選択
                    _selectedPhaseIndex = targetIndex;
                }

                // フェイズ一覧を更新（仮選択状態を反映）
                UpdatePhaseList();
            }
        }

        // 指定されたステップに移動
        private void JumpToStep(int targetStepIndex)
        {
            if (targetStepIndex < 0 || targetStepIndex >= _steps.Count) return;
            if (targetStepIndex == _stepIndex) return; // 既にそのステップにいる場合は何もしない

            if (IsDraftActive)
            {
                // 実行中：移動先を指定し、現在のセグメントを中断する。
                _stepIndex = targetStepIndex;
                _lastAnnouncedSec = int.MinValue;
                _remainingMs = 0;
                RequestNav(NavRequest.RestartCard);
            }
            else
            {
                // 停止中：UIだけ更新
                _stepIndex = targetStepIndex;

                // 読み上げを中断
                try { _speech.SpeakAsyncCancelAll(); } catch { }

                // 残り時間判定をリセット
                _lastAnnouncedSec = int.MinValue;
                _remainingMs = 0;

                // UIを更新
                SyncUiFromStep();
            }
        }
    }
}
