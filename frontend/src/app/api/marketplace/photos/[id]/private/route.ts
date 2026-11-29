import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('id', { method: 'GET' }, id => `/api/marketplace/photos/${id}/private`)
