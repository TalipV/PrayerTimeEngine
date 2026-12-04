# Specification: prayer time algorithm after Acaroğlu

Status: **read from the page images on 2026-12-01 and checked with the prototype against Table 6.2 and Table B.1.** Where the prototype showed that the printed text is wrong or incomplete, [findings.md](findings.md) says so and **the findings take precedence** over this file (F-01 Berlin's ϕ_min, F-02 rounding of al-shurūq, F-03 latitude of al-istiwāʾ / al-ẓuhr, F-04 latitude of h_min, F-05 al-ṣubḥ, F-06 details).
Every formula below was read from a rendered PDF page, not from the text layer. "PDF n" is the
PDF page; equation numbers are the dissertation's. Our own readings and assumptions are marked
**[reading]**; contradictions inside the source are marked **[unclear]** and listed in
[open-questions.md](open-questions.md).

Symbols: ϕ latitude, θ longitude (east positive), ζ UTC offset in hours, δ declination, α right
ascension, E equation of time, τ hour angle, h geometric altitude (centre of the sun, geocentric
horizon, no atmosphere), h̄ apparent altitude (**upper limb**, as seen), t0 upper transit, t̃0
lower transit.

## 1. Standard algorithm (4.1, PDF 149-160)

Hour angle of an altitude (Eq. 4.10, PDF 152):

    τ(h, ϕ, δ) = arccos( (sin h − sin ϕ sin δ) / (cos ϕ cos δ) )

Transit (Eq. 4.12, PDF 153), with τ̇ the rotation rate (nominal 15°/h, Eq. 4.4):

    t0 = 12:00:00 − E + (ζ·15° − θ) / τ̇

Time of an altitude (Eq. 4.13): `t±(h) = t0 ± τ(h, ϕ, δ) / τ̇`, minus before and plus after transit.

Azimuth from north, eastward (Eq. 4.19, PDF 155):

    a(τ, ϕ, δ) = arctan( sin τ / (cos τ sin ϕ − tan δ cos ϕ) )

### 1.1 Ephemeris (PDF 155-160)

1. Earth's heliocentric L, B (rad) and R (AU) from **VSOP87D**, full series, 2425 terms
   (Eq. 4.20-4.26), with μ = (JDE − 2451545) / 365250 (Eq. 4.23).
2. FK5 conversion (Eq. 4.27-4.29), ξ = 10 μ (Julian centuries):
   `ℓ = L + 180° − 1.397° ξ − 0.00031° ξ²`,
   `λ̃ = L + 180° − 0.09033″`, `β = −B + 0.03916″ (cos ℓ − sin ℓ)`.
3. Nutation in longitude Δψ and obliquity Δε from the **IAU 1980** series, 106 terms
   (Eq. 4.30, 4.41), arguments M′, M, F, D, Ω from Eq. 4.31-4.35.
4. Aberration (Eq. 4.36-4.37): `Δκ = −0.005775518 R δλ`, δλ from Meeus's series (Astronomical
   Algorithms p. 168).
5. Apparent longitude (Eq. 4.38): `λ = λ̃ + Δψ + Δκ`.
6. True obliquity `ε = ε̄ + Δε` (Eq. 4.39), mean obliquity from Laskar's polynomial in
   η = μ/10 (Eq. 4.40):
   `ε̄ = (84381.448 − 4680.93 η − 1.55 η² + 1999.25 η³ − 51.38 η⁴ − 249.67 η⁵ − 39.05 η⁶ + 7.12 η⁷ + 27.87 η⁸ + 5.79 η⁹ + 2.45 η¹⁰) / 3600` degrees.
7. Equatorial coordinates (Eq. 4.17-4.18):
   `α = arctan( (sin λ cos ε − tan β sin ε) / cos λ )`,
   `δ = arcsin( sin β cos ε + cos β sin ε sin λ )`.
8. Equation of time (Eq. 4.42-4.43): `E = L̄ − 0.0057183° − α + Δψ cos ε`, with
   `L̄ = 280.4664567° + 360007.6982779° μ + 0.03032028° μ² + μ³/49931 − μ⁴/15300 − μ⁵/2000000`.
   L̄ and α must lie in the same quadrant; 4 min per degree.
9. **Fourier correction towards DE440** (Eq. 4.45-4.48, PDF 159-160):
   `Δf_fit(t) = a0 + Σ_{k=1..n} [ a_k cos(2πk t / T) + b_k sin(2πk t / T) ]`, f ∈ {δ, α}, t = JDE,
   T = 365.2421896698 (tropical year, Eq. 4.46); `δ = δ_VSOP87 + Δδ_fit`, `α = α_VSOP87 + Δα_fit`.
   The corrected α also enters E.

