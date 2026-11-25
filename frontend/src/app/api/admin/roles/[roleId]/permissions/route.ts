import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('roleId', { method: 'GET' }, id => `/api/admin/roles/${id}/permissions`)
export const PUT = accountResource('roleId', { method: 'PUT', body: true }, id => `/api/admin/roles/${id}/permissions`)
