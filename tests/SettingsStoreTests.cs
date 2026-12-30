using System;
using System.IO;

namespace Headroom
{
    static class SettingsStoreTests
    {
        public static void Run(string root)
        {
            string dir = Path.Combine(Path.GetTempPath(), "HeadroomSettingsTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                TestMissingFileCreatesDefault(dir);
                TestLoadsJsonValues(dir);
                TestSeedsFromExistingFile(dir);
                TestInvalidJsonFallsBack(dir);
                Console.WriteLine("SettingsStoreTests: passed");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static void TestMissingFileCreatesDefault(string dir)
        {
            string path = Path.Combine(dir, "missing", "settings.json");
            var settings = SettingsStore.Load(path, null);
            Equal("en", settings.MenuLanguage, "default language");
            True(File.Exists(path), "default settings file created");
        }

        static void TestLoadsJsonValues(string dir)
        {
            string path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, "{" +
                "\"language\":\"ja\"," +
                "\"normalIntervalMinutes\":20," +
                "\"boostDurationMinutes\":40," +
                "\"boostIntervalMinutes\":2," +
                "\"showInTaskbar\":false," +
                "\"showCodex\":false," +
                "\"showClaude\":true," +
                "\"codexLoginMethod\":\"auto\"," +
                "\"claudeLoginMethod\":\"cli\"," +
                "\"fiveHourResetMode\":\"time\"," +
                "\"weeklyResetMode\":\"relative\"," +
                "\"warningRemainingPercent\":60," +
                "\"criticalRemainingPercent\":25" +
                "}");

            var settings = SettingsStore.Load(path, null);
            Equal("ja", settings.MenuLanguage, "menu language");
            Equal("ja", settings.DisplayLanguage, "display language defaults to the menu language");
            Equal(20, settings.NormalIntervalMinutes, "normal interval");
            Equal(40, settings.BoostDurationMinutes, "boost duration");
            Equal(2, settings.BoostIntervalMinutes, "boost interval");
            True(!settings.ShowInTaskbar, "show in taskbar");
            True(!settings.ShowCodex, "show codex");
            True(settings.ShowClaude, "show claude");
            True(!settings.ShowMuse, "muse is hidden by default");
            True(!settings.ShowGemini, "gemini is hidden by default");
            Equal("auto", settings.CodexLoginMethod, "codex login");
            Equal("cli", settings.ClaudeLoginMethod, "claude login");
            Equal("time", settings.FiveHourResetMode, "5h reset mode");
            Equal("relative", settings.WeeklyResetMode, "weekly reset mode");
            Equal(60, settings.WarningRemainingPercent, "warning threshold");
            Equal(25, settings.CriticalRemainingPercent, "critical threshold");

            Equal("Claude,Codex,Muse,Gemini", string.Join(",", settings.ServiceOrder), "default order");
            settings.MoveService("Muse", 0);
            Equal("Claude,Codex,Muse,Gemini", string.Join(",", settings.ServiceOrder), "a hidden service does not move");
            settings.DisplayLanguage = "en";
            settings.SetShown("Muse", true);
            settings.SetShowsUsed("Muse", true);
            settings.SetShown("Gemini", true);
            settings.SetLoggedOut("Gemini", true);
            settings.NormalIntervalMinutes = 77;
            // Codex is hidden and keeps the second place.
            settings.MoveService("Gemini", 0);
            Equal("Gemini,Codex,Claude,Muse", string.Join(",", settings.ServiceOrder), "moved to the left end");
            settings.MoveService("Gemini", 2);
            Equal("Claude,Codex,Muse,Gemini", string.Join(",", settings.ServiceOrder), "moved to the right end");
            settings.MoveService("Muse", 0);
            SettingsStore.Save(path, settings);
            var saved = SettingsStore.Load(path, null);
            Equal("ja", saved.MenuLanguage, "saved menu language");
            Equal("en", saved.DisplayLanguage, "saved display language");
            True(saved.IsShown("Muse"), "saved show muse");
            True(saved.ShowsUsed("Muse"), "saved muse value");
            True(saved.IsShown("Gemini"), "saved show gemini");
            True(!saved.ShowsUsed("Gemini"), "gemini value unchanged");
            True(saved.IsLoggedOut("Gemini") && !saved.IsLoggedOut("Muse"), "saved gemini logout");
            True(!saved.IsShown("Codex"), "codex unchanged");
            Equal(77, saved.NormalIntervalMinutes, "saved interval");
            Equal("Muse,Codex,Claude,Gemini", string.Join(",", saved.ServiceOrder), "saved order");
            Equal("Muse,Claude,Codex,Gemini", string.Join(",", AppSettings.NormalizeServiceOrder(new[] { "Muse", "Other", "Muse" })), "incomplete order");
        }

        static void TestSeedsFromExistingFile(string dir)
        {
            string target = Path.Combine(dir, "target", "settings.json");
            string seed = Path.Combine(dir, "seed.json");
            File.WriteAllText(seed, "{\"language\":\"ja\",\"width\":888,\"normalIntervalMinutes\":25}");
            var settings = SettingsStore.Load(target, seed);
            Equal("ja", settings.MenuLanguage, "seed language");
            Equal(25, settings.NormalIntervalMinutes, "seed interval");
            True(File.Exists(target), "seed copied");
        }

        static void TestInvalidJsonFallsBack(string dir)
        {
            string path = Path.Combine(dir, "invalid.json");
            File.WriteAllText(path, "{invalid");
            var settings = SettingsStore.Load(path, null);
            Equal("en", settings.MenuLanguage, "invalid default language");
            Equal(15, settings.NormalIntervalMinutes, "invalid default interval");
        }

        static void True(bool value, string label)
        {
            if (!value) throw new InvalidOperationException(label + ": expected true");
        }

        static void Equal(string expected, string actual, string label)
        {
            if (!string.Equals(expected, actual, StringComparison.Ordinal))
                throw new InvalidOperationException(label + ": expected " + expected + ", got " + actual);
        }

        static void Equal(int expected, int actual, string label)
        {
            if (expected != actual)
                throw new InvalidOperationException(label + ": expected " + expected + ", got " + actual);
        }
    }
}
