# Password management API

| Method and path | Input | Success |
|---|---|---|
| POST `/api/auth/change-password` | Bearer token, `currentPassword`, `newPassword` | 204 |
| POST `/api/auth/forgot-password` | `email` | 200 generic acknowledgement |
| POST `/api/auth/reset-password` | `userId`, Base64URL `token`, `newPassword` | 204 |

Reset tokens use their own ASP.NET Identity provider and default to 60 minutes. Only active and verified accounts are eligible. Reset links are sent by SMTP and become invalid after the password update changes the security stamp. Password changes and resets revoke all device sessions and emit a security event and notification email. Neither operation signs in the user.

Forgot-password limits are in memory by normalised email in addition to the direct-peer API limit. The acknowledgement is shared by all addresses. Synchronous SMTP delivery can make eligible requests take longer.
