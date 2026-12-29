using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Headroom
{
    // Draws the menus flat with rounded corners, in the colors of the taskbar. An item's Tag can hold a UsageLevel.
    sealed class MenuRenderer : ToolStripRenderer
    {
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2;
        // Moves icons and check marks toward the text, away from the rounded edge.
        const int IconOffset = 6;

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        public Theme Theme = Theme.Current;

        public void Attach(ToolStripDropDown menu)
        {
            menu.Renderer = this;
            menu.HandleCreated += (s, e) =>
            {
                int preference = DWMWCP_ROUND;
                DwmSetWindowAttribute(menu.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
            };
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Background)) e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(4, 0.5f, e.Item.Width - 8, e.Item.Height - 1);
            using (var path = Shapes.RoundedRect(bounds, 4))
            using (var brush = new SolidBrush(Theme.Hover)) e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Line))
                e.Graphics.DrawLine(pen, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var menuItem = e.Item as ToolStripMenuItem;
            Color color = Theme.Text;
            if (!e.Item.Enabled || (menuItem != null && e.Text == menuItem.ShortcutKeyDisplayString)) color = Theme.FaintText;
            else if (e.Item.Tag is UsageLevel)
            {
                var level = (UsageLevel)e.Item.Tag;
                color = level == UsageLevel.Warning ? Theme.Warning : Theme.NumberColor(level);
            }
            // Yu Gothic UI and Segoe UI glyphs sit slightly above the middle of their line.
            var bounds = new Rectangle(e.TextRectangle.X, 1, e.TextRectangle.Width, e.Item.Height);
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, color, e.TextFormat | TextFormatFlags.VerticalCenter);
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            r.Offset(IconOffset, 0);
            if (e.Image != null) e.Graphics.DrawImage(e.Image, r);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            RectangleF r = e.ImageRectangle;
            r.Offset(IconOffset, 0);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Theme.Text, Math.Max(1.4f, r.Width / 11f)))
                e.Graphics.DrawLines(pen, new[]
                {
                    new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.52f),
                    new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.72f),
                    new PointF(r.X + r.Width * 0.80f, r.Y + r.Height * 0.30f)
                });
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            var r = e.ArrowRectangle;
            float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, size = r.Height / 7f;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Theme.FaintText, 1.3f))
                e.Graphics.DrawLines(pen, new[] { new PointF(x - size / 2, y - size), new PointF(x + size / 2, y), new PointF(x - size / 2, y + size) });
        }
    }

    static class Shapes
    {
        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
