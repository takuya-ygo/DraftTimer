using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace DraftTimer
{
    public partial class DefaultTimerSettingsView : UserControl
    {
        private readonly MainWindow _mainWindow;

        // UIで編集中の PerCard 既定値を保持（保存時に GlobalSettings.DefaultPerCardSeconds に入れる）
        private List<int> _perCardCache = new();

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
        }

        private void LoadFromGlobal(GlobalSettings g)
        {
            // 既定 Pack / Card
            DefaultPackCountCombo.SelectedIndex = Math.Clamp(g.DefaultPackCount, 1, 10) - 1;
            DefaultCardCountCombo.SelectedIndex = Math.Clamp(g.DefaultCardCount, 1, 50) - 1;

            // Interval / DeckBuild
            DefaultPackIntervalBox.Text = Math.Max(0, g.DefaultPackIntervalSeconds).ToString();
            int deckMin = Math.Clamp(g.DefaultDeckBuildSeconds / 60, 0, 60);
            DefaultDeckBuildMinutesCombo.SelectedIndex = deckMin;

            // 1ピック枚数（既定）
            int cpp = Math.Max(1, g.DefaultCardsPerPick);
            foreach (var item in DefaultCardsPerPickCombo.Items)
            {
                if (item is ComboBoxItem cb && cb.Content?.ToString() == cpp.ToString())
                {
                    DefaultCardsPerPickCombo.SelectedItem = cb;
                    break;
                }
            }
            if (DefaultCardsPerPickCombo.SelectedIndex < 0) DefaultCardsPerPickCombo.SelectedIndex = 0;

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
            int fixedSec = Math.Max(0, g.DefaultFixedSeconds);
            DefaultFixedSecondsBox.Text = (fixedSec > 0) ? fixedSec.ToString() : "0";
            int baseSec = Math.Max(0, g.DefaultBaseSeconds);
            DefaultBaseSecondsBox.Text = baseSec.ToString();
            int stepDec = Math.Max(0, g.DefaultStepDecrease);
            DefaultStepDecreaseBox.Text = (stepDec > 0) ? stepDec.ToString() : "0";
            UpdateStepPreview();

            // PerCard の値
            _perCardCache = (g.DefaultPerCardSeconds ?? new List<int>()).ToList();
            RebuildPerCardInputs();

            // プレビューを更新
            UpdateDefaultDirectionPreview();
        }

        private void DefaultPackCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateDefaultDirectionPreview();
        }

        private void ApplyDefaultCountTypePanels()
        {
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
        }

        private int GetDefaultCardCount()
        {
            if (DefaultCardCountCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int value))
            {
                return value;
            }
            return 15;
        }

        private void DefaultCardCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            // カード枚数が変わったら、PerCard入力欄の本数が変わる
            RebuildPerCardInputs();
            UpdateStepPreview();
        }

        private void DefaultCountType_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyDefaultCountTypePanels();
        }

        private int GetDefaultCardsPerPick()
        {
            if (DefaultCardsPerPickCombo?.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int v))
                return Math.Max(1, v);
            return 1;
        }

        private void DefaultCardsPerPickCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;

            RebuildPerCardInputs();
            UpdateStepPreview();
        }

        private void RebuildPerCardInputs()
        {
            if (DefaultPerCardInputs == null) return;

            int cardCount = GetDefaultCardCount();
            int cpp = GetDefaultCardsPerPick();
            int turns = (cardCount + cpp - 1) / cpp; // ceil

            // キャッシュは「手番数」に合わせる（不足は0、余りは切る）
            if (_perCardCache.Count > turns)
                _perCardCache = _perCardCache.Take(turns).ToList();
            while (_perCardCache.Count < turns)
                _perCardCache.Add(0);
            
            // 最後のピックは0秒に設定（N/A表示のため）
            if (_perCardCache.Count > 0)
                _perCardCache[_perCardCache.Count - 1] = 0;

            DefaultPerCardInputs.Children.Clear();

            for (int t = 1; t <= turns; t++)
            {
                int idx = t - 1;
                bool isLastTurn = (t == turns);

                int start = (t - 1) * cpp + 1;
                int end = Math.Min(start + cpp - 1, cardCount);
                int remain = cardCount - (t - 1) * cpp;

                string label = (start == end)
                    ? $"{start}枚目（{remain}枚残）："
                    : $"{start}～{end}枚目（{remain}枚残）：";

                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 2, 0, 2)
                };

                row.Children.Add(new TextBlock
                {
                    Text = label,
                    Width = 150,
                    VerticalAlignment = VerticalAlignment.Center
                });

                if (isLastTurn)
                {
                    // 最後のピックは「N/A」を表示
                    row.Children.Add(new TextBlock
                    {
                        Text = "N/A",
                        Width = 50,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = System.Windows.Media.Brushes.Gray
                    });
                }
                else
                {
                    int defaultValue = _perCardCache[idx];
                    var box = new TextBox
                    {
                        Width = 50,
                        Text = _perCardCache[idx].ToString()
                    };

                    box.LostFocus += (_, __) =>
                    {
                        if (string.IsNullOrWhiteSpace(box.Text))
                        {
                            box.Text = defaultValue.ToString();
                            return;
                        }

                        if (!int.TryParse(box.Text, out int sec) || sec <= 0)
                        {
                            // 無効な入力の場合は既定値に戻す
                            box.Text = defaultValue.ToString();
                            return;
                        }

                        _perCardCache[idx] = sec;
                        defaultValue = sec; // 既定値を更新
                    };

                    row.Children.Add(box);

                    row.Children.Add(new TextBlock
                    {
                        Text = "秒",
                        Margin = new Thickness(6, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                DefaultPerCardInputs.Children.Add(row);
            }
        }

        private void UpdateStepPreview()
        {
            if (!IsLoaded) return;
            if (!int.TryParse(DefaultBaseSecondsBox.Text, out int baseSec)) baseSec = 0;
            if (!int.TryParse(DefaultStepDecreaseBox.Text, out int step)) step = 0;

            int cardCount = GetDefaultCardCount();
            int cpp = GetDefaultCardsPerPick();
            int turns = (cardCount + cpp - 1) / cpp;

            int previewCount = Math.Min(3, turns);

            var sb = new StringBuilder();
            // 計算式の説明を先頭に追加
            sb.AppendLine("1ピックの時間（秒）＝減少量×（パックの残枚数－１）＋下駄秒数");

            for (int t = 1; t <= previewCount; t++)
            {
                int start = (t - 1) * cpp + 1;
                int end = Math.Min(start + cpp - 1, cardCount);
                int remain = cardCount - (t - 1) * cpp;

                string label = (start == end)
                    ? $"{start}枚目（{remain}枚残）"
                    : $"{start}～{end}枚目（{remain}枚残）";

                int sec = baseSec + (turns - t) * step;

                sb.Append($"{label}：{sec}秒");
                if (t < previewCount) sb.AppendLine();
            }
            if (turns > previewCount) sb.AppendLine().Append("…");

            DefaultStepPreviewText.Text = sb.ToString();
        }

        private void DefaultStepValue_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            // BaseSecondsBoxの検証と補正
            if (sender == DefaultBaseSecondsBox || sender == DefaultStepDecreaseBox)
            {
                int defaultValue = _mainWindow.Global.DefaultBaseSeconds;
                if (string.IsNullOrWhiteSpace(DefaultBaseSecondsBox.Text))
                {
                    DefaultBaseSecondsBox.Text = defaultValue.ToString();
                }
                else if (!int.TryParse(DefaultBaseSecondsBox.Text, out int baseSec) || baseSec < 0)
                {
                    DefaultBaseSecondsBox.Text = defaultValue.ToString();
                }
                else
                {
                    _mainWindow.Global.DefaultBaseSeconds = baseSec;
                }
            }

            // StepDecreaseBoxの検証と補正
            if (sender == DefaultBaseSecondsBox || sender == DefaultStepDecreaseBox)
            {
                int defaultValue = _mainWindow.Global.DefaultStepDecrease;
                if (string.IsNullOrWhiteSpace(DefaultStepDecreaseBox.Text))
                {
                    DefaultStepDecreaseBox.Text = defaultValue.ToString();
                }
                else if (!int.TryParse(DefaultStepDecreaseBox.Text, out int step) || step <= 0)
                {
                    DefaultStepDecreaseBox.Text = defaultValue.ToString();
                }
                else
                {
                    _mainWindow.Global.DefaultStepDecrease = step;
                }
            }

            UpdateStepPreview();
        }

        private void DefaultPackIntervalBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            int defaultValue = _mainWindow.Global.DefaultPackIntervalSeconds;
            if (string.IsNullOrWhiteSpace(DefaultPackIntervalBox.Text))
            {
                DefaultPackIntervalBox.Text = defaultValue.ToString();
            }
            else if (!int.TryParse(DefaultPackIntervalBox.Text, out int value) || value <= 0)
            {
                DefaultPackIntervalBox.Text = defaultValue.ToString();
            }
            else
            {
                _mainWindow.Global.DefaultPackIntervalSeconds = value;
            }
        }

        private void DefaultFixedSecondsBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            int defaultValue = _mainWindow.Global.DefaultFixedSeconds;
            if (string.IsNullOrWhiteSpace(DefaultFixedSecondsBox.Text))
            {
                DefaultFixedSecondsBox.Text = defaultValue.ToString();
            }
            else if (!int.TryParse(DefaultFixedSecondsBox.Text, out int value) || value <= 0)
            {
                DefaultFixedSecondsBox.Text = defaultValue.ToString();
            }
            else
            {
                _mainWindow.Global.DefaultFixedSeconds = value;
            }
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

            int packCount = DefaultPackCountCombo.SelectedIndex + 1;
            if (packCount < 1) packCount = 1;
            int previewCount = Math.Min(3, packCount);

            PassDirectionMode directionMode = (DefaultDirectionFixedRadio.IsChecked == true) 
                ? PassDirectionMode.Fixed 
                : PassDirectionMode.Alternate;
            PassDirection initialDirection = (DefaultInitialRightRadio.IsChecked == true) 
                ? PassDirection.Right 
                : PassDirection.Left;

            var sb = new StringBuilder();
            for (int pack = 1; pack <= previewCount; pack++)
            {
                string direction;
                if (directionMode == PassDirectionMode.Fixed)
                {
                    direction = (initialDirection == PassDirection.Left) ? "左" : "右";
                }
                else // Alternate
                {
                    // 奇数パックは初期方向、偶数パックは反転
                    if (pack % 2 == 1) // 1, 3, 5...
                    {
                        direction = (initialDirection == PassDirection.Left) ? "左" : "右";
                    }
                    else // 2, 4, 6...
                    {
                        direction = (initialDirection == PassDirection.Left) ? "右" : "左";
                    }
                }

                sb.Append($"{pack}パック目：{direction}");
                if (pack < previewCount) sb.AppendLine();
            }
            if (packCount > previewCount) sb.AppendLine().Append("…");

            DefaultDirectionPreviewText.Text = sb.ToString();
        }

        private GlobalSettings BuildGlobalFromUI()
        {
            var g = new GlobalSettings();

            // 音声（変更しない）
            g.DefaultVoice = _mainWindow.Global.DefaultVoice;
            g.DefaultRate = _mainWindow.Global.DefaultRate;
            g.DefaultVolume = _mainWindow.Global.DefaultVolume;

            // Pack / Card
            g.DefaultPackCount = DefaultPackCountCombo.SelectedIndex + 1;
            g.DefaultCardCount = GetDefaultCardCount();

            // 1ピック枚数（既定）
            if (DefaultCardsPerPickCombo.SelectedItem is ComboBoxItem cppItem &&
                int.TryParse(cppItem.Content?.ToString(), out int v))
            {
                g.DefaultCardsPerPick = Math.Max(1, v);
            }
            else
            {
                g.DefaultCardsPerPick = 1;
            }

            // Interval / DeckBuild
            int.TryParse(DefaultPackIntervalBox.Text, out var intervalSec);
            g.DefaultPackIntervalSeconds = Math.Max(0, intervalSec);

            if (DefaultDeckBuildMinutesCombo.SelectedItem is ComboBoxItem mItem &&
                int.TryParse(mItem.Content?.ToString(), out int minutes))
            {
                g.DefaultDeckBuildSeconds = Math.Max(0, minutes) * 60;
            }
            else
            {
                g.DefaultDeckBuildSeconds = 0;
            }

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
            g.DefaultPerCardSeconds = _perCardCache.ToList();

            // Step
            int.TryParse(DefaultBaseSecondsBox.Text, out var baseSec);
            int.TryParse(DefaultStepDecreaseBox.Text, out var dec);
            g.DefaultBaseSeconds = baseSec;
            g.DefaultStepDecrease = dec;

            return g;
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

            // UIへ反映（音声設定は保持）
            var currentVoice = _mainWindow.Global.DefaultVoice;
            var currentRate = _mainWindow.Global.DefaultRate;
            var currentVolume = _mainWindow.Global.DefaultVolume;

            LoadFromGlobal(defaults);

            // 音声設定を復元
            _mainWindow.Global.DefaultVoice = currentVoice;
            _mainWindow.Global.DefaultRate = currentRate;
            _mainWindow.Global.DefaultVolume = currentVolume;

            // ★重要：カウント方式の可変エリア（Fixed/PerCard/Step）表示を必ず更新する
            ApplyDefaultCountTypePanels();
        }
    }
}

