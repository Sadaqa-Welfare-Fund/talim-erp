/**
 * Admin catalogue routes. `useApi()` prefixes `/api/proxy`.
 *
 * FOUR ROUTES PER CATALOGUE, and no more — there is NO DELETE on any catalogue
 * in this contract.
 *
 * ⚠ TRUE OF ELEVEN CATALOGUES, FALSE OF THE TWELFTH. Cities are PARENTED under
 * country, and two of their routes sit under the parent rather than under
 * `cities` — one of them on a different permission from everything here. They
 * cannot be derived from a single segment, so they live in `CITY_ROUTES`. The
 * flat city routes still come through this builder with the `cities` segment;
 * only its admin list needs a required `countryId` query the others do not
 * have.
 *
 * There is NO DELETE on any catalogue in this contract. Retiring a row is `update` with `isActive: false`, which is
 * why nothing here is named `remove`: naming it that would invite a caller to
 * expect the row to disappear, and it does not. It stays on every record that
 * already references it, and a row in use is refused by a foreign key besides.
 *
 * `catalogue` is the ADMIN spelling — plural, kebab — from the registry. Passing
 * the directory key (`partnerType` instead of `partner-types`) produces a 404
 * under a name that looks right, which is why the two spellings are written out
 * rather than derived.
 */
export const CATALOGUE_ROUTES = {
  /**
   * All rows of one catalogue, ordered by name, RETIRED ONES INCLUDED unless
   * `activeOnly` is passed. Not paged — catalogues are small.
   *
   * This screen never passes `activeOnly`: the retired rows are the reason it
   * exists rather than the directory. Hiding them is a client-side toggle.
   */
  list: (catalogue: string) => `/api/srm/catalogues/${catalogue}`,

  /**
   * Add rows. The body is an ARRAY at the top level, never an envelope, and the
   * response is `201` with no body.
   */
  create: (catalogue: string) => `/api/srm/catalogues/${catalogue}`,

  /** Replace every editable field. Also how a row is retired and restored. */
  update: (catalogue: string, id: string) => `/api/srm/catalogues/${catalogue}/${id}`,
} as const
