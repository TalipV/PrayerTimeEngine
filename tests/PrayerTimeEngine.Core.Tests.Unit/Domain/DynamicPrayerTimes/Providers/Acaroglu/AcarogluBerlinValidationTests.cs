using System.Globalization;
using NodaTime;
using NodaTime.Text;
using NodaTime.TimeZones;
using NSubstitute;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Tests.Common.TestData;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.DynamicPrayerTimes.Providers.Acaroglu;

/// <summary>
/// Every number the dissertation of Harun Acaroğlu gives for Berlin in 2024 is checked here, so that
/// any deviation of the calculation from the dissertation is noticed:
/// <list type="bullet">
/// <item>Table B.1 (PDF 312-330): 17 times for each of the 366 days, i.e. 6222 values.</item>
/// <item>Table 6.2 (PDF 248): altitude, hour angle and outermost coordinates of every phenomenon on 16 September.</item>
/// <item>The values with seconds of sections 4.2.2 and 6.2 (PDF 175-176, 245-246).</item>
/// <item>The values and periods quoted in the text of section 6.2 (PDF 248-250).</item>
/// </list>
/// Both ways are checked: the calculator itself, and the way of the app through the provider, from
/// the outline of the city to the times of the app.
/// </summary>
/// <remarks>
/// <para>
/// 6088 of the 6222 values of Table B.1 are regular times. They must be equal to the minute, without
/// any tolerance.
/// </para>
/// <para>
/// The other 134 are artificial ʿishāʾ times (marked with an asterisk in the table, calculated with
/// inʿikās al-fuṣūl). They are the only values with a tolerance: the calculation is 0 to 2 minutes
/// earlier than the table. Reason (docs/acaroglu/findings.md, F-07): the printed values jump by one
/// minute up and down from day to day (9 to 18 June: 22:30, 22:31, 22:31, 22:31, 22:33, 22:33, 22:34,
/// ...) while al-maghrib moves by less than a minute per day. Eq. 6.29 evaluated on exact times cannot
/// produce that; the author evidently combined times that were already rounded to minutes, and no
/// combination of rounded inputs that was tried reproduces his values either. So that a change
/// within the tolerance does not go unnoticed, each of the 134 calculated values is pinned in
/// Acaroglu_Berlin2024_ArtificialIsha_Calculated.txt.
/// </para>
/// <para>
/// Berlin is used with two readings of our own (findings F-01 and F-10): its southernmost latitude is
/// 52° 20′ 17.68″ (printed: 30′) and its highest elevation 117.6 m (printed: 118 m). They are the
/// values of <see cref="AcarogluHeightCorrections"/>.
/// </para>
/// </remarks>
public class AcarogluBerlinValidationTests
{
    private const int DayCount = 366;
    private const int RegularValueCount = 6088;
    private const int ArtificialValueCount = 134;

    private static readonly AcarogluHeightCorrection s_listedBerlin = AcarogluHeightCorrections.Entries.Single(x => x.Name == "Berlin");

    private static readonly AcarogluCityGeometry s_berlin = new(
        s_listedBerlin.SouthernmostLatitude,
        s_listedBerlin.NorthernmostLatitude,
        s_listedBerlin.WesternmostLongitude,
        s_listedBerlin.EasternmostLongitude,
        s_listedBerlin.HighestElevation,
        s_listedBerlin.HorizonElevation);

    // the dissertation as submitted with inʿikās al-fuṣūl: what Appendix B was calculated with
    private static readonly AcarogluCalculationSettings s_settings = new(
        EAcarogluAlgorithmVersion.Dissertation,
        EAcarogluHighLatitudeMethod.InikasAlFusul);

    private static readonly DateTimeZone s_zone = TestDataHelper.EUROPE_BERLIN_TIME_ZONE;

