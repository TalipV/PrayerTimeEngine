# Decision log

Newest entries at the end. Each entry: what was decided, by whom, why, and what it affects.
An entry is never rewritten; a later entry supersedes it and says so.

## D-001 Scope: all four schools, all times (Talip, 2026-12-01)

All four schools (Ḥanafī, Mālikī, Shāfiʿī, Ḥanbalī) are selectable where their time definitions
differ. All times the dissertation computes (the 17 columns of Table B.1) are provided and mapped
onto `ETimeType`; missing values are proposed as new `ETimeType` members.

Source: handoff document of 2026-12-01, section 1.

## D-002 Feature branch (Talip, 2026-12-01)

Work happens on `feature/acaroglu-prayer-time-calculation`, created from `main` at `2fa75a1`.
This is an explicit exception to the repo rule "commit directly to `main`". Nothing is committed
until Talip asks for it.

## D-003 High-latitude default: aqrab al-bilād bi-n-nisba (Talip, 2026-12-01)

Default method for artificial times is **aqrab al-bilād bi-n-nisba**: the reference location's
*ratio* of the time span to the length of the night is applied locally (Eq. 6.23-6.24 and
6.35-6.36). **Inʿikās al-fuṣūl** and **plain aqrab al-bilād** are additionally selectable.

Why: it is the only aqrab variant the dissertation works out with formulas, and the author
presents it as the Shāfiʿī method.

Consequence: the asterisked (artificial) times of Appendix B were computed with inʿikās al-fuṣūl,
so they are only reproduced when that method is selected. Tests of artificial days must use it.

Open: plain aqrab al-bilād has no worked formulas in the dissertation; see
[open-questions.md](open-questions.md).

## D-004 Outline and elevation: Nominatim + Open-Meteo (Talip, 2026-12-01)

The app may call **Nominatim** (OpenStreetMap) for the bounding box and boundary polygon of a
place, and the **Open-Meteo Elevation API** (Copernicus DEM, 90 m) for elevations, when a place
is added. Results are stored per place; they do not change.

Why: Nominatim is what the author used; Open-Meteo is free, needs no key and accepts 100 points
per request. A fallback for places without polygon or elevation (single point, height 0 or
entered by hand) must exist so the provider always works.

## D-005 Both algorithm versions selectable (Talip, 2026-12-01)

The app offers both the **corrected** algorithm (author's errata: Table 4.1, n = 4, reference
latitudes 40° 8′ 22.42″ / 37° 48′ 24.52″) and the algorithm **as in the dissertation**. I had
recommended keeping the dissertation version for tests only; Talip chose to make both selectable.

Consequence: the version is a setting, not a compile-time test switch. The corrected version is
the default (handoff section 7).

## D-006 Second-edition refinements later (Talip, 2026-12-01)

ΔT (TT → UT), IAU 2000A nutation and Δh_max are **not** part of the first implementation.

Why: the author only announced them; there are no finished formulas, and results could not be
checked against his data. They become a separate phase after Appendix B is reproduced.

## D-007 Notes live in `docs/acaroglu/` (Talip, 2026-12-01)

Talip asked for proper notes in a docs subfolder so that every decision can be traced later. This
folder is that place; it is kept up to date while the work goes on, not written at the end.

## D-008 Full VSOP87D series and IAU 1980 nutation, downloaded (Talip, 2026-12-01)

The C# port uses the **full** VSOP87D series for the Earth (2425 terms, IMCCE, VizieR catalogue
VI/81) and the 106 terms of the IAU 1980 nutation theory, as the dissertation does. Talip allowed
downloading these public data files and generating a C# data table from them.

Why: it is exactly what the dissertation uses and is needed to hit Table B.1 where a time lies
within a second of a full minute. Alternative offered and not taken: Meeus's truncated series
(below one arcsecond difference, smaller table).

## D-009 New `ETimeType` values and a school setting (Talip, 2026-12-01)

New `ETimeType` members `FajrImsak`, `DuhaDahwaKubra` and `IshaShafaqAbyad` (names proposed by
Claude, accepted). The **school is a setting of the provider** and decides which computed time
fills `AsrStart` and `IshaStart` (Ḥanafī: shadow of twice the length / white twilight). The
first third and the half of the night stay computed by the app.

Closes Q-08 as far as names and principle go; the UI placement of the new rows is still to do.

## D-010 Heights: automatic rule, values editable (Talip, 2026-12-01)

The app applies the dissertation's rule automatically (highest point in the Nominatim polygon,
lowest point within the horizon circle, elevations from Open-Meteo) and shows r_max and r_top
per place so that they can be changed by hand. No automatic cap.

Why: the author himself corrects the heights by hand from satellite images (PDF 174-175); the
app cannot, so the user must be able to. Only al-imsāk, al-maghrib and al-ʿishāʾ depend on
r_loc (Table 6.1). Closes Q-07.

## D-011 Findings of the prototype are binding for the port (Claude, 2026-12-01)

Where the dissertation's text and its tables disagree, the port follows the tables, as
documented in [findings.md](findings.md): Berlin's ϕ_min = 52° 20′ 17.68″ (F-01), al-shurūq
rounded down (F-02), al-istiwāʾ / al-ẓuhr at ϕ_min (F-03), h_min at the phenomenon's own
latitude (F-04), al-ṣubḥ at −18° (F-05), and the details of F-06.

