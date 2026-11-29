import { accountResource } from '@/modules/identity/services/session-api'

export const POST = accountResource('id', { method: 'POST' }, id => `/api/marketplace/billing/providers/${id}/cancel`)
