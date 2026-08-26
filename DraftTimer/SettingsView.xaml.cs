using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;


namespace DraftTimer
{
    public partial class SettingsView : UserControl
    {
        private const int MaxTimerNameLength = 30;

        private readonly MainWindow _mainWindow;

        private TimerSettings? _editingSettings;
        private bool _isCopyMode = false;
        private bool IsEditMode => _editingSettings != null && !_isCopyMode;
        private List<int> _intervalCache = new();  // パック間インターバルの一時保持
        private List<int> _perCardSeedValues = new();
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
            TimerSettingsEditorShared.SelectInt(CardsPerPickCombo, _cardsPerPick, 1, 5);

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
            _perCardSeedValues = (g.DefaultPerCardSeconds ?? new List<int>()).ToList();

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
            _perCardSeedValues = (g.DefaultPerCardSeconds ?? new List<int>()).ToList();
            BuildPerCardInputs(cardCount);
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
            _fixedSeconds = Math.Max(0, s.FixedSeconds);
            _stepBaseSeconds = Math.Max(0, s.BaseSeconds);
            _stepDecrease = Math.Max(0, s.StepDecrease);
            _perCardSeedValues = (s.PerCardSeconds ?? new List<int>()).ToList();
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
            TimerSettingsEditorShared.SelectInt(CardsPerPickCombo, _cardsPerPick, 1, 5);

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
            int minutes = TimerSettingsEditorShared.GetSelectedInt(DeckBuildMinutesCombo, 0);
            return Math.Max(0, minutes) * 60;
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
            _perCardSeedValues = (g.DefaultPerCardSeconds ?? new List<int>()).ToList();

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
        private void ApplyGlobalPerCardDefaults(List<int>? defaults)
        {
            _perCardSeedValues = (defaults ?? new List<int>()).ToList();
            BuildPerCardInputs(GetCardCount());
        }


        private void SettingsView_Loaded(object sender, RoutedEventArgs e)
        {
            // 新規作成は、コンストラクタ側(InitializeDefaultsFromGlobal)で全部セット済みなので何もしない
            if (!IsEditMode)
            {
                // プレビューを更新
                UpdateDirectionPreview();
                UpdateEstimatedTime();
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
            UpdateEstimatedTime();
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
            CaptureCurrentCountTypeValues();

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
                    break;

                case "階段":
                    StepPanel.Visibility = Visibility.Visible;
                    BaseSecondsBox.Text = _stepBaseSeconds.ToString();
                    StepDecreaseBox.Text = _stepDecrease.ToString();
                    UpdateStepPreview();
                    break;
            }

            UpdateEstimatedTime();
        }

        private void CaptureCurrentCountTypeValues()
        {
            if (!IsLoaded) return;

            if (FixedPanel.Visibility == Visibility.Visible)
            {
                TimerSettingsEditorShared.NormalizePositive(FixedSecondsBox, ref _fixedSeconds);
            }
            else if (PerCardPanel.Visibility == Visibility.Visible)
            {
                TimerSettingsEditorShared.CaptureSecondsInputRows(
                    PerCardInputs,
                    _perCardSeedValues);
            }
            else if (StepPanel.Visibility == Visibility.Visible)
            {
                TimerSettingsEditorShared.NormalizeNonNegative(
                    BaseSecondsBox,
                    ref _stepBaseSeconds);
                TimerSettingsEditorShared.NormalizePositive(
                    StepDecreaseBox,
                    ref _stepDecrease);
            }
        }

        /* =========================
         * 個別方式（統合版）
         * ========================= */
        private int GetCardsPerPick()
        {
            return Math.Max(
                1,
                TimerSettingsEditorShared.GetSelectedInt(CardsPerPickCombo, 1));
        }


        private void BuildPerCardInputs(int cardCount)
        {
            var existingValues = GetCurrentPerCardSeconds();
            for (int i = 0; i < existingValues.Count; i++)
            {
                while (_perCardSeedValues.Count <= i) _perCardSeedValues.Add(0);
                _perCardSeedValues[i] = existingValues[i];
            }

            PerCardInputs.Children.Clear();

            int cpp = GetCardsPerPick();
            int turns = PickLabelHelper.TurnCount(cardCount, cpp);
            while (_perCardSeedValues.Count < turns) _perCardSeedValues.Add(0);

            for (int t = 1; t <= turns; t++)
            {
                int idx = t - 1;
                bool isLastTurn = (t == turns);

                int sec = _perCardSeedValues[idx];

                PerCardInputs.Children.Add(
                    TimerSettingsEditorShared.CreateSecondsInputRow(
                        PickLabelHelper.BuildTurnLabel(t, cardCount, cpp),
                        sec,
                        isLastTurn,
                        value => _perCardSeedValues[idx] = value,
                        UpdateEstimatedTime));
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

            UpdateEstimatedTime();
        }

        private int GetCardCount()
        {
            return TimerSettingsEditorShared.GetSelectedInt(CardCountCombo, 15);
        }

        /* =========================
         * 階段方式
         * ========================= */
        private void StepValue_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            TimerSettingsEditorShared.NormalizeNonNegative(
                BaseSecondsBox,
                ref _stepBaseSeconds);
            TimerSettingsEditorShared.NormalizePositive(
                StepDecreaseBox,
                ref _stepDecrease);

            UpdateStepPreview();
            UpdateEstimatedTime();
        }

