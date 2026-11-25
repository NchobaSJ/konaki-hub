# Email verification API

Development base URL is `http://localhost:8080`. The endpoints are also published at `/openapi/v1.json` in development. Import [the Postman collection](Konaki-Identity.postman_collection.json) and set `email` and `password` to development test values.

| Method and path | JSON fields | Responses |
|---|---|---|
| `POST /api/auth/register` | `firstName`, `lastName`, `email`, `password` | `201` for account creation, `400` for invalid registration |
| `POST /api/auth/verify-email` | `userId` (UUID), `token` (Base64URL string from the email) | `200` for confirmed, `400` for an invalid or expired link |
| `POST /api/auth/resend-verification` | `email` | `200` generic acknowledgement, `400` invalid email format, `429` rate limited |

A successful registration starts with `emailVerificationRequired: true` and `status: "PendingVerification"`. The `emailVerificationSent` field reports whether SMTP acceptance was confirmed. A `false` value still represents a created account and the user can request a new link.

Verification saves `EmailConfirmed` and `Active` together in one Identity update. Identity's concurrency stamp prevents a concurrent account state change from being overwritten. A valid, unexpired link for an account already verified and active returns the same success response. Suspended and disabled accounts remain blocked. Unknown accounts and unusable tokens receive the same link error. This operation does not create a login session.

Resend returns the same acknowledgement for eligible, unknown, verified and blocked addresses. Limits apply before the account lookup, including unknown email addresses. The API applies one request per normalized email in a one-minute fixed window, five per email in a sliding hour with minute segments, and twenty per direct peer IP per minute. The limits are in process and reset on an API restart. Each replica has its own limits. Requests routed through Next.js share the BFF's peer-IP partition. This avoids trusting caller-supplied forwarded IP headers. Introduce trusted client IP propagation and distributed limits before relying on the policy across replicas. The generic acknowledgement does not guarantee SMTP acceptance. A synchronous SMTP send can produce observable timing differences between eligible and ineligible requests.

Resend issues another Identity token. Earlier tokens can still be used until they expire or the security stamp changes. Once confirmed, unexpired links for the same active account are idempotent.

## Browser flow

Open `/register` to create an account. The confirmation screen offers resend and a cooldown. The email links to `/verify-email`, where the browser removes the query parameters and keeps the token in memory for the current operation. Confirmation requires a button click and an API response confirming both the address and active account status. Invalid or expired links open a separate recovery form. Resend has its own generic acknowledgement and countdown. Temporary verification failures offer a retry with the same link. The success and recovery screens link to the Konaki home page while login is unavailable. Three fixed same-origin Next.js route handlers forward requests to the API using the server-only `API_INTERNAL_URL`. The verification page sends a no-referrer policy and disables caching. Logs at any reverse proxy must also omit the verification query.

The root and public pages stay accessible to guests. Future protected account operations should require both an active account and a confirmed email.
