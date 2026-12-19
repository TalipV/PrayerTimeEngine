// Smoke tests against the real LocationIQ API: they only check that each call the Worker makes still
// answers and the answer still roughly has the expected shape. They run nightly (live-api-tests
// workflow), never in the normal build. Without the LOCATIONIQ_API_KEY environment variable they
// fail, so a missing repository secret cannot hide an outage.

import { beforeAll, describe, expect, it } from "vitest";
import { LocationIQClient, LocationIQThrottle, systemClock } from "../../src/locationIQ";
import { toCityOutline, toPlace, toSearchResults, toTimezone } from "../../src/places";

const apiKey = process.env.LOCATIONIQ_API_KEY;

// one throttle for all tests, like in the Worker: LocationIQ's free plan allows 2 requests per second
const client = new LocationIQClient(apiKey ?? "", (request) => fetch(request), new LocationIQThrottle(systemClock));

const TIMEOUT_MS = 30_000;

describe("LocationIQ (live)", () => {
  beforeAll(() => {
    if (!apiKey) {
      throw new Error("LOCATIONIQ_API_KEY is not set (repository secret in the live-api-tests workflow)");
    }
  });

  it("search finds Innsbruck in Austria", { timeout: TIMEOUT_MS }, async () => {
    const places = toSearchResults(await client.search("Innsbruck", "de"), "de");

    expect(places).not.toHaveLength(0);
    expect(places).toContainEqual(expect.objectContaining({ city: "Innsbruck", country: "Österreich" }));
  });

  it("reverse look up returns the place with its address in the asked language", { timeout: TIMEOUT_MS }, async () => {
    // Innsbruck, as found by the search
    const place = toPlace(await client.reverse("47.2695153", "11.3971372", "8182617", "tr"), "tr");

    expect(place.country).toBe("Avusturya");
    expect(place.latitude).toMatch(/^47\./);
    expect(place.longitude).toMatch(/^11\./);
  });

  it("time zone of Innsbruck is Europe/Vienna", { timeout: TIMEOUT_MS }, async () => {
    const timezone = toTimezone(await client.timezone("47.2692", "11.4041"));

    expect(timezone.name).toBe("Europe/Vienna");
    expect([3_600, 7_200]).toContain(timezone.utcOffsetSeconds);
  });

  it("city outline of Berlin is a polygon around the city", { timeout: TIMEOUT_MS }, async () => {
    // Red City Hall, as in the C# live test of the Acaroglu provider
    const outline = toCityOutline(await client.cityOutline("52.51861", "13.40833"));

    expect(outline.displayName).toContain("Berlin");
    expect(outline.geoJson).toEqual(expect.objectContaining({ type: expect.stringMatching(/^(Multi)?Polygon$/) }));
  });
});
