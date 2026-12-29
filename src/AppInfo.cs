using System;
using System.Reflection;

namespace Headroom
{
    static class AppInfo
    {
        public static string DisplayVersion
        {
            get
            {
                string version = InformationalVersion();
                return version.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? version : "v" + version;
            }
        }

        static string InformationalVersion()
        {
            object[] attributes = typeof(AppInfo).Assembly.GetCustomAttributes(
                typeof(AssemblyInformationalVersionAttribute), false);
            if (attributes.Length == 0) return "";

            var info = attributes[0] as AssemblyInformationalVersionAttribute;
            return info == null ? "" : (info.InformationalVersion ?? "").Trim();
        }
    }
}
