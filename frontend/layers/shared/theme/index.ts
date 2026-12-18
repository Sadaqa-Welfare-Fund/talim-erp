/**
 * layers/shared/theme — TS-side view of the Talim design tokens.
 *
 * What lives here:
 *   tokens.ts  → raw hex values for TS-level consumption
 *   README.md  → how new UI should stay consistent
 *
 * What DOES NOT live here:
 *   The colour ramps — app/assets/css/ledger.css (ramps, per-brand primary,
 *   dark surface) and ledger-ui.css (Nuxt UI tokens) own them, because
 *   Tailwind v4 resolves them at CSS time. tokens.ts MUST match.
 */
export * from './tokens'
