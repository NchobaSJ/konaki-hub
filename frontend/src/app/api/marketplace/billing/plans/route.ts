import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', public: true, path: '/api/marketplace/billing/plans' })
