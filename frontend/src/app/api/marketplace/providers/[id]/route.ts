import { accountResource } from '@/modules/identity/services/session-api'

export const PATCH = accountResource('id', { method: 'PATCH', body: true }, id => `/api/marketplace/providers/${id}`)