Table 4.1 exists in two versions (decision D-005, both selectable):

| | Dissertation (PDF 160) | Corrected (errata) |
|---|---|---|
| n | 5 | 4 |
| unit | arcsec (stated) | **[unclear]** not stated in our notes; check the errata image |
| size of Δδ | up to ≈ 1 arcsec | — |

Dissertation coefficients (arcsec), k = 0..5:

| k | a^δ | b^δ | a^α | b^α |
|---|---|---|---|---|
| 0 | 0.000576470783 | 0 | 2.746906040612 | 0 |
| 1 | −0.516111904156 | 0.966902481126 | 0.065535781516 | 0.065329241142 |
| 2 | −0.034705370391 | 0.011731113591 | 0.128838960620 | 0.194860014411 |
| 3 | −0.024115430859 | 0.001381039152 | −0.001978850347 | 0.011172090298 |
| 4 | −0.001197975947 | −0.000953626120 | −0.004263143754 | 0.009373057851 |
| 5 | −0.000479588532 | −0.000656405505 | −0.000760031933 | 0.000389528526 |

Corrected coefficients as given in the handoff (to be checked against the errata image):

| k | a^δ | b^δ | a^α | b^α |
|---|---|---|---|---|
| 0 | 0.000560 | 0 | −0.100156 | 0 |
| 1 | 0.035465 | −0.048776 | −0.001125 | 0.003063 |
| 2 | 0.000899 | −0.000849 | −0.005933 | −0.011505 |
| 3 | 0.001458 | −0.000209 | −0.000191 | −0.000416 |
| 4 | 0.000112 | 0.000094 | 0.000219 | −0.000670 |

**[reading]** The whole Fourier correction is at most about 3 arcsec in α, i.e. about 0.2 s of
time, far below the one-minute result. It can only change a result when a time lies within a
fraction of a second of a full minute. The same holds for the difference between the full
VSOP87D series and a truncated one.

**[reading]** The dissertation does not convert between TT (JDE) and UT; the author announces a
ΔT discussion only for the second edition (D-006). We therefore treat the clock time as JDE
without ΔT, as he apparently did. To be confirmed by the worked examples.

### 1.2 Worked example without tamkīn (PDF 153)

Istanbul (ϕ, θ) = (41°, 29°), 21 June 2024, δ = 23.44°, E = −00:01:48, ζ = +3:
t0 = 13:05:48, τ(20°) = 83.28°, t−(20°) = 07:32:41, t+(20°) = 18:38:55. The errata lower each of
these times by one second (13:05:47, 07:32:40, 18:38:54, E = −00:01:47).

## 2. Tamkīn corrections (4.2, PDF 160-181)

Master relation between apparent (upper limb) and geometric altitude (Eq. 4.90, PDF 172):

    h = h̄ + α_π − α_h − α_r − α_R + α_d

Not every correction applies to every phenomenon; see section 4.

### 2.1 Parallax α_π (Eq. 4.49-4.54, PDF 161)

    α_π = arcsin( ρ · sin π · cos h ),   π = 8.794″ / R
    ρ   = ( cos u + (r_top / a) cos ϕ ) / cos ϕ′
    ϕ′  = arctan( (b²/a²) tan ϕ ),   u = arctan( (b/a) tan ϕ )
    a = 6378.137 km, b = 6356.752 km

The dissertation prints "a = 6378.137 m"; the unit is evidently km **[reading]**. α_π depends on
h; the dissertation evaluates it once with π̃ = 8.794″ in h instead of iterating (Eq. 6.41-6.43).

### 2.2 Height correction α_h and dipped-horizon refraction α_d (PDF 162, 169-170)

    α_h = arccos( r_E / (r_E + r_loc) )                      (4.57)
    r_E(ϕ) = sqrt( (a⁴cos²ϕ + b⁴sin²ϕ) / (a²cos²ϕ + b²sin²ϕ) )   (4.58)
    α_h − α_d = 1.76′ · sqrt(r_loc / 1 m)                    (4.74)
    α_h ≈ 1.93′ · sqrt(r_loc / 1 m)   (r_E = 6371 km)        (4.75)
    α_d = 0.17′ · sqrt(r_loc / 1 m)                          (4.76)
    d_hor = 3.83 km · sqrt(r_loc / 1 m)                      (4.77)

