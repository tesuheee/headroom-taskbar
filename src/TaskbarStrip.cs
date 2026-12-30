using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Headroom
{
    enum StripState { Pending, Shown, NoRoom }

    // Shows the usage cards inside the Windows 11 taskbar, in the free area between the app buttons
    // and the notification area. The window is a child of the taskbar, so it hides and moves with it.
    // Being a child also ties the UI thread's input to Explorer: nothing here may block that thread.
    sealed class TaskbarStrip : IDisposable
    {
        const int TickMilliseconds = 500;
        const int TicksPerProbe = 4;
        const int MarginUnits = 8;
        // Room for one more app button (44 units), so a new button never appears under the strip.
        const int ButtonReserveUnits = 52;
        // Extra room needed to return from the fallback icons, which take taskbar space themselves.
        const int ReturnMarginUnits = 96;

        readonly Timer timer = new Timer { Interval = TickMilliseconds };
        readonly Timer animationTimer = new Timer { Interval = 16 };
        readonly System.Diagnostics.Stopwatch elapsed = new System.Diagnostics.Stopwatch();
        ValueAnimation animation;
        Bitmap background;
        readonly ShellHookWindow shellHook;
        readonly MoveWatcher trayWatcher;
        StripWindow window;
        List<UsageCard> cards = new List<UsageCard>();
        bool english;
        bool enabled;
        bool probing;
        bool probeAgain;
        int ticks;
        TaskbarFrame frame;
        List<Span> occupied;
        string renderedKey;

        public StripState State { get; private set; }
        public event Action StateChanged;
        public event Action Pressed;
        public event Action<Point, StripTarget?> Clicked;
        List<StripTarget> targets = new List<StripTarget>();

        public TaskbarStrip()
        {
            animationTimer.Tick += (s, e) =>
            {
                try { DrawFrame(Math.Min(1f, elapsed.ElapsedMilliseconds / 550f)); }
                catch (System.ComponentModel.Win32Exception) { StopAnimation(); renderedKey = null; }
            };
            timer.Tick += (s, e) => Tick();
            shellHook = new ShellHookWindow(Probe);
            trayWatcher = new MoveWatcher(TrayMoved);
        }

        public void Update(List<UsageCard> newCards, bool useEnglish, bool show)
        {
            cards = newCards;
            english = useEnglish;
            if (enabled != show)
            {
                enabled = show;
                timer.Enabled = show;
                occupied = null;
                SetState(StripState.Pending);
                if (show) Probe();
                else CloseWindow();
            }
            Arrange();
        }

        public void AnimateValues(bool used)
        {
            StopAnimation();
            animation = new ValueAnimation(used);
            renderedKey = null;
        }

        // Reuse the measured layout and text while only the bars and numbers change.
        void DrawFrame(float progress)
        {
            if (background == null || window == null || !window.Alive) { StopAnimation(); return; }
            using (var bitmap = (Bitmap)background.Clone())
            {
                animation.Draw(bitmap, progress);
                window.SetImage(bitmap);
            }
            if (progress >= 1) StopAnimation();
        }

        void StopAnimation()
        {
            animationTimer.Stop();
            elapsed.Reset();
            if (background != null) background.Dispose();
            background = null;
            animation = null;
        }

        void Tick()
        {
            TaskbarFrame current;
            bool found = TaskbarProbe.TryGetFrame(out current);
            bool lost = window != null && !window.Alive;
            if (++ticks % TicksPerProbe == 0 || !found || lost || !current.SameAs(frame)) Probe();
        }

        // A new notification icon widens the notification area to the left. Make way at once; the probe follows.
        void TrayMoved()
        {
            TaskbarFrame current;
            if (!enabled || !TaskbarProbe.TryGetFrame(out current) || current.SameAs(frame)) return;
            if (occupied != null && current.TrayLeft < frame.TrayLeft)
            {
                occupied.Add(new Span(current.TrayLeft, frame.Bounds.Right));
                frame.TrayLeft = current.TrayLeft;
                Arrange();
            }
            Probe();
        }

        async void Probe()
        {
            if (!enabled) return;
            if (probing) { probeAgain = true; return; }
            probing = true;
            try
            {
                do
                {
                    probeAgain = false;
                    TaskbarFrame current;
                    if (!TaskbarProbe.TryGetFrame(out current))
                    {
                        CloseWindow();
                        occupied = null;
                        SetState(StripState.NoRoom);
                        break;
                    }
                    var spans = await Task.Run(() => TaskbarProbe.ReadOccupied(current));
                    if (!enabled) break;
                    if (spans == null) continue;
                    frame = current;
                    occupied = spans;
                    trayWatcher.Watch(current.Tray);
                    Arrange();
                } while (probeAgain);
            }
            catch (Exception ex) { DebugLog.Write("taskbar-error.txt", ex.ToString()); }
            finally { probing = false; }
        }

        void Arrange()
        {
            if (!enabled || occupied == null || cards.Count == 0) return;
            float scale = frame.Dpi / 96f;
            int rightMargin = (int)Math.Round(MarginUnits * scale);
            int leftMargin = (int)Math.Round((ButtonReserveUnits + (State == StripState.NoRoom ? ReturnMarginUnits : 0)) * scale);
            var bar = new Span(frame.Bounds.Left, frame.Bounds.Right);
            foreach (StripDensity density in Enum.GetValues(typeof(StripDensity)))
            {
                int width = TaskbarStripRenderer.MeasureWidth(cards, frame.Bounds.Height, scale, density, english);
                int left;
                if (!TaskbarSlots.TryFind(bar, occupied, width, leftMargin, rightMargin, out left)) continue;
                try
                {
                    Show(new Rectangle(left - frame.Bounds.Left, 0, width, frame.Bounds.Height), scale, density);
                    return;
                }
                catch (System.ComponentModel.Win32Exception ex)
                {
                    DebugLog.Write("taskbar-error.txt", ex.ToString());
                    break;
                }
            }
            CloseWindow();
            SetState(StripState.NoRoom);
        }

        void Show(Rectangle bounds, float scale, StripDensity density)
        {
            if (window != null && (!window.Alive || window.Taskbar != frame.Handle)) CloseWindow();
            if (window == null)
            {
                window = new StripWindow(frame.Handle, bounds);
                window.Pressed += () => { var handler = Pressed; if (handler != null) handler(); };
                window.Clicked += (point, left) =>
                {
                    var handler = Clicked;
                    if (handler == null) return;
                    int index = left ? targets.FindIndex(t => t.Bounds.Contains(point)) : -1;
                    handler(new Point(Cursor.Position.X, frame.Bounds.Top), index < 0 ? (StripTarget?)null : targets[index]);
                };
            }
            window.Place(bounds);

            Theme theme = Theme.Current;
            string key = string.Join("/", cards.Select(c => c.Key)) + "|" + bounds.Size + "|" + scale + "|" + density + "|" + english + "|" + theme.IsLight;
            if (key != renderedKey)
            {
                var nextTargets = new List<StripTarget>();
                if (background != null) StopAnimation();
                var bitmap = TaskbarStripRenderer.Render(cards, bounds.Height, scale, density, english, theme, nextTargets, animation);
                if (animation == null)
                {
                    using (bitmap) window.SetImage(bitmap);
                }
                else
                {
                    background = bitmap;
                    DrawFrame(0);
                    elapsed.Restart();
                    animationTimer.Start();
                }
                targets = nextTargets;
                renderedKey = key;
            }
            SetState(StripState.Shown);
        }

        void SetState(StripState state)
        {
            if (State == state) return;
            State = state;
            var handler = StateChanged;
            if (handler != null) handler();
        }

        void CloseWindow()
        {
            StopAnimation();
            renderedKey = null;
            if (window == null) return;
            window.Close();
            window = null;
        }

        public void Dispose()
        {
            enabled = false;
            timer.Dispose();
            shellHook.Dispose();
            trayWatcher.Dispose();
            CloseWindow();
            animationTimer.Dispose();
        }

        sealed class StripWindow : NativeWindow
        {
            const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPSIBLINGS = 0x04000000;
            const int WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOOLWINDOW = 0x80;
            const int WM_MOUSEACTIVATE = 0x21, WM_LBUTTONUP = 0x202, WM_RBUTTONUP = 0x205;
            const int MA_NOACTIVATE = 3;
            const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

            [StructLayout(LayoutKind.Sequential)] struct NativePoint { public int X, Y; }
            [StructLayout(LayoutKind.Sequential)] struct NativeSize { public int Width, Height; }
            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            struct BlendFunction { public byte Operation, Flags, SourceAlpha, AlphaFormat; }

            [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
            [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
            [DllImport("user32.dll", SetLastError = true)]
            static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, IntPtr position, ref NativeSize size,
                IntPtr source, ref NativePoint sourcePosition, uint colorKey, ref BlendFunction blend, uint flags);
            [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
            [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
            [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
            [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
            [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
            [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

            public readonly IntPtr Taskbar;
            public event Action Pressed;
            public event Action<Point, bool> Clicked;

            public StripWindow(IntPtr taskbar, Rectangle bounds)
            {
                Taskbar = taskbar;
                CreateHandle(new CreateParams
                {
                    Caption = "Headroom Taskbar",
                    Parent = taskbar,
                    Style = WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS,
                    ExStyle = WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW,
                    X = bounds.X,
                    Y = bounds.Y,
                    Width = bounds.Width,
                    Height = bounds.Height
                });
            }

            // Explorer destroys the window along with the taskbar when it restarts.
            public bool Alive
            {
                get { return Handle != IntPtr.Zero && IsWindow(Handle); }
            }

            public void Place(Rectangle bounds)
            {
                SetWindowPos(Handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }

            public void SetImage(Bitmap bitmap)
            {
                IntPtr screen = GetDC(IntPtr.Zero);
                IntPtr memory = CreateCompatibleDC(screen);
                IntPtr image = bitmap.GetHbitmap(Color.FromArgb(0));
                IntPtr previous = SelectObject(memory, image);
                try
                {
                    var size = new NativeSize { Width = bitmap.Width, Height = bitmap.Height };
                    var origin = new NativePoint();
                    var blend = new BlendFunction { SourceAlpha = 255, AlphaFormat = 1 };
                    if (!UpdateLayeredWindow(Handle, screen, IntPtr.Zero, ref size, memory, ref origin, 0, ref blend, 2))
                        throw new System.ComponentModel.Win32Exception();
                }
                finally
                {
                    SelectObject(memory, previous);
                    DeleteObject(image);
                    DeleteDC(memory);
                    ReleaseDC(IntPtr.Zero, screen);
                }
            }

            public void Close()
            {
                if (Alive) DestroyHandle();
                else ReleaseHandle();
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_MOUSEACTIVATE)
                {
                    var pressed = Pressed;
                    if (pressed != null) pressed();
                    m.Result = (IntPtr)MA_NOACTIVATE;
                    return;
                }
                if (m.Msg == WM_LBUTTONUP || m.Msg == WM_RBUTTONUP)
                {
                    var handler = Clicked;
                    if (handler != null) handler(new Point(unchecked((int)m.LParam.ToInt64())), m.Msg == WM_LBUTTONUP);
                    return;
                }
                base.WndProc(ref m);
            }
        }

        // Reports every move or resize of one window of another process.
        sealed class MoveWatcher : IDisposable
        {
            const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B, WINEVENT_OUTOFCONTEXT = 0;

            delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint thread, uint time);

            [DllImport("user32.dll")]
            static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);
            [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
            [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

            readonly WinEventProc callback;
            IntPtr hook, watched;

            public MoveWatcher(Action moved)
            {
                callback = (h, type, window, objectId, childId, thread, time) =>
                {
                    if (window == watched && objectId == 0) moved();
                };
            }

            public void Watch(IntPtr window)
            {
                if (window == watched) return;
                Dispose();
                uint process;
                uint thread = GetWindowThreadProcessId(window, out process);
                if (thread == 0) return;
                hook = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, callback, process, thread, WINEVENT_OUTOFCONTEXT);
                if (hook != IntPtr.Zero) watched = window;
            }

            public void Dispose()
            {
                if (hook != IntPtr.Zero) UnhookWinEvent(hook);
                hook = watched = IntPtr.Zero;
            }
        }

        // Reports opened and closed app windows, which add or remove taskbar buttons.
        sealed class ShellHookWindow : NativeWindow, IDisposable
        {
            const int HSHELL_WINDOWCREATED = 1, HSHELL_WINDOWDESTROYED = 2;

            [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr window);
            [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr window);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);

            readonly int shellMessage = RegisterWindowMessage("SHELLHOOK");
            readonly Action changed;
            // The taskbar lays out its buttons shortly after the notification.
            readonly Timer settle = new Timer { Interval = 120 };

            public ShellHookWindow(Action changed)
            {
                this.changed = changed;
                settle.Tick += (s, e) => { settle.Stop(); changed(); };
                CreateHandle(new CreateParams());
                RegisterShellHookWindow(Handle);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == shellMessage)
                {
                    int code = (int)(m.WParam.ToInt64() & 0x7FFF);
                    if (code == HSHELL_WINDOWCREATED || code == HSHELL_WINDOWDESTROYED)
                    {
                        changed();
                        settle.Stop();
                        settle.Start();
                    }
                }
                base.WndProc(ref m);
            }

            public void Dispose()
            {
                settle.Dispose();
                DeregisterShellHookWindow(Handle);
                DestroyHandle();
            }
        }
    }
}
