# PrayerTimeEngine API (ASP.NET Core)

The engine as a web API: a second presentation ring next to the MAUI app, on top of the same
Application and Infrastructure. Meant for a small server (e.g. a VPS) running 24/7.

## Routes

Place look ups, with the same routes, parameters and JSON as the Cloudflare Worker in `Server/Api`
(the app can use either by changing `AppConfig.BACKEND_BASE_URL`):

| Route | Answer | Cached for |
|---|---|---|
| `GET /v1/places/search?q=&lang=` | places (only with city and country) | 7 days |
| `GET /v1/places/reverse?lat=&lon=&osmId=&lang=` | one place | 30 days |
| `GET /v1/timezone?lat=&lon=` | `{ name, shortName, utcOffsetSeconds }` | 6 hours |
| `GET /v1/city-outline?lat=&lon=` | `{ displayName, geoJson }` | not cached (large, asked once per place) |

Prayer times (stateless: the caller sends place and settings, no profiles):

| Route | Answer |
|---|---|
| `POST /v1/prayer-times/dynamic` | times of one provider for one day and place |
| `GET /v1/prayer-times/mosque/{Mawaqit\|MyMosq}/{externalId}?date=yyyy-MM-dd` | times of a mosque |
| `GET /health` | `Healthy` (no app key needed) |

Example body of `/v1/prayer-times/dynamic` (`place` as the place look ups return it, plus the IANA
time zone; `configurations` are the app's settings per time, `$type` as in the app's export):

```json
{
  "provider": "Fazilet",
  "date": "2026-12-20",
  "place": { "externalId": "8182617", "latitude": 47.2695153, "longitude": 11.3971372, "languageCode": "de",
             "country": "Österreich", "state": "Tirol", "city": "Innsbruck", "timezone": "Europe/Vienna" },
  "configurations": [
    { "$type": "GenericConfig", "timeType": "FajrEnd", "source": "Fazilet" },
    { "$type": "GenericConfig", "timeType": "DhuhrStart", "source": "Fazilet", "minuteAdjustment": 2 }
  ]
}
```

Answer: `{ "provider": "Fazilet", "date": "2026-12-20", "timezone": "Europe/Vienna",
"times": [ { "timeType": "FajrEnd", "time": "2026-12-20T07:52:00+01:00" }, ... ] }`. The minute
adjustments are applied; the simple times the app derives itself (e.g. `DuhaQuarterOfDay`) are not
part of this route yet.

Errors come as `{ "error": "..." }`: 400 invalid input, 401 missing app key, 403 Acaroğlu switched
off, 404 not found, 429 too many requests (with `Retry-After`), 502/504 failure of a service behind.

## Settings

Environment variables (or `appsettings.json`):

| Variable | Meaning | Default |
|---|---|---|
| `LocationIQ__ApiKey` | LocationIQ key (required) | – |
| `Api__AppKey` | if set: every `/v1` request needs it as `X-App-Key` plus a `PrayerTimeEngine/<version>` User-Agent (the app's `AppApiKeys.Backend`) | off |
| `Api__RequestsPerMinute` | rate limit per client IP | 60 |
| `Api__EnableAcaroglu` | offer the Acaroğlu provider (locked behind a password in the app) | false |
| `Api__DatabasePath` | SQLite file with the providers' caches | `prayertimeengine-api.db` (container: `/data/...`) |

The database is created or migrated on start. Behind a reverse proxy, `X-Forwarded-For` is trusted
from private networks only (10/8, 172.16/12, 192.168/16).

## Run locally

```
$env:LocationIQ__ApiKey = "<key>"
dotnet run --project Presentation/PrayerTimeEngine.Api
```

## Run on a server (Docker + Caddy)

Build the image from the repository root:

```
docker build -f Presentation/PrayerTimeEngine.Api/Dockerfile -t prayertimeengine-api .
```

`docker-compose.yml` with Caddy in front, which fetches the HTTPS certificate for the subdomain
itself (the DNS A record of `api.shafii-madhhab.de` must point to the server):

```yaml
services:
  api:
    image: prayertimeengine-api
    restart: unless-stopped
    environment:
      LocationIQ__ApiKey: ${LOCATIONIQ_API_KEY}
      Api__AppKey: Sd-kyuTvn5WYfkOFFcFfwOhOTj3VWWvx
    volumes:
      - api-data:/data
  caddy:
    image: caddy:2
    restart: unless-stopped
    ports: ["80:80", "443:443"]
    volumes:
      - ./Caddyfile:/etc/caddy/Caddyfile
      - caddy-data:/data
volumes:
  api-data:
  caddy-data:
```

`Caddyfile`:

```
api.shafii-madhhab.de {
    reverse_proxy api:8080
}
```

Further apps (e.g. a Hayd calculator) get their own service in the compose file and their own
block in the Caddyfile.

Memory on a small server: workstation GC without background GC and with `ConserveMemory` 5, an
output cache of at most 16 MB (answers up to 256 KB), and a daily job (`CacheCleanupService`) that
deletes the providers' cached times older than 3 days from the database, as the app does.

## Tests

`tests/PrayerTimeEngine.Api.Tests` runs the API in memory (`WebApplicationFactory`) with LocationIQ
and the providers replaced; the place tests use the same LocationIQ answers as the Worker's tests.