Heights: r_max = highest elevation inside the city polygon; r_top = **lowest elevation within a
circle of radius d_hor** around the point of r_max; r_loc = r_max − r_top (PDF 170, 173).
Iteration (PDF 173): start with d_hor from r_max, find r_top and r_loc, recompute d_hor from
r_loc, repeat until r_loc no longer changes.

Berlin (PDF 173-174): r_max = 118 m at (52° 29′ 51.55″ N, 13° 14′ 25.49″ E), d_hor ≈ 41.60 km,
r_top = 0 m, r_loc = 118 m; α_π ≈ 8.73″, α_h ≈ 0.35°, α_d ≈ 0.03° (Eq. 4.96-4.102).

Caveat of the author (PDF 173-175): the procedure is "highly idealising". Disconnected polygons
(Hamburg) and unpopulated high ground (Baden-Baden: r_loc ≈ 900 m against ≈ 430 m for populated
areas) give absurd results; his own implementation is **semi-automated**, the urbanisation
profile is determined by hand from satellite images. See open question Q-07.

### 2.3 Solar disk radius α_r (PDF 163-164, 190)

    α_r^IAU = 959.63″                        (4.59)
    α_r^exp = 960.12″ at R = 1 AU            (4.60)
    α_r^max = 976.42″ = 16′ 16.42″           (4.61)   = α_r^exp / R_min(2024), R_min = 0.9833070 AU
    α_r^min = α_r^IAU / R_max ≈ 15.73′       (5.17)   R_max(2024) = 1.01675 AU

α_r^max is used everywhere except inside the tangent of the ʿaṣr formula (section 3.3), where
α_r^min is used. "In our subsequent calculations, we use this value for the year 2024."
**[unclear]** whether other years need their own R_min / R_max: Q-05.

### 2.4 Atmospheric refraction α_R (PDF 167-169, 179)

    α_R(h) = 1.02° / ( 60 · tan( h + 10.3° / (h + 5.11°) ) )     for h ≳ 5°   (4.71)
    α_R    = 1°                                                    for h < 5°   (4.73)

No pressure/temperature factor is applied (Eq. 4.72 is mentioned, not used).
**[reading]** Table 6.2 gives α_R = 0.16° for al-ishrāq (h̄ = 5°, h = 4.57°). Eq. 4.71 gives
0.161° at 5° and 0.172° at 4.57°, so the formula is evaluated at the **apparent** altitude h̄,
and h̄ = 5° counts as "not below 5°". To be confirmed by the prototype.

### 2.5 Extent of the city (PDF 164-166, 180)

Inputs: ϕ_min, ϕ_max, θ_min (westernmost), θ_max (easternmost). For a single point min = max.

- Latest time t_max: θ_min. Earliest time t_min: θ_max.
- Latitude: the one that gives the **larger** hour angle for (t_max, post meridiem) and
  (t_min, ante meridiem); the one that gives the **smaller** hour angle for (t_max, ante
  meridiem) and (t_min, post meridiem).
- Which latitude gives the larger hour angle follows from the sign of
  `f(ϕ; δ, h) = sin δ − sin ϕ sin h` (Eq. 4.64): f > 0 means larger ϕ gives larger τ. The
  dissertation's case analysis (Eq. 4.65-4.70) is equivalent to evaluating f. **[reading]** An
  implementation may simply compute τ for both latitudes and take the larger or smaller one.

Table 4.2 (PDF 180), which extreme time per phenomenon:

| Phenomenon | Occurrence | Time | Rounding |
|---|---|---|---|
| al-imsāk | ante | t_min | down |
| al-ṣubḥ | ante | t_max | up |
| al-isfār | ante | t_max | up |
| al-shurūq | ante | t_max | up as stated; **down in the tables, finding F-02** |
| al-ishrāq | ante | t_max | up |
| al-ḍaḥwat al-kubrā | ante | t_min | down |
| al-istiwāʾ | ante | t_min | down |
| al-ẓuhr | post | t_max | up |
| al-ʿaṣr al-awwal | post | t_max | up |
| al-ʿaṣr al-thānī | post | t_max | up |
| al-iṣfirār | post | t_min | down |
| al-maghrib | post | t_max | up |
| ishtibāk al-nujūm | post | t_min | down |
| al-shafaq al-aḥmar (ʿishāʾ 1) | post | t_max | up |
| al-shafaq al-abyaḍ (ʿishāʾ 2) | post | t_max | up |
| thuluth al-layl | post | t_min | down |
| niṣf al-layl | post | t_min | down |

