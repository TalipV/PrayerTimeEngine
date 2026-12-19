// The parts of the LocationIQ responses this Worker reads, and the calls it makes.
// LocationIQ runs Nominatim on OpenStreetMap data: https://docs.locationiq.com/

export const LOCATIONIQ_BASE_URL = "https://eu1.locationiq.com/v1/";

/** Most places a search returns. */
export const MAX_SEARCH_RESULTS = 10;

export interface LocationIQAddress {
  city?: string;
  state?: string;
  country?: string;
  country_code?: string;
  road?: string;
  neighbourhood?: string;
  suburb?: string;
  postcode?: string;
  house_number?: string;
}

export interface LocationIQPlace {
  osm_id: string;
  lat: string;
  lon: string;
  address?: LocationIQAddress;
}

export interface LocationIQTimezoneResponse {
  timezone: {
    name: string;
    short_name: string;
    offset_sec: number;
  };
}

export interface LocationIQOutlineResponse {
  display_name?: string;
  /** GeoJSON geometry of the border: a Polygon or a MultiPolygon, for small places a Point. */
  geojson?: unknown;
}

/** A failed call to LocationIQ, with the status the Worker passes on to the app. */
export class LocationIQError extends Error {
  constructor(
    readonly status: number,
    readonly retryAfter: string | null,
  ) {
    super(`LocationIQ answered HTTP ${status}`);
  }
}

export type FetchFunction = (request: Request) => Promise<Response>;

/** Least time between two requests to LocationIQ: the free plan allows 2 per second. */
export const MIN_REQUEST_INTERVAL_MS = 550;

/** Cooldown after a 429 without Retry-After. */
export const DEFAULT_COOLDOWN_MS = 1_000;

/** Longest the Worker waits for LocationIQ within one request before it passes the 429 on. */
export const MAX_TOTAL_WAIT_MS = 8_000;

/** Attempts per request (the first one and the retries after a 429). */
export const MAX_ATTEMPTS = 4;

export interface Clock {
  now(): number;
  sleep(milliseconds: number): Promise<void>;
}

export const systemClock: Clock = {
  now: () => Date.now(),
  sleep: (milliseconds) => new Promise((resolve) => setTimeout(resolve, milliseconds)),
};

/**
 * Spaces the requests to LocationIQ and keeps a cooldown after a 429.
 *
 * It works per Worker instance: Cloudflare runs several instances (and one per data center), which
 * share no memory. Requests of different instances can therefore still meet at LocationIQ; the retry
 * after a 429 catches that. A throttle shared by all instances would need a Durable Object.
 */
export class LocationIQThrottle {
  private nextFreeSlot = 0;

  constructor(private readonly clock: Clock) {}

  /** Waits until this request may go out; returns the time waited. */
  async waitForTurn(): Promise<number> {
    const now = this.clock.now();
    const slot = Math.max(now, this.nextFreeSlot);
    this.nextFreeSlot = slot + MIN_REQUEST_INTERVAL_MS;
    const wait = slot - now;
    if (wait > 0) {
      await this.clock.sleep(wait);
    }
    return wait;
  }

  /** No request before the cooldown is over. */
  coolDown(milliseconds: number): void {
    this.nextFreeSlot = Math.max(this.nextFreeSlot, this.clock.now() + milliseconds);
  }
}

export class LocationIQClient {
  constructor(
    private readonly apiKey: string,
    private readonly fetchFunction: FetchFunction,
    private readonly throttle: LocationIQThrottle,
  ) {}

  /** Places matching a search text; an empty list if there is none (LocationIQ answers 404 then). */
  async search(searchTerm: string, language: string): Promise<LocationIQPlace[]> {
    try {
      return await this.get<LocationIQPlace[]>("autocomplete", {
        q: searchTerm,
        "accept-language": language,
        addressdetails: "1",
        limit: String(MAX_SEARCH_RESULTS),
      });
    } catch (error) {
      if (error instanceof LocationIQError && error.status === 404) {
        return [];
      }
      throw error;
    }
  }

  reverse(latitude: string, longitude: string, osmID: string, language: string): Promise<LocationIQPlace> {
    return this.get<LocationIQPlace>("reverse", {
      lat: latitude,
      lon: longitude,
      osm_id: osmID,
      "accept-language": language,
    });
  }

  timezone(latitude: string, longitude: string): Promise<LocationIQTimezoneResponse> {
    return this.get<LocationIQTimezoneResponse>("timezone", { lat: latitude, lon: longitude });
  }

  /** The city (zoom level 10 of Nominatim) around a point, with its border as GeoJSON. */
  cityOutline(latitude: string, longitude: string): Promise<LocationIQOutlineResponse> {
    return this.get<LocationIQOutlineResponse>("reverse", {
      lat: latitude,
      lon: longitude,
      zoom: "10",
      polygon_geojson: "1",
    });
  }

  private async get<T>(path: string, parameters: Record<string, string>): Promise<T> {
    const url = new URL(path, LOCATIONIQ_BASE_URL);
    url.searchParams.set("format", "json");
    for (const [name, value] of Object.entries(parameters)) {
      url.searchParams.set(name, value);
    }
    url.searchParams.set("key", this.apiKey);

    let waited = 0;
    for (let attempt = 1; ; attempt++) {
      waited += await this.throttle.waitForTurn();

      const response = await this.fetchFunction(new Request(url.toString(), { headers: { Accept: "application/json" } }));
      if (response.ok) {
        return (await response.json()) as T;
      }

      const retryAfter = response.headers.get("Retry-After");
      if (response.status !== 429) {
        throw new LocationIQError(response.status, retryAfter);
      }

      // too many requests: wait the cooldown LocationIQ asks for and try again, as long as the
      // app's request does not take too long (the app waits at most 20 seconds per attempt)
      const cooldown = readRetryAfterMilliseconds(retryAfter) ?? DEFAULT_COOLDOWN_MS;
      this.throttle.coolDown(cooldown);
      if (attempt >= MAX_ATTEMPTS || waited + cooldown > MAX_TOTAL_WAIT_MS) {
        throw new LocationIQError(429, retryAfter);
      }
    }
  }
}

/** Retry-After in seconds (LocationIQ does not send the date form). */
function readRetryAfterMilliseconds(retryAfter: string | null): number | null {
  const seconds = Number(retryAfter);
  return retryAfter !== null && retryAfter.trim() !== "" && Number.isFinite(seconds) && seconds >= 0 ? seconds * 1_000 : null;
}
