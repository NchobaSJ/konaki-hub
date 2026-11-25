# Authentication architecture

Login verifies the password through ASP.NET Core Identity under an account-level PostgreSQL transaction lock. Account existence is not disclosed for invalid credentials. After correct credentials, pending verification, lockout and blocked status produce distinct codes. An active and verified account receives an access token and opaque refresh token. The login transaction records the new session, last sign-in, and an audit event.

The API signs JWTs with HS256 and a deployment-provided base64 key. Tokens carry issuer, audience, subject, issued-at time, expiry, JWT ID, and session ID. The bearer handler requires a signed token, validates the issuer, audience, signature, algorithm and lifetime with 10 seconds of clock skew, and checks the current session, security stamp and account state in PostgreSQL. Role and permission changes apply to existing sessions through live authorization queries.

Next.js stores both tokens in host-only, HttpOnly, SameSite=Lax cookies. Production uses Secure cookies with the `__Host-` prefix. The BFF maps specific operations to the internal API, keeps authentication responses out of caches, and never returns token pairs to browser JavaScript. Cookie-authenticated mutations require an exact Origin and an `X-Konaki-Action` request header. No credentialed cross-origin API access is configured.

The browser coordinates refresh within each tab and uses Web Locks where supported to coordinate across tabs. The BFF coalesces simultaneous refresh requests for the same token within a process. A browser that lacks Web Locks or a request routed to a different BFF replica can still race across processes. Strict backend replay detection signs out the affected session. Coordinate refresh across replicas before scaling.
