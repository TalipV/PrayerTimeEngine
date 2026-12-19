namespace PrayerTimeEngine;

internal static class AppApiKeys
{
    // free tier api keys
    // get your own!

    // The LocationIQ key now lives only in the app's backend (Server/Api) as a Cloudflare secret.

    /// <summary>
    /// Sent as X-App-Key to the app's backend (today the place look ups, later further functions);
    /// the same value is APP_KEY in Server/Api/wrangler.jsonc. No secret (the repository is
    /// public): it only keeps casual misuse away.
    /// </summary>
    internal const string Backend = "Sd-kyuTvn5WYfkOFFcFfwOhOTj3VWWvx";
    internal const string MetalPrice = "fcdc9197a43a72f497fe20e4131542c0";
}
