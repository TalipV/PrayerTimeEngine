using NodaTime;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Tests.Common.TestData;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.DynamicPrayerTimes.Providers.Acaroglu;

/// <summary>
/// The other extreme time of every phenomenon (docs/acaroglu/opposite-extremes.md).
/// </summary>
/// <remarks>
/// The dissertation prints only one extreme per phenomenon, so there is nothing of its own to
/// compare the other one with. These tests therefore check what must hold between the two extremes,
/// and pin one day so that a change of the results does not go unnoticed. The pinned values are
/// calculated by this app, not taken from the dissertation.
/// </remarks>
public class AcarogluOppositeExtremeTests
{
    // Berlin as in the dissertation (see AcarogluCalculatorTests)
    private static readonly AcarogluCityGeometry s_berlin = new(
        SouthernmostLatitude: 52.0 + (20.0 / 60.0) + (17.68 / 3600.0),
        NorthernmostLatitude: 52.0 + (40.0 / 60.0) + (31.83 / 3600.0),
        WesternmostLongitude: 13.0 + (5.0 / 60.0) + (18.04 / 3600.0),
        EasternmostLongitude: 13.0 + (45.0 / 60.0) + (40.18 / 3600.0),
        HighestElevation: 117.6,
        HorizonElevation: 0.0);

    private static readonly AcarogluCalculationSettings s_settings = new(
        EAcarogluAlgorithmVersion.Dissertation,
        EAcarogluHighLatitudeMethod.InikasAlFusul);

    private static readonly EAcarogluTime[] s_twilightEnds = [EAcarogluTime.IshaAwwal, EAcarogluTime.IshaThani];

