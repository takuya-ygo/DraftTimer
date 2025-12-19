using System;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;


namespace DraftTimer
{
    public partial class SettingsView : UserControl
    {
        private readonly MainWindow _mainWindow;

        private TimerSettings? _editingSettings;
        private bool _isCopyMode = false;
        private bool IsEditMode => _editingSettings != null && !_isCopyMode;
        private List<int> _intervalCache = new();  // パック間インターバルの一時保持
                                                   // ★追加：回す方向（新規時の初期値保持用）
        private PassDirectionMode _directionMode = PassDirectionMode.Alternate;
        private PassDirection _initialDirection = PassDirection.Left;
        private int _cardsPerPick = 1;

        public SettingsView(MainWindow mainWindow, TimerSettings? settings = null, bool isCopy = false)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _editingSettings = settings;
            _isCopyMode = isCopy;

            if (IsEditMode)
            {
                LoadFromSettings(settings!);
            }
            else if (_isCopyMode && settings != null)
            {
                // コピーモード：コピー元の設定を引き継ぐ
                LoadFromSettingsForCopy(settings);
            }
            else
            {
                InitializeDefaultsFromGlobal(); // ★後述
            }

            // ★ここで一度だけUIを構築（Load/Defaultsで作ったキャッシュを使う）
            RebuildIntervalInputs();
        }
        private void InitializeDefaultsFromGlobal()
        {
            var g = _mainWindow.Global;

            // タイマー名（これは全体設定と同期しないので従来通り）
            //TimerNameBox.Text = $"タイマー{DateTime.Now:yyyyMMddHHmmss}";
            // ★ 既存タイマー数 + 1
            int nextNumber = _mainWindow.Timers.Count + 1;
            TimerNameBox.Text = $"タイマー（{nextNumber}）";

            // ===== PackCount / CardCount =====
            int packCount = Math.Clamp(g.DefaultPackCount, 1, 10);
            PackCountCombo.SelectedIndex = packCount - 1;

            int cardCount = Math.Clamp(g.DefaultCardCount, 1, 50);
            CardCountCombo.SelectedIndex = cardCount - 1;

            // ===== 1ピック獲得枚数 =====
            _cardsPerPick = Math.Max(1, g.DefaultCardsPerPick);
            foreach (var item in CardsPerPickCombo.Items)
            {
                if (item is ComboBoxItem cb && cb.Content?.ToString() == _cardsPerPick.ToString())
                {
                    CardsPerPickCombo.SelectedItem = cb;
                    break;
                }
            }
            if (CardsPerPickCombo.SelectedIndex < 0) CardsPerPickCombo.SelectedIndex = 0;

            // ===== パック間インターバル（packCount-1個） =====
            _intervalCache = new List<int>();
            for (int i = 0; i < packCount - 1; i++)
                _intervalCache.Add(Math.Max(0, g.DefaultPackIntervalSeconds));

            // ===== 回す方向 =====
            _directionMode = g.DefaultDirectionMode;
            _initialDirection = g.DefaultInitialDirection;

            DirectionAlternateRadio.IsChecked = (_directionMode == PassDirectionMode.Alternate);
            DirectionFixedRadio.IsChecked = (_directionMode == PassDirectionMode.Fixed);
            InitialLeftRadio.IsChecked = (_initialDirection == PassDirection.Left);
            InitialRightRadio.IsChecked = (_initialDirection == PassDirection.Right);

            // ===== デッキ構築（秒→分） =====
            int deckMin = Math.Clamp(g.DefaultDeckBuildSeconds / 60, 0, 60);
            DeckBuildMinutesCombo.SelectedIndex = deckMin;

            // ===== カウント方式（既定） =====
            // 方式ごとの既定値も先に保持しておく
            _fixedSeconds = Math.Max(0, g.DefaultFixedSeconds);
            _stepBaseSeconds = g.DefaultBaseSeconds;
            _stepDecrease = g.DefaultStepDecrease;

            switch (g.DefaultCountType)
            {
                case CountType.Fixed:
                    FixedRadio.IsChecked = true;
                    ApplyCountType("固定");
                    FixedSecondsBox.Text = _fixedSeconds.ToString();
                    break;

                case CountType.PerCard:
                    PerCardRadio.IsChecked = true;
                    ApplyCountType("個別");
                    // PerCard の初期値を Global から反映
                    ApplyGlobalPerCardDefaultsToUI(cardCount, g);
                    break;

                case CountType.Step:
                    StepRadio.IsChecked = true;
                    ApplyCountType("階段");
                    BaseSecondsBox.Text = _stepBaseSeconds.ToString();
                    StepDecreaseBox.Text = _stepDecrease.ToString();
                    UpdateStepPreview();
                    break;
            }
        }
        private void ApplyGlobalPerCardDefaultsToUI(int cardCount, GlobalSettings g)
        {
            // まず入力欄を作る（BuildPerCardInputs は cardsPerPick を見て turns 行を作る）
            BuildPerCardInputs(cardCount);

            int cpp = GetCardsPerPick(); // SettingsView 側にあるやつ
            int turns = (cardCount + cpp - 1) / cpp; // ceil(cardCount / cpp)

            // Globalの既定秒数（不足は0埋め、余りは切る）※turns基準
            var src = (g.DefaultPerCardSeconds ?? new List<int>()).ToList();

            while (src.Count < turns) src.Add(0);
            if (src.Count > turns) src = src.Take(turns).ToList();

            for (int i = 0; i < turns && i < PerCardInputs.Children.Count; i++)
            {
                if (PerCardInputs.Children[i] is StackPanel panel &&
                    panel.Children.Count >= 2 &&
                    panel.Children[1] is TextBox box)
                {
                    box.Text = src[i].ToString();
                }
            }
        }

