using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;

namespace Headroom
{
    // Amount of detail in the strip, from the preferred form to the narrowest one.
    enum StripDensity { Full, ShortBars, NoResetText }

    // Moves the bars and their numbers together to the current values, up from 0 or down from 99.
    sealed class ValueAnimation
    {
        readonly bool used;
        readonly List<Action<Graphics, float>> parts = new List<Action<Graphics, float>>();

        public ValueAnimation(bool used)
        {
            this.used = used;
        }

        public float Value(int percent, float progress)
        {
            // Starting below 100 avoids a flash of the third digit. A full quota stays at 100.
            float start = used ? 0 : Math.Max(99, percent);
            return percent + (start - percent) * (1 - progress) * (1 - progress);
        }

        public void Add(Action<Graphics, float> draw) { parts.Add(draw); }

        public void Draw(Bitmap bitmap, float progress)
        {
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                foreach (var part in parts) part(g, progress);
            }
        }
    }

    struct StripTarget
    {
        public RectangleF Bounds;
        public string Service;
        public string ResetLabel;

        public void Toggle(AppSettings settings)
        {
            if (ResetLabel == null)
            {
                bool used = !settings.ShowsUsed(Service);
                settings.ClaudeShowUsed = settings.CodexShowUsed = settings.MuseShowUsed = settings.GeminiShowUsed = used;
                return;
            }

            string mode = ResetLabel == "5h" ? settings.FiveHourResetMode : settings.WeeklyResetMode;
            settings.FiveHourResetMode = settings.WeeklyResetMode = mode == "relative" ? "time" : "relative";
        }
    }

    // Draws one group per service straight onto the taskbar: its logo, then number, bar and reset time per window.
    // A faint vertical line separates the groups.
    // The number column always has room for three digits.
    // The other text columns are as wide as the text they show, so the gaps look equal in every language.
    static class TaskbarStripRenderer
    {
        const float GroupGap = 24, DividerHeight = 24, EdgePadding = 6, RowMargin = 4, LogoSize = 20, LogoGap = 10, LabelGap = 4, Gap = 8, AmountGap = 2;
        const string WidestNumber = "100%";
        const float LabelSize = 11, NumberSize = 14.5f, ResetSize = 12, BarHeight = 7;

        sealed class Style : IDisposable
        {
            public readonly float Scale, BarWidth;
            public readonly Font Label, Number, Reset;
            public readonly bool ShowReset;

            public Style(float height, float scale, StripDensity density, bool english)
            {
                // Text shrinks with the row on taskbars that are lower than the standard 48 units.
                float rowFit = Math.Min(1f, (height / scale - RowMargin * 2) / 40f);
                Scale = scale;
                Label = new Font("Segoe UI", LabelSize * scale * rowFit, FontStyle.Regular, GraphicsUnit.Pixel);
                Number = NumberFont(NumberSize * scale * rowFit);
                Reset = new Font(english ? "Segoe UI" : "Yu Gothic UI", ResetSize * scale * rowFit, FontStyle.Regular, GraphicsUnit.Pixel);
                BarWidth = (density == StripDensity.Full ? 56 : 34) * scale;
                ShowReset = density != StripDensity.NoResetText;
            }

            public void Dispose()
            {
                Label.Dispose();
                Number.Dispose();
                Reset.Dispose();
            }
        }

        struct Columns
        {
            public float Label, Number, Reset, Width;
            // Offsets of the unit columns within the reset column.
            public float MajorUnit, MinorUnit;

            public Columns(Graphics g, Style style, UsageCard card)
            {
                Label = Number = Reset = MajorUnit = MinorUnit = 0;
                Width = (LogoSize + LogoGap) * style.Scale;
                if (card.Rows.Length == 0)
                {
                    Width += MeasureText(g, card.Message, style.Reset);
                    return;
                }
                Label = card.Rows.Max(r => MeasureText(g, r.Label, style.Label));
                Number = MeasureText(g, WidestNumber, style.Number);
                if (style.ShowReset) MeasureReset(g, style, card);
                Width += Label + Number + style.BarWidth + (LabelGap + Gap) * style.Scale;
                if (Reset > 0) Width += Gap * style.Scale + Reset;
            }

            void MeasureReset(Graphics g, Style style, UsageCard card)
            {
                float text = 0, single = 0, major = 0;
                foreach (var row in card.Rows)
                {
                    if (row.Amounts == null) text = Math.Max(text, MeasureText(g, row.Reset, style.Reset));
                    else if (row.Amounts.Length == 1) single = Math.Max(single, NumberWidth(g, row.Amounts[0].Number, style.Reset));
                    else major = Math.Max(major, NumberWidth(g, row.Amounts[0].Number, style.Reset));
                }
                float unit = single + major > 0 ? UnitWidth(g, style.Reset) : 0;
                float beforeMinor = unit + AmountGap * style.Scale + 2 * DigitWidth(g, style.Reset);
                if (major > 0) single = Math.Max(single, major + beforeMinor);
                Reset = Math.Max(text, single + unit);
                MinorUnit = Reset - unit;
                MajorUnit = MinorUnit - beforeMinor;
            }
        }

        public static int MeasureWidth(IList<UsageCard> cards, int height, float scale, StripDensity density, bool english)
        {
            using (var bitmap = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bitmap))
            using (var style = new Style(height, scale, density, english))
                return (int)Math.Ceiling(cards.Sum(c => new Columns(g, style, c).Width)
                    + ((cards.Count - 1) * GroupGap + EdgePadding * 2) * scale);
        }

        public static Bitmap Render(IList<UsageCard> cards, int height, float scale, StripDensity density, bool english, Theme theme, List<StripTarget> targets, ValueAnimation animation = null)
        {
            var bitmap = new Bitmap(MeasureWidth(cards, height, scale, density, english), height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            using (var style = new Style(height, scale, density, english))
            {
                // Fully transparent pixels of a layered window let clicks through to the taskbar.
                g.Clear(Color.FromArgb(1, 0, 0, 0));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float x = EdgePadding * scale;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (i > 0) DrawDivider(g, x - GroupGap * scale / 2, height, scale, theme);
                    var columns = new Columns(g, style, cards[i]);
                    DrawCard(g, style, columns, cards[i], new RectangleF(x, RowMargin * scale, columns.Width, height - RowMargin * 2 * scale), theme, targets, animation);
                    x += columns.Width + GroupGap * scale;
                }
            }
            return bitmap;
        }

        static void DrawDivider(Graphics g, float x, int height, float scale, Theme theme)
        {
            int width = Math.Max(1, (int)Math.Round(scale));
            int lineHeight = (int)Math.Round(Math.Min(DividerHeight * scale, height - RowMargin * 2 * scale));
            using (var brush = new SolidBrush(theme.Divider))
                g.FillRectangle(brush, new Rectangle((int)Math.Round(x - width / 2f), (height - lineHeight) / 2, width, lineHeight));
        }

        static void DrawCard(Graphics g, Style style, Columns columns, UsageCard card, RectangleF r, Theme theme, List<StripTarget> targets, ValueAnimation animation)
        {
            float s = style.Scale;
            float logo = LogoSize * s;
            ServiceLogo.Draw(g, card.Name, new RectangleF(r.X, r.Y + (r.Height - logo) / 2, logo, logo), theme);
            float x = r.X + logo + LogoGap * s;

            if (card.Rows.Length == 0)
            {
                DrawText(g, card.Message, style.Reset, theme.Text, x, r.Y, r.Height);
                return;
            }

            float inset = 2 * s;
            float rowHeight = (r.Height - inset * 2) / 2;
            float y = r.Y + (r.Height - rowHeight * card.Rows.Length) / 2;
            foreach (var row in card.Rows)
            {
                float start = x + columns.Label + LabelGap * s / 2;
                float end = start + columns.Number + style.BarWidth + (LabelGap / 2 + Gap * 1.5f) * s;
                targets.Add(new StripTarget {
                    Bounds = new RectangleF(start, y, end - start, rowHeight), Service = card.Name
                });
                if (columns.Reset > 0 && row.HasResetTime)
                    targets.Add(new StripTarget {
                        Bounds = new RectangleF(end, y, r.Right - end, rowHeight), ResetLabel = row.Label
                    });
                DrawRow(g, style, columns, card, row, x, y, rowHeight, theme, animation);
                y += rowHeight;
            }
        }

        static void DrawRow(Graphics g, Style style, Columns columns, UsageCard card, UsageRow row, float x, float y, float height, Theme theme, ValueAnimation animation)
        {
            float s = style.Scale;
            Color soft = row.Level == UsageLevel.Inactive ? theme.FaintText : theme.SoftText;

            float labelInset = (float)Math.Floor((columns.Label - MeasureText(g, row.Label, style.Label)) / 2);
            DrawText(g, row.Label, style.Label, soft, x + labelInset, y, height);
            x += columns.Label + LabelGap * s;

            float right = x + columns.Number, numberSize = style.Number.Size;
            Color numberColor = theme.NumberColor(row.Level);
            if (animation == null) DrawNumber(g, style.Number, row.Percent, numberColor, right, y, height);
            else animation.Add((canvas, progress) =>
            {
                using (var font = NumberFont(numberSize))
                    DrawNumber(canvas, font, (int)Math.Round(animation.Value(row.Percent, progress)), numberColor, right, y, height);
            });
            x += columns.Number + Gap * s;

            float barHeight = (float)Math.Round(BarHeight * s);
            // Digits sit slightly below the middle of the row.
            float barTop = (float)Math.Round(y + (height - barHeight) / 2 + s, MidpointRounding.AwayFromZero);
            var rect = new RectangleF((float)Math.Round(x), barTop, (float)Math.Round(style.BarWidth), barHeight);
            Color color = Theme.BarColor(row.Level, card.Accent);
            if (animation == null) DrawBar(g, rect, row.Percent, color, theme);
            else animation.Add((canvas, progress) => DrawBar(canvas, rect, animation.Value(row.Percent, progress), color, theme));
            x += style.BarWidth + Gap * s;

            if (columns.Reset > 0) DrawReset(g, style, columns, row, soft, x, y, height);
        }

        // Lines up the units of both rows, with the numbers right-aligned in front of them.
        static void DrawReset(Graphics g, Style style, Columns columns, UsageRow row, Color color, float x, float y, float height)
        {
            if (row.Amounts == null)
            {
                DrawText(g, row.Reset, style.Reset, color, x + columns.Reset - MeasureText(g, row.Reset, style.Reset), y, height);
                return;
            }
            var minor = row.Amounts[row.Amounts.Length - 1];
            DrawDigits(g, style.Reset, minor.Number, color, x + columns.MinorUnit, y, height);
            DrawUnit(g, style.Reset, minor.Unit, color, x + columns.MinorUnit, y, height);
            if (row.Amounts.Length == 1) return;
            DrawDigits(g, style.Reset, row.Amounts[0].Number, color, x + columns.MajorUnit, y, height);
            DrawUnit(g, style.Reset, row.Amounts[0].Unit, color, x + columns.MajorUnit, y, height);
        }

        // Every unit is as wide as "h", so that rows with different units end at the same place.
        static void DrawUnit(Graphics g, Font font, string unit, Color color, float x, float y, float height)
        {
            float fit = Math.Min(1f, UnitWidth(g, font) / Math.Max(1, MeasureText(g, unit, font)));
            var state = g.Save();
            g.TranslateTransform(x, 0);
            g.ScaleTransform(fit, 1);
            DrawText(g, unit, font, color, 0, y, height);
            g.Restore(state);
        }

        static float UnitWidth(Graphics g, Font font)
        {
            return Math.Max(MeasureText(g, "h", font), MeasureText(g, "d", font));
        }

        static Font NumberFont(float size)
        {
            return new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        static void DrawNumber(Graphics g, Font font, int percent, Color color, float right, float y, float height)
        {
            float sign = right - MeasureText(g, "%", font);
            DrawText(g, "%", font, color, sign, y, height);
            DrawDigits(g, font, percent.ToString(), color, sign, y, height);
        }

        // Right-aligned with a fixed place for each digit, so digits line up between rows and stay put when the value changes.
        static void DrawDigits(Graphics g, Font font, string number, Color color, float right, float y, float height)
        {
            float x = right - NumberWidth(g, number, font);
            if (!number.All(char.IsDigit))
            {
                DrawText(g, number, font, color, x, y, height);
                return;
            }
            float digit = DigitWidth(g, font);
            foreach (char c in number)
            {
                DrawText(g, c.ToString(), font, color, x, y, height);
                x += digit;
            }
        }

        static float NumberWidth(Graphics g, string number, Font font)
        {
            return number.All(char.IsDigit) ? number.Length * DigitWidth(g, font) : MeasureText(g, number, font);
        }

        // Whole pixels keep the gaps between glyphs even.
        static float DigitWidth(Graphics g, Font font)
        {
            return (float)Math.Round(MeasureText(g, "0000000000", font) / 10);
        }

        static void DrawBar(Graphics g, RectangleF r, float percent, Color color, Theme theme)
        {
            // Puts the edges on pixel boundaries.
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var track = Shapes.RoundedRect(r, r.Height / 2))
            using (var trackBrush = new SolidBrush(theme.Track))
                g.FillPath(trackBrush, track);
            if (percent > 0) DrawFill(g, r, percent, color);
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }

        static void DrawFill(Graphics g, RectangleF r, float percent, Color color)
        {
            using (var path = FillShape(r, FillLength(r, percent)))
            using (var brush = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2),
                Color.FromArgb(Math.Min(255, color.R + 40), Math.Min(255, color.G + 40), Math.Min(255, color.B + 40)), color, 90f))
                g.FillPath(brush, path);
        }

        // Proportional, with a little extra from 1% on so that the last percent is still visible. Reaches 0 without a jump.
        public static float FillLength(RectangleF r, float percent)
        {
            float share = Math.Max(0, Math.Min(100, percent)) / 100;
            float extra = r.Height * .2f * Math.Min(1, share * 100) * (1 - share);
            return r.Width * share + extra;
        }

        // The part of the track covered by a bar of the same shape that slides out to the left.
        static GraphicsPath FillShape(RectangleF r, float length)
        {
            if (length >= r.Height) return Shapes.RoundedRect(new RectangleF(r.X, r.Y, length, r.Height), r.Height / 2);

            // Shorter than its two round ends: the overlap of the track's left end and the bar's right end.
            float angle = (float)(Math.Acos(1 - length / r.Height) * 180 / Math.PI);
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, r.Height, r.Height, 180 - angle, angle * 2);
            path.AddArc(r.X + length - r.Height, r.Y, r.Height, r.Height, -angle, angle * 2);
            path.CloseFigure();
            return path;
        }

        static void DrawText(Graphics g, string text, Font font, Color color, float x, float y, float height)
        {
            if (string.IsNullOrEmpty(text)) return;
            using (var format = Format())
            using (var brush = new SolidBrush(color))
                g.DrawString(text, font, brush, new RectangleF(x, y, 10000, height), format);
        }

        static float MeasureText(Graphics g, string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            using (var format = Format())
                return (float)Math.Ceiling(g.MeasureString(text, font, int.MaxValue, format).Width);
        }

        static StringFormat Format()
        {
            return new StringFormat(StringFormat.GenericTypographic)
            {
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };
        }
    }
}
