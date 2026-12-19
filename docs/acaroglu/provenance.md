# Provenance register: where every rule of the Acaroğlu provider comes from

Purpose (Talip, 2026-12-01, D-025): for every rule, number and choice of this feature it must be
possible to say exactly whether it comes from the dissertation, with page and equation, or
whether we decided it ourselves, and who.

This file is the index. It does not repeat the reasoning; it points to the page of the
dissertation or to the entry in [decisions.md](decisions.md) / [findings.md](findings.md) /
[opposite-extremes.md](opposite-extremes.md) where the reasoning is.

## Origins

| Mark | Meaning |
|---|---|
| **DISS** | Stated in the dissertation. Given with equation or table number and PDF page (printed page = PDF page − 26, see [sources.md](sources.md)). |
| **ERRATA** | Stated in the author's corrections to the first edition. They carry book page numbers, not PDF pages; we cite the PDF page of the place they replace. |
| **FINDING** | The printed text and the printed tables of the dissertation disagree, or the text leaves something out. We follow what reproduces its tables. Not a free choice, but our reading: the entry in findings.md holds the evidence. |
| **TALIP** | Decided by Talip. |
| **CLAUDE** | Decided by Claude while building, without a source and without an explicit instruction. Open to review. |
| **EXT** | From another source than the dissertation (named in the row). |

A row with two marks has both parts; the row says which part is which.

**How sure is a DISS row?** Formulas and tables are broken in the text layer of the PDF. The
equations in [specification.md](specification.md) were read from rendered page images on
2026-12-01. The page numbers in this file were checked on 2026-12-01 against the text files (one
per PDF page), where every equation number stands on its own line. Rows whose content could not
be checked that way say so.

## 1. Position of the sun (`SolarEphemeris.cs`)

| Rule | Origin | Source |
|---|---|---|
| Heliocentric L, B, R of the earth from the full VSOP87D series, 2425 terms | DISS | Eq. 4.20 to 4.26, PDF 155-156 ("a total of 2425 periodic terms", PDF 155) |
| The coefficient data itself (`Vsop87DEarth.g.cs`) | EXT, TALIP | IMCCE / VizieR catalogue VI/81, downloaded; D-008 |
| Time argument μ = (JDE − 2451545) / 365250 | DISS | Eq. 4.23, PDF 156 |
| Conversion to FK5 | DISS | Eq. 4.27 to 4.29, PDF 156 |
| Nutation, IAU 1980, 106 terms | DISS | Eq. 4.30 to 4.35, PDF 156-157; Eq. 4.41, PDF 158 |
| The nutation coefficient data (`Iau1980Nutation.g.cs`) | EXT, TALIP | downloaded table of the IAU 1980 series; D-008 |
| Aberration Δκ = −0.005775518 R δλ | DISS | Eq. 4.36, 4.37, PDF 157 |
| The series for δλ in the code | EXT, **not verified** | The dissertation refers to Meeus, *Astronomical Algorithms*, p. 168. The terms in the code were typed from memory and not compared with the book: open question Q-13. Effect far below a second of time. |
| Apparent longitude, true obliquity, Laskar's polynomial | DISS | Eq. 4.38 to 4.40, PDF 157 |
| Equatorial coordinates | DISS | Eq. 4.17, 4.18, PDF 155 |
| Equation of time | DISS | Eq. 4.42, 4.43, PDF 158 |
| Fourier correction towards DE440, form and period T = 365.2421896698 d | DISS | Eq. 4.45 to 4.48, PDF 159-160 |
| Coefficients, version "Dissertation" (n = 5, arcseconds) | DISS | Table 4.1, PDF 160 |
| Coefficients, version "Corrected" (n = 4) | ERRATA | replaces Table 4.1 (PDF 160); values as given in the handoff document |
| The corrected coefficients are arcseconds | FINDING | F-08 (the errata do not name the unit) |
| Clock time is used as JDE, no ΔT | FINDING | F-08, Q-11: the dissertation has no TT/UT conversion; the author announces it for a second edition (D-006) |
| Both versions selectable, "Corrected" the default | TALIP | D-005 |

