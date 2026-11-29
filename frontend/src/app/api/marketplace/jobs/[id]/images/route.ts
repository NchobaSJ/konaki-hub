import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('id', { method: 'GET' }, id => `/api/marketplace/jobs/${id}/images`)
export const POST = accountResource('id', { method: 'POST', multipart: true }, id => `/api/marketplace/jobs/${id}/images`)
