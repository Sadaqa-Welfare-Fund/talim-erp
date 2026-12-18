# syntax=docker/dockerfile:1.7
# Adapted from sadaqa_erp/frontends/erp-web/Dockerfile.

# ---- Builder ----------------------------------------------------------------
FROM node:22-slim AS builder
WORKDIR /app

RUN corepack enable && corepack prepare pnpm@10.33.0 --activate

RUN apt-get update && apt-get install -y --no-install-recommends \
    python3 make g++ \
    && rm -rf /var/lib/apt/lists/*

COPY package.json pnpm-lock.yaml ./
RUN pnpm install --frozen-lockfile

COPY . .

ENV NODE_OPTIONS="--max-old-space-size=8192"
RUN pnpm build

# ---- Runtime ---------------------------------------------------------------
FROM node:22-slim AS runtime
WORKDIR /app

RUN groupadd --system --gid 1001 nuxt \
 && useradd  --system --uid 1001 --gid nuxt nuxt

COPY --from=builder --chown=nuxt:nuxt /app/.output ./.output

USER nuxt

ARG GIT_SHA=dev
ENV BUILD_SHA=$GIT_SHA

ENV NODE_ENV=production \
    HOST=0.0.0.0 \
    PORT=3000 \
    NITRO_HOST=0.0.0.0 \
    NITRO_PORT=3000

EXPOSE 3000

HEALTHCHECK --interval=30s --timeout=3s --start-period=15s --retries=3 \
  CMD node -e "fetch('http://127.0.0.1:3000/').then(r=>process.exit(r.ok?0:1)).catch(()=>process.exit(1))"

CMD ["node", ".output/server/index.mjs"]