    // the columns of Table B.1 in the order of the test data file
    private static readonly (string Name, EAcarogluTime Time)[] s_columns =
    [
        ("imsak", EAcarogluTime.Imsak), ("subh", EAcarogluTime.Subh), ("isfar", EAcarogluTime.Isfar),
        ("shuruq", EAcarogluTime.Shuruq), ("ishraq", EAcarogluTime.Ishraq), ("dahwa", EAcarogluTime.DahwaKubra),
        ("istiwa", EAcarogluTime.Istiwa), ("dhuhr", EAcarogluTime.Dhuhr), ("asr1", EAcarogluTime.AsrAwwal),
        ("asr2", EAcarogluTime.AsrThani), ("isfirar", EAcarogluTime.Isfirar), ("maghrib", EAcarogluTime.Maghrib),
        ("nujum", EAcarogluTime.IshtibakNujum), ("isha1", EAcarogluTime.IshaAwwal), ("isha2", EAcarogluTime.IshaThani),
        ("thuluth", EAcarogluTime.ThuluthLayl), ("nisf", EAcarogluTime.NisfLayl),
    ];

    // which time of the app shows which column of Table B.1 (Shāfiʿī configuration). al-imsāk is
    // checked as the end of the night prayer; the end of the evening prayer is configured with the
    // white twilight here, so that both twilights are checked.
    private static readonly (ETimeType TimeType, string Column)[] s_appTimes =
    [
        (ETimeType.FajrStart, "subh"), (ETimeType.FajrGhalas, "isfar"),
        (ETimeType.FajrEnd, "shuruq"), (ETimeType.DuhaStart, "ishraq"),
        (ETimeType.DhuhrStart, "dhuhr"), (ETimeType.DhuhrEnd, "asr1"), (ETimeType.AsrStart, "asr1"),
        (ETimeType.AsrMithlayn, "asr2"), (ETimeType.AsrKaraha, "isfirar"), (ETimeType.AsrEnd, "maghrib"),
        (ETimeType.MaghribStart, "maghrib"), (ETimeType.MaghribIshtibak, "nujum"), (ETimeType.MaghribEnd, "isha2"),
        (ETimeType.IshaStart, "isha1"),
    ];

    #region Table B.1 with the calculator

    [Fact]
    public void Calculator_RegularTimesOfTableB1_AreAllEqualToTheMinute()
    {
        // ARRANGE
        List<TableRow> table = ReadTable();
        var deviations = new List<string>();
        int checkedValues = 0;

        // ACT
        foreach (TableRow row in table)
        {
            IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = Calculate(row.Date);

            foreach ((string name, EAcarogluTime time) in s_columns)
            {
                if (row.ArtificialColumns.Contains(name))
                {
                    continue;
                }

                checkedValues++;

                if (!times.TryGetValue(time, out AcarogluTimeResult result))
                {
                    deviations.Add($"{row.Date:uuuu-MM-dd} {name}: missing");
                }
                else if (result.IsArtificial || Format(result.Instant, row.Date) != row.Times[name])
                {
                    deviations.Add($"{row.Date:uuuu-MM-dd} {name}: {Format(result.Instant, row.Date)}{(result.IsArtificial ? " (artificial)" : "")} instead of {row.Times[name]}");
                }
            }
        }

        // ASSERT
        table.Should().HaveCount(DayCount);
        checkedValues.Should().Be(RegularValueCount);
        deviations.Should().BeEmpty($"every regular time of Table B.1 must be reproduced to the minute, but: {string.Join("; ", deviations)}");
    }

