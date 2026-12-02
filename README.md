# Konaki

## Frontend development

Start the development frontend from the repository root. With the API and database already running, this command builds and starts only the frontend.

```bash
docker compose config --quiet
docker compose up -d --no-deps --build konaki-frontend
```

| Service | Default development address |
|---|---|
| Next.js frontend | http://localhost:3000 |
| ASP.NET Core API | http://localhost:8080 |
| PostgreSQL | localhost:5433 |

If port 3000 is occupied, set `FRONTEND_PORT` in the root `.env` and open the frontend on that port.

For development access from another device on your LAN, set `FRONTEND_BIND_ADDRESS=0.0.0.0` and set `FRONTEND_LAN_HOST` to your server’s LAN IP. Run `docker compose up -d --no-deps konaki-frontend` and open the server IP on the frontend port. Only the frontend port is published to the LAN. Use this HTTP setup on a trusted development network. Email links generated with the default `FRONTEND_BASE_URL` still point to localhost.

See the [frontend development guide](docs/deployment/frontend-development.md) for configuration, verification and dependency updates.

To run a prebuilt frontend locally, use the Compose override below. The frontend
compiles during the image build and serves the result over loopback HTTP. Rebuild
after editing frontend code. The regular Compose command above restores hot reload.

```bash
docker compose -f compose.yaml -f compose.local.yaml up -d --build konaki-frontend
```

## Email verification development

Copy the SMTP and verification settings from `.env.example` into your local `.env`, preserving the database configuration. Start the stack with `docker compose up -d`, register at `http://localhost:3000/register`, and open the resulting message in Mailpit at `http://localhost:8025`.

See the [Mailpit development guide](docs/deployment/mailpit-development.md), [Identity API and Postman collection](docs/api/email-verification.md), and [email infrastructure notes](docs/architecture/email-infrastructure.md).

## Identity and marketplace

Konaki's public marketplace is available at `http://localhost:3000`. Its 24 provider advertisements, ratings, prices and badges are frontend demonstration data. Anonymous visitors can browse and filter them. Create an account and verify it in Mailpit to use the Personal Workspace.

See [Identity deployment and administrator bootstrap](docs/deployment/identity-configuration.md), the [authentication API and Postman instructions](docs/api/authentication.md), and [Identity architecture](docs/architecture/identity-access-management.md).

## Marketplace foundation

Browse published providers and anonymous jobs from the marketplace homepage. Signed-in customers can draft and publish jobs. Signed-in providers can submit profiles and photos for review and view private profile activity. Draft jobs support owner-only photo uploads.

See the [marketplace setup and privacy guide](docs/marketplace/foundation.md).

Compare the current Marketplace plans at `/pricing`. The [Marketplace guide](docs/marketplace/foundation.md#freemium-subscription-and-customer-contact) documents the migrations, usage rules, and customer contact controls.
