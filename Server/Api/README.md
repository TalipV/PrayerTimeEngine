# Backend of the app (Cloudflare Worker)

The app's own server, `https://prayertimeengine-api.ibnabdullah.workers.dev`. Further functions get
their own routes here, under the same address and the same app key. Today it answers the place
look ups, which run through it instead of calling LocationIQ directly:

| Route | LocationIQ call | Cached for |
|---|---|---|
| `GET /v1/places/search?q=&lang=` | `/autocomplete` | 7 days |
| `GET /v1/places/reverse?lat=&lon=&osmId=&lang=` | `/reverse` | 30 days |
| `GET /v1/timezone?lat=&lon=` | `/timezone` | 6 hours |
| `GET /v1/city-outline?lat=&lon=` | `/reverse?zoom=10&polygon_geojson=1` (Acaroğlu) | 30 days |

The Worker holds the LocationIQ key, filters and converts the answers into the shape of the app's
`BasicPlaceInfo` (this logic was in the app's `PlaceService` before) and caches them for all users
with the Cloudflare Cache API (per data center, free).

## LocationIQ rate limit

LocationIQ's free plan allows 2 requests per second. The Worker spaces its calls by 550 ms and, after
a 429, waits the cooldown LocationIQ asks for and tries again (up to 4 attempts, at most 8 seconds of
waiting per request). Only then does the app get a 429, and its own retry pipeline takes over.

The spacing works per Worker instance. Cloudflare runs several instances that share no memory, so
under real parallel load two instances can still meet at LocationIQ; the retry catches that. A
throttle shared by all instances would need a Durable Object. Cached answers never reach LocationIQ.

## Protection against abuse

- **Rate limit per client IP**: 60 requests per minute (`wrangler.jsonc`, `ratelimits`). Normal use
  of the app stays far below it.
- **LocationIQ's own quota**: as far as known (not verified against the current plan terms), the
  free plan refuses requests above its daily quota instead of charging. Abuse would then make the
  search fail for a while, but cost nothing.
- **App key and User-Agent**: every request must send `X-App-Key` (`APP_KEY` in `wrangler.jsonc`,
  `AppApiKeys.Backend` in the app) and a User-Agent `PrayerTimeEngine/<version>`. The repository is
  public, so this is no secret: it keeps casual misuse away, nothing more.
- **Cloudflare spending limit**: Billing, Spend Management, Workers row, Edit. The smallest amount
  is $0.01. It blocks the Worker once usage beyond the included amounts (10 million requests and
  30 million CPU milliseconds per month) reaches it. Cloudflare says blocking can come slightly late.
- **No logs**: `observability` is off, because Workers Logs are billed separately and the spending
  limit does not cover them.

## Deploy

```
cd Server/Api
npm install
npx wrangler login
npx wrangler secret put LOCATIONIQ_API_KEY
npm run deploy
```

`wrangler deploy` prints the address (`https://prayertimeengine-api.<subdomain>.workers.dev`).
Put it into `AppConfig.BACKEND_BASE_URL` (MAUI project) and into the repository variable
`BACKEND_BASE_URL` for the nightly live tests.

## Tests

- `npm test`: unit tests with recorded LocationIQ answers. GitHub Actions runs them with the type
  check on every push that touches the Worker (`backend-tests.yml`).
- `npm run test:live`: smoke tests against the real LocationIQ API (search, reverse look up, time
  zone, city outline). They run twice a day in `live-api-tests.yml` (job `backend-live-tests`) with
  the repository secret `LOCATIONIQ_API_KEY`, next to the C# live tests that reach LocationIQ
  through the deployed Worker.

## Develop

```
npm test          # unit tests (vitest), use the LocationIQ answers in tests/.../LocationIQTestData
npm run test:live # calls the real LocationIQ API; needs LOCATIONIQ_API_KEY, skipped without it
npm run typecheck
npm run dev       # local Worker; put LOCATIONIQ_API_KEY=... into .dev.vars (not committed)
```