        private void LoadFromSettingsForCopy(TimerSettings s)
        {
            // コピーモード：タイマー名に"（数字）"を付与
            string baseName = s.TimerName;
            string uniqueName = baseName;
            int counter = 1;

            // 同名のタイマーが存在する限り、番号を増やして重複を避ける
            while (_mainWindow.Timers.Any(t => t.TimerName == uniqueName))
            {
                uniqueName = $"{baseName}（{counter}）";
                counter++;
            }

            TimerNameBox.Text = uniqueName;

            // その他の設定はLoadFromSettingsと同じ処理
            LoadFromSettingsCommon(s);
        }

        private void LoadFromSettings(TimerSettings s)
        {
            TimerNameBox.Text = s.TimerName;
            LoadFromSettingsCommon(s);
        }

        private void LoadFromSettingsCommon(TimerSettings s)
        {
            // ★編集時：Overrideがあればそれ、無ければGlobal既定を初期表示にする
            var g = _mainWindow.Global;
            var effectiveVoice = !string.IsNullOrWhiteSpace(s.VoiceOverride) ? s.VoiceOverride! : g.DefaultVoice;
            //SelectVoice(effectiveVoice);
            PackCountCombo.SelectedIndex = Math.Max(0, s.PackCount - 1);
            _intervalCache = (s.PackIntervals ?? new List<int>()).ToList();
            RebuildIntervalInputs();

            CardCountCombo.SelectedIndex = Math.Max(0, s.CardCount - 1);

            // ★方向仕様の復元
            _directionMode = s.DirectionMode;
            _initialDirection = s.InitialDirection;

            DirectionAlternateRadio.IsChecked = (_directionMode == PassDirectionMode.Alternate);
            DirectionFixedRadio.IsChecked = (_directionMode == PassDirectionMode.Fixed);

            InitialLeftRadio.IsChecked = (_initialDirection == PassDirection.Left);
            InitialRightRadio.IsChecked = (_initialDirection == PassDirection.Right);

            // プレビューを更新
            UpdateDirectionPreview();

            // デッキ構築（秒→分）
            int deckMin = Math.Max(0, s.DeckBuildSeconds / 60);

            // 0〜60分の ComboBoxItem を並べている前提なら SelectedIndex がそのまま分になる
            if (DeckBuildMinutesCombo != null)
            {
                if (deckMin >= 0 && deckMin <= 60)
                    DeckBuildMinutesCombo.SelectedIndex = deckMin;
                else
                    DeckBuildMinutesCombo.SelectedIndex = 0; // 範囲外は保険で0
            }
            // 1ピック獲得枚数
            _cardsPerPick = Math.Max(1, s.CardsPerPick);
            foreach (var item in CardsPerPickCombo.Items)
            {
                if (item is ComboBoxItem cb && cb.Content?.ToString() == _cardsPerPick.ToString())
                {
                    CardsPerPickCombo.SelectedItem = cb;
                    break;
                }
            }
            if (CardsPerPickCombo.SelectedIndex < 0) CardsPerPickCombo.SelectedIndex = 0;

            //音声選択（一致する ComboBoxItem を探す）
            //foreach (var item in VoiceComboBox.Items)
            //{
            //    if (item is ComboBoxItem cb && (cb.Content?.ToString() ?? "") == effectiveVoice)
            //    {
            //        VoiceComboBox.SelectedItem = cb;
            //        break;
            //    }
            //}
            //if (VoiceComboBox.SelectedIndex < 0 && VoiceComboBox.Items.Count > 0)
            //    VoiceComboBox.SelectedIndex = 0;

            // カウント方式ごとに復元
            switch (s.CountType)
            {
                case CountType.Fixed:
                    FixedRadio.IsChecked = true;   // ★追加
                    ApplyCountType("固定");
                    FixedSecondsBox.Text = s.FixedSeconds.ToString();
                    break;

                case CountType.PerCard:
                    PerCardRadio.IsChecked = true;   // ★追加
                    ApplyCountType("個別");
                    RestorePerCardSeconds(s.PerCardSeconds, s.CardCount);
                    break;

                case CountType.Step:
                    StepRadio.IsChecked = true;   // ★追加
                    ApplyCountType("階段");
                    BaseSecondsBox.Text = s.BaseSeconds.ToString();
                    StepDecreaseBox.Text = s.StepDecrease.ToString();
                    UpdateStepPreview();
                    break;
            }
        }
        private int GetDeckBuildSeconds()
        {
            if (DeckBuildMinutesCombo?.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int minutes))
            {
                return Math.Max(0, minutes) * 60;
            }
            return 0;
        }

        private List<int> ReadPerCardSeconds()
        {
            var list = new List<int>();

            foreach (StackPanel panel in PerCardInputs.Children)
            {
                // 最後のピックかどうかは、TextBoxがあるかどうかで判定
                if (panel.Children.Count >= 2 && panel.Children[1] is TextBox box &&
                    int.TryParse(box.Text, out int sec))
                {
                    list.Add(sec);
                }
                else
                {
                    // 最後のピックの場合は0秒
                    list.Add(0);
                }
            }

            return list;
        }




        /* =========================
         * 初期化
         * ========================= */
        private void InitializeDefaults()
        {
            var g = _mainWindow.Global;

            // タイマー名（これは同期対象外なので今まで通り自動生成）
            TimerNameBox.Text = $"タイマー{DateTime.Now:yyyyMMddHHmmss}";

            // パック数
            int packCount = Math.Clamp(g.DefaultPackCount, 1, 10);
            PackCountCombo.SelectedIndex = packCount - 1;

            // カード枚数
            int cardCount = Math.Clamp(g.DefaultCardCount, 1, 50);
            CardCountCombo.SelectedIndex = cardCount - 1;

            // パック間インターバル（packCount-1 個）
            _intervalCache = new List<int>();
            for (int i = 0; i < packCount - 1; i++)
                _intervalCache.Add(Math.Max(0, g.DefaultPackIntervalSeconds));

            // 方向
            _directionMode = g.DefaultDirectionMode;
            _initialDirection = g.DefaultInitialDirection;

            DirectionAlternateRadio.IsChecked = (_directionMode == PassDirectionMode.Alternate);
            DirectionFixedRadio.IsChecked = (_directionMode == PassDirectionMode.Fixed);

            InitialLeftRadio.IsChecked = (_initialDirection == PassDirection.Left);
            InitialRightRadio.IsChecked = (_initialDirection == PassDirection.Right);

            // プレビューを更新
            UpdateDirectionPreview();

            // デッキ構築（秒→分）
            int deckMin = Math.Clamp(g.DefaultDeckBuildSeconds / 60, 0, 60);
            DeckBuildMinutesCombo.SelectedIndex = deckMin;

            // カウント方式＋各方式の既定値
            _fixedSeconds = Math.Max(0, g.DefaultFixedSeconds);
            _stepBaseSeconds = g.DefaultBaseSeconds;
            _stepDecrease = g.DefaultStepDecrease;

            switch (g.DefaultCountType)
            {
                case CountType.Fixed:
                    FixedRadio.IsChecked = true;
                    ApplyCountType("固定");
                    FixedSecondsBox.Text = _fixedSeconds.ToString();
                    break;

                case CountType.PerCard:
                    PerCardRadio.IsChecked = true;
                    ApplyCountType("個別");
                    // Globalの既定PerCardを反映（足りない分は0、余った分は切る）
                    BuildPerCardInputs(GetCardCount());
                    ApplyGlobalPerCardDefaults(g.DefaultPerCardSeconds);
                    break;

                case CountType.Step:
                    StepRadio.IsChecked = true;
                    ApplyCountType("階段");
                    BaseSecondsBox.Text = _stepBaseSeconds.ToString();
                    StepDecreaseBox.Text = _stepDecrease.ToString();
                    UpdateStepPreview();
                    break;
            }
        }
        private void ApplyGlobalPerCardDefaults(List<int> defaults)
        {
            for (int i = 0; i < PerCardInputs.Children.Count; i++)
            {
                int sec = (i < defaults.Count) ? defaults[i] : 0;

                if (PerCardInputs.Children[i] is StackPanel panel &&
                    panel.Children.Count >= 2 &&
                    panel.Children[1] is TextBox box)
                {
                    box.Text = sec.ToString();
                }
            }
        }


        private void SettingsView_Loaded(object sender, RoutedEventArgs e)
        {
            // 新規作成は、コンストラクタ側(InitializeDefaultsFromGlobal)で全部セット済みなので何もしない
            if (!IsEditMode)
            {
                // プレビューを更新
                UpdateDirectionPreview();
                return;
            }

            // 編集時：階段ならプレビューだけ保証
            if (_editingSettings?.CountType == CountType.Step)
            {
                // UIが完全に構築された後に実行するため Dispatcher 経由
                Dispatcher.BeginInvoke(new Action(UpdateStepPreview));
            }

            // プレビューを更新
            UpdateDirectionPreview();
        }

        /* =========================
         * 画面遷移
         * ========================= */
        private void Back_Click(object sender, RoutedEventArgs e)
        {
            // 編集していたならそれを選択、新規なら先頭選択
            _mainWindow.ShowSettingsListView(_editingSettings);
        }

        /* =========================
         * カウント方式切替
         * ========================= */
        private void CountType_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            if (sender is RadioButton rb)
            {
                ApplyCountType(rb.Content?.ToString());
            }
        }

        private void ApplyCountType(string? type)
        {
            FixedPanel.Visibility = Visibility.Collapsed;
            PerCardPanel.Visibility = Visibility.Collapsed;
            StepPanel.Visibility = Visibility.Collapsed;

            switch (type)
            {
                case "固定":
                    FixedPanel.Visibility = Visibility.Visible;
                    FixedSecondsBox.Text = _fixedSeconds.ToString();
                    break;

                case "個別":
                    PerCardPanel.Visibility = Visibility.Visible;
                    BuildPerCardInputs(GetCardCount());
                    // ★新規作成時だけ、全体設定の既定を反映したい
                    if (!IsEditMode)
                    {
                        ApplyGlobalPerCardDefaultsToUI(GetCardCount(), _mainWindow.Global);
                    }
                    break;

                case "階段":
                    StepPanel.Visibility = Visibility.Visible;
                    BaseSecondsBox.Text = _stepBaseSeconds.ToString();
                    StepDecreaseBox.Text = _stepDecrease.ToString();
                    UpdateStepPreview();
                    break;
            }
        }

        /* =========================
         * 個別方式（統合版）
         * ========================= */
        private readonly int[] DefaultPerCardSeconds =
        {
            40, 40, 35, 30, 25,
            25, 20, 20, 15, 10,
            10, 5, 5, 5
        };
        private int GetCardsPerPick()
        {
            if (CardsPerPickCombo?.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int v))
                return Math.Max(1, v);
            return 1;
        }


        private void BuildPerCardInputs(int cardCount)
        {
            var existingValues = GetCurrentPerCardSeconds();
            PerCardInputs.Children.Clear();

            int cpp = GetCardsPerPick();
            int turns = PickLabelHelper.TurnCount(cardCount, cpp);

            for (int t = 1; t <= turns; t++)
            {
                int idx = t - 1;
                bool isLastTurn = (t == turns);

                int sec = (idx < existingValues.Count) ? existingValues[idx]
                        : (idx < DefaultPerCardSeconds.Length) ? DefaultPerCardSeconds[idx]
                        : 0;

                var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };

                panel.Children.Add(new TextBlock
                {
                    Text = PickLabelHelper.BuildTurnLabel(t, cardCount, cpp),
                    Width = 150,
                    VerticalAlignment = VerticalAlignment.Center
                });

                if (isLastTurn)
                {
                    // 最後のピックは「N/A」を表示
                    panel.Children.Add(new TextBlock
                    {
                        Text = "N/A",
                        Width = 50,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = System.Windows.Media.Brushes.Gray
                    });
                }
                else
                {
                    int defaultValue = sec;
                    var box = new TextBox { Width = 50, Text = sec.ToString() };
                    
                    box.LostFocus += (_, __) =>
                    {
                        if (string.IsNullOrWhiteSpace(box.Text))
                        {
                            box.Text = defaultValue.ToString();
                            return;
                        }

                        if (!int.TryParse(box.Text, out int v) || v <= 0)
                        {
                            // 無効な入力の場合は既定値に戻す
                            box.Text = defaultValue.ToString();
                            return;
                        }

                        defaultValue = v; // 既定値を更新
                    };

                    panel.Children.Add(box);

                    panel.Children.Add(new TextBlock
                    {
                        Text = "秒",
                        Margin = new Thickness(4, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                PerCardInputs.Children.Add(panel);
            }
        }
        /* =========================
         * カード枚数変更
         * ========================= */
        private void CardCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;

            if (PerCardPanel.Visibility == Visibility.Visible)
            {
                BuildPerCardInputs(GetCardCount());
            }

            if (StepPanel.Visibility == Visibility.Visible)
            {
                UpdateStepPreview();
            }
        }

        private int GetCardCount()
        {
            if (CardCountCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int value))
            {
                return value;
            }

            return 15;
        }

        /* =========================
         * 階段方式
         * ========================= */
        private void StepValue_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            // BaseSecondsBoxの検証と補正
            if (sender == BaseSecondsBox || sender == StepDecreaseBox)
            {
                if (string.IsNullOrWhiteSpace(BaseSecondsBox.Text))
                {
                    BaseSecondsBox.Text = _stepBaseSeconds.ToString();
                }
                else if (!int.TryParse(BaseSecondsBox.Text, out int baseSec) || baseSec < 0)
                {
                    BaseSecondsBox.Text = _stepBaseSeconds.ToString();
                }
                else
                {
                    _stepBaseSeconds = baseSec;
                }
            }

            // StepDecreaseBoxの検証と補正
            if (sender == BaseSecondsBox || sender == StepDecreaseBox)
            {
                if (string.IsNullOrWhiteSpace(StepDecreaseBox.Text))
                {
                    StepDecreaseBox.Text = _stepDecrease.ToString();
                }
                else if (!int.TryParse(StepDecreaseBox.Text, out int step) || step <= 0)
                {
                    StepDecreaseBox.Text = _stepDecrease.ToString();
                }
                else
                {
                    _stepDecrease = step;
                }
            }

            UpdateStepPreview();
        }

        private void UpdateStepPreview()
        {
            if (!IsLoaded) return;

            if (!int.TryParse(BaseSecondsBox.Text, out int baseSec)) return;
            if (!int.TryParse(StepDecreaseBox.Text, out int step)) return;

            int cardCount = GetCardCount();
            int cpp = GetCardsPerPick();
            int turns = PickLabelHelper.TurnCount(cardCount, cpp);

            int previewCount = Math.Min(3, turns);
            var sb = new StringBuilder();

            // 計算式の説明を先頭に追加
            sb.AppendLine("1ピックの時間（秒）＝減少量×（パックの残枚数－１）＋下駄秒数");

            for (int t = 1; t <= previewCount; t++)
            {
                int remaining = cardCount - (t - 1) * cpp;
                if (remaining < 1) remaining = 1;

                int sec = baseSec + (remaining - 1) * step;

                string label = PickLabelHelper.BuildTurnLabel(t, cardCount, cpp).Replace("：", "");
                sb.Append($"{label}{sec}秒");
                if (t < previewCount) sb.AppendLine();
            }
            if (turns > previewCount) sb.AppendLine().Append("…");

            StepPreviewText.Text = sb.ToString();
        }



        private List<int> GetCurrentPerCardSeconds()
        {
            var list = new List<int>();

            foreach (var child in PerCardInputs.Children)
            {
                if (child is StackPanel panel &&
                    panel.Children.OfType<TextBox>().FirstOrDefault() is TextBox box &&
                    int.TryParse(box.Text, out int value))
                {
                    list.Add(value);
                }
            }

            return list;
        }

        // 固定
        private int _fixedSeconds = 10;

        // 階段
        private int _stepBaseSeconds = 0;
        private int _stepDecrease = 3;

        private void FixedSecondsBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(FixedSecondsBox.Text))
            {
                FixedSecondsBox.Text = _fixedSeconds.ToString();
                return;
            }

            if (!int.TryParse(FixedSecondsBox.Text, out int value) || value <= 0)
            {
                // 無効な入力の場合は既定値に戻す
                FixedSecondsBox.Text = _fixedSeconds.ToString();
                return;
            }

            _fixedSeconds = value;
        }

        //public enum CountType
        //{
        //    Fixed,
        //    PerCard,
        //    Step
        //}

        //public class TimerSettings
        //{
        //    public string TimerName { get; set; } = "";
        //    public int PackCount { get; set; }
        //    public int CardCount { get; set; }
        //    public CountType CountType { get; set; }

        //    public int FixedSeconds { get; set; }
        //    public List<int> PerCardSeconds { get; set; } = new();
        //    public int BaseSeconds { get; set; }
        //    public int StepDecrease { get; set; }

        //    public string Voice { get; set; } = "";
        //}


        private void Save_Click(object sender, RoutedEventArgs e)
        {
            TimerSettings target;
            
            if (IsEditMode)
            {
                // 編集モード：同じオブジェクトを書き換える
                target = _editingSettings!;
            }
            else
            {
                // 新規作成またはコピーモード：新しいオブジェクトを作成
                target = new TimerSettings();
            }

            ApplyUIToSettings(target);

            // 新規作成時（コピーモード含む）、同名のタイマーが既に存在する場合は番号を付与
            if (!IsEditMode)
            {
                string baseName = target.TimerName;
                string uniqueName = baseName;
                int counter = 1;

                // 同名のタイマーが存在する限り、番号を増やして重複を避ける
                while (_mainWindow.Timers.Any(t => t.TimerName == uniqueName))
                {
                    uniqueName = $"{baseName}（{counter}）";
                    counter++;
                }

                target.TimerName = uniqueName;
            }

            _mainWindow.SaveTimer(target, IsEditMode);
        }
        private void ApplyUIToSettings(TimerSettings s)
        {
            // 名前
            s.TimerName = TimerNameBox.Text;

            // パック数
            s.PackCount = PackCountCombo.SelectedIndex + 1;
            s.PackIntervals = _intervalCache.ToList();

            // カード枚数
            s.CardCount = GetCardCount();

            // ピック枚数
            s.CardsPerPick = Math.Max(1, _cardsPerPick);

            // ★方向仕様を保存
            s.DirectionMode = _directionMode;
            s.InitialDirection = _initialDirection;
            // デッキ構築（分→秒）
            s.DeckBuildSeconds = GetDeckBuildSeconds();

            // カウント方式（表示されているパネルで判断）
            if (FixedPanel.Visibility == Visibility.Visible)
            {
                s.CountType = CountType.Fixed;
                int.TryParse(FixedSecondsBox.Text, out int sec);
                s.FixedSeconds = sec;
            }
            else if (PerCardPanel.Visibility == Visibility.Visible)
            {
                s.CountType = CountType.PerCard;
                s.PerCardSeconds = ReadPerCardSecondsFromUI();
            }
            else
            {
                s.CountType = CountType.Step;
                int.TryParse(BaseSecondsBox.Text, out int baseSec);
                int.TryParse(StepDecreaseBox.Text, out int step);
                s.BaseSeconds = baseSec;
                s.StepDecrease = step;
            }
        }

        private List<int> ReadPerCardSecondsFromUI()
        {
            var list = new List<int>();

            foreach (var child in PerCardInputs.Children)
            {
                if (child is StackPanel panel)
                {
                    // 最後のピックかどうかは、TextBoxがあるかどうかで判定
                    // TextBoxがある = 最後のピックではない
                    // TextBoxがない（N/AのTextBlockがある）= 最後のピック
                    if (panel.Children.Count >= 2 && panel.Children[1] is TextBox box &&
                        int.TryParse(box.Text, out int sec))
                    {
                        list.Add(sec);
                    }
                    else
                    {
                        // 最後のピックの場合は0秒
                        list.Add(0);
                    }
                }
                else
                {
                    list.Add(0);
                }
            }

            return list;
        }

        private void RestorePerCardSeconds(List<int> seconds, int cardCount)
        {
            // まず cardCount 枚分の入力欄を作る（あなたの既存メソッドに合わせてどちらかを呼ぶ）
            // BuildPerCardInputs() が cardCount を参照して作れるならそれでOK
            BuildPerCardInputs(cardCount);

            for (int i = 0; i < seconds.Count && i < PerCardInputs.Children.Count; i++)
            {
                if (PerCardInputs.Children[i] is StackPanel panel &&
                    panel.Children.Count >= 2 &&
                    panel.Children[1] is TextBox box)  // TextBoxがある場合のみ（最後のピックはN/Aなのでスキップ）
                {
                    box.Text = seconds[i].ToString();
                }
            }
        }

        private void PackCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            RebuildIntervalInputs();
            UpdateDirectionPreview();
        }

        private void CardsPerPickCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;

            if (CardsPerPickCombo.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int v))
            {
                _cardsPerPick = Math.Max(1, v);
            }

            if (PerCardPanel.Visibility == Visibility.Visible)
                BuildPerCardInputs(GetCardCount());

            if (StepPanel.Visibility == Visibility.Visible)
                UpdateStepPreview();
        }

        private int GetPackCount()
        {
            if (PackCountCombo?.SelectedItem is ComboBoxItem item &&
                int.TryParse(item.Content?.ToString(), out int value))
            {
                return value;
            }
            return 3; // 保険（SelectedIndex=2 相当）
        }
        private void DirectionMode_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            if (DirectionAlternateRadio.IsChecked == true)
                _directionMode = PassDirectionMode.Alternate;
            else if (DirectionFixedRadio.IsChecked == true)
                _directionMode = PassDirectionMode.Fixed;

            UpdateDirectionPreview();
        }

        private void InitialDirection_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            if (InitialLeftRadio.IsChecked == true)
                _initialDirection = PassDirection.Left;
            else if (InitialRightRadio.IsChecked == true)
                _initialDirection = PassDirection.Right;

            UpdateDirectionPreview();
        }

        private void UpdateDirectionPreview()
        {
            if (!IsLoaded) return;
            if (DirectionPreviewText == null) return;

            int packCount = GetPackCount();
            int previewCount = Math.Min(3, packCount);

            var sb = new StringBuilder();
            for (int pack = 1; pack <= previewCount; pack++)
            {
                string direction;
                if (_directionMode == PassDirectionMode.Fixed)
                {
                    direction = (_initialDirection == PassDirection.Left) ? "左" : "右";
                }
                else // Alternate
                {
                    // 奇数パックは初期方向、偶数パックは反転
                    if (pack % 2 == 1) // 1, 3, 5...
                    {
                        direction = (_initialDirection == PassDirection.Left) ? "左" : "右";
                    }
                    else // 2, 4, 6...
                    {
                        direction = (_initialDirection == PassDirection.Left) ? "右" : "左";
                    }
                }

                sb.Append($"{pack}パック目：{direction}");
                if (pack < previewCount) sb.AppendLine();
            }
            if (packCount > previewCount) sb.AppendLine().Append("…");

            DirectionPreviewText.Text = sb.ToString();
        }

        private void RebuildIntervalInputs()
        {
            if (IntervalPanel == null || IntervalInputs == null) return;

            int packCount = GetPackCount();
            int needed = packCount - 1;

            IntervalInputs.Children.Clear();

            // 1パックなら表示しない
            if (needed <= 0)
            {
                IntervalPanel.Visibility = Visibility.Collapsed;
                _intervalCache.Clear(); // 表示しないのでキャッシュもクリア（任意）
                return;
            }

            IntervalPanel.Visibility = Visibility.Visible;

            // キャッシュを「必要数」に合わせる（増えた分は60で埋める / 減った分は切る）
            if (_intervalCache.Count > needed)
                _intervalCache = _intervalCache.Take(needed).ToList();

            while (_intervalCache.Count < needed)
                //_intervalCache.Add(60); // ★デフォルト60秒
            _intervalCache.Add(Math.Max(0, _mainWindow.Global.DefaultPackIntervalSeconds));

            // UI生成
            for (int i = 1; i <= needed; i++)
            {
                int idx = i - 1;

                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 2, 0, 2)
                };

                row.Children.Add(new TextBlock
                {
                    Text = $"{i}パック目後：",
                    Width = 90,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var box = new TextBox
                {
                    Width = 50,
                    Text = _intervalCache[idx].ToString()
                };

                int defaultValue = _intervalCache[idx];

                // 入力変更をキャッシュに反映
                box.LostFocus += (_, __) =>
                {
                    if (string.IsNullOrWhiteSpace(box.Text))
                    {
                        box.Text = defaultValue.ToString();
                        return;
                    }

                    if (!int.TryParse(box.Text, out int v) || v <= 0)
                    {
                        // 無効な入力の場合は既定値に戻す
                        box.Text = defaultValue.ToString();
                        return;
                    }

                    _intervalCache[idx] = v;
                    defaultValue = v; // 既定値を更新
                };

                row.Children.Add(box);

                row.Children.Add(new TextBlock
                {
                    Text = "秒",
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });

                IntervalInputs.Children.Add(row);
            }
        }



    }
}
