/**
 * City routes. `useApi()` prefixes `/api/proxy`.
 *
 * CITIES ARE THE ONE CATALOGUE `CATALOGUE_ROUTES` CANNOT EXPRESS, which is why
 * they get a file. That builder assumes four routes derived from a single
 * segment, and says so; the rule holds for eleven catalogues and breaks on the
 * twelfth, because a city is PARENTED and two of its routes sit under the
 * parent rather than under `cities`.
 *
 * The two nested routes share a path and differ only by verb, and that is
 * deliberate on the server's side: one verb and path cannot carry two policies,
 * and these need different ones.
 *
 *     GET  /countries/{id}/cities    srm.access            the form permission
 *     POST /countries/{id}/cities    srm:catalogues.manage curation
 *
 * So a form may read a country's cities without holding any catalogue
 * permission at all, which is what lets an ordinary user fill in an address.
 *
 * The flat routes (`list`, `get`, `update`) go through `CATALOGUE_ROUTES` with
 * the `cities` segment like any other catalogue. Only the admin list differs:
 * it REQUIRES `countryId` as a query parameter.
 */
export const CITY_ROUTES = {
  /**
   * The picker read — one country's ACTIVE cities as `[{ id, name }]`.
   *
   * `srm.access`, not a catalogue permission. An unknown country answers
   * `200 []` rather than a 404, so an empty result means "no cities recorded
   * for this country" and never "something went wrong".
   */
  byCountry: (countryId: string) => `/api/srm/catalogues/countries/${countryId}/cities`,

  /**
   * Bulk create under a country. Body is a top-level array of `{ name }`;
   * `201` with no body, and replayable — duplicates within the payload and
   * names already under THAT country are skipped. The same name under a
   * different country is a separate row.
   *
   * Same path as `byCountry`, different verb. See the note above.
   */
  create: (countryId: string) => `/api/srm/catalogues/countries/${countryId}/cities`,

  /**
   * The admin list. `countryId` is REQUIRED — omitting it is a 400
   * (`"CountryId is required to list cities."`), because cities scale with
   * their parents and an every-country page is never a useful browse.
   *
   * The country is a QUERY parameter here and a PATH segment on the two above.
   */
  list: (countryId: string) => `/api/srm/catalogues/cities?countryId=${countryId}`,

  /**
   * Replace a city's name and active flag.
   *
   * THE COUNTRY IS NOT IN THE BODY AND CANNOT BE. A city does not move: a
   * mis-filed one is retired and recreated under the right parent. An editor
   * offering a country control here would be offering something the API
   * refuses to do.
   */
  update: (id: string) => `/api/srm/catalogues/cities/${id}`,
} as const
