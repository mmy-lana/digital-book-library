# Multi-stage frontend: pnpm workspace build → nginx static + /api proxy (port 5106)
FROM node:22-alpine AS build
WORKDIR /workspace
RUN corepack enable
ENV npm_config_fetch_timeout=180000
ENV npm_config_fetch_retries=6
ENV npm_config_fetch_retry_mintimeout=20000
ENV npm_config_fetch_retry_maxtimeout=120000
COPY package.json pnpm-workspace.yaml pnpm-lock.yaml ./
COPY packages/shared/ packages/shared/
COPY apps/frontend/ apps/frontend/
RUN pnpm install --no-frozen-lockfile --ignore-scripts --store-dir .pnpm-store
RUN pnpm --filter frontend build

FROM nginx:alpine AS runtime
RUN apk add --no-cache curl
COPY docker/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /workspace/apps/frontend/dist/frontend/browser /usr/share/nginx/html
EXPOSE 5106
HEALTHCHECK --interval=10s --timeout=5s --start-period=10s --retries=5 \
  CMD curl -sf http://localhost:5106/ || exit 1
CMD ["nginx", "-g", "daemon off;"]
