using System.Windows;
using System.Windows.Controls;

namespace DraftTimer
{
    public partial class TopView : UserControl
    {
        private readonly MainWindow _mainWindow;

        public TopView(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;

            // 設定一覧をプルダウンに反映
            TimerSettingsCombo.ItemsSource = _mainWindow.Timers;

            // 最後に使用/作成/編集されたタイマーを選択
            if (_mainWindow.LastUsedTimerSettings != null && 
                _mainWindow.Timers.Contains(_mainWindow.LastUsedTimerSettings))
            {
                TimerSettingsCombo.SelectedItem = _mainWindow.LastUsedTimerSettings;
            }
            // 何も選ばれてなければ先頭を選択
            else if (TimerSettingsCombo.Items.Count > 0 && TimerSettingsCombo.SelectedIndex < 0)
            {
                TimerSettingsCombo.SelectedIndex = 0;
            }
        }

        private void Start_Click(object sender, RoutedEventArgs e)
        {
            if (TimerSettingsCombo.SelectedItem is not TimerSettings settings)
            {
                MessageBox.Show("使用するタイマー設定を選択してください");
                return;
            }

            // トップから開始
            _mainWindow.ShowTimerView(settings);
        }


        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowSettingsListView();
        }
        private void GlobalSettings_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowGlobalSettingsView();
        }
        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}