Rounding (PDF 176): "for latest times t_max it is necessary to round up every started minute,
while earliest times t_min must be rounded down to a minute."

The author also asks for the **difference between earliest and latest sunrise** to be shown as
extra information (PDF 181), and suggests a counter that changes colour after the earliest
sunrise. Not in scope yet: Q-09.

The extreme that this table does **not** name is calculated as well since D-023. It is only
partly the dissertation's algorithm: [opposite-extremes.md](opposite-extremes.md).

### 2.6 Inconstancy of δ, E and τ̇ (4.2.1.3, PDF 170-172)

Lower transit (Eq. 4.80): `t̃0(t, τ̇) = 00:00:00 − E(t) + (ζ·15° − θ) / τ̇`.

Rate of the date (Eq. 4.81): `τ̇_date = 360° / ( 24 h + t̃0(t′, τ̇) − t̃0(t, τ̇) )`, where t belongs
to the day itself and t′ to the following day. Iteration (Eq. 4.82-4.86): start with
t = t′ = 00:00:00 (UTC+ζ), τ̇ = 15°/h; then t ← t̃0(t, τ̇), t′ ← t̃0(t′, τ̇), τ̇ ← τ̇_date(t, t′, τ̇);
stop when the change of (t′ − t) is below 1 ms (Eq. 4.83).

Transit (Eq. 4.87-4.88): t ← t0(E(t)) starting at 00:00:00 (UTC+ζ), until the change is below 1 ms.

Altitude time (Eq. 4.79, 4.89): `t(h) = t0(E(t0), τ̇_date, θ) ± τ(h, δ(t(h)), ϕ) / τ̇_date`, iterated
on δ(t) until the change is below 1 ms. Note: E is taken at t0, δ at the time itself.

Berlin, 16 September 2024 (PDF 175-176), a test of this section:
τ̇_date = (15° + 13.46″)/h; t0(θ_min) = 13:02:19.59 (UTC+2), E(t0) = 00:05:19.09;
h_m = −1.59°, ϕ_max, τ(h_m) = 95° 34′ 56.44″, δ(h_m) = 2° 15′ 05.83″, t_m = 19:24:33.64 → 19:25.

## 3. Altitudes of the phenomena (chapter 5, PDF 187-237)

| Phenomenon | Altitude | Kind | Source |
|---|---|---|---|
| al-imsāk (al-fajr al-ṣādiq, fast) | h̄ = −19° | apparent | Eq. 5.95, PDF 236 |
| al-ṣubḥ (morning prayer) | 18° depression | see 3.1 | PDF 236, Eq. 6.14 |
| al-isfār | −10° | "geometric" | Eq. 5.93 |
| al-shurūq | h̄ = 0°, α_R = 1° | apparent | Eq. 5.24, 5.91 |
| al-ishrāq | h̄ = 5° | apparent | Eq. 5.25, 5.92 |
| al-istiwāʾ | h_max(ϕ_max, δ_t(θ_max)) − 1′ | geometric | Eq. 5.4, 5.87 |
| al-ẓuhr (al-zawāl) | h_max(ϕ_max, δ_t(θ_min)) − 1′ | geometric | Eq. 5.5, 5.88 |
| al-ʿaṣr al-awwal | Eq. 5.89 | apparent | PDF 236 |
| al-ʿaṣr al-thānī | Eq. 5.90 | apparent | PDF 236 |
| al-iṣfirār | h̄ = 5° | apparent | Eq. 5.92 |
| al-maghrib | h̄ = 0°, α_R = 1° | apparent | Eq. 5.24, 5.91 |
| ishtibāk al-nujūm | −10° | "geometric" | Eq. 5.93 |
| al-shafaq al-aḥmar (ʿishāʾ 1) | h̄ = −17° | apparent | Eq. 5.94 |
| al-shafaq al-abyaḍ (ʿishāʾ 2) | h̄ = −19° | apparent | Eq. 5.96 |

### 3.1 al-ṣubḥ

"We come to the conclusion to utilise the altitude h_f = −19° for al-imsāk and use a depression
of 18 degrees for al-ṣubḥ" (PDF 236). Table 6.1 applies only α_π to al-ṣubḥ, and Table 6.2 gives
h = −18.00°. Eq. 6.14 (PDF 241) however reads `h_subh = −18° + α_r`. **[unclear]** Q-01.

