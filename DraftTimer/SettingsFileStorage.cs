using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace DraftTimer
{
    public sealed class SettingsSaveResult
    {
        private SettingsSaveResult(bool success, string filePath, Exception? error)
        {
            Success = success;
            FilePath = filePath;
            Error = error;
        }

        public bool Success { get; }
        public string FilePath { get; }
        public Exception? Error { get; }

        public static SettingsSaveResult Succeeded(string filePath)
            => new(true, filePath, null);

        public static SettingsSaveResult Failed(string filePath, Exception error)
            => new(false, filePath, error);
    }

    internal static class SettingsFileStorage
    {
        private const string ApplicationDirectoryName = "DraftTimer";

        private static string SettingsDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ApplicationDirectoryName);

        internal static string GetFilePath(string fileName)
            => Path.Combine(SettingsDirectory, fileName);

        private static string GetLegacyFilePath(string fileName)
            => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);

        internal static T Load<T>(
            string fileName,
            JsonSerializerOptions options,
            Func<T> createDefault)
            where T : class
        {
            // 新しい保存先、バックアップ、従来の実行ファイル横の順で読み込む。
            // 従来ファイルは次回保存時に新しい保存先へ自然に移行される。
            IEnumerable<string> candidates = new[]
            {
                GetFilePath(fileName),
                GetFilePath(fileName) + ".bak",
                GetLegacyFilePath(fileName)
            };

            foreach (string path in candidates)
            {
                try
                {
                    if (!File.Exists(path)) continue;

                    string json = File.ReadAllText(path, Encoding.UTF8);
                    T? value = JsonSerializer.Deserialize<T>(json, options);
                    if (value != null) return value;
                }
                catch
                {
                    // 次の候補（バックアップまたは従来ファイル）を試す。
                }
            }

            return createDefault();
        }

        internal static SettingsSaveResult Save<T>(
            string fileName,
            T value,
            JsonSerializerOptions options)
        {
            string targetPath = GetFilePath(fileName);
            string? temporaryPath = null;

            try
            {
                Directory.CreateDirectory(SettingsDirectory);

                string json = JsonSerializer.Serialize(value, options);
                temporaryPath = Path.Combine(
                    SettingsDirectory,
                    $".{fileName}.{Guid.NewGuid():N}.tmp");

                // 同じフォルダーに書き切ってから置き換えることで、途中までのJSONを残さない。
                using (var stream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 4096,
                    FileOptions.WriteThrough))
                using (var writer = new StreamWriter(
                    stream,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                    bufferSize: 4096,
                    leaveOpen: true))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(targetPath))
                {
                    File.Replace(
                        temporaryPath,
                        targetPath,
                        targetPath + ".bak",
                        ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(temporaryPath, targetPath);
                }

                temporaryPath = null;
                return SettingsSaveResult.Succeeded(targetPath);
            }
            catch (Exception ex)
            {
                return SettingsSaveResult.Failed(targetPath, ex);
            }
            finally
            {
                if (temporaryPath != null)
                {
                    try
                    {
                        if (File.Exists(temporaryPath))
                            File.Delete(temporaryPath);
                    }
                    catch
                    {
                        // 本来の保存エラーを優先する。
                    }
                }
            }
        }
    }
}
