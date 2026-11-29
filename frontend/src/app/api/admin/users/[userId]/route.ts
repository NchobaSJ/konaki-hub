import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('userId', { method: 'GET' }, id => `/api/admin/users/${id}`)

export const DELETE = accountResource('userId', { method: 'DELETE', body: true }, id => `/api/admin/users/${id}`)
