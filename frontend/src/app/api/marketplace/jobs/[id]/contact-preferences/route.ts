import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('id', { method: 'GET' }, id => `/api/marketplace/jobs/${id}/contact-preferences`)

export const PUT = accountResource('id', { method: 'PUT', body: true }, id => `/api/marketplace/jobs/${id}/contact-preferences`)
