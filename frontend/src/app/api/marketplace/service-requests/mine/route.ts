import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', path: '/api/marketplace/service-requests/mine' })
