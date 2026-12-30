# syntax=docker/dockerfile:1

# Pariksha web app (CRMUI): built once with Node, then served by nginx as plain files.
#
# The address of the API and the Google client id are written into the JavaScript when the app is BUILT (Vite does that), so they are
# build arguments here, not settings of the running container. Build it from the CRMUI folder:
#   docker build --build-arg VITE_API_BASE_URL=https://api.example.in/api/v1 --build-arg VITE_GOOGLE_CLIENT_ID=YOUR_ID.apps.googleusercontent.com -t pariksha-ui .
# The GitHub workflow ui-deploy.yml does exactly that, with the values from GitHub variables.

FROM node:22-alpine AS build
WORKDIR /app

# Install from the lock file first, so Docker can reuse this layer when only the code changes.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .

ARG VITE_API_BASE_URL
ARG VITE_GOOGLE_CLIENT_ID
ARG VITE_USE_MOCK_API=false
ARG VITE_DEV_LOGIN=false
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL \
    VITE_GOOGLE_CLIENT_ID=$VITE_GOOGLE_CLIENT_ID \
    VITE_USE_MOCK_API=$VITE_USE_MOCK_API \
    VITE_DEV_LOGIN=$VITE_DEV_LOGIN

# "npm run build" type-checks first (tsc --noEmit) and then builds into /app/dist.
RUN npm run build

# Runs as a non-root user and listens on port 8080 (set WEBSITES_PORT=8080 on the App Service).
FROM nginxinc/nginx-unprivileged:stable-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
