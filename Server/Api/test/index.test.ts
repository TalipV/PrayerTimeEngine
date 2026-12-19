import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { beforeEach, describe, expect, it } from "vitest";
import { handleRequest, type Dependencies, type Env, type ResponseCache } from "../src/index";
import { LocationIQThrottle, type Clock } from "../src/locationIQ";
import type { Place } from "../src/places";

// the LocationIQ answers the app's C# tests use as well
const TEST_DATA = join(dirname(fileURLToPath(import.meta.url)), "../../../tests/PrayerTimeEngine.Core.Tests.Common/TestData/LocationIQTestData");
const readTestData = (name: string) => readFileSync(join(TEST_DATA, name), "utf8");

class MemoryCache implements ResponseCache {
  readonly entries = new Map<string, Response>();

  async match(request: Request) {
    return this.entries.get(request.url)?.clone();
  }

  async put(request: Request, response: Response) {
    this.entries.set(request.url, response);
  }
}

let cache: MemoryCache;
let outgoing: Request[];
let answer: (request: Request) => Response;
let dependencies: Dependencies;
let clock: Clock & { time: number; sleeps: number[] };
const env: Env = { LOCATIONIQ_API_KEY: "test-key" };

beforeEach(() => {
  cache = new MemoryCache();
  outgoing = [];
  answer = () => new Response("[]");
  clock = {
    time: 1_000_000,
    sleeps: [],
    now() {
      return this.time;
    },
    async sleep(milliseconds) {
      this.sleeps.push(milliseconds);
      this.time += milliseconds;
    },
  };
  dependencies = {
    throttle: new LocationIQThrottle(clock),
    fetch: async (request) => {
      outgoing.push(request);
      return answer(request);
    },
    cache,
    waitUntil: () => {},
  };
});

const get = (path: string, environment: Env = env, headers: Record<string, string> = {}) =>
  handleRequest(new Request(`https://place-api.example${path}`, { headers }), environment, dependencies);

describe("search", () => {
  it("converts the LocationIQ places into the app's places", async () => {
    answer = () => new Response(readTestData("SearchedPlacesInfoCologneGrandMosqueAddress.txt"));

    const response = await get("/v1/places/search?q=Venloer%20Str.%20160%2C%2050823%20K%C3%B6ln&lang=en");

    expect(response.status).toBe(200);
    const places = (await response.json()) as Place[];
    expect(places).toHaveLength(2);
    expect(places[0]).toEqual({
      externalId: "151467218",
      latitude: "50.9457534",
      longitude: "6.92839361",
      languageCode: "en",
      country: "Germany",
      state: "North Rhine-Westphalia",
      city: "Cologne",
      cityDistrict: "Ehrenfeld",
      postCode: "50823",
      street: "Venloer Straße 160",
    });
    expect(places[1]).toMatchObject({ externalId: "2603567246", latitude: "50.9460574", longitude: "6.9281253" });

    const sent = new URL(outgoing[0]!.url);
    expect(sent.pathname).toBe("/v1/autocomplete");
    expect(sent.searchParams.get("key")).toBe("test-key");
    expect(sent.searchParams.get("accept-language")).toBe("en");
    expect(sent.searchParams.get("addressdetails")).toBe("1");
  });

  it("turns missing district, post code and street of a whole city into empty texts", async () => {
    answer = () =>
      new Response(
        JSON.stringify([
          {
            osm_id: "62496",
            lat: "50.0820384",
            lon: "8.2416556",
            address: { city: "Wiesbaden", state: "Hessen", country: "Deutschland", country_code: "de" },
          },
        ]),
      );

    const places = (await (await get("/v1/places/search?q=Wiesbaden&lang=de")).json()) as Place[];

    expect(places).toEqual([
      expect.objectContaining({ city: "Wiesbaden", country: "Deutschland", cityDistrict: "", postCode: "", street: "" }),
    ]);
  });

  it("leaves out places without a city or a country", async () => {
    answer = () =>
      new Response(
        JSON.stringify([
          { osm_id: "1", lat: "1", lon: "1", address: { state: "Tirol", country: "Österreich" } },
          { osm_id: "2", lat: "1", lon: "1", address: { city: "Nowhere" } },
          { osm_id: "3", lat: "1", lon: "1", address: { city: "Innsbruck", country: "Österreich" } },
        ]),
      );

    const places = (await (await get("/v1/places/search?q=Innsbruck&lang=de")).json()) as Place[];

    expect(places.map((place) => place.externalId)).toEqual(["3"]);
  });

  it("answers an empty list when LocationIQ finds nothing (404)", async () => {
    answer = () => new Response('{"error":"Unable to geocode"}', { status: 404 });

    const response = await get("/v1/places/search?q=xyz&lang=de");

    expect(response.status).toBe(200);
    expect(await response.json()).toEqual([]);
  });

  it("asks LocationIQ only once for the same search, however it is written", async () => {
    answer = () => new Response(readTestData("SearchedPlacesInfoCologneGrandMosqueAddress.txt"));

    await get("/v1/places/search?q=K%C3%B6ln&lang=de");
    const second = await get("/v1/places/search?q=%20%20k%C3%B6ln%20&lang=DE");

    expect(outgoing).toHaveLength(1);
    expect(second.status).toBe(200);
    expect((await second.json()) as Place[]).toHaveLength(2);
  });

  it("does not share the cache between languages", async () => {
    await get("/v1/places/search?q=Wien&lang=de");
    await get("/v1/places/search?q=Wien&lang=tr");

    expect(outgoing).toHaveLength(2);
  });
});

