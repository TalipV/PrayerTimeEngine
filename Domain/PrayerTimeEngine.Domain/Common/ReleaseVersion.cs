using System.Globalization;
using System.Text.RegularExpressions;

namespace PrayerTimeEngine.Core.Common;

/// <summary>
/// Versions as they appear in the title of a release, e.g. "0.12.0" in
/// "0.12.0 (Build 92, 2026-12-04 13:00 CET)".
/// </summary>
public static partial class ReleaseVersion
{
    /// <summary>The first dotted number of the text, or null if it has none.</summary>
    public static string? FindIn(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        Match match = DottedNumberRegex().Match(text);
        return match.Success ? match.Value : null;
    }

    /// <summary>
    /// Whether <paramref name="candidate"/> is a higher version than <paramref name="installed"/>.
    /// Compared as numbers, segment by segment; a missing segment counts as 0.
    /// </summary>
    public static bool IsNewer(string? candidate, string? installed)
    {
        long[] candidateSegments = GetSegments(candidate);
        long[] installedSegments = GetSegments(installed);

        for (int i = 0; i < Math.Max(candidateSegments.Length, installedSegments.Length); i++)
        {
            long candidateSegment = i < candidateSegments.Length ? candidateSegments[i] : 0;
            long installedSegment = i < installedSegments.Length ? installedSegments[i] : 0;

            if (candidateSegment != installedSegment)
            {
                return candidateSegment > installedSegment;
            }
        }

        return false;
    }

    private static long[] GetSegments(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return [];
        }

        // a segment that is no number (e.g. "1.2.x") counts as 0
        return [.. version.Trim().Split('.').Select(segment =>
            long.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out long number) ? number : 0)];
    }

    [GeneratedRegex(@"\d+(\.\d+)+")]
    private static partial Regex DottedNumberRegex();
}
