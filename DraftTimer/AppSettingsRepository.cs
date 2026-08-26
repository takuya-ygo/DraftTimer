using System;
using System.IO;
using System.Text.Json;

namespace DraftTimer
{
    public static class AppSettingsRepository
    {
        private const string FileName = "appsettings.json";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public static AppSettings Load()
        {
            return SettingsFileStorage.Load(
                FileName,
                JsonOptions,
                () => new AppSettings());
        }

        public static SettingsSaveResult Save(AppSettings settings)
        {
            return SettingsFileStorage.Save(FileName, settings, JsonOptions);
        }
    }
}
