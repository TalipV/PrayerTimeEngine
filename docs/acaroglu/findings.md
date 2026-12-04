# Findings from the prototype

What the prototype ([prototype/prototype.py](prototype/prototype.py)) showed when run against the
dissertation's own tables on 2026-12-01. Each finding says what the source prints, what
reproduces its numbers, and the evidence. These are **our conclusions from the numbers**, not
statements of the author.

Test data: [testdata/berlin-2024-table-b1.csv](testdata/berlin-2024-table-b1.csv), extracted from
the PDF's text layer with PyMuPDF (PDF 312-330), 366 rows × 17 times, 134 asterisked cells.
Checked against page images (PDF 318 and 320, top halves) and against Table 6.2 (16 September).

The prototype uses Meeus's **low-accuracy** solar formulas (about 0.01°), not VSOP87D; the
day-by-day counts quoted in F-01 to F-07 come from it. The final numbers come from the C# port.

## Result

Two implementations were compared with Table B.1:

1. The Python prototype with Meeus's low-accuracy sun (first pass, to find the structure).
2. The C# port (`AcarogluCalculator`, version "Dissertation", inʿikās al-fuṣūl) with the full
   VSOP87D series, IAU 1980 nutation and the dissertation's Fourier correction.

**C# port: all 5954 regular cells of Table B.1 are equal to the minute** (366 days × 17 columns
minus the 134 asterisked cells, minus none). The intermediate values of the dissertation are hit
as printed: rotation rate 15° + 13.461″ per hour (13.46″), transits 13:02:19.59 and 12:59:38.20,
equation of time 00:05:19.09 and 00:05:19.05, al-imsāk 04:29:15.81 with δ = 2° 29′ 29.62″,
declination at al-maghrib 2° 15′ 05.83″. The 134 artificial cells are within 0 to −2 minutes
(F-07). Test: `AcarogluCalculatorTests.Calculate_BerlinWholeYear2024_MatchesTableB1`.

For the record, the prototype with the low-accuracy sun had reached 358 to 366 exact days per
column, never more than one minute off; its remaining differences were the ephemeris (F-09 was
hidden behind them).

## F-01 Berlin's southern latitude is misprinted

Eq. 4.91 (PDF 172) prints ϕ_min = 52° **30′** 17.68″ N. Table 6.2 is only reproduced with
52° **20′** 17.68″ N (52.33824°), which is Berlin's real southern extreme.

Evidence: with 52° 30′ every phenomenon that uses ϕ_min had a wrong hour angle in the same
direction (al-ṣubḥ 124.38° against 124.23°, al-isfār 110.46° / 110.37°, al-shurūq 95.30° / 95.27°,
al-ʿaṣr 51.57° / 51.74°), while every phenomenon that uses ϕ_max agreed to 0.01°. All differences
correspond to one latitude error of −0.167° = 10′. With 52° 20′ all hour angles agree to 0.01°,
and the yearly comparison went from about 210 exact cells per column to about 360.

It also explains the "40.00°" of al-istiwāʾ / al-ẓuhr in Table 6.2: h_max(52.338°) − 1′ = 39.998°.

## F-02 al-shurūq is rounded down

Table 4.2 classes al-shurūq as a latest time t_max, and PDF 176 says t_max is rounded up. Table
B.1 and Table 6.2 nevertheless give the minute **rounded down**: 16 September, t = 06:41:20
(τ = 95.27° from t0 = 13:02:19.59) is printed as 06:41. With rounding up 0 of 366 days matched
(365 were one minute late); with rounding down 365 match.

Reading: al-shurūq is the **end** of a prayer time. The latest sunrise in the city is computed,
then the minute is cut off, so that the printed end is never after the real one.

## F-03 al-istiwāʾ and al-ẓuhr use ϕ_min (closes Q-02)

Eq. 5.4-5.5 say h_max(ϕ_max, δ_t) − 1′. Table 6.2 has ϕ_i = min and h = 40.00°, which is
h_max(ϕ_min) − 1′. Over the year ϕ_min gives 359 / 364 exact days, ϕ_max 348 / 354. The altitude
and the hour angle use the same latitude. Implemented: ϕ_min.

The hour angles differ before and after transit (1.63° and 1.47°) because δ is iterated at the
time itself (Eq. 4.89), not taken at transit.

## F-04 Which latitude defines h_min in the zone conditions (closes Q-03)

- al-imsāk and al-ʿishāʾ (Eq. 6.10-6.13, 6.18-6.22): h_min at **ϕ_max**, the latitude these
  phenomena use for their hour angle. With ϕ_min al-imsāk was wrong by up to 18 minutes in the
  days before 13 May; with ϕ_max 363 days are exact. Astronomical midnight for al-imsāk starts on
  13 May 2024, as in Table B.1.
- al-ṣubḥ (Eq. 6.16-6.17): h_min at **ϕ_min**, as Eq. 6.17 says. Then the "end of the lower
  meridian passage" regime runs from 19 May to 24 July 2024, as in Table B.1.

Rule we take from this: the zone condition of a phenomenon uses the latitude and longitude that
the phenomenon itself uses.

