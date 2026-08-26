using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace DraftTimer
{
    public partial class MainWindow : Window
    {
        public GlobalSettings Global { get; private set; }
        public ObservableCollection<TimerSettings> Timers { get; } = new();
        
        // 最後に使用/作成/編集されたタイマー設定
        public TimerSettings? LastUsedTimerSettings { get; private set; }
        public MainWindow()
        {
            InitializeComponent();
            Global = GlobalSettingsRepository.Load();
            foreach (var s in TimerSettingsRepository.Load())
                Timers.Add(s);
            ShowTopView();
        }

        public void ShowTopView()
        {
            Content = new TopView(this);
        }

        public void ShowTimerView(TimerSettings settings)
        {
            // ★TimerView が Global を使うなら MainWindow 経由で参照できる
            // 使用したタイマーを記録
            LastUsedTimerSettings = settings;
            Content = new TimerView(this, settings);
        }

        public void ShowSettingsListView(TimerSettings? select = null)
        {
            Content = new TimerSettingsListView(this, select);
        }

        public void ShowNewSettingsView()
        {
            Content = new SettingsView(this);
        }

        public void ShowEditSettingsView(TimerSettings settings)
        {
            Content = new SettingsView(this, settings);
        }

        public void ShowCopySettingsView(TimerSettings sourceSettings)
        {
            Content = new SettingsView(this, sourceSettings, isCopy: true);
        }

        public void SaveTimer(TimerSettings settings, TimerSettings? originalSettings)
        {
            var candidateTimers = Timers.ToList();
            int editIndex = -1;

            if (originalSettings != null)
            {
                editIndex = Timers.IndexOf(originalSettings);
                if (editIndex < 0)
                {
                    MessageBox.Show(
                        this,
                        "編集対象のタイマー設定が見つからないため、保存できませんでした。\n入力内容は保持されています。",
                        "保存エラー",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                candidateTimers[editIndex] = settings;
            }
            else
            {
                candidateTimers.Add(settings);
            }

            if (!TrySaveTimers(candidateTimers)) return;

            // ファイル保存に成功してから、画面で使用中のデータを確定する。
            if (editIndex >= 0)
                Timers[editIndex] = settings;
            else
                Timers.Add(settings);

            LastUsedTimerSettings = settings;
            ShowSettingsListView(settings);
        }

        public void ShowGlobalSettingsView()
        {
            Content = new GlobalSettingsView(this);
        }

        public void SaveGlobalSettings(GlobalSettings settings)
        {
            SettingsSaveResult result = GlobalSettingsRepository.Save(settings);
            if (!result.Success)
            {
                ShowSaveFailure("全体設定", result);
                return;
            }

            // ファイル保存に成功してから共有設定を差し替える。
            Global = settings;
            ShowTopView();
        }

        public bool TrySaveTimers(IEnumerable<TimerSettings> candidateTimers)
        {
            // 呼び出し元のコレクションが保存中に変化しないようスナップショット化する。
            List<TimerSettings> snapshot = candidateTimers.ToList();
            SettingsSaveResult result = TimerSettingsRepository.Save(snapshot);
            if (result.Success) return true;

            ShowSaveFailure("タイマー設定", result);
            return false;
        }

        private void ShowSaveFailure(string settingsName, SettingsSaveResult result)
        {
            string reason = result.Error switch
            {
                UnauthorizedAccessException => "保存先への書き込みが許可されていません。",
                IOException => "設定ファイルへ書き込めませんでした。ファイルが使用中か、空き容量が不足している可能性があります。",
                JsonException => "保存する設定データを作成できませんでした。",
                _ => "予期しないエラーが発生しました。"
            };

            string detail = string.IsNullOrWhiteSpace(result.Error?.Message)
                ? string.Empty
                : $"\n\n詳細: {result.Error.Message}";

            MessageBox.Show(
                this,
                $"{settingsName}を保存できませんでした。\n変更内容は確定されていません。画面の内容を確認して、もう一度保存してください。\n\n{reason}\n保存先: {result.FilePath}{detail}",
                "保存エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        public void ShowDefaultTimerSettingsView()
        {
            Content = new DefaultTimerSettingsView(this);
        }
    }
}