## 2. Times of an altitude (`SolarDay.cs`)

| Rule | Origin | Source |
|---|---|---|
| Hour angle of an altitude | DISS | Eq. 4.10, PDF 152 |
| Highest / lowest altitude of the day: 90° − ϕ + δ, −90° + ϕ + δ | DISS | Eq. 4.2, 4.3, PDF 151 |
| Upper transit t0 = 12:00 − E + (ζ·15° − θ)/τ̇ | DISS | Eq. 4.12, PDF 153 |
| Time of an altitude t0 ± τ/τ̇ | DISS | Eq. 4.13, PDF 153 |
| Lower transit | DISS | Eq. 4.80, PDF 171 |
| Rotation rate of the date from two lower transits, iterated | DISS | Eq. 4.81 to 4.86, PDF 171 |
| Transit iterated on E | DISS | Eq. 4.87, 4.88, PDF 171-172 |
| Altitude time iterated on δ, E taken at transit | DISS | Eq. 4.79 (PDF 171), 4.89 (PDF 172) |
| Stop when the change is below 1 ms | DISS | PDF 172 ("Δt = ... = 1 ms") |
| At most 60 iterations | CLAUDE | safety limit, no source |
| Latest time: westernmost longitude; earliest: easternmost | DISS | section 4.2.1.1, PDF 164 |
| Latitude with the larger / smaller hour angle depending on extreme and side of transit | DISS | PDF 164; analysis Eq. 4.62 to 4.70, PDF 164-166 |
| Both hour angles are calculated and compared instead of the case analysis of Eq. 4.65 to 4.70 | CLAUDE | equivalent by Eq. 4.62 to 4.64; specification.md 2.5 |
| The hour of daylight saving time is added as a whole hour, outside the division by the rate | FINDING | F-09. The dissertation only says an hour "might be necessary to add" to t0 (PDF 153) |
| Nocturnal iterations start at the lower transit | FINDING | F-06 (needed near the zone limits; not stated) |
| Southern hemisphere: latitudes and declination mirrored | CLAUDE | no source, no reference values; Q-14 |

## 3. Tamkīn corrections and altitudes (`AcarogluCalculator.cs`)

