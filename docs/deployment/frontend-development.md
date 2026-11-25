# Frontend development

Konaki uses Next.js App Router, React, TypeScript and Tailwind CSS with npm and Node.js 24 LTS. Docker Compose runs the development server from the existing Next.js project in `frontend/`.

## Source layout

| Path under `frontend/` | Purpose |
|---|---|
| `public/` | Static assets |
| `src/app/` | Root layout, landing page and global styles from the Next.js scaffold |
| `src/app/(public)/` | Anonymous marketplace, vacancy and tender pages |
| `src/app/(auth)/` | Future account and authentication pages |
| `src/app/(workspace)/` | Future authenticated workspaces |
| `src/app/api/` | Future server-side BFF route handlers |
| `src/components/{ui,layouts,shared}/` | Reusable components |
| `src/modules/` | Identity, marketplace, recruitment, procurement, organisations, billing and notifications |
| `src/{hooks,lib,providers,types,config,utils}/` | Shared frontend utilities and integration code |

Each business module has `components/`, `services/`, `hooks/`, `types/`, `schemas/` and `utils/`. Route group names are omitted from URLs, so pages in different groups must resolve to distinct URLs.

## Docker configuration

The development Dockerfile uses `node:24-bookworm-slim` and runs `npm ci` against the package lock. A BuildKit cache keeps npm downloads available for subsequent builds. It runs as the image's `node` user (UID/GID 1000, matching the development checkout) and creates writable dependency and cache directories before switching users. Next.js binds to `0.0.0.0:3000` inside the container. Telemetry is disabled and the development script selects Webpack so Compose can use Watchpack polling.

Compose bind-mounts `frontend/` at `/app` for live edits. On first use Docker populates `frontend_node_modules` from the image's installed dependencies. The separate `frontend_next_cache` volume holds `.next` output. Both volumes persist across container restarts.

| Setting | Value or purpose |
|---|---|
| `FRONTEND_PORT` | Loopback host port, defaults to 3000 |
| `API_INTERNAL_URL` | Server-only API base URL, `http://konaki-api:8080` |
| `NODE_ENV` | `development` |
| `NEXT_TELEMETRY_DISABLED` | `1` |
| `WATCHPACK_POLLING` | `true` |

The browser uses `http://localhost:3000`. Postman can reach the API at `http://localhost:8080`. The Next.js server reaches `konaki-api:8080` over `konaki-network`, and the ASP.NET Core API reaches PostgreSQL at `konaki-db:5432`. PostgreSQL's host port is 5433. Compose starts the API before the frontend. Initial API requests may need to wait for ASP.NET Core to finish starting.

## Start and verify

Start the frontend from the repository root while the API and database are running. The build installs dependencies from `frontend/package-lock.json`.

```bash
docker compose config --quiet
docker compose up -d --no-deps --build konaki-frontend
docker compose ps
docker compose logs -f --tail=100 konaki-frontend
docker compose stop konaki-frontend
```

For a fresh environment, omit `--no-deps` to let Compose start the API and database as well.

```bash
curl -I http://127.0.0.1:3000
curl -fsS -o /dev/null -w '%{http_code}\n' http://127.0.0.1:8080/openapi/v1.json
docker compose exec -T konaki-frontend node -e '
fetch(new URL("/openapi/v1.json", process.env.API_INTERNAL_URL))
  .then(response => {
    console.log("HTTP status", response.status);
    if (!response.ok) process.exitCode = 1;
  })
  .catch(error => {
    console.error(error);
    process.exitCode = 1;
  });'
docker compose exec -T konaki-frontend npx tsc --noEmit
docker compose exec -T konaki-frontend npm run lint
```

Run the checks while the frontend is up. If the scaffold has no lint script, run its installed ESLint CLI with `docker compose exec -T konaki-frontend npm exec -- eslint .`. To verify live edits, open the landing page, make a temporary text edit, observe it in the open browser, and restore the file. If port 3000 is occupied, check the listener with `ss -ltn 'sport = :3000'`, set `FRONTEND_PORT` to a free port in the root `.env`, and recreate the frontend service. Use the selected port in the browser and availability check.

## Manage npm dependencies

Stop the dev server before replacing installed packages. The one-off Compose container writes to the existing dependency volume and bind-mounted checkout.

```bash
docker compose stop konaki-frontend
docker compose run --rm --no-deps konaki-frontend npm install <package>
docker compose up -d --no-deps --build konaki-frontend
```

After pulling changes to `package-lock.json`, run the same sequence with `npm ci` in place of `npm install <package>`. Rebuilding refreshes the image for new volumes. The one-off install refreshes the existing volume, which takes precedence over the dependencies baked into the image.

## Backend for frontend

The registration, email verification and resend forms send same-origin requests to dedicated Next.js route handlers under `/api/auth/`. Those handlers use the server-only API URL to forward requests to ASP.NET Core, which owns Identity and business logic. See the [email verification API guide](../api/email-verification.md) for the current routes. Browser sessions use HttpOnly cookies and check Origin and a same-origin action header on protected mutations. The design supports anonymous browsing, multiple profiles attached to a central account, and separate organisation memberships.
