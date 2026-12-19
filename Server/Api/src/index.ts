// Place look ups of the PrayerTimeEngine app: search, reverse look up, time zone and city outline.
// The Worker holds the LocationIQ key, converts the answers into the shapes the app stores, and
// caches them for all users (Cloudflare Cache API, per data center).

import { LocationIQClient, LocationIQError, LocationIQThrottle, systemClock, type FetchFunction } from "./locationIQ";
import { toCityOutline, toPlace, toSearchResults, toTimezone } from "./places";

/** Rate limiting binding of Cloudflare (wrangler.jsonc, "ratelimits"). */
export interface RateLimiter {
  limit(options: { key: string }): Promise<{ success: boolean }>;
}

export interface Env {
  LOCATIONIQ_API_KEY: string;
  /** If set, every request must send it in the X-App-Key header and a User-Agent of the app. */
  APP_KEY?: string;
  CLIENT_RATE_LIMITER?: RateLimiter;
}

/** The parts of the Cache API the Worker uses, so tests can replace it. */
export interface ResponseCache {
  match(request: Request): Promise<Response | undefined>;
  put(request: Request, response: Response): Promise<void>;
}

export interface Dependencies {
  fetch: FetchFunction;
  cache: ResponseCache;
  throttle: LocationIQThrottle;
  waitUntil(promise: Promise<unknown>): void;
}

/** One throttle per Worker instance: it lives as long as the instance and is shared by its requests. */
const locationIQThrottle = new LocationIQThrottle(systemClock);

const HOUR_SECONDS = 60 * 60;
const DAY_SECONDS = 24 * HOUR_SECONDS;

/** How long answers are cached. Places and borders hardly change; the UTC offset changes with summer time. */
const CACHE_SECONDS = {
  search: 7 * DAY_SECONDS,
  reverse: 30 * DAY_SECONDS,
  timezone: 6 * HOUR_SECONDS,
  cityOutline: 30 * DAY_SECONDS,
} as const;

/** The app sends "PrayerTimeEngine/<version>". */
const APP_USER_AGENT_PATTERN = /^PrayerTimeEngine\/\d+(\.\d+)*/;

const MAX_SEARCH_TERM_LENGTH = 200;
const LANGUAGE_PATTERN = /^[a-z]{2,3}(-[a-z]{2})?$/;
const COORDINATE_PATTERN = /^-?\d{1,3}(\.\d{1,20})?$/;
const OSM_ID_PATTERN = /^\d{1,20}$/;

class BadRequestError extends Error {}

export default {
  fetch(request: Request, env: Env, context: ExecutionContext): Promise<Response> {
    return handleRequest(request, env, {
      fetch: (outgoing) => fetch(outgoing),
      cache: caches.default,
      throttle: locationIQThrottle,
      waitUntil: (promise) => context.waitUntil(promise),
    });
  },
} satisfies ExportedHandler<Env>;

export async function handleRequest(request: Request, env: Env, dependencies: Dependencies): Promise<Response> {
  if (request.method !== "GET") {
    return errorResponse(405, "Only GET is supported");
  }

  // simple checks against casual misuse; anyone who reads the app's code can pass them
  if (env.APP_KEY) {
    if (request.headers.get("X-App-Key") !== env.APP_KEY) {
      return errorResponse(401, "Missing or wrong X-App-Key");
    }
    if (!APP_USER_AGENT_PATTERN.test(request.headers.get("User-Agent") ?? "")) {
      return errorResponse(401, "Unknown client");
    }
  }

  if (env.CLIENT_RATE_LIMITER) {
    const clientIP = request.headers.get("CF-Connecting-IP") ?? "unknown";
    const { success } = await env.CLIENT_RATE_LIMITER.limit({ key: clientIP });
    if (!success) {
      return errorResponse(429, "Too many requests", { "Retry-After": "60" });
    }
  }

  const url = new URL(request.url);
  try {
    const route = resolveRoute(url);
    if (!route) {
      return errorResponse(404, "Unknown path");
    }

    // the normalized parameters make up the cache key, so "Köln" and " köln " share one entry
    const cacheKey = new Request(`https://place-api.cache${url.pathname}?${route.cacheKey}`);
    const cached = await dependencies.cache.match(cacheKey);
    if (cached) {
      return cached;
    }

    const client = new LocationIQClient(env.LOCATIONIQ_API_KEY, dependencies.fetch, dependencies.throttle);
    const body = await route.load(client);
    const response = jsonResponse(body, route.cacheSeconds);
    dependencies.waitUntil(dependencies.cache.put(cacheKey, response.clone()));
    return response;
  } catch (error) {
    return toErrorResponse(error);
  }
}

