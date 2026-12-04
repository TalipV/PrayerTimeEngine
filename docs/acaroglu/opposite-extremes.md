# The other extreme time of every phenomenon

Status: built on 2026-12-01 at Talip's request (decisions D-023 and D-024). **Not validated against
the dissertation, because the dissertation contains no value to validate against**: all of its
tables print one extreme per phenomenon.

This file separates, for every time, what is the dissertation's own algorithm from what we
derived ourselves. The labels:

- **[D]** taken from the dissertation as it stands: a formula, a rule or a number it states.
- **[D-reason]** not spelled out as an algorithm, but the dissertation states the reason for the
  choice it made for its own extreme, and the other extreme follows from that same reason.
- **[own]** our derivation. The dissertation says nothing about it; we mirrored a choice by our
  own judgement.

"PDF n" is the PDF page of the dissertation, equation numbers are its own.

## 1. What the dissertation says about two extremes

- A city has an earliest time t_min and a latest time t_max for every phenomenon. "In general,
  latest times t_max must be used for phenomena that mark the beginning of a prayer time while
  earliest times t_min are to be calculated for phenomena that represent an end" (PDF 164). **[D]**
- Which extreme it calculates for which phenomenon: Table 4.2 (PDF 180). **[D]**
- It names the cost itself: "calculating the latest time t_max of the evening prayer concurrently
  renders the obtained time non-reliable as the end of the afternoon prayer ... To rigorously
  address this caveat it would be necessary to calculate both, an earliest and latest time for each
  phenomenon, which however due to practical reasons is clearly not expedient" (PDF 179). **[D]**
- For printed calendars it finds both times impractical; for apps it suggests them: "the full list
  can in fact be implemented into mobile applications" (PDF 181), e.g. a counter that changes its
  colour after the earliest sunrise. It asks for the difference between earliest and latest sunrise
  to be shown (PDF 181). **[D]**

So the wish for the other extreme is the dissertation's. A worked algorithm for it is not: no
formula, no table, no example calculates a time for the extreme that Table 4.2 does not name.

## 2. The three layers of an extreme time

An extreme time in the dissertation is the result of three kinds of choices. They differ in how
much of the other extreme the dissertation covers.

### 2.1 Coordinates: fully covered **[D]**

Section 4.2.1.1 (PDF 164 to 166) gives the rule for **both** extremes:

- longitude: θ_min (westernmost) for t_max, θ_max (easternmost) for t_min;
- latitude: the one with the larger hour angle for (t_max, post meridiem) and (t_min, ante
  meridiem), the one with the smaller hour angle for (t_max, ante meridiem) and (t_min, post
  meridiem).

`SolarDay.GetTimeOfAltitude` implements exactly this with its `isLatest` switch. Nothing had to be
added for the other extreme.

### 2.2 Rounding: fully covered **[D]**

"For latest times t_max it is necessary to round up every started minute, while earliest times
t_min must be rounded down to a minute" (PDF 176). The other extreme is rounded by this rule. (The
dissertation's own al-shurūq is a latest time that its tables round down, finding F-02; the
earliest al-shurūq is rounded down by the rule.)

### 2.3 The altitude of the sun: only partly covered

The altitude at which a phenomenon counts as occurred contains safety choices that point to the
extreme the dissertation wants: the largest or smallest radius of the solar disk, the largest
refraction, the height of the observer, the northernmost latitude in the ʿaṣr formula. For the
other extreme these must point the other way. Here the dissertation helps only in places. Our
rule **[own]**:

> For the other extreme, every such choice takes the bound that moves the time towards that
> extreme, as far as the dissertation supplies such a bound. Where it supplies none, the value of
> the dissertation's own extreme is kept, and section 4 lists it as a limit.

The bounds the dissertation supplies:

