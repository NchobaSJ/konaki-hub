import { accountResource } from '@/modules/identity/services/session-api'
export const GET = accountResource('id', { method: 'GET' }, id => `/api/marketplace/jobs/${id}/contact-reveals`)
