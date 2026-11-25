# Roles and permissions

Built-in roles are User, SuperAdmin, PlatformAdmin, SupportAgent and Auditor. Registration assigns User and the second migration backfills that role for existing accounts. Personal permissions are baseline account capabilities. The server catalogue defines all allowable keys. Custom role assignments use the existing Identity role-claim table with the `konaki.permission` claim type.

Built-in roles cannot be edited or deleted via the admin API. The User role cannot be removed. Only a SuperAdmin can assign or revoke built-in privileged roles, and an administrator cannot modify their own membership or any custom role to which they belong. Delegated administrators must already hold every permission they delegate. Their actions cannot target built-in privileged members or accounts with capabilities beyond their own. The last active SuperAdmin is protected by a transaction lock covering privileged role and account-status operations.

The bootstrap CLI grants SuperAdmin to an existing verified, active account after it verifies the account password. It requires explicit operator access and becomes unavailable for new accounts after the first successful grant. Repeating the command for the same verified SuperAdmin is idempotent. Administrative changes and the initial grant are recorded in the security-event table.

The catalogue is code-owned. Directory metadata is exposed by the API and administrators can edit custom role membership and catalogue assignments from the administration workspace.