describe("reverse", () => {
  it("keeps a missing city as null so the app can fall back to the state", async () => {
    answer = () =>
      new Response(JSON.stringify({ osm_id: "5", lat: "47.1", lon: "11.2", address: { state: "Tirol", country: "Österreich" } }));

    const place = (await (await get("/v1/places/reverse?lat=47.1&lon=11.2&osmId=5&lang=tr")).json()) as Place;

    expect(place.city).toBeNull();
    expect(place.state).toBe("Tirol");
  });

  it("converts the reverse look up", async () => {
    answer = () => new Response(readTestData("PlaceInfoByPlaceData.txt"));

    const place = (await (await get("/v1/places/reverse?lat=50.9457534&lon=6.92839361&osmId=151467218&lang=de")).json()) as Place;

    expect(place).toMatchObject({
      externalId: "151467218",
      latitude: "50.9457534",
      longitude: "6.928393614248124",
      city: "Köln",
      cityDistrict: "Ehrenfeld",
      country: "Deutschland",
      postCode: "50823",
      street: "Venloer Straße 160",
      languageCode: "de",
    });
    const sent = new URL(outgoing[0]!.url);
    expect(sent.pathname).toBe("/v1/reverse");
    expect(sent.searchParams.get("osm_id")).toBe("151467218");
  });
});

describe("timezone", () => {
  it("converts the time zone", async () => {
    answer = () => new Response(readTestData("TimezoneInfoCET.txt"));

    const response = await get("/v1/timezone?lat=1&lon=1");

    expect(await response.json()).toEqual({ name: "Central European Time", shortName: "CET", utcOffsetSeconds: 3600 });
  });
});

describe("city outline", () => {
  it("passes the border on as GeoJSON", async () => {
    const geoJson = { type: "Polygon", coordinates: [[[13.1, 52.3], [13.7, 52.3], [13.7, 52.7], [13.1, 52.3]]] };
    answer = () => new Response(JSON.stringify({ display_name: "Berlin, Deutschland", geojson: geoJson }));

    const response = await get("/v1/city-outline?lat=52.51861&lon=13.40833");

    expect(await response.json()).toEqual({ displayName: "Berlin, Deutschland", geoJson });
    const sent = new URL(outgoing[0]!.url);
    expect(sent.searchParams.get("zoom")).toBe("10");
    expect(sent.searchParams.get("polygon_geojson")).toBe("1");
  });
});

