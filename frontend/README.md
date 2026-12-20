# Talim ERP Frontend (Nuxt 4)

Production-grade Nuxt 4 frontend. Auth is a server-side Keycloak BFF (tokens never reach the
browser); authorization is in-app module+permission grants gated in the UI and enforced by the
.NET backend.

## Develop

```bash
pnpm install
cp .env.example .env   # fill in Keycloak client creds + gateway URL
pnpm dev
```

## Quality gates

`pnpm test` · `pnpm typecheck` · `pnpm lint`. Git hooks (root `.husky/`) run lint-staged on
staged `frontend/` files.

## Stack

Nuxt 4 · Vue 3 · TypeScript · `nuxt-oidc-auth` (BFF) · Nuxt UI 4 (Ledger theme, see `DESIGN.md`) ·
Tailwind v4 · Pinia · Vitest. Locale `en-AU` (DD/MM/YYYY); default currency AUD (multi-currency).

## Architecture

Modular monolith via Nuxt Layers (`shared`, `identity`, `dashboard`). The browser only ever
calls same-origin `/api/proxy/**`; Nitro attaches the Bearer and forwards to the .NET gateway.
Future modules (Partners, Projects, …) each become a `layers/<module>/`.
