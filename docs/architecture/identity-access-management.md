# Identity and access management

One ASP.NET Core Identity account gives a person baseline personal capabilities. Signed-in device sessions, role memberships, role permissions, and workspace selection have separate responsibilities. Individual endpoints use named backend permission policies and check ownership where appropriate. Browsers call fixed Next.js routes on the same origin. The ASP.NET API authorises every protected operation.

| Concern | Owner |
|---|---|
| Password hashing, verification and recovery tokens | ASP.NET Core Identity |
| JWT issuance, session validation and refresh rotation | Identity module |
| Permissions | Server catalogue, Identity roles and role claims |
| Workspace selection | Authorised contributors and the current session |
| Browser session credentials | Next.js BFF cookies |
| Demonstration service catalogue | Typed, frontend-only data |

Public access and registration keep their existing email verification flow. Marketplace, career, procurement and organisation functionality can eventually contribute separate capabilities without replacing the Identity account.

The public catalogue contains 24 fictional demonstration profiles in `frontend/src/modules/marketplace/data/demo-providers.ts`. Its generated images, ratings, reviews, badges and prices illustrate the interface. Nothing is imported into PostgreSQL. The participation prompt can direct a guest to sign in and return safely to a listing. Service requests and other transactions remain unavailable in this phase.

## Frontend routes

| Area | Routes |
|---|---|
| Public marketplace | `/`, `/explore`, `/categories`, `/providers/demo/[slug]` |
| Accounts | `/register`, `/verify-email`, `/login`, `/forgot-password`, `/reset-password` |
| Personal workspace | `/dashboard`, `/account/profile`, `/account/security`, `/account/sessions` |
| Administration | `/admin`, `/admin/users`, `/admin/roles`, `/admin/permissions`, `/admin/security-events` |

API contracts are listed in [Authentication](../api/authentication.md), [Email verification](../api/email-verification.md), [Password management](../api/password-management.md), [Administration](../api/administration.md), and [Workspaces](../api/workspaces.md).
