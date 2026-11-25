# Authentication and sessions API

The local API base URL is `http://localhost:8080`. Requests to protected endpoints require a valid JWT in the Authorization bearer header. Login and refresh return `accessToken`, `refreshToken`, `tokenType`, `expiresIn` and `refreshExpiresIn`. The browser uses the Next.js BFF, which sets HttpOnly cookies and returns 204 for successful login and refresh.

| Method and path | Input | Success |
|---|---|---|
| POST `/api/auth/login` | `email`, `password`, optional `rememberMe` | 200 |
| POST `/api/auth/refresh` | `refreshToken` | 200 |
| POST `/api/auth/logout` | Current bearer session | 204 |
| POST `/api/auth/logout-all` | Current bearer session | 204 |
| GET `/api/auth/sessions` | Current bearer session | 200 |
| DELETE `/api/auth/sessions/{sessionId}` | Owned session ID | 204 |
| GET `/api/auth/me` | Current bearer session | 200 |
| PATCH `/api/auth/me` | `firstName`, `lastName`, nullable E.164 `phoneNumber` | 200 |

Invalid credentials or refresh credentials return 401. Correct credentials for a pending, locked or blocked account return 403 with an appropriate code. Missing session ownership returns 404. Login and refresh are rate limited by direct API peer.

For a direct API smoke test, import the [Postman collection](Konaki-Identity.postman_collection.json), set development credentials, register and copy the verification token from local Mailpit, verify, then send Login. Login and Refresh populate the local token variables. Use a protected example such as Current User or Sessions to confirm authorisation. Keep the active secret and token values in local Postman variables.
