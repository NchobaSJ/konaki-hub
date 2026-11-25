# Administration API

All requests require a current bearer token and a named permission. Administrative mutations also check delegation scope and protect built-in roles and the last active SuperAdmin.

| Resource | Endpoints |
|---|---|
| Accounts | GET `/api/admin/users`, GET `/api/admin/users/{userId}`, PATCH `/api/admin/users/{userId}/status` |
| User roles | GET and POST `/api/admin/users/{userId}/roles`, DELETE `/api/admin/users/{userId}/roles/{roleId}` |
| Roles | GET and POST `/api/admin/roles`, GET, PATCH and DELETE `/api/admin/roles/{roleId}` |
| Permissions | GET `/api/admin/permissions`, GET and PUT `/api/admin/roles/{roleId}/permissions` |
| Security events | GET `/api/admin/security-events` |

Account listing accepts `search`, `status`, `emailConfirmed`, `page` and `pageSize`. Security events accept `userId`, `eventType`, `outcome`, `page` and `pageSize`. List responses with pagination include `items` and `total`.

Status changes use `status` with Active, Suspended or Disabled. Role creation and update use `name` and `description`. Membership additions use `roleId`. Role permission replacement uses `keys` from the catalogue. Successful updates return 204; creation returns 201. Requests return 403 for insufficient permission, 404 for missing resources, or 409 for protected changes and conflicts.
