using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Headroom
{
    sealed class TaskbarContext : ApplicationContext
    {
        sealed class ServiceIcon
        {
            public ServiceState Service;
            public NotifyIcon Notify;
            public string RenderedKey;
        }

        readonly AppSettings settings = AppSettings.Load();
        readonly UsageMonitor monitor;
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly MenuRenderer menuRenderer = new MenuRenderer();
        readonly List<ServiceIcon> icons = new List<ServiceIcon>();
        readonly TaskbarStrip strip = new TaskbarStrip();
        readonly Timer clock = new Timer { Interval = 10000 };
        static readonly Padding ItemPadding = new Padding(0, 3, 0, 3);
        ServiceIcon balloonIcon;
        bool menuOpenOnPress;
        Font headerFont;

        public TaskbarContext()
        {
            monitor = new UsageMonitor(settings);
            monitor.Changed += UpdateDisplay;
            strip.StateChanged += UpdateDisplay;
            strip.Pressed += () => menuOpenOnPress = menu.Visible;
            strip.Clicked += HandleStripClick;
            clock.Tick += (s, e) => UpdateDisplay();
            clock.Start();
            monitor.Problem += ShowProblem;
            menu.Font = SystemFonts.MessageBoxFont;
            menuRenderer.Attach(menu);
            menu.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };

            // Windows remembers icon placement by creation order, so every service always has its icon.
            foreach (var service in monitor.Services) AddIcon(service);
            UpdateDisplay();
            Run(monitor.StartAsync);
        }

        string T(string ja, string en)
        {
            return settings.EnglishMenu ? en : ja;
        }

        void AddIcon(ServiceState service)
        {
            var notify = new NotifyIcon { ContextMenuStrip = menu };
            notify.MouseUp += (s, e) => { if (e.Button == MouseButtons.Left) ShowMenu(notify); };
            var icon = new ServiceIcon { Service = service, Notify = notify };
            EventHandler balloonDone = (s, e) => { if (balloonIcon == icon) { balloonIcon = null; UpdateDisplay(); } };
            notify.BalloonTipClosed += balloonDone;
            notify.BalloonTipClicked += balloonDone;
            icons.Add(icon);
        }

        // NotifyIcon opens its menu on right click only; its own method also handles focus and placement.
        static void ShowMenu(NotifyIcon notify)
        {
            var method = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
            if (method != null) method.Invoke(notify, null);
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

        // Pressing the button already closes an open menu, so the release must not open it again.
        void HandleStripClick(Point position, StripTarget? target)
        {
            bool wasOpen = menuOpenOnPress;
            menuOpenOnPress = false;
            if (wasOpen) menu.Close();
            else if (target.HasValue)
            {
                target.Value.Toggle(settings);
                if (target.Value.ResetLabel == null) strip.AnimateValues(settings.ShowsUsed(target.Value.Service));
                settings.Save();
                UpdateDisplay();
            }
            else ShowMenu(position);
        }

        void ShowMenu(Point position)
        {
            // The position is calculated from the menu's size before the Opening event fills it.
            BuildMenu();
            menu.Show(position, ToolStripDropDownDirection.AboveLeft);
            // The menu closes on an outside click only while it is the foreground window.
            SetForegroundWindow(menu.Handle);
        }

        void UpdateDisplay()
        {
            DateTime now = DateTime.Now;
            strip.Update(monitor.OrderedServices.Where(monitor.IsShown).Select(service => UsagePresenter.Card(service, settings, now)).ToList(),
                settings.EnglishDisplay, settings.ShowInTaskbar);
            bool useIcons = !settings.ShowInTaskbar || strip.State == StripState.NoRoom;
            int size = SystemInformation.SmallIconSize.Width;
            Theme theme = Theme.Current;
            foreach (var icon in icons)
            {
                IconView view = UsagePresenter.Icon(icon.Service, settings);
                string key = view.Key + "|" + size + "|" + theme.IsLight;
                if (icon.RenderedKey != key)
                {
                    Icon previous = icon.Notify.Icon;
                    icon.Notify.Icon = TrayIconRenderer.Render(view, icon.Service.Accent, size, theme);
                    if (previous != null) previous.Dispose();
                    icon.RenderedKey = key;
                }
                string tooltip = UsagePresenter.Tooltip(icon.Service, settings, now);
                if (icon.Notify.Text != tooltip) icon.Notify.Text = tooltip;
                bool visible = (useIcons && monitor.IsShown(icon.Service)) || icon == balloonIcon;
                if (icon.Notify.Visible != visible) icon.Notify.Visible = visible;
            }
        }

        void ShowProblem(string message)
        {
            // Windows shows balloons only for a visible icon.
            var icon = icons.FirstOrDefault(i => i.Notify.Visible) ?? icons[0];
            balloonIcon = icon;
            UpdateDisplay();
            icon.Notify.ShowBalloonTip(10000, "Headroom Taskbar", message, ToolTipIcon.Warning);
        }

        async void Run(Func<Task> action)
        {
            try { await action(); }
            catch (Exception ex) { DebugLog.Write("app-error.txt", ex.ToString()); }
        }

        void BuildMenu()
        {
            menuRenderer.Theme = Theme.Current;
            var old = menu.Items.Cast<ToolStripItem>().ToArray();
            menu.Items.Clear();
            foreach (var item in old) item.Dispose();
            if (headerFont == null) headerFont = new Font(menu.Font, FontStyle.Bold);

            foreach (var service in monitor.OrderedServices)
                if (monitor.IsShown(service)) AddServiceSection(service);

            menu.Items.Add(Item(T("今すぐ更新", "Refresh now"), () => Run(monitor.RefreshAllAsync)));
            menu.Items.Add(Check(BoostText(), monitor.BoostActive, () => Run(monitor.ToggleBoostAsync)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(DisplayMenu());
            menu.Items.Add(RefreshMenu());
            menu.Items.Add(ThresholdMenu());
            foreach (var service in monitor.OrderedServices)
                if (monitor.IsShown(service)) menu.Items.Add(AccountMenu(service));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Check(T("Windows の起動時に開始", "Start with Windows"), Autostart.Enabled, () => Autostart.Enabled = !Autostart.Enabled));
            menu.Items.Add(LanguageMenu(T("メニューの言語 (Language)", "Menu language"), settings.MenuLanguage, v => settings.MenuLanguage = v));
            menu.Items.Add(Submenu("Headroom Taskbar " + AppInfo.DisplayVersion,
                Item(T("設定ファイルの場所を開く", "Reveal settings file"), () => Process.Start("explorer.exe", "/select,\"" + AppSettings.SettingsPath + "\"")),
                Item(T("ログフォルダを開く", "Open logs folder"), OpenLogs),
                Item(T("設定を初期値に戻す", "Reset settings to defaults"), () => { ResetSettings(); })));
            menu.Items.Add(Item(T("終了", "Exit"), ExitThread));
        }

        void AddServiceSection(ServiceState service)
        {
            bool showUsed = UsagePresenter.ShowUsed(service, settings);
            bool needsLogin = UsagePresenter.NeedsLogin(service.Status);
            string updated = service.IsRefreshing ? T("更新中…", "Updating…")
                : service.LastRefresh == DateTime.MinValue ? ""
                : service.LastRefresh.ToString("H:mm") + T(" 更新", " updated");
            var header = Item(service.Name, () => Run(() => monitor.RefreshAsync(service)), updated);
            header.Font = headerFont;
            header.Image = ServiceLogo.Render(service.Name, menu.ImageScalingSize.Width, menuRenderer.Theme);
            menu.Items.Add(header);

            string status = UsagePresenter.StatusText(service, settings.EnglishMenu);
            if (needsLogin)
            {
                if (service.LoginInProgress) menu.Items.Add(new ToolStripMenuItem(status) { Enabled = false, Padding = ItemPadding });
                else menu.Items.Add(Item(T("ログイン…", "Log in…"), () => Run(() => monitor.LoginAsync(service))));
            }
            else
            {
                AddUsageRow(service, T("5時間", "5h"), service.Data.FiveHourDisplayPercent(showUsed), service.Data.FiveHourRemainingPercent(),
                    showUsed, service.Data.FiveHourReset, settings.FiveHourResetMode);
                AddUsageRow(service, T("1週間", "1W"), service.Data.WeeklyDisplayPercent(showUsed), service.Data.WeeklyRemainingPercent(),
                    showUsed, service.Data.WeeklyReset, settings.WeeklyResetMode);
                if (service.Data.WeeklyTokensLeft > 0)
                {
                    string tokens = UsagePresenter.TokenCount(service.Data.WeeklyTokensLeft, settings.EnglishMenu);
                    menu.Items.Add(new ToolStripMenuItem(T("週間枠の残り " + tokens + "トークン", tokens + " weekly tokens left")) { Enabled = false, Padding = ItemPadding });
                }
                AddTopupRow(service, showUsed);
                if (status.Length > 0) menu.Items.Add(new ToolStripMenuItem(status) { Enabled = false, Padding = ItemPadding });
            }
            menu.Items.Add(new ToolStripSeparator());
        }

        void AddUsageRow(ServiceState service, string label, int? percent, int? remaining, bool showUsed, string reset, string resetMode)
        {
            if (!percent.HasValue) return;
            string text = label + "  " + (showUsed ? T("使用 ", "used ") : T("残り ", "left ")) + percent.Value + "%";
            var item = Item(text, () => Run(() => monitor.RefreshAsync(service)),
                UsagePresenter.ResetText(reset, resetMode, settings.EnglishMenu, DateTime.Now));
            item.Tag = UsagePresenter.Level(remaining, settings);
            menu.Items.Add(item);
        }

        void AddTopupRow(ServiceState service, bool showUsed)
        {
            int? percent = service.Data.TopupDisplayPercent(showUsed);
            if (!percent.HasValue) return;
            string tokens = UsagePresenter.TokenCount(service.Data.TopupTokensLeft, settings.EnglishMenu);
            if (tokens.Length > 0) tokens = T("残り" + tokens + "トークン", tokens + " tokens left");
            var item = Item(T("追加トークン  ", "Additional  ") + (showUsed ? T("使用 ", "used ") : T("残り ", "left ")) + percent.Value + "%",
                () => Run(() => monitor.RefreshAsync(service)), tokens);
            item.Tag = UsagePresenter.Level(service.Data.TopupDisplayPercent(false), settings);
            menu.Items.Add(item);
        }

        string BoostText()
        {
            string text = T("ブースト（" + settings.BoostDurationMinutes + "分間、" + settings.BoostIntervalMinutes + "分ごとに更新）",
                "Boost (every " + settings.BoostIntervalMinutes + " min for " + settings.BoostDurationMinutes + " min)");
            DateTime? until = monitor.Claude.BoostUntil;
            if (monitor.BoostActive && until.HasValue)
                text += T(" " + until.Value.ToString("H:mm") + " まで", " until " + until.Value.ToString("H:mm"));
            return text;
        }

        ToolStripMenuItem DisplayMenu()
        {
            bool relative5 = settings.FiveHourResetMode == "relative";
            bool relativeW = settings.WeeklyResetMode == "relative";
            // At least one service has to stay visible, since its display is the only way to reach the menu.
            bool onlyOne = monitor.Services.Count(monitor.IsShown) == 1;
            var items = new List<ToolStripItem>
            {
                Setting(T("タスクバーに表示", "Show in the taskbar"), settings.ShowInTaskbar, () => settings.ShowInTaskbar = true),
                Setting(T("通知領域のアイコンに表示", "Show as notification icons"), !settings.ShowInTaskbar, () => settings.ShowInTaskbar = false),
                new ToolStripSeparator(),
            };
            foreach (var service in monitor.OrderedServices)
            {
                var item = ShowServiceItem(service);
                item.Enabled = !monitor.IsShown(service) || !onlyOne;
                items.Add(item);
            }
            if (!onlyOne) items.Add(OrderMenu());
            items.Add(new ToolStripSeparator());
            items.Add(LanguageMenu(T("表示の言語", "Display language"), settings.DisplayLanguage, v => settings.DisplayLanguage = v));
            foreach (var service in monitor.OrderedServices.Where(monitor.IsShown)) items.Add(ValueMenu(service.Name));
            items.Add(Submenu(T("5時間枠のリセット", "5h reset"),
                    Setting(T("残り時間", "Time left"), relative5, () => settings.FiveHourResetMode = "relative"),
                    Setting(T("時刻", "Clock time"), !relative5, () => settings.FiveHourResetMode = "time")));
            items.Add(Submenu(T("週間枠のリセット", "Weekly reset"),
                    Setting(T("残り時間", "Time left"), relativeW, () => settings.WeeklyResetMode = "relative"),
                    Setting(T("時刻", "Clock time"), !relativeW, () => settings.WeeklyResetMode = "time")));
            return Submenu(T("表示", "Display"), items.ToArray());
        }

        ToolStripMenuItem OrderMenu()
        {
            var shown = monitor.OrderedServices.Where(monitor.IsShown).ToList();
            return Submenu(T("並び順", "Order"), shown.Select((service, current) =>
                Submenu(service.Name, shown.Select((other, position) =>
                    Setting(PositionText(position, shown.Count), position == current, () => settings.MoveService(service.Name, position))).ToArray())).ToArray());
        }

        string PositionText(int position, int count)
        {
            if (position == 0) return T("左端", "Leftmost");
            if (position == count - 1) return T("右端", "Rightmost");
            return T("左から" + (position + 1) + "番目", "Position " + (position + 1) + " from the left");
        }

        ToolStripMenuItem ShowServiceItem(ServiceState service)
        {
            bool shown = monitor.IsShown(service);
            return Setting(T(service.Name + " を表示", "Show " + service.Name), shown, () =>
            {
                settings.SetShown(service.Name, !shown);
                if (!shown) Run(() => monitor.RefreshAsync(service));
            });
        }

        ToolStripMenuItem ValueMenu(string service)
        {
            bool used = settings.ShowsUsed(service);
            return Submenu(T(service + " の数値", service + " value"),
                Setting(T("残量", "Remaining"), !used, () => settings.SetShowsUsed(service, false)),
                Setting(T("使用量", "Used"), used, () => settings.SetShowsUsed(service, true)));
        }

        ToolStripMenuItem LanguageMenu(string text, string current, Action<string> apply)
        {
            bool english = string.Equals(current, "en", StringComparison.OrdinalIgnoreCase);
            return Submenu(text,
                Setting("日本語", !english, () => apply("ja")),
                Setting("English", english, () => apply("en")));
        }

        ToolStripMenuItem RefreshMenu()
        {
            string minutes = T("分", " min");
            return Submenu(T("更新間隔", "Refresh interval"),
                NumberMenu(T("通常", "Normal"), minutes, new[] { 5, 10, 15, 30, 60 }, settings.NormalIntervalMinutes, v => settings.NormalIntervalMinutes = v),
                NumberMenu(T("ブースト中", "During boost"), minutes, new[] { 1, 2, 3, 5 }, settings.BoostIntervalMinutes, v => settings.BoostIntervalMinutes = v),
                NumberMenu(T("ブーストの長さ", "Boost duration"), minutes, new[] { 15, 30, 60, 120 }, settings.BoostDurationMinutes, v => settings.BoostDurationMinutes = v));
        }

        ToolStripMenuItem ThresholdMenu()
        {
            return Submenu(T("警告する残量", "Warning thresholds"),
                NumberMenu(T("黄色", "Yellow"), "%", new[] { 30, 40, 50, 60, 70 }, settings.WarningRemainingPercent, v =>
                {
                    settings.WarningRemainingPercent = v;
                    settings.CriticalRemainingPercent = Math.Min(settings.CriticalRemainingPercent, v);
                }),
                NumberMenu(T("赤", "Red"), "%", new[] { 5, 10, 20, 30, 40 }, settings.CriticalRemainingPercent, v =>
                {
                    settings.CriticalRemainingPercent = v;
                    settings.WarningRemainingPercent = Math.Max(settings.WarningRemainingPercent, v);
                }));
        }

        ToolStripMenuItem AccountMenu(ServiceState service)
        {
            bool isClaude = service == monitor.Claude;
            string method = isClaude ? settings.ClaudeLoginMethod : settings.CodexLoginMethod;
            Action<string> setMethod = v => { if (isClaude) settings.ClaudeLoginMethod = v; else settings.CodexLoginMethod = v; };

            ToolStripMenuItem account;
            if (UsagePresenter.NeedsLogin(service.Status))
            {
                account = Item(T("ログイン…", "Log in…"), () => Run(() => monitor.LoginAsync(service)));
                account.Enabled = !service.LoginInProgress;
            }
            else
            {
                account = Item(T("ログアウト（このアプリのみ）", "Log out (this app only)"), () => Run(() => monitor.LogoutAsync(service)));
            }
            string title = T(service.Name + " アカウント", service.Name + " account");
            // Services that are read from their web site have a single way to sign in.
            if (monitor.UsesSite(service)) return Submenu(title, account);
            return Submenu(title,
                account,
                Submenu(T("ログイン方法", "Login method"),
                    Setting(T("ブラウザOAuth", "Browser OAuth"), method == "browser", () => setMethod("browser")),
                    Setting("CLI", method == "cli", () => setMethod("cli")),
                    Setting(T("自動", "Auto"), method == "auto", () => setMethod("auto"))));
        }

        void ResetSettings()
        {
            bool claudeLoggedOut = settings.ClaudeLoggedOut;
            bool codexLoggedOut = settings.CodexLoggedOut;
            bool museLoggedOut = settings.MuseLoggedOut;
            bool geminiLoggedOut = settings.GeminiLoggedOut;
            string menuLanguage = settings.MenuLanguage;
            string displayLanguage = settings.DisplayLanguage;
            settings.ResetToDefaults();
            settings.ClaudeLoggedOut = claudeLoggedOut;
            settings.CodexLoggedOut = codexLoggedOut;
            settings.MuseLoggedOut = museLoggedOut;
            settings.GeminiLoggedOut = geminiLoggedOut;
            settings.MenuLanguage = menuLanguage;
            settings.DisplayLanguage = displayLanguage;
            settings.Save();
            UpdateDisplay();
        }

        static void OpenLogs()
        {
            System.IO.Directory.CreateDirectory(DebugLog.DirectoryPath);
            Process.Start("explorer.exe", "\"" + DebugLog.DirectoryPath + "\"");
        }

        ToolStripMenuItem Item(string text, Action action, string detail = "")
        {
            var item = new ToolStripMenuItem(text) { ShortcutKeyDisplayString = detail, Padding = ItemPadding };
            item.Click += (s, e) =>
            {
                try { action(); }
                catch (Exception ex)
                {
                    DebugLog.Write("app-error.txt", ex.ToString());
                    ShowProblem(ex.Message);
                }
            };
            return item;
        }

        ToolStripMenuItem Check(string text, bool isChecked, Action action)
        {
            var item = Item(text, action);
            item.Checked = isChecked;
            return item;
        }

        ToolStripMenuItem Setting(string text, bool isChecked, Action apply)
        {
            return Check(text, isChecked, () =>
            {
                apply();
                settings.Save();
                UpdateDisplay();
            });
        }

        ToolStripMenuItem NumberMenu(string text, string unit, int[] presets, int current, Action<int> apply)
        {
            var items = presets.Union(new[] { current }).OrderBy(v => v)
                .Select(v => (ToolStripItem)Setting(v + unit, v == current, () => apply(v)));
            var item = Submenu(text, items.ToArray());
            item.ShortcutKeyDisplayString = current + unit;
            return item;
        }

        ToolStripMenuItem Submenu(string text, params ToolStripItem[] items)
        {
            var item = new ToolStripMenuItem(text) { Padding = ItemPadding };
            menuRenderer.Attach(item.DropDown);
            item.DropDownItems.AddRange(items);
            return item;
        }

        protected override void ExitThreadCore()
        {
            clock.Dispose();
            strip.Dispose();
            foreach (var icon in icons)
            {
                icon.Notify.Visible = false;
                icon.Notify.Dispose();
            }
            monitor.Dispose();
            settings.FlushSaves();
            base.ExitThreadCore();
        }
    }
}
