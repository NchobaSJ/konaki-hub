import { accountResource } from '@/modules/identity/services/session-api'

export const DELETE = accountResource('id', { method: 'DELETE' }, id => `/api/marketplace/admin/jobs/${id}`)
