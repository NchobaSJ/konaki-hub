import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('roleId', { method: 'GET' }, id => `/api/admin/roles/${id}`)
export const PATCH = accountResource('roleId', { method: 'PATCH', body: true }, id => `/api/admin/roles/${id}`)
export const DELETE = accountResource('roleId', { method: 'DELETE' }, id => `/api/admin/roles/${id}`)
