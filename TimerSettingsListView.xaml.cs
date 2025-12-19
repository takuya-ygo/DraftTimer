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
            if (SettingsList.Items.Count == 0) return;

            if (_selectOnLoad != null && _mainWindow.Timers.Contains(_selectOnLoad))
            {
                SettingsList.SelectedItem = _selectOnLoad;
            }
            else
            {
                SettingsList.SelectedIndex = 0;
            }

            SettingsList.ScrollIntoView(SettingsList.SelectedItem);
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

            // 削除
            _mainWindow.Timers.Remove(settings);

            // 表示更新（List<T> の場合の保険。ObservableCollection なら不要）
            SettingsList.Items.Refresh();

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

            TimerSettingsRepository.Save(_mainWindow.Timers);

        }

        private void SettingsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is FrameworkElement element && element.DataContext is TimerSettings item)
            {
                _draggedItem = item;
                _dragStartPoint = e.GetPosition(null);
            }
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
                    _draggedItem = null;
                }
            }
        }

        private void SettingsList_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(typeof(TimerSettings)) is TimerSettings draggedItem)
            {
                int oldIndex = _mainWindow.Timers.IndexOf(draggedItem);
                if (oldIndex < 0) return;

                // ドロップ位置を取得
                int newIndex = -1;
                
                // ドロップされた要素からListBoxItemを探す
                if (e.OriginalSource is DependencyObject depObj)
                {
                    var listBoxItem = FindAncestor<ListBoxItem>(depObj);
                    if (listBoxItem?.DataContext is TimerSettings targetItem)
                    {
                        newIndex = _mainWindow.Timers.IndexOf(targetItem);
                    }
                }

                // ドロップ位置が取得できない場合は、マウス位置から判定
                if (newIndex < 0)
                {
                    Point position = e.GetPosition(SettingsList);
                    var hitTestResult = System.Windows.Media.VisualTreeHelper.HitTest(SettingsList, position);
                    if (hitTestResult?.VisualHit is DependencyObject hitObj)
                    {
                        var listBoxItem = FindAncestor<ListBoxItem>(hitObj);
                        if (listBoxItem?.DataContext is TimerSettings targetItem)
                        {
                            newIndex = _mainWindow.Timers.IndexOf(targetItem);
                        }
                    }
                }

                // まだ取得できない場合は、リストの最後に追加
                if (newIndex < 0)
                {
                    newIndex = _mainWindow.Timers.Count - 1;
                }

                if (newIndex >= 0 && newIndex != oldIndex)
                {
                    // 並び替え
                    _mainWindow.Timers.RemoveAt(oldIndex);
                    if (newIndex > oldIndex)
                    {
                        // 下に移動した場合、インデックスを調整
                        newIndex--;
                    }
                    _mainWindow.Timers.Insert(newIndex, draggedItem);

                    // 選択を維持
                    SettingsList.SelectedItem = draggedItem;
                    SettingsList.ScrollIntoView(draggedItem);

                    // 保存
                    TimerSettingsRepository.Save(_mainWindow.Timers);
                }

                _draggedItem = null;
            }
        }

        private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T ancestor)
                    return ancestor;
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }
            return null;
        }

    }
}