Why: the tables are the author's computed output; with these readings 16 of 17 columns
reproduce Table B.1 to the minute on at least 358 of 366 days, and never differ by more than
one minute on regular days. Talip has not reviewed these readings individually yet.

## D-012 Plain aqrab al-bilād waits for chapter 3 (Talip, 2026-12-01)

Claude proposed `t_i = t_m + [t_i(ϕ_ref) − t_m(ϕ_ref)]` (Eq. 6.24 without the ratio). Talip:
read the legal discussion of chapter 3 (PDF 91-146) first and show what the author says. Until
then only bi-n-nisba and inʿikās al-fuṣūl are implemented. Q-06 stays open.

## D-013 Where the calculator lives and what it takes (Claude, 2026-12-01)

The calculator is a pure function in the Domain ring:
`PrayerTimeEngine.Domain/Domain/DynamicPrayerTimes/Providers/Acaroglu/Calculation/AcarogluCalculator.Calculate(date, utcOffset, standardOffset, geometry, settings)`.
No I/O, no clock, no time zone database; NodaTime types only at the boundary.

- `SolarEphemeris`: section 4.1 (VSOP87D, FK5, IAU 1980, aberration, obliquity, Fourier fit).
- `SolarDay`: Eq. 4.10 to 4.13 and the iterations of section 4.2.1.3 for one date and place.
- `AcarogluCalculator`: altitudes, tamkīn corrections, zone rules, artificial times, rounding.
- `Data/*.g.cs`: generated by `tools/acaroglu/generate_ephemeris_data.py` from `VSOP87D.ear`
  (IMCCE) and ERFA's `nut80.c`. The source files are not in the repository; the script header
  names their URLs.

Why two offsets: finding F-09. Why Domain and not Application: it is domain logic without any
dependency, and the ring rule allows Domain to hold domain services.

Limits of this first port, each one deliberate and written into the class remarks:

- Very high latitudes (section 6.1.3; sun does not set or rise) are not covered. The affected
  times are missing from the result. The same holds for Eq. 6.32 to 6.36.
- Artificial times exist for al-ʿishāʾ only.
- Southern hemisphere: latitudes and declination are mirrored. The dissertation only treats the
  northern hemisphere (Eq. 4.63); this is our extension and has no reference data.
- ΔT is not applied (D-006).

## D-014 Which phenomenon fills which time of the app (Claude, 2026-12-01; to be reviewed by Talip)

The provider `AcarogluDynamicPrayerTimeProvider.GetPhenomenon` maps the app's `ETimeType` to the
17 phenomena of the calculator. The shadow length setting only changes the row marked with *, the twilight setting the one
marked with ** (D-026, D-027; before that a school setting decided both and there were the extra
times `FajrImsak` and `IshaShafaqAbyad`).

| `ETimeType` | Phenomenon | Remark |
|---|---|---|
| `FajrStart` | al-ṣubḥ | latest dawn, for the prayer. With the extreme "earliest" it is al-imsāk (D-026) |
| `FajrGhalas` | al-isfār | **our assignment**: the app's "Ghalas" row marks the end of the darkness; the dissertation reports al-isfār as the end of the preferred time in the Shāfiʿī school (PDF 87) |
| `FajrEnd` | al-shurūq | |
| `DuhaStart` | al-ishrāq | |
| `DhuhrStart` | al-ẓuhr | |
| `DhuhrEnd`, `AsrStart` * | al-ʿaṣr al-awwal (mithl), always (D-033; the shadow length setting of D-027 is removed) | |
| `AsrMithlayn` | al-ʿaṣr al-thānī | |
| `AsrKaraha` | al-iṣfirār | |
| `AsrEnd`, `MaghribStart` | al-maghrib | |
| `MaghribIshtibak` | ishtibāk al-nujūm | |
| `MaghribEnd`, `IshaStart` ** | al-ʿishāʾ al-awwal (red twilight); twilight "abyaḍ": al-ʿishāʾ al-thānī (white) | |
| `IshaEnd` | al-imsāk **of the following day** | **our assignment**: the end of a time uses the earliest dawn, as Table 4.2 does for al-imsāk |

Not supported by this provider (both changed later: D-031 and D-032): `FajrKaraha` (the dissertation has no such phenomenon) and
`QiblaTime` (Eq. 5.18 to 5.23 are not implemented yet). al-istiwāʾ is calculated but has no time
in the app: `DuhaEnd` is a time the app derives itself from `DhuhrStart` and a number of minutes.
The first third and the half of the night stay with the app (D-009), although the calculator
has both.

"Ḥanafī" means the position of Abū Ḥanīfa; Abū Yūsuf and al-Shaybānī agree with the other
schools on both points according to the dissertation (PDF 88-89). The three other schools give
identical results. All of this is the dissertation's report (chapter 2), not a ruling checked
against Talip's Shāfiʿī sources.

The school, the version and the high-latitude method are settings **per time**
(`AcarogluCalculationConfiguration`), because that is how the app configures every provider.
A time switched to this provider without own settings gets Shāfiʿī, corrected, bi-n-nisba.

## D-015 The outline comes from LocationIQ, not from nominatim.openstreetmap.org (Claude, 2026-12-01; deviates from the wording of D-004)

