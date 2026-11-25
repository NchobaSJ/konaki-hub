export type Profile = {
  id: string; firstName: string; lastName: string; email: string; emailConfirmed: boolean;
  phoneNumber: string | null; status: string; roles: string[]; permissions: string[];
  createdAt: string; lastLoginAt: string | null;
}
export type Workspace = { id: string; type: string; name: string }
export type WorkspaceSelection = { currentWorkspace: Workspace; workspaces: Workspace[] }
export type DeviceSession = {
  id: string; deviceName: string; createdAt: string; lastUsedAt: string; expiresAt: string; isCurrent: boolean;
}
export type Page<T> = { items: T[]; total: number }
export type AdminUser = Omit<Profile, 'permissions' | 'phoneNumber'>
export type Role = { id: string; name: string; description: string | null; builtIn: boolean }
export type Permission = { key: string; name: string; description: string; module: string; roles: string[] }
export type AuditEvent = {
  id: number; userId: string | null; sessionId: string | null; targetId: string | null;
  eventType: string; outcome: string; createdAt: string;
}