    [Fact]
    public void CalculateBothExtremes_Berlin16September2024_OtherExtremesArePinned()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);

        // ACT
        AcarogluDayTimes times = Calculate(date, s_berlin);

        // ASSERT
        // the dissertation's own extremes stay those of its Table 6.2
        Format(times.Times, date)[EAcarogluTime.AsrAwwal].Should().Be("16:30");
        Format(times.Times, date)[EAcarogluTime.Maghrib].Should().Be("19:25");

        // calculated by this app; no reference in the dissertation
        Format(times.OppositeExtremes, date).Should().BeEquivalentTo(new Dictionary<EAcarogluTime, string>
        {
            // each other's extreme
            [EAcarogluTime.Imsak] = "04:46",
            [EAcarogluTime.Subh] = "04:29",

            // earliest instead of latest
            [EAcarogluTime.Isfar] = "05:37",
            [EAcarogluTime.Shuruq] = "06:36",
            [EAcarogluTime.Ishraq] = "07:16",
            [EAcarogluTime.Dhuhr] = "13:05",
            [EAcarogluTime.AsrAwwal] = "16:24",
            [EAcarogluTime.AsrThani] = "17:16",
            [EAcarogluTime.Maghrib] = "19:14",
            [EAcarogluTime.IshaAwwal] = "21:09",
            [EAcarogluTime.IshaThani] = "21:24",

            // latest instead of earliest
            [EAcarogluTime.DahwaKubra] = "12:06",
            [EAcarogluTime.Istiwa] = "12:56",
            [EAcarogluTime.Isfirar] = "18:45",
            [EAcarogluTime.IshtibakNujum] = "20:24",
            [EAcarogluTime.ThuluthLayl] = "22:33",
            [EAcarogluTime.NisfLayl] = "00:07",
        });
    }

    [Fact]
    public void CalculateBothExtremes_Berlin2024_EarliestIsNeverAfterLatest()
    {
        // ARRANGE
        var violations = new List<string>();
        var largestGaps = new Dictionary<EAcarogluTime, long>();

        // ACT
        for (var date = new LocalDate(2024, 1, 1); date.Year == 2024; date = date.PlusDays(1))
        {
            AcarogluDayTimes times = Calculate(date, s_berlin);

            foreach ((EAcarogluTime time, AcarogluTimeResult other) in times.OppositeExtremes)
            {
                AcarogluTimeResult regular = times.Times[time];
                bool isRegularLatest = AcarogluExtremeTimes.IsLatestInDissertation(time);
                long gap = (long)(isRegularLatest ? regular.Instant - other.Instant : other.Instant - regular.Instant).TotalMinutes;

                if (gap < 0)
                {
                    violations.Add($"{date} {time}: {gap} min");
                }

                largestGaps[time] = Math.Max(largestGaps.GetValueOrDefault(time), gap);
            }
        }

        // ASSERT
        violations.Should().BeEmpty();

        // The two extremes of a city of the size of Berlin are minutes apart, not hours. The
        // twilights are the widest apart: al-imsāk and al-ṣubḥ differ by a whole degree.
        largestGaps.Where(x => x.Value > 30).Should().BeEmpty();
    }

    [Fact]
    public void CalculateBothExtremes_Berlin2024_EveryTimeHasItsOtherExtremeExceptWhereAZoneRuleDecides()
    {
        // ARRANGE
        var missing = new List<string>();

        // ACT
        for (var date = new LocalDate(2024, 1, 1); date.Year == 2024; date = date.PlusDays(1))
        {
            AcarogluDayTimes times = Calculate(date, s_berlin);

            foreach ((EAcarogluTime time, AcarogluTimeResult regular) in times.Times)
            {
                bool hasOther = times.OppositeExtremes.ContainsKey(time);

                if (regular.IsArtificial)
                {
                    hasOther.Should().BeFalse($"{time} is artificial on {date}");
                }
                else if (!hasOther && !s_twilightEnds.Contains(time) && time != EAcarogluTime.Qibla)
                {
                    missing.Add($"{date} {time}");
                }
            }
        }

        // ASSERT
        // the Qibla time is the one of the centre of the place and has no extremes
        missing.Should().BeEmpty();
    }

    [Fact]
    public void CalculateBothExtremes_SinglePoint_ExtremesOfTheSameAltitudeAreOneMinuteApartAtMost()
    {
        // ARRANGE
        // without an extent and without a height only the rounding is left between the two
        // extremes of the phenomena whose altitude is the same for both
        var point = AcarogluCityGeometry.ForPoint(52.5, 13.4);
        var date = new LocalDate(2024, 9, 16);
        EAcarogluTime[] sameAltitude = [EAcarogluTime.Isfar, EAcarogluTime.Ishraq, EAcarogluTime.Isfirar, EAcarogluTime.IshtibakNujum, EAcarogluTime.Shuruq];

        // ACT
        AcarogluDayTimes times = Calculate(date, point);

        // ASSERT
        foreach (EAcarogluTime time in sameAltitude)
        {
            Duration gap = times.Times[time].Instant - times.OppositeExtremes[time].Instant;
            Math.Abs(gap.TotalMinutes).Should().BeLessThanOrEqualTo(1.0, $"{time}");
        }
    }

    [Fact]
    public void CalculateBothExtremes_Berlin16September2024_DawnTimesAreEachOthersExtreme()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);

        // ACT
        AcarogluDayTimes times = Calculate(date, s_berlin);

        // ASSERT
        // al-imsāk is the earliest and al-ṣubḥ the latest break of dawn (dissertation, PDF 235)
        times.OppositeExtremes[EAcarogluTime.Imsak].Should().Be(times.Times[EAcarogluTime.Subh]);
        times.OppositeExtremes[EAcarogluTime.Subh].Should().Be(times.Times[EAcarogluTime.Imsak]);
    }

    [Fact]
    public void GetTime_WantedExtreme_TakesTheDissertationsTimeOrTheOtherOne()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);
        AcarogluDayTimes times = Calculate(date, s_berlin);

        // ACT & ASSERT
        // al-ʿaṣr is a latest time in the dissertation, al-iṣfirār an earliest one
        times.GetTime(EAcarogluTime.AsrAwwal, EAcarogluExtremeTime.AsInDissertation).Should().Be(times.Times[EAcarogluTime.AsrAwwal]);
        times.GetTime(EAcarogluTime.AsrAwwal, EAcarogluExtremeTime.Latest).Should().Be(times.Times[EAcarogluTime.AsrAwwal]);
        times.GetTime(EAcarogluTime.AsrAwwal, EAcarogluExtremeTime.Earliest).Should().Be(times.OppositeExtremes[EAcarogluTime.AsrAwwal]);

        times.GetTime(EAcarogluTime.Isfirar, EAcarogluExtremeTime.AsInDissertation).Should().Be(times.Times[EAcarogluTime.Isfirar]);
        times.GetTime(EAcarogluTime.Isfirar, EAcarogluExtremeTime.Earliest).Should().Be(times.Times[EAcarogluTime.Isfirar]);
        times.GetTime(EAcarogluTime.Isfirar, EAcarogluExtremeTime.Latest).Should().Be(times.OppositeExtremes[EAcarogluTime.Isfirar]);
    }

    [Fact]
    public void GetTime_OtherExtremeMissing_FallsBackToTheDissertationsTime()
    {
        // ARRANGE
        // in June the red twilight persists in Berlin: al-ʿishāʾ is artificial and has no other extreme
        AcarogluDayTimes times = Calculate(new LocalDate(2024, 6, 21), s_berlin);
        times.Times[EAcarogluTime.IshaAwwal].IsArtificial.Should().BeTrue();
        times.OppositeExtremes.Should().NotContainKey(EAcarogluTime.IshaAwwal);

        // ACT & ASSERT
        times.GetTime(EAcarogluTime.IshaAwwal, EAcarogluExtremeTime.Earliest).Should().Be(times.Times[EAcarogluTime.IshaAwwal]);
    }

    [Fact]
    public void IsLatestInDissertation_AllTimes_MatchesTable4_2()
    {
        // ARRANGE
        EAcarogluTime[] earliest =
        [
            EAcarogluTime.Imsak, EAcarogluTime.DahwaKubra, EAcarogluTime.Istiwa, EAcarogluTime.Isfirar,
            EAcarogluTime.IshtibakNujum, EAcarogluTime.ThuluthLayl, EAcarogluTime.NisfLayl,
        ];

        // ACT & ASSERT
        foreach (EAcarogluTime time in Enum.GetValues<EAcarogluTime>())
        {
            AcarogluExtremeTimes.IsLatestInDissertation(time).Should().Be(!earliest.Contains(time), $"{time}");
        }
    }

    private static AcarogluDayTimes Calculate(LocalDate date, AcarogluCityGeometry geometry)
    {
        NodaTime.TimeZones.ZoneInterval interval = TestDataHelper.EUROPE_BERLIN_TIME_ZONE.GetZoneInterval(date.At(new LocalTime(12, 0)).InZoneStrictly(TestDataHelper.EUROPE_BERLIN_TIME_ZONE).ToInstant());
        return AcarogluCalculator.CalculateBothExtremes(date, interval.WallOffset, interval.StandardOffset, geometry, s_settings);
    }

    private static Dictionary<EAcarogluTime, string> Format(IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times, LocalDate date)
    {
        Offset offset = TestDataHelper.EUROPE_BERLIN_TIME_ZONE.GetUtcOffset(date.At(new LocalTime(12, 0)).InZoneStrictly(TestDataHelper.EUROPE_BERLIN_TIME_ZONE).ToInstant());
        return times.ToDictionary(
            x => x.Key,
            x => x.Value.Instant.WithOffset(offset).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));
    }
}
