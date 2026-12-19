// Conversion of the LocationIQ answers into the shapes the app stores.
// This logic was in the app's PlaceService (C#) before; the app now only reads these shapes.

import type { LocationIQOutlineResponse, LocationIQPlace, LocationIQTimezoneResponse } from "./locationIQ";

/** A place as the app stores it (BasicPlaceInfo in the app). Coordinates stay texts to keep every digit. */
export interface Place {
  externalId: string;
  latitude: string;
  longitude: string;
  languageCode: string;
  /** null if LocationIQ has none (only possible outside the search). */
  country: string | null;
  state: string | null;
  /** null if LocationIQ has none: the app then falls back to the state. */
  city: string | null;
  cityDistrict: string;
  postCode: string;
  street: string;
}

export interface Timezone {
  name: string;
  shortName: string;
  utcOffsetSeconds: number;
}

export interface CityOutline {
  displayName: string | null;
  geoJson: unknown;
}

/**
 * LocationIQ leaves out every address part it does not have, e.g. the district, post code and
 * street when a whole city ("Wiesbaden") is selected. Those parts become empty texts because the
 * app's database columns do not allow NULL. Country and city stay as they are: places without them
 * are filtered out of the search, and the app's providers fall back from a missing city to the state.
 */
export function toPlace(place: LocationIQPlace, languageCode: string): Place {
  const address = place.address ?? {};
  return {
    externalId: place.osm_id,
    latitude: place.lat,
    longitude: place.lon,
    languageCode,
    country: address.country ?? null,
    state: address.state ?? null,
    city: address.city ?? null,
    cityDistrict: address.suburb ?? address.neighbourhood ?? "",
    postCode: address.postcode ?? "",
    street: `${address.road ?? ""} ${address.house_number ?? ""}`.trim(),
  };
}

/** Search results the app can use: only places with a city and a country. */
export function toSearchResults(places: LocationIQPlace[], languageCode: string): Place[] {
  return places
    .map((place) => toPlace(place, languageCode))
    .filter((place) => (place.city ?? "").trim() !== "" && (place.country ?? "").trim() !== "");
}

export function toTimezone(response: LocationIQTimezoneResponse): Timezone {
  return {
    name: response.timezone.name,
    shortName: response.timezone.short_name,
    utcOffsetSeconds: response.timezone.offset_sec,
  };
}

export function toCityOutline(response: LocationIQOutlineResponse): CityOutline {
  return {
    displayName: response.display_name ?? null,
    geoJson: response.geojson ?? null,
  };
}
