using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Headroom
{
    sealed class ServiceState
    {
        public readonly string Name;
        public readonly string Url;
        public readonly Color Accent;
        public UsageData Data;
        public string Status;
        public bool IsRefreshing;
        public bool ManuallyLoggedOut;
        public bool LoginInProgress;
        public DateTime LastRefresh = DateTime.MinValue;
        public DateTime? RateLimitedUntil;
        public DateTime? BoostUntil;
        public int FailureCount;
        public TimeSpan MinimumInterval = TimeSpan.Zero;

        public ServiceState(string name, string url, Color accent)
        {
            Name = name;
            Url = url;
            Accent = accent;
            Data = new UsageData { Name = name, Source = "starting", Status = "starting" };
            Status = "starting";
        }

        public bool BoostActive
        {
            get { return BoostUntil.HasValue && BoostUntil.Value > DateTime.Now; }
        }
    }

    sealed class UsageData
    {
        public string Name;
        public string Source;
        public string Status;
        public DateTime UpdatedAt;
        public double? FiveHourUsed;
        public double? WeeklyUsed;
        public int? FiveHourRemaining = null;
        public int? WeeklyRemaining = null;
        public string FiveHourReset;
        public string WeeklyReset;
        public bool FiveHourNotStarted = false;
        public bool WeeklyNotStarted = false;
        public bool HitLimit = false;
        public double? WeeklyTokensLeft;
        // Balance without an expiry date that is used besides the weekly quota.
        public double? TopupRemaining;
        public double? TopupTokensLeft;

        public bool HasAnyValue()
        {
            return FiveHourUsed.HasValue || WeeklyUsed.HasValue || FiveHourRemaining.HasValue || WeeklyRemaining.HasValue;
        }

        public int? FiveHourRemainingPercent()
        {
            if (FiveHourRemaining.HasValue) return FiveHourRemaining.Value;
            if (FiveHourUsed.HasValue) return Clamp(100 - FiveHourUsed.Value);
            return null;
        }

        public int? FiveHourUsedPercent()
        {
            if (FiveHourUsed.HasValue) return Clamp(FiveHourUsed.Value);
            if (FiveHourRemaining.HasValue) return Clamp(100 - FiveHourRemaining.Value);
            return null;
        }

        public int? FiveHourDisplayPercent(bool showUsed)
        {
            return showUsed ? FiveHourUsedPercent() : FiveHourRemainingPercent();
        }

        public int? WeeklyRemainingPercent()
        {
            if (WeeklyRemaining.HasValue) return WeeklyRemaining.Value;
            if (WeeklyUsed.HasValue) return Clamp(100 - WeeklyUsed.Value);
            return null;
        }

        public int? WeeklyUsedPercent()
        {
            if (WeeklyUsed.HasValue) return Clamp(WeeklyUsed.Value);
            if (WeeklyRemaining.HasValue) return Clamp(100 - WeeklyRemaining.Value);
            return null;
        }

        public int? WeeklyDisplayPercent(bool showUsed)
        {
            return showUsed ? WeeklyUsedPercent() : WeeklyRemainingPercent();
        }

        public int? TopupDisplayPercent(bool showUsed)
        {
            if (!TopupRemaining.HasValue) return null;
            int remaining = Clamp(TopupRemaining.Value);
            return showUsed ? 100 - remaining : remaining;
        }

        static int Clamp(double value)
        {
            return Math.Max(0, Math.Min(100, (int)Math.Round(value)));
        }
    }

    sealed class AppSettings
    {
        static readonly string[] ServiceNames = { "Claude", "Codex", "Muse", "Gemini" };

        // Every service once, hidden ones included. Replace the array instead of changing it: copies share it.
        public string[] ServiceOrder = ServiceNames;
        public string MenuLanguage = DefaultLanguage();
        public string DisplayLanguage = DefaultLanguage();
        public int NormalIntervalMinutes = 15;
        public int BoostDurationMinutes = 30;
        public int BoostIntervalMinutes = 1;
        public bool ShowInTaskbar = true;
        public bool ShowCodex = true;
        public bool ShowClaude = true;
        public bool ShowMuse = false;
        public bool ShowGemini = false;
        public bool CodexShowUsed = false;
        public bool ClaudeShowUsed = false;
        public bool MuseShowUsed = false;
        public bool GeminiShowUsed = false;
        public bool CodexLoggedOut = false;
        public bool ClaudeLoggedOut = false;
        public bool MuseLoggedOut = false;
        public bool GeminiLoggedOut = false;
        public string CodexLoginMethod = "browser";
        public string ClaudeLoginMethod = "browser";
        public string FiveHourResetMode = "relative";
        public string WeeklyResetMode = "time";
        public int WarningRemainingPercent = 50;
        public int CriticalRemainingPercent = 30;

        internal static string SettingsPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "HeadroomTaskbar",
                    "settings.json");
            }
        }

        internal static string SettingsDirectory
        {
            get { return Path.GetDirectoryName(SettingsPath); }
        }

        // Seeds the initial values on first launch: settings of version 1.0.0 (HeadroomTray), else of the Headroom widget.
        internal static string SeedSettingsPath
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string legacy = Path.Combine(root, "HeadroomTray", "settings.json");
                return File.Exists(legacy) ? legacy : Path.Combine(root, "Headroom", "settings.json");
            }
        }

        public bool IsShown(string service)
        {
            return service == "Claude" ? ShowClaude : service == "Muse" ? ShowMuse : service == "Gemini" ? ShowGemini : ShowCodex;
        }

        public void SetShown(string service, bool value)
        {
            if (service == "Claude") ShowClaude = value;
            else if (service == "Muse") ShowMuse = value;
            else if (service == "Gemini") ShowGemini = value;
            else ShowCodex = value;
        }

        // Drops unknown and repeated names and appends the missing ones.
        public static string[] NormalizeServiceOrder(IEnumerable<string> names)
        {
            return names.Where(ServiceNames.Contains).Concat(ServiceNames).Distinct().ToArray();
        }

        // The position counts shown services only; hidden ones keep their places.
        public void MoveService(string service, int position)
        {
            var shown = ServiceOrder.Where(IsShown).ToList();
            if (!shown.Remove(service)) return;
            shown.Insert(Math.Max(0, Math.Min(shown.Count, position)), service);
            int next = 0;
            ServiceOrder = ServiceOrder.Select(name => IsShown(name) ? shown[next++] : name).ToArray();
        }

        public bool ShowsUsed(string service)
        {
            return service == "Claude" ? ClaudeShowUsed : service == "Muse" ? MuseShowUsed : service == "Gemini" ? GeminiShowUsed : CodexShowUsed;
        }

        public void SetShowsUsed(string service, bool value)
        {
            if (service == "Claude") ClaudeShowUsed = value;
            else if (service == "Muse") MuseShowUsed = value;
            else if (service == "Gemini") GeminiShowUsed = value;
            else CodexShowUsed = value;
        }

        public bool IsLoggedOut(string service)
        {
            return service == "Claude" ? ClaudeLoggedOut : service == "Muse" ? MuseLoggedOut : service == "Gemini" ? GeminiLoggedOut : CodexLoggedOut;
        }

        public void SetLoggedOut(string service, bool value)
        {
            if (service == "Claude") ClaudeLoggedOut = value;
            else if (service == "Muse") MuseLoggedOut = value;
            else if (service == "Gemini") GeminiLoggedOut = value;
            else CodexLoggedOut = value;
        }

        // Language of the menu, tooltips and messages.
        public bool EnglishMenu
        {
            get { return string.Equals(MenuLanguage, "en", StringComparison.OrdinalIgnoreCase); }
        }

        // Language of the text in the taskbar.
        public bool EnglishDisplay
        {
            get { return string.Equals(DisplayLanguage, "en", StringComparison.OrdinalIgnoreCase); }
        }

        static string DefaultLanguage()
        {
            return "en";
        }

        public static AppSettings Load()
        {
            return SettingsStore.Load(SettingsPath, SeedSettingsPath);
        }

        public void CopyFrom(AppSettings other)
        {
            MenuLanguage = other.MenuLanguage;
            DisplayLanguage = other.DisplayLanguage;
            NormalIntervalMinutes = other.NormalIntervalMinutes;
            BoostDurationMinutes = other.BoostDurationMinutes;
            BoostIntervalMinutes = other.BoostIntervalMinutes;
            ShowInTaskbar = other.ShowInTaskbar;
            ServiceOrder = other.ServiceOrder;
            ShowCodex = other.ShowCodex;
            ShowClaude = other.ShowClaude;
            ShowMuse = other.ShowMuse;
            ShowGemini = other.ShowGemini;
            CodexShowUsed = other.CodexShowUsed;
            ClaudeShowUsed = other.ClaudeShowUsed;
            MuseShowUsed = other.MuseShowUsed;
            GeminiShowUsed = other.GeminiShowUsed;
            CodexLoggedOut = other.CodexLoggedOut;
            ClaudeLoggedOut = other.ClaudeLoggedOut;
            MuseLoggedOut = other.MuseLoggedOut;
            GeminiLoggedOut = other.GeminiLoggedOut;
            CodexLoginMethod = other.CodexLoginMethod;
            ClaudeLoginMethod = other.ClaudeLoginMethod;
            FiveHourResetMode = other.FiveHourResetMode;
            WeeklyResetMode = other.WeeklyResetMode;
            WarningRemainingPercent = other.WarningRemainingPercent;
            CriticalRemainingPercent = other.CriticalRemainingPercent;
        }

        public void ResetToDefaults()
        {
            CopyFrom(new AppSettings());
        }

        // Queue UI snapshots in order so disk I/O never holds up Explorer input.
        Task pendingSave = Task.FromResult(0);

        public void Save()
        {
            var snapshot = new AppSettings();
            snapshot.CopyFrom(this);
            pendingSave = pendingSave.ContinueWith(_ => SettingsStore.Save(SettingsPath, snapshot), TaskScheduler.Default);
        }

        public void FlushSaves()
        {
            pendingSave.Wait();
        }
    }
}
