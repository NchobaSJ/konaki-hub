import { accountResource } from '@/modules/identity/services/session-api'

export const DELETE = accountResource('sessionId', { method: 'DELETE' }, id => `/api/auth/sessions/${id}`)
