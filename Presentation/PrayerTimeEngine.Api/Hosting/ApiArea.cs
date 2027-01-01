namespace PrayerTimeEngine.Api.Hosting;

/// <summary>
/// An API with its own tokens and its own tab on the admin page. A token of one area does not open
/// another. To add an area, add it to <see cref="All"/>.
/// </summary>
/// <param name="Key">Stored with every token and part of the admin page's address; never change it.</param>
/// <param name="Name">Name on the admin page.</param>
/// <param name="PathPrefix">All requests below this path need a token of the area.</param>
public sealed record ApiArea(string Key, string Name, string PathPrefix)
{
    public static readonly ApiArea PrayerTimeEngine = new("prayertimeengine", "PrayerTimeEngine", "/v1");

    public static readonly IReadOnlyList<ApiArea> All = [PrayerTimeEngine];
}