    [Fact]
    public void Calculator_ArtificialIshaTimesOfTableB1_AreAtMostTwoMinutesEarlierAndUnchanged()
    {
        // ARRANGE
        List<TableRow> table = ReadTable();
        Dictionary<(LocalDate Date, string Column), string> pinned = ReadPinnedArtificialTimes();
        var deviations = new List<string>();
        var differencesToTable = new SortedDictionary<int, int>();

        // ACT
        foreach (TableRow row in table)
        {
            IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = Calculate(row.Date);

            foreach ((string name, EAcarogluTime time) in s_columns.Where(x => row.ArtificialColumns.Contains(x.Name)))
            {
                AcarogluTimeResult result = times[time];
                string calculated = Format(result.Instant, row.Date);
                int difference = GetDifferenceInMinutes(calculated, row.Times[name]);
                differencesToTable[difference] = differencesToTable.GetValueOrDefault(difference) + 1;

                if (!result.IsArtificial)
                {
                    deviations.Add($"{row.Date:uuuu-MM-dd} {name}: not marked as artificial");
                }

                // the tolerance towards the dissertation, see the remarks of the class
                if (difference is < -2 or > 0)
                {
                    deviations.Add($"{row.Date:uuuu-MM-dd} {name}: {calculated} is {difference:+0;-0} min from {row.Times[name]} of Table B.1");
                }

                // no tolerance towards what the calculation gave when this test was written
                if (!pinned.TryGetValue((row.Date, name), out string? pinnedTime) || pinnedTime != calculated)
                {
                    deviations.Add($"{row.Date:uuuu-MM-dd} {name}: {calculated} instead of the pinned {pinnedTime ?? "nothing"}");
                }
            }
        }

        // ASSERT
        pinned.Should().HaveCount(ArtificialValueCount);
        deviations.Should().BeEmpty($"but: {string.Join("; ", deviations)}");

        // 29 values equal to the table, 67 one minute and 38 two minutes earlier
        differencesToTable.Should().BeEquivalentTo(new Dictionary<int, int> { [0] = 29, [-1] = 67, [-2] = 38 });
    }

    #endregion Table B.1 with the calculator

    #region Table B.1 on the way of the app

    [Fact]
    public async Task Provider_AllTimesOfTheAppForTheWholeYear_AreTheOnesOfTableB1()
    {
        // ARRANGE
        // Berlin as the outline and the elevation service return it (2026-12-01): the outermost
        // coordinates rounded to five decimals, and heights that differ from the dissertation's.
        // The provider replaces the heights by the listed ones.
        IAcarogluGeometryService geometryService = Substitute.For<IAcarogluGeometryService>();
        geometryService
            .GetCityOutlineAsync(Arg.Any<BasicPlaceInfo>(), Arg.Any<CancellationToken>())
            .Returns(new AcarogluCityOutline(new AcarogluCityGeometry(52.33824, 52.67551, 13.08835, 13.76116, 115, 27), HasOutline: true, HasElevations: true));

        var provider = new AcarogluDynamicPrayerTimeProvider(geometryService);
        var place = new ProfilePlaceInfo
        {
            Latitude = 52.51861M,
            Longitude = 13.40833M,
            InfoLanguageCode = "de",
            Country = "Deutschland",
            City = "Berlin",
            CityDistrict = "",
            PostCode = "",
            Street = "",
            TimezoneInfo = new TimezoneInfo { Name = "Europe/Berlin" },
        };
        BaseLocationData locationData = await provider.GetLocationInfo(place, default);

        List<GenericSettingConfiguration> configurations =
            [.. s_appTimes.Select(x => x.TimeType).Append(ETimeType.IshaEnd).Select(CreateConfiguration)];

        List<TableRow> table = ReadTable();
        Dictionary<(LocalDate Date, string Column), string> pinned = ReadPinnedArtificialTimes();
        var deviations = new List<string>();
        int checkedValues = 0;

        // ACT
        for (int i = 0; i < table.Count; i++)
        {
            TableRow row = table[i];
            var times =
                (await provider.GetPrayerTimesAsync(row.Date.AtStartOfDayInZone(s_zone), locationData, configurations, default))
                .ToDictionary(x => x.TimeType, x => x.ZonedDateTime);

            foreach ((ETimeType timeType, string column) in s_appTimes)
            {
                // artificial times: the pinned calculation, see the remarks of the class
                string expected = row.ArtificialColumns.Contains(column) ? pinned[(row.Date, column)] : row.Times[column];
                Check(timeType, expected, row.Date);
            }

            // the night prayer ends with al-imsāk of the following day
            if (i + 1 < table.Count)
            {
                Check(ETimeType.IshaEnd, table[i + 1].Times["imsak"], table[i + 1].Date);
            }

            void Check(ETimeType timeType, string expected, LocalDate expectedDate)
            {
                checkedValues++;

                if (!times.TryGetValue(timeType, out ZonedDateTime time))
                {
                    deviations.Add($"{row.Date:uuuu-MM-dd} {timeType}: missing");
                    return;
                }

                // the app shows the clock of the moment itself; Table B.1 keeps the clock of its date
                string actual = Format(time.ToInstant(), expectedDate);

                if (actual != expected)
                {
                    deviations.Add($"{row.Date:uuuu-MM-dd} {timeType}: {actual} instead of {expected}");
                }
            }
        }

        // ASSERT
        ((AcarogluLocationData)locationData).HasListedElevations.Should().BeTrue();
        checkedValues.Should().Be((DayCount * s_appTimes.Length) + DayCount - 1);
        deviations.Should().BeEmpty($"but: {string.Join("; ", deviations)}");
    }

