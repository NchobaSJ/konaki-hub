import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('id', { method: 'GET', public: true }, id => `/api/marketplace/providers/${id}/photos`)
export const POST = accountResource('id', { method: 'POST', multipart: true }, id => `/api/marketplace/providers/${id}/photos`)