### 3.2 al-istiwāʾ and al-ẓuhr (PDF 187-188)

    h_istiwa = h_max(ϕ_max, δ_t(θ_max)) − 1′,  t_istiwa = t0(θ_max) − τ_istiwa / τ̇_date   (5.4, 5.6)
    h_z      = h_max(ϕ_max, δ_t(θ_min)) − 1′,  t_z      = t0(θ_min) + τ_z / τ̇_date        (5.5, 5.7)

with h_max = 90° − ϕ + δ (Eq. 4.2) and δ_t the declination at transit. One arcminute is the
resolution of the human eye. Two alternatives are described and **not** used: the Mālikī limb
definition by azimuth (Eq. 5.1-5.3) and the Ottoman convention t0 ∓ Δt_tot (Eq. 5.8-5.9).

**[unclear]** Table 6.2 lists h = 40.00° and ϕ_i = min for both, with τ = 1.63° and 1.47°. Our
check: with δ_t ≈ 2.36°, h_max(ϕ_max) − 1′ ≈ 39.66° and h_max(ϕ_min) − 1′ ≈ 39.83°, neither is
40.00°. The hour angles 1.63° / 1.47° are reproduced by a drop of exactly 1′ below h_max **at
one and the same latitude** with δ changing during the passage (we get 1.63° and 1.48°). Q-02.

### 3.3 al-ʿaṣr (PDF 189-190, 236)

    h̄_a     = arctan( 1 / (1 + tan(ϕ_max − δ_t(θ) − α_r^min)) ) − α_r^max      (5.89)
    h̄_a^(2) = arctan( 1 / (2 + tan(ϕ_max − δ_t(θ) − α_r^min)) ) − α_r^max      (5.90)

ϕ_max always. δ_t(θ): the smaller of δ_t(θ_min) and δ_t(θ_max); δ_t(θ_min) is the smaller one
between the summer and the winter solstice, δ_t(θ_max) otherwise (PDF 190). These altitudes
already refer to the upper limb, so α_r, α_h and α_d are **not** applied when going to the
geometric altitude; α_π and α_R are.

Check (16 September 2024): h̄_a ≈ 24.23°, + α_π − α_R(0.04°) = 24.19°, as in Table 6.2.

### 3.4 Qibla time (PDF 190-191)

Kaaba (ϕ_K, θ_K) = (21° 25′ 21.0″ N, 39° 49′ 34.3″ E) (Eq. 5.19).

    a_qibla = 180° + arctan( sin Δθ / (tan ϕ_K cos ϕ − sin ϕ cos Δθ) ),  Δθ = θ_K − θ    (5.20)
    σ = arcsin( sin a · cos ϕ / cos δ )                                                    (5.21)
    h = arcsin( (sin ϕ sin δ − cos ϕ cos δ cos a cos σ) / (1 − cos ϕ cos δ sin a sin σ) )  (5.23)

Reference point: the centre of the city's polygon. δ iterated at the time itself. If the sun is
below the horizon at a_qibla, add n × 90° to a_qibla (the user then turns n × 90° to the left).
Not one of the 17 columns of Table B.1; the app has `ETimeType.QiblaTime`.

Implemented (D-032). Eq. 5.20 as printed is only right where its denominator is negative (F-13);
the n × 90° are not built.

### 3.5 Derived times (PDF 247)

    t_dahwa   = t_imsak + (t_m − t_imsak) / 2            (6.52)
    t_thuluth = t_m + (t_imsak^{d+1} − t_m) / 3          (6.53)
    t_nisf    = t_m + (t_imsak^{d+1} − t_m) / 2          (6.54)

**[reading]** They are computed from the **unrounded** times and then rounded down: with
t_imsak = 04:29:15.81 and t_m = 19:24:33.64 the half is 11:56:54.7 → 11:56 as printed, whereas
the rounded times 04:29 and 19:25 would give 11:57.

## 4. Which correction for which phenomenon (Table 6.1, PDF 247)

Read from the image (✓ applied, ✗ not applied):

| Phenomenon | α_h | α_d | α_π | α_R | α_r |
|---|---|---|---|---|---|
| al-imsāk | ✓ | ✓ | ✓ | ✗ | ✓ |
| al-ṣubḥ | ✗ | ✗ | ✓ | ✗ | ✗ |
| al-isfār | ✗ | ✗ | ✗ | ✗ | ✓ |
| al-shurūq | ✗ | ✗ | ✓ | ✓ | ✓ |
| al-ishrāq | ✗ | ✗ | ✓ | ✓ | ✓ |
| al-istiwāʾ | ✗ | ✗ | ✗ | ✗ | ✗ |
| al-ẓuhr | ✗ | ✗ | ✗ | ✗ | ✗ |
| al-ʿaṣr | ✗ | ✗ | ✓ | ✓ | ✗ |
| al-iṣfirār | ✗ | ✗ | ✓ | ✓ | ✓ |
| al-maghrib | ✓ | ✓ | ✓ | ✓ | ✓ |
| ishtibāk al-nujūm | ✗ | ✗ | ✗ | ✗ | ✓ |
| al-ʿishāʾ (1 and 2) | ✓ | ✓ | ✓ | ✗ | ✓ |

