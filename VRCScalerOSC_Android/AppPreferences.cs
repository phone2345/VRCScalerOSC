using Android.Content;

namespace VRCScalerOSC_Android
{
    /// <summary>The choices of the window. They are remembered until they are changed.</summary>
    public static class AppPreferences
    {
        private const string FileName = "window";
        private const string AutoCloseKey = "AutoClose";
        private const string SoundKey = "Sound";

        /// <summary>Close together with VRChat.</summary>
        public static bool GetAutoClose(Context context) => Get(context, AutoCloseKey);
        public static void SetAutoClose(Context context, bool value) => Set(context, AutoCloseKey, value);

        /// <summary>Play a sound when VRChat is connected and when the app closes with it.</summary>
        public static bool GetSound(Context context) => Get(context, SoundKey);
        public static void SetSound(Context context, bool value) => Set(context, SoundKey, value);

        private static bool Get(Context context, string key) =>
            context.GetSharedPreferences(FileName, FileCreationMode.Private)?.GetBoolean(key, true) ?? true;

        private static void Set(Context context, string key, bool value) =>
            context.GetSharedPreferences(FileName, FileCreationMode.Private)?.Edit()?.PutBoolean(key, value)?.Apply();
    }
}
