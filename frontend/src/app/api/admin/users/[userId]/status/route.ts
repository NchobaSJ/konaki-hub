import { accountResource } from '@/modules/identity/services/session-api'

export const PATCH = accountResource('userId', { method: 'PATCH', body: true }, id => `/api/admin/users/${id}/status`)