Reasons given (PDF 246-247): α_h and α_d only for phenomena at the horizon (imsāk, maghrib,
ʿishāʾ); not for ṣubḥ and shurūq because there the latest time is wanted; α_π for all horizon
phenomena, for ṣubḥ and shurūq (horizon of the observer at the lowest point), for ishrāq and
iṣfirār (observed from the surface) and for ʿaṣr (shadows on a plane); α_R only for diurnal
phenomena; α_r for shurūq, maghrib and all altitudes handed down by the astronomers; for ʿaṣr it
is already inside the formula.

## 5. Worked example: Berlin, 16 September 2024 (Table 6.2, PDF 248), UTC+2

Bounding box (Eq. 4.91-4.94): ϕ_min = 52° 30′ 17.68″ N as printed (**misprint for 52° 20′ 17.68″ N, finding F-01**), ϕ_max = 52° 40′ 31.83″ N,
θ_min = 13° 05′ 18.04″ E, θ_max = 13° 45′ 40.18″ E. Constant corrections (Eq. 6.38-6.40):
α_h ≈ 0.35°, α_d ≈ 0.03°, α_r ≈ 0.27°.

| Phenomenon | α_π [″] | α_R [°] | h [°] | ϕ_i | τ [°] | θ_i | t |
|---|---|---|---|---|---|---|---|
| al-imsāk | 8.22 | – | −19.59 | max | 127.63 | max | 04:29 |
| al-ṣubḥ | 8.30 | – | −18.00 | min | 124.23 | min | 04:46 |
| al-isfār | – | – | −10.27 | min | 110.37 | min | 05:41 |
| al-shurūq | 8.73 | 1.00 | −1.27 | min | 95.27 | min | 06:41 |
| al-ishrāq | 8.70 | 0.16 | 4.57 | max | 85.67 | min | 07:20 |
| al-istiwāʾ | – | – | 40.00 | min | 1.63 | max | 12:53 |
| al-ẓuhr | – | – | 40.00 | min | 1.47 | min | 13:09 |
| al-ʿaṣr al-awwal | 7.96 | 0.04 | 24.19 | min | 51.74 | min | 16:30 |
| al-ʿaṣr al-thānī | 8.34 | 0.05 | 17.06 | min | 64.60 | min | 17:21 |
| al-iṣfirār | 8.70 | 0.16 | 4.57 | max | 85.43 | max | 18:41 |
| al-maghrib | 8.73 | 1.00 | −1.59 | max | 95.58 | min | 19:25 |
| ishtibāk al-nujūm | – | – | −10.27 | min | 110.04 | max | 20:19 |
| al-ʿishāʾ al-awwal | 8.32 | – | −17.59 | max | 123.34 | min | 21:16 |
| al-ʿishāʾ al-thānī | 8.22 | – | −19.59 | max | 127.17 | min | 21:31 |

Derived: al-ḍaḥwat al-kubrā 11:56, thuluth al-layl 22:26, niṣf al-layl 23:58 (Eq. 6.52-6.54).

al-imsāk in detail (PDF 245-246): h_imsak = −19° 35′ 13.40″; ϕ_max; τ = 127° 37′ 30.22″;
δ = 2° 29′ 29.62″; t0(θ_max) = 12:59:38.20, E = 00:05:19.05; t = 04:29:15.81 → 04:29.

## 6. Latitude zones and absent times (6.1, PDF 239-245)

h_min is the minimum solar altitude of the day (lower transit), h_min^{d+1} that of the
following day; γ is the sum of the tamkīn corrections of a phenomenon, e.g.
`γ_f = h̄_f − h_f = α_h + α_r − α_d − α_π` (Eq. 6.2).

### 6.1 Moderate latitudes, up to ϕ_lim^(1) = 90° − ε + h̄_f ≈ 47° 33′ 41.72″ N (Eq. 6.1)