| Quantity | Bound that makes a morning time earlier / an evening time later | Other bound |
|---|---|---|
| Radius of the solar disk α_r | α_r^max = 976.42″ (Eq. 4.61) **[D]** | α_r^min = 959.63″ / 1.01675 ≈ 15.73′ (Eq. 5.17) **[D]** |
| Refraction below 5° α_R | 1° (Eq. 4.73), "upper limit on α_R at 99% CL" (PDF 179) **[D]** | α_R^min = 0.234° (Eq. 6.30) **[D]**, stated for another purpose, see 3.6 |
| Refraction from 5° | Eq. 4.71 for both; its uncertainty of 5.8″ "can be neglected" (PDF 179) **[D]** | the same |
| Height of the observer α_h, α_d | with r_loc (Eq. 4.75, 4.76) **[D]** | without, i.e. the observer at the lowest point **[D-reason]**, see 3.3 |
| Break of dawn | h̄ = −19°, the "lower limit", earliest (PDF 235) **[D]** | 18° depression, the "upper limit", latest (PDF 235, 236) **[D]** |
| Red twilight | h̄ = −17°, "occurs the latest at a depression of 17 degrees" (PDF 235) **[D]** | none given |
| White twilight in the evening | h̄ = −19° (Eq. 5.86) **[D]** | none given |
| al-isfār, ishtibāk al-nujūm | −10° (Eq. 5.93), one value **[D]** | none given |
| al-ishrāq, al-iṣfirār | h̄ = 5° (Eq. 5.92), one value **[D]** | none given |

## 3. Time by time

"Dissertation" is the extreme of Table 4.2 as implemented and validated (Table B.1). "Other" is
what `AcarogluCalculator.CalculateBothExtremes` returns in `OppositeExtremes`.

### 3.1 al-imsāk and al-ṣubḥ: each is the other's extreme **[D]**

| | Dissertation | Other |
|---|---|---|
| al-imsāk | t_min | = al-ṣubḥ of the same day |
| al-ṣubḥ | t_max | = al-imsāk of the same day |

The dissertation itself splits the break of dawn into its earliest and its latest time: "Adopting
the lower limit on h_f yields the earliest possible time for the break of dawn and is hence only
expedient concerning the fast. Regarding the ritual prayer one must instead use the upper limit to
ensure that at the obtained times dawn has certainly commenced. This is why we regard it as
technically necessary to calculate two times for al-fajr" (PDF 235). So no new calculation: the
other extreme of the one is the other one, with all of its rules for high latitudes (Eq. 6.2 to
6.17, including "at most 20 minutes after al-imsāk").

**[own]** only the reading that these two are "the two extremes of one phenomenon" in the sense
of this feature. The dissertation lists them as two phenomena in Table 4.2.

### 3.2 al-isfār, al-ishrāq, al-iṣfirār, ishtibāk al-nujūm: same altitude, other coordinates **[D]**

| | Dissertation | Other |
|---|---|---|
| al-isfār (−10° − α_r^max) | t_max, up | t_min, down |
| al-ishrāq (5° − α_r^max − α_R + α_π) | t_max, up | t_min, down |
| al-iṣfirār (same altitude) | t_min, down | t_max, up |
| ishtibāk al-nujūm (−10° − α_r^max) | t_min, down | t_max, up |

The altitude of Table 6.1 is kept; only the coordinates (2.1) and the rounding (2.2) change, both
by the dissertation's own rules. The dissertation gives a single altitude for each of these
phenomena and no second bound, so nothing else could be mirrored.

Check of our rule of 2.3 for α_r: the earliest morning time and the latest evening time both want
the lower altitude, i.e. α_r^max, which is what the dissertation uses anyway. So the kept altitude
is also what our rule asks for.

### 3.3 al-shurūq: earliest sunrise **[D-reason]**

| | Dissertation | Other |
|---|---|---|
| corrections | α_π, α_R = 1°, α_r^max; **no** α_h, α_d | α_π, α_R = 1°, α_r^max, **with** α_h, α_d |
| coordinates, rounding | t_max, rounded down (F-02) | t_min, rounded down |

