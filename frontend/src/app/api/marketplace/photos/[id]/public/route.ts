import { accountResource } from '@/modules/identity/services/session-api'

export const GET = accountResource('id', { method: 'GET', public: true }, id => `/api/marketplace/photos/${id}/public`)