D-004 says "Nominatim (OpenStreetMap)". The outline is fetched from **LocationIQ**
(`/reverse?zoom=10&polygon_geojson=1`) instead of the public server nominatim.openstreetmap.org.

Why: LocationIQ runs the same Nominatim software on the same OpenStreetMap data, the app already
uses it for the place search with Talip's key, and the place's coordinates then go to one party
less. The public Nominatim server also requires an identifying User-Agent and forbids use from
apps with many users, and none of the app's HTTP clients sends a User-Agent today.

The elevations come from Open-Meteo as decided (`/v1/elevation`, 100 coordinates per request,
checked on 2026-12-01 with two points in Berlin: Teufelsberg 115 m, the dissertation has
117.6 m). The LocationIQ call itself has **not** been tried against the real service yet (it
needs the key); the tests use a substitute.

If Talip wants the public Nominatim server after all, only `AcarogluGeometryService.GetBorder`
and one Refit interface change.

Update 2026-12-19 (Claude, branch `feature/place-api-worker`): the app no longer calls LocationIQ
itself. It asks its own place API (Cloudflare Worker in `Server/Api`, route `/v1/city-outline`),
which makes the same LocationIQ call (`/reverse?zoom=10&polygon_geojson=1`) with the key and passes
the GeoJSON on unchanged. Source and data are the same; only the route and a cache of 30 days are
new. Tried on 2026-12-19 against the deployed Worker: the live test
`Acaroglu_GetCityOutlineForBerlin_FindsBorderAndHeights` passes through it.

Update 2027-01-01 (Talip: the app calculates nothing itself any more): the whole provider runs on the
app's server (`Presentation/PrayerTimeEngine.Api`), which asks LocationIQ and Open-Meteo itself. The
Worker is gone. Rules, numbers and sources are unchanged; only the place of the calculation moved.

## D-016 How the heights are sampled (Claude, 2026-12-01)

`AcarogluGeometryService` follows section 4.2.2 with a grid instead of a full elevation model:

1. Border: the polygon of the city that contains the place; of several separate areas only that
   one (the Hamburg case of PDF 173). Outermost coordinates = extremes of that polygon.
2. r_max: highest of at most 18 × 18 grid points inside the polygon (plus the place itself).
3. r_top: lowest of at most 20 × 20 grid points within d_hor = 3.83 km · √r (Eq. 4.77) around the
   highest point, repeated with r_loc = r_max − r_top until it no longer changes. A horizon below
   sea level counts as 0 m.
4. At most nine requests per place.

Known weakness: a grid misses narrow summits and valleys. For Berlin the 18 × 18 grid has a
spacing of about 2 km. The values are per place in `AcarogluLocationData` (`HighestElevation`,
`HorizonElevation`); **editing them in the app is not built yet** (D-010 asks for it).

Fallbacks, so that the provider always works (handoff section 6): no outline → the place is a
single point (`HasOutline = false`); no elevations → both heights 0, no height corrections
(`HasElevations = false`). Both are logged as warnings. A later retry is not built: the data
are looked up again only when the place is set again.

## D-017 What chapter 3 says about plain aqrab al-bilād (Claude, 2026-12-01; decision still Talip's)

Read as D-012 asked: the summary 3.2.4 (PDF 139-140, with the author's correction of the Shāfiʿī
part). As the dissertation reports it:

- "According to the aqrab al-bilād method one uses the nearest location where nights never
  become anomalous as a reference. Artificial times are then determined by adopting the **time
  spans** from this reference location."
- "The aqrab al-bilād bi-l-nisba method does not adopt the bare time spans of the reference
  location, but their **ratio** to the length of the astronomical night. Therefore, this method
  is only applicable in regions and on days when the sun actually sets."
- When to use which: "According to some scholars, the aqrab al-bilād bi-l-nisba method must only
  be employed if the aqrab al-bilād method yields times for the night prayer that are later than
  the break of dawn, or astronomical midnight. Others consider it to be applicable at all times."
- The reference location for both methods is the same latitude (the one where the redness
  disappears early enough before the end of the first third of the night); that is the author's
  own proposal, "the Shāfiʿīs do not provide a precise definition" of regular nights.
- Per the corrected summary the main approach is adāʾ with artificial times; qaḍāʾ is "another
  opinion" for too short times and for cases in which no artificial time can be determined.

So the dissertation defines plain aqrab al-bilād exactly as proposed in Q-06
(`t_i = t_m + [t_i(ϕ_ref) − t_m(ϕ_ref)]`), and gives no formula beyond that sentence. It is
**not implemented**; it needs Talip's go-ahead, and a decision what happens when the result is
later than the next dawn (fall back to bi-n-nisba, as "some scholars" above, or no time).

## D-018 Aqrab al-bilād is configurable: method and what "nearest place" means (Talip, 2026-12-01)

Talip: make the aqrab al-bilād matters as configurable as possible, "for example whether 'aqrab'
is taken literally or whether the other place has to fulfil certain time criteria". He also
answered the open points of the last round: editing the heights stays an open TODO (Q-17); the
mapping of `FajrGhalas` and `IshaEnd` and the LocationIQ deviation are fine with him ("egal").

Two settings per time, next to school and version:

**Method** (`EAcarogluHighLatitudeMethod`)

