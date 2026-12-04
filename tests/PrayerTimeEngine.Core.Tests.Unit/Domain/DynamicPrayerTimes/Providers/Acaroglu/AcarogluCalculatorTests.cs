using NodaTime;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Tests.Common.TestData;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.DynamicPrayerTimes.Providers.Acaroglu;

/// <summary>
/// Checks the calculator against the dissertation's own numbers: Table 6.2 (Berlin, 16 September 2024)
/// and Table B.1 (Berlin, every day of 2024). See docs/acaroglu/findings.md.
/// </summary>
public class AcarogluCalculatorTests
{
    // Berlin as in Eq. 4.91 to 4.99 of the dissertation, with two readings of our own:
    // - The southernmost latitude is printed as 52° 30′ 17.68″; the tables are only reproduced
    //   with 52° 20′ 17.68″ (findings F-01).
    // - The highest elevation is printed as 118 m. The altitude of al-imsāk in Eq. 6.44
    //   (−19° 35′ 13.40″) corresponds to 117.6 m, and only with that value every regular time of
    //   Table B.1 is reproduced to the minute (findings F-10).
    private static readonly AcarogluCityGeometry s_berlin = new(
        SouthernmostLatitude: 52.0 + (20.0 / 60.0) + (17.68 / 3600.0),
        NorthernmostLatitude: 52.0 + (40.0 / 60.0) + (31.83 / 3600.0),
        WesternmostLongitude: 13.0 + (5.0 / 60.0) + (18.04 / 3600.0),
        EasternmostLongitude: 13.0 + (45.0 / 60.0) + (40.18 / 3600.0),
        HighestElevation: 117.6,
        HorizonElevation: 0.0);

    // Appendix B was calculated with the dissertation as submitted and with inʿikās al-fuṣūl
    private static readonly AcarogluCalculationSettings s_appendixSettings = new(
        EAcarogluAlgorithmVersion.Dissertation,
        EAcarogluHighLatitudeMethod.InikasAlFusul);

    // the 17 columns of Table B.1; the Qibla time and the freely chosen altitude are not among them
    private static readonly EAcarogluTime[] s_columns =
        [.. Enum.GetValues<EAcarogluTime>().Where(x => x is not (EAcarogluTime.Qibla or EAcarogluTime.MorningDegree))];