| Rule | Origin | Source |
|---|---|---|
| h = h̄ + α_π − α_h − α_r − α_R + α_d | DISS | Eq. 4.90, PDF 172 |
| Parallax, earth radii a = 6378.137, b = 6356.752 | DISS | Eq. 4.49 to 4.54, PDF 161 |
| The radii are kilometres | FINDING | printed "m"; specification.md 2.1 |
| Parallax evaluated once with 8.794″ instead of iterated | DISS | Eq. 6.41 to 6.43, PDF 245-246 |
| α_h = 1.93′·√r_loc, α_d = 0.17′·√r_loc | DISS | Eq. 4.75, 4.76, PDF 170 |
| Largest solar radius 976.42″ | DISS | Eq. 4.61, PDF 164 |
| Smallest solar radius 959.63″ / 1.01675 | DISS | Eq. 5.17, PDF 190 |
| Both radii are the values of the year 2024, used for every year | CLAUDE | the dissertation says "we use this value for the year 2024" (PDF 164); other years open, Q-05 |
| Refraction formula from 5° | DISS | Eq. 4.71, PDF 167 |
| Refraction 1° below 5° | DISS | Eq. 4.73, PDF 169 |
| Refraction evaluated at the apparent altitude; 5° counts as "not below 5°" | FINDING | F-06 (Table 6.2 gives 0.16° for al-ishrāq) |
| Which correction for which phenomenon | DISS | Table 6.1, PDF 247; reasons PDF 246-247 |
| Altitudes: al-imsāk −19°, al-ṣubḥ 18°, al-isfār / ishtibāk −10°, al-ishrāq / al-iṣfirār 5°, sunrise / sunset 0°, red twilight −17°, white twilight −19° | DISS | Eq. 5.86 (PDF 235), PDF 236, Eq. 5.91 to 5.96 (PDF 236-237) |
| al-ṣubḥ is −18° with α_π only, not −18° + α_r | FINDING | F-05 (Eq. 6.14 and Table 6.1 / 6.2 disagree) |
| al-istiwāʾ / al-ẓuhr: one arcminute below the highest altitude | DISS | Eq. 5.4 to 5.7, PDF 188 |
| ... at ϕ_min, not ϕ_max as printed | FINDING | F-03 |
| al-ʿaṣr: Eq. 5.89, 5.90 with ϕ_max, smaller δ_t, α_r^min inside, α_r^max outside | DISS | derivation PDF 189-190; summary Eq. 5.89, 5.90, PDF 236 |
| Which extreme per phenomenon | DISS | Table 4.2, PDF 180 |
| Time of an altitude of the user's choice before noon (`MorningDegree`, for `FajrKaraha`): the altitude | TALIP | D-031; default −4°, not from the dissertation |
| ... its corrections (as al-isfār: radius only) and its extreme (latest) | CLAUDE | D-031 |
| Qibla time: definition, position of the Kaaba, altitude of an azimuth, centre of the place, declination at the time itself | DISS | PDF 190-191; Eq. 5.19, 5.21, 5.23 |
| Qibla direction with the arctangent of two arguments | FINDING | F-13 (Eq. 5.20 as printed holds only where its denominator is negative) |
| Qibla time: acute angle of Eq. 5.21 first, the obtuse one as a second attempt, check of the direction | CLAUDE | D-032 |
| Qibla time: centre = middle of the outermost coordinates; no tamkīn corrections; nearest minute; no extremes | CLAUDE | D-032 |
| Qibla time: no time where the sun is not above the horizon in that direction (the dissertation's n × 90° is not built) | CLAUDE | D-032; PDF 191 for the n × 90° |
| Rounding: latest up, earliest down | DISS | PDF 176 |
| al-shurūq rounded down although a latest time | FINDING | F-02 |
| Derived times (ḍaḥwa, thuluth, niṣf) | DISS | Eq. 6.52 to 6.54, PDF 247 |
| ... from the unrounded times | FINDING | F-06 |

## 4. Latitude zones and artificial times (`AcarogluCalculator.cs`)

| Rule | Origin | Source |
|---|---|---|
| Gradual reduction of the corrections of al-imsāk, moderate latitudes | DISS | Eq. 6.2 to 6.7, PDF 240 |
| The same for the white twilight | DISS | Eq. 6.8, PDF 240 |
| al-imsāk at high latitudes; astronomical midnight when dawn does not break | DISS | Eq. 6.10 to 6.13, PDF 241 |
| al-ṣubḥ at most 20 minutes after al-imsāk; end of the lower passage | DISS | Eq. 6.14 to 6.17, PDF 241 |
| ... 20 minutes after the *rounded* al-imsāk | FINDING | F-06 |
| Red twilight: reduction, then h_min + 1′ down to −16.5°, then absent | DISS | Eq. 6.18 to 6.22, PDF 241-242 |
| Which latitude and longitude define h_min in these conditions | FINDING | F-04 (stated only for Eq. 6.17) |
| The two reduction rules written as one with a reference altitude | CLAUDE | algebraically the same as Eq. 6.3 to 6.6 and 6.10, 6.11; comment in `GetReducedTwilightAltitude` |
| Five minutes at least between al-ʿishāʾ and the next al-imsāk; check of 19° somewhere in the city | DISS | PDF 240 |
| aqrab al-bilād bi-n-nisba | DISS | Eq. 6.23, 6.24, PDF 242 |
| Reference latitude 45° / 42.5° (version "Dissertation") | DISS | PDF 242 |
| Reference latitude 40° 8′ 22.42″ / 37° 48′ 24.52″ (version "Corrected") | ERRATA | replaces the values on PDF 242 |
| inʿikās al-fuṣūl | DISS | Eq. 6.25 to 6.29, PDF 243 |
| How the times at the reference are calculated (longitude, corrections, rounding) | CLAUDE | not spelled out in the dissertation; Q-04. Result: Table B.1's artificial times are met within 0 to −2 minutes, F-07 |
| Default method aqrab al-bilād bi-n-nisba | TALIP | D-003 |
| Plain aqrab al-bilād (bare time span) with fallback to the ratio | TALIP, DISS (as the author's report), CLAUDE | wanted by Talip (D-003, D-018); the dissertation has no formula for it (D-017); the switch to the ratio when the time is later than the break of dawn is reported in PDF 136 and PDF 140; that it compares with al-imsāk and happens from five minutes before it is Claude's (D-030) |
| Aqrab al-bilād always with the bare time span, also after the next dawn (`AqrabAlBiladAlways`) | TALIP | D-030; the dissertation reports an opinion that does not object to such a time and the objection to it (PDF 138), no formula |
| Other meanings of "nearest place" (`EAcarogluReferencePlace` except the first value), margin 0.02° | TALIP, CLAUDE | wanted configurable by Talip (D-018); the three definitions and the margin are Claude's |
| Very high latitudes (section 6.1.3, PDF 244-245) | not built | Q-14 |

## 5. The other extreme time

Every rule is split into dissertation and own derivation in
[opposite-extremes.md](opposite-extremes.md); decisions D-023 (calculation, rule for the
altitudes) and D-024 (setting, default, fallback).

| Rule | Origin | Source |
|---|---|---|
| That both extremes exist and apps may show both | DISS | PDF 164, 179, 181 |
| Coordinates and rounding of the other extreme | DISS | PDF 164, 176 |
| al-imsāk and al-ṣubḥ as earliest and latest break of dawn | DISS | PDF 235 |
| Earliest sunrise with the height of the observer | DISS (reason), CLAUDE (step) | PDF 246 gives the reason for leaving it out |
| Smallest refraction 0.234° | DISS (number), CLAUDE (use) | Eq. 6.30, PDF 243; used by the dissertation for a zone limit only (Eq. 6.31 to 6.34, PDF 243-244) |
| Mirror of the ʿaṣr formula; earliest sunset; earliest end of twilight; istiwāʾ / ẓuhr; latest derived times | CLAUDE | opposite-extremes.md 3.4 to 3.8 |
| Rule "take the bound that moves the time towards the wanted extreme" | CLAUDE, accepted by TALIP | D-023 |
| Setting per time, default = dissertation | TALIP | D-024 |
| The extreme is shown as two options (earliest, latest); the dissertation's one is marked as default | TALIP (two options, a mark); CLAUDE (the word "default") | D-029 |
| Fallback to the dissertation's time where no other extreme exists | CLAUDE | D-024 |

## 6. Place: outline and heights (`AcarogluGeometryService.cs`, `AcarogluHeightCorrections.cs`)

| Rule | Origin | Source |
|---|---|---|
| The four outermost coordinates of the city | DISS | PDF 164 (Figure 4.8, PDF 165) |
| r_max = highest point within the border; r_top = lowest point within d_hor; r_loc = r_max − r_top | DISS | PDF 162, 170, 173 |
| d_hor = 3.83 km·√r_loc, repeated until r_loc no longer changes | DISS | Eq. 4.77, PDF 170; procedure PDF 173 |
| Outline from OpenStreetMap, elevations from Open-Meteo | TALIP | D-004 |
| Outline through LocationIQ instead of nominatim.openstreetmap.org (since 2026-12-19 through the app's place API, same LocationIQ call) | CLAUDE, accepted by TALIP | D-015, D-018 |
| Sampling grids (18 × 18, refinements, 20 × 20 for the horizon) | CLAUDE | D-016 |
| Heights automatic, to be shown and editable | TALIP | D-010; editor not built, Q-17 |
| The dissertation determines heights semi-automatically, by hand from satellite images | DISS | PDF 174-175 |
| Listed heights replace the service's values (Berlin 117.6 m over 0 m) | TALIP (list in code), FINDING (values) | D-020; F-10 (117.6 m instead of the printed 118 m, PDF 173), F-11 |
| Berlin's southern latitude 52° 20′ instead of the printed 52° 30′ (tests only) | FINDING | F-01; printed value Eq. 4.91, PDF 172 |

## 7. In the app

| Rule | Origin | Source |
|---|---|---|
| All four schools, all 17 times | TALIP | D-001 |
| No new time types: the three of D-009 are removed again (`FajrImsak`, `IshaShafaqAbyad`: D-026; `DuhaDahwaKubra`: D-028), and its school setting was replaced by D-026 and D-027 | TALIP | D-009, D-026, D-027, D-028 |
| al-ḍaḥwat al-kubrā is the middle of the legal day from the break of true dawn to sunset; no own time of the app, `DuhaHalfOfDay` stands for it | DISS (definition); TALIP (no own time) | PDF 85, 87; Eq. 6.52, PDF 247; D-028 |
| No own times for al-imsāk and the white twilight: al-imsāk is `FajrStart` with the extreme "earliest" (or `IshaEnd`); the white twilight is the setting `Twilight` = abyaḍ of `MaghribEnd` / `IshaStart`, default aḥmar | TALIP | D-026 |
| No school setting and no shadow length setting: `AsrStart` is always mithl (al-ʿaṣr al-awwal); mithlayn (al-ʿaṣr al-thānī) is `AsrMithlayn` only | TALIP | D-033 (replaces D-027) |
| `DhuhrEnd` follows `AsrStart` (always al-ʿaṣr al-awwal) | CLAUDE | D-033 |
| Overview "Time configuration" lists only twilight (`MaghribEnd` / `IshaStart`), altitude (`FajrKaraha`) and the time within the place | TALIP; twilight also for `MaghribEnd`: CLAUDE | D-034 |
| Which phenomenon fills which time of the app | CLAUDE, accepted by TALIP | D-014, D-018. What each phenomenon means per school is the author's report (chapter 2, summary PDF 86-89), not a ruling of this project |
| Ḥanafī: al-ʿaṣr al-thānī and white twilight; others: al-awwal and red twilight | DISS (as the author's report) | PDF 86-89; specification.md 8. In the app neither is tied to a school any more: both are settings of their own (D-026, D-027) |
| `FajrGhalas` → al-isfār, `IshaEnd` → al-imsāk of the next day | CLAUDE, accepted by TALIP | D-014, Q-16 |
| `FajrKaraha` → the altitude chosen in its settings (picker, −3.5° to −10°, default −4°) | TALIP | D-031 |
| `QiblaTime` → the Qibla time of the dissertation; extreme time and method for absent times hidden for it | TALIP (wanted), CLAUDE (hidden settings) | D-032 |
| Provider only after unlocking with a password; locked means not calculated | TALIP | D-021, D-022 |
| Missing location data loaded silently | TALIP | D-022 |
| Offsets of noon of the date decide standard and daylight saving time | CLAUDE | comment in `AcarogluDynamicPrayerTimeProvider.Calculate` |

## 8. What is validated against the dissertation

| What | Result | Where |
|---|---|---|
| Table B.1, Berlin 2024 (PDF 312-330): 6088 regular values | all exact | `AcarogluBerlinValidationTests`, D-020 |
| Table B.1: 134 artificial al-ʿishāʾ values | 0 to −2 minutes, pinned | F-07 |
| Table 6.2 (PDF 248): intermediate values | all but one digit | F-12 |
| Values with seconds in the text (PDF 175-176, 245-246) | within 0.02 s | `AcarogluBerlinValidationTests` |
| The other extreme | **nothing to validate against** | opposite-extremes.md 4 |

## Keeping this register

- A new rule, constant or choice in the provider gets a row here in the same change.
- A DISS row needs equation or table number **and** PDF page, checked against the page, not
  written from memory. If the page could not be checked, the row says "not verified".
- A choice without a source is CLAUDE until Talip confirms it; then "accepted by TALIP" with the
  decision number.
- Reasoning goes to decisions.md / findings.md; this file only points.
