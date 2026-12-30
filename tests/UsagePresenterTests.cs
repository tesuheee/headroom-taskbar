using System;

namespace Headroom
{
    static class UsagePresenterTests
    {
        static readonly DateTime Now = new DateTime(2026, 5, 22, 12, 0, 0);

        public static void Run()
        {
            TestIconShowsFiveHourAndWeekly();
            TestIconShowsUsed();
            TestExhaustedWeekWins();
            TestWeeklyOnlyPlan();
            TestStatusMarks();
            TestStaleValuesAreInactive();
            TestLevelBoundaries();
            TestResetText();
            TestTooltipLength();
            TestCardRows();
            TestStripTargets();
            TestStripWidth();
            TestValueAnimation();
            TestResetColumn();
            TestFillLength();
            TestCardExhausted();
            TestCardWithoutValues();
            TestAdditionalTokens();
            Console.WriteLine("UsagePresenterTests: passed");
        }

        static void TestIconShowsFiveHourAndWeekly()
        {
            var view = UsagePresenter.Icon(Service(28, 55), new AppSettings());
            Equal("72", view.Text, "remaining text");
            Equal(UsageLevel.Normal, view.TextLevel, "5h level");
            Equal(45, view.BarPercent, "weekly bar");
            Equal(UsageLevel.Warning, view.BarLevel, "weekly level");
        }

        static void TestIconShowsUsed()
        {
            var view = UsagePresenter.Icon(Service(80, 10), new AppSettings { ClaudeShowUsed = true });
            Equal("80", view.Text, "used text");
            Equal(UsageLevel.Critical, view.TextLevel, "used level follows remaining");
            Equal(10, view.BarPercent, "used bar");
        }

        static void TestExhaustedWeekWins()
        {
            var view = UsagePresenter.Icon(Service(0, 100), new AppSettings());
            Equal("0", view.Text, "exhausted week text");
            Equal(UsageLevel.Critical, view.TextLevel, "exhausted week level");
        }

        static void TestWeeklyOnlyPlan()
        {
            var view = UsagePresenter.Icon(Service(null, 40), new AppSettings());
            Equal("60", view.Text, "weekly only text");
        }

        static void TestStatusMarks()
        {
            var service = Service(null, null);
            service.Status = "login_required";
            Equal("!", UsagePresenter.Icon(service, new AppSettings()).Text, "login mark");
            service.Status = "starting";
            Equal("–", UsagePresenter.Icon(service, new AppSettings()).Text, "no value mark");
        }

        static void TestStaleValuesAreInactive()
        {
            var service = Service(28, 40);
            service.Status = "fetch_error";
            var view = UsagePresenter.Icon(service, new AppSettings());
            Equal("72", view.Text, "stale text");
            Equal(UsageLevel.Inactive, view.TextLevel, "stale level");
        }

        static void TestLevelBoundaries()
        {
            var settings = new AppSettings();
            Equal(UsageLevel.Normal, UsagePresenter.Level(51, settings), "above warning");
            Equal(UsageLevel.Warning, UsagePresenter.Level(50, settings), "at warning");
            Equal(UsageLevel.Critical, UsagePresenter.Level(30, settings), "at critical");
        }

        static void TestResetText()
        {
            Equal("あと3時間53分", UsagePresenter.ResetText("2026/5/22 15:53", "relative", false, Now), "ja countdown");
            Equal("in 4d 1h", UsagePresenter.ResetText("2026/5/26 13:00", "relative", true, Now), "en countdown");
            Equal("15:53", UsagePresenter.ResetText("2026/5/22 15:53", "time", false, Now), "today clock");
            Equal("明日 0:59", UsagePresenter.ResetText("2026/5/23 0:59", "time", false, Now), "tomorrow clock");
            Equal("5/25 0:59", UsagePresenter.ResetText("2026/5/25 0:59", "time", false, Now), "later clock");
            Equal("リセット確認中", UsagePresenter.ResetText("2026/5/22 11:59", "relative", false, Now), "past reset");
            Equal("", UsagePresenter.ResetText(null, "relative", false, Now), "no reset");
        }

        static void TestTooltipLength()
        {
            foreach (string language in new[] { "ja", "en" })
                foreach (string mode in new[] { "relative", "time" })
                    foreach (string status in new[] { null, "fetch_error" })
                    {
                        var service = Service(0, 0);
                        service.Status = status;
                        service.Data.FiveHourReset = "2026/5/23 10:59";
                        service.Data.WeeklyReset = "2026/5/28 23:59";
                        var settings = new AppSettings { MenuLanguage = language, FiveHourResetMode = mode, WeeklyResetMode = mode };
                        string text = UsagePresenter.Tooltip(service, settings, Now);
                        if (text.Length > 63 || text.EndsWith("…"))
                            throw new InvalidOperationException("tooltip does not fit: " + text);
                    }
        }