        private void UpdateStepPreview()
        {
            if (!IsLoaded) return;

            if (!int.TryParse(BaseSecondsBox.Text, out int baseSec)) return;
            if (!int.TryParse(StepDecreaseBox.Text, out int step)) return;

            int cardCount = GetCardCount();
            int cpp = GetCardsPerPick();

            StepPreviewText.Text = TimerSettingsEditorShared.BuildStepPreview(
                baseSec,
                step,
                cardCount,
                cpp);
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
            TimerSettingsEditorShared.NormalizePositive(FixedSecondsBox, ref _fixedSeconds);

            UpdateEstimatedTime();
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
                // 編集モード：保存に成功するまで元オブジェクトを変更しない。
                // 非表示のカウント方式の値も保持するため、既存設定を複製する。
                target = _editingSettings!.Clone();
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
                    string suffix = $"（{counter}）";
                    int suffixLength = GetTextElementCount(suffix);
                    string truncatedBaseName = TruncateTimerName(
                        baseName,
                        Math.Max(0, MaxTimerNameLength - suffixLength));
                    uniqueName = $"{truncatedBaseName}{suffix}";
                    counter++;
                }

                target.TimerName = uniqueName;
            }

            _mainWindow.SaveTimer(target, IsEditMode ? _editingSettings : null);
        }
        private void ApplyUIToSettings(TimerSettings s)
        {
            // 名前
            s.TimerName = TruncateTimerName(TimerNameBox.Text, MaxTimerNameLength);

            // パック数
            s.PackCount = GetPackCount();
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

        private static string TruncateTimerName(string name, int maxLength)
        {
            if (string.IsNullOrEmpty(name) || maxLength <= 0)
                return maxLength <= 0 ? string.Empty : name;

            int[] textElementIndexes = StringInfo.ParseCombiningCharacters(name);
            if (textElementIndexes.Length <= maxLength)
                return name;

            return name[..textElementIndexes[maxLength]];
        }

        private static int GetTextElementCount(string value)
        {
            return StringInfo.ParseCombiningCharacters(value).Length;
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

        private void RestorePerCardSeconds(List<int>? seconds, int cardCount)
        {
            _perCardSeedValues = (seconds ?? new List<int>()).ToList();
            BuildPerCardInputs(cardCount);
        }

        private void PackCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            RebuildIntervalInputs();
            UpdateDirectionPreview();
            UpdateEstimatedTime();
        }

        private void CardsPerPickCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;

            _cardsPerPick = GetCardsPerPick();

            if (PerCardPanel.Visibility == Visibility.Visible)
                BuildPerCardInputs(GetCardCount());

            if (StepPanel.Visibility == Visibility.Visible)
                UpdateStepPreview();

            UpdateEstimatedTime();
        }

        private void DeckBuildMinutesCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateEstimatedTime();
        }

        private int GetPackCount()
        {
            return TimerSettingsEditorShared.GetSelectedInt(PackCountCombo, 3);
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
            DirectionPreviewText.Text = TimerSettingsEditorShared.BuildDirectionPreview(
                packCount,
                _directionMode,
                _initialDirection);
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
                IntervalInputs.Children.Add(
                    TimerSettingsEditorShared.CreateSecondsInputRow(
                        $"{i}パック目後：",
                        _intervalCache[idx],
                        false,
                        value => _intervalCache[idx] = value,
                        UpdateEstimatedTime,
                        90));
            }
        }

        private void UpdateEstimatedTime()
        {
            if (!IsLoaded || EstimatedTimeText == null) return;

            var previewSettings = new TimerSettings();
            ApplyUIToSettings(previewSettings);

            EstimatedTimeText.Text = TimerSettingsEditorShared.FormatEstimatedTime(previewSettings);
        }



    }
}
