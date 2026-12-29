using System;

namespace Headroom
{
    enum UsageLevel { Normal, Warning, Critical, Inactive }

    // What a notification icon shows: a number (or mark) and the weekly bar below it.
    struct IconView
    {
        public string Text;
        public UsageLevel TextLevel;
        public int? BarPercent;
        public UsageLevel BarLevel;

        public string Key
        {
            get { return Text + "|" + TextLevel + "|" + BarPercent + "|" + BarLevel; }
        }
    }

    // One quota window in the taskbar strip.
    struct UsageRow
    {
        public string Label;
        public int Percent;
        public UsageLevel Level;
        public string Reset;
        public bool HasResetTime;
    }

    // One service in the taskbar strip: its quota windows, or a message when there are no values.
    struct UsageCard
    {
        public string Name;
        public System.Drawing.Color Accent;
        public UsageRow[] Rows;
        public string Message;

        public string Key
        {
            get
            {
                string key = Name + "|" + Accent.ToArgb() + "|" + Message;
                foreach (var row in Rows) key += "|" + row.Label + "|" + row.Percent + "|" + row.Level + "|" + row.Reset;
                return key;
            }
        }
    }

    // Converts a service state into icon content and display strings.
    static class UsagePresenter
    {
        const int MaxTooltipLength = 63;

        public static bool ShowUsed(ServiceState service, AppSettings settings)
        {
            return settings.ShowsUsed(service.Name);
        }

        public static IconView Icon(ServiceState service, AppSettings settings)
        {
            if (NeedsLogin(service.Status))
                return new IconView { Text = "!", TextLevel = UsageLevel.Warning };

            UsageData data = service.Data;
            if (!data.HasAnyValue())
                return new IconView { Text = "–", TextLevel = UsageLevel.Inactive };

            bool showUsed = ShowUsed(service, settings);
            int? fiveRemaining = data.FiveHourRemainingPercent();
            int? weekRemaining = data.WeeklyRemainingPercent();

            // An exhausted week blocks the 5-hour window, and some plans report only a weekly window.
            bool useWeekly = !fiveRemaining.HasValue || (weekRemaining.HasValue && weekRemaining.Value <= 0);
            int remaining = (useWeekly ? weekRemaining : fiveRemaining).Value;

            // Additional tokens still work when the week is exhausted.
            int? topup = data.TopupDisplayPercent(false);
            if (weekRemaining.HasValue && weekRemaining.Value <= 0 && topup.HasValue) remaining = topup.Value;

            bool stale = IsStale(service.Status);
            return new IconView
            {
                Text = (showUsed ? 100 - remaining : remaining).ToString(),
                TextLevel = stale ? UsageLevel.Inactive : Level(remaining, settings),
                BarPercent = data.WeeklyDisplayPercent(showUsed),
                BarLevel = stale ? UsageLevel.Inactive : Level(weekRemaining, settings)
            };
        }

        public static UsageCard Card(ServiceState service, AppSettings settings, DateTime now)
        {
            UsageData data = service.Data;
            if (NeedsLogin(service.Status) || !data.HasAnyValue())
                return new UsageCard { Name = service.Name, Accent = service.Accent, Rows = new UsageRow[0], Message = StatusText(service, settings.EnglishDisplay) };

            bool showUsed = ShowUsed(service, settings);
            bool stale = IsStale(service.Status);
            int? fiveRemaining = data.FiveHourRemainingPercent();
            int? weekRemaining = data.WeeklyRemainingPercent();
            bool weekExhausted = weekRemaining.HasValue && weekRemaining.Value <= 0;

            var rows = new System.Collections.Generic.List<UsageRow>();
            // An exhausted week blocks the 5-hour window.
            if (fiveRemaining.HasValue)
                rows.Add(Row("5h", data.FiveHourDisplayPercent(showUsed).Value, stale || weekExhausted ? UsageLevel.Inactive : Level(fiveRemaining, settings),
                    data.FiveHourReset, data.FiveHourNotStarted, settings.FiveHourResetMode, settings.EnglishDisplay, now));
            if (weekRemaining.HasValue)
                rows.Add(Row("7d", data.WeeklyDisplayPercent(showUsed).Value, stale ? UsageLevel.Inactive : Level(weekRemaining, settings),
                    data.WeeklyReset, data.WeeklyNotStarted, settings.WeeklyResetMode, settings.EnglishDisplay, now));
            if (data.TopupRemaining.HasValue)
                rows.Add(new UsageRow
                {
                    Label = "+",
                    Percent = data.TopupDisplayPercent(showUsed).Value,
                    Level = stale ? UsageLevel.Inactive : Level(data.TopupDisplayPercent(false), settings),
                    Reset = TokenCount(data.TopupTokensLeft, settings.EnglishDisplay)
                });
            return new UsageCard
            {
                Name = service.Name,
                Accent = service.Accent,
                Rows = rows.ToArray()
            };
        }

        static UsageRow Row(string label, int percent, UsageLevel level, string reset, bool notStarted, string mode, bool english, DateTime now)
        {
            return new UsageRow
            {
                Label = label,
                Percent = percent,
                Level = level,
                HasResetTime = !notStarted && IsFutureReset(reset, now),
                Reset = notStarted ? (english ? "Not started" : "未開始") : ShortResetText(reset, mode, english, now)
            };
        }

        static bool IsFutureReset(string raw, DateTime now)
        {
            DateTime target;
            return !string.IsNullOrWhiteSpace(raw) && ResetTimes.TryParseTarget(raw, now, true, out target) && target > now;
        }

