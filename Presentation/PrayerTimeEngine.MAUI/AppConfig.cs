namespace PrayerTimeEngine;

public class AppConfig
{
    public static readonly string DATABASE_PATH = Path.Combine(FileSystem.AppDataDirectory, "PrayerTimeEngineDB_ET.db");

    /// <summary>
    /// The app's backend (Cloudflare Worker, see Server/Api/README.md): today the place look ups,
    /// later further functions under the same address.
    /// </summary>
    public const string BACKEND_BASE_URL = "https://prayertimeengine-api.ibnabdullah.workers.dev/";
}
