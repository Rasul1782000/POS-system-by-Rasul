# syntax=docker/dockerfile:1

# ---------- Build stage ----------
FROM node:24-alpine AS build
# Node 24 matches .nvmrc (24.15.0).
WORKDIR /app

# Install dependencies from the lockfile first so this layer is cached.
COPY package.json package-lock.json ./
RUN npm ci

# Copy the app source and build (output: dist/frontend-angular/browser).
COPY . .
RUN npm run build

# ---------- Runtime stage ----------
FROM nginxinc/nginx-unprivileged:alpine AS final

COPY --from=build /app/dist/frontend-angular/browser/ /usr/share/nginx/html/
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 8080

# Alpine's BusyBox wget is available in the nginx:alpine image.
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD wget -q -O /dev/null http://localhost:8080/ || exit 1

CMD ["nginx", "-g", "daemon off;"]
