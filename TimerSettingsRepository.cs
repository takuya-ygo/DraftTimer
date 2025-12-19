using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DraftTimer
{
    public static class TimerSettingsRepository
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private static string FilePath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "timer_settings.json");

        public static List<TimerSettings> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<TimerSettings>();

                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<List<TimerSettings>>(json, JsonOptions) ?? new List<TimerSettings>();
            }
            catch
            {
                // 壊れたJSONなどでもアプリが落ちないように空で復帰
                return new List<TimerSettings>();
            }
        }

        public static void Save(IEnumerable<TimerSettings> settings)
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(FilePath, json);
        }
    }
}
