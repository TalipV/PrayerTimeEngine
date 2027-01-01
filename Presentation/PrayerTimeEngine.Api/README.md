# PrayerTimeEngine API (ASP.NET Core)

The engine as a web API: a second presentation ring next to the MAUI app, on top of the same
Application and Infrastructure. Meant for a small server (e.g. a VPS) running 24/7.

## Routes

The app gets every place and prayer time from here (`AppConfig.BACKEND_BASE_URL`). Place look ups:

| Route | Answer | Cached for |
|---|---|---|
| `GET /v1/places/search?q=&lang=` | places (only with city and country) | 7 days |
| `GET /v1/places/reverse?lat=&lon=&osmId=&lang=` | one place | 30 days |
| `GET /v1/timezone?lat=&lon=` | `{ name, shortName, utcOffsetSeconds }` | 6 hours |
| `GET /v1/city-outline?lat=&lon=` | `{ displayName, geoJson }` | not cached (large, asked once per place) |

Prayer times (stateless: the caller sends place and settings, no profiles):

| Route | Answer |
|---|---|
| `GET /v1/access` | `{ answersVersion }` if the token is valid and the app recent enough; the value changes with every new server version, the app then drops its stored times |
| `POST /v1/prayer-times/derived` | times that follow from the others of a day (middle and thirds of the night, ...): `{ timezone, times, configurations }` → `{ times }` |
| `POST /v1/location-data` | what a provider needs to know about a place (`{ provider, place }` → `{ locationData }`, null if it does not know the place) |
| `POST /v1/prayer-times/dynamic` | times of one provider for one day and place |
| `POST /v1/prayer-times/profile` | all times of a whole profile in one request, for other programs (see below) |
| `GET /v1/mosques/{Mawaqit\|MyMosq}?id=` | identifier and name of a mosque |
| `GET /v1/prayer-times/mosque/{Mawaqit\|MyMosq}/{externalId}?date=yyyy-MM-dd` | times of a mosque |
| `GET /health` | `Healthy` (no token needed) |
| `/admin` | web page to manage the access tokens (user name `admin` and the password below) |

Every `/v1` request needs an access token in the header `X-App-Key`. A token opens only its own area
(`ApiArea`; so far only PrayerTimeEngine), and each area has its own tab on `/admin`. There tokens are created,
renamed, renewed (new text, the old one stops working at once), given another last valid day (UTC) and
switched off and on. A token is shown
only once: the file with the tokens (`<database>.tokens.json`, next to the database) holds hashes.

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

Instead of `place`, the answer of `/v1/location-data` can be sent as `locationData` together with
`timezone`; that saves the look up (the app does this).

Answer: `{ "provider": "Fazilet", "date": "2026-12-20", "timezone": "Europe/Vienna",
"times": [ { "timeType": "FajrEnd", "time": "2026-12-20T07:52:00+01:00" }, ... ] }`. The minute
adjustments are applied; derived times (e.g. `DuhaQuarterOfDay`) come from
`/v1/prayer-times/derived`.

### Other programs, e.g. Home Assistant

`POST /v1/prayer-times/profile` returns what the app shows for a profile: times of several providers, minute
adjustments and derived times. The app creates the request (menu, "Für Home Assistant kopieren": a block for
`configuration.yaml`, only the token has to be put in), so nobody has to write the body by hand:

```json
{
  "timezone": "Europe/Vienna",
  "locationData": [ { "$type": "FaziletLocationData", "countryName": "Avusturya", "cityName": "Innsbruck" } ],
  "configurations": [
    { "$type": "GenericConfig", "timeType": "FajrEnd", "source": "Fazilet", "minuteAdjustment": 2 },
    { "$type": "GenericConfig", "timeType": "DhuhrStart", "source": "Fazilet" },
    { "$type": "GenericConfig", "timeType": "DuhaEnd", "minuteAdjustment": -20 }
  ]
}
```

`date` (yyyy-MM-dd) is optional, without it today in that time zone. Settings without `source` are those of derived times.

Answer: `{ "date": "2027-01-02", "timezone": "Europe/Vienna", "times": { "FajrEnd": "2027-01-02T08:03:00+01:00", ... },
"errors": [] }`. If a provider fails, its times are missing and `errors` says why; only if all fail, the
request fails. Such requests stay in other programs for years: keep accepting this body.

The app sends its version as `X-App-Version`. Is it older than `ApiArea.MinimumAppVersion`, every request
is answered with 426 and the app shows only a page that asks for the update. Raise that version only
together with a change that older app versions cannot cope with.

Errors come as `{ "error": "..." }`: 400 invalid input, 401 missing, expired or disabled token, 403 Acaroğlu switched
off, 404 not found or no times for that day, 429 too many requests (with `Retry-After`), 502/503/504 failure
of a service behind; then `X-Failed-Service` and `X-Failure` name the service and the kind of failure.

## Settings

Environment variables (or `appsettings.json`):

| Variable | Meaning | Default |
|---|---|---|
| `LocationIQ__ApiKey` | LocationIQ key (required) | – |
| `Api__AdminPassword` | password of `/admin`; without it nobody can log in there | – |
| `Api__RequestsPerMinute` | rate limit per client IP | 300 |
| `Api__EnableAcaroglu` | offer the Acaroğlu provider (locked behind a password in the app) | false |
| `Api__DatabasePath` | SQLite file with the providers' caches | `prayertimeengine-api.db` (container: `/data/...`) |

Only warnings and errors are logged, so the log does not show what the users ask for (a failed request does name its mosque).
If a file `<database>.notes.txt` lies beside the database, e.g. `/data/prayertimeengine-api.notes.txt`, `/admin` shows its text.
The database is created or migrated on start. Behind a reverse proxy, `X-Forwarded-For` is trusted
from private networks only (10/8, 172.16/12, 192.168/16).

## Run locally

```
$env:LocationIQ__ApiKey = "<key>"
dotnet run --project Presentation/PrayerTimeEngine.Api
```

## Automatic deployment

Every push to `main` updates the server: when the tests have passed, `android-apk.yml` moves the branch
`api-live` to that commit. The server looks at it every minute (`deploy/`), builds the image and restarts
the API. If the new version does not answer `/health`, the previous one is started again. The app is
released only after the server runs the commit, so an app never meets a server that is too old for it.
Caddy holds requests back while the API restarts (`lb_try_duration`).

- What is running: `https://api.shafii-madhhab.de/deployed/prayertimeengine`; log: `journalctl -u deploy-prayertimeengine`
- `update-caddy` installs the newest Caddy 2 every Monday night.
- Installed by hand, so after a change in `deploy/`: scripts to `/usr/local/bin` (executable), units to
  `/etc/systemd/system`, then `systemctl daemon-reload && systemctl enable --now deploy-prayertimeengine.timer update-caddy.timer`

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
      Api__AdminPassword: ${ADMIN_PASSWORD}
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
and the providers replaced; the place tests use recorded LocationIQ answers.
