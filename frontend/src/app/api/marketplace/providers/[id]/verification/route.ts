import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('id', { method: 'GET' }, id => `/api/marketplace/providers/${id}/verification`)
export const POST = accountResource('id', { method: 'POST', multipart: true }, id => `/api/marketplace/providers/${id}/verification`)
