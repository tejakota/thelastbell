namespace LastBell;

/// <summary>
/// Where the game's read/write files live: the assets folder, the settings file and the save file.
/// Desktop: beside the executable. Android: the app's private files directory, where
/// MainActivity unpacks the APK assets on first launch (== raylib's internalDataPath).
/// </summary>
public static class GamePaths
{
#if LASTBELL_ANDROID
    public static string Root =
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.Personal) ?? "/data/local/tmp";
#else
    public static readonly string Root = System.AppContext.BaseDirectory;
#endif
}