interface Route {
  cacheKey: string;
  cacheSeconds: number;
  load(client: LocationIQClient): Promise<unknown>;
}

function resolveRoute(url: URL): Route | null {
  const parameters = url.searchParams;

  switch (url.pathname) {
    case "/v1/places/search": {
      const searchTerm = normalizeSearchTerm(required(parameters, "q"));
      const language = readLanguage(parameters);
      return {
        cacheKey: new URLSearchParams({ q: searchTerm, lang: language }).toString(),
        cacheSeconds: CACHE_SECONDS.search,
        load: async (client) => toSearchResults(await client.search(searchTerm, language), language),
      };
    }
    case "/v1/places/reverse": {
      const latitude = readCoordinate(parameters, "lat");
      const longitude = readCoordinate(parameters, "lon");
      const osmID = readPattern(parameters, "osmId", OSM_ID_PATTERN);
      const language = readLanguage(parameters);
      return {
        cacheKey: new URLSearchParams({ lat: latitude, lon: longitude, osmId: osmID, lang: language }).toString(),
        cacheSeconds: CACHE_SECONDS.reverse,
        load: async (client) => toPlace(await client.reverse(latitude, longitude, osmID, language), language),
      };
    }
    case "/v1/timezone": {
      const latitude = readCoordinate(parameters, "lat");
      const longitude = readCoordinate(parameters, "lon");
      return {
        cacheKey: new URLSearchParams({ lat: latitude, lon: longitude }).toString(),
        cacheSeconds: CACHE_SECONDS.timezone,
        load: async (client) => toTimezone(await client.timezone(latitude, longitude)),
      };
    }
    case "/v1/city-outline": {
      const latitude = readCoordinate(parameters, "lat");
      const longitude = readCoordinate(parameters, "lon");
      return {
        cacheKey: new URLSearchParams({ lat: latitude, lon: longitude }).toString(),
        cacheSeconds: CACHE_SECONDS.cityOutline,
        load: async (client) => toCityOutline(await client.cityOutline(latitude, longitude)),
      };
    }
    default:
      return null;
  }
}

function required(parameters: URLSearchParams, name: string): string {
  const value = parameters.get(name);
  if (value === null || value.trim() === "") {
    throw new BadRequestError(`Parameter '${name}' is missing`);
  }
  return value;
}

function readPattern(parameters: URLSearchParams, name: string, pattern: RegExp): string {
  const value = required(parameters, name).trim();
  if (!pattern.test(value)) {
    throw new BadRequestError(`Parameter '${name}' is invalid`);
  }
  return value;
}

function readCoordinate(parameters: URLSearchParams, name: string): string {
  return readPattern(parameters, name, COORDINATE_PATTERN);
}

function readLanguage(parameters: URLSearchParams): string {
  const language = required(parameters, "lang").trim().toLowerCase();
  if (!LANGUAGE_PATTERN.test(language)) {
    throw new BadRequestError("Parameter 'lang' is invalid");
  }
  return language;
}

function normalizeSearchTerm(searchTerm: string): string {
  const normalized = searchTerm.trim().replace(/\s+/g, " ").toLowerCase();
  if (normalized.length > MAX_SEARCH_TERM_LENGTH) {
    throw new BadRequestError("Parameter 'q' is too long");
  }
  return normalized;
}

function jsonResponse(body: unknown, cacheSeconds: number): Response {
  return new Response(JSON.stringify(body), {
    status: 200,
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": `public, max-age=${cacheSeconds}`,
    },
  });
}

function errorResponse(status: number, message: string, headers: Record<string, string> = {}): Response {
  return new Response(JSON.stringify({ error: message }), {
    status,
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store", ...headers },
  });
}

/**
 * LocationIQ failures the app can act on keep their status: 404 (no such place) and 429 (quota,
 * with Retry-After). A rejected key or a server error of LocationIQ is a fault behind the Worker
 * for the app: 502.
 */
function toErrorResponse(error: unknown): Response {
  if (error instanceof BadRequestError) {
    return errorResponse(400, error.message);
  }

  if (error instanceof LocationIQError) {
    if (error.status === 404) {
      return errorResponse(404, "Place not found");
    }
    if (error.status === 429) {
      return errorResponse(429, "LocationIQ quota exceeded", error.retryAfter ? { "Retry-After": error.retryAfter } : {});
    }
    return errorResponse(502, error.message);
  }

  return errorResponse(502, "LocationIQ could not be reached");
}
