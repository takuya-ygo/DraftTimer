using System.Collections.ObjectModel;
using System.Windows;

namespace DraftTimer
{
    public partial class MainWindow : Window
    {
        // ★アプリ設定（Global + Timers）を保持
        public AppSettings AppSettings { get; }

        // 既存の参照先を合わせるためにショートカットも置ける
        public GlobalSettings Global { get; private set; }  // ★追加
        // 既存の Timers プロパティを残したいならこうする
        public ObservableCollection<TimerSettings> Timers { get; } = new();
        
        // 最後に使用/作成/編集されたタイマー設定
        public TimerSettings? LastUsedTimerSettings { get; private set; }
        public MainWindow()
        {
            InitializeComponent();
            Global = GlobalSettingsRepository.Load(); // ★追加
            // ★ここで全部ロード
            AppSettings = AppSettingsRepository.Load();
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

        public void SaveTimer(TimerSettings settings, bool isEdit)
        {
            if (!isEdit)
                Timers.Add(settings);
            // ★タイマー設定を永続化（これが抜けてた）
            TimerSettingsRepository.Save(Timers);
            // ★AppSettingsごと保存
            AppSettingsRepository.Save(AppSettings);

            // 保存したタイマーを記録
            LastUsedTimerSettings = settings;

            ShowSettingsListView(settings);
        }

        public void ShowGlobalSettingsView()
        {
            Content = new GlobalSettingsView(this);
        }

        // ★追加：保存（Topへ戻す導線もここで）
        public void SaveGlobalSettings(GlobalSettings settings)
        {
            Global = settings;
            GlobalSettingsRepository.Save(Global);
            ShowTopView();
        }

        public void ShowDefaultTimerSettingsView()
        {
            Content = new DefaultTimerSettingsView(this);
        }
    }
}