Near the limit the tamkīn corrections of al-imsāk are reduced gradually. While
`h_min > −38° − h_min^summer − 2γ_f` (Eq. 6.4; h_min^summer = minimum altitude in the night of
the summer solstice): `h_f = (h_min^summer + h_min) / 2` (Eq. 6.5). In the solstice night the
imsāk altitude equals h_min, so `t_imsak = t̃0(θ_max)` (Eq. 6.7). The same for al-shafaq
al-abyaḍ with h_min^{d+1} (Eq. 6.8). If t_i^(2) comes closer than **five minutes** to t_imsak, it
is set to five minutes before t_imsak, and it is checked whether the sun then has a depression
of at least 19° somewhere in the city; if not, the time is absent (PDF 240).

### 6.2 High latitudes, first subzone up to ϕ_lim^(2) = 90° − ε + h̄_i ≈ 49° 33′ 41.72″ N (Eq. 6.9), and above

al-imsāk:

- while `−19° > h_min > −19° − 2γ_f` (Eq. 6.10): `h_f = (−19° + h_min) / 2` (Eq. 6.11);
- when `h_min > −19°` (Eq. 6.12): `t_imsak = t̃0(θ_max)`, astronomical midnight (Eq. 6.13).

al-ṣubḥ:

- altitude of Eq. 6.14 as long as t_subh is less than 20 minutes after t_imsak, otherwise
  `t_subh = t_imsak + 20 min` (Eq. 6.15); this applies while `h_min < h_subh − 1′` (Eq. 6.16);
- above that: `h_subh = h_min(ϕ_min, δ_t̃(θ_min)) + 1′` (Eq. 6.17), the end of the perceptible
  lower meridian passage; δ_t̃ is the declination at the lower transit.

al-ʿishāʾ al-awwal (red twilight):

- while `−17° > h_min^{d+1} > −17° − 2γ_i` (Eq. 6.18): `h_i = (−17° + h_min^{d+1}) / 2` (Eq. 6.19);
- while `−16.5° ≥ h_min^{d+1} ≥ −17°` (Eq. 6.20): `h_i = h_min^{d+1} + 1′` (Eq. 6.21);
- when `h_min^{d+1} > −16.5°` (Eq. 6.22): the time is **absent**; an artificial time is computed
  (section 7).

Up to ϕ_lim^(3) ≈ 66° 03′ 55.52″ N (Eq. 6.31, from α_R^min = 0.234°, Eq. 6.30). Near that
latitude al-maghrib and al-shurūq are treated alike: while
`h_m^max > h_min^{d+1} > h_m^max − 2γ_m` (Eq. 6.32) with `h_m^max = −α_R^min − α_r^min ≈ −0.50°`
(Eq. 6.33): `h_m = (h_m^max + h_min^{d+1}) / 2` (Eq. 6.34). When maghrib, shurūq and imsāk are
less than five minutes apart, all three become artificial; the same for ẓuhr and ʿaṣr around
the winter solstice.

**[unclear]** Which latitude and longitude define h_min for these conditions is not stated
except in Eq. 6.17 (ϕ_min, θ_min). Q-03.

### 6.3 Very high latitudes, above ϕ_lim^(3) (PDF 244-245)

The upper transit gives an artificial al-ẓuhr even when the sun stays below the horizon; the
other times follow from aqrab al-bilād (Eq. 6.35-6.36). An artificial al-imsāk by this method is
only used while the sun is above the horizon all day; when it sets by less than 19°, al-imsāk is
astronomical midnight. Minimum distance between two prayer times: five minutes.

## 7. Artificial times (taqdīr), PDF 242-245

### 7.1 aqrab al-bilād bi-n-nisba (default, D-003)

Reference latitude: the nearest latitude where red twilight still disappears by the end of the
first third of the legal night. Dissertation: **45° N**; corrected: **40° 8′ 22.42″ N**
(white twilight: 42.5° → **37° 48′ 24.52″ N**).

    (t_i^bilad − t_m) / (t_s^{d+1} − t_m) = (t_i(ϕ_ref) − t_m(ϕ_ref)) / (t_s^{d+1}(ϕ_ref) − t_m(ϕ_ref))   (6.23)
    t_i^bilad = t_m + [t_i(ϕ_ref) − t_m(ϕ_ref)] × (t_s^{d+1} − t_m) / (t_s^{d+1}(ϕ_ref) − t_m(ϕ_ref))       (6.24)

t_s^{d+1} is al-shurūq of the following day. Note the mix (footnotes 2, 3, PDF 242): the
*reference latitude* is defined by the **legal** night (maghrib to imsāk), the *ratio* uses the
**astronomical** night (maghrib to shurūq). For al-shafaq al-abyaḍ: t_i^(2) and the other
reference latitude.

