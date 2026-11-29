# Identity configuration

Keep the database and local mail settings in the ignored root `.env`. Generate a unique signing key before starting the API. On a fresh checkout with an empty `JWT_SIGNING_KEY` placeholder, replace that placeholder with the generated output.

```bash
openssl rand -base64 48
docker compose config --quiet
docker compose up -d
docker compose exec -T konaki-api dotnet tool restore
docker compose exec -T konaki-api dotnet ef database update --context KonakiIdentityDbContext --project src/Modules/Identity --startup-project src/Konaki.Api
```

| Setting | Default |
|---|---|
| `JWT_ISSUER` | `Konaki` |
| `JWT_AUDIENCE` | `Konaki.Api` |
| `JWT_ACCESS_TOKEN_MINUTES` | 15 |
| `REFRESH_TOKEN_DAYS` | 7 |
| `REMEMBER_ME_REFRESH_TOKEN_DAYS` | 30 |
| `PASSWORD_RESET_MINUTES` | 60 |

Use TLS on the public frontend, retain the external Host at the trusted reverse proxy, and store the signing key and database credentials in managed secrets. Rotate the development signing key only when planned, since outstanding JWTs then fail verification. For multi-service or production deployments, migrate issuance and validation to managed asymmetric keys with a key-ID-based overlap window. Keep Data Protection keys persistent, shared where appropriate, and encrypted at rest. Do not record reset or verification URLs in proxy logs. Apply per-client rate limiting at trusted ingress when requests arrive at the shared BFF peer.

## Bootstrap platform administration

Register and verify a dedicated administrator account in the development UI. Confirm it can sign in. Run the following from a trusted shell. The password passes on standard input.

```bash
read -r -p 'Verified administrator email: ' KONAKI_BOOTSTRAP_EMAIL
read -r -s -p 'Account password: ' konaki_admin_password
printf '\n'
printf '%s\n' "$konaki_admin_password" | docker compose exec -T \
  -e KONAKI_BOOTSTRAP_EMAIL="$KONAKI_BOOTSTRAP_EMAIL" konaki-api \
  dotnet /app/src/Konaki.Api/bin/Debug/net10.0/Konaki.Api.dll bootstrap-admin
unset konaki_admin_password KONAKI_BOOTSTRAP_EMAIL
```

Open the workspace picker and choose Platform Administration. The bootstrap command grants access only before the first SuperAdmin exists and can be repeated for that same account. No privileged account is provisioned automatically.

## Check locally

Run `python3 apiTests/identity_access.py` for API and BFF coverage and `python3 apiTests/email_verification_browser.py` for Chrome end-to-end checks. These tests create unique nonprivileged development accounts. Run `python3 apiTests/identity_administration.py` after compiling and restoring the EF tool to check bootstrap and privileged operations against a disposable PostgreSQL instance. The optional `--password-expiry` flag on the Identity integration suite checks expiration using a one-minute reset token and a temporary API container. The Chrome suite also accepts `--workspace-only` to run the signed-in portion independently. See [Mailpit development](mailpit-development.md) for email capture and frontend build commands.

## Permanently delete an account

A SuperAdmin can open **Administration → Users → View details → Delete user permanently**. Type the target account’s email to confirm. An administrator cannot delete their own account. The last active SuperAdmin is protected.

The transaction removes the sign-in account, sessions and owned marketplace records. It also removes records tied to the deleted account’s jobs or offers, including shared quotations and bookings. The remaining security audit records that a SuperAdmin performed a deletion. It omits the deleted account’s details. File cleanup is queued in the same transaction and the API retries removal from active object storage. Backups and mail already delivered have their own retention and are outside this operation.

To delete several accounts, mark up to 50 users in **Users** and select **Review marked accounts**. Check the email list, then type the confirmation shown. The database deletion succeeds for the whole selection or leaves all selected accounts in place.
