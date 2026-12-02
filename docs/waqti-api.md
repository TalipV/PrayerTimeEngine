# Waqti API: current setup and open options

## Current setup (since 2026-12-02)

The Waqti provider calls the **official** Waqti REST API **without an API key**:

- `POST https://api.waqti.app/prayer/times_monthCustom`
- Body and response have the same format as the old internal route (`method`, optional
  `overrides.fajrAngle` / `overrides.ishaaAngle`).
- Requests without a key are rate-limited. Waqti does not publish the limit. One request returns
  a whole month and is cached on the device, so the app needs few requests.

Until 2026-12-01 the app used the internal route of the website
(`https://www.waqti.app/api/quarkus/prayer/times_monthCustom`). Waqti removed it; the new internal
route (`/api/prayer/prayer/times_monthCustom`) answers automated requests with HTTP 403 and points
to `https://api.waqti.app`. The scheduled live API tests caught this on 2026-12-02.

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