## F-05 al-ṣubḥ is −18°, not −18° + α_r (closes Q-01)

With the altitude of Table 6.1 (h̄ = −18°, only α_π) 365 of 366 days are exact. With Eq. 6.14 as
printed (−18° + α_r) only 146 are, 216 days are one to two minutes late. Eq. 6.14 is a slip.

The 20-minute rule (Eq. 6.15) uses the **rounded** al-imsāk: 01:01 → 01:21, 03:05 → 03:25.

## F-06 Details that had to be right

- **Derived times use unrounded inputs** (al-ḍaḥwat al-kubrā 366 / 366 exact). The "following
  day's al-imsāk" in Eq. 6.53-6.54 is the real one, including its zone regime.
- **Five-minute rule**: an ʿishāʾ time later than five minutes before the next al-imsāk is set
  to the rounded al-imsāk minus five minutes (21-23 May 2024: 00:56 with al-imsāk 01:01). The
  dissertation states the rule for t_i^(2) (PDF 240); the table applies it to t_i as well.
- **Refraction is evaluated at the apparent altitude** (α_R = 0.16° for h̄ = 5°), and h̄ = 5°
  itself uses the formula, not the 1° of the horizon.
- **The iteration for nocturnal phenomena must start at the lower transit.** Near a zone limit
  the altitude exists for the night's declination but not for the declination at noon; an
  iteration started at transit then reports "no solution" (18 May 2024, al-ṣubḥ).
- **Daylight saving time**: the caption says UTC+2 "between the 31st of March and the 26th of
  October"; the rows show 26 October still in UTC+2 and 27 October in UTC+1, i.e. the real rule.
- The text (PDF 249) gives t_i = 00:52 for 20 May 2024; Table B.1 has 00:53.

## F-07 Artificial times (inʿikās al-fuṣūl) are not reproduced exactly (Q-04 stays open)

Eq. 6.29 with exact inputs and the result rounded up gives, for the 134 asterisked cells:
30 exact, 69 one minute early, 35 two minutes early. Never late, never more than two minutes.

What we know:

- The printed values jitter by ±1 minute from day to day (9-18 June 2024, t_i: 22:30, 22:31,
  22:31, 22:31, 22:33, 22:33, 22:34, 22:34, 22:34, 22:34) while al-maghrib moves by less than a
  minute per day. A smooth formula evaluated on exact values cannot produce that. The author
  evidently combined values that were already rounded to minutes.
- Rounding all inputs the way the table rounds them improves the match (50 exact, 66 one minute
  early, 12 two early, 6 one late) but does not remove the offset.
- The winter half of the table gives the same reference spans as our inverted sun
  (21 December: maghrib → ʿishāʾ 118 min, night 970 min; ours for 21 June: 118.1 and 971.0), so
  the reference times themselves are right.
- Variants tried and rejected: legal instead of astronomical night (20 minutes early),
  reference maghrib without α_h and α_d (67 exact, but 41 late), without refraction, bare.

Consequence: the artificial times are tested with a tolerance of two minutes, the regular times
exactly. The default method of the app is aqrab al-bilād bi-n-nisba anyway (D-003), for which
the dissertation has no table at all, only Figure 6.1.

## F-08 What the corrected Table 4.1 tells (closes Q-10, informs Q-11)

The errata page 4 shows the corrected Figure 4.5 with axes in **milliarcseconds** (Δδ ±60 mas,
Δα −90 to −150 mas) and the corrected table; a^δ_1, b^δ_1 = 0.035465, −0.048776 has amplitude
0.060, so the corrected coefficients are in **arcseconds** like the old ones.

The original fit was 1 arcsec in δ and 2.75 arcsec in α. That is what the sun moves in 69 s
(0.041″/s in longitude; 0.0167″/s in declination at the equinoxes), and ΔT was 69 s in 2024.
Our reading: the first edition compared VSOP87 evaluated at clock time (taken as TT) with DE440
at UT, and the Fourier fit silently absorbed the missing ΔT. The corrected fit no longer
contains it, which matches the author's announcement of a ΔT discussion for the second edition.

Consequence for the two selectable versions (D-005):

- "As in the dissertation": JDE = Julian day of the clock time, original Table 4.1, n = 5.
- "Corrected": corrected Table 4.1, n = 4. Whether ΔT must then be applied explicitly is part
  of the postponed refinements (D-006). The difference is about 0.02 s in the transit time.

## F-09 The hour of daylight saving time is added outside the rate division

Eq. 4.12 reads `t0 = 12:00:00 − E + (ζ·15° − θ) / τ̇`, and PDF 153 adds that "it might be
necessary to add an additional hour to t0 due to the usage of daylight saving time". The printed
transits are only reproduced when ζ is the offset of the **standard** time and the summer hour is
added as a whole hour afterwards:

    t0 = 12:00:00 − E + (ζ_standard·15° − θ) / τ̇_date + (1 h in summer)

Evidence, 16 September 2024, E = 00:05:19.09, τ̇_date = 15° 0′ 13.46″ per hour:

