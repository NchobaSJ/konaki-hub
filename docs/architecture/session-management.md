# Session management

Each login creates a distinct session and a 32-byte random opaque refresh credential. PostgreSQL stores only its SHA-256 hash. An ordinary session lasts seven days by default. Remember Me lasts thirty days. These limits are absolute. Rotation is bounded by the original session expiry and never extends the session.

The account-level PostgreSQL transaction lock serialises rotation and revocation. Rotation marks the old token consumed, records its replacement, updates device activity, and commits the replacement in the same transaction. Reusing a consumed token revokes the affected session. All tokens in that session become unusable, including already-issued JWTs, because the bearer handler verifies session state.

Current and individual-device logout revoke the relevant session. Logout from all devices and successful password changes or resets revoke every session for the account. The browser clears its cookies after successful logout or password change. User-supplied device labels are never trusted for authorisation. No raw user-agent or IP address is persisted in the session.

Expired and revoked rows remain available for audit. A production retention and archival policy should bound long-term storage.
