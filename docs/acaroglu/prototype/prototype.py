"""Prototype of Acaroglu's prayer time algorithm, to check our reading of the dissertation
against its own tables (Table 6.2, Table B.1) before porting to C#.

Not production code. Pure standard library.

IMPORTANT: the solar ephemeris here is Meeus's LOW-ACCURACY formulas (Astronomical Algorithms
ch. 25, about 0.01 degrees), NOT the VSOP87D + IAU 1980 + Fourier series the dissertation uses.
Times are therefore only good to a few seconds, and results that lie within a few seconds of a
full minute can round differently. The prototype settles structural questions (which altitude,
which latitude, which regime), not the last second.

Usage:  python prototype.py <path to berlin-2024-table-b1.csv>
"""
import csv
import math
import sys
from collections import Counter
from datetime import date, timedelta

RAD = math.pi / 180.0
ARCSEC = 1.0 / 3600.0
ARCMIN = 1.0 / 60.0

A_EARTH = 6378.137  # km, Eq. 4.53
B_EARTH = 6356.752  # km, Eq. 4.54
ALPHA_R_MAX = 976.42 * ARCSEC  # Eq. 4.61
ALPHA_R_MIN = 959.63 * ARCSEC / 1.01675  # Eq. 5.17
ALPHA_R_REFRACTION_HORIZON = 1.0  # Eq. 4.73


def sind(x): return math.sin(x * RAD)
def cosd(x): return math.cos(x * RAD)
def tand(x): return math.tan(x * RAD)


def julian_day(d: date) -> float:
    """JD at 0h UT of a Gregorian date."""
    y, m = d.year, d.month
    if m <= 2:
        y -= 1
        m += 12
    a = y // 100
    b = 2 - a + a // 4
    return math.floor(365.25 * (y + 4716)) + math.floor(30.6001 * (m + 1)) + d.day + b - 1524.5


def sun(jd: float):
    """Apparent declination [deg], equation of time [deg], distance [AU]. Low accuracy (Meeus ch. 25)."""
    t = (jd - 2451545.0) / 36525.0
    l0 = 280.46646 + 36000.76983 * t + 0.0003032 * t * t
    m = 357.52911 + 35999.05029 * t - 0.0001537 * t * t
    e = 0.016708634 - 0.000042037 * t - 0.0000001267 * t * t
    c = ((1.914602 - 0.004817 * t - 0.000014 * t * t) * sind(m)
         + (0.019993 - 0.000101 * t) * sind(2 * m) + 0.000289 * sind(3 * m))
    true_long = l0 + c
    r = 1.000001018 * (1 - e * e) / (1 + e * cosd(m + c))
    omega = 125.04 - 1934.136 * t
    lam = true_long - 0.00569 - 0.00478 * sind(omega)
    eps0 = 23 + 26 / 60 + 21.448 / 3600 - (46.8150 * t + 0.00059 * t * t - 0.001813 * t ** 3) / 3600
    eps = eps0 + 0.00256 * cosd(omega)
    alpha = math.atan2(cosd(eps) * sind(lam), cosd(lam)) / RAD
    delta = math.asin(sind(eps) * sind(lam)) / RAD
    lmoon = 218.3165 + 481267.8813 * t
    dpsi = (-17.20 * sind(omega) - 1.32 * sind(2 * l0) - 0.23 * sind(2 * lmoon) + 0.21 * sind(2 * omega)) / 3600
    eot = l0 - 0.0057183 - alpha + dpsi * cosd(eps)
    eot = (eot + 180.0) % 360.0 - 180.0
    return delta, eot, r


class City:
    def __init__(self, phi_min, phi_max, theta_min, theta_max, r_loc, r_top=0.0):
        self.phi_min, self.phi_max = phi_min, phi_max
        self.theta_min, self.theta_max = theta_min, theta_max
        self.r_loc, self.r_top = r_loc, r_top
        self.alpha_h = 1.93 * ARCMIN * math.sqrt(r_loc)  # Eq. 4.75
        self.alpha_d = 0.17 * ARCMIN * math.sqrt(r_loc)  # Eq. 4.76