| | with ζ = +2 inside | standard +1 inside, 1 h added | printed |
|---|---|---|---|
| t0(θ_min) | 13:02:18.69 | 13:02:19.59 | 13:02:19.59 |
| t0(θ_max) | 12:59:37.30 | 12:59:38.20 | 12:59:38.20 |

The 0.9 s matter: before this was found, 29 regular cells were one minute off (mostly from August
to October, where the equation of time changes fastest); afterwards 4.

Consequence for the port: the calculator needs the standard offset and the wall-clock offset of
the date separately (`ZoneInterval.StandardOffset` and `WallOffset`).

Remark of our own: dividing a longitude difference by the rotation rate of the date is itself
only approximately right (a longitude difference is a difference in mean time, 4 minutes per
degree). For a place 7.5° from its zone meridian the term differs from the mean-time value by at
most about 0.6 s. We follow the dissertation, because the goal is to reproduce it.

## F-10 Berlin's local height is 117.6 m, printed as 118 m

Eq. 4.96 and 4.99 give r_max = r_loc = 118 m. Eq. 6.44 gives the geometric altitude of al-imsāk
as −19° 35′ 13.40″; with 118 m, Eq. 4.75 and 4.76 give −19° 35′ 15.3″. The 1.9″ correspond to
r_loc ≈ 117.6 m.

Evidence from the whole year (C# port, after F-09), regular cells one minute off:

| r_loc | Cells off |
|---|---|
| 118.0 m | 4 (thuluth and niṣf al-layl) |
| 117.7 m | 1 |
| **117.6 m** | **0** |
| 117.5 m | 6 |

The tests therefore use 117.6 m for Berlin. For the app this only says that the author's
elevation model gave 117.6 m; our own elevation source will give its own value.

## F-11 With the heights of the elevation service the app does not reproduce Table B.1

Measured on 2026-12-01 on the way of the app (outline from LocationIQ, elevations from Open-Meteo,
version "Dissertation", inʿikās al-fuṣūl), whole year:

| | Dissertation | App, first grid | App, refined grid |
|---|---|---|---|
| Outermost coordinates | 52.33824 / 52.67551 / 13.08835 / 13.76116 | identical | identical |
| Highest elevation r_max | 117.6 m | 110 m | 115 m |
| Horizon r_top | 0 m | 27 m | 27 m |

With 110 m over 27 m, 502 of the 5954 regular values were off (485 by one minute, 17 by two),
all of them in the times that depend on the height: al-imsāk, al-maghrib, both ʿishāʾ times and
what is derived from them (al-ṣubḥ through the 20-minute rule, al-ḍaḥwat al-kubrā, the third and
the half of the night). al-isfār, al-shurūq, al-ishrāq, al-istiwāʾ, al-ẓuhr, both ʿaṣr times,
al-iṣfirār and ishtibāk al-nujūm were equal on all days.

The 0 m of the dissertation for the horizon could not be reproduced from the Copernicus data on
our grid; where it comes from is not known to us.

Consequence: `AcarogluHeightCorrections` lists Berlin with 117.6 m over 0 m (D-020). With it the
way of the app reproduces the table completely
(`AcarogluBerlinValidationTests.Provider_AllTimesOfTheAppForTheWholeYear_AreTheOnesOfTableB1`).

## F-12 One value of Table 6.2 is not hit to its last digit

Table 6.2 prints τ = 127.17° for al-ʿishāʾ al-thānī. We calculate 127.1644°, which would be
printed as 127.16. All other 27 values of the table (altitude and hour angle of 14 phenomena)
are hit to the printed digit.

The printed 127.17 needs an altitude that is about one arcsecond lower. That is what r_loc = 118 m
instead of 117.6 m gives (1.9″ lower, τ = 127.1655°). So this one value fits the printed 118 m,
while the altitude of al-imsāk in Eq. 6.44 and the whole of Table B.1 fit 117.6 m (F-10). The
difference is 0.14 s in time; both give 21:31. The test allows 0.006° for this value and says why.

## F-13 Eq. 5.20 gives the Qibla direction only where its denominator is negative

Eq. 5.20 (PDF 190) is printed as

    a_qibla = 180° + arctan( sin Δθ / (tan ϕ_K cos ϕ − sin ϕ cos Δθ) )

Eq. 5.18, which it solves, gives tan a = sin Δθ / (tan ϕ_K cos ϕ − sin ϕ cos Δθ) with the azimuth
already measured from north. The arctangent of a fraction cannot tell (+, +) from (−, −), so a
constant must be added that depends on the sign of the denominator: 180° where it is negative,
nothing (or 360°) where it is positive. The printed 180° is the first case.

- Berlin (centre 52.51° N, 13.42° E): denominator −0.47, a = 180° − 43.3° = 136.7°. Right.
- A point on the equator at 20° E: denominator +0.39; printed formula 220.8° (south-west), but
  Mecca lies in the north-east of it at 40.8°.

The denominator is negative roughly north of the great circle through Mecca that runs east-west
there, which includes all of Europe, so the dissertation's own use (Berlin) is not affected.

Consequence: `AcarogluCalculator.GetQiblaAzimuth` uses the arctangent of two arguments. A test
shows that it equals the printed formula for Berlin, another that it points towards Mecca where
the printed formula would not.