| Value | Artificial ʿishāʾ |
|---|---|
| `AqrabAlBiladBiNisba` (default) | t_m + span_ref × (own night / reference night), Eq. 6.24 |
| `AqrabAlBilad` | t_m + span_ref, the bare time span (summary of section 3.2.4, D-017). If that is later than five minutes before the next al-imsāk, the ratio is used instead, as the dissertation reports from "some scholars" |
| `InikasAlFusul` | Eq. 6.29; no reference place |

span_ref = al-maghrib to al-ʿishāʾ at the reference place; night = al-maghrib to the next al-shurūq.

**Nearest place** (`EAcarogluReferencePlace`), always on the own meridian, only the latitude differs

| Value | Latitude | Whose reading |
|---|---|---|
| `FirstThirdOfNightAllYear` (default) | 45° / 42.5° (dissertation), 40° 8′ 22.42″ / 37° 48′ 24.52″ (corrected), red / white twilight | the dissertation's proposal (section 6.1.2) |
| `TwilightDisappearsAllYear` | 90° − ε + h, the last latitude where the twilight disappears in the solstice night (about 49° for the redness) | ours |
| `TwilightDisappearsThatNight` | 90° − δ + h with the declination of that night: the literally nearest latitude, different every day | ours |
| `CustomLatitude` | entered by the user | ours |

h is the geometric altitude of the phenomenon (−17° respectively −19° with its tamkīn
corrections); 0.02° are subtracted so that the twilight does disappear at the reference.

What the readings do, Berlin, 21 June 2024, red twilight, bi-n-nisba (from the tests): the
further north the reference, the later the artificial time. The dissertation's criterion gives
the earliest one. "That night" and "all year" coincide at the solstice and give about the middle
of the night, because where the twilight just disappears it does so at midnight. With the plain
method and the literal reference the bare span would end after dawn, so the ratio takes over.

Why these and not more: the dissertation says that "the Shāfiʿīs do not provide a precise
definition of what they regard as non-anomalous nights" and proposes the first-third criterion
itself (PDF 140). The three other values are **not** from the dissertation and not from any
fiqh source; they are offered so that Talip can compare. Nothing here states which reading is
correct in the Shāfiʿī school; that needs the school's own sources.

Not configurable yet, but possible: the fraction of the night in the first criterion (a third)
with the latitude derived from it instead of the author's fixed numbers; the night used for the
ratio (astronomical as in Eq. 6.24, or legal); a reference on another meridian.

## D-019 The outline call works against the real service (Claude, 2026-12-01)

Talip pointed out that the LocationIQ key is in the repository. A live test was added
(`LiveApiTests.Acaroglu_GetCityOutlineForBerlin_FindsBorderAndHeights`) and passes: for the Red
City Hall, LocationIQ and Open-Meteo give Berlin's border within 0.01° of the dissertation's
values (52.338 to 52.675° N, 13.088 to 13.761° E) and plausible heights. Closes that part of Q-15.

## D-020 All Berlin numbers of the dissertation are validated; heights are listed in code (Talip, 2026-12-01)

Talip: "ALL these Berlin results" are to be validated in a unit test, as exact as possible, and
deviations must always be noticed; for the artificial ʿishāʾ times two minutes of tolerance are
acceptable **with a reason** if there is no other way; the height is to be configurable at least
in code, without an input field in the UI yet. His choices for the details: a correction table
in code, every artificial value pinned, both ways tested, the grid refined.

**Tests** (`AcarogluBerlinValidationTests`, 28 test cases):

| What | Source | Tolerance |
|---|---|---|
| 6088 regular values of Table B.1, calculator | PDF 312-330 | none |
| 134 artificial ʿishāʾ values of Table B.1, calculator | PDF 312-330 | 0 to −2 min towards the table (reason: F-07), none towards the pinned calculation |
| 6587 values on the way of the app (provider, all 18 supported time types, 366 days) | same | same |
| altitude, hour angle, latitude and longitude of 14 phenomena on 16 September | Table 6.2 | half of the last printed digit; one value 0.006° (F-12) |
| derived times of 16 September | Eq. 6.52-6.54 | none |
| rate, two transits, two equations of time, al-imsāk and al-maghrib with seconds | Eq. 4.107-4.112, 6.44-6.50 | 0.02 s, 0.1″ |
| eight times quoted in the text | Eq. 6.56-6.64 | none (one quoted value contradicts the table; the table is followed) |
| two periods quoted in the text | PDF 248, 250 | none |

The calculated artificial values are pinned in
`Acaroglu_Berlin2024_ArtificialIsha_Calculated.txt`; their differences to the table are
29 × 0, 67 × −1 and 38 × −2 minutes, and that distribution is asserted as well. If an artificial
value changes for a good reason, that file and the three numbers are updated on purpose.

To make these tests possible the calculator has `CalculateWithDetails` (internal): the unrounded
times and, per phenomenon, the geometric altitude, hour angle, declination and the outermost
coordinates that were used.

**Heights in code**: `AcarogluHeightCorrections` (Domain) is a list of cities with known heights.
`AcarogluDynamicPrayerTimeProvider.GetLocationInfo` replaces the heights of the elevation service
by the listed ones when all four outermost coordinates of the outline are within 0.01° of an
entry, and marks the location data with `HasListedElevations`. Berlin is listed with the
dissertation's 117.6 m over 0 m. This is the place to set heights until the app has an input for
them (Q-17).

