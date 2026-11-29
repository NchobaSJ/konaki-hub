import { accountResource } from '@/modules/identity/services/session-api'

export const PUT = accountResource('id', { method: 'PUT', body: true }, id => `/api/marketplace/billing/providers/${id}/categories`)