    #endregion Table B.1 on the way of the app

    #region Table 6.2 and the values with seconds

    [Theory]
    // phenomenon, geometric altitude h [°], latitude, hour angle τ [°], longitude, time (UTC+2)
    [InlineData(EAcarogluTime.Imsak, -19.59, "max", 127.63, "max", "04:29")]
    [InlineData(EAcarogluTime.Subh, -18.00, "min", 124.23, "min", "04:46")]
    [InlineData(EAcarogluTime.Isfar, -10.27, "min", 110.37, "min", "05:41")]
    [InlineData(EAcarogluTime.Shuruq, -1.27, "min", 95.27, "min", "06:41")]
    [InlineData(EAcarogluTime.Ishraq, 4.57, "max", 85.67, "min", "07:20")]
    [InlineData(EAcarogluTime.Istiwa, 40.00, "min", 1.63, "max", "12:53")]
    [InlineData(EAcarogluTime.Dhuhr, 40.00, "min", 1.47, "min", "13:09")]
    [InlineData(EAcarogluTime.AsrAwwal, 24.19, "min", 51.74, "min", "16:30")]
    [InlineData(EAcarogluTime.AsrThani, 17.06, "min", 64.60, "min", "17:21")]
    [InlineData(EAcarogluTime.Isfirar, 4.57, "max", 85.43, "max", "18:41")]
    [InlineData(EAcarogluTime.Maghrib, -1.59, "max", 95.58, "min", "19:25")]
    [InlineData(EAcarogluTime.IshtibakNujum, -10.27, "min", 110.04, "max", "20:19")]
    [InlineData(EAcarogluTime.IshaAwwal, -17.59, "max", 123.34, "min", "21:16")]
    // The only value of the table that is not hit to its last digit: 127.164° is calculated, which
    // would be printed as 127.16. The printed 127.17 needs an altitude that is one arcsecond lower,
    // which is what a highest elevation of 118 m instead of 117.6 m gives (findings F-12).
    [InlineData(EAcarogluTime.IshaThani, -19.59, "max", 127.17, "min", "21:31", 0.006)]
    public void Calculator_16September2024_HasTheIntermediateValuesOfTable6_2(
        EAcarogluTime phenomenon,
        double expectedAltitude,
        string expectedLatitude,
        double expectedHourAngle,
        string expectedLongitude,
        string expectedTime,
        double hourAngleTolerance = 0.005)
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);

        // ACT
        (IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times, IReadOnlyDictionary<EAcarogluTime, AcarogluTimeDetail> details) =
            AcarogluCalculator.CalculateWithDetails(date, Offset.FromHours(2), Offset.FromHours(1), s_berlin, s_settings);
        SolarSolution solution = details[phenomenon].Solution!.Value;

        // ASSERT
        // the table prints two decimals, so half of the last digit is the tolerance
        solution.Altitude.Should().BeApproximately(expectedAltitude, 0.005 + 1e-9);
        solution.HourAngle.Should().BeApproximately(expectedHourAngle, hourAngleTolerance + 1e-9);
        solution.Latitude.Should().Be(expectedLatitude == "max" ? s_berlin.NorthernmostLatitude : s_berlin.SouthernmostLatitude);
        solution.Longitude.Should().Be(expectedLongitude == "max" ? s_berlin.EasternmostLongitude : s_berlin.WesternmostLongitude);
        Format(times[phenomenon].Instant, date).Should().Be(expectedTime);
    }

    [Fact]
    public void Calculator_16September2024_HasTheDerivedTimesOfSection6_2()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = Calculate(date);

        // ASSERT
        // Eq. 6.52 to 6.54
        Format(times[EAcarogluTime.DahwaKubra].Instant, date).Should().Be("11:56");
        Format(times[EAcarogluTime.ThuluthLayl].Instant, date).Should().Be("22:26");
        Format(times[EAcarogluTime.NisfLayl].Instant, date).Should().Be("23:58");
    }

    [Fact]
    public void Calculator_16September2024_HasTheValuesWithSecondsOfTheDissertation()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);
        var day = new SolarDay(date, utcOffsetHours: 2.0, standardOffsetHours: 1.0, s_berlin, EAcarogluAlgorithmVersion.Dissertation);

        // the dissertation prints hundredths of a second respectively of an arcsecond
        const double Second = 1.0 / 3600.0;
        const double TimeTolerance = 0.02 * Second;
        const double AngleTolerance = 0.1 * Second;

        // ACT
        (_, IReadOnlyDictionary<EAcarogluTime, AcarogluTimeDetail> details) =
            AcarogluCalculator.CalculateWithDetails(date, Offset.FromHours(2), Offset.FromHours(1), s_berlin, s_settings);
        double westernTransit = day.GetTransit(s_berlin.WesternmostLongitude);
        double easternTransit = day.GetTransit(s_berlin.EasternmostLongitude);
        AcarogluTimeDetail imsak = details[EAcarogluTime.Imsak];
        AcarogluTimeDetail maghrib = details[EAcarogluTime.Maghrib];

        // ASSERT
        // rotation rate of the date: 15° + 13.46″ per hour (Eq. 4.107, 6.49)
        ((day.Rate - 15.0) * 3600.0).Should().BeApproximately(13.46, 0.005);

        // transit at the westernmost border 13:02:19.59 with E = 00:05:19.09 (Eq. 4.108, 4.109)
        westernTransit.Should().BeApproximately(Hours(13, 2, 19.59), TimeTolerance);
        (day.GetPosition(westernTransit).EquationOfTime / 15.0).Should().BeApproximately(Hours(0, 5, 19.09), TimeTolerance);

        // transit at the easternmost border 12:59:38.20 with E = 00:05:19.05 (Eq. 6.47, 6.48)
        easternTransit.Should().BeApproximately(Hours(12, 59, 38.20), TimeTolerance);
        (day.GetPosition(easternTransit).EquationOfTime / 15.0).Should().BeApproximately(Hours(0, 5, 19.05), TimeTolerance);

        // al-imsāk: h = −19° 35′ 13.40″, τ = 127° 37′ 30.22″, δ = 2° 29′ 29.62″, t = 04:29:15.81 (Eq. 6.44 to 6.50)
        imsak.Solution!.Value.Altitude.Should().BeApproximately(-Hours(19, 35, 13.40), AngleTolerance);
        imsak.Solution!.Value.HourAngle.Should().BeApproximately(Hours(127, 37, 30.22), AngleTolerance);
        imsak.Solution!.Value.Declination.Should().BeApproximately(Hours(2, 29, 29.62), AngleTolerance);
        imsak.Hours.Should().BeApproximately(Hours(4, 29, 15.81), TimeTolerance);

        // al-maghrib: τ = 95° 34′ 56.44″, δ = 2° 15′ 05.83″, t = 19:24:33.64 (Eq. 4.110 to 4.112)
        maghrib.Solution!.Value.HourAngle.Should().BeApproximately(Hours(95, 34, 56.44), AngleTolerance);
        maghrib.Solution!.Value.Declination.Should().BeApproximately(Hours(2, 15, 5.83), AngleTolerance);
        maghrib.Hours.Should().BeApproximately(Hours(19, 24, 33.64), TimeTolerance);
    }

    #endregion Table 6.2 and the values with seconds

    #region Values quoted in the text of section 6.2

    [Theory]
    // Eq. 6.56 to 6.59 and 6.61 to 6.64 (PDF 248-249), all UTC+2
    [InlineData(2024, 4, 21, EAcarogluTime.IshaAwwal, "22:37")]
    [InlineData(2024, 4, 22, EAcarogluTime.Maghrib, "20:26")]
    [InlineData(2024, 4, 23, EAcarogluTime.Imsak, "03:05")]
    [InlineData(2024, 4, 23, EAcarogluTime.Subh, "03:25")]
    [InlineData(2024, 5, 20, EAcarogluTime.Maghrib, "21:13")]
    // Eq. 6.62 prints 00:52 for this one; Table B.1 has 00:53. The table is followed.
    [InlineData(2024, 5, 20, EAcarogluTime.IshaAwwal, "00:53")]
    [InlineData(2024, 5, 21, EAcarogluTime.Imsak, "01:01")]
    [InlineData(2024, 5, 21, EAcarogluTime.Subh, "01:12")]
    public void Calculator_DaysQuotedInSection6_2_HaveTheQuotedTimes(int year, int month, int day, EAcarogluTime phenomenon, string expectedTime)
    {
        // ARRANGE
        var date = new LocalDate(year, month, day);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = Calculate(date);

        // ASSERT
        Format(times[phenomenon].Instant, date).Should().Be(expectedTime);
    }

    [Fact]
    public void Calculator_PeriodsOfSection6_2_BeginAndEndOnTheQuotedDays()
    {
        // ARRANGE
        var daysWithIshaAfterFirstThird = new List<LocalDate>();
        var daysWithLessThanFourHoursBeforeImsak = new List<LocalDate>();

        // ACT
        for (LocalDate date = new(2024, 1, 1); date.Year == 2024; date = date.PlusDays(1))
        {
            IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = Calculate(date);
            Instant isha = times[EAcarogluTime.IshaAwwal].Instant;

            // Eq. 6.55: the night prayer enters after the first third of the night
            if (isha > times[EAcarogluTime.ThuluthLayl].Instant)
            {
                daysWithIshaAfterFirstThird.Add(date);
            }

            // Eq. 6.65: less than four hours between al-ʿishāʾ and al-imsāk of the following day
            if (Calculate(date.PlusDays(1))[EAcarogluTime.Imsak].Instant - isha < Duration.FromHours(4))
            {
                daysWithLessThanFourHoursBeforeImsak.Add(date);
            }
        }

        // ASSERT
        // "It starts on the 22nd of April and lasts until the 18th of August." (PDF 248)
        daysWithIshaAfterFirstThird.First().Should().Be(new LocalDate(2024, 4, 22));
        daysWithIshaAfterFirstThird.Last().Should().Be(new LocalDate(2024, 8, 18));

        // "this period extends from the 26th of April to the 14th of August" (PDF 250)
        daysWithLessThanFourHoursBeforeImsak.First().Should().Be(new LocalDate(2024, 4, 26));
        daysWithLessThanFourHoursBeforeImsak.Last().Should().Be(new LocalDate(2024, 8, 14));
    }

    #endregion Values quoted in the text of section 6.2

    #region Test data and helpers

    private sealed record TableRow(LocalDate Date, Dictionary<string, string> Times, HashSet<string> ArtificialColumns);

    /// <summary>Table B.1: date, 17 times as HH:mm, the names of the columns with an asterisk.</summary>
    private static List<TableRow> ReadTable()
    {
        return
            [.. File.ReadAllLines(Path.Combine(TestDataHelper.ACAROGLU_TEST_DATA_FILE_PATH, "Acaroglu_Berlin2024_TableB1.txt"))
                .Skip(1)
                .Select(line => line.Split(','))
                .Select(cells => new TableRow(
                    LocalDatePattern.Iso.Parse(cells[0]).Value,
                    s_columns.Select((column, index) => (column.Name, Time: cells[index + 1])).ToDictionary(x => x.Name, x => x.Time),
                    [.. cells[18].Split(' ', StringSplitOptions.RemoveEmptyEntries)]))];
    }

    /// <summary>
    /// What the calculation gave for the artificial ʿishāʾ times when the test was written: date,
    /// first and second ʿishāʾ as HH:mm, empty where the time of Table B.1 is a regular one.
    /// </summary>
    private static Dictionary<(LocalDate Date, string Column), string> ReadPinnedArtificialTimes()
    {
        var pinned = new Dictionary<(LocalDate Date, string Column), string>();

        foreach (string[] cells in File.ReadAllLines(Path.Combine(TestDataHelper.ACAROGLU_TEST_DATA_FILE_PATH, "Acaroglu_Berlin2024_ArtificialIsha_Calculated.txt")).Skip(1).Select(x => x.Split(',')))
        {
            LocalDate date = LocalDatePattern.Iso.Parse(cells[0]).Value;

            if (cells[1].Length != 0)
            {
                pinned[(date, "isha1")] = cells[1];
            }

            if (cells[2].Length != 0)
            {
                pinned[(date, "isha2")] = cells[2];
            }
        }

        return pinned;
    }

    private static IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> Calculate(LocalDate date)
    {
        ZoneInterval interval = GetZoneInterval(date);
        return AcarogluCalculator.Calculate(date, interval.WallOffset, interval.StandardOffset, s_berlin, s_settings);
    }

    private static AcarogluCalculationConfiguration CreateConfiguration(ETimeType timeType)
    {
        return new AcarogluCalculationConfiguration
        {
            TimeType = timeType,
            Twilight = timeType == ETimeType.MaghribEnd ? EAcarogluTwilight.Abyad : EAcarogluTwilight.Ahmar,
            Version = s_settings.Version,
            HighLatitudeMethod = s_settings.HighLatitudeMethod,
        };
    }

    /// <summary>The UTC offset of the date itself: Table B.1 prints a whole row with one clock.</summary>
    private static ZoneInterval GetZoneInterval(LocalDate date)
    {
        return s_zone.GetZoneInterval(date.At(new LocalTime(12, 0)).InZoneStrictly(s_zone).ToInstant());
    }

    private static string Format(Instant instant, LocalDate date)
    {
        return instant.WithOffset(GetZoneInterval(date).WallOffset).ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private static int GetDifferenceInMinutes(string actual, string expected)
    {
        int difference = ToMinutes(actual) - ToMinutes(expected);
        return ((difference + 720 + 1440) % 1440) - 720;
    }

    private static int ToMinutes(string time)
    {
        return (int.Parse(time[..2], CultureInfo.InvariantCulture) * 60) + int.Parse(time[3..], CultureInfo.InvariantCulture);
    }

    /// <summary>Hours, minutes and seconds as hours; also degrees, arcminutes and arcseconds as degrees.</summary>
    private static double Hours(int hours, int minutes, double seconds)
    {
        return hours + (minutes / 60.0) + (seconds / 3600.0);
    }

    #endregion Test data and helpers
}