        public static UsageLevel Level(int? remaining, AppSettings settings)
        {
            if (!remaining.HasValue) return UsageLevel.Inactive;
            if (remaining.Value <= settings.CriticalRemainingPercent) return UsageLevel.Critical;
            if (remaining.Value <= settings.WarningRemainingPercent) return UsageLevel.Warning;
            return UsageLevel.Normal;
        }

        public static string Tooltip(ServiceState service, AppSettings settings, DateTime now)
        {
            bool en = settings.EnglishMenu;
            bool showUsed = ShowUsed(service, settings);
            string text = service.Name;
            if (service.Data.HasAnyValue() && !NeedsLogin(service.Status))
            {
                text += en ? (showUsed ? " used" : " left") : (showUsed ? " 使用量" : " 残量");
                if (IsStale(service.Status)) text += en ? " (stale)" : "（更新停止中）";
                text += TooltipRow(en ? "5h" : "5時間", service.Data.FiveHourDisplayPercent(showUsed),
                    ResetText(service.Data.FiveHourReset, settings.FiveHourResetMode, en, now));
                text += TooltipRow(en ? "1W" : "1週間", service.Data.WeeklyDisplayPercent(showUsed),
                    ResetText(service.Data.WeeklyReset, settings.WeeklyResetMode, en, now));
                text += TooltipRow("+", service.Data.TopupDisplayPercent(showUsed), TokenCount(service.Data.TopupTokensLeft, en));
            }
            else
            {
                text += "\n" + StatusText(service, en);
            }
            return text.Length <= MaxTooltipLength ? text : text.Substring(0, MaxTooltipLength - 1) + "…";
        }

        static string TooltipRow(string label, int? percent, string reset)
        {
            if (!percent.HasValue) return "";
            return "\n" + label + " " + percent.Value + "%" + (reset.Length > 0 ? " " + reset : "");
        }

        public static string ResetText(string raw, string mode, bool english, DateTime now)
        {
            DateTime target;
            if (string.IsNullOrWhiteSpace(raw) || !ResetTimes.TryParseTarget(raw, now, true, out target)) return "";
            if (target <= now) return english ? "resetting" : "リセット確認中";
            if (string.Equals(mode, "time", StringComparison.OrdinalIgnoreCase)) return ClockText(target, english, now);
            return english ? "in " + Duration(target - now, true) : "あと" + Duration(target - now, false);
        }

        public static string ShortResetText(string raw, string mode, bool english, DateTime now)
        {
            DateTime target;
            if (string.IsNullOrWhiteSpace(raw) || !ResetTimes.TryParseTarget(raw, now, true, out target)) return "";
            if (target <= now) return english ? "checking" : "確認中";
            return string.Equals(mode, "time", StringComparison.OrdinalIgnoreCase) ? ClockText(target, english, now) : Duration(target - now, english);
        }

        public static string ClockText(DateTime value, bool english, DateTime now)
        {
            if (value.Date == now.Date) return value.ToString("H:mm");
            if (value.Date == now.Date.AddDays(1)) return (english ? "tomorrow " : "明日 ") + value.ToString("H:mm");
            return value.Month + "/" + value.Day + " " + value.ToString("H:mm");
        }

        // Short form in the units of the language, such as 980M or 9.8億.
        public static string TokenCount(double? count, bool english)
        {
            if (!count.HasValue) return "";
            var units = english ? new[] { "T", "B", "M", "K" } : new[] { "兆", "億", "万" };
            var sizes = english ? new[] { 1e12, 1e9, 1e6, 1e3 } : new[] { 1e12, 1e8, 1e4 };
            double value = count.Value;
            string unit = "";
            for (int i = 0; i < units.Length; i++)
            {
                if (value < sizes[i]) continue;
                value /= sizes[i];
                unit = units[i];
                break;
            }
            return value.ToString(value < 100 ? "0.#" : "0", System.Globalization.CultureInfo.InvariantCulture) + unit;
        }

        static string Duration(TimeSpan span, bool english)
        {
            int total = (int)Math.Ceiling(span.TotalMinutes);
            int days = total / 1440;
            int hours = total % 1440 / 60;
            int minutes = total % 60;
            if (days > 0) return english ? days + "d " + hours + "h" : days + "日" + hours + "時間";
            if (hours > 0) return english ? hours + "h " + minutes + "m" : hours + "時間" + minutes + "分";
            return english ? minutes + "m" : minutes + "分";
        }

        public static string StatusText(ServiceState service, bool english)
        {
            switch (service.Status)
            {
                case "rate_limited":
                    string until = service.RateLimitedUntil.HasValue ? service.RateLimitedUntil.Value.ToString("H:mm") : "";
                    return english ? "Rate limited until " + until : "API の制限により " + until + " まで待機中";
                case "fetch_error": return english ? "Temporarily unreachable" : "一時的に API に接続できません";
                case "login_required": return english ? "Login required" : "ログインが必要です";
                case "login_pending": return english ? "Signing in…" : "ログイン中…";
                case "fixture_missing": return english ? "Fixture missing" : "フィクスチャなし";
                case "starting": return english ? "Loading…" : "取得中…";
                case "no_data": return english ? "No data" : "データなし";
                default: return "";
            }
        }

        public static bool NeedsLogin(string status)
        {
            return status == "login_required" || status == "login_pending";
        }

        static bool IsStale(string status)
        {
            return status == "rate_limited" || status == "fetch_error";
        }
    }
}
