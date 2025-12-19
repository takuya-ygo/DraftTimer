using System;
using System.IO;
using System.Text.Json;

namespace DraftTimer
{
    public static class GlobalSettingsRepository
    {
        private static string FilePath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "global_settings.json");

        public static GlobalSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new GlobalSettings();
                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<GlobalSettings>(json) ?? new GlobalSettings();
            }
            catch
            {
                return new GlobalSettings();
            }
        }

        public static void Save(GlobalSettings settings)
        {
            try
            {
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
                {
                    WriteIndented = true
                });
                File.WriteAllText(FilePath, json);
            }
            catch
            {
                // 必要なら MessageBox でもOK（今は握りつぶし）
            }
        }
    }
}
