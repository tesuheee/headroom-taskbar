using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace Headroom
{
    // Position of the primary taskbar. Cheap enough to read from the UI thread.
    struct TaskbarFrame
    {
        public IntPtr Handle;
        public Rectangle Bounds;
        public IntPtr Tray;
        public int TrayLeft;
        public int Dpi;

        public bool SameAs(TaskbarFrame other)
        {
            return Handle == other.Handle && Bounds.X == other.Bounds.X && Bounds.Size == other.Bounds.Size
                && TrayLeft == other.TrayLeft && Dpi == other.Dpi;
        }
    }

    static class TaskbarProbe
    {
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr window);

        const string XamlHostClass = "Windows.UI.Composition.DesktopWindowContentBridge";

        public static bool TryGetFrame(out TaskbarFrame frame)
        {
            frame = new TaskbarFrame { Handle = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) };
            NativeRect bar, tray;
            if (frame.Handle == IntPtr.Zero || !GetWindowRect(frame.Handle, out bar)) return false;
            // Only the Windows 11 taskbar has this host, and only there is the unused area free of other windows.
            if (FindWindowEx(frame.Handle, IntPtr.Zero, XamlHostClass, null) == IntPtr.Zero) return false;
            IntPtr trayWindow = FindWindowEx(frame.Handle, IntPtr.Zero, "TrayNotifyWnd", null);
            if (trayWindow == IntPtr.Zero || !GetWindowRect(trayWindow, out tray)) return false;

            frame.Bounds = Rectangle.FromLTRB(bar.Left, bar.Top, bar.Right, bar.Bottom);
            frame.Tray = trayWindow;
            frame.TrayLeft = tray.Left;
            frame.Dpi = Math.Max(96, GetDpiForWindow(frame.Handle));
            return frame.Bounds.Width > frame.Bounds.Height;
        }

        // Reads every button on the taskbar through UI Automation. Call from a background thread.
        // Returns null when the taskbar does not report usable positions, for example while it is hidden.
        public static List<Span> ReadOccupied(TaskbarFrame frame)
        {
            IntPtr host = FindWindowEx(frame.Handle, IntPtr.Zero, XamlHostClass, null);
            if (host == IntPtr.Zero) return null;

            var request = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
            request.Add(AutomationElement.BoundingRectangleProperty);
            var root = AutomationElement.FromHandle(host);
            var spans = new List<Span>();
            using (request.Activate())
            {
                var buttons = root.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                foreach (AutomationElement button in buttons)
                {
                    var rect = button.Cached.BoundingRectangle;
                    if (rect.IsEmpty || rect.Width <= 0) continue;
                    spans.Add(new Span((int)Math.Floor(rect.Left), (int)Math.Ceiling(rect.Right)));
                }
            }
            if (spans.Count == 0) return null;
            spans.Add(new Span(frame.TrayLeft, frame.Bounds.Right));
            return spans;
        }
    }
}