The dissertation: "In case of al-ṣubḥ and al-shurūq, we do not include these corrections as we are
interested in the latest possible time for these two phenomena" (PDF 246). It follows that for the
earliest time they are included: the highest observer of the city sees the sun first. The altitude
of the earliest sunrise is then the same as that of al-maghrib in Table 6.1 (all five corrections).

α_R = 1° and α_r^max stay: both make a sunrise earlier, so they are already the bounds our rule
wants. (Note: in the dissertation's own latest sunrise these two do **not** point to "latest".
We did not touch the dissertation's time.)

This is the "earliest sunrise" the dissertation wants shown next to the latest one (PDF 181,
open question Q-09): the difference of the two is now available.

### 3.4 al-istiwāʾ and al-ẓuhr **[own]**

| | Dissertation (as its tables calculate, F-03) | Other |
|---|---|---|
| al-istiwāʾ | t0(θ_max) − τ/τ̇, h = h_max(ϕ_min) − 1′, down | t0(θ_min) − τ/τ̇, the latitude with the smaller τ, up |
| al-ẓuhr | t0(θ_min) + τ/τ̇, h = h_max(ϕ_min) − 1′, up | t0(θ_max) + τ/τ̇, the latitude with the smaller τ, down |

From the dissertation **[D]**: the criterion itself, one arcminute below the highest altitude
(Eq. 5.4 to 5.7), and that t0 at the eastern border gives the earliest and at the western border
the latest time (PDF 187, 188).

Ours **[own]**: the dissertation wants the sun to be one arcminute below its highest altitude
"for every individual in the city" (PDF 188). The other extreme is the moment this is true for the
**first** individual: the other border for t0, and the latitude at which the passage through that
one arcminute is shortest. Each latitude is taken with its own highest altitude. In practice this
is ϕ_min (τ² ≈ 2 · 1′ · (tan ϕ − tan δ) grows with ϕ); the code calculates both and takes the one
closer to the transit.

### 3.5 al-ʿaṣr al-awwal and al-ʿaṣr al-thānī: earliest time **[own]**, from the dissertation's argument

General formula **[D]** (Eq. 5.15, 5.16), n = 1 or 2:

    h̄_a = arctan( 1 / (n + tan(ϕ − δ_t − α_r)) ) − α_r

| Choice | Dissertation, latest (Eq. 5.89, 5.90) **[D]** | Other, earliest **[own]** |
|---|---|---|
| latitude in the tangent | ϕ_max | ϕ_min |
| declination at transit δ_t | the smaller of δ_t(θ_min), δ_t(θ_max) | the larger of the two |
| α_r in the tangent | α_r^min | α_r^max |
| α_r subtracted outside | α_r^max | α_r^min |
| to the geometric altitude | + α_π − α_R (Table 6.1) | the same |
| coordinates, rounding | t_max, up | t_min, down |

The dissertation's argument **[D]**: "In order to obtain the latest times possible for these
post-meridiem phenomena, it is necessary to find the smallest possible altitudes h̄_a. In the
relevant interval, both altitudes are a monotonically decreasing function of the argument of the
tangent in the denominator. Hence, it is necessary to use values ϕ, δ and α_r that yield the
maximum argument" (PDF 189, 190).

Our mirror **[own]**: the earliest time needs the **largest** altitude, so the **minimum**
argument (ϕ_min, larger δ_t, α_r^max) and the smallest radius subtracted outside. The dissertation
does not write this down. The monotonicity it relies on is the same, so the step is small, but it
is ours.

### 3.6 al-maghrib: earliest sunset **[own]**, with numbers of the dissertation

| | Dissertation, latest | Other, earliest |
|---|---|---|
| radius | α_r^max | α_r^min (Eq. 5.17) |
| refraction | 1° (upper limit) | α_R^min = 0.234° (Eq. 6.30) |
| height | with α_h, α_d | without |
| parallax | α_π | α_π |
| coordinates, rounding | t_max, up | t_min, down |

Geometric altitude of the earliest sunset: −α_R^min − α_r^min + α_π ≈ −0.494°.

From the dissertation **[D]**: both numbers, and their combination. Eq. 6.33 defines
"h_m^max = −α_R^min − α_r^min ≈ −0.50°" as the highest altitude at which the sun can set. But it
uses that altitude only to find the limit of a latitude zone and to bound the reduction of the
tamkīn corrections near the polar circle (Eq. 6.31 to 6.34), **not** to calculate a time.

Ours **[own]**: using h_m^max as the altitude of an "earliest al-maghrib"; leaving out α_h and α_d
as the mirror of 3.3 (the lowest observer sees the sun set first); adding α_π as for the
dissertation's own sunrise at the lowest point.

Effect: this is the largest difference between the two extremes, about 11 to 16 minutes in
Berlin, most of it from the refraction (1° against 0.234°). That matches the dissertation's own
remark that near-horizon refraction alone makes sunset uncertain by about four minutes at 99% CL
around the mean (PDF 179); the two bounds lie on both sides of the mean.

### 3.7 al-ʿishāʾ al-awwal and al-ʿishāʾ al-thānī: earliest end of the twilight **[own]**

| | Dissertation, latest | Other, earliest |
|---|---|---|
| apparent altitude | −17° / −19° | the same (no other bound given) |
| radius | α_r^max | α_r^min |
| height | with α_h, α_d | without |
| parallax | α_π | α_π |
| coordinates, rounding | t_max, up | t_min, down |

Ours **[own]**: all of the mirror. The dissertation's reason for α_h and α_d here is that these are
"phenomena that occur at the horizon" (PDF 246); the mirror is the observer at the lowest point.

**No other extreme** is given when

- a rule for high latitudes changed the altitude (gradual reduction, Eq. 6.8 and 6.18 to 6.21),
- the five-minute rule moved the time (section 6.1.1),
- the time is artificial (Eq. 6.22 and following).

Those rules are written for the latest time. Mirroring them would be invention, not derivation.
For Berlin this means: no earliest al-ʿishāʾ from about the middle of April to the end of August.

### 3.8 al-ḍaḥwat al-kubrā, thuluth al-layl, niṣf al-layl: latest time **[own]**

Dissertation **[D]** (Eq. 6.52 to 6.54), t_min, rounded down:

    t_dahwa   = t_imsak + (t_m − t_imsak) / 2
    t_thuluth = t_m + (t_imsak^{d+1} − t_m) / 3
    t_nisf    = t_m + (t_imsak^{d+1} − t_m) / 2

Other **[own]**: the same formulas with al-ṣubḥ (the latest break of dawn, 3.1) in place of
al-imsāk, with the latest al-maghrib as before, rounded up. All three grow with both of their
inputs, so the latest break of dawn and the latest sunset give the latest time. Unrounded inputs,
as in the dissertation's own derived times (F-06).

Note: the dissertation's own "earliest" derived times use the **latest** al-maghrib, so they are
not the earliest in every input. We left them as validated.

## 4. Limits

1. **No reference values.** The tests (`AcarogluOppositeExtremeTests`) check what must hold: the
   earliest time is never after the latest; a place without extent and height has the same time
   for both extremes of 3.2 up to the rounding; al-imsāk and al-ṣubḥ are each other's extreme. One
   day (Berlin, 16 September 2024) is pinned so that a change is noticed. The pinned values are
   ours.
2. **Twilights have only one bound** except for the break of dawn. The earliest al-ʿishāʾ uses the
   same −17° / −19° that the dissertation calls the *latest* disappearance; an earlier
   disappearance in a clear atmosphere is not covered. By the antisymmetry of morning and evening
   twilight that the dissertation asserts (PDF 235), 18° would be the mirror for the white
   twilight; we did not use it because the dissertation does not state it for the evening.
   Smaller depressions for the red twilight that the dissertation mentions, and why none of them
   was taken as the other bound (looked up on 2026-12-01 after Talip asked why the two extremes
   of al-ʿishāʾ are only minutes apart):

   | Depression | Whose | The dissertation's verdict | PDF |
   |---|---|---|---|
   | 16° | al-Marrākushī's tradition (with 20° for dawn) | "only followed by a temporarily confined minority and was soon rejected" | 212, 234 |
   | 15° (16° as precaution) | al-Dāghistānī, Aḥmad b. Ḥaydar al-Shīrāzī | "a very isolated opinion" | 220 |
   | 12° | Yusuf (modern observational study) | "highly questionable" | 229, 230 |

   Against an earlier disappearance it quotes Gelenbevî: no one ever imagined redness to
   disappear prior to 17°; what disappears before is only its intensity (PDF 217). Its own
   wording is weaker: 17° and 19° "do not represent sharp criteria" and are "lower limits",
   redness disappears "the latest" at 17° (PDF 235). So it concedes that redness can be gone
   earlier, but names no value for it. Taking 16°, 15° or 12° would be a choice of ours against
   the dissertation's verdict (**[own]**, not done; Q-18).
3. **al-isfār, al-ishrāq, al-iṣfirār, ishtibāk al-nujūm** have a single altitude; their two
   extremes differ only by the extent of the city.
4. **High latitudes**: see 3.7. al-imsāk and al-ṣubḥ keep their own rules.
5. **The dissertation's own extremes are not "extreme" in every input** (latest sunrise with the
   largest refraction, earliest derived times with the latest sunset). The other extreme is built
   by the rule of 2.3 and is therefore not the exact mirror image of the dissertation's time.
