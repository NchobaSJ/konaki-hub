# Workspace API

`GET /api/me/workspaces` returns the session's `currentWorkspace` and the authorised `workspaces`. `POST /api/me/workspaces/switch` accepts a JSON object such as `{"workspaceId":"personal"}` and returns the same response shape after updating the selection. Arbitrary or unavailable IDs return 404. The only available identifiers are `personal` and, where authorised, `administration`.