def dms(d, m, s): return d + m / 60 + s / 3600


# Eq. 4.91 prints 52 deg 30' 17.68"; Table 6.2 is only reproduced with 52 deg 20' 17.68" (Berlin's real
# southern extreme), so the 30' is a misprint. See docs/acaroglu/findings.md F-01.
BERLIN = City(dms(52, 20, 17.68), dms(52, 40, 31.83), dms(13, 5, 18.04), dms(13, 45, 40.18), 118.0)


def refraction(h_app):
    """Eq. 4.71 / 4.73, evaluated at the apparent altitude (our reading of Table 6.2)."""
    if h_app < 5.0:
        return ALPHA_R_REFRACTION_HORIZON
    return 1.02 / (60 * tand(h_app + 10.3 / (h_app + 5.11)))


def parallax(h, phi, r_top_m, dist_au):
    """Eq. 4.49-4.52."""
    u = math.atan(B_EARTH / A_EARTH * tand(phi))
    phi_geo = math.atan(B_EARTH ** 2 / A_EARTH ** 2 * tand(phi))
    rho = (math.cos(u) + r_top_m / 1000.0 / A_EARTH * cosd(phi)) / math.cos(phi_geo)
    return math.asin(rho * sind(8.794 * ARCSEC / dist_au) * cosd(h)) / RAD


class Day:
    """All quantities of one civil date. Times are hours since 00:00 of that date in UTC+zeta;
    values above 24 belong to the following date."""

    def __init__(self, city: City, d: date, zeta: float, opts: dict, flip=False, phi_override=None):
        self.city, self.date, self.zeta, self.opts, self.flip = city, d, zeta, opts, flip
        self.phi_min = phi_override if phi_override is not None else city.phi_min
        self.phi_max = phi_override if phi_override is not None else city.phi_max
        self.jd0 = julian_day(d)
        self.rate = self._rate()
        self._t0 = {}
        self._lower = {}

    # --- ephemeris at a local time ---------------------------------------------------------
    def _sun(self, t):
        delta, eot, r = sun(self.jd0 + (t - self.zeta) / 24.0)
        return (-delta if self.flip else delta), eot, r

    def delta(self, t): return self._sun(t)[0]

    # --- Eq. 4.80-4.86 ---------------------------------------------------------------------
    def _lower_transit_once(self, t, rate, theta, day_offset=0):
        eot = self._sun(t + 24.0 * day_offset)[1]
        return -eot / 15.0 + (self.zeta * 15.0 - theta) / rate

    def _rate(self):
        theta = self.city.theta_min
        t = tp = 0.0
        rate = 15.0
        prev = None
        for _ in range(50):
            t_new = self._lower_transit_once(t, rate, theta, 0)
            tp_new = self._lower_transit_once(tp, rate, theta, 1)
            rate = 360.0 / (24.0 + tp_new - t_new)
            diff = tp_new - t_new
            t, tp = t_new, tp_new
            if prev is not None and abs(diff - prev) * 3600e3 < 1.0:
                break
            prev = diff
        return rate

    def lower_transit(self, theta):
        if theta not in self._lower:
            t = 0.0
            for _ in range(50):
                t_new = self._lower_transit_once(t, self.rate, theta)
                if abs(t_new - t) * 3600e3 < 1.0:
                    t = t_new
                    break
                t = t_new
            self._lower[theta] = t
        return self._lower[theta]

    # --- Eq. 4.12, 4.87-4.88 ---------------------------------------------------------------
    def transit(self, theta):
        if theta not in self._t0:
            t = 0.0
            for _ in range(50):
                eot = self._sun(t)[1]
                t_new = 12.0 - eot / 15.0 + (self.zeta * 15.0 - theta) / self.rate
                if abs(t_new - t) * 3600e3 < 1.0:
                    t = t_new
                    break
                t = t_new
            self._t0[theta] = t
        return self._t0[theta]

    # --- Eq. 4.10, 4.79, 4.89 --------------------------------------------------------------
    @staticmethod
    def hour_angle(h, phi, delta):
        x = (sind(h) - sind(phi) * sind(delta)) / (cosd(phi) * cosd(delta))
        if x < -1.0 or x > 1.0:
            return None
        return math.acos(x) / RAD

    def time_of_altitude(self, h, post, latest, phi=None, near_lower_transit=False, start_at_lower_transit=False):
        """Latest (t_max) or earliest (t_min) time the sun has geometric altitude h, before
        (post=False) or after (post=True) transit. Returns (t, tau, phi_used) or None.
        near_lower_transit: start the iteration at the lower transit and treat an altitude that is
        just below the day's minimum as the minimum itself (needed for Eq. 6.17)."""
        theta = self.city.theta_min if latest else self.city.theta_max
        t0 = self.transit(theta)
        want_larger = (latest == post)
        # near the limit of a zone the altitude exists at the night's declination but not at the
        # declination of noon, so nocturnal phenomena must not start the iteration at transit
        t = self.lower_transit(theta) if (near_lower_transit or start_at_lower_transit) else t0
        tau = phi_used = None
        for _ in range(60):
            delta = self.delta(t)
            cands = []
            for p in ([phi] if phi is not None else [self.phi_min, self.phi_max]):
                ta = self.hour_angle(h, p, delta)
                if ta is None and near_lower_transit:
                    ta = 180.0
                if ta is not None:
                    cands.append((ta, p))
            if not cands:
                return None
            tau, phi_used = max(cands) if want_larger else min(cands)
            t_new = t0 + (tau if post else -tau) / self.rate
            if abs(t_new - t) * 3600e3 < 1.0:
                t = t_new
                break
            t = t_new
        return t, tau, phi_used

    # --- minimum altitude of the night that ends on this date ------------------------------
    def h_min(self, phi, theta):
        return -90.0 + phi + self.delta(self.lower_transit(theta))

    def h_max(self, phi, theta):
        return 90.0 - phi + self.delta(self.transit(theta))