        static void TestCardRows()
        {
            var service = Service(28, 55);
            service.Data.FiveHourReset = "2026/5/22 15:53";
            service.Data.WeeklyReset = "2026/5/26 13:00";
            var card = UsagePresenter.Card(service, new AppSettings { MenuLanguage = "en", DisplayLanguage = "ja" }, Now);
            Equal(2, card.Rows.Length, "card rows");
            Equal(72, card.Rows[0].Percent, "card 5h");
            Equal("3時間53分", card.Rows[0].Reset, "card countdown");
            Equal(UsageLevel.Warning, card.Rows[1].Level, "card weekly level");
            Equal("5/26 13:00", card.Rows[1].Reset, "card clock");
            Equal(service.Name, card.Name, "card service");

            service.Status = "fetch_error";
            Equal(UsageLevel.Inactive, UsagePresenter.Card(service, new AppSettings(), Now).Rows[0].Level, "stale card");
            Equal(1, UsagePresenter.Card(Service(null, 40), new AppSettings(), Now).Rows.Length, "weekly only card");
        }

        static void TestStripTargets()
        {
            var settings = new AppSettings();
            var service = Service(28, 55);
            service.Data.FiveHourReset = "2026/5/22 15:53";
            service.Data.WeeklyReset = "2026/5/26 13:00";
            var cards = new[] { UsagePresenter.Card(service, settings, Now) };
            var used = new ValueAnimation(true);
            var remaining = new ValueAnimation(false);
            Equal(0f, used.Value(40, 0), "used starts empty");
            Equal(99f, remaining.Value(40, 0), "remaining starts with two digits");
            Equal(100f, remaining.Value(100, 0), "full quota stays full");
            Equal(100f, remaining.Value(100, .5f), "full quota does not move");
            Equal(30f, used.Value(40, .5f), "used grows");
            Equal(54.75f, remaining.Value(40, .5f), "remaining shrinks");
            Equal(40f, remaining.Value(40, 1), "remaining settles");
            Equal(40f, used.Value(40, 1), "used settles");
            var targets = new System.Collections.Generic.List<StripTarget>();
            using (TaskbarStripRenderer.Render(cards, 48, 1, StripDensity.Full, true, Theme.Dark, targets))
            {
                Equal(4, targets.Count, "two values and two reset times");
                targets[0].Toggle(settings);
                Equal(28, UsagePresenter.Card(service, settings, Now).Rows[0].Percent, "used");
                Equal(true, settings.CodexShowUsed && settings.ClaudeShowUsed && settings.MuseShowUsed && settings.GeminiShowUsed, "all services used");
                targets[2].Toggle(settings);
                Equal(false, settings.CodexShowUsed || settings.ClaudeShowUsed || settings.MuseShowUsed || settings.GeminiShowUsed, "all services remaining");
                settings.WeeklyResetMode = "relative";
                targets[1].Toggle(settings);
                Equal("time", settings.FiveHourResetMode, "5h clock");
                Equal("time", settings.WeeklyResetMode, "weekly follows 5h");
                targets[3].Toggle(settings);
                Equal("relative", settings.WeeklyResetMode, "weekly countdown");
                Equal("relative", settings.FiveHourResetMode, "5h follows weekly");
            }
            targets.Clear();
            using (TaskbarStripRenderer.Render(cards, 48, 1, StripDensity.NoResetText, true, Theme.Dark, targets))
                Equal(2, targets.Count, "hidden times have no target");
        }

        static void TestFillLength()
        {
            var track = new System.Drawing.RectangleF(0, 0, 56, 7);
            Equal(0f, TaskbarStripRenderer.FillLength(track, 0), "empty bar");
            Equal(56f, TaskbarStripRenderer.FillLength(track, 100), "full bar");
            for (float percent = 0; percent < 100; percent += .25f)
            {
                float step = TaskbarStripRenderer.FillLength(track, percent + .25f) - TaskbarStripRenderer.FillLength(track, percent);
                if (step <= 0 || step > .6f) throw new InvalidOperationException("bar jumps at " + percent + "%");
            }
        }

        static void TestResetColumn()
        {
            var settings = new AppSettings { DisplayLanguage = "en", FiveHourResetMode = "relative", WeeklyResetMode = "relative" };
            var service = Service(28, 55);
            service.Data.FiveHourReset = "2026/5/22 15:53";
            service.Data.WeeklyReset = "2026/5/26 13:00";
            var rows = UsagePresenter.Card(service, settings, Now).Rows;
            Equal(2, rows[0].Amounts.Length, "countdown amounts");
            Equal("3h", rows[0].Amounts[0].ToString(), "hours");
            Equal("53m", rows[0].Amounts[1].ToString(), "minutes");

            Equal("4d 01h", rows[1].Reset, "two digits after days");
            service.Data.WeeklyReset = "2026/5/22 12:05";
            Equal("5m", UsagePresenter.Card(service, settings, Now).Rows[1].Reset, "minutes alone");
            service.Data.WeeklyReset = "2026/5/26 13:00";

            int expected = CountdownWidth(service, settings, 10);
            for (int minutes = 1; minutes < 60; minutes++)
                Equal(expected, CountdownWidth(service, settings, minutes), "strip width at " + minutes + " minutes");

            settings.FiveHourResetMode = "time";
            Equal(true, UsagePresenter.Card(service, settings, Now).Rows[0].Amounts == null, "clock has no amounts");
        }

