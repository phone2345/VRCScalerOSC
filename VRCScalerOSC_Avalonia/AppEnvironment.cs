using VRCScalerOSC.Localization;

namespace VRCScalerOSC_Avalonia
{
    /// <summary>Linux-specific lookups: setting file location and desktop language.</summary>
    public static class AppEnvironment
    {
        public const string SettingFileName = "VRCScalerOSC.Setting.txt";

        /// <summary>$XDG_CONFIG_HOME/VRCScalerOSC, normally ~/.config/VRCScalerOSC</summary>
        public static string ConfigDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "VRCScalerOSC");

        /// <summary>
        /// Working directory first (same as the other versions), then next to the executable, then the
        /// config directory. An app started from the desktop menu has $HOME as its working directory.
        /// </summary>
        public static string FindSettingFile()
        {
            string[] candidates =
            [
                Path.GetFullPath(SettingFileName),
                Path.Combine(AppContext.BaseDirectory, SettingFileName),
                Path.Combine(ConfigDirectory, SettingFileName),
            ];
            return candidates.FirstOrDefault(File.Exists) ?? candidates[^1];
        }

        /// <summary>
        /// Reads the POSIX locale variables. CultureInfo is not usable here because the app is built with
        /// InvariantGlobalization so that it does not depend on the distribution's libicu.
        /// </summary>
        public static Localization.LocalizationId DetectLanguage()
        {
            string locale = new[] { "LC_ALL", "LC_MESSAGES", "LANG" }
                .Select(Environment.GetEnvironmentVariable)
                .FirstOrDefault(value => !string.IsNullOrEmpty(value)) ?? "";
            string language = Environment.GetEnvironmentVariable("LANGUAGE")?.Split(':')[0] ?? "";
            // As in gettext, LANGUAGE has priority unless the locale is C/POSIX.
            if (language != "" && locale is not ("" or "C" or "POSIX"))
            {
                locale = language;
            }
            return ParseLocale(locale);
        }

        public static Localization.LocalizationId ParseLocale(string locale)
        {
            string name = locale.Split('.', '@')[0].Replace('-', '_').ToLowerInvariant();
            return name.Split('_')[0] switch
            {
                "ja" => Localization.LocalizationId.jaJP,
                "ko" => Localization.LocalizationId.koKR,
                "zh" when name.Contains("tw") || name.Contains("hk") || name.Contains("mo") || name.Contains("hant")
                    => Localization.LocalizationId.zhTW,
                "zh" => Localization.LocalizationId.zhCN,
                _ => Localization.LocalizationId.enUS,
            };
        }

        public static Localization CreateLocalization(Localization.LocalizationId id) => id switch
        {
            Localization.LocalizationId.jaJP => new Localization_jaJP(),
            Localization.LocalizationId.koKR => new Localization_koKR(),
            Localization.LocalizationId.zhTW => new Localization_zhTW(),
            Localization.LocalizationId.zhCN => new Localization_zhCN(),
            _ => new Localization_enUS(),
        };
    }
}
