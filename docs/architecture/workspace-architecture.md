# Workspace architecture

Every active account can discover the Personal Workspace. The Identity contributor adds Platform Administration when at least one administrative read permission is present. Future modules can register additional authorised `IWorkspaceContributor` implementations. Contributor results are recomputed by the backend for both discovery and switching.

The session stores the selected workspace ID. If that workspace is no longer allowed, discovery falls back to Personal. Changing the selection records UI context and grants no permissions. The navigation uses a desktop picker and a mobile dialog. Provider, career and organisation workspaces have no active descriptors in this phase.