        static int CountdownWidth(ServiceState service, AppSettings settings, int minutes)
        {
            service.Data.FiveHourReset = Now.AddMinutes(120 + minutes).ToString("yyyy/M/d H:mm");
            var cards = new[] { UsagePresenter.Card(service, settings, Now) };
            return TaskbarStripRenderer.MeasureWidth(cards, 48, 1, StripDensity.Full, true);
        }

        static void TestValueAnimation()
        {
            var cards = new[] { UsagePresenter.Card(Service(28, 40), new AppSettings(), Now) };
            var targets = new System.Collections.Generic.List<StripTarget>();
            var animation = new ValueAnimation(false);
            using (var still = TaskbarStripRenderer.Render(cards, 48, 1, StripDensity.Full, true, Theme.Dark, targets))
            using (var full = TaskbarStripRenderer.Render(new[] { UsagePresenter.Card(Service(1, 1), new AppSettings(), Now) }, 48, 1, StripDensity.Full, true, Theme.Dark, targets))
            using (var background = TaskbarStripRenderer.Render(cards, 48, 1, StripDensity.Full, true, Theme.Dark, targets, animation))
            using (var first = (System.Drawing.Bitmap)background.Clone())
            using (var last = (System.Drawing.Bitmap)background.Clone())
            {
                animation.Draw(last, 1);
                Equal(true, SamePixels(still, last), "last frame shows the current values");
                animation.Draw(first, 0);
                Equal(true, SamePixels(full, first), "first frame shows 99%");
            }
        }

        static bool SamePixels(System.Drawing.Bitmap a, System.Drawing.Bitmap b)
        {
            if (a.Size != b.Size) return false;
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
            return true;
        }

        static void TestStripWidth()
        {
            foreach (var density in new[] { StripDensity.Full, StripDensity.ShortBars, StripDensity.NoResetText })
                foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    int expected = StripWidth(100, density, scale);
                    for (int used = 0; used < 100; used++)
                        Equal(expected, StripWidth(used, density, scale), "strip width at " + used + "%");
                }
        }

        static int StripWidth(int used, StripDensity density, float scale)
        {
            var cards = new[] { UsagePresenter.Card(Service(used, used), new AppSettings(), Now) };
            return TaskbarStripRenderer.MeasureWidth(cards, (int)(48 * scale), scale, density, true);
        }

        static void TestAdditionalTokens()
        {
            var settings = new AppSettings { DisplayLanguage = "ja" };
            var service = new ServiceState("Muse", "", System.Drawing.Color.Black) { Status = "" };
            service.Data = new UsageData { WeeklyUsed = 100, TopupRemaining = 32.9, TopupTokensLeft = 9.8e8 };

            var rows = UsagePresenter.Card(service, settings, DateTime.Now).Rows;
            Equal(2, rows.Length, "weekly and additional rows");
            Equal(false, rows[1].HasResetTime, "tokens have no reset");
            Equal("+", rows[1].Label, "additional label");
            Equal(33, rows[1].Percent, "additional percent");
            Equal("9.8億", rows[1].Reset, "additional tokens");
            Equal("33", UsagePresenter.Icon(service, settings).Text, "icon falls back to additional tokens");

            Equal("980M", UsagePresenter.TokenCount(9.8e8, true), "English token count");
            Equal("2.8B", UsagePresenter.TokenCount(2.8e9, true), "English billions");
            Equal("0", UsagePresenter.TokenCount(0, false), "no tokens");
            Equal("", UsagePresenter.TokenCount(null, false), "unknown count");
        }

        static void TestCardExhausted()
        {
            var card = UsagePresenter.Card(Service(20, 100), new AppSettings(), Now);
            Equal(UsageLevel.Inactive, card.Rows[0].Level, "blocked 5h row");
            Equal(UsageLevel.Critical, card.Rows[1].Level, "exhausted weekly row");
        }

        static void TestCardWithoutValues()
        {
            var service = Service(28, 55);
            service.Status = "login_required";
            var card = UsagePresenter.Card(service, new AppSettings { MenuLanguage = "en", DisplayLanguage = "ja" }, Now);
            Equal(0, card.Rows.Length, "login card rows");
            Equal("ログインが必要です", card.Message, "login card message");
        }

        static ServiceState Service(double? five, double? week)
        {
            var service = new ServiceState("Claude", "", System.Drawing.Color.Black);
            service.Data = new UsageData { Name = "Claude", FiveHourUsed = five, WeeklyUsed = week };
            service.Status = null;
            return service;
        }

        static void Equal(object expected, object actual, string label)
        {
            if (!object.Equals(expected, actual))
                throw new InvalidOperationException(label + ": expected " + expected + ", got " + actual);
        }
    }
}