    [Fact]
    public void Calculate_Berlin16September2024_MatchesTable6_2()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);

        // ACT
        var times = CalculateBerlin(date, s_appendixSettings)
            .Where(x => s_columns.Contains(x.Key))
            .ToDictionary(x => x.Key, x => Format(x.Value.Instant, date));

        // ASSERT
        times.Should().BeEquivalentTo(new Dictionary<EAcarogluTime, string>
        {
            [EAcarogluTime.Imsak] = "04:29",
            [EAcarogluTime.Subh] = "04:46",
            [EAcarogluTime.Isfar] = "05:41",
            [EAcarogluTime.Shuruq] = "06:41",
            [EAcarogluTime.Ishraq] = "07:20",
            [EAcarogluTime.DahwaKubra] = "11:56",
            [EAcarogluTime.Istiwa] = "12:53",
            [EAcarogluTime.Dhuhr] = "13:09",
            [EAcarogluTime.AsrAwwal] = "16:30",
            [EAcarogluTime.AsrThani] = "17:21",
            [EAcarogluTime.Isfirar] = "18:41",
            [EAcarogluTime.Maghrib] = "19:25",
            [EAcarogluTime.IshtibakNujum] = "20:19",
            [EAcarogluTime.IshaAwwal] = "21:16",
            [EAcarogluTime.IshaThani] = "21:31",
            [EAcarogluTime.ThuluthLayl] = "22:26",
            [EAcarogluTime.NisfLayl] = "23:58",
        });
    }

    [Fact]
    public void GetPosition_Berlin16September2024_MatchesIntermediateValuesOfDissertation()
    {
        // ARRANGE
        // Eq. 4.108, 4.109: transit at the westernmost border 13:02:19.59 (UTC+2), E = 00:05:19.09
        // Eq. 4.111, 4.112: al-maghrib at 19:24:33.64 (UTC+2) with a declination of 2° 15′ 05.83″
        double transit = ToJulianDate(new LocalDateTime(2024, 9, 16, 11, 2, 19, 590));
        double sunset = ToJulianDate(new LocalDateTime(2024, 9, 16, 17, 24, 33, 640));

        // ACT
        SolarPosition atTransit = SolarEphemeris.GetPosition(transit, EAcarogluAlgorithmVersion.Dissertation);
        SolarPosition atSunset = SolarEphemeris.GetPosition(sunset, EAcarogluAlgorithmVersion.Dissertation);

        // ASSERT
        double equationOfTimeSeconds = atTransit.EquationOfTime * 240.0;
        equationOfTimeSeconds.Should().BeApproximately((5 * 60) + 19.09, 0.02);

        double declinationArcseconds = atSunset.Declination * 3600.0;
        declinationArcseconds.Should().BeApproximately((2 * 3600) + (15 * 60) + 5.83, 0.1);
    }

    [Fact]
    public void Calculate_BerlinWholeYear2024_MatchesTableB1()
    {
        // ARRANGE
        string[] lines = File.ReadAllLines(Path.Combine(TestDataHelper.ACAROGLU_TEST_DATA_FILE_PATH, "Acaroglu_Berlin2024_TableB1.txt"));
        var regularDeviations = new List<string>();
        var artificialDeviations = new List<string>();
        int artificialCells = 0;

        // ACT
        foreach (string line in lines.Skip(1))
        {
            string[] cells = line.Split(',');
            LocalDate date = NodaTime.Text.LocalDatePattern.Iso.Parse(cells[0]).Value;
            HashSet<string> artificialColumns = [.. cells[18].Split(' ', StringSplitOptions.RemoveEmptyEntries)];

            IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(date, s_appendixSettings);

            for (int i = 0; i < s_columns.Length; i++)
            {
                EAcarogluTime column = s_columns[i];
                bool isArtificial = artificialColumns.Contains(s_csvColumnNames[i]);
                times.Should().ContainKey(column, $"{column} of {date} is in Table B.1");

                AcarogluTimeResult time = times[column];
                time.IsArtificial.Should().Be(isArtificial, $"that is how Table B.1 marks {column} of {date}");

                int deviation = GetDeviationInMinutes(Format(time.Instant, date), cells[i + 1]);

                if (isArtificial)
                {
                    artificialCells++;

                    if (deviation is < -2 or > 0)
                    {
                        artificialDeviations.Add($"{date:uuuu-MM-dd} {column} {deviation:+0;-0}");
                    }
                }
                else if (deviation != 0)
                {
                    regularDeviations.Add($"{date:uuuu-MM-dd} {column} {deviation:+0;-0}");
                }
            }
        }

        // ASSERT
        // regular times are reproduced to the minute
        regularDeviations.Should().BeEmpty($"all deviations: {string.Join("; ", regularDeviations)}");

        // artificial times are reproduced within two minutes only (findings F-07)
        artificialCells.Should().Be(134);
        artificialDeviations.Should().BeEmpty($"all deviations: {string.Join("; ", artificialDeviations)}");
    }

    [Theory]
    [InlineData(EAcarogluAlgorithmVersion.Corrected)]
    [InlineData(EAcarogluAlgorithmVersion.Dissertation)]
    public void Calculate_BothVersions_DifferByAtMostOneMinuteOnRegularDays(EAcarogluAlgorithmVersion version)
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);
        var settings = new AcarogluCalculationSettings(version, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(date, settings);
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> reference = CalculateBerlin(date, s_appendixSettings);

        // ASSERT
        // the 17 columns and the Qibla time
        times.Should().HaveCount(s_columns.Length + 1);

        foreach (EAcarogluTime column in s_columns)
        {
            times[column].IsArtificial.Should().BeFalse();
            Math.Abs((times[column].Instant - reference[column].Instant).TotalMinutes).Should().BeLessThanOrEqualTo(1.0);
        }
    }

    [Fact]
    public void Calculate_AqrabAlBiladInMidsummer_GivesArtificialIshaBetweenMaghribAndImsak()
    {
        // ARRANGE
        var date = new LocalDate(2024, 6, 21);
        var settings = new AcarogluCalculationSettings(EAcarogluAlgorithmVersion.Corrected, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(date, settings);

        // ASSERT
        times[EAcarogluTime.IshaAwwal].IsArtificial.Should().BeTrue();
        times[EAcarogluTime.IshaThani].IsArtificial.Should().BeTrue();
        times[EAcarogluTime.IshaAwwal].Instant.Should().BeGreaterThan(times[EAcarogluTime.Maghrib].Instant);
        times[EAcarogluTime.IshaThani].Instant.Should().BeGreaterThan(times[EAcarogluTime.IshaAwwal].Instant);
    }

    [Fact]
    public void Calculate_ReferencePlaces_TheFurtherNorthTheReferenceTheLaterTheArtificialIsha()
    {
        // ARRANGE
        // midsummer in Berlin: both twilights persist. The further north the reference place lies,
        // the longer its twilight lasts in proportion to its night.
        var date = new LocalDate(2024, 6, 21);

        // ACT
        Instant firstThird = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, EAcarogluReferencePlace.FirstThirdOfNightAllYear);
        Instant allYear = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, EAcarogluReferencePlace.TwilightDisappearsAllYear);
        Instant thatNight = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, EAcarogluReferencePlace.TwilightDisappearsThatNight);

        // ASSERT
        firstThird.Should().BeLessThan(allYear);

        // at the solstice the nearest place of that night is the nearest place of the whole year
        Math.Abs((thatNight - allYear).TotalMinutes).Should().BeLessThanOrEqualTo(2.0);

        // where the twilight just disappears, it does so in the middle of the night
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(date, new AcarogluCalculationSettings());
        Instant sunset = times[EAcarogluTime.Maghrib].Instant;
        Instant nextSunrise = CalculateBerlin(date.PlusDays(1), new AcarogluCalculationSettings())[EAcarogluTime.Shuruq].Instant;
        Instant middleOfNight = sunset + ((nextSunrise - sunset) / 2);
        Math.Abs((thatNight - middleOfNight).TotalMinutes).Should().BeLessThanOrEqualTo(20.0);
    }

    [Fact]
    public void Calculate_CustomReferenceLatitude_IsUsedInsteadOfTheOneOfTheVersion()
    {
        // ARRANGE
        // 45° is the reference of the dissertation as submitted; the corrected version has 40° 8′ 22.42″
        var date = new LocalDate(2024, 6, 21);

        // ACT
        Instant corrected = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, EAcarogluReferencePlace.FirstThirdOfNightAllYear);
        Instant custom = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, EAcarogluReferencePlace.CustomLatitude, customLatitude: 45.0);
        Instant dissertation = CalculateBerlin(date, new AcarogluCalculationSettings(EAcarogluAlgorithmVersion.Dissertation))[EAcarogluTime.IshaAwwal].Instant;

        // ASSERT
        custom.Should().BeGreaterThan(corrected);
        Math.Abs((custom - dissertation).TotalMinutes).Should().BeLessThanOrEqualTo(1.0);
    }

    [Fact]
    public void Calculate_PlainAqrabAlBilad_AdoptsTheTimeSpanOfTheReference()
    {
        // ARRANGE
        var date = new LocalDate(2024, 6, 21);

        // ACT
        Instant plain = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBilad, EAcarogluReferencePlace.FirstThirdOfNightAllYear);
        Instant proportional = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, EAcarogluReferencePlace.FirstThirdOfNightAllYear);

        // ASSERT
        // the night of Berlin is shorter than the one of the reference, so the bare span ends later
        plain.Should().BeGreaterThan(proportional);

        // and it is the span between sunset and the disappearance of the redness at 40° 8′ 22.42″ N
        var reference = new AcarogluCityGeometry(40.0 + (8.0 / 60.0) + (22.42 / 3600.0), 40.0 + (8.0 / 60.0) + (22.42 / 3600.0), s_berlin.WesternmostLongitude, s_berlin.EasternmostLongitude, s_berlin.HighestElevation, s_berlin.HorizonElevation);
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> referenceTimes =
            AcarogluCalculator.Calculate(date, Offset.FromHours(2), Offset.FromHours(1), reference, new AcarogluCalculationSettings());
        Duration referenceSpan = referenceTimes[EAcarogluTime.IshaAwwal].Instant - referenceTimes[EAcarogluTime.Maghrib].Instant;
        Instant sunset = CalculateBerlin(date, new AcarogluCalculationSettings())[EAcarogluTime.Maghrib].Instant;
        Math.Abs((plain - (sunset + referenceSpan)).TotalMinutes).Should().BeLessThanOrEqualTo(2.0);
    }

    [Fact]
    public void Calculate_PlainAqrabAlBiladEndingAfterDawn_FallsBackToTheRatio()
    {
        // ARRANGE
        // at the nearest place of that night the redness disappears at midnight; half of its night
        // added to the sunset of Berlin lies after the dawn of Berlin
        var date = new LocalDate(2024, 6, 21);

        // ACT
        Instant plain = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBilad, EAcarogluReferencePlace.TwilightDisappearsThatNight);
        Instant proportional = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, EAcarogluReferencePlace.TwilightDisappearsThatNight);

        // ASSERT
        plain.Should().Be(proportional);
    }

    [Fact]
    public void GetQiblaAzimuth_Berlin_PointsToTheSouthEast()
    {
        // ARRANGE
        // the centre of Berlin's outermost coordinates
        double latitude = (s_berlin.SouthernmostLatitude + s_berlin.NorthernmostLatitude) / 2.0;
        double longitude = (s_berlin.WesternmostLongitude + s_berlin.EasternmostLongitude) / 2.0;

        // ACT
        double azimuth = AcarogluCalculator.GetQiblaAzimuth(latitude, longitude);

        // ASSERT
        // Eq. 5.20 as printed: 180° + arctan(...), evaluated by hand for these coordinates
        double longitudeDifference = (39.0 + (49.0 / 60.0) + (34.3 / 3600.0) - longitude) * Math.PI / 180.0;
        double latitudeRadians = latitude * Math.PI / 180.0;
        double kaabaLatitude = (21.0 + (25.0 / 60.0) + (21.0 / 3600.0)) * Math.PI / 180.0;
        double printed = 180.0 + (Math.Atan(Math.Sin(longitudeDifference)
            / ((Math.Tan(kaabaLatitude) * Math.Cos(latitudeRadians)) - (Math.Sin(latitudeRadians) * Math.Cos(longitudeDifference)))) * 180.0 / Math.PI);

        azimuth.Should().BeApproximately(printed, 1e-9);
        azimuth.Should().BeInRange(136.0, 138.0);
    }

    [Theory]
    [InlineData(0.0, 20.0, 0.0, 90.0)] // on the equator west of Mecca: north-east
    [InlineData(0.0, 60.0, 270.0, 360.0)] // on the equator east of Mecca: north-west
    [InlineData(-33.9, 18.4, 0.0, 45.0)] // Cape Town: north-north-east
    public void GetQiblaAzimuth_PlacesWhereTheDenominatorIsPositive_PointsTowardsMecca(double latitude, double longitude, double from, double to)
    {
        // ACT
        double azimuth = AcarogluCalculator.GetQiblaAzimuth(latitude, longitude);

        // ASSERT
        // here Eq. 5.20 as printed is off by 180° (docs/acaroglu/findings.md, F-13)
        azimuth.Should().BeInRange(from, to);
    }

    [Fact]
    public void Calculate_Berlin_QiblaTimeIsWhenTheSunStandsInTheDirectionOfTheKaaba()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);
        double latitude = (s_berlin.SouthernmostLatitude + s_berlin.NorthernmostLatitude) / 2.0;
        double longitude = (s_berlin.WesternmostLongitude + s_berlin.EasternmostLongitude) / 2.0;
        var day = new SolarDay(date, utcOffsetHours: 2.0, standardOffsetHours: 1.0, s_berlin, EAcarogluAlgorithmVersion.Corrected);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(date, new AcarogluCalculationSettings());
        Instant qibla = times[EAcarogluTime.Qibla].Instant;

        // ASSERT
        // the direction of the sun at the time, from the hour angle alone and not from Eq. 5.21 and 5.23
        double hours = (qibla - date.AtMidnight().WithOffset(Offset.FromHours(2)).ToInstant()).TotalHours;
        day.GetAzimuth(hours, latitude, longitude).Should().BeApproximately(AcarogluCalculator.GetQiblaAzimuth(latitude, longitude), 0.2);

        qibla.Should().BeGreaterThan(times[EAcarogluTime.Ishraq].Instant);
        qibla.Should().BeLessThan(times[EAcarogluTime.Istiwa].Instant);
        times[EAcarogluTime.Qibla].IsArtificial.Should().BeFalse();
    }

    [Fact]
    public void Calculate_WholeYearInBerlin_HasAQiblaTimeEveryDay()
    {
        // ARRANGE
        var settings = new AcarogluCalculationSettings();

        // ACT & ASSERT
        for (var date = new LocalDate(2024, 1, 1); date <= new LocalDate(2024, 12, 31); date = date.PlusDays(1))
        {
            IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(date, settings);

            times.Should().ContainKey(EAcarogluTime.Qibla, $"{date}");
            times[EAcarogluTime.Qibla].Instant.Should().BeGreaterThan(times[EAcarogluTime.Shuruq].Instant, $"{date}");
            times[EAcarogluTime.Qibla].Instant.Should().BeLessThan(times[EAcarogluTime.Dhuhr].Instant, $"{date}");
        }
    }

    [Fact]
    public void Calculate_SunBelowTheHorizonInTheDirectionOfTheKaaba_HasNoQiblaTime()
    {
        // ARRANGE
        // New York in winter: the Kaaba lies in the north-east, where the sun does not rise then
        var newYork = AcarogluCityGeometry.ForPoint(40.7128, -74.0060);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> winter =
            AcarogluCalculator.Calculate(new LocalDate(2024, 12, 21), Offset.FromHours(-5), Offset.FromHours(-5), newYork, new AcarogluCalculationSettings());
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> summer =
            AcarogluCalculator.Calculate(new LocalDate(2024, 6, 21), Offset.FromHours(-4), Offset.FromHours(-5), newYork, new AcarogluCalculationSettings());

        // ASSERT
        winter.Should().NotContainKey(EAcarogluTime.Qibla);
        summer.Should().ContainKey(EAcarogluTime.Qibla);
        summer[EAcarogluTime.Qibla].Instant.Should().BeGreaterThan(summer[EAcarogluTime.Shuruq].Instant);
    }

    [Fact]
    public void Calculate_WithoutMorningDegree_HasNoTimeForIt()
    {
        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(new LocalDate(2024, 9, 16), new AcarogluCalculationSettings());

        // ASSERT
        times.Should().NotContainKey(EAcarogluTime.MorningDegree);
    }

    [Fact]
    public void Calculate_MorningDegreeOfTheBrightness_IsTheSameAsIsfar()
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times = CalculateBerlin(date, new AcarogluCalculationSettings(MorningDegree: -10.0));

        // ASSERT
        // the same altitude with the same corrections
        times[EAcarogluTime.MorningDegree].Should().Be(times[EAcarogluTime.Isfar]);
    }

    [Theory]
    [InlineData(-4.0)]
    [InlineData(-6.5)]
    public void Calculate_MorningDegreeAboveTheBrightness_LiesBetweenIsfarAndSunrise(double degree)
    {
        // ARRANGE
        var date = new LocalDate(2024, 9, 16);

        // ACT
        AcarogluDayTimes times = AcarogluCalculator.CalculateBothExtremes(
            date, Offset.FromHours(2), Offset.FromHours(1), s_berlin, new AcarogluCalculationSettings(MorningDegree: degree));

        // ASSERT
        Instant latest = times.Times[EAcarogluTime.MorningDegree].Instant;
        Instant earliest = times.OppositeExtremes[EAcarogluTime.MorningDegree].Instant;

        latest.Should().BeGreaterThan(times.Times[EAcarogluTime.Isfar].Instant);
        latest.Should().BeLessThan(times.Times[EAcarogluTime.Shuruq].Instant);
        earliest.Should().BeLessThan(latest);
    }

    [Fact]
    public void Calculate_AqrabAlBiladAlwaysEndingAfterDawn_KeepsTheTimeSpan()
    {
        // ARRANGE
        // the same night as above: the bare span ends after the dawn of Berlin
        var date = new LocalDate(2024, 6, 21);

        // ACT
        Instant always = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladAlways, EAcarogluReferencePlace.TwilightDisappearsThatNight);
        Instant withFallback = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBilad, EAcarogluReferencePlace.TwilightDisappearsThatNight);
        Instant nextImsak = CalculateBerlin(date.PlusDays(1), new AcarogluCalculationSettings())[EAcarogluTime.Imsak].Instant;

        // ASSERT
        always.Should().BeGreaterThan(withFallback);
        always.Should().BeGreaterThan(nextImsak);
    }

    [Fact]
    public void Calculate_AqrabAlBiladAlwaysEndingBeforeDawn_IsTheSameAsWithTheFallback()
    {
        // ARRANGE
        var date = new LocalDate(2024, 6, 21);

        // ACT
        Instant always = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBiladAlways, EAcarogluReferencePlace.FirstThirdOfNightAllYear);
        Instant withFallback = GetArtificialIsha(date, EAcarogluHighLatitudeMethod.AqrabAlBilad, EAcarogluReferencePlace.FirstThirdOfNightAllYear);

        // ASSERT
        always.Should().Be(withFallback);
    }

    [Fact]
    public void Calculate_SinglePointInModerateLatitude_GivesAllTimesInOrder()
    {
        // ARRANGE
        var date = new LocalDate(2023, 7, 30);
        var innsbruck = AcarogluCityGeometry.ForPoint(47.2692124, 11.4041024);

        // ACT
        IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> times =
            AcarogluCalculator.Calculate(date, Offset.FromHours(2), Offset.FromHours(1), innsbruck, new AcarogluCalculationSettings());

        // ASSERT
        // the 17 columns and the Qibla time
        times.Should().HaveCount(s_columns.Length + 1);

        EAcarogluTime[] order =
        [
            EAcarogluTime.Imsak, EAcarogluTime.Subh, EAcarogluTime.Isfar, EAcarogluTime.Shuruq, EAcarogluTime.Ishraq,
            EAcarogluTime.Istiwa, EAcarogluTime.Dhuhr, EAcarogluTime.AsrAwwal, EAcarogluTime.AsrThani,
            EAcarogluTime.Isfirar, EAcarogluTime.Maghrib, EAcarogluTime.IshtibakNujum, EAcarogluTime.IshaAwwal, EAcarogluTime.IshaThani,
        ];

        order.Select(x => times[x].Instant).Should().BeInAscendingOrder();
    }

    private static readonly string[] s_csvColumnNames =
    [
        "imsak", "subh", "isfar", "shuruq", "ishraq", "dahwa", "istiwa", "dhuhr", "asr1", "asr2",
        "isfirar", "maghrib", "nujum", "isha1", "isha2", "thuluth", "nisf",
    ];

    private static Instant GetArtificialIsha(LocalDate date, EAcarogluHighLatitudeMethod method, EAcarogluReferencePlace referencePlace, double? customLatitude = null)
    {
        var settings = new AcarogluCalculationSettings(EAcarogluAlgorithmVersion.Corrected, method, referencePlace, customLatitude);
        AcarogluTimeResult isha = CalculateBerlin(date, settings)[EAcarogluTime.IshaAwwal];
        isha.IsArtificial.Should().BeTrue();
        return isha.Instant;
    }

    private static IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> CalculateBerlin(LocalDate date, AcarogluCalculationSettings settings)
    {
        // the offset of the date itself, as in Table B.1
        NodaTime.TimeZones.ZoneInterval interval = TestDataHelper.EUROPE_BERLIN_TIME_ZONE.GetZoneInterval(date.At(new LocalTime(12, 0)).InZoneStrictly(TestDataHelper.EUROPE_BERLIN_TIME_ZONE).ToInstant());
        return AcarogluCalculator.Calculate(date, interval.WallOffset, interval.StandardOffset, s_berlin, settings);
    }

    /// <summary>Clock time in the UTC offset the date itself has, as Table B.1 prints it.</summary>
    private static string Format(Instant instant, LocalDate date)
    {
        Offset offset = TestDataHelper.EUROPE_BERLIN_TIME_ZONE.GetUtcOffset(date.At(new LocalTime(12, 0)).InZoneStrictly(TestDataHelper.EUROPE_BERLIN_TIME_ZONE).ToInstant());
        return instant.WithOffset(offset).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static int GetDeviationInMinutes(string actual, string expected)
    {
        int difference = ToMinutes(actual) - ToMinutes(expected);
        return ((difference + 720 + 1440) % 1440) - 720;
    }

    private static int ToMinutes(string time)
    {
        return (int.Parse(time[..2], System.Globalization.CultureInfo.InvariantCulture) * 60)
            + int.Parse(time[3..], System.Globalization.CultureInfo.InvariantCulture);
    }

    private static double ToJulianDate(LocalDateTime utc)
    {
        return utc.InUtc().ToInstant().ToJulianDate();
    }
}