def floor_minute(t): return math.floor(t * 60.0 + 1e-9)
def ceil_minute(t): return math.ceil(t * 60.0 - 1e-9)


def fmt(minutes):
    if minutes is None:
        return "--:--"
    minutes %= 1440
    return f"{minutes // 60:02d}:{minutes % 60:02d}"


DEFAULT_OPTS = {
    "subh_plus_alpha_r": False,   # Q-01: Eq. 6.14 (-18 + alpha_r) instead of Table 6.1 (-18)
    "zawal_phi": "min",           # Q-02 / F-03: latitude for h_max - 1' (Eq. 5.4 says max, Table 6.2 and B.1 fit min)
    "hmin_phi": "max",            # Q-03 / F-04: latitude that defines h_min for al-imsak and al-'isha'
    "subh_hmin_phi": "min",       # Q-03 / F-04: latitude that defines h_min for al-subh (Eq. 6.17 names phi_min)
    "shuruq_floor": True,         # F-02: Table B.1 rounds al-shuruq down although it is a t_max
    "taqdir": "fusul",            # "fusul" (in'ikas al-fusul) or "bilad" (aqrab al-bilad bi-n-nisba)
    "phi_ref_red": 45.0,          # dissertation; corrected: 40 + 8/60 + 22.42/3600
    "phi_ref_white": 42.5,        # dissertation; corrected: 37 + 48/60 + 24.52/3600
}


