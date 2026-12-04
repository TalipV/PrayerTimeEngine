# Open questions

Two kinds: **source** (the dissertation is unclear or contradicts itself; the prototype against
Appendix B should settle it) and **Talip** (a decision is needed). When a question is settled,
move the answer into [decisions.md](decisions.md) and mark it here as closed, with the D-number.

## Source

### Q-01 Altitude of al-ṣubḥ: −18° or −18° + α_r? (closed: −18°, see findings F-05)

Table 6.1 applies only α_π to al-ṣubḥ and Table 6.2 gives h = −18.00°. Eq. 6.14 (PDF 241) reads
`h_subh = −18° + α_r` (≈ −17.73°). The two differ by about 2 minutes in Berlin.
Plan: compute both, compare with the t_subh column of Table B.1.

### Q-02 al-istiwāʾ / al-ẓuhr: h = 40.00° in Table 6.2 (closed: ϕ_min, see findings F-01 and F-03)

Eq. 5.4-5.5 give h_max(ϕ_max, δ_t) − 1′ ≈ 39.66° for 16 September 2024; Table 6.2 prints 40.00°
and ϕ_i = min. The printed hour angles (1.63°, 1.47°) match a 1′ drop below h_max at one single
latitude. Plan: implement "1′ below the maximum altitude at the latitude used for the hour
angle", compare the t_istiwa and t_z columns of Table B.1 for the whole year.

### Q-03 Which coordinates define h_min in the zone conditions? (closed: those of the phenomenon itself, see findings F-04)

Eq. 6.3-6.22 use the day's minimum altitude h_min without saying for which latitude and
longitude, except Eq. 6.17 (ϕ_min, θ_min). Plan: try ϕ_min (lowest minimum, twilight disappears
"somewhere in the city") and ϕ_max against the switch dates of Table B.1 (first and last
asterisk, first and last day with t_imsak at astronomical midnight).

### Q-04 Times "at the reference latitude" (open; inʿikās al-fuṣūl reproduced only within two minutes, see findings F-07)

For Eq. 6.24 and 6.29 it is not stated which longitude, tamkīn corrections and rounding the
reference times use. Plan: use the city's own longitudes and corrections and change only the
latitude (aqrab al-bilād) or the sign of δ (inʿikās al-fuṣūl); test the asterisked times of
Table B.1 with inʿikās al-fuṣūl.

### Q-05 Solar radius for years other than 2024 (open)

α_r^max = 976.42″ and α_r^min ≈ 15.73′ are derived from R_min and R_max **of 2024** ("we use this
value for the year 2024"). For other years the perihelion and aphelion distances differ in the
sixth decimal, i.e. by a few milliarcseconds. Plan: keep the 2024 constants for all years (no
visible effect) and say so in the code.

### Q-10 Unit and definition of the corrected Table 4.1 (closed: arcseconds, see findings F-08)

The corrected coefficients are much smaller than the dissertation's (e.g. a^δ_1 = 0.035465
against −0.516111904156 arcsec) and the sign pattern differs. The errata show the table only as
an image. To do: read the caption in `Vakar - Inarah - Corrections to the first edition.pdf`,
page 4. Effect on results: at most a fraction of a second either way.

### Q-11 Clock time and ΔT (open; see findings F-08 for what the corrected table implies)

The dissertation uses JDE and never converts TT to UT; ΔT ≈ 69 s in 2024. If the clock time is
fed in as JDE, the ephemeris is evaluated 69 s late, which moves the sun by about 0.05″ in δ and
shifts transit by milliseconds only. Confirmed by the worked examples or not: to be checked in
the prototype. (ΔT itself is postponed, D-006.)

### Q-13 Aberration series typed from memory (open)

The coefficients of the variation of the sun's longitude (Eq. 4.37; Meeus, *Astronomical
Algorithms*, p. 168) in `SolarEphemeris.s_longitudeVariation` were written down from memory, not
copied from the book. The result agrees with the dissertation's printed E and δ to 0.01 s and
0.02″, and a wrong minor term would change the aberration by less than 0.001″, but the table must
be compared with the book once.

### Q-14 Very high latitudes and the southern hemisphere (open)

See D-013: section 6.1.3 and Eq. 6.32 to 6.36 are not implemented; the southern hemisphere is
mirrored without reference data.

### Q-15 Things built but not tried on a device or against the real service (open)

- ~~The LocationIQ outline call has only run against a substitute.~~ Tried against the real service, D-019.
- The settings page of the new provider compiles for Android but has not been looked at on a
  device (the rows Imsak and Shafaq abyad were removed by D-026, the row Dahwa kubra by D-028; the
  twilight and shadow length pickers have not been looked at on a device either).
- Places saved before this change have no location data for the new provider until the place is
  set again; the app then reports the missing location data as it does for the other providers.

## Talip

### Q-06 Plain aqrab al-bilād has no formulas (closed: implemented and configurable, D-018)

