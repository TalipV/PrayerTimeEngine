# Waqti API: current setup and open options

## Current setup (since 2026-12-05)

The Waqti provider calls the **official** Waqti REST API **without an API key**:

- `POST https://api.waqti.app/v1/prayer/times/month`
- Body: `latitude`, `longitude`, `elevation`, `timezone`, `year`, `month`, `method`, optional
  `overrides.fajrAngle` / `overrides.ishaaAngle`. Response: one object per day of the month.
- Only the versioned routes (`/v1/...`) are used. The unversioned `/prayer/...` routes are Waqti's
  "experimental sandbox" and change without notice (see https://api.waqti.app/llms.txt).
- The response no longer has `fajrTomorrow`. The end of Isha (next Fajr) is taken from the Fajr
  of the next day; for the last day of a month the provider loads the next month.
- Requests without a key are rate-limited. Waqti does not publish the limit. One request returns
  a whole month and is cached on the device, so the app needs few requests.

Until 2026-12-01 the app used the internal route of the website
(`https://www.waqti.app/api/quarkus/prayer/times_monthCustom`). Waqti removed it; the new internal
route (`/api/prayer/prayer/times_monthCustom`) answers automated requests with HTTP 403 and points
to `https://api.waqti.app`. The scheduled live API tests caught this on 2026-12-02.

From 2026-12-02 to 2026-12-04 the app used `POST https://api.waqti.app/prayer/times_monthCustom`.
On 2026-12-05 Waqti renamed that unversioned route to `/prayer/times/month` (HTTP 404 on the old
one) and dropped `fajrTomorrow` from the response; the live API tests caught it the same day.

The same update changed some results. The test data in `tests/.../TestData/WaqtiTestData` was
downloaded again on 2026-12-05. For Innsbruck on 2023-07-30: raw times moved by up to about
15 seconds, Asr by 1 minute, and the `Diyanet` method now marks Fajr and Isha as `ValidIjtihad`
with clearly different times (Fajr 03:39 instead of 03:30, Isha 22:42 instead of 22:58 local
time).

API documentation: https://www.waqti.app/developers (OpenAPI: https://api.waqti.app/openapi.json).

## Better option: an authorized `X-API-Key`

Waqti's developer page and terms (https://www.waqti.app/terms, "Rate Limits & API Keys") say that
production third-party integrations must request an authorized `X-API-Key`. Unauthenticated use
works, but is rate-limited. Talip decided on 2026-12-02 to stay without a key for now.

If the rate limit becomes a problem, or to follow the terms fully:

1. Request a key by email. The terms (section 7, "Contact Us") name the address for API keys.
2. Pass the key into `AddInfrastructure(...)` the same way as the LocationIQ key (CI secret,
   composition root in MAUI) and send it as the `X-API-Key` header on the Waqti Refit client
   (`InfrastructureServiceCollectionExtensions`, section `WAQTI`).
3. Note: the key ships inside the APK and can be extracted, the same as the LocationIQ key.

## Attribution

Waqti's developer page states that all data returned by `api.waqti.app` "may be used only when
Waqti (https://www.waqti.app) is clearly credited and linked as the source". This applies with or
without a key. The responses carry an `X-Data-Source: Waqti (https://www.waqti.app)` header.