describe("errors and protection", () => {
  it.each([
    [429, 429],
    [404, 404],
    [401, 502],
    [503, 502],
  ])("LocationIQ HTTP %i becomes HTTP %i", async (locationIQStatus, expectedStatus) => {
    answer = () => new Response("", { status: locationIQStatus, headers: { "Retry-After": "5" } });

    const response = await get("/v1/timezone?lat=1&lon=1");

    expect(response.status).toBe(expectedStatus);
    expect(cache.entries.size).toBe(0);
  });

  it("passes on the Retry-After of LocationIQ when waiting would take too long", async () => {
    answer = () => new Response("", { status: 429, headers: { "Retry-After": "60" } });

    const response = await get("/v1/timezone?lat=1&lon=1");

    expect(response.status).toBe(429);
    expect(response.headers.get("Retry-After")).toBe("60");
    expect(outgoing).toHaveLength(1);
  });

  it("waits the cooldown of LocationIQ after a 429 and tries again", async () => {
    let calls = 0;
    answer = () =>
      ++calls === 1
        ? new Response("", { status: 429, headers: { "Retry-After": "1" } })
        : new Response(readTestData("TimezoneInfoCET.txt"));

    const response = await get("/v1/timezone?lat=1&lon=1");

    expect(response.status).toBe(200);
    expect(outgoing).toHaveLength(2);
    expect(clock.sleeps).toEqual([1_000]);
  });

  it("gives up after a few attempts and answers 429", async () => {
    answer = () => new Response("", { status: 429 });

    const response = await get("/v1/timezone?lat=1&lon=1");

    expect(response.status).toBe(429);
    expect(outgoing).toHaveLength(4);
  });

  it("gives every request to LocationIQ its own slot, at least 550 ms after the one before", async () => {
    const throttle = new LocationIQThrottle({ now: () => 1_000_000, sleep: async () => {} });

    const waits = await Promise.all([throttle.waitForTurn(), throttle.waitForTurn(), throttle.waitForTurn()]);

    expect(waits).toEqual([0, 550, 1_100]);
  });

  it("keeps the next request back until the cooldown is over", async () => {
    const throttle = new LocationIQThrottle({ now: () => 1_000_000, sleep: async () => {} });

    throttle.coolDown(3_000);

    expect(await throttle.waitForTurn()).toBe(3_000);
  });

  it("answers 502 when LocationIQ cannot be reached", async () => {
    dependencies.fetch = async () => {
      throw new TypeError("fetch failed");
    };

    expect((await get("/v1/timezone?lat=1&lon=1")).status).toBe(502);
  });

  it.each([
    "/v1/places/search?lang=de",
    "/v1/places/search?q=K%C3%B6ln&lang=deutsch",
    "/v1/timezone?lat=abc&lon=1",
    "/v1/places/reverse?lat=1&lon=1&osmId=x1&lang=de",
  ])("rejects invalid parameters: %s", async (path) => {
    expect((await get(path)).status).toBe(400);
    expect(outgoing).toHaveLength(0);
  });

  it("answers 404 for an unknown path", async () => {
    expect((await get("/v1/unknown")).status).toBe(404);
  });

  it("requires the app key and the app's User-Agent when a key is configured", async () => {
    const protectedEnv: Env = { ...env, APP_KEY: "secret" };
    const app = { "X-App-Key": "secret", "User-Agent": "PrayerTimeEngine/0.4.2" };
    answer = () => new Response(readTestData("TimezoneInfoCET.txt"));

    expect((await get("/v1/timezone?lat=1&lon=1", protectedEnv)).status).toBe(401);
    expect((await get("/v1/timezone?lat=1&lon=1", protectedEnv, { ...app, "X-App-Key": "wrong" })).status).toBe(401);
    expect((await get("/v1/timezone?lat=1&lon=1", protectedEnv, { ...app, "User-Agent": "curl/8.5.0" })).status).toBe(401);
    expect((await get("/v1/timezone?lat=1&lon=1", protectedEnv, { "X-App-Key": "secret" })).status).toBe(401);
    expect((await get("/v1/timezone?lat=1&lon=1", protectedEnv, app)).status).toBe(200);
    expect(outgoing).toHaveLength(1);
  });

  it("answers 429 when a client exceeds its rate limit", async () => {
    const limitedEnv: Env = { ...env, CLIENT_RATE_LIMITER: { limit: async () => ({ success: false }) } };

    const response = await get("/v1/timezone?lat=1&lon=1", limitedEnv);

    expect(response.status).toBe(429);
    expect(outgoing).toHaveLength(0);
  });
});
