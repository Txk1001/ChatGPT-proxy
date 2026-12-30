using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ChatGptProxy.App
{
    public enum ThemeMode
    {
        System = 0,
        Light = 1,
        Dark = 2
    }

    public sealed class ThemePalette
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int attr,
            ref int attrValue,
            int attrSize);

        private ThemePalette()
        {
        }

        public bool IsDark { get; private set; }
        public Color WindowBg { get; private set; }
        public Color HeaderBg { get; private set; }
        public Color CardBg { get; private set; }
        public Color CardAltBg { get; private set; }
        public Color InputBg { get; private set; }
        public Color Border { get; private set; }
        public Color BorderStrong { get; private set; }
        public Color TextPrimary { get; private set; }
        public Color TextSecondary { get; private set; }
        public Color TextMuted { get; private set; }
        public Color Accent { get; private set; }
        public Color AccentHover { get; private set; }
        public Color AccentSoft { get; private set; }
        public Color AccentText { get; private set; }
        public Color Success { get; private set; }
        public Color SuccessSoft { get; private set; }
        public Color Warning { get; private set; }
        public Color WarningSoft { get; private set; }
        public Color Danger { get; private set; }
        public Color DangerSoft { get; private set; }
        public Color Info { get; private set; }
        public Color InfoSoft { get; private set; }
        public Color TerminalBg { get; private set; }
        public Color TerminalFg { get; private set; }
        public Color SwitchOffBg { get; private set; }
        public Color SecondaryBtnBg { get; private set; }
        public Color SecondaryBtnHoverBg { get; private set; }

        public static ThemeMode ParseThemeMode(string themeValue)
        {
            if (string.IsNullOrWhiteSpace(themeValue))
            {
                return ThemeMode.System;
            }
            string lower = themeValue.Trim().ToLowerInvariant();
            if (lower == "dark") return ThemeMode.Dark;
            if (lower == "light") return ThemeMode.Light;
            return ThemeMode.System;
        }

        public static string ToConfigString(ThemeMode mode)
        {
            if (mode == ThemeMode.Dark) return "dark";
            if (mode == ThemeMode.Light) return "light";
            return "system";
        }

        public static bool IsSystemDarkTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val != null)
                        {
                            int intVal = Convert.ToInt32(val);
                            return intVal == 0;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        public static ThemePalette FromMode(ThemeMode mode)
        {
            bool dark = (mode == ThemeMode.Dark) || (mode == ThemeMode.System && IsSystemDarkTheme());
            return dark ? CreateDark() : CreateLight();
        }

        public static ThemePalette CreateLight()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = false;
            p.WindowBg = Color.FromArgb(243, 246, 250);
            p.HeaderBg = Color.FromArgb(255, 255, 255);
            p.CardBg = Color.FromArgb(255, 255, 255);
            p.CardAltBg = Color.FromArgb(248, 250, 252);
            p.InputBg = Color.FromArgb(255, 255, 255);
            p.Border = Color.FromArgb(226, 232, 240);
            p.BorderStrong = Color.FromArgb(203, 213, 225);
            p.TextPrimary = Color.FromArgb(15, 23, 42);
            p.TextSecondary = Color.FromArgb(71, 85, 105);
            p.TextMuted = Color.FromArgb(100, 116, 139);
            p.Accent = Color.FromArgb(16, 163, 127);
            p.AccentHover = Color.FromArgb(13, 138, 107);
            p.AccentSoft = Color.FromArgb(230, 247, 242);
            p.AccentText = Color.FromArgb(255, 255, 255);
            p.Success = Color.FromArgb(22, 163, 74);
            p.SuccessSoft = Color.FromArgb(220, 252, 231);
            p.Warning = Color.FromArgb(217, 119, 6);
            p.WarningSoft = Color.FromArgb(254, 243, 199);
            p.Danger = Color.FromArgb(220, 38, 38);
            p.DangerSoft = Color.FromArgb(254, 226, 226);
            p.Info = Color.FromArgb(2, 132, 199);
            p.InfoSoft = Color.FromArgb(224, 242, 254);
            p.TerminalBg = Color.FromArgb(15, 23, 42);
            p.TerminalFg = Color.FromArgb(226, 232, 240);
            p.SwitchOffBg = Color.FromArgb(203, 213, 225);
            p.SecondaryBtnBg = Color.FromArgb(248, 250, 252);
            p.SecondaryBtnHoverBg = Color.FromArgb(241, 245, 249);
            return p;
        }

        public static ThemePalette CreateDark()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = true;
            p.WindowBg = Color.FromArgb(11, 17, 32);
            p.HeaderBg = Color.FromArgb(15, 23, 42);
            p.CardBg = Color.FromArgb(17, 24, 39);
            p.CardAltBg = Color.FromArgb(30, 41, 59);
            p.InputBg = Color.FromArgb(15, 23, 42);
            p.Border = Color.FromArgb(31, 41, 55);
            p.BorderStrong = Color.FromArgb(51, 65, 85);
            p.TextPrimary = Color.FromArgb(248, 250, 252);
            p.TextSecondary = Color.FromArgb(148, 163, 184);
            p.TextMuted = Color.FromArgb(100, 116, 139);
            p.Accent = Color.FromArgb(16, 185, 129);
            p.AccentHover = Color.FromArgb(5, 150, 105);
            p.AccentSoft = Color.FromArgb(6, 78, 59);
            p.AccentText = Color.FromArgb(255, 255, 255);
            p.Success = Color.FromArgb(34, 197, 94);
            p.SuccessSoft = Color.FromArgb(20, 83, 45);
            p.Warning = Color.FromArgb(245, 158, 11);
            p.WarningSoft = Color.FromArgb(69, 26, 3);
            p.Danger = Color.FromArgb(239, 68, 68);
            p.DangerSoft = Color.FromArgb(69, 10, 10);
            p.Info = Color.FromArgb(56, 189, 248);
            p.InfoSoft = Color.FromArgb(12, 74, 110);
            p.TerminalBg = Color.FromArgb(3, 7, 18);
            p.TerminalFg = Color.FromArgb(226, 232, 240);
            p.SwitchOffBg = Color.FromArgb(51, 65, 85);
            p.SecondaryBtnBg = Color.FromArgb(30, 41, 59);
            p.SecondaryBtnHoverBg = Color.FromArgb(51, 65, 85);
            return p;
        }

        public static void ApplyWindowDarkTitleBar(IntPtr handle, bool isDark)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }
            try
            {
                int val = isDark ? 1 : 0;
                int hr = DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref val, sizeof(int));
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
