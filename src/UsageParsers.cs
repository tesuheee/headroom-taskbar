using System;
using System.Text.RegularExpressions;
using System.Globalization;

namespace Headroom
{
    static class UsageParsers
    {
        const long FiveHourWindowSeconds = 5 * 60 * 60;
        const long WeeklyWindowSeconds = 7 * 24 * 60 * 60;

        public static UsageData ParseClaudeApi(string json)
        {
            var data = new UsageData { Name = "Claude", Source = "Claude API", UpdatedAt = DateTime.Now };
            if (string.IsNullOrWhiteSpace(json))
            {
                data.Status = "no_data";
                return data;
            }

            var root = Json.ParseObject(json);
            if (root == null)
            {
                data.Status = "no_data";
                return data;
            }

            var five = Json.Object(root, "five_hour");
            if (five != null)
            {
                data.FiveHourUsed = Json.Double(five, "utilization");
                string reset = Json.String(five, "resets_at");
                if (!string.IsNullOrEmpty(reset)) data.FiveHourReset = ConvertIsoToLegacyFormat(reset);
            }

            var week = Json.Object(root, "seven_day");
            if (week != null)
            {
                data.WeeklyUsed = Json.Double(week, "utilization");
                string reset = Json.String(week, "resets_at");
                if (!string.IsNullOrEmpty(reset)) data.WeeklyReset = ConvertIsoToLegacyFormat(reset);
            }

            if (!data.HasAnyValue()) data.Status = "no_data";
            return data;
        }

        public static UsageData ParseCodexApi(string json)
        {
            var data = new UsageData { Name = "Codex", Source = "Codex API", UpdatedAt = DateTime.Now };
            if (string.IsNullOrWhiteSpace(json))
            {
                data.Status = "no_data";
                return data;
            }

            var root = Json.ParseObject(json);
            if (root == null)
            {
                data.Status = "no_data";
                return data;
            }

            var rateLimit = Json.Object(root, "rate_limit");
            var searchRoot = rateLimit ?? root;

            AssignCodexWindow(data, Json.Object(searchRoot, "primary_window"), true);
            AssignCodexWindow(data, Json.Object(searchRoot, "secondary_window"), false);

            if (!data.HasAnyValue()) data.Status = "no_data";
            return data;
        }

        // Reads labels such as "3% used (2.8B tokens left)", which muse.ai writes in the language of the account.
        public static double? ParseTokenCount(string label)
        {
            var match = Regex.Match(label ?? "", @"([\d.,]+)\s*([KMBT千万億兆]?)\s*(?:tokens?\b|トークン)", RegexOptions.IgnoreCase);
            double value;
            if (!match.Success || !double.TryParse(match.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return null;
            switch (match.Groups[2].Value.ToUpperInvariant())
            {
                case "K": case "千": return value * 1e3;
                case "万": return value * 1e4;
                case "M": return value * 1e6;
                case "億": return value * 1e8;
                case "B": return value * 1e9;
                case "T": case "兆": return value * 1e12;
                default: return value;
            }
        }

        // Input is the message of muse-usage.js. Muse has a weekly window and a balance of additional tokens.
        public static UsageData ParseMuse(string json)
        {
            var data = new UsageData { Name = "Muse", Source = "muse.ai", UpdatedAt = DateTime.Now };
            var root = string.IsNullOrWhiteSpace(json) ? null : Json.ParseObject(json);
            if (root != null && Json.String(root, "state") == "ok")
            {
                data.WeeklyUsed = Json.Double(root, "percentUsed");
                long? reset = Json.Long(root, "resetsAt");
                if (reset.HasValue && reset.Value > 0) data.WeeklyReset = ConvertUnixSecondsToLegacyFormat(reset.Value);
                data.WeeklyTokensLeft = ParseTokenCount(Json.String(root, "usageLabel"));
                double? balance = Json.Double(root, "topupBalance"), total = Json.Double(root, "topupTotal");
                if (balance.HasValue && total.HasValue && total.Value > 0)
                {
                    data.TopupRemaining = balance.Value / total.Value * 100;
                    data.TopupTokensLeft = ParseTokenCount(Json.String(root, "topupLabel"));
                }
            }
            if (!data.HasAnyValue()) data.Status = "no_data";
            return data;
        }

        // Input is the message of gemini-usage.js.
        public static UsageData ParseGemini(string json)
        {
            var data = new UsageData { Name = "Gemini", Source = "gemini.google.com", UpdatedAt = DateTime.Now };
            var root = string.IsNullOrWhiteSpace(json) ? null : Json.ParseObject(json);
            if (root != null && Json.String(root, "state") == "ok")
            {
                var fiveHour = Json.Object(root, "fiveHour");
                if (fiveHour != null)
                {
                    data.FiveHourUsed = Json.Double(fiveHour, "percentUsed");
                    string reset = Json.String(fiveHour, "resetsAt");
                    if (!string.IsNullOrEmpty(reset)) data.FiveHourReset = ConvertIsoToLegacyFormat(reset);
                }
                var weekly = Json.Object(root, "weekly");
                if (weekly != null)
                {
                    data.WeeklyUsed = Json.Double(weekly, "percentUsed");
                    string reset = Json.String(weekly, "resetsAt");
                    if (!string.IsNullOrEmpty(reset)) data.WeeklyReset = ConvertIsoToLegacyFormat(reset);
                }
            }
            if (!data.HasAnyValue()) data.Status = "no_data";
            return data;
        }

        static void AssignCodexWindow(UsageData data, System.Collections.Generic.Dictionary<string, object> window, bool isPrimary)
        {
            if (window == null) return;

            long? duration = Json.Long(window, "limit_window_seconds");
            bool isWeekly = duration == WeeklyWindowSeconds ||
                (duration != FiveHourWindowSeconds && !isPrimary);

            double? used = Json.Double(window, "used_percent");
            long? reset = Json.Long(window, "reset_at");
            string resetText = reset.HasValue && reset.Value > 0
                ? ConvertUnixSecondsToLegacyFormat(reset.Value)
                : null;

            if (isWeekly)
            {
                data.WeeklyUsed = used;
                data.WeeklyReset = resetText;
            }
            else
            {
                data.FiveHourUsed = used;
                data.FiveHourReset = resetText;
            }
        }

        static string ConvertIsoToLegacyFormat(string iso)
        {
            DateTimeOffset dto;
            if (DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out dto))
                return dto.ToLocalTime().ToString("yyyy/M/d H:mm", CultureInfo.InvariantCulture);
            return iso;
        }

        static string ConvertUnixSecondsToLegacyFormat(long unixSec)
        {
            try
            {
                var dto = DateTimeOffset.FromUnixTimeSeconds(unixSec);
                return dto.ToLocalTime().ToString("yyyy/M/d H:mm", CultureInfo.InvariantCulture);
            }
            catch { return null; }
        }
    }
}
