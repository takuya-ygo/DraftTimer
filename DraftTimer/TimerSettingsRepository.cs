using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DraftTimer
{
    public static class TimerSettingsRepository
    {
        private const string FileName = "timer_settings.json";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public static List<TimerSettings> Load()
        {
            return SettingsFileStorage.Load(
                FileName,
                JsonOptions,
                () => new List<TimerSettings>());
        }

        public static SettingsSaveResult Save(IEnumerable<TimerSettings> settings)
        {
            return SettingsFileStorage.Save(FileName, settings, JsonOptions);
        }
    }
}
