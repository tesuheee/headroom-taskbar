using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Headroom
{
    // Reads the Muse usage from muse.ai in a browser profile that belongs to this app.
    // The user signs in on the site itself; the app never sees the password or the session cookies.
    static class MuseUsageClient
    {
        static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);
        static readonly TimeSpan[] RetryDelays = { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5) };
        static readonly TimeSpan LoginPollInterval = TimeSpan.FromSeconds(3);

        public static async Task<UsageFetchResult> FetchAsync()
        {
            using (var host = new Form { ShowInTaskbar = false })
            using (var browser = await MuseBrowser.OpenAsync(host.Handle, false))
            {
                for (int attempt = 0; ; attempt++)
                {
                    string json = await QueryAsync(browser);
                    if (attempt == RetryDelays.Length || !IsTemporaryError(json)) return ToResult(json);
                    await Task.Delay(RetryDelays[attempt]);
                }
            }
        }

        static async Task<string> QueryAsync(MuseBrowser browser)
        {
            try
            {
                await WithTimeout(browser.NavigateAsync());
                return await WithTimeout(browser.QueryUsageAsync());
            }
            catch (InvalidOperationException ex)
            {
                return Json.Serialize(new Dictionary<string, object> { { "state", "error" }, { "detail", ex.Message } });
            }
        }

        // muse.ai answers with 5xx now and then; a missing status means that the request itself failed.
        static bool IsTemporaryError(string json)
        {
            if (State(json) != "error") return false;
            long? status = Json.Long(Json.ParseObject(json), "status");
            return !status.HasValue || status.Value >= 500;
        }

        // Shows the sign-in window. True once muse.ai answers for a signed-in user; false when the user closes the window.
        public static async Task<bool> LoginAsync(string title)
        {
            using (var form = new Form())
            {
                float scale = form.DeviceDpi / 96f;
                form.Text = title;
                form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                form.StartPosition = FormStartPosition.CenterScreen;
                form.ClientSize = new Size((int)(960 * scale), (int)(760 * scale));
                bool closed = false;
                form.FormClosed += (s, e) => closed = true;
                form.Show();
                form.Activate();
                using (var browser = await MuseBrowser.OpenAsync(form.Handle, true))
                {
                    browser.Resize(form.ClientSize);
                    form.ClientSizeChanged += (s, e) => { if (!closed) browser.Resize(form.ClientSize); };
                    browser.Start();
                    while (!closed)
                    {
                        await Task.Delay(LoginPollInterval);
                        if (closed || !browser.IsOnMuse) continue;
                        // A navigation can drop the script before it answers.
                        Task<string> query = browser.QueryUsageAsync();
                        if (await Task.WhenAny(query, Task.Delay(TimeSpan.FromSeconds(30))) != query) continue;
                        if (State(query.Result) == "ok" || State(query.Result) == "changed") return true;
                    }
                }
            }
            return false;
        }

        public static async Task LogoutAsync()
        {
            if (!Directory.Exists(MuseBrowser.ProfilePath)) return;
            using (var host = new Form { ShowInTaskbar = false })
            using (var browser = await MuseBrowser.OpenAsync(host.Handle, false))
                await browser.ClearAsync();
        }

        static string State(string json)
        {
            var root = Json.ParseObject(json);
            return root == null ? null : Json.String(root, "state");
        }

        static UsageFetchResult ToResult(string json)
        {
            string state = State(json);
            if (state == "signed_out") return UsageFetchResult.LoginRequired("Muse", "muse.ai");
            if (state == "error" && Json.Long(Json.ParseObject(json), "status") == 429)
                return new UsageFetchResult { RateLimitedUntil = DateTime.Now.AddMinutes(RefreshPolicy.DefaultRateLimitBackoffMinutes) };
            UsageData data = UsageParsers.ParseMuse(json);
            return data.HasAnyValue() ? new UsageFetchResult { Data = data } : UsageFetchResult.FetchError("muse-usage.txt", json);
        }

        static async Task WithTimeout(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(Timeout)) != task) throw new TimeoutException("muse.ai did not answer");
            await task;
        }

        static async Task<string> WithTimeout(Task<string> task)
        {
            await WithTimeout((Task)task);
            return task.Result;
        }
    }

    sealed class MuseBrowser : IDisposable
    {
        const string HomeUrl = "https://muse.ai/";
        static Task<CoreWebView2Environment> environment;

        readonly CoreWebView2Controller controller;

        public static string ProfilePath
        {
            get { return Path.Combine(AppSettings.SettingsDirectory, "muse-browser"); }
        }

        MuseBrowser(CoreWebView2Controller controller)
        {
            this.controller = controller;
        }

        public static async Task<MuseBrowser> OpenAsync(IntPtr parent, bool visible)
        {
            if (environment == null || environment.IsFaulted)
            {
                WebViewLibrary.PrepareLoader();
                environment = CoreWebView2Environment.CreateAsync(null, ProfilePath);
            }
            var controller = await (await environment).CreateCoreWebView2ControllerAsync(parent);
            controller.IsVisible = visible;
            controller.CoreWebView2.Settings.AreDevToolsEnabled = false;
            controller.CoreWebView2.IsMuted = true;
            return new MuseBrowser(controller);
        }

        public bool IsOnMuse
        {
            get { return IsMuse(controller.CoreWebView2.Source); }
        }

        static bool IsMuse(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.Host == "muse.ai";
        }

        public void Resize(Size size)
        {
            controller.Bounds = new Rectangle(Point.Empty, size);
        }

        public void Start()
        {
            controller.CoreWebView2.Navigate(HomeUrl);
        }

        public async Task NavigateAsync()
        {
            var done = new TaskCompletionSource<bool>();
            EventHandler<CoreWebView2NavigationCompletedEventArgs> handler = (s, e) =>
            {
                if (e.IsSuccess) done.TrySetResult(true);
                else done.TrySetException(new InvalidOperationException("muse.ai: " + e.WebErrorStatus + " " + e.HttpStatusCode));
            };
            controller.CoreWebView2.NavigationCompleted += handler;
            try
            {
                Start();
                await done.Task;
            }
            finally { controller.CoreWebView2.NavigationCompleted -= handler; }
        }

        public async Task<string> QueryUsageAsync()
        {
            if (!IsOnMuse) return "{\"state\":\"signed_out\"}";
            var done = new TaskCompletionSource<string>();
            EventHandler<CoreWebView2WebMessageReceivedEventArgs> handler = (s, e) =>
            {
                if (IsMuse(e.Source)) done.TrySetResult(e.TryGetWebMessageAsString());
            };
            controller.CoreWebView2.WebMessageReceived += handler;
            try
            {
                await controller.CoreWebView2.ExecuteScriptAsync(WebViewLibrary.ReadText("muse-usage.js"));
                return await done.Task;
            }
            finally { controller.CoreWebView2.WebMessageReceived -= handler; }
        }

        public Task ClearAsync()
        {
            return controller.CoreWebView2.Profile.ClearBrowsingDataAsync();
        }

        public void Dispose()
        {
            controller.Close();
        }
    }

    // The WebView2 SDK files travel inside the exe.
    static class WebViewLibrary
    {
        const string ManagedName = "Microsoft.Web.WebView2.Core";
        const string LoaderFile = "WebView2Loader.dll";

        // Call before any method that uses WebView2 types runs.
        public static void RegisterResolver()
        {
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
                new AssemblyName(e.Name).Name == ManagedName ? Assembly.Load(ReadBytes(ManagedName + ".dll")) : null;
        }

        public static void PrepareLoader()
        {
            string version = typeof(CoreWebView2Environment).Assembly.GetName().Version.ToString();
            string directory = Path.Combine(AppSettings.SettingsDirectory, "webview2-" + version);
            string path = Path.Combine(directory, LoaderFile);
            byte[] content = ReadBytes(LoaderFile);
            if (!File.Exists(path) || new FileInfo(path).Length != content.Length)
            {
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(path, content);
            }
            CoreWebView2Environment.SetLoaderDllFolderPath(directory);
        }

        public static string ReadText(string name)
        {
            return System.Text.Encoding.UTF8.GetString(ReadBytes(name)).TrimStart('\uFEFF');
        }

        static byte[] ReadBytes(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }
    }
}
