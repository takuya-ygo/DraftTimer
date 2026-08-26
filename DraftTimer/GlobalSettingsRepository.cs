using System;
using System.IO;
using System.Text.Json;

namespace DraftTimer
{
    public static class GlobalSettingsRepository
    {
        private const string FileName = "global_settings.json";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public static GlobalSettings Load()
        {
            return SettingsFileStorage.Load(
                FileName,
                JsonOptions,
                () => new GlobalSettings());
        }

        public static SettingsSaveResult Save(GlobalSettings settings)
        {
            return SettingsFileStorage.Save(FileName, settings, JsonOptions);
        }
    }
}
