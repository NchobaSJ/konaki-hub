import { accountResource } from '@/modules/identity/services/session-api'

export const POST = accountResource('id', { method: 'POST', body: true }, id => `/api/marketplace/service-requests/${id}/quotations`)
