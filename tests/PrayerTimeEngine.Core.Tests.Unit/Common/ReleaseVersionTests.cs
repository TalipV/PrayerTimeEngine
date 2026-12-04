using PrayerTimeEngine.Core.Common;

namespace PrayerTimeEngine.Core.Tests.Unit.Common;

public class ReleaseVersionTests
{
    [Theory]
    [InlineData("0.12.0 (Build 92, 2026-12-04 13:00 CET)", "0.12.0")]
    [InlineData("PrayerTimeEngine 1.2.3 (build 7)", "1.2.3")]
    [InlineData("1.2", "1.2")]
    [InlineData("Build 92", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void FindIn_TitleOfARelease_ReturnsItsFirstDottedNumber(string? title, string? expectedVersion)
    {
        // ACT
        string? version = ReleaseVersion.FindIn(title);

        // ASSERT
        version.Should().Be(expectedVersion);
    }

    [Theory]
    [InlineData("0.12.1", "0.12.0", true)]
    [InlineData("0.13.0", "0.12.9", true)]
    [InlineData("1.0.0", "0.99.99", true)]
    // as numbers, not as text
    [InlineData("0.10.0", "0.9.0", true)]
    [InlineData("0.12.0", "0.12.0", false)]
    [InlineData("0.11.9", "0.12.0", false)]
    // a missing segment counts as 0
    [InlineData("1.2", "1.2.0", false)]
    [InlineData("1.2.0.1", "1.2", true)]
    [InlineData("1.2", "1.2.1", false)]
    [InlineData("", "0.1.0", false)]
    [InlineData(null, "0.1.0", false)]
    [InlineData("0.1.0", null, true)]
    public void IsNewer_TwoVersions_ComparesThemSegmentBySegment(string? candidate, string? installed, bool expectedIsNewer)
    {
        // ACT
        bool isNewer = ReleaseVersion.IsNewer(candidate, installed);

        // ASSERT
        isNewer.Should().Be(expectedIsNewer);
    }
}
