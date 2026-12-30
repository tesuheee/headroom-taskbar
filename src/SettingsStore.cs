using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Headroom
{
    static class SettingsStore
    {
        public static AppSettings Load(string targetPath, string seedPath)
        {
            var settings = new AppSettings();
            try
            {
                if (!File.Exists(targetPath))
                {
                    if (!string.IsNullOrEmpty(seedPath) && File.Exists(seedPath))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                        File.Copy(seedPath, targetPath, false);
                    }
                    else
                    {
                        Save(targetPath, settings);
                        return settings;
                    }
                }

                string json = File.ReadAllText(targetPath);
                var root = Json.ParseObject(json);
                if (root == null)
                {
                    DebugLog.Write("settings-load-error.txt", "Invalid JSON: " + targetPath);
                    return settings;
                }

                settings.MenuLanguage = ReadString(root, "language", settings.MenuLanguage);
                settings.DisplayLanguage = ReadString(root, "displayLanguage", settings.MenuLanguage);
                settings.NormalIntervalMinutes = ReadInt(root, "normalIntervalMinutes", settings.NormalIntervalMinutes);
                settings.BoostDurationMinutes = ReadInt(root, "boostDurationMinutes", settings.BoostDurationMinutes);
                settings.BoostIntervalMinutes = ReadInt(root, "boostIntervalMinutes", settings.BoostIntervalMinutes);
                settings.ShowInTaskbar = ReadBool(root, "showInTaskbar", settings.ShowInTaskbar);
                settings.ServiceOrder = AppSettings.NormalizeServiceOrder(ReadStrings(root, "serviceOrder"));
                settings.ShowCodex = ReadBool(root, "showCodex", settings.ShowCodex);
                settings.ShowClaude = ReadBool(root, "showClaude", settings.ShowClaude);
                settings.ShowMuse = ReadBool(root, "showMuse", settings.ShowMuse);
                settings.ShowGemini = ReadBool(root, "showGemini", settings.ShowGemini);
                settings.CodexShowUsed = ReadBool(root, "codexShowUsed", settings.CodexShowUsed);
                settings.ClaudeShowUsed = ReadBool(root, "claudeShowUsed", settings.ClaudeShowUsed);
                settings.MuseShowUsed = ReadBool(root, "museShowUsed", settings.MuseShowUsed);
                settings.GeminiShowUsed = ReadBool(root, "geminiShowUsed", settings.GeminiShowUsed);
                settings.CodexLoggedOut = ReadBool(root, "codexLoggedOut", settings.CodexLoggedOut);
                settings.ClaudeLoggedOut = ReadBool(root, "claudeLoggedOut", settings.ClaudeLoggedOut);
                settings.MuseLoggedOut = ReadBool(root, "museLoggedOut", settings.MuseLoggedOut);
                settings.GeminiLoggedOut = ReadBool(root, "geminiLoggedOut", settings.GeminiLoggedOut);
                settings.CodexLoginMethod = NormalizeLoginMethod(ReadString(root, "codexLoginMethod", settings.CodexLoginMethod));
                settings.ClaudeLoginMethod = NormalizeLoginMethod(ReadString(root, "claudeLoginMethod", settings.ClaudeLoginMethod));
                settings.FiveHourResetMode = NormalizeResetMode(ReadString(root, "fiveHourResetMode", settings.FiveHourResetMode));
                settings.WeeklyResetMode = NormalizeResetMode(ReadString(root, "weeklyResetMode", settings.WeeklyResetMode));
                settings.WarningRemainingPercent = ReadInt(root, "warningRemainingPercent", settings.WarningRemainingPercent);
                settings.CriticalRemainingPercent = ReadInt(root, "criticalRemainingPercent", settings.CriticalRemainingPercent);
            }
            catch (Exception ex)
            {
                DebugLog.Write("settings-load-error.txt", ex.ToString());
            }
            return settings;
        }

        public static void Save(string path, AppSettings settings)
        {
            try
            {
                var root = new Dictionary<string, object>
                {
                    { "language", settings.MenuLanguage },
                    { "displayLanguage", settings.DisplayLanguage },
                    { "normalIntervalMinutes", settings.NormalIntervalMinutes },
                    { "boostDurationMinutes", settings.BoostDurationMinutes },
                    { "boostIntervalMinutes", settings.BoostIntervalMinutes },
                    { "showInTaskbar", settings.ShowInTaskbar },
                    { "serviceOrder", settings.ServiceOrder },
                    { "showCodex", settings.ShowCodex },
                    { "showClaude", settings.ShowClaude },
                    { "showMuse", settings.ShowMuse },
                    { "showGemini", settings.ShowGemini },
                    { "codexShowUsed", settings.CodexShowUsed },
                    { "claudeShowUsed", settings.ClaudeShowUsed },
                    { "museShowUsed", settings.MuseShowUsed },
                    { "geminiShowUsed", settings.GeminiShowUsed },
                    { "codexLoggedOut", settings.CodexLoggedOut },
                    { "claudeLoggedOut", settings.ClaudeLoggedOut },
                    { "museLoggedOut", settings.MuseLoggedOut },
                    { "geminiLoggedOut", settings.GeminiLoggedOut },
                    { "codexLoginMethod", settings.CodexLoginMethod },
                    { "claudeLoginMethod", settings.ClaudeLoginMethod },
                    { "fiveHourResetMode", settings.FiveHourResetMode },
                    { "weeklyResetMode", settings.WeeklyResetMode },
                    { "warningRemainingPercent", settings.WarningRemainingPercent },
                    { "criticalRemainingPercent", settings.CriticalRemainingPercent },
                };
                FileWrites.WriteUtf8Atomic(path, Json.Serialize(root) + "\n");
            }
            catch (Exception ex)
            {
                DebugLog.Write("settings-save-error.txt", ex.ToString());
            }
        }

        static int ReadInt(Dictionary<string, object> root, string key, int fallback)
        {
            long? value = Json.Long(root, key);
            return value.HasValue ? (int)value.Value : fallback;
        }

        static bool ReadBool(Dictionary<string, object> root, string key, bool fallback)
        {
            bool? value = Json.Bool(root, key);
            return value.HasValue ? value.Value : fallback;
        }

        static string ReadString(Dictionary<string, object> root, string key, string fallback)
        {
            string value = Json.String(root, key);
            return value ?? fallback;
        }

        static IEnumerable<string> ReadStrings(Dictionary<string, object> root, string key)
        {
            object value;
            var list = root.TryGetValue(key, out value) ? value as IList : null;
            return list == null ? Enumerable.Empty<string>() : list.OfType<string>();
        }

        static string NormalizeResetMode(string value)
        {
            return string.Equals(value, "time", StringComparison.OrdinalIgnoreCase) ? "time" : "relative";
        }

        static string NormalizeLoginMethod(string value)
        {
            if (string.Equals(value, "cli", StringComparison.OrdinalIgnoreCase)) return "cli";
            if (string.Equals(value, "auto", StringComparison.OrdinalIgnoreCase)) return "auto";
            return "browser";
        }
    }
}