6. **Southern hemisphere and very high latitudes**: as for the rest of the calculator, not
   covered or not checked (Q-14).

## 5. In the app (D-024)

- `AcarogluCalculationConfiguration.ExtremeTime`: `AsInDissertation` (default), `Earliest`,
  `Latest`, per time. The default gives exactly the times that are validated against Table B.1.
- Settings page of a time with the source "Acaroglu": picker "Zeitpunkt innerhalb des Ortes". Its
  first entry says which extreme the dissertation takes for this time, e.g. "Wie in der
  Dissertation (Späteste)".
- `AcarogluExtremeTimes.IsLatestInDissertation` is Table 4.2. Choosing the extreme the
  dissertation takes anyway gives the dissertation's time.
- Where the other extreme is wanted but there is none (3.7), the dissertation's time is returned
  instead of no time.
- Times of the app that are the same phenomenon can take different extremes, e.g. `DhuhrEnd` the
  earliest and `AsrStart` the latest al-ʿaṣr al-awwal.

Example, Berlin, 16 September 2024 (dissertation as submitted; left column = Table 6.2):

| Time | Dissertation | Other extreme (ours) |
|---|---|---|
| al-imsāk | 04:29 earliest | 04:46 |
| al-ṣubḥ | 04:46 latest | 04:29 |
| al-isfār | 05:41 latest | 05:37 |
| al-shurūq | 06:41 latest | 06:36 |
| al-ishrāq | 07:20 latest | 07:16 |
| al-ḍaḥwat al-kubrā | 11:56 earliest | 12:06 |
| al-istiwāʾ | 12:53 earliest | 12:56 |
| al-ẓuhr | 13:09 latest | 13:05 |
| al-ʿaṣr al-awwal | 16:30 latest | 16:24 |
| al-ʿaṣr al-thānī | 17:21 latest | 17:16 |
| al-iṣfirār | 18:41 earliest | 18:45 |
| al-maghrib | 19:25 latest | 19:14 |
| ishtibāk al-nujūm | 20:19 earliest | 20:24 |
| al-ʿishāʾ al-awwal | 21:16 latest | 21:09 |
| al-ʿishāʾ al-thānī | 21:31 latest | 21:24 |
| thuluth al-layl | 22:26 earliest | 22:33 |
| niṣf al-layl | 23:58 earliest | 00:07 |
