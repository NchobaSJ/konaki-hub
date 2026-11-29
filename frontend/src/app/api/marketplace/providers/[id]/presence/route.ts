import { accountResource } from '@/modules/identity/services/session-api'

export const POST = accountResource('id', { method: 'POST', public: true, viewer: true }, id => `/api/marketplace/providers/${id}/presence`)
