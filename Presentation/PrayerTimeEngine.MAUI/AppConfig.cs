namespace PrayerTimeEngine;

public class AppConfig
{
    public static readonly string DATABASE_PATH = Path.Combine(FileSystem.AppDataDirectory, "PrayerTimeEngineDB_ET.db");

    /// <summary>
    /// The app's own API (Presentation/PrayerTimeEngine.Api): the only source of places and prayer
    /// times. Its access token is entered in the app and is not part of the code.
    /// </summary>
    public const string BACKEND_BASE_URL = "https://api.shafii-madhhab.de/";
}
