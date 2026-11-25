# Mailpit development

Run `docker compose config --quiet` and `docker compose up -d` from the repo root. The API delivers local email to `konaki-mail:1025` on the shared network. The Mailpit inbox is available at `http://localhost:8025`. Its host binding is loopback-only and Docker does not publish its SMTP port. Messages persist in `mailpit_data` and Mailpit retains up to 500. This setup captures mail locally.

| Environment variable | Development default |
|---|---|
| `SMTP_HOST` | `konaki-mail` |
| `SMTP_PORT` | `1025` |
| `SMTP_USERNAME`, `SMTP_PASSWORD` | Empty |
| `SMTP_USE_TLS` | `false` |
| `EMAIL_FROM_ADDRESS` | `noreply@konaki.test` |
| `EMAIL_FROM_NAME` | `Konaki` |
| `FRONTEND_BASE_URL` | `http://localhost:3000` |
| `EMAIL_VERIFICATION_EXPIRY_HOURS` | `24` |

If you change the frontend port, update its base URL too and recreate the API to load the new environment. Keep real SMTP credentials out of development configuration and version control.

## Verify delivery

1. Open `http://localhost:3000/register` and register with a unique test address.
2. Open Mailpit and find the message **Verify your Konaki email address**.
3. Follow the link and click **Verify Email**. To test resend, register another account and request a fresh link before confirming it.

Run the integration suite from the repository root. It adds uniquely named test accounts and leaves them in the development database for inspection.

```bash
docker compose exec -T konaki-api dotnet build Konaki.sln
python3 apiTests/email_verification.py --isolated-settings --recreate-api
python3 apiTests/email_verification_browser.py
docker compose exec -T konaki-frontend npm run lint -- --max-warnings=0
docker compose exec -T konaki-frontend npx --no-install tsc --noEmit
docker compose exec -T -e NODE_ENV=production konaki-frontend npm run build
```

The browser test uses Chrome and Python's `websockets` package. Set `KONAKI_TEST_SCREENSHOTS` to an output directory to capture the verification states at mobile and desktop sizes. The integration flags start temporary API instances for a short token lifetime and an SMTP connection failure, then recreate only the development API to check key persistence. The tests inspect Mailpit through its HTTP API and PostgreSQL through the existing database container. No database migrations are needed for this workflow.
