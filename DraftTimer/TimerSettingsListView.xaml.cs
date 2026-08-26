using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DraftTimer
{
    public partial class TimerSettingsListView : UserControl
    {
        private readonly MainWindow _mainWindow;
        private readonly TimerSettings? _selectOnLoad;
        private TimerSettings? _draggedItem;
        private Point _dragStartPoint;

        public TimerSettingsListView(MainWindow mainWindow, TimerSettings? selectOnLoad = null)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _selectOnLoad = selectOnLoad;

            // ★ 保管場所は MainWindow.Timers に統一
            SettingsList.ItemsSource = _mainWindow.Timers;
            // ★ 画面表示後に先頭を選択（UI構築タイミング対策）
            Loaded += (_, __) => SelectOnLoaded();
        }

        private void SelectOnLoaded()
        {
            if (SettingsList.Items.Count == 0)
            {
                UpdateSelectedTimerDisplay();
                return;
            }

            if (_selectOnLoad != null && _mainWindow.Timers.Contains(_selectOnLoad))
            {
                SettingsList.SelectedItem = _selectOnLoad;
            }
            else if (_mainWindow.LastUsedTimerSettings != null &&
                     _mainWindow.Timers.Contains(_mainWindow.LastUsedTimerSettings))
            {
                SettingsList.SelectedItem = _mainWindow.LastUsedTimerSettings;
            }
            else
            {
                SettingsList.SelectedIndex = 0;
            }

            SettingsList.ScrollIntoView(SettingsList.SelectedItem);
            UpdateSelectedTimerDisplay();
        }

        private void SettingsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateSelectedTimerDisplay();
        }

        private void UpdateSelectedTimerDisplay()
        {
            if (SettingsList.SelectedItem is TimerSettings settings)
            {
                SelectedTimerNameText.Text = string.IsNullOrWhiteSpace(settings.TimerName)
                    ? "（名前なし）"
                    : settings.TimerName;
                StartSelectedTimerButton.IsEnabled = true;
            }
            else
            {
                SelectedTimerNameText.Text = "選択されていません";
                StartSelectedTimerButton.IsEnabled = false;
            }
        }

        private void Start_Click(object sender, RoutedEventArgs e)
        {
            if (SettingsList.SelectedItem is not TimerSettings settings)
            {
                MessageBox.Show("使用するタイマー設定を選択してください");
                return;
            }

            _mainWindow.ShowTimerView(settings);
        }

        //private void SelectFirstIfPossible()
        //{
        //    if (SettingsList.Items.Count > 0)
        //    {
        //        SettingsList.SelectedIndex = 0;
        //        SettingsList.ScrollIntoView(SettingsList.SelectedItem);
        //    }
        //}
        private void Back_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowTopView();
        }

        private void New_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowNewSettingsView();
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            if (SettingsList.SelectedItem is TimerSettings settings)
            {
                _mainWindow.ShowEditSettingsView(settings);
            }
            else
            {
                MessageBox.Show("編集する設定を選択してください");
            }
        }

        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            if (SettingsList.SelectedItem is TimerSettings settings)
            {
                _mainWindow.ShowCopySettingsView(settings);
            }
            else
            {
                MessageBox.Show("コピーする設定を選択してください");
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            int index = SettingsList.SelectedIndex;

            if (index < 0 || SettingsList.SelectedItem is not TimerSettings settings)
            {
                MessageBox.Show("削除する設定を選択してください");
                return;
            }

            var result = MessageBox.Show(
                $"「{settings.TimerName}」を削除しますか？",
                "削除確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            // 保存候補を先に作り、保存成功後にだけ画面上の一覧から削除する。
            var candidateTimers = _mainWindow.Timers.ToList();
            candidateTimers.RemoveAt(index);
            if (!_mainWindow.TrySaveTimers(candidateTimers)) return;

            _mainWindow.Timers.RemoveAt(index);

            // ★ 次に選択する行を決める
            int newIndex = index;

            // 末尾を削除した場合は1つ上へ
            if (newIndex >= SettingsList.Items.Count)
                newIndex = SettingsList.Items.Count - 1;

            if (newIndex >= 0)
            {
                SettingsList.SelectedIndex = newIndex;
                SettingsList.ScrollIntoView(SettingsList.SelectedItem);
            }

        }

        private void SettingsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 前回のクリックで残った項目を必ず破棄し、今回押した行だけを候補にする。
            _draggedItem = null;
            _dragStartPoint = e.GetPosition(null);

            if (e.OriginalSource is FrameworkElement element && element.DataContext is TimerSettings item)
            {
                _draggedItem = item;
            }
        }

        private void SettingsList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            // ドラッグせずにクリックを終えた場合も、候補を次の操作へ持ち越さない。
            _draggedItem = null;
        }

        private void SettingsList_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && _draggedItem != null)
            {
                Point currentPoint = e.GetPosition(null);
                Vector diff = _dragStartPoint - currentPoint;

                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    DragDrop.DoDragDrop(SettingsList, _draggedItem, DragDropEffects.Move);
                    HideDropInsertionIndicator();
                    _draggedItem = null;
                }
            }
        }

        private void SettingsList_PreviewDragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(typeof(TimerSettings)))
            {
                e.Effects = DragDropEffects.None;
                HideDropInsertionIndicator();
                e.Handled = true;
                return;
            }

            var dropPosition = GetDropPosition(e.GetPosition(SettingsList));
            ShowDropInsertionIndicator(dropPosition.IndicatorY);

            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }

        private void SettingsList_DragLeave(object sender, DragEventArgs e)
        {
            Point position = e.GetPosition(SettingsList);
            if (position.X < 0 || position.X > SettingsList.ActualWidth ||
                position.Y < 0 || position.Y > SettingsList.ActualHeight)
            {
                HideDropInsertionIndicator();
            }
        }

        private void SettingsList_Drop(object sender, DragEventArgs e)
        {
            HideDropInsertionIndicator();

            if (e.Data.GetData(typeof(TimerSettings)) is TimerSettings draggedItem)
            {
                int oldIndex = _mainWindow.Timers.IndexOf(draggedItem);
                if (oldIndex < 0) return;

                // 表示した線の位置を、要素間の挿入位置（0～件数）として取得する。
                int insertionIndex = GetDropPosition(e.GetPosition(SettingsList)).InsertionIndex;

                // 削除元より後ろへ挿入する場合は、削除によるインデックス変化を反映する。
                if (insertionIndex > oldIndex) insertionIndex--;

                if (insertionIndex != oldIndex)
                {
                    insertionIndex = Math.Clamp(insertionIndex, 0, _mainWindow.Timers.Count - 1);

                    // 並べ替え候補を保存し、成功した場合だけ表示中の一覧を動かす。
                    var candidateTimers = _mainWindow.Timers.ToList();
                    candidateTimers.RemoveAt(oldIndex);
                    candidateTimers.Insert(insertionIndex, draggedItem);

                    if (!_mainWindow.TrySaveTimers(candidateTimers))
                    {
                        _draggedItem = null;
                        return;
                    }

                    _mainWindow.Timers.Move(oldIndex, insertionIndex);

                    // 選択を維持
                    SettingsList.SelectedItem = draggedItem;
                    SettingsList.ScrollIntoView(draggedItem);
                }

                _draggedItem = null;
            }
        }

        private (int InsertionIndex, double IndicatorY) GetDropPosition(Point position)
        {
            if (SettingsList.Items.Count == 0)
                return (0, 2);

            int lastRealizedIndex = -1;
            double lastBottom = 2;

            for (int index = 0; index < SettingsList.Items.Count; index++)
            {
                if (SettingsList.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem item)
                    continue;

                Point itemTopLeft = item.TranslatePoint(new Point(0, 0), SettingsList);
                double itemTop = itemTopLeft.Y;
                double itemBottom = itemTop + item.ActualHeight;
                double itemMiddle = itemTop + item.ActualHeight / 2;

                lastRealizedIndex = index;
                lastBottom = itemBottom;

                if (position.Y < itemMiddle)
                    return (index, itemTop);
            }

            int insertionIndex = lastRealizedIndex >= 0
                ? lastRealizedIndex + 1
                : SettingsList.Items.Count;
            return (insertionIndex, lastBottom);
        }

        private void ShowDropInsertionIndicator(double indicatorY)
        {
            double maxY = Math.Max(0, SettingsList.ActualHeight - DropInsertionIndicator.Height);
            DropInsertionIndicatorTransform.Y = Math.Clamp(
                indicatorY - DropInsertionIndicator.Height / 2,
                0,
                maxY);
            DropInsertionIndicator.Visibility = Visibility.Visible;
        }

        private void HideDropInsertionIndicator()
        {
            DropInsertionIndicator.Visibility = Visibility.Collapsed;
        }

    }
}
