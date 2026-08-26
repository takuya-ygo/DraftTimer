using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DraftTimer
{
    public partial class DefaultTimerSettingsView : UserControl
    {
        private readonly MainWindow _mainWindow;

        // UIで編集中の PerCard 既定値を保持（保存時に GlobalSettings.DefaultPerCardSeconds に入れる）
        private List<int> _perCardCache = new();

        // LostFocus で入力を補正するための編集中の値。
        // 共有設定は「保存」が押されるまで変更しない。
        private int _packIntervalSecondsCache;
        private int _fixedSecondsCache;
        private int _baseSecondsCache;
        private int _stepDecreaseCache;

        public DefaultTimerSettingsView(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;

            // ロード
            LoadFromGlobal(_mainWindow.Global);
        }

        private void DefaultTimerSettingsView_Loaded(object sender, RoutedEventArgs e)
        {
            // 初期表示時に可変エリアを表示する
            ApplyDefaultCountTypePanels();
            // プレビューを更新
            UpdateDefaultDirectionPreview();
            UpdateEstimatedTime();
        }

        private void LoadFromGlobal(GlobalSettings g)
        {
            // 既定 Pack / Card
            DefaultPackCountCombo.SelectedIndex = Math.Clamp(g.DefaultPackCount, 1, 10) - 1;
            DefaultCardCountCombo.SelectedIndex = Math.Clamp(g.DefaultCardCount, 1, 50) - 1;

            // Interval / DeckBuild
            _packIntervalSecondsCache = Math.Max(0, g.DefaultPackIntervalSeconds);
            DefaultPackIntervalBox.Text = _packIntervalSecondsCache.ToString();
            int deckMin = Math.Clamp(g.DefaultDeckBuildSeconds / 60, 0, 60);
            DefaultDeckBuildMinutesCombo.SelectedIndex = deckMin;

            // 1ピック枚数（既定）
            TimerSettingsEditorShared.SelectInt(
                DefaultCardsPerPickCombo,
                g.DefaultCardsPerPick,
                1,
                5);

            // 方向
            DefaultDirectionAlternateRadio.IsChecked = (g.DefaultDirectionMode == PassDirectionMode.Alternate);
            DefaultDirectionFixedRadio.IsChecked = (g.DefaultDirectionMode == PassDirectionMode.Fixed);
            DefaultInitialLeftRadio.IsChecked = (g.DefaultInitialDirection == PassDirection.Left);
            DefaultInitialRightRadio.IsChecked = (g.DefaultInitialDirection == PassDirection.Right);

            // プレビューを更新（LoadFromGlobalの最後で呼ぶ）
            // UpdateDefaultDirectionPreview();

            // カウント方式（ラジオ）
            switch (g.DefaultCountType)
            {
                case CountType.Fixed:
                    DefaultFixedRadio.IsChecked = true;
                    break;
                case CountType.PerCard:
                    DefaultPerCardRadio.IsChecked = true;
                    break;
                case CountType.Step:
                    DefaultStepRadio.IsChecked = true;
                    break;
            }

            // Fixed / Step の値
            _fixedSecondsCache = Math.Max(0, g.DefaultFixedSeconds);
            DefaultFixedSecondsBox.Text = _fixedSecondsCache.ToString();
            _baseSecondsCache = Math.Max(0, g.DefaultBaseSeconds);
            DefaultBaseSecondsBox.Text = _baseSecondsCache.ToString();
            _stepDecreaseCache = Math.Max(0, g.DefaultStepDecrease);
            DefaultStepDecreaseBox.Text = _stepDecreaseCache.ToString();
            UpdateStepPreview();

            // PerCard の値
            _perCardCache = (g.DefaultPerCardSeconds ?? new List<int>()).ToList();
            RebuildPerCardInputs();

            // プレビューを更新
            UpdateDefaultDirectionPreview();
            UpdateEstimatedTime();
        }

        private void DefaultPackCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateDefaultDirectionPreview();
            UpdateEstimatedTime();
        }

        private void ApplyDefaultCountTypePanels()
        {
            CaptureCurrentCountTypeValues();

            DefaultFixedPanel.Visibility = Visibility.Collapsed;
            DefaultPerCardPanel.Visibility = Visibility.Collapsed;
            DefaultStepPanel.Visibility = Visibility.Collapsed;

            if (DefaultFixedRadio.IsChecked == true)
                DefaultFixedPanel.Visibility = Visibility.Visible;
            else if (DefaultPerCardRadio.IsChecked == true)
                DefaultPerCardPanel.Visibility = Visibility.Visible;
            else if (DefaultStepRadio.IsChecked == true)
                DefaultStepPanel.Visibility = Visibility.Visible;

            UpdateStepPreview();
            UpdateEstimatedTime();
        }

        private void CaptureCurrentCountTypeValues()
        {
            if (!IsLoaded) return;

            if (DefaultFixedPanel.Visibility == Visibility.Visible)
            {
                TimerSettingsEditorShared.NormalizePositive(
                    DefaultFixedSecondsBox,
                    ref _fixedSecondsCache);
            }
            else if (DefaultPerCardPanel.Visibility == Visibility.Visible)
            {
                TimerSettingsEditorShared.CaptureSecondsInputRows(
                    DefaultPerCardInputs,
                    _perCardCache);
            }
            else if (DefaultStepPanel.Visibility == Visibility.Visible)
            {
                TimerSettingsEditorShared.NormalizeNonNegative(
                    DefaultBaseSecondsBox,
                    ref _baseSecondsCache);
                TimerSettingsEditorShared.NormalizePositive(
                    DefaultStepDecreaseBox,
                    ref _stepDecreaseCache);
            }
        }

        private int GetDefaultCardCount()
        {
            return TimerSettingsEditorShared.GetSelectedInt(DefaultCardCountCombo, 15);
        }

        private void DefaultCardCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            // カード枚数が変わったら、PerCard入力欄の本数が変わる
            RebuildPerCardInputs();
            UpdateStepPreview();
            UpdateEstimatedTime();
        }

        private void DefaultCountType_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyDefaultCountTypePanels();
        }

        private int GetDefaultCardsPerPick()
        {
            return Math.Max(
                1,
                TimerSettingsEditorShared.GetSelectedInt(DefaultCardsPerPickCombo, 1));
        }

        private void DefaultCardsPerPickCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;

            RebuildPerCardInputs();
            UpdateStepPreview();
            UpdateEstimatedTime();
        }

        private void RebuildPerCardInputs()
        {
            if (DefaultPerCardInputs == null) return;

            int cardCount = GetDefaultCardCount();
            int cpp = GetDefaultCardsPerPick();
            int turns = (cardCount + cpp - 1) / cpp; // ceil

            // 表示に必要な分だけ補う。カード枚数を一度減らして戻しても値を保持する。
            while (_perCardCache.Count < turns)
                _perCardCache.Add(0);

            DefaultPerCardInputs.Children.Clear();

            for (int t = 1; t <= turns; t++)
            {
                int idx = t - 1;
                bool isLastTurn = (t == turns);
                string label = PickLabelHelper.BuildTurnLabel(t, cardCount, cpp);

                DefaultPerCardInputs.Children.Add(
                    TimerSettingsEditorShared.CreateSecondsInputRow(
                        label,
                        _perCardCache[idx],
                        isLastTurn,
                        value => _perCardCache[idx] = value,
                        UpdateEstimatedTime));
            }
        }

        private List<int> GetCurrentDefaultPerCardSeconds()
        {
            int turns = PickLabelHelper.TurnCount(
                GetDefaultCardCount(),
                GetDefaultCardsPerPick());
            var values = _perCardCache.Take(turns).ToList();

            while (values.Count < turns) values.Add(0);
            if (values.Count > 0) values[^1] = 0;

            return values;
        }

        private void UpdateStepPreview()
        {
            if (!IsLoaded) return;
            if (!int.TryParse(DefaultBaseSecondsBox.Text, out int baseSec)) baseSec = 0;
            if (!int.TryParse(DefaultStepDecreaseBox.Text, out int step)) step = 0;

            int cardCount = GetDefaultCardCount();
            int cpp = GetDefaultCardsPerPick();

            DefaultStepPreviewText.Text = TimerSettingsEditorShared.BuildStepPreview(
                baseSec,
                step,
                cardCount,
                cpp);
        }

        private void DefaultStepValue_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            TimerSettingsEditorShared.NormalizeNonNegative(
                DefaultBaseSecondsBox,
                ref _baseSecondsCache);
            TimerSettingsEditorShared.NormalizePositive(
                DefaultStepDecreaseBox,
                ref _stepDecreaseCache);

            UpdateStepPreview();
            UpdateEstimatedTime();
        }

        private void DefaultPackIntervalBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            TimerSettingsEditorShared.NormalizePositive(
                DefaultPackIntervalBox,
                ref _packIntervalSecondsCache);

            UpdateEstimatedTime();
        }

        private void DefaultFixedSecondsBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            TimerSettingsEditorShared.NormalizePositive(
                DefaultFixedSecondsBox,
                ref _fixedSecondsCache);

            UpdateEstimatedTime();
        }

        private void DefaultDeckBuildMinutesCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateEstimatedTime();
        }

        private void DefaultDirectionMode_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateDefaultDirectionPreview();
        }

        private void DefaultInitialDirection_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateDefaultDirectionPreview();
        }

        private void UpdateDefaultDirectionPreview()
        {
            if (!IsLoaded) return;
            if (DefaultDirectionPreviewText == null) return;

            int packCount = TimerSettingsEditorShared.GetSelectedInt(DefaultPackCountCombo, 3);
            PassDirectionMode directionMode = (DefaultDirectionFixedRadio.IsChecked == true) 
                ? PassDirectionMode.Fixed 
                : PassDirectionMode.Alternate;
            PassDirection initialDirection = (DefaultInitialRightRadio.IsChecked == true) 
                ? PassDirection.Right 
                : PassDirection.Left;

            DefaultDirectionPreviewText.Text = TimerSettingsEditorShared.BuildDirectionPreview(
                packCount,
                directionMode,
                initialDirection);
        }

        private GlobalSettings BuildGlobalFromUI()
        {
            var g = new GlobalSettings();

            // 音声（変更しない）
            g.DefaultVoice = _mainWindow.Global.DefaultVoice;
            g.DefaultRate = _mainWindow.Global.DefaultRate;
            g.DefaultVolume = _mainWindow.Global.DefaultVolume;

            // Pack / Card
            g.DefaultPackCount = TimerSettingsEditorShared.GetSelectedInt(DefaultPackCountCombo, 3);
            g.DefaultCardCount = GetDefaultCardCount();

            // 1ピック枚数（既定）
            g.DefaultCardsPerPick = GetDefaultCardsPerPick();

            // Interval / DeckBuild
            int.TryParse(DefaultPackIntervalBox.Text, out var intervalSec);
            g.DefaultPackIntervalSeconds = Math.Max(0, intervalSec);

            int deckBuildMinutes = TimerSettingsEditorShared.GetSelectedInt(
                DefaultDeckBuildMinutesCombo,
                0);
            g.DefaultDeckBuildSeconds = Math.Max(0, deckBuildMinutes) * 60;

            // 方向
            g.DefaultDirectionMode =
                (DefaultDirectionFixedRadio.IsChecked == true) ? PassDirectionMode.Fixed : PassDirectionMode.Alternate;

            g.DefaultInitialDirection =
                (DefaultInitialRightRadio.IsChecked == true) ? PassDirection.Right : PassDirection.Left;

            // カウント方式
            if (DefaultFixedRadio.IsChecked == true) g.DefaultCountType = CountType.Fixed;
            else if (DefaultPerCardRadio.IsChecked == true) g.DefaultCountType = CountType.PerCard;
            else g.DefaultCountType = CountType.Step;

            // Fixed
            int.TryParse(DefaultFixedSecondsBox.Text, out var fixedSec);
            g.DefaultFixedSeconds = Math.Max(0, fixedSec);

            // PerCard
            g.DefaultPerCardSeconds = GetCurrentDefaultPerCardSeconds();

            // Step
            int.TryParse(DefaultBaseSecondsBox.Text, out var baseSec);
            int.TryParse(DefaultStepDecreaseBox.Text, out var dec);
            g.DefaultBaseSeconds = baseSec;
            g.DefaultStepDecrease = dec;

            return g;
        }

        private void UpdateEstimatedTime()
        {
            if (!IsLoaded || DefaultEstimatedTimeText == null) return;

            var defaults = BuildGlobalFromUI();
            var previewSettings = new TimerSettings
            {
                PackCount = Math.Max(1, defaults.DefaultPackCount),
                CardCount = Math.Max(1, defaults.DefaultCardCount),
                CardsPerPick = Math.Max(1, defaults.DefaultCardsPerPick),
                PackIntervals = Enumerable.Repeat(
                    Math.Max(0, defaults.DefaultPackIntervalSeconds),
                    Math.Max(0, defaults.DefaultPackCount - 1)).ToList(),
                DeckBuildSeconds = Math.Max(0, defaults.DefaultDeckBuildSeconds),
                CountType = defaults.DefaultCountType,
                FixedSeconds = Math.Max(0, defaults.DefaultFixedSeconds),
                PerCardSeconds = defaults.DefaultPerCardSeconds.ToList(),
                BaseSeconds = Math.Max(0, defaults.DefaultBaseSeconds),
                StepDecrease = Math.Max(0, defaults.DefaultStepDecrease),
                DirectionMode = defaults.DefaultDirectionMode,
                InitialDirection = defaults.DefaultInitialDirection
            };

            DefaultEstimatedTimeText.Text = TimerSettingsEditorShared.FormatEstimatedTime(previewSettings);
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var g = BuildGlobalFromUI();
            // 音声設定を保持
            g.DefaultVoice = _mainWindow.Global.DefaultVoice;
            g.DefaultRate = _mainWindow.Global.DefaultRate;
            g.DefaultVolume = _mainWindow.Global.DefaultVolume;
            _mainWindow.SaveGlobalSettings(g);
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowGlobalSettingsView();
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowTopView();
        }

        private void ResetDefaults_Click(object sender, RoutedEventArgs e)
        {
            // 「新規タイマー作成時の既定値」の初期値
            var defaults = new GlobalSettings();

            // UIと編集中キャッシュに反映する。共有設定は保存時まで変更しない。
            LoadFromGlobal(defaults);

            // ★重要：カウント方式の可変エリア（Fixed/PerCard/Step）表示を必ず更新する
            ApplyDefaultCountTypePanels();
        }
    }
}