class Calculator:
    def __init__(self, city: City, zone, opts=None):
        self.city, self.zone = city, zone
        self.opts = dict(DEFAULT_OPTS, **(opts or {}))
        self._cache = {}

    def day(self, d, zeta, flip=False, phi=None):
        key = (d, zeta, flip, phi)
        if key not in self._cache:
            self._cache[key] = Day(self.city, d, zeta, self.opts, flip, phi)
        return self._cache[key]

    # geometric altitude from apparent altitude, Eq. 4.90 with the selection of Table 6.1
    def geometric(self, day, h_app, use_h, use_d, use_pi, use_R, use_r):
        c = self.city
        h = h_app
        if use_h: h -= c.alpha_h
        if use_r: h -= ALPHA_R_MAX
        if use_R: h -= refraction(h_app)
        if use_d: h += c.alpha_d
        if use_pi:
            # Eq. 6.41-6.43: one evaluation with the normalised parallax instead of an iteration
            dist = day._sun(12.0)[2]
            h += parallax(h + 8.794 * ARCSEC, day.phi_max, c.r_top, dist)
        return h

    def gamma(self, day, h_app):
        return h_app - self.geometric(day, h_app, True, True, True, False, True)

    def _hmin(self, day):
        phi = day.phi_min if self.opts["hmin_phi"] == "min" else day.phi_max
        return day.h_min(phi, self.city.theta_max)

    # --- single phenomena, exact times (hours of `day`) ------------------------------------
    def imsak(self, day):
        hm = self._hmin(day)
        g = self.gamma(day, -19.0)
        if hm > -19.0:
            return day.lower_transit(self.city.theta_max), "midnight"      # Eq. 6.12-6.13
        if hm > -19.0 - 2 * g:
            h, regime = (-19.0 + hm) / 2, "reduced"                         # Eq. 6.10-6.11
        else:
            h, regime = -19.0 - g, "regular"
        r = day.time_of_altitude(h, post=False, latest=False)
        return (r[0] if r else day.lower_transit(self.city.theta_max)), regime

    def subh(self, day, t_imsak_min):
        phi_hm = day.phi_min if self.opts["subh_hmin_phi"] == "min" else day.phi_max
        hm = day.h_min(phi_hm, self.city.theta_min)
        h_app = -18.0 + (ALPHA_R_MAX if self.opts["subh_plus_alpha_r"] else 0.0)
        h = self.geometric(day, h_app, False, False, True, False, False)
        cap = (t_imsak_min + 20) / 60.0                                     # Eq. 6.15
        if hm < h - ARCMIN:                                                 # Eq. 6.16
            r = day.time_of_altitude(h, post=False, latest=True, start_at_lower_transit=True)
            if r is not None:
                return min(r[0], cap), ("regular" if r[0] <= cap else "cap20")
        h = day.h_min(day.phi_min, self.city.theta_min) + ARCMIN            # Eq. 6.17
        r = day.time_of_altitude(h, post=False, latest=True, phi=day.phi_min, near_lower_transit=True)
        if r is None:
            return cap, "cap20"
        return min(r[0], cap), "lower-passage"

    def simple(self, day, h_app, post, latest, corr):
        h = self.geometric(day, h_app, *corr)
        r = day.time_of_altitude(h, post, latest)
        return r[0] if r else None

    def zawal(self, day, post):
        theta = self.city.theta_min if post else self.city.theta_max
        phi = day.phi_max if self.opts["zawal_phi"] == "max" else day.phi_min
        h = day.h_max(phi, theta) - ARCMIN                                  # Eq. 5.4-5.5
        r = day.time_of_altitude(h, post, latest=post, phi=phi)
        return r[0] if r else day.transit(theta)

    def asr(self, day, shadow):
        d_t = min(day.delta(day.transit(self.city.theta_min)), day.delta(day.transit(self.city.theta_max)))
        h_app = math.atan(1.0 / (shadow + tand(day.phi_max - d_t - ALPHA_R_MIN))) / RAD - ALPHA_R_MAX  # Eq. 5.89-5.90
        h = self.geometric(day, h_app, False, False, True, True, False)
        r = day.time_of_altitude(h, post=True, latest=True)
        return r[0] if r else None

    def isha_regular(self, day, next_day, h_app):
        """Returns (t or None if absent, regime). Eq. 6.10-6.13 (white) / 6.18-6.22 (red)."""
        hm1 = self._hmin(next_day)
        g = self.gamma(day, h_app)
        red = h_app == -17.0
        if red:
            if hm1 > -16.5:
                return None, "absent"
            if hm1 >= -17.0:
                h, regime = hm1 + ARCMIN, "plus1"
            elif hm1 > -17.0 - 2 * g:
                h, regime = (-17.0 + hm1) / 2, "reduced"
            else:
                h, regime = -17.0 - g, "regular"
        else:
            if hm1 > -19.0:
                return None, "absent"
            if hm1 > -19.0 - 2 * g:
                h, regime = (-19.0 + hm1) / 2, "reduced"
            else:
                h, regime = -19.0 - g, "regular"
        r = day.time_of_altitude(h, post=True, latest=True)
        if r is None:
            return None, "absent"
        return r[0], regime

    # --- one row of the table --------------------------------------------------------------
    def row(self, d: date):
        zeta = self.zone(d)
        day, nxt = self.day(d, zeta), self.day(d + timedelta(days=1), zeta)
        out, info = {}, {}

        t_imsak, info["imsak"] = self.imsak(day)
        out["imsak"] = floor_minute(t_imsak)
        t_subh, info["subh"] = self.subh(day, out["imsak"])
        out["subh"] = ceil_minute(t_subh)

        t_m = self.simple(day, 0.0, True, True, (True, True, True, True, True))
        t_imsak_next = 24.0 + self.imsak(nxt)[0]
        t_shuruq = self.simple(day, 0.0, False, True, (False, False, True, True, True))

        out["isfar"] = ceil_minute(self.simple(day, -10.0, False, True, (False, False, False, False, True)))
        out["shuruq"] = (floor_minute if self.opts["shuruq_floor"] else ceil_minute)(t_shuruq)
        out["ishraq"] = ceil_minute(self.simple(day, 5.0, False, True, (False, False, True, True, True)))
        out["dahwa"] = floor_minute(t_imsak + (t_m - t_imsak) / 2)                       # Eq. 6.52
        out["istiwa"] = floor_minute(self.zawal(day, post=False))
        out["dhuhr"] = ceil_minute(self.zawal(day, post=True))
        out["asr1"] = ceil_minute(self.asr(day, 1.0))
        out["asr2"] = ceil_minute(self.asr(day, 2.0))
        out["isfirar"] = floor_minute(self.simple(day, 5.0, True, False, (False, False, True, True, True)))
        out["maghrib"] = ceil_minute(t_m)
        out["nujum"] = floor_minute(self.simple(day, -10.0, True, False, (False, False, False, False, True)))
        out["thuluth"] = floor_minute(t_m + (t_imsak_next - t_m) / 3)                    # Eq. 6.53
        out["nisf"] = floor_minute(t_m + (t_imsak_next - t_m) / 2)                       # Eq. 6.54

        imsak_next_min = floor_minute(t_imsak_next)
        for name, h_app in (("isha1", -17.0), ("isha2", -19.0)):
            t, regime = self.isha_regular(day, nxt, h_app)
            if t is not None:
                minute = ceil_minute(t)
                if minute > imsak_next_min - 5:                                          # PDF 240: five minutes
                    minute, regime = imsak_next_min - 5, regime + "+5min"
                out[name] = minute
            else:
                out[name] = self.artificial_isha(d, zeta, day, nxt, t_m, h_app)
                regime = "artificial"
            info[name] = regime
        return out, info

    def artificial_isha(self, d, zeta, day, nxt, t_m, h_app):
        """Eq. 6.24 (aqrab al-bilad bi-n-nisba) or Eq. 6.29 (in'ikas al-fusul)."""
        if self.opts["taqdir"] == "fusul":
            rday, rnxt = self.day(d, zeta, flip=True), self.day(d + timedelta(days=1), zeta, flip=True)
        else:
            phi = self.opts["phi_ref_red"] if h_app == -17.0 else self.opts["phi_ref_white"]
            rday, rnxt = self.day(d, zeta, phi=phi), self.day(d + timedelta(days=1), zeta, phi=phi)
        corr_m = (True, True, True, True, True)
        corr_s = (False, False, True, True, True)
        ref_m = self.simple(rday, 0.0, True, True, corr_m)
        ref_i = self.simple(rday, h_app, True, True, (True, True, True, False, True))
        ref_s = 24.0 + self.simple(rnxt, 0.0, False, True, corr_s)
        own_s = 24.0 + self.simple(nxt, 0.0, False, True, corr_s)
        if ref_i is None:
            return None
        return ceil_minute(t_m + (ref_i - ref_m) * (own_s - t_m) / (ref_s - ref_m))


