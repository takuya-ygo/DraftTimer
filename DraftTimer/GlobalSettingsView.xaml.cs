using System;
using System.Linq;
using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Controls;

namespace DraftTimer
{
    public partial class GlobalSettingsView : UserControl
    {
        private readonly MainWindow _mainWindow;

        public GlobalSettingsView(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;

            BuildVoiceList();

            // 値表示（スライダー）
            RateSlider.ValueChanged += (_, __) => RateValueText.Text = ((int)RateSlider.Value).ToString();
            VolumeSlider.ValueChanged += (_, __) => VolumeValueText.Text = ((int)VolumeSlider.Value).ToString();

            // ロード
            LoadFromGlobal(_mainWindow.Global);

            RateValueText.Text = ((int)RateSlider.Value).ToString();
            VolumeValueText.Text = ((int)VolumeSlider.Value).ToString();
        }

        private void BuildVoiceList()
        {
            VoiceComboBox.Items.Clear();

            try
            {
                using var sp = new SpeechSynthesizer();
                var voices = sp.GetInstalledVoices()
                               .Select(v => v.VoiceInfo.Name)
                               .Distinct()
                               .OrderBy(x => x);

                foreach (var v in voices)
                    VoiceComboBox.Items.Add(v);
            }
            catch
            {
                // 取得できない環境なら空でもOK
            }
        }

        private void LoadFromGlobal(GlobalSettings g)
        {
            // 音声
            if (!string.IsNullOrWhiteSpace(g.DefaultVoice) && VoiceComboBox.Items.Contains(g.DefaultVoice))
                VoiceComboBox.SelectedItem = g.DefaultVoice;
            else if (VoiceComboBox.Items.Count > 0)
                VoiceComboBox.SelectedIndex = 0;

            RateSlider.Value = Math.Clamp(g.DefaultRate, -10, 10);
            VolumeSlider.Value = Math.Clamp(g.DefaultVolume, 0, 100);

            //PreventSleepCheck.IsChecked = g.PreventSleep;
        }

        private GlobalSettings BuildGlobalFromUI()
        {
            var g = new GlobalSettings();

            // 音声
            g.DefaultVoice = VoiceComboBox.SelectedItem?.ToString() ?? "";
            g.DefaultRate = (int)RateSlider.Value;
            g.DefaultVolume = (int)VolumeSlider.Value;

            // 新規タイマー作成時の既定値は、DefaultTimerSettingsViewで設定されるため
            // ここでは既存の値を保持
            g.DefaultPackCount = _mainWindow.Global.DefaultPackCount;
            g.DefaultCardCount = _mainWindow.Global.DefaultCardCount;
            g.DefaultCardsPerPick = _mainWindow.Global.DefaultCardsPerPick;
            g.DefaultPackIntervalSeconds = _mainWindow.Global.DefaultPackIntervalSeconds;
            g.DefaultDeckBuildSeconds = _mainWindow.Global.DefaultDeckBuildSeconds;
            g.DefaultDirectionMode = _mainWindow.Global.DefaultDirectionMode;
            g.DefaultInitialDirection = _mainWindow.Global.DefaultInitialDirection;
            g.DefaultCountType = _mainWindow.Global.DefaultCountType;
            g.DefaultFixedSeconds = _mainWindow.Global.DefaultFixedSeconds;
            g.DefaultPerCardSeconds = _mainWindow.Global.DefaultPerCardSeconds;
            g.DefaultBaseSeconds = _mainWindow.Global.DefaultBaseSeconds;
            g.DefaultStepDecrease = _mainWindow.Global.DefaultStepDecrease;

            return g;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var g = BuildGlobalFromUI();
            _mainWindow.SaveGlobalSettings(g);
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowTopView();
        }

        private void DefaultTimerSettings_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.ShowDefaultTimerSettingsView();
        }
    }
}
