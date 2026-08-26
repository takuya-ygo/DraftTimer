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
