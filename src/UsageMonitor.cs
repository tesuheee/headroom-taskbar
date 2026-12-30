using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Headroom
{
    // Owns the service states: scheduled refresh, credential watching and login.
    // Create and call it on the UI thread; events are raised on that thread.
    sealed class UsageMonitor : IDisposable
    {
        const string ClaudeUrl = "https://claude.ai/settings/usage";
        const string CodexUrl = "https://chatgpt.com/codex/cloud/settings/analytics#usage";

        static readonly HttpClient httpClient;

        readonly AppSettings settings;
        readonly SynchronizationContext ui;
        readonly System.Windows.Forms.Timer schedulerTimer = new System.Windows.Forms.Timer();
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        readonly Dictionary<string, DateTime> lastNotify = new Dictionary<string, DateTime>();

        public readonly ServiceState Claude = new ServiceState("Claude", ClaudeUrl, Color.FromArgb(45, 132, 235));
        public readonly ServiceState Codex = new ServiceState("Codex", CodexUrl, Color.FromArgb(26, 177, 92));
        // Each refresh starts a browser, so services read from their web site have a lower limit for the interval.
        public readonly ServiceState Muse = new ServiceState("Muse", UsageSite.Muse.Url, Color.FromArgb(139, 98, 240)) { MinimumInterval = TimeSpan.FromMinutes(5) };
        public readonly ServiceState Gemini = new ServiceState("Gemini", UsageSite.Gemini.Url, Color.FromArgb(22, 176, 200)) { MinimumInterval = TimeSpan.FromMinutes(5) };
        readonly Dictionary<ServiceState, SiteUsageClient> siteClients;
        public readonly ServiceState[] Services;

        public event Action Changed;
        public event Action<string> Problem;

        static UsageMonitor()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        }

        public UsageMonitor(AppSettings settings)
        {
            this.settings = settings;
            ui = SynchronizationContext.Current;
            Services = new[] { Claude, Codex, Muse, Gemini };
            siteClients = new Dictionary<ServiceState, SiteUsageClient>
            {
                { Muse, new SiteUsageClient(UsageSite.Muse) },
                { Gemini, new SiteUsageClient(UsageSite.Gemini) }
            };
            foreach (var service in Services)
                if (settings.IsLoggedOut(service.Name)) MarkLoggedOut(service);
            schedulerTimer.Tick += async (s, e) => await RunScheduledRefreshAsync();
        }

        public static string ClaudeCredentialPath
        {
            get { return Path.Combine(UserProfile, ".claude", ".credentials.json"); }
        }

        public static string CodexCredentialPath
        {
            get { return Path.Combine(UserProfile, ".codex", "auth.json"); }
        }

        static string UserProfile
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); }
        }

        public async Task StartAsync()
        {
            if (HeadroomOptions.FixtureMode)
            {
                Watch(HeadroomOptions.FixtureDir, "*.json", "fixture", RefreshAllAsync);
            }
            else
            {
                Watch(Path.GetDirectoryName(ClaudeCredentialPath), Path.GetFileName(ClaudeCredentialPath), "Claude", () => OnCredentialChangedAsync(Claude));
                Watch(Path.GetDirectoryName(CodexCredentialPath), Path.GetFileName(CodexCredentialPath), "Codex", () => OnCredentialChangedAsync(Codex));
            }
            schedulerTimer.Interval = RefreshPolicy.SchedulerIntervalMs;
            schedulerTimer.Start();
            await RefreshAllAsync();
        }

        // Services in the order the user chose.
        public IEnumerable<ServiceState> OrderedServices
        {
            get { return Services.OrderBy(service => Array.IndexOf(settings.ServiceOrder, service.Name)); }
        }

        public bool UsesSite(ServiceState service)
        {
            return siteClients.ContainsKey(service);
        }

        public bool IsShown(ServiceState service)
        {
            return settings.IsShown(service.Name);
        }

        public async Task RefreshAllAsync()
        {
            await Task.WhenAll(Services.Where(IsShown).Select(RefreshAsync).ToList());
        }

        public async Task RefreshAsync(ServiceState service)
        {
            if (service.ManuallyLoggedOut)
            {
                MarkLoggedOut(service);
                RaiseChanged();
                return;
            }
            if (service.IsRefreshing) return;
            if (service.RateLimitedUntil.HasValue && service.RateLimitedUntil.Value > DateTime.Now)
            {
                service.Status = "rate_limited";
                RaiseChanged();
                return;
            }

            service.RateLimitedUntil = null;
            service.IsRefreshing = true;
            RaiseChanged();
            string logPrefix = service.Name.ToLowerInvariant();
            try
            {
                if (HeadroomOptions.FixtureMode)
                {
                    LoadFixture(service);
                    return;
                }

                UsageFetchResult result = service == Claude
                    ? await ClaudeUsageClient.FetchAsync(httpClient, ClaudeCredentialPath)
                    : UsesSite(service)
                        ? await siteClients[service].FetchAsync()
                        : await CodexUsageClient.FetchAsync(httpClient, CodexCredentialPath);
                if (result.CredentialRefreshed) lastNotify[service.Name] = DateTime.Now;
                // A logout during the request wins over its response.
                if (!service.ManuallyLoggedOut) ApplyFetchResult(service, result);
            }
            catch (Exception ex)
            {
                service.Status = "fetch_error";
                service.LastRefresh = DateTime.Now;
                DebugLog.Write(logPrefix + "-api-error.txt", ex.ToString());
            }
            finally
            {
                service.FailureCount = service.Status == "fetch_error" ? service.FailureCount + 1 : 0;
                service.IsRefreshing = false;
                RaiseChanged();
            }
        }

        async Task RunScheduledRefreshAsync()
        {
            await Task.WhenAll(Services.Where(IsShown).Select(RefreshIfDueAsync).ToList());
            // Countdown texts depend on the clock, so notify even without a fetch.
            RaiseChanged();
        }

        async Task RefreshIfDueAsync(ServiceState service)
        {
            if (service.LoginInProgress) return;
            var decision = RefreshPolicy.Evaluate(service, settings, DateTime.Now);
            if (decision.RateLimited)
            {
                service.Status = "rate_limited";
                return;
            }
            if (decision.RateLimitExpired) service.RateLimitedUntil = null;
            if (decision.BoostExpired) service.BoostUntil = null;
            if (decision.ShouldRefresh) await RefreshAsync(service);
        }

        static void ApplyFetchResult(ServiceState service, UsageFetchResult result)
        {
            if (!string.IsNullOrEmpty(result.DebugName))
                DebugLog.Write(result.DebugName, result.DebugText);
            if (result.Data != null) service.Data = result.Data;
            service.Status = result.Status ?? service.Data.Status;
            if (result.RateLimitedUntil.HasValue)
            {
                service.RateLimitedUntil = result.RateLimitedUntil;
                service.Status = "rate_limited";
            }
            service.LastRefresh = DateTime.Now;
        }

        void LoadFixture(ServiceState service)
        {
            string path = Path.Combine(HeadroomOptions.FixtureDir, service.Name.ToLowerInvariant() + ".json");
            if (!File.Exists(path))
            {
                service.Data = EmptyData(service, "fixture_missing");
            }
            else
            {
                string json = File.ReadAllText(path);
                if (Regex.IsMatch(json, "\"status\"\\s*:\\s*\"login_required\"", RegexOptions.IgnoreCase))
                    service.Data = EmptyData(service, "login_required");
                else
                    service.Data = service == Claude ? UsageParsers.ParseClaudeApi(json)
                        : service == Muse ? UsageParsers.ParseMuse(json)
                        : service == Gemini ? UsageParsers.ParseGemini(json)
                        : UsageParsers.ParseCodexApi(json);
            }
            service.Status = service.Data.Status;
            service.LastRefresh = DateTime.Now;
        }

        public bool BoostActive
        {
            get { return Services.Any(s => IsShown(s) && s.BoostActive); }
        }

        public async Task ToggleBoostAsync()
        {
            bool activate = !BoostActive;
            DateTime? until = activate
                ? DateTime.Now.AddMinutes(Math.Max(1, settings.BoostDurationMinutes))
                : (DateTime?)null;
            foreach (var service in Services) service.BoostUntil = until;
            RaiseChanged();
            if (activate) await RefreshAllAsync();
        }

        public async Task LoginAsync(ServiceState service)
        {
            if (service.LoginInProgress) return;
            SetLoggedOut(service, false);

            string cliName = service == Claude ? "claude" : "codex";
            string method = service == Claude ? settings.ClaudeLoginMethod : service == Codex ? settings.CodexLoginMethod : "browser";
            bool cliRequired = method == "cli";
            if (cliRequired || method == "auto")
            {
                bool available = await Task.Run(() => IsCliAvailable(cliName));
                if (available)
                {
                    StartCliLogin(service);
                    return;
                }
                if (cliRequired)
                {
                    service.Status = "login_required";
                    RaiseChanged();
                    RaiseProblem(T("CLI が見つかりません。ログイン方法をブラウザOAuthに変更してください。",
                        "CLI was not found. Change the login method to Browser OAuth."));
                    return;
                }
            }

            service.LoginInProgress = true;
            service.Status = "login_pending";
            RaiseChanged();
            bool ok = false;
            try
            {
                ok = service == Claude
                    ? await ClaudeBrowserLoginFlow.StartAsync(httpClient, ClaudeCredentialPath)
                    : UsesSite(service)
                        ? await siteClients[service].LoginAsync(T(service.Name + " にログイン - Headroom Taskbar", "Log in to " + service.Name + " - Headroom Taskbar"))
                        : await CodexBrowserLoginFlow.StartAsync(httpClient, CodexCredentialPath);
            }
            catch (Exception ex)
            {
                DebugLog.Write(service.Name.ToLowerInvariant() + "-login-error.txt", ex.ToString());
            }
            finally
            {
                service.LoginInProgress = false;
            }

            if (ok)
            {
                SetLoggedOut(service, false);
                service.RateLimitedUntil = null;
                await RefreshAsync(service);
            }
            else if (service.Status == "login_pending")
            {
                service.Status = "login_required";
                RaiseChanged();
                RaiseProblem(service.Name + T(" のログインが完了しませんでした。", " sign-in did not complete."));
            }
        }

        void StartCliLogin(ServiceState service)
        {
            string title = T("Headroom Taskbar: 認証後このウィンドウを閉じてOK", "Headroom Taskbar: close this window after sign-in");
            string banner = service == Claude
                ? T("[Headroom Taskbar] /login と入力して認証してください。完了したらこのウィンドウは閉じてOKです。",
                    "[Headroom Taskbar] Type /login below to sign in. You can close this window once login completes.")
                : T("[Headroom Taskbar] ブラウザで認証してください。完了したらこのウィンドウは閉じてOKです。",
                    "[Headroom Taskbar] A browser will open for sign-in. You can close this window once login completes.");
            try
            {
                CliLoginLauncher.Start(service.Name, title, banner);
                service.Status = "login_pending";
                RaiseChanged();
            }
            catch (Exception ex)
            {
                RaiseProblem(T("CLI を起動できませんでした: ", "Failed to launch CLI: ") + ex.Message);
            }
        }

        static bool IsCliAvailable(string exeName)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("where.exe", exeName)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    if (p.WaitForExit(2000)) return p.ExitCode == 0;
                    p.Kill();
                }
            }
            catch { }
            return false;
        }

        public async Task LogoutAsync(ServiceState service)
        {
            SetLoggedOut(service, true);
            MarkLoggedOut(service);
            RaiseChanged();
            if (UsesSite(service)) await siteClients[service].LogoutAsync();
        }

        static void MarkLoggedOut(ServiceState service)
        {
            service.ManuallyLoggedOut = true;
            service.Data = EmptyData(service, "login_required");
            service.Status = "login_required";
            service.LastRefresh = DateTime.MinValue;
            service.RateLimitedUntil = null;
        }

        void SetLoggedOut(ServiceState service, bool value)
        {
            service.ManuallyLoggedOut = value;
            settings.SetLoggedOut(service.Name, value);
            settings.Save();
        }

        static UsageData EmptyData(ServiceState service, string status)
        {
            return new UsageData { Name = service.Name, Source = service.Name + " API", UpdatedAt = DateTime.Now, Status = status };
        }

        async Task OnCredentialChangedAsync(ServiceState service)
        {
            // The browser login flow refreshes by itself once it finishes.
            if (service.LoginInProgress) return;
            SetLoggedOut(service, false);
            service.RateLimitedUntil = null;
            await RefreshAsync(service);
        }

        void Watch(string directory, string filter, string key, Func<Task> onChanged)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var watcher = new FileSystemWatcher(directory, filter)
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.FileName
                };
                FileSystemEventHandler handler = (s, e) => ui.Post(_ => OnFileChanged(key, onChanged), null);
                watcher.Changed += handler;
                watcher.Created += handler;
                watcher.Renamed += (s, e) => handler(s, e);
                watcher.EnableRaisingEvents = true;
                watchers.Add(watcher);
            }
            catch (Exception ex)
            {
                DebugLog.Write("watcher-" + key.ToLowerInvariant() + "-error.txt", ex.ToString());
            }
        }

        // One save raises several events, and the writer may still hold the file on the first one.
        async void OnFileChanged(string key, Func<Task> onChanged)
        {
            DateTime last;
            if (lastNotify.TryGetValue(key, out last) && (DateTime.Now - last).TotalSeconds < 1) return;
            lastNotify[key] = DateTime.Now;
            await Task.Delay(300);
            await onChanged();
        }

        void RaiseChanged()
        {
            var handler = Changed;
            if (handler != null) handler();
        }

        void RaiseProblem(string message)
        {
            var handler = Problem;
            if (handler != null) handler(message);
        }

        string T(string ja, string en)
        {
            return settings.EnglishMenu ? en : ja;
        }

        public void Dispose()
        {
            schedulerTimer.Dispose();
            foreach (var watcher in watchers) watcher.Dispose();
            watchers.Clear();
        }
    }
}
