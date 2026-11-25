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

See the [frontend development guide](docs/deployment/frontend-development.md) for configuration, verification and dependency updates.

## Email verification development

Copy the SMTP and verification settings from `.env.example` into your local `.env`, preserving the database configuration. Start the stack with `docker compose up -d`, register at `http://localhost:3000/register`, and open the resulting message in Mailpit at `http://localhost:8025`.

See the [Mailpit development guide](docs/deployment/mailpit-development.md), [Identity API and Postman collection](docs/api/email-verification.md), and [email infrastructure notes](docs/architecture/email-infrastructure.md).

## Identity and marketplace

Konaki's public marketplace is available at `http://localhost:3000`. Its 24 provider advertisements, ratings, prices and badges are frontend demonstration data. Anonymous visitors can browse and filter them. Create an account and verify it in Mailpit to use the Personal Workspace.

See [Identity deployment and administrator bootstrap](docs/deployment/identity-configuration.md), the [authentication API and Postman instructions](docs/api/authentication.md), and [Identity architecture](docs/architecture/identity-access-management.md).