D-003 makes plain aqrab al-bilād selectable. Chapter 6 only works out the bi-n-nisba variant.
Proposal: `t_i = t_m + [t_i(ϕ_ref) − t_m(ϕ_ref)]`, i.e. Eq. 6.24 without the ratio factor; if the
result is not before the next al-imsāk, the time counts as not computable. Needs Talip's OK, or
a source from chapter 3 (PDF 91-146), which has not been read yet.

### Q-07 Heights are only semi-automatic in the source (closed: D-010)

The author determines the urbanisation profile by hand, because the automatic rule (highest
point in the polygon, lowest point within the horizon circle) gives absurd values for places
with unpopulated high ground (PDF 174-175). The app cannot do that by hand. Options:
(a) automatic rule as is, with the result shown and editable per place;
(b) automatic rule with a cap on r_loc;
(c) heights entered by hand only.
Proposal: (a). r_loc changes al-imsāk, al-maghrib and al-ʿishāʾ only (Table 6.1).

### Q-08 New `ETimeType` values and the mapping per school (closed in principle: D-009; UI placement open)

The 17 times against today's `ETimeType`:

| Dissertation | Existing `ETimeType` | Remark |
|---|---|---|
| al-imsāk | – | new; today `FajrStart` is both fast and prayer |
| al-ṣubḥ | `FajrStart` | |
| al-isfār | `FajrGhalas` | meaning differs per school; `FajrKaraha` is an altitude of the user's choice (D-031) |
| al-shurūq | `FajrEnd` | |
| al-ishrāq | `DuhaStart` | |
| al-ḍaḥwat al-kubrā | – | no own time (D-028); `DuhaHalfOfDay` is the same principle from the configured times |
| al-istiwāʾ | `DuhaEnd` | today a configurable simple type |
| al-ẓuhr | `DhuhrStart` | |
| al-ʿaṣr al-awwal | `AsrStart` (= `DhuhrEnd`) | Ḥanafī: al-thānī |
| al-ʿaṣr al-thānī | `AsrMithlayn` | |
| al-iṣfirār | `AsrKaraha` | |
| al-maghrib | `MaghribStart` (= `AsrEnd`) | |
| ishtibāk al-nujūm | `MaghribIshtibak` | |
| al-ʿishāʾ al-awwal | `IshaStart` (= `MaghribEnd`) | Ḥanafī (Abū Ḥanīfa): al-thānī |
| al-ʿishāʾ al-thānī | – | new, or `IshaStart` depending on school |
| thuluth al-layl | `IshaFirstThird` | today a `SimpleTimeType` computed by the app |
| niṣf al-layl | `IshaMidnight` | today a `SimpleTimeType` computed by the app |

Questions: names of the new members; whether al-imsāk gets its own row in the UI; whether the
app's own `IshaFirstThird` / `IshaMidnight` / `DuhaHalfOfDay` stay computed by the app or come
from the provider (the dissertation defines the night as maghrib to imsāk of the next day).

### Q-09 Earliest sunrise as extra information (calculation done: D-023; display open)

The author wants the difference between earliest and latest sunrise shown (PDF 181). Not one of
the 17 columns. In scope or later?

2026-12-01: the earliest sunrise is calculated now ([opposite-extremes.md](opposite-extremes.md),
3.3) and can be chosen for `FajrEnd`. Showing the difference next to the latest sunrise, or the
counter that changes its colour, is not built.

### Q-18 The other extreme has no reference values (open)

Everything in [opposite-extremes.md](opposite-extremes.md) that is marked **[own]** is our
derivation and cannot be checked against the dissertation. Worth asking the author:

- Is the mirror of Eq. 5.89 / 5.90 (ϕ_min, larger δ_t, radii swapped) his earliest al-ʿaṣr?
- Would he take h_m^max of Eq. 6.33 (α_R^min = 0.234°, α_r^min) for an earliest al-maghrib, or
  the mean refraction?
- Is there an upper bound for the disappearance of the red and the white twilight, as 18° is for
  the break of dawn?
- What is the latest al-istiwāʾ and the earliest al-ẓuhr in his sense?

### Q-12 VSOP87D and IAU 1980 coefficient data (closed: D-008)

The algorithm needs the full VSOP87D series for the Earth (2425 terms, IMCCE / VizieR catalogue
VI/81) and the 106 IAU 1980 nutation terms. Both are public data files that must be downloaded
and turned into a C# data table. Needs Talip's OK for the download, and a decision whether the
full series or Meeus's truncated one is used (difference: below one arcsecond).

### Q-16 Mapping of the app's times, to be confirmed (closed: Talip has no objection, D-018; Qibla time built, D-032; al-istiwāʾ still open)

D-014 contains two assignments of our own that Talip should confirm or change: `FajrGhalas` →
al-isfār and `IshaEnd` → al-imsāk of the following day. Also open: whether al-istiwāʾ should get
a time of its own, and whether the Qibla time (Eq. 5.18 to 5.23) is wanted from this provider.

### Q-17 Editing the heights in the app (open TODO, confirmed by Talip in D-018)

D-010 wants r_max and r_top shown and editable per place. They are shown in the profile overview
text; an editor is not built. Where should it live (place page, settings)?