**Grid** (supersedes the numbers of D-016): after the 18 × 18 grid over the city the search is
refined twice with 10 × 10 points around the highest sample, down to about 50 m in a city of the
size of Berlin; at most eleven requests per place instead of nine. For Berlin that finds 115 m
instead of 110 m.

## D-021 The provider is only offered after unlocking with a password (Talip, 2026-12-01)

Talip does not want the provider open to every user of the app, only to himself. It need not be
bulletproof: whoever has the code can do what he wants. It should just be hard for people
without the code, preferably with a password that cannot simply be read out of the code.

**How**: `IAcarogluAccessService` (Domain) / `AcarogluAccessService` (Application). The code holds
only a salt and the PBKDF2 hash of the password (HMAC-SHA256, 600 000 iterations, 32 bytes). The
app derives the same from what is typed in and compares. On success the hash is stored in the
device's preferences (`ACAROGLU_ACCESS`); "unlocked" means that the stored value equals the hash
in the code, so a changed password locks every device again.

**Where to unlock**: options menu → device information → button "Mehr…" → password. The same way
locks it again.

**What is hidden while locked**:

- "Acaroglu" in the source picker of every time (`SettingsContentPageViewModel`);
- the settings tab of a time only this provider knows (`SettingsHandlerPageViewModel`; none is
  left: `FajrImsak` and `IshaShafaqAbyad` were removed by D-026, `DuhaDahwaKubra` by D-028);
- the provider and those times in the two overview texts (`ProfileOverviewTextService`);
- the lookup of outline and elevations when a place is set (`ProfileService`), so that no
  requests are made for a feature that is not offered. After unlocking, the location data is
  looked up when the place is set again, or by the app's own retry for missing location data.

(The first version of this entry said that times already configured with the provider keep being
calculated after locking. Talip rejected that on the same day, see D-022.)

**Limits**, as agreed:

- It hides the feature in the user interface. The calculator itself is not protected; a build
  without the check takes one changed line.
- The repository is public, so salt and hash are public. Anyone can try passwords offline; the
  many iterations only make each try slow. The password Talip chose is a phrase of words, good
  enough against casual curiosity, not against someone who seriously wants in.
- The password is not in the repository, in no test and in no note. The tests check the
  comparison with a password of their own and the real hash only with wrong passwords. To change
  it: new salt and hash with the same parameters into the two constants of
  `AcarogluAccessService`.
- Preferences of an app can be edited on a rooted device; the hash to write there is public.

## D-022 A locked provider calculates nothing; missing location data is loaded silently (Talip, 2026-12-01)

**Locked means not calculated.** Talip: otherwise one could "hack oneself in" with an imported
configuration, by writing the provider into the import file. So, while locked:

- `DynamicPrayerTimeProviderManager` skips every time whose source is the locked provider,
  however it got configured. No time, and no problem message either.
- The manager's cache of calculated days remembers whether the provider was unlocked, so a change
  of the lock takes effect with the next calculation.
- The cards do not show a time of the locked provider (`DynamicPrayerTimeViewModel`).
- The settings page shows such a time as not configured. The stored configuration is kept unless
  the user chooses another source, so locking and unlocking does not lose the own settings.
- An imported configuration may still contain the provider; it is stored, but has no effect.

What this does not cover, as agreed in D-021: the stored hash in the preferences of a rooted
device, and a build of the app without the check.

**Missing location data is loaded in the background, without any dialog.** Talip first wanted a
dialog that offers to load the location data after unlocking, as a general solution that also
helps when a new provider comes with an update; then decided: no dialog, just do it silently,
"because it always makes sense when it is needed".

The app already had a self-healing for missing location data
(`DynamicPrayerTimeProviderManager.TriggerLocationDataRepair`, with pauses that grow after
failures), but it only started when a time actually used a provider without location data. Now
every calculation of a profile with a place starts it when **any** offered provider has no
location data. That covers both cases with the same mechanism:

- a provider that comes with an update of the app: its location data is there before the user
  chooses it for a time;
- unlocking: the menu reloads the times, the calculation notices the missing data and loads it.

Nothing is reported to the user for a provider no time uses; for a provider that is used and has
no location data the existing problem message stays. A locked provider is left out of the lookup.

## D-023 Both extreme times of every phenomenon are calculated (Talip, 2026-12-01)

Talip asked whether the calculation can also give the earliest possible time, e.g. for al-ʿaṣr,
where the dissertation takes the latest one. Answer at that point: not yet; the coordinates and the
rounding of the other extreme are covered by the dissertation, the altitudes are tailored to the
extreme it wants. Talip: "Build it exactly so and document exactly what of it is your own
derivation and what you have from the dissertation."

Built: `AcarogluCalculator.CalculateBothExtremes` returns the dissertation's times and, next to
them, the other extreme of each. `Calculate` and with it everything that is validated against
Table B.1 is unchanged.