def berlin_zone(d: date) -> float:
    """UTC+2 from 31 March to 26 October 2024 (Table B.1), else UTC+1."""
    return 2.0 if date(2024, 3, 31) <= d <= date(2024, 10, 26) else 1.0


COLUMNS = ["imsak", "subh", "isfar", "shuruq", "ishraq", "dahwa", "istiwa", "dhuhr", "asr1", "asr2",
           "isfirar", "maghrib", "nujum", "isha1", "isha2", "thuluth", "nisf"]


def to_minutes(s):
    return int(s[:2]) * 60 + int(s[3:])


def wrap(diff):
    return (diff + 720) % 1440 - 720


def compare(csv_path, opts=None, verbose=False, label=""):
    calc = Calculator(BERLIN, berlin_zone, opts)
    stats = {c: Counter() for c in COLUMNS}
    art_stats = {c: Counter() for c in COLUMNS}
    worst = []
    with open(csv_path, encoding="utf-8") as f:
        for rec in csv.DictReader(f):
            d = date.fromisoformat(rec["date"])
            out, info = calc.row(d)
            art = set(rec["artificial"].split())
            for c in COLUMNS:
                if out[c] is None:
                    diff = None
                else:
                    diff = wrap(out[c] - to_minutes(rec[c]))
                (art_stats if c in art else stats)[c][diff] += 1
                if diff is None or abs(diff) > 1:
                    worst.append((rec["date"], c, fmt(out[c]), rec[c], info.get(c, ""), "*" if c in art else ""))
    print(f"== {label} {opts or ''}")
    for c in COLUMNS:
        s = stats[c]
        total = sum(s.values())
        line = f"{c:8s} exact {s[0]:3d}/{total:3d}  " + " ".join(f"{k:+d}:{v}" for k, v in sorted(s.items(), key=lambda kv: (kv[0] is None, kv[0])) if k not in (0, None))
        if art_stats[c]:
            a = art_stats[c]
            line += "   | artificial: " + " ".join(f"{'none' if k is None else format(k, '+d')}:{v}" for k, v in sorted(a.items(), key=lambda kv: (kv[0] is None, kv[0] or 0)))
        print(line)
    if verbose:
        print(f"-- {len(worst)} cells off by more than one minute")
        for w in worst[:80]:
            print("  ", *w)
    return stats


