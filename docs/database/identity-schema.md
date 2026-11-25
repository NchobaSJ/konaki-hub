# Identity schema

The Identity schema retains users, roles, role claims, user claims, logins, membership and token tables created by the initial migration.

| Change | Detail |
|---|---|
| `20261125210037_IdentityAccessFoundation` | Adds `refresh_sessions`, `refresh_tokens` and `security_events`, and seeds five built-in roles |
| `20261125210918_BackfillPersonalRole` | Adds the personal User role to existing users with an idempotent insert |

Sessions reference existing users. Refresh-token history references sessions and has a unique index on its SHA-256 hash. Consumed refresh records retain the replacement identifier. Audit events contain actor, session, target identifiers, outcome and time for operational traceability. They contain no passwords or raw tokens. Permission keys are defined in code, and custom associations use the existing `identity.role_claims` table.

The role backfill retains its additions on a down migration, because the schema does not track the origin of individual role memberships. The initial access migration does not modify existing user records or create marketplace tables.
