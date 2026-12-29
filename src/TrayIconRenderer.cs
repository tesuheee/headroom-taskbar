using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Headroom
{
    // Draws a notification icon: the 5-hour number above a weekly bar in the service color.
    static class TrayIconRenderer
    {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);

        // The returned icon owns its handle and can be disposed normally.
        public static Icon Render(IconView view, Color accent, int size, Theme theme)
        {
            using (var bitmap = RenderBitmap(view, accent, size, theme))
            {
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (var borrowed = Icon.FromHandle(handle))
                        return (Icon)borrowed.Clone();
                }
                finally { DestroyIcon(handle); }
            }
        }

        public static Bitmap RenderBitmap(IconView view, Color accent, int size, Theme theme)
        {
            var bitmap = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float barHeight = view.BarPercent.HasValue ? Math.Max(2f, (float)Math.Round(size * 0.14f)) : 0;
                float textBottom = size - (barHeight > 0 ? barHeight + Math.Max(1.5f, size * 0.1f) : size * 0.12f);
                DrawText(g, view.Text, theme.NumberColor(view.TextLevel), RectangleF.FromLTRB(0, size * 0.06f, size, textBottom));

                if (view.BarPercent.HasValue)
                {
                    g.SmoothingMode = SmoothingMode.None;
                    var track = new RectangleF(0, size - barHeight, size, barHeight);
                    using (var brush = new SolidBrush(theme.Track)) g.FillRectangle(brush, track);
                    float width = track.Width * view.BarPercent.Value / 100f;
                    if (width > 0)
                        using (var brush = new SolidBrush(Theme.BarColor(view.BarLevel, accent)))
                            g.FillRectangle(brush, track.X, track.Y, Math.Max(1f, width), track.Height);
                }
            }
            return bitmap;
        }

        static void DrawText(Graphics g, string text, Color color, RectangleF box)
        {
            using (var path = new GraphicsPath())
            using (var family = new FontFamily("Segoe UI"))
            using (var brush = new SolidBrush(color))
            {
                path.AddString(text, family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF bounds = path.GetBounds();
                // Digits share one height; marks such as "!" and "–" keep their proportion to it.
                const float digitHeight = 71f;
                float scaleY = box.Height / digitHeight;
                float scaleX = Math.Min(scaleY, box.Width / bounds.Width);
                using (var matrix = new Matrix())
                {
                    matrix.Translate(box.X + box.Width / 2, box.Y + box.Height / 2);
                    matrix.Scale(scaleX, scaleY);
                    matrix.Translate(-(bounds.X + bounds.Width / 2), -(bounds.Y + bounds.Height / 2));
                    path.Transform(matrix);
                }
                g.FillPath(brush, path);
            }
        }
    }
}