def table_6_2():
    calc = Calculator(BERLIN, berlin_zone)
    d = date(2024, 9, 16)
    day = calc.day(d, 2.0)
    print("rate - 15 deg/h [arcsec]:", (day.rate - 15) * 3600, "(13.46)")
    for name, theta, ref in (("t0(theta_min)", BERLIN.theta_min, "13:02:19.59"), ("t0(theta_max)", BERLIN.theta_max, "12:59:38.20")):
        t = day.transit(theta)
        print(name, hms(t), f"({ref})", " E:", hms(day._sun(t)[1] / 15))
    h = calc.geometric(day, -19.0, True, True, True, False, True)
    r = day.time_of_altitude(h, False, False)
    print("imsak h", h, "(-19.587056) tau", r[1], "(127.625061) delta", day.delta(r[0]), "(2.491561) t", hms(r[0]), "(04:29:15.81)")
    h = calc.geometric(day, 0.0, True, True, True, True, True)
    r = day.time_of_altitude(h, True, True)
    print("maghrib h", h, "(-1.59) tau", r[1], "(95.582344) delta", day.delta(r[0]), "(2.251619) t", hms(r[0]), "(19:24:33.64)")
    out, info = calc.row(d)
    print(" ".join(f"{c}={fmt(out[c])}" for c in COLUMNS))


def hms(t):
    s = t * 3600
    return f"{int(s // 3600):02d}:{int(s % 3600 // 60):02d}:{s % 60:05.2f}"


if __name__ == "__main__":
    table_6_2()
    if len(sys.argv) > 1:
        compare(sys.argv[1], verbose=True, label="default")
        compare(sys.argv[1], {"subh_plus_alpha_r": True}, label="Q-01: subh = -18 + alpha_r")




