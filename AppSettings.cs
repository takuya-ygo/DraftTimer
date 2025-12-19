using System.Collections.ObjectModel;

namespace DraftTimer
{
    public class AppSettings
    {
        public GlobalSettings Global { get; set; } = new GlobalSettings();

        // JSON保存の都合で List でもOKだが、WPFに合わせて ObservableCollection でもOK
        public ObservableCollection<TimerSettings> Timers { get; set; } = new();
    }
}