The rule we chose for the altitudes (ours, not the dissertation's): every safety choice takes the
bound that moves the time towards the wanted extreme, as far as the dissertation supplies such a
bound; where it supplies none, the value is kept. Rejected alternatives:

- Only the coordinates and the rounding, same altitudes. Fully the dissertation's rules, but it
  would call a time "earliest" that still contains the largest refraction and the height of the
  highest observer, i.e. it would not be the earliest time. Not what Talip asked for.
- Bounds of our own (e.g. an earlier disappearance of the red twilight). No source; not done.

[opposite-extremes.md](opposite-extremes.md) is the place where every time is split into
"dissertation" and "own derivation". It must be kept in step with the code.

## D-024 The extreme is selectable per time; the default is the dissertation's choice (Talip, 2026-12-01)

Talip, while D-023 was being built: "On the settings page I want to be able to choose whether I
want the earliest or the latest option. And the default shall be what the dissertation currently
regards as right."

- `AcarogluCalculationConfiguration.ExtremeTime` with `AsInDissertation` (default, value 0),
  `Earliest`, `Latest`. A stored configuration without the value is the default.
- Three entries instead of two, so that the default does not depend on knowing Table 4.2: the
  first entry names the extreme the dissertation takes for this time.
- Where the other extreme does not exist (al-ʿishāʾ under a rule for high latitudes or artificial),
  the dissertation's time is returned. Our choice; the alternative "no time" would make a time
  disappear in summer only because of this setting.
- Not built: showing both extremes at once, the counter that changes its colour, the difference
  between earliest and latest sunrise as extra information (Q-09).

## D-025 Everything is traceable to its source: provenance register (Talip, 2026-12-01)

Talip: this branch analyses a doctoral thesis that explains very many things in a certain way.
Whenever he asks where a decision comes from, it must be possible to say exactly whether it comes
from the dissertation, with page, or whether we made it ourselves. Anything that is even a little
complex has to be backed by a source directly. "Be very exact there."

- [provenance.md](provenance.md) is the register: one row per rule, number and choice of the
  provider, with its origin (dissertation with equation and PDF page, errata, finding, Talip,
  Claude, external source).
- Rules for keeping it are at its end and in the repository's `CLAUDE.md`.
- A statement about the dissertation is only written down with a page that was looked up, never
  from memory. What could not be checked is marked "not verified" (today: the aberration series,
  Q-13).

## D-026 No own times for al-imsāk and the white twilight (Talip, 2026-12-02)

Talip: the new kinds of time can be absorbed by the existing ones.

- **White twilight**: "`IshaShafaqAbyad` simply as a selectable option of `MaghribEnd` and
  `IshaStart`. With Acaroglu one shall be able to say whether one wants aḥmar (default) or abyaḍ.
  Then we save the unnecessary extra kind of ʿishāʾ."
- **al-imsāk**: "`FajrImsak` is just the earliest possible fajr", so `FajrStart` with the extreme
  "earliest" is enough; no own type of time.
- al-ḍaḥwat al-kubrā (`DuhaDahwaKubra`): Talip wants to think about it. Unchanged.

Built:

- `ETimeType.FajrImsak` and `ETimeType.IshaShafaqAbyad` are removed, with their rows on the main
  page. This changes part of D-009.
- New setting `AcarogluCalculationConfiguration.Twilight` (`Ahmar` default, `Abyad`). It alone
  decides whether `MaghribEnd` / `IshaStart` are al-ʿishāʾ al-awwal or al-thānī. The **school no
  longer decides the twilight**; it only decides the beginning of the afternoon prayer
  (`DhuhrEnd` / `AsrStart`). The settings page shows the school only for those two times and the
  twilight only for `MaghribEnd` / `IshaStart`.
- al-imsāk is reached in two ways that already existed: `FajrStart` with the extreme "earliest"
  (al-imsāk and al-ṣubḥ are each other's extreme, D-023; dissertation PDF 235 as cited there) and
  `IshaEnd`, which is al-imsāk of the following day (D-014).

Consequences (Claude's remarks, not decisions):

- A time has one configuration, so `FajrStart` cannot show al-imsāk and al-ṣubḥ at once. Both are
  visible together only as `IshaEnd` (al-imsāk) and `FajrStart` (al-ṣubḥ). The same holds for the
  two twilights: `MaghribEnd` and `IshaStart` can be configured differently to see both.
- A configuration saved with school Ḥanafī for `MaghribEnd` / `IshaStart` showed the white
  twilight before; it shows the red one now until "abyaḍ" is chosen. Only devices with a build
  of this feature branch are affected.
- Rows of the removed times that are already stored in a profile are ignored, not deleted.

## D-027 Shadow length (mithl / mithlayn) instead of the school (Talip, 2026-12-02)

Superseded by D-033: the shadow length setting is removed again.

Talip, on the school picker that D-026 left only for `DhuhrEnd` / `AsrStart`: "Can you ask there
for 'Mithl' and 'Mithlayn' instead of the 'school of law'? It is clearer."

Built:

- `EAcarogluSchool` and `AcarogluCalculationConfiguration.School` are removed. New setting
  `ShadowLength` (`EAcarogluShadowLength`: `Mithl` default, `Mithlayn`). `Mithl` is al-ʿaṣr
  al-awwal, `Mithlayn` al-ʿaṣr al-thānī. The settings page shows it only for `DhuhrEnd` /
  `AsrStart`.
- With D-026 this replaces the school setting of D-009 completely: the provider no longer asks
  for a school anywhere. That the dissertation reports mithlayn and the white twilight as the
  position of Abū Ḥanīfa (PDF 86-89; specification.md 8) stays documented, but is no longer a
  setting. D-001 (all four schools) is kept in substance: every phenomenon a school needs can be
  chosen.

Consequence (Claude's remark): a configuration saved with school Ḥanafī for `DhuhrEnd` /
`AsrStart` falls back to mithl until mithlayn is chosen. Only devices with a build of this
feature branch are affected.

Also from this exchange (Talip): the location data of **every** provider is loaded for every
profile, whichever provider its times use. That was already so when a place is set and at every
calculation of a profile; new is that missing data is also looked up at the start of the app for
all profiles, not only for the one that is calculated (`MainPageViewModel.OnBeforeFirstLoad`).

## D-028 No own time for al-ḍaḥwat al-kubrā (Talip, 2026-12-02)

Talip asked what al-ḍaḥwat al-kubrā expresses and whether it is really only the middle of the
day. Looked up in the dissertation:

- PDF 85: "legal midday (niṣf al-nahār al-sharʿī) which in both jurisprudence and astronomy is
  also called al-ḍaḥwat al-kubrā. This moment is defined as the exact middle of the legal day
  which lasts from the break of true dawn to sunset." It is set apart from astronomical midday.
- PDF 87: "exactly half of the time span between the break of true dawn and the completion of
  sunset". Author's report there: for Ḥanafīs the end of the time for the intention of the
  obligatory fasts of Ramaḍān; according to a number of Khwarazmian Ḥanafī jurists also the
  beginning of the reprehensible time al-istiwāʾ.
- PDF 247, Eq. 6.52: calculated from al-imsāk and al-maghrib.

Talip: "If it is *really* only the middle of the day, leave it out. We already have that."

Built: `ETimeType.DuhaDahwaKubra` is removed with its row on the main page. This removes the last
new time type of D-009. The calculator still computes the phenomenon (`EAcarogluTime.DahwaKubra`),
because it is one of the 17 columns the calculation is validated against; no time of the app
shows it.

Remark (Claude): what the app has is `DuhaHalfOfDay` = `FajrStart` + (`AsrEnd` − `FajrStart`) / 2,
derived from the configured times. It equals the dissertation's value only when `FajrStart` is
al-imsāk (extreme "earliest", D-026) and `AsrEnd` is al-maghrib of this provider. With the default
(`FajrStart` = al-ṣubḥ) it is the opposite extreme of the dissertation's time (D-023), which is
somewhat later.

## D-029 Two extreme options, the dissertation's one marked as default (Talip, 2026-12-02)

Talip: the picker of the extreme time (D-024) should not have three options ("as in the
dissertation", "earliest", "latest"), only two, one of them marked in brackets.

Built (settings page only): the picker shows "earliest" and "latest". The one the dissertation
chooses for the time carries the mark "(default)" and stores `AsInDissertation`; the other one
stores its explicit value. A stored explicit value that equals the dissertation's choice is shown
as the marked option. Nothing changes in the calculation or in stored configurations.

The word of the mark ("default" / "Standard") is Claude's choice; Talip named "(Preferred)" as an
example.

Also (Talip): the setting "nearest place" is indented below the method for absent times, and the
latitude below the nearest place, each with a mark, because they only exist through the choice
above them. The asterisk of the sub time "Half" on the main page is removed; no reason for it was
found in the code, the notes or the history.

## D-030 Third aqrab al-bilād method: always the time span (Talip, 2026-12-02)

Talip asked why there are only two aqrab al-bilād options and named a third: without the ratio,
unless that leads to times after the local fajr, then with the ratio. Looked up:

- PDF 136 (the author's report about Ibn Ḥajar al-Haytamī, footnotes 255-257): the aqrab al-bilād
  method "is only to be used as long as it does not yield times later than the break of dawn";
  if it does, "one should switch to the aqrab al-bilād bi-l-nisba method".
- PDF 140 (summary 3.2.4, corrected): "According to some scholars, the aqrab al-bilād bi-l-nisba
  method must only be employed if the aqrab al-bilād method yields times for the night prayer
  that are later than the break of dawn, or astronomical midnight. Others consider it to be
  applicable at all times."
- PDF 138 (the author's report about the Mālikī al-ʿAdawī, footnote 279): "he does not object to
  the artificial time of the night prayer being later than the break of dawn". Objected to by
  al-Ṣāwī (footnote 280): "according to the Shāfiʿīs, it is indispensable that the night prayer
  is performed prior to the break of dawn".

The rule Talip named is what `AqrabAlBilad` already does (D-018); only its label did not say so.
What was missing is the bare time span without the switch. Talip: "the third option as well".

Built:

- New `EAcarogluHighLatitudeMethod.AqrabAlBiladAlways`: the bare time span, also when it ends
  after the next al-imsāk. `IshaStart` can then lie after `IshaEnd`; nothing corrects that.
- Labels: "bi-n-nisba (always ratio)", "(time span; ratio if after fajr)", "(always time span)".

Still Claude's own, unchanged (provenance): the switch of `AqrabAlBilad` compares with al-imsāk
(the earliest dawn) and happens from five minutes before it; "or astronomical midnight" of the
summary is not implemented.

These are the author's reports of the scholars' positions, not checked against their works.

## D-031 `FajrKaraha` from an altitude of the user's choice (Talip, 2026-12-03)

The dissertation has no phenomenon for `FajrKaraha` (D-014), so the provider did not support it.
Talip asked whether it can be calculated "indirectly" like the other sources do, i.e. as the time
of a sun altitude that is chosen in the settings, and said yes to a degree field with -4° as the
default.

Built:

- `AcarogluCalculationConfiguration.Degree` (default -4.0). Only `FajrKaraha` uses it.
- The settings show a picker "Degree" for `FajrKaraha` with the altitudes the app offers for this
  time with the other sources (-3.5° to -10° in steps of 0.5°).
- `EAcarogluTime.MorningDegree`: the time before the meridian passage at which the sun has that
  altitude, found with the dissertation's way of calculating the time of an altitude (section 4.2),
  including both extreme times within the place.

Not from the dissertation, so that nobody takes it for Acaroğlu's:

- The altitude itself. -4° is the value the app's default profile already uses for this time with
  Muwaqqit (`ProfileService`, with the remark "keine Erfahrung"). TALIP (the default), no source.
- The corrections from the apparent to the geometric altitude: the ones Table 6.1 names for
  al-isfār (radius of the solar disk only), because that is the phenomenon nearest to it. CLAUDE.
  With -10° the time is therefore exactly al-isfār (test).
- The extreme: the latest time within the place by default, like the other beginnings of the
  morning. CLAUDE.

## D-032 Qibla time (Talip, 2026-12-03)

Talip: "ja, qibla time auch". This closes the last open part of Q-16.

From the dissertation (PDF 190-191, read from the rendered pages):

- The Qibla time is "the moment the sun stands exactly in direction of the Kaaba"; "strictly
  speaking, this time does not represent a prayer time" (PDF 190).
- Kaaba at 21° 25′ 21.0″ N, 39° 49′ 34.3″ E (Eq. 5.19).
- Direction from the spherical law of cotangents (Eq. 5.18, solved in Eq. 5.20).
- Altitude of the sun in that direction: Eq. 5.21 and 5.23; then "the algorithm presented in
  Section 4.2 can be employed to calculate the Qibla time" (PDF 191).
- "For the reference location's coordinates we suggest to use the centre of the respective city's
  polygon." The declination is iterated at the time itself (PDF 191).
- "In some regions the sun can be below the horizon upon reaching the azimuth a_qibla. In such
  cases, one must add n multiples of 90° to a_qibla"; the user then turns n × 90° to the left
  (PDF 191).

Ours (CLAUDE, to be confirmed):

- The direction is calculated with the arctangent of two arguments instead of Eq. 5.20 as
  printed, which is only right in a part of the world (F-13). Same value in Europe.
- Eq. 5.21 leaves two angles (acute, obtuse). The acute one is used; the obtuse one only if the
  acute one does not lead back to the direction, which can only happen between the tropics. A
  time is only returned if the sun really stands in the direction then (0.01°).
- The centre is the middle of the outermost coordinates. The polygon itself is not stored.
- No tamkīn corrections: the direction of the sun does not depend on refraction or on the height
  of the observer, and the dissertation names none for this time (it is not in Table 6.1).
- Rounding to the nearest minute. The rule of section 4.2.2 (latest up, earliest down) is for
  beginnings and ends; the dissertation prints no Qibla time anywhere, so nothing to compare with.
- One time for the place, no earliest and latest one: the settings hide the extreme time and the
  method for absent times for it.
- **Not built:** the n × 90°. Where the sun is not above the horizon (geometric altitude of its
  centre not above 0°) in the direction of the Kaaba, there is no Qibla time on that day. The app
  has no way to tell the user to turn by 90°. In Berlin there is a time on every day of the year
  (test); e.g. New York has none in winter (test).
- A place south of the equator is calculated mirrored (as everything else, Q-14), not checked
  against anything.

Not validated against the dissertation: it prints no Qibla time and no Qibla direction for any
place. The tests check the result against itself only: the direction of the sun at the returned
time, calculated from its hour angle, is the direction of the Kaaba.

## D-033 No shadow length setting: `AsrStart` is always mithl (Talip, 2026-12-04)

Talip: for `AsrStart` there must be no choice between mithl and mithlayn, "because there already
is an option and a display of its own for mithlayn. `AsrStart` shall always be mithl."

Built:

- `EAcarogluShadowLength` and `AcarogluCalculationConfiguration.ShadowLength` (D-027) are removed,
  with their picker. `AsrStart` is always al-ʿaṣr al-awwal; al-ʿaṣr al-thānī is `AsrMithlayn` only.
- `DhuhrEnd` follows `AsrStart` (always al-ʿaṣr al-awwal). CLAUDE: Talip named `AsrStart` only;
  the two had shared the setting, and no other source of the app lets the end of the midday prayer
  differ from the beginning of the afternoon prayer.

Consequence: a configuration saved with mithlayn for `DhuhrEnd` / `AsrStart` shows the mithl time
now. Only devices with a build of this feature branch are affected.

## D-034 Compact time configuration overview (Talip, 2026-12-04)

Talip: the overview "Time configuration" must not list every setting of an Acaroğlu time, only
what the other sources show too, and as exceptions the time within the place and, for the night
prayer, the twilight. "Compact."

Built: an Acaroğlu time shows the twilight (`MaghribEnd`, `IshaStart` only), the altitude
(`FajrKaraha` only, as the other sources show their degree) and the time within the place (all
but `QiblaTime`, which has none). The version of the algorithm, the method for absent times and
the nearest place are no longer listed there. That `MaghribEnd` shows the twilight like
`IshaStart` is CLAUDE's reading of "for the night prayer": both times share that setting.
