import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('id', { method: 'GET' }, id => `/api/marketplace/jobs/${id}/quotations`)
export const POST = accountResource('id', { method: 'POST', body: true }, id => `/api/marketplace/jobs/${id}/quotations`)