Other absent times, very high latitudes (Eq. 6.35-6.36), e.g.
`(t_z − t_s^bilad) / (t_z − t_imsak) = (t_z − t_s(ϕ_ref)) / (t_z − t_imsak(ϕ_ref))`; several
absent times in a row are resolved one after the other.

**[unclear]** How the times "at ϕ_ref" are computed (which longitude, which tamkīn corrections,
which rounding) is not spelled out. Q-04.

### 7.2 inʿikās al-fuṣūl bi-n-nisba (Ibn Amīr Ḥājj; used for Appendix B)

Artificial sun with λ* = 2π − λ, i.e. δ* = −δ (Eq. 6.25-6.28):

    t_i^fusul = t_m + [t_i(−δ) − t_m(−δ)] × (t_s^{d+1} − t_m) / (t_s^{d+1}(−δ) − t_m(−δ))    (6.29)

δ is the declination of the day the time is computed for. Works for t_i^(2) as well.

### 7.3 Plain aqrab al-bilād (selectable, D-003)

Adopt the reference location's time **spans** instead of the ratio. No formulas in chapter 6.
Q-06. Two variants in the app (D-018, D-030): with a switch to the ratio when the result would be
after the next dawn (PDF 136, PDF 140), and always the bare span.

## 8. Schools

From the summary of chapter 2 (PDF 86-89). This is the author's report, not a fiqh ruling of
this project; Shāfiʿī details are to be checked against Talip's own sources (handoff section 10).

| Time | Ḥanafī | Mālikī | Shāfiʿī | Ḥanbalī |
|---|---|---|---|---|
| ʿaṣr begins | al-ʿaṣr al-thānī (Abū Ḥanīfa); al-awwal (Abū Yūsuf, al-Shaybānī) | al-awwal | al-awwal | al-awwal |
| ʿishāʾ begins | al-shafaq al-abyaḍ (Abū Ḥanīfa); al-aḥmar (Abū Yūsuf, al-Shaybānī) | al-aḥmar (established position) | al-aḥmar | al-aḥmar |
| al-isfār | preferred time of fajr begins | (some) ḍarūrī time of fajr begins | preferred time of fajr ends | (some) ḍarūrī time of fajr begins |
| al-ḍaḥwat al-kubrā | end of the time for the fasting intention; (a number of Khwarazmian jurists) reprehensible time al-istiwāʾ begins (PDF 87) | – | – | – |
| al-ʿaṣr al-thānī (for the others) | – | (many) ḍarūrī time of ʿaṣr begins | – | (most) ḍarūrī time of ʿaṣr begins |
| al-iṣfirār | reprehensible time begins | (many) ḍarūrī time of ʿaṣr begins | reprehensible time begins | (some) ḍarūrī time of ʿaṣr begins |
| ishtibāk al-nujūm | delaying maghrib beyond it prohibitively reprehensible | – | – | – |
| thuluth al-layl | – | ḍarūrī time of ʿishāʾ begins | preferred time of ʿishāʾ ends (author's correction) | ḍarūrī time of ʿishāʾ begins |
| niṣf al-layl | delaying ʿishāʾ beyond it prohibitively reprehensible | (some) ḍarūrī time | permissible (author's correction) | (some) ḍarūrī time |

**[reading]** The astronomy is the same for all schools: the algorithm computes all 17 times
once. The school only decides **which computed time fills which slot** of the app (start of
ʿaṣr, start of ʿishāʾ, end of maghrib, karāha markers). The mapping to `ETimeType` is in
[open-questions.md](open-questions.md), Q-08, until Talip confirms it.

## 9. Test data

- Table 6.2 (section 5) with intermediate values; al-imsāk and al-maghrib with seconds.
- Section 1.2 (Istanbul, no tamkīn), original and corrected seconds.
- Table B.1 (PDF 312-330): all 17 times for every day of 2024 in Berlin, UTC+1, and UTC+2
  "between the 31st of March and the 26th of October"; artificial times carry an asterisk and
  were computed with inʿikās al-fuṣūl. Computed **before** the corrections.
- Further values in the text (PDF 248-249), UTC+2: 21 April t_i = 22:37; 22 April t_m = 20:26;
  23 April t_imsak = 03:05, t_subh = 03:25; 20 May t_m = 21:13, t_i = 00:52; 21 May
  t_imsak = 01:01, t_subh = 01:12. t_i > t_thuluth from 22 April to 18 August;
  t_imsak^{d+1} − t_i < 4 h from 26 April to 14 August.
