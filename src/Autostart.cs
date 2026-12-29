using System.Windows.Forms;
using Microsoft.Win32;

namespace Headroom
{
    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "HeadroomTaskbar";
        // Value name of version 1.0.0.
        const string LegacyValueName = "HeadroomTray";

        static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\""; }
        }

        public static void MigrateLegacyEntry()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key == null || key.GetValue(LegacyValueName) == null) return;
                key.SetValue(ValueName, Command);
                key.DeleteValue(LegacyValueName, false);
            }
        }

        public static bool Enabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && string.Equals(key.GetValue(ValueName) as string, Command, System.StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(ValueName, Command);
                    else key.DeleteValue(ValueName, false);
                }
            }
        }
    }
}
