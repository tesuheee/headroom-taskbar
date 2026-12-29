using System.Drawing;
using Microsoft.Win32;

namespace Headroom
{
    // Colors that follow the light or dark mode of the Windows taskbar.
    sealed class Theme
    {
        public static readonly Theme Dark = new Theme
        {
            Background = Color.FromArgb(43, 43, 43),
            Hover = Color.FromArgb(61, 61, 61),
            Line = Color.FromArgb(66, 66, 66),
            Text = Color.FromArgb(242, 244, 248),
            SoftText = Color.FromArgb(200, 204, 214),
            FaintText = Color.FromArgb(142, 147, 160),
            Warning = Color.FromArgb(245, 190, 72),
            Critical = Color.FromArgb(255, 122, 112),
            Track = Color.FromArgb(46, 255, 255, 255),
            Divider = Color.FromArgb(56, 255, 255, 255)
        };

        public static readonly Theme Light = new Theme
        {
            IsLight = true,
            Background = Color.FromArgb(249, 249, 249),
            Hover = Color.FromArgb(235, 235, 235),
            Line = Color.FromArgb(224, 224, 224),
            Text = Color.FromArgb(26, 27, 31),
            SoftText = Color.FromArgb(72, 75, 84),
            FaintText = Color.FromArgb(118, 121, 130),
            Warning = Color.FromArgb(150, 92, 0),
            Critical = Color.FromArgb(196, 32, 32),
            Track = Color.FromArgb(38, 0, 0, 0),
            Divider = Color.FromArgb(48, 0, 0, 0)
        };

        public bool IsLight { get; private set; }
        public Color Background { get; private set; }
        public Color Hover { get; private set; }
        public Color Line { get; private set; }
        public Color Text { get; private set; }
        public Color SoftText { get; private set; }
        public Color FaintText { get; private set; }
        public Color Warning { get; private set; }
        public Color Critical { get; private set; }
        public Color Track { get; private set; }
        public Color Divider { get; private set; }

        public static Theme Current
        {
            get
            {
                object value = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
                return value is int && (int)value != 0 ? Light : Dark;
            }
        }

        public static Color BarColor(UsageLevel level, Color normal)
        {
            switch (level)
            {
                case UsageLevel.Warning: return Color.FromArgb(232, 169, 36);
                case UsageLevel.Critical: return Color.FromArgb(224, 73, 73);
                case UsageLevel.Inactive: return Color.FromArgb(110, 114, 126);
                default: return normal;
            }
        }

        public Color NumberColor(UsageLevel level)
        {
            return level == UsageLevel.Critical ? Critical : level == UsageLevel.Inactive ? FaintText : Text;
        }
    }
}
