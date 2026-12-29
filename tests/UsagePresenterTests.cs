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
            TestCardExhausted();
            TestCardWithoutValues();
            Console.WriteLine("UsagePresenterTests: passed");
        }

        static void TestIconShowsFiveHourAndWeekly()
        {
            var view = UsagePresenter.Icon(Service(28, 55), new TraySettings());
            Equal("72", view.Text, "remaining text");
            Equal(UsageLevel.Normal, view.TextLevel, "5h level");
            Equal(45, view.BarPercent, "weekly bar");
            Equal(UsageLevel.Warning, view.BarLevel, "weekly level");
        }

        static void TestIconShowsUsed()
        {
            var view = UsagePresenter.Icon(Service(80, 10), new TraySettings { ClaudeShowUsed = true });
            Equal("80", view.Text, "used text");
            Equal(UsageLevel.Critical, view.TextLevel, "used level follows remaining");
            Equal(10, view.BarPercent, "used bar");
        }

        static void TestExhaustedWeekWins()
        {
            var view = UsagePresenter.Icon(Service(0, 100), new TraySettings());
            Equal("0", view.Text, "exhausted week text");
            Equal(UsageLevel.Critical, view.TextLevel, "exhausted week level");
        }

        static void TestWeeklyOnlyPlan()
        {
            var view = UsagePresenter.Icon(Service(null, 40), new TraySettings());
            Equal("60", view.Text, "weekly only text");
        }

        static void TestStatusMarks()
        {
            var service = Service(null, null);
            service.Status = "login_required";
            Equal("!", UsagePresenter.Icon(service, new TraySettings()).Text, "login mark");
            service.Status = "starting";
            Equal("–", UsagePresenter.Icon(service, new TraySettings()).Text, "no value mark");
        }

        static void TestStaleValuesAreInactive()
        {
            var service = Service(28, 40);
            service.Status = "fetch_error";
            var view = UsagePresenter.Icon(service, new TraySettings());
            Equal("72", view.Text, "stale text");
            Equal(UsageLevel.Inactive, view.TextLevel, "stale level");
        }

        static void TestLevelBoundaries()
        {
            var settings = new TraySettings();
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
                        var settings = new TraySettings { MenuLanguage = language, FiveHourResetMode = mode, WeeklyResetMode = mode };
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
            var card = UsagePresenter.Card(service, new TraySettings { MenuLanguage = "en", DisplayLanguage = "ja" }, Now);
            Equal(2, card.Rows.Length, "card rows");
            Equal(72, card.Rows[0].Percent, "card 5h");
            Equal("3時間53分", card.Rows[0].Reset, "card countdown");
            Equal(UsageLevel.Warning, card.Rows[1].Level, "card weekly level");
            Equal("5/26 13:00", card.Rows[1].Reset, "card clock");
            Equal(service.Name, card.Name, "card service");

            service.Status = "fetch_error";
            Equal(UsageLevel.Inactive, UsagePresenter.Card(service, new TraySettings(), Now).Rows[0].Level, "stale card");
            Equal(1, UsagePresenter.Card(Service(null, 40), new TraySettings(), Now).Rows.Length, "weekly only card");
        }

        static void TestCardExhausted()
        {
            var card = UsagePresenter.Card(Service(20, 100), new TraySettings(), Now);
            Equal(UsageLevel.Inactive, card.Rows[0].Level, "blocked 5h row");
            Equal(UsageLevel.Critical, card.Rows[1].Level, "exhausted weekly row");
        }

        static void TestCardWithoutValues()
        {
            var service = Service(28, 55);
            service.Status = "login_required";
            var card = UsagePresenter.Card(service, new TraySettings { MenuLanguage = "en", DisplayLanguage = "ja" }, Now);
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
